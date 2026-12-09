using System;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace StoneRun.EditorTools {
public static class RiverAssets {
    public static string Clean(string name){
        foreach(char c in Path.GetInvalidFileNameChars())name=name.Replace(c,'_');
        name=name.Trim().Trim('.');
        return name.Length==0?"River":name;
    }
    public static string DirectoryFor(string folder,string name){
        folder=folder.Trim().TrimEnd('/').Replace('\\','/');
        if(folder!="Assets"&&!folder.StartsWith("Assets/",StringComparison.Ordinal))throw new Exception("请选择 Assets 内的目录。");
        string root="Assets";
        var parts=folder.Split('/');
        for(int i=1;i<parts.Length;i++){
            string part=parts[i];if(Clean(part)!=part||part=="."||part=="..")throw new Exception("输出路径无效。");
            if(!AssetDatabase.IsValidFolder(root+"/"+part)&&string.IsNullOrEmpty(AssetDatabase.CreateFolder(root,part)))throw new Exception("无法创建目录。");
            root+="/"+part;
        }
        var id=AssetDatabase.CreateFolder(root,Clean(name));
        if(string.IsNullOrEmpty(id))throw new Exception("无法创建资产目录。");
        return AssetDatabase.GUIDToAssetPath(id)+"/";
    }
    public static StoneRunRiver Bake(RiverPath path){
        if(Application.isPlaying)throw new Exception("请在编辑模式烘焙河床。");
        if(path.output&&path.output.ShowingBake)throw new Exception("请先切回实时模拟，再重新烘焙河床。");
        if(path.output&&path.output.transform.parent!=path.transform)throw new Exception("河道输出须为当前曲线的子节点。");
        if((path.transform.lossyScale-Vector3.one).sqrMagnitude>.00001f)throw new Exception("请将曲线的世界缩放设为 (1, 1, 1)，以保证模拟单位为米。");
        var geo=new RiverGeometry(path);
        var solver=AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/RiverBaker/Runtime/Stream.compute");
        if(!solver||!path.water||!path.water.shader||path.water.shader.name!="StoneRun/Refractive Stream")throw new Exception("请选择 StoneRun/Refractive Stream 材质并检查 Stream.compute。");
        if(!SystemInfo.supportsComputeShaders)throw new Exception("当前平台不支持 Compute Shader。");
        var bed=geo.Bed(path);
        if(geo.inlets==0||geo.wet==0){Object.DestroyImmediate(bed);throw new Exception("入水口没有有效水深，请抬高上游水位或调整采样层。");}
        string dir;
        try{dir=DirectoryFor(path.folder,path.name);}
        catch{Object.DestroyImmediate(bed);throw;}
        var mesh=geo.Sheet();
        AssetDatabase.CreateAsset(mesh,dir+"Surface.asset");
        AssetDatabase.CreateAsset(bed,dir+"Channel.asset");
        var r=path.output;
        if(!r){
            var go=new GameObject(path.name+" Water");
            Undo.RegisterCreatedObjectUndo(go,"Bake river");Undo.SetTransformParent(go.transform,path.transform,"Parent water");
            r=Undo.AddComponent<StoneRunRiver>(go);
            Undo.RecordObject(path,"Bind water");path.output=r;EditorUtility.SetDirty(path);
        }
        var mf=r.GetComponent<MeshFilter>();var mr=r.GetComponent<MeshRenderer>();
        Undo.RecordObjects(new Object[]{r,r.transform,mf,mr},"Bake river");
        r.transform.SetPositionAndRotation(geo.origin,geo.rotation);r.transform.localScale=Vector3.one;
        mf.sharedMesh=mesh;mr.sharedMaterial=path.water;mr.shadowCastingMode=ShadowCastingMode.Off;
        r.solver=solver;r.bed=bed;r.shapedBed=true;r.riverExtent=geo.extent;
        if(!r.view)r.view=Camera.main;
        if(!r.ballShader)r.ballShader=Shader.Find("Universal Render Pipeline/Lit");
        r.ResetStream();EditorUtility.SetDirty(r);SceneView.RepaintAll();
        return r;
    }
    public static MaterialPropertyBlock Fields(StoneRunRiver r,out RenderTexture surface,out RenderTexture state){
        var mp=new MaterialPropertyBlock();r.GetComponent<MeshRenderer>().GetPropertyBlock(mp);
        surface=mp.GetTexture("_Surface") as RenderTexture;state=mp.GetTexture("_State") as RenderTexture;
        if(!surface||!state||!surface.IsCreated()||!state.IsCreated())throw new Exception("没有可读的模拟状态，请先启用河流并初始化。");
        return mp;
    }
    static Texture2D Read(RenderTexture src){
        var tex=new Texture2D(src.width,src.height,TextureFormat.RGBAFloat,false,true){wrapMode=TextureWrapMode.Clamp};
        var previous=RenderTexture.active;
        try{RenderTexture.active=src;tex.ReadPixels(new Rect(0,0,src.width,src.height),0,0,false);tex.Apply(false,false);}
        finally{RenderTexture.active=previous;}
        return tex;
    }
    public static Texture2D SaveMap(Texture2D tex,string path,bool exr){
        tex.Apply(false,false);
        File.WriteAllBytes(path,exr?tex.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat|Texture2D.EXRFlags.CompressZIP):tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var imp=(TextureImporter)AssetImporter.GetAtPath(path);
        imp.sRGBTexture=false;imp.mipmapEnabled=false;imp.npotScale=TextureImporterNPOTScale.None;
        imp.wrapMode=TextureWrapMode.Clamp;imp.filterMode=FilterMode.Bilinear;imp.textureCompression=TextureImporterCompression.Uncompressed;
        imp.maxTextureSize=Mathf.Max(32,Mathf.NextPowerOfTwo(Mathf.Max(tex.width,tex.height)));
        if(exr){var s=imp.GetDefaultPlatformTextureSettings();s.format=TextureImporterFormat.RGBAFloat;imp.SetPlatformTextureSettings(s);}
        imp.SaveAndReimport();
        var imported=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if(!imported||imported.width!=tex.width||imported.height!=tex.height)
            throw new Exception($"贴图导入尺寸与 {tex.width} × {tex.height} 不符，请检查平台导入设置。{path}");
        return imported;
    }
    // Match GPU clamp sampling: texel centers are at (i + 0.5) / size.
    static Color Sample(NativeArray<Color> tex,int width,int height,float u,float v){
        float x=Mathf.Clamp(u*width-.5f,0,width-1),y=Mathf.Clamp(v*height-.5f,0,height-1);
        int i=(int)x,j=(int)y,k=Mathf.Min(i+1,width-1),l=Mathf.Min(j+1,height-1);
        return Color.LerpUnclamped(Color.LerpUnclamped(tex[j*width+i],tex[j*width+k],x-i),
            Color.LerpUnclamped(tex[l*width+i],tex[l*width+k],x-i),y-j);
    }
    static void Obj(Mesh m,string file){
        using(var s=new StreamWriter(file)){
            s.WriteLine("# Local metres, mirrored X for right-handed coordinates. UV = simulation grid.");
            foreach(var v in m.vertices)s.WriteLine(FormattableString.Invariant($"v {-v.x:R} {v.y:R} {v.z:R}"));
            foreach(var p in m.uv2)s.WriteLine(FormattableString.Invariant($"vt {p.x:R} {p.y:R}"));
            foreach(var n in m.normals)s.WriteLine(FormattableString.Invariant($"vn {-n.x:R} {n.y:R} {n.z:R}"));
            var ids=m.triangles;
            for(int i=0;i<ids.Length;i+=3){int a=ids[i]+1,b=ids[i+2]+1,c=ids[i+1]+1;s.WriteLine($"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}");}
        }
        AssetDatabase.ImportAsset(file);
    }
    public enum MapResolution { Original, Half, Quarter, AutoPOT, Square512, Square1024, Square2048, Square4096, Custom }
    public static int MaxMapSize=>Mathf.Min(16384,SystemInfo.maxTextureSize);

    [Serializable] public class Options {
        public bool mesh=true,flow=true,foam=true,height=false,prefab=true,png=false,foamEXR=false;
        public int meshType=2;
        [UnityEngine.Serialization.FormerlySerializedAs("down")]
        public MapResolution resolution;
        public int customWidth=1024,customHeight=1024;
        // Preserve the original 0/1/2 downsample API for editor scripts.
        public int down {
            get=>resolution==MapResolution.Half?1:resolution==MapResolution.Quarter?2:0;
            set=>resolution=(MapResolution)Mathf.Clamp(value,0,2);
        }
        public Vector2Int MapSize(int width,int height){
            switch(resolution){
                case MapResolution.AutoPOT:
                    return new Vector2Int(Mathf.ClosestPowerOfTwo(width),Mathf.ClosestPowerOfTwo(height));
                case MapResolution.Square512: return new Vector2Int(512,512);
                case MapResolution.Square1024: return new Vector2Int(1024,1024);
                case MapResolution.Square2048: return new Vector2Int(2048,2048);
                case MapResolution.Square4096: return new Vector2Int(4096,4096);
                case MapResolution.Custom: return new Vector2Int(customWidth,customHeight);
                default: return new Vector2Int(Mathf.Max(1,width>>down),Mathf.Max(1,height>>down));
            }
        }
        public bool HasMaps=>flow||foam||height;
        public static bool ValidSize(Vector2Int size)=>size.x>0&&size.y>0&&size.x<=MaxMapSize&&size.y<=MaxMapSize;
        public string folder="Assets/RiverBakes",prefix="";
    }
    [Serializable] public class Metadata {
        public string bedGuid;
        public string name,flow,foam="R = foam mask, linear",height="R = local Y in metres",uv="UV2 or local XZ / extent + 0.5";
        public long ticks;public double seconds;public float phase;public Vector2 extent;public Vector3 position,scale;public Quaternion rotation;public int width,heightPixels;
    }
    public static string Export(StoneRunRiver r,Options opt)=>Export(r,opt,out _);
    public static string Export(StoneRunRiver r,Options opt,out GameObject bakedPrefab){
        bakedPrefab=null;
        if(r.ShowingBake)throw new Exception("请切回实时模拟后再导出。");
        if(!opt.mesh&&!opt.flow&&!opt.foam&&!opt.height)throw new Exception("请至少勾选一项。");
        var fields=Fields(r,out var surface,out var state);
        var size=fields.GetVector("_RiverExtent");var extent=new Vector2(size.x,size.y);
        var tick=r.CompletedTicks;var phase=fields.GetFloat("_StreamTime");
        var output=opt.HasMaps?opt.MapSize(state.width,state.height):new Vector2Int(state.width,state.height);
        if(!Options.ValidSize(output))throw new Exception($"贴图宽高须在 1 到 {MaxMapSize} 之间。");
        int w=output.x,h=output.y;
        bool native=w==state.width&&h==state.height;
        string prefix=Clean((string.IsNullOrWhiteSpace(opt.prefix)?r.name:opt.prefix)+"_T"+tick.ToString("D6"));
        string dir=DirectoryFor(opt.folder,prefix),basePath=dir+prefix;
        Texture2D surf=null,raw=null,flow=null,foam=null,level=null;Mesh sheet=null;
        try{
            // Both synchronous reads happen in one editor callback. No simulation step between them.
            if(opt.mesh||opt.height)surf=Read(surface);
            if(opt.flow||opt.foam)raw=Read(state);
            var heights=surf?surf.GetPixelData<Color>(0):default;
            var cells=raw?raw.GetPixelData<Color>(0):default;
            if(opt.mesh){
                sheet=Object.Instantiate(r.GetComponent<MeshFilter>().sharedMesh);sheet.name=prefix;
                var v=sheet.vertices;var uv=sheet.uv;var grid=new Vector2[v.Length];
                for(int i=0;i<v.Length;i++){
                    var p=grid[i]=size.z>.5f?new Vector2(v[i].x/size.x+.5f,v[i].z/size.y+.5f):uv[i];
                    v[i].y=Sample(heights,surf.width,surf.height,p.x,p.y).r;
                }
                sheet.vertices=v;sheet.uv2=grid;sheet.RecalculateNormals();sheet.RecalculateTangents();sheet.RecalculateBounds();
                if(opt.meshType!=1)AssetDatabase.CreateAsset(sheet,basePath+".asset");
                if(opt.meshType!=0)Obj(sheet,basePath+".obj");
            }
            if(opt.flow)flow=new Texture2D(w,h,opt.png?TextureFormat.RGBA32:TextureFormat.RGBAFloat,false,true);
            if(opt.foam)foam=new Texture2D(w,h,opt.foamEXR?TextureFormat.RGBAFloat:TextureFormat.RGBA32,false,true);
            if(opt.height)level=new Texture2D(w,h,TextureFormat.RGBAFloat,false,true);
            // Keep full-size captures bit-exact. Other resolutions sample the same grid UVs
            // for every channel. Mesh heights above always use the full simulation surface.
            if(opt.HasMaps){
                int sw=state.width,sh=state.height;
                var vf=flow&&!opt.png?flow.GetPixelData<Color>(0):default;
                var vp=flow&&opt.png?flow.GetPixelData<Color32>(0):default;
                var af=foam&&opt.foamEXR?foam.GetPixelData<Color>(0):default;
                var ap=foam&&!opt.foamEXR?foam.GetPixelData<Color32>(0):default;
                var hf=level?level.GetPixelData<Color>(0):default;
                for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                    int id=y*w+x;
                    float u=(x+.5f)/w,v=(y+.5f)/h;
                    if(opt.flow||opt.foam){
                        Color c=native?cells[id]:Sample(cells,sw,sh,u,v);
                        if(opt.flow){
                            if(opt.png)vp[id]=new Color((128+c.g*31.75f)/255,(128+c.b*31.75f)/255,c.r/8,1);
                            else vf[id]=new Color(c.g,c.b,c.r,1);
                        }
                        if(opt.foam){
                            var maskValue=new Color(c.a,c.a,c.a,1);
                            if(opt.foamEXR)af[id]=maskValue;else ap[id]=maskValue;
                        }
                    }
                    if(opt.height){
                        float a=(native?heights[id]:Sample(heights,sw,sh,u,v)).r;
                        hf[id]=new Color(a,a,a,1);
                    }
                }
            }
            Texture2D fm=flow?SaveMap(flow,basePath+"_Flow"+(opt.png?".png":".exr"),!opt.png):null;
            Texture2D mask=foam?SaveMap(foam,basePath+"_Foam"+(opt.foamEXR?".exr":".png"),opt.foamEXR):null;
            if(level)SaveMap(level,basePath+"_Height.exr",true);
            if(opt.prefab && sheet && opt.meshType!=1 && fm && mask){
                var mat=new Material(r.GetComponent<MeshRenderer>().sharedMaterial){shader=Shader.Find("StoneRun/Baked Stream")};
                mat.SetTexture("_BakedFlow",fm);mat.SetTexture("_BakedFoam",mask);mat.SetVector("_BakeSize",size);
                mat.SetFloat("_Encoded",opt.png?1:0);mat.SetFloat("_Phase",phase);mat.SetFloat("_Speed",r.surfaceSpeed*r.flowSpeed);
                AssetDatabase.CreateAsset(mat,basePath+".mat");
                var go=new GameObject(prefix);
                try{
                    go.transform.SetPositionAndRotation(r.transform.position,r.transform.rotation);go.transform.localScale=r.transform.lossyScale;
                    go.AddComponent<MeshFilter>().sharedMesh=sheet;var mr=go.AddComponent<MeshRenderer>();mr.sharedMaterial=mat;mr.shadowCastingMode=ShadowCastingMode.Off;
                    bakedPrefab=PrefabUtility.SaveAsPrefabAsset(go,basePath+".prefab");
                    if(!bakedPrefab)throw new Exception("Prefab 保存失败。");
                }finally{Object.DestroyImmediate(go);}
            }
            var meta=new Metadata{bedGuid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(r.bed)),name=r.name,extent=extent,position=r.transform.position,rotation=r.transform.rotation,scale=r.transform.lossyScale,
                width=w,heightPixels=h,ticks=(long)tick,seconds=tick/360.0,phase=phase,
                flow=opt.png?"RG = (local XZ m/s * 31.75 + 128) / 255, B = depth / 8":"RG = local XZ m/s, B = depth in metres"};
            File.WriteAllText(basePath+".json",JsonUtility.ToJson(meta,true));AssetDatabase.ImportAsset(basePath+".json");
            return dir;
        }finally{
            foreach(var o in new Object[]{surf,raw,flow,foam,level,sheet})if(o&&!EditorUtility.IsPersistent(o))Object.DestroyImmediate(o);
        }
    }
}
}
