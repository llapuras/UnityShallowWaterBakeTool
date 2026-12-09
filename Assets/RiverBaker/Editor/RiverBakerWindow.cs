using UnityEditor;
using UnityEngine;
using System;
using System.IO;
using System.Collections.Generic;
using static UnityEngine.Mathf;
namespace StoneRun.EditorTools {
public sealed class RiverBakerWindow : EditorWindow {
    [SerializeField] RiverPath path;
    [SerializeField] StoneRunRiver river;
    [SerializeField] int tab,index;
    [SerializeField] bool autoInstance=true;
    [SerializeField] GameObject bakePrefab;
    [SerializeField] StoneRunRiver bakeOwner;
    [NonSerialized] bool checkedBake;
    [SerializeField] string editRiverId,editPathId;
    [System.NonSerialized] int rebindTicks;
    [System.NonSerialized] bool restoreEditTarget;
    [SerializeField] float defaultWidth=6,offset=.45f;
    [SerializeField] bool snap=true,editing,adding;
    [SerializeField] RiverAssets.Options opt=new RiverAssets.Options();
    Vector2 scroll;
    RiverGeometry geo;
    Mesh ghost;
    Texture2D bedView;
    Material[] previews=new Material[4];
    Material tint;
    string error="",status="",lastFolder="";
    bool playing,showScene=true;
    double previous;
    Matrix4x4 lastTransform;
    [MenuItem("Tools/River Baker")]
    public static void Open(){var win=GetWindow<RiverBakerWindow>("River Baker");win.minSize=new Vector2(390,430);win.Show();}
    void OnEnable(){
        titleContent=new GUIContent("River Baker",EditorGUIUtility.IconContent("MeshFilter Icon").image);
        SceneView.duringSceneGui+=Scene;Undo.undoRedoPerformed+=UndoChange;
        EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=PlayChanged;
        if(!river&&!path)PickSelection();
        QueueRebind(!EditorApplication.isPlayingOrWillChangePlaymode);
        Refresh();
    }
    void OnDisable(){
        SceneView.duringSceneGui-=Scene;Undo.undoRedoPerformed-=UndoChange;
        EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=PlayChanged;
        if(ghost)DestroyImmediate(ghost);if(bedView)DestroyImmediate(bedView);
        foreach(var mat in previews)if(mat)DestroyImmediate(mat);
        if(tint)DestroyImmediate(tint);
        SceneView.RepaintAll();
    }
    static bool InScene(Component c)=>c && !EditorUtility.IsPersistent(c) &&
        c.gameObject.scene.IsValid() && c.gameObject.scene.isLoaded;
    static string SceneId(Component c)=>InScene(c)&&!string.IsNullOrEmpty(c.gameObject.scene.path)
        ? GlobalObjectId.GetGlobalObjectIdSlow(c).ToString() : "";
    static T Resolve<T>(string key) where T:Component {
        if(string.IsNullOrEmpty(key)||!GlobalObjectId.TryParse(key,out var id))return null;
        var c=GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) as T;
        return InScene(c)?c:null;
    }
    void QueueRebind(bool restore){
        restoreEditTarget=restore;
        rebindTicks=12;
    }
    void PlayChanged(PlayModeStateChange change){
        playing=false;editing=adding=false;
        if(change==PlayModeStateChange.ExitingEditMode){
            editRiverId=SceneId(river);editPathId=SceneId(path);
        }
        if(change==PlayModeStateChange.EnteredEditMode||change==PlayModeStateChange.EnteredPlayMode)
            QueueRebind(change==PlayModeStateChange.EnteredEditMode);
        else rebindTicks=0;
        Repaint();
    }
    static bool Enabled(StoneRunRiver r)=>InScene(r)&&r.enabled&&r.gameObject.activeInHierarchy;
    static bool Ready(Texture t)=>t is RenderTexture rt && rt && rt.IsCreated();
    void Rebind(){
        // Scene reload can invalidate a serialized component even while its name is still visible.
        if(restoreEditTarget){
            var prior=Resolve<StoneRunRiver>(editRiverId);
            var priorPath=Resolve<RiverPath>(editPathId);
            if(prior)river=prior;
            if(priorPath)path=priorPath;
            if((!prior&&!string.IsNullOrEmpty(editRiverId)||!priorPath&&!string.IsNullOrEmpty(editPathId))&&rebindTicks>0)return;
            restoreEditTarget=false;editRiverId=editPathId="";
        }
        if(!InScene(river)){
            var selected=Selection.activeGameObject;
            var candidate=selected?selected.GetComponentInParent<StoneRunRiver>():null;
            if(!InScene(candidate)&&InScene(path))candidate=path.output;
            if(!InScene(candidate)){
                var rivers=FindObjectsOfType<StoneRunRiver>();
                candidate=rivers.Length==1?rivers[0]:null;
            }
            river=InScene(candidate)?candidate:null;
        }
        if(tab==1&&!InScene(river)&&rebindTicks>0)return;
        if(Enabled(river)&&!river.ShowingBake&&river.bed&&river.solver&&SystemInfo.supportsComputeShaders){
            var block=new MaterialPropertyBlock();
            river.GetComponent<MeshRenderer>().GetPropertyBlock(block);
            if(!Ready(block.GetTexture("_State"))||!Ready(block.GetTexture("_Surface"))){
                if(rebindTicks>8)return;
                river.ResetStream();
            }
        }
        rebindTicks=0;Refresh();
    }
    Texture2D boundBed;
    void UndoChange(){
        if(Enabled(river))river.SyncComparison();
        checkedBake=false;
        if(path&&path.output&&path.output.bed!=boundBed)path.output.ResetStream();
        Refresh();
    }
    void PickSelection(){
        var go=Selection.activeGameObject;
        var selected=go?go.GetComponentInParent<RiverPath>():null;
        var water=go?go.GetComponentInParent<StoneRunRiver>():null;
        if(water){river=water;path=selected;tab=1;}
        else if(selected){path=selected;river=selected.output;}
        else if(!river){river=FindObjectOfType<StoneRunRiver>();if(river)tab=1;}
    }
    void Tick(){
        if(rebindTicks>0 && EditorApplication.isPlaying==EditorApplication.isPlayingOrWillChangePlaymode){
            --rebindTicks;Rebind();
        }
        if(path&&lastTransform!=path.transform.localToWorldMatrix)Refresh();
        if(playing && Enabled(river) && !river.ShowingBake && !Application.isPlaying){
            double now=EditorApplication.timeSinceStartup;
            if(now-previous>=1.0/30){
                bool simulate=river.simulate;
                try{river.simulate=true;river.AdvanceTime(Min(.05f,(float)(now-previous)));}
                finally{river.simulate=simulate;}
                previous=now;
                SceneView.RepaintAll();Repaint();
            }
        }
    }
    void OnInspectorUpdate(){if(tab==1||showScene)Repaint();}
    void Refresh(){
        if(ghost)DestroyImmediate(ghost);if(bedView)DestroyImmediate(bedView);
        geo=null;error="";status="";
        if(path){
            boundBed=path.output?path.output.bed:null;
            lastTransform=path.transform.localToWorldMatrix;
            index=Clamp(index,0,Max(0,path.points.Count-1));
            if(path.points.Count>=2)try{geo=new RiverGeometry(path);ghost=geo.Sheet();ghost.hideFlags=HideFlags.HideAndDontSave;}
            catch(Exception e){error=e.Message;}
        }
        SceneView.RepaintAll();Repaint();
    }
    void Edit(Action change){Undo.RecordObject(path,"Edit river");change();EditorUtility.SetDirty(path);Refresh();}
    void Guard(Action a){
        try{status="";a();}
        catch(ExitGUIException){throw;}
        catch(Exception ex){status="错误  "+ex.Message;Debug.LogException(ex);}
        finally{EditorUtility.ClearProgressBar();}
    }
    void NewPath(){
        var go=new GameObject(GameObjectUtility.GetUniqueNameForSibling(null,"River Path"));
        Undo.RegisterCreatedObjectUndo(go,"New river");
        path=Undo.AddComponent<RiverPath>(go);
        path.water=river?river.GetComponent<MeshRenderer>().sharedMaterial:AssetDatabase.LoadAssetAtPath<Material>("Assets/RiverBaker/Materials/RiverWater.mat");
        Selection.activeGameObject=go;index=0;editing=adding=true;playing=false;river=null;Refresh();
    }
    Vector3 Pos(int i)=>path.transform.TransformPoint(path.points[i].position);
    void Move(int i,Vector3 world,float width){
        Edit(()=>path.points[i]=new RiverPath.Knot(path.transform.InverseTransformPoint(world),Max(.25f,width)));
    }
    void Add(Vector3 world,int at,float width){
        Edit(()=>{index=at;path.points.Insert(at,new RiverPath.Knot(path.transform.InverseTransformPoint(world),width));});
    }
    void Remove(){if(path.points.Count>0)Edit(()=>path.points.RemoveAt(index));}
    void Scene(SceneView sv){
        if(tab!=0||!editing||!path||Application.isPlaying)return;
        var e=Event.current;int n=path.points.Count;
        if(e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape){adding=false;editing=false;e.Use();Repaint();return;}
        if(e.type==EventType.KeyDown&&e.keyCode==KeyCode.Delete&&n>0){Remove();e.Use();return;}
        if(e.type==EventType.Layout&&!e.alt)HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
        var old=Handles.color;Handles.color=new Color(.12f,.86f,1);
        if(ghost&&geo!=null&&e.type==EventType.Repaint){
            if(!tint){tint=new Material(Shader.Find("Hidden/Internal-Colored")){hideFlags=HideFlags.HideAndDontSave};
                tint.SetInt("_SrcBlend",5);tint.SetInt("_DstBlend",10);tint.SetInt("_Cull",0);tint.SetInt("_ZWrite",0);}
            tint.SetColor("_Color",new Color(.06f,.78f,1,.25f));tint.SetPass(0);Graphics.DrawMeshNow(ghost,geo.world);
            var verts=ghost.vertices;int stride=geo.cols+1;
            for(int k=0;k<3;k++){
                var line=new Vector3[geo.rows+1];
                for(int i=0;i<=geo.rows;i++){
                    int a=i*stride;
                    line[i]=geo.world.MultiplyPoint3x4(Vector3.Lerp(verts[a],verts[a+geo.cols],k*.5f));
                }
                Handles.DrawAAPolyLine(k==1?4:2,line);
            }
        }else if(!ghost)for(int i=1;i<n;i++)Handles.DrawLine(Pos(i-1),Pos(i));
        for(int i=0;i<n;i++){
            var p=Pos(i);float s=HandleUtility.GetHandleSize(p);
            Handles.color=i==index?new Color(1,.65f,.1f):Color.cyan;
            if(Handles.Button(p,Quaternion.identity,.085f*s,.115f*s,Handles.SphereHandleCap)){index=i;adding=false;Repaint();}
            Handles.Label(p+Vector3.up*s*.18f,i==0?"01  入水口":(i+1).ToString("D2"));
        }
        if(n>0&&!adding){
            var p=Pos(index);float width=path.points[index].width;
            EditorGUI.BeginChangeCheck();var moved=Handles.PositionHandle(p,Quaternion.identity);
            if(EditorGUI.EndChangeCheck())Move(index,moved,width);
            var dir=geo!=null?geo.rotation*Vector3.right:Vector3.right;
            Handles.color=Color.cyan;
            foreach(int sign in new[]{-1,1}){
                var side=p+dir*(sign*width*.5f);Handles.DrawDottedLine(p,side,4);
                EditorGUI.BeginChangeCheck();
                var q=Handles.Slider(side,sign*dir,HandleUtility.GetHandleSize(side)*.1f,Handles.CubeHandleCap,0);
                if(EditorGUI.EndChangeCheck())Move(index,p,Max(.25f,2*Vector3.Dot(q-p,dir)*sign));
            }
        }
        Handles.color=old;
        if(e.type==EventType.MouseDown && !e.alt && e.button==0 && (adding||e.shift||e.control) && GUIUtility.hotControl==0){
            var ray=HandleUtility.GUIPointToWorldRay(e.mousePosition);Vector3 pt;
            if(snap&&HandleUtility.PlaceObject(e.mousePosition,out var hit,out _))pt=hit+Vector3.up*offset;
            else{
                var plane=new Plane(Vector3.up,n>0?Pos(n-1):path.transform.position);
                if(!plane.Raycast(ray,out var dist))return;
                pt=ray.GetPoint(dist);
            }
            int at=n;float w=defaultWidth;
            if(e.control&&n>=2){
                float best=float.MaxValue;
                for(int j=1;j<n;j++){float d=HandleUtility.DistancePointLine(pt,Pos(j-1),Pos(j));if(d<best){best=d;at=j;}}
                w=(path.points[at-1].width+path.points[at].width)*.5f;
            }
            Add(pt,at,w);e.Use();
        }
    }
    static void Header(string name){
        GUILayout.Space(5);var r=EditorGUILayout.GetControlRect(false,24);
        EditorGUI.DrawRect(r,new Color(.26f,.27f,.28f));r.x+=7;EditorGUI.LabelField(r,name,EditorStyles.boldLabel);
        GUILayout.Space(3);
    }
    static bool Blue(string label){
        var old=GUI.backgroundColor;GUI.backgroundColor=new Color(.26f,.65f,1);
        bool hit=GUILayout.Button(label,GUILayout.Height(30));GUI.backgroundColor=old;return hit;
    }
    string Folder(string folder){
        using(new EditorGUILayout.HorizontalScope()){
            folder=EditorGUILayout.TextField("输出目录",folder);
            if(GUILayout.Button("…",GUILayout.Width(32))){
                var dest=EditorUtility.OpenFolderPanel("选择 Assets 下的输出目录",Application.dataPath,"");
                if(dest.Length>0){
                    var rel=FileUtil.GetProjectRelativePath(dest);
                    if(rel=="Assets"||rel.StartsWith("Assets/"))folder=rel;else status="请选择项目 Assets 内的文件夹。";
                }
            }
        }
        return folder;
    }
    void DrawField(Texture tex,int mode,Rect rect,Bounds bounds){
        if(!tex||Event.current.type!=EventType.Repaint)return;
        if(!previews[mode])previews[mode]=new Material(Shader.Find("Hidden/RiverBaker/FieldPreview")){hideFlags=HideFlags.HideAndDontSave};
        var m=previews[mode];m.SetFloat("_Mode",mode);
        m.SetVector("_Range",new Vector4(bounds.min.y-.1f,bounds.max.y+.1f,0,0));
        EditorGUI.DrawRect(rect,new Color(.075f,.075f,.075f));
        EditorGUI.DrawPreviewTexture(rect,tex,m,ScaleMode.ScaleToFit,(float)tex.width/tex.height);
    }
    void Preview(){
        var sv=SceneView.lastActiveSceneView;
        var view=sv&&sv.camera?sv.camera.targetTexture:null;
        if((!view||!view.IsCreated())&&!bedView)return;
        showScene=EditorGUILayout.Foldout(showScene,bedView?"河床高度场":"Scene 视图",true);
        if(!showScene)return;
        var rect=GUILayoutUtility.GetRect(30,Clamp(position.width*.31f,95,185),GUILayout.ExpandWidth(true));
        if(bedView&&ghost){
            DrawField(bedView,3,rect,ghost.bounds);
            if(GUI.Button(new Rect(rect.xMax-84,rect.y+4,80,22),"返回场景"))DestroyImmediate(bedView);
        }else if(view)GUI.DrawTexture(rect,view,ScaleMode.ScaleAndCrop);
    }
    void OnGUI(){
        EditorGUIUtility.labelWidth=Clamp(position.width*.31f,118,164);
        GUILayout.Space(6);
        int next=GUILayout.Toolbar(tab,new[]{"河道烘焙","单帧导出"},GUILayout.Height(28));
        if(next!=tab){playing=false;tab=next;scroll=Vector2.zero;status="";if(bedView)DestroyImmediate(bedView);SceneView.RepaintAll();}
        scroll=EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.BeginVertical(EditorStyles.inspectorDefaultMargins);
        if(tab==0)Author();else Capture();
        if(status!="")EditorGUILayout.HelpBox(status,status.StartsWith("错误")?MessageType.Error:MessageType.Info);
        EditorGUILayout.EndVertical();EditorGUILayout.EndScrollView();GUILayout.Space(5);
    }

    void Author(){
        if(Application.isPlaying){EditorGUILayout.HelpBox("退出播放模式后可修改河道。运行中可以切换到单帧导出。",MessageType.Info);return;}
        using(new EditorGUILayout.HorizontalScope()){
            var next=(RiverPath)EditorGUILayout.ObjectField("河道曲线",path,typeof(RiverPath),true);
            if(next!=path){path=next;editing=adding=false;if(path)river=path.output;Refresh();}
            if(GUILayout.Button("＋ 新建",GUILayout.Width(76)))NewPath();
        }
        if(!path || EditorUtility.IsPersistent(path)){
            EditorGUILayout.HelpBox("新建曲线后，在 Scene 视图从上游向下游点选水面中心。已烘焙的河流 可直接在单帧导出页使用。",MessageType.Info);return;
        }
        Preview();
        using(new EditorGUILayout.HorizontalScope()){
            var was=editing;editing=GUILayout.Toggle(editing,"编辑曲线","Button",GUILayout.Height(23));
            if(!editing)adding=false;
            if(was!=editing)SceneView.RepaintAll();
            var wasAdd=adding;adding=GUILayout.Toggle(adding,"连续加点","Button",GUILayout.Height(23));
            if(adding!=wasAdd){editing=true;SceneView.RepaintAll();}
            using(new EditorGUI.DisabledScope(path.points.Count==0)){
                if(GUILayout.Button("删除点",GUILayout.Height(23)))Remove();
                if(GUILayout.Button("反转流向",GUILayout.Height(23)))Edit(()=>{path.points.Reverse();index=path.points.Count-1-index;});
            }
        }
        if(editing)EditorGUILayout.HelpBox("Shift + 左键追加，Ctrl + 左键插入。点选控制点后拖动方块调宽，Delete 删除，Esc 结束。",MessageType.None);
        Header("河道曲线");
        snap=EditorGUILayout.Toggle("落点贴合场景",snap);
        if(snap)offset=EditorGUILayout.FloatField("贴地水位偏移 (m)",offset);
        defaultWidth=Max(.25f,EditorGUILayout.FloatField("新点河宽 (m)",defaultWidth));
        int n=path.points.Count;
        if(n>0){
            using(new EditorGUILayout.HorizontalScope()){
                var i=EditorGUILayout.IntSlider("当前控制点",index+1,1,n)-1;
                if(i!=index){index=i;adding=false;SceneView.RepaintAll();}
                if(GUILayout.Button("聚焦",GUILayout.Width(52))&&SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.Frame(new Bounds(Pos(index),Vector3.one*path.points[index].width),false);
            }
            EditorGUI.BeginChangeCheck();
            var pt=EditorGUILayout.Vector3Field("世界坐标 · Y 为水位",Pos(index));
            float width=EditorGUILayout.FloatField("当前河宽 (m)",path.points[index].width);
            if(EditorGUI.EndChangeCheck())Move(index,pt,width);
        }
        var so=new SerializedObject(path);so.Update();
        EditorGUILayout.IntSlider(so.FindProperty("across"),2,256,new GUIContent("横向细分"));
        EditorGUILayout.Slider(so.FindProperty("along"),.04f,2,new GUIContent("纵向间距 (m)"));
        Header("河床与碰撞");
        var spacing=so.FindProperty("spacing");
        int choice=spacing.floatValue<.06f?0:spacing.floatValue<.12f?1:2;
        spacing.floatValue=.0390625f*(1<<EditorGUILayout.Popup("模拟网格间距",choice,new[]{"精细  ·  3.90625 cm","标准  ·  7.8125 cm","预览  ·  15.625 cm"}));
        EditorGUILayout.PropertyField(so.FindProperty("layers"),new GUIContent("采样层"));
        using(new EditorGUILayout.HorizontalScope()){
            foreach(string key in new[]{"meshes","terrain","colliders"}){
                var prop=so.FindProperty(key);prop.boolValue=GUILayout.Toggle(prop.boolValue,key=="meshes"?"场景 Mesh":key=="terrain"?"Terrain":"Collider");
            }
        }
        EditorGUILayout.Slider(so.FindProperty("depth"),.02f,3,new GUIContent("未命中水深 (m)"));
        EditorGUILayout.Slider(so.FindProperty("inlet"),.1f,8,new GUIContent("上游补水长度 (m)"));
        if(n>1&&Pos(0).y<Pos(n-1).y)EditorGUILayout.HelpBox("入水口低于出口。反转流向会保留控制点高度，请检查上游水位。",MessageType.Warning);
        if(geo!=null)EditorGUILayout.HelpBox($"{geo.w} × {geo.h}    |    {geo.length:F1} m    |    {ghost.vertexCount:N0} 顶点    |    连续水面",MessageType.None);
        if(error!="")EditorGUILayout.HelpBox(error,MessageType.Warning);
        Header("生成资产");
        EditorGUILayout.PropertyField(so.FindProperty("water"),new GUIContent("水面材质"));
        var dir=so.FindProperty("folder");dir.stringValue=Folder(dir.stringValue);
        if(so.ApplyModifiedProperties())Refresh();
        using(new EditorGUI.DisabledScope(geo==null||!path.water)){
            using(new EditorGUILayout.HorizontalScope()){
                if(GUILayout.Button("预览高度场",GUILayout.Height(30)))Guard(()=>{
                    EditorUtility.DisplayProgressBar("River Baker","采样碰撞几何体",.35f);
                    if(bedView)DestroyImmediate(bedView);
                    bedView=geo.Bed(path);bedView.hideFlags=HideFlags.HideAndDontSave;showScene=true;scroll=Vector2.zero;
                    status=$"地形命中 {geo.hits:N0} 格，入水口 {geo.inlets:N0} 格。";
                });
                if(Blue("烘焙河床与水面"))Guard(()=>{
                    EditorUtility.DisplayProgressBar("River Baker","生成连续网格并采样河床",.4f);
                    river=RiverAssets.Bake(path);editing=adding=playing=false;Refresh();
                    lastFolder=Path.GetDirectoryName(AssetDatabase.GetAssetPath(river.bed)).Replace('\\','/');
                    status="已绑定浅水求解器。切到单帧导出页即可播放。";
                });
            }
        }
        if(path.output&&GUILayout.Button("查看模拟与导出")){if(bedView)DestroyImmediate(bedView);river=path.output;tab=1;scroll=Vector2.zero;SceneView.RepaintAll();}
    }
    void Map(Texture tex,int mode,string label,Bounds b){
        using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox,GUILayout.ExpandWidth(true))){
            Rect rect=GUILayoutUtility.GetRect(40,Clamp(position.width*.30f,118,185),GUILayout.ExpandWidth(true));DrawField(tex,mode,rect,b);
            GUILayout.Label(label,EditorStyles.centeredGreyMiniLabel,GUILayout.ExpandWidth(true));
        }
    }
    static int Format(ref bool enabled,string label,int current,params string[] choices){
        using(new EditorGUILayout.HorizontalScope()){
            enabled=EditorGUILayout.ToggleLeft(label,enabled,GUILayout.ExpandWidth(true));
            using(new EditorGUI.DisabledScope(!enabled))return EditorGUILayout.Popup(current,choices,GUILayout.Width(120));
        }
    }
    static readonly string[] resolutionLabels={
        "原始模拟分辨率","1/2 分辨率","1/4 分辨率","POT 自动适配","512 × 512","1024 × 1024",
        "2048 × 2048","4096 × 4096","自定义宽高"
    };
    bool ResolutionPanel(Texture source,bool ready){
        using(new EditorGUI.DisabledScope(!ready)){
            opt.resolution=(RiverAssets.MapResolution)EditorGUILayout.Popup("贴图分辨率",(int)opt.resolution,resolutionLabels);
            if(opt.resolution==RiverAssets.MapResolution.Custom){
                using(new EditorGUILayout.HorizontalScope()){
                    EditorGUILayout.PrefixLabel("自定义宽 × 高");
                    opt.customWidth=EditorGUILayout.IntField(opt.customWidth,GUILayout.MinWidth(46));
                    GUILayout.Label("×",GUILayout.Width(15));
                    opt.customHeight=EditorGUILayout.IntField(opt.customHeight,GUILayout.MinWidth(46));
                }
            }
        }
        if(!ready)return false;
        var size=opt.MapSize(source.width,source.height);
        if(!RiverAssets.Options.ValidSize(size)){
            EditorGUILayout.HelpBox($"贴图宽高须在 1 到 {RiverAssets.MaxMapSize} 之间。",MessageType.Warning);
            return false;
        }
        EditorGUILayout.LabelField($"模拟  {source.width} × {source.height}     →     输出  {size.x} × {size.y}",EditorStyles.miniLabel);
        if(opt.resolution==RiverAssets.MapResolution.AutoPOT)
            EditorGUILayout.LabelField("宽、高分别取最接近的 2 的幂。",EditorStyles.miniLabel);
        if((long)size.x*size.y>4096L*4096 && opt.HasMaps)
            EditorGUILayout.HelpBox("大尺寸贴图会占用较多内存，导出时编辑器可能短暂停顿。",MessageType.Warning);
        return true;
    }
    void ExportFrame(bool switchNow){
        EditorUtility.DisplayProgressBar("River Baker","读取同一模拟步并写入资产",.4f);
        lastFolder=RiverAssets.Export(river,opt,out var exported).TrimEnd('/');
        status="已导出至 "+lastFolder;
        if(!exported)return;
        bakeOwner=river;bakePrefab=exported;checkedBake=true;scroll=Vector2.zero;
        if(autoInstance||switchNow)RiverComparison.Switch(river,exported,switchNow);
    }
    void Comparison(){
        if(!InScene(river))return;
        if(!checkedBake||bakeOwner!=river){
            if(bakeOwner!=river)bakePrefab=null;
            bakeOwner=river;checkedBake=true;
            var linked=RiverComparison.Linked(river);
            if(linked)bakePrefab=linked;
            if(!bakePrefab)bakePrefab=RiverComparison.Latest(river,opt.folder);
        }
        Header("烘焙效果对比");
        bool baked=river.ShowingBake;
        using(new EditorGUILayout.HorizontalScope()){
            var next=(GameObject)EditorGUILayout.ObjectField("烘焙 Prefab",bakePrefab,typeof(GameObject),false);
            if(GUILayout.Button("查找最新",GUILayout.Width(80))){
                var latest=RiverComparison.Latest(river,opt.folder);
                if(latest)next=latest;
                else status="输出目录中未找到匹配当前河流的 Prefab。";
            }
            if(next!=bakePrefab)Guard(()=>{
                if(next&&!RiverComparison.IsBake(next))throw new Exception("请拖入 River Baker 导出的烘焙 Prefab。");
                if(baked)RiverComparison.Switch(river,next,next!=null);
                bakePrefab=next;
            });
        }
        bool canExport=opt.prefab&&opt.mesh&&opt.meshType!=1&&opt.flow&&opt.foam;
        using(new EditorGUI.DisabledScope(!Enabled(river))){
            int current=river.ShowingBake?1:0;
            int choice=GUILayout.Toolbar(current,new[]{"实时模拟",bakePrefab?"烘焙模式":"烘焙并切换"},GUILayout.Height(28));
            if(choice!=current)Guard(()=>{
                if(choice==0)RiverComparison.Switch(river,null,false);
                else if(bakePrefab)RiverComparison.Switch(river,bakePrefab,true);
                else if(canExport)ExportFrame(true);
                else throw new Exception("请勾选 Unity Mesh、Flow Map、Foam Map 和生成 Prefab，或指定已有烘焙 Prefab。");
                previous=EditorApplication.timeSinceStartup;
                SceneView.RepaintAll();
            });
        }
        autoInstance=EditorGUILayout.ToggleLeft("导出后自动创建对比实例，跟随原水面 Transform",autoInstance);
        if(river.ShowingBake)
            EditorGUILayout.HelpBox("正在显示烘焙水面。实时求解和小球交互已暂停，切回实时模拟可继续。",MessageType.Info);
        else if(!bakePrefab)
            EditorGUILayout.HelpBox("可拖入已有烘焙 Prefab，或按下「烘焙并切换」直接导出当前帧。",MessageType.None);
    }
    void Capture(){
        using(new EditorGUILayout.HorizontalScope()){
            var next=(StoneRunRiver)EditorGUILayout.ObjectField("目标河流",river,typeof(StoneRunRiver),true);
            if(GUILayout.Button("用选中项",GUILayout.Width(80))&&Selection.activeGameObject)next=Selection.activeGameObject.GetComponentInParent<StoneRunRiver>()??Selection.activeGameObject.GetComponentInChildren<StoneRunRiver>();
            if(next!=river){river=next;playing=false;status="";restoreEditTarget=false;editRiverId="";if(river)QueueRebind(false);}
        }
        Comparison();
        if(InScene(river)&&river.ShowingBake){
            Preview();
            var renderer=river.comparisonSurface.GetComponent<MeshRenderer>();
            var mat=renderer?renderer.sharedMaterial:null;
            if(mat&&mat.HasProperty("_BakedFlow")){
                Header("当前烘焙资产");
                EditorGUILayout.ObjectField("水面材质",mat,typeof(Material),false);
                var flow=mat.GetTexture("_BakedFlow");
                EditorGUILayout.ObjectField("Flow Map",flow,typeof(Texture),false);
                EditorGUILayout.ObjectField("Foam Map",mat.GetTexture("_BakedFoam"),typeof(Texture),false);
                if(flow)EditorGUILayout.LabelField("贴图分辨率",$"{flow.width} × {flow.height}");
            }
            if(bakePrefab&&GUILayout.Button("定位烘焙 Prefab"))EditorGUIUtility.PingObject(bakePrefab);
            return;
        }
        string issue=!InScene(river)?"请指定场景中的河流。":
            !river.gameObject.activeInHierarchy?"目标物体或父物体未激活。":
            !river.enabled?"StoneRunRiver 组件已禁用。":
            !river.bed?"缺少 Bed 河床贴图，请检查 Channel.asset。":
            !river.solver?"缺少 Solver，请指定 Stream.compute。":
            !SystemInfo.supportsComputeShaders?"当前设备不支持计算着色器。":"";
        if(issue!=""){
            EditorGUILayout.HelpBox(issue,MessageType.Warning);
            if(InScene(river)&&!river.enabled&&GUILayout.Button("启用河流组件")){
                Undo.RecordObject(river,"Enable river");river.enabled=true;QueueRebind(false);
            }
            if(GUILayout.Button("重新连接场景河流"))QueueRebind(false);
        }
        Preview();
        bool valid=issue=="";
        using(new EditorGUI.DisabledScope(!valid)){
            bool run=valid&&(Application.isPlaying?river.simulate:playing);
            using(new EditorGUILayout.HorizontalScope()){
                if(GUILayout.Button(run?"暂停":"播放",GUILayout.Height(24))){
                    if(Application.isPlaying)river.simulate=!run;
                    else{playing=!run;previous=EditorApplication.timeSinceStartup;}
                }
                if(GUILayout.Button("单步 +1",GUILayout.Height(24))){Pause();river.Step(1);SceneView.RepaintAll();}
                if(GUILayout.Button("下一帧 +15",GUILayout.Height(24))){Pause();river.Step(15);SceneView.RepaintAll();}
                if(GUILayout.Button("重置",GUILayout.Height(24))){Pause();river.ResetStream();SceneView.RepaintAll();}
            }
            if(valid)EditorGUILayout.LabelField($"模拟步  {river.CompletedTicks:N0}       {river.CompletedTicks/360.0:F3} s       360 步 / 秒",EditorStyles.boldLabel);
        }
        Header("当前帧预览");
        var block=new MaterialPropertyBlock();
        if(valid)river.GetComponent<MeshRenderer>().GetPropertyBlock(block);
        var surface=block.GetTexture("_Surface");var state=block.GetTexture("_State");
        var mesh=valid?river.GetComponent<MeshFilter>().sharedMesh:null;
        bool ready=valid&&Ready(surface)&&Ready(state)&&mesh;
        if(ready){
            using(new EditorGUILayout.HorizontalScope()){
                Map(surface,0,"水面高度 · Y",mesh.bounds);Map(state,1,"Flow Map · XZ",mesh.bounds);Map(state,2,"Foam Map · R",mesh.bounds);
            }
        }else if(valid)EditorGUILayout.HelpBox(mesh?"模拟贴图未就绪，请点击重置。":"缺少河面 Mesh。",MessageType.Warning);
        bool sizeValid=ResolutionPanel(state,ready);
        Header("导出内容");
        opt.meshType=Format(ref opt.mesh,"水面 Mesh",opt.meshType,"Unity Asset","OBJ","Asset + OBJ");
        opt.png=Format(ref opt.flow,"Flow Map  ·  RG 流速 / B 深度",opt.png?1:0,"EXR","PNG")==1;
        opt.foamEXR=Format(ref opt.foam,"Foam Map  ·  R 模拟浮沫",opt.foamEXR?1:0,"PNG","EXR")==1;
        Format(ref opt.height,"Height Map  ·  R 局部高度",0,"EXR");
        bool can=opt.mesh&&opt.meshType!=1&&opt.flow&&opt.foam;
        using(new EditorGUI.DisabledScope(!can))opt.prefab=EditorGUILayout.ToggleLeft("生成独立渲染材质和 Prefab",opt.prefab);
        if(!can)EditorGUILayout.HelpBox("Prefab 需要 Unity Mesh、Flow Map 和 Foam Map。",MessageType.None);
        Header("文件保存");
        opt.prefix=EditorGUILayout.TextField("文件前缀",opt.prefix);
        opt.folder=Folder(opt.folder);
        EditorGUILayout.LabelField("留空使用河流名，自动附加模拟步数。重名时新建目录。",EditorStyles.miniLabel);
        using(new EditorGUILayout.HorizontalScope()){
            using(new EditorGUI.DisabledScope(string.IsNullOrEmpty(lastFolder)))
                if(GUILayout.Button("定位资产",GUILayout.Height(30)))EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<DefaultAsset>(lastFolder));
            using(new EditorGUI.DisabledScope(!ready||(opt.HasMaps&&!sizeValid)||(!opt.HasMaps&&!opt.mesh)))
                if(Blue("导出当前帧"))Guard(()=>ExportFrame(false));
        }
    }
    void Pause(){playing=false;if(Application.isPlaying)river.simulate=false;}
}
}
