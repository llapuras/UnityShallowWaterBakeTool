using UnityEngine;
using UnityEngine.Rendering;

namespace StoneRun {
[ExecuteAlways, RequireComponent(typeof(MeshRenderer), typeof(MeshFilter))]
public sealed partial class StoneRunRiver : MonoBehaviour {
    public ComputeShader solver;
    public Texture2D bed;
    // Optional dynamic collision supplied by a scene component. Keep the serialized bed immutable.
    internal System.Action RefreshBed;
    internal bool CapturingStone;
    Texture2D movingBed;
    Texture2D ActiveBed=>movingBed?movingBed:bed;
    internal void UseBed(Texture2D map){
        movingBed=map;
    }
    public Camera view;
    [HideInInspector] public Shader ballShader;
    [Range(.35f,1.6f)] public float supply=1;
    [Tooltip("供水正弦波动幅度。0 保持原始 Supply，0.5 在原值的 50% 到 150% 之间变化。")]
    [Range(0f,1f)] public float supplySineStrength=0f;
    [Tooltip("供水波动一整轮的模拟秒数。实际播放速度跟随 Flow Speed。")]
    [Range(.5f,30f)] public float supplySinePeriod=6f;
    [Range(.002f,.15f)] public float friction=.021f;
    [Range(0,10)] public float foamGain=3.4f;
    [Range(.1f,4)] public float foamDecay=1.35f;
    public bool simulate=true;
    [Header("Flow timing")]
    [Tooltip("河流模拟倍率。只加快水位、流动和浮沫的时间，不影响小球、跳跃和相机。")]
    [Range(.25f,4f)] public float flowSpeed=2f;
    [Tooltip("水面微波和泡沫纹理相对模拟的播放倍率，不改变水量或浮沫遮罩。")]
    [Range(0f,3f)] public float surfaceSpeed=1.25f;
    [Tooltip("按倍率调节每帧计算上限，目标是在 24 FPS 及以上保持所选水速。关闭后使用 Max Ticks 硬上限。")]
    public bool autoTickBudget=true;
    [Range(1,64)] public int maxTicks=8;
    public const float Dt=1f/360;
    RenderTexture read,write,surface,level,nextLevel;
    MaterialPropertyBlock props;
    int init,advance,extend,finish;
    ComputeBuffer riverTiles;
    // Skip only 8x8 blocks wholly outside the baked water sheet. Rocks inside stay active.
    void BindRiverTiles(){
        if(!shapedBed || bed.format!=TextureFormat.RGBAFloat || !bed.isReadable)return;
        var pixels=bed.GetPixelData<Color>(0);
        var tiles=new System.Collections.Generic.List<Vector2Int>();
        for(int y=0;y<bed.height;y+=8)for(int x=0;x<bed.width;x+=8){
            bool active=false;
            for(int j=0;j<8&&!active;j++)for(int i=0;i<8;i++)
                if(pixels[(y+j)*bed.width+x+i].a<100f){active=true;break;}
            if(active)tiles.Add(new Vector2Int(x,y));
        }
        if(tiles.Count==0)return;
        riverTiles=new ComputeBuffer(tiles.Count,8);
        riverTiles.SetData(tiles);
        advance=solver.FindKernel("AdvanceChannel");
    }
    bool first;
    float elapsed;
    double tickRemainder;
    double supplyPhase;
    public float CurrentSupply {get;private set;}
    public ulong CompletedTicks {get;private set;}
    Vector4 impulse;
    RenderTexture Allocate(string label,RenderTextureFormat format=RenderTextureFormat.ARGBFloat) {
        var rt=new RenderTexture(bed.width,bed.height,0,format,RenderTextureReadWrite.Linear){
            name=label,enableRandomWrite=true,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave
        };
        rt.Create(); return rt;
    }
    // The comparison child is a standalone baked prefab. In the same session
    // keep the simulation buffers resident so returning to live never rewinds.
    [HideInInspector] public GameObject comparisonSurface;
    public bool ShowingBake=>comparisonSurface && comparisonSurface.activeSelf &&
        comparisonSurface.transform.parent==transform;
    bool comparisonApplied;
    public void SyncComparison(){
        comparisonApplied=ShowingBake;
        GetComponent<MeshRenderer>().forceRenderingOff=comparisonApplied;
        if(ballObject)ballObject.SetActive(!comparisonApplied && ballMode);
        dragging=false;
        if(!comparisonApplied && isActiveAndEnabled && (!read||!read.IsCreated()))ResetStream();
    }
    void OnEnable(){
        if(Application.isPlaying && !view)view=Camera.main;
        SyncComparison();
    }
    void OnDisable(){DisposeBall();Release();}
    void Release(){
        ReleaseCurrent();
        if(riverTiles!=null){riverTiles.Release();riverTiles=null;}
        foreach(var rt in new[]{read,write,surface,level,nextLevel}) if(rt){
            rt.Release();if(Application.isPlaying) Destroy(rt);else DestroyImmediate(rt);
        }
        read=write=surface=level=nextLevel=null;
    }
    [ContextMenu("Reset Stream")]
    public void ResetStream(){
        Release();
        if(ShowingBake || !solver || !bed || !SystemInfo.supportsComputeShaders)return;
        init=solver.FindKernel("Initialize");advance=solver.FindKernel("Advance");finish=solver.FindKernel("Surface");
        read=Allocate("Stream state A");write=Allocate("Stream state B");surface=Allocate("Stream surface");
        extend=solver.FindKernel("Extend");
        level=Allocate("Water level A",RenderTextureFormat.RFloat);
        nextLevel=Allocate("Water level B",RenderTextureFormat.RFloat);
        ResetDrift();first=true;supplyPhase=0;StopJump();
        awaitingHeight=false;elapsed=0;tickRemainder=0;CompletedTicks=0;impulse=Vector4.zero;
        props=new MaterialPropertyBlock();
        BindRiverTiles();
        Bind();Run(init,read);
        if(riverTiles!=null)Run(init,write);
        Step(0);
    }
    void Bind(){
        RefreshBed?.Invoke();
        solver.SetVector("_Size",new Vector4(bed.width,bed.height,Extent.x/bed.width,TickSeconds));
        solver.SetInt("_Shaped",shapedBed?1:0);
        if(riverTiles!=null){
            solver.SetBuffer(advance,"_Tiles",riverTiles);
            solver.SetInt("_TileCount",riverTiles.count);
        }
        CurrentSupply=supply;
        solver.SetFloat("_Supply",CurrentSupply);solver.SetFloat("_Friction",friction);
        solver.SetFloat("_FoamGain",foamGain);solver.SetFloat("_Decay",foamDecay);
        solver.SetVector("_Splash",ballMode && pulseSeconds>0 ? landing : impulse);
        solver.SetVector("_Ball",ballForce);
        float submerged=contactRadius/Mathf.Max(.001f,ballRadius);
        solver.SetFloat("_Radius",ballMode ? wakeRadius*submerged : 0f);
        solver.SetFloat("_PushStrength",pushStrength);
        solver.SetFloat("_PointerRadius",ballMode ? .48f : pointerRadius);
    }
    void Run(int k,RenderTexture dest) {
        if(k!=finish)solver.SetTexture(k,"_Bed",ActiveBed);
        if(k!=init)solver.SetTexture(k,"_Read",read);
        solver.SetTexture(k,"_Write",dest);
        if(k==advance && riverTiles!=null){
            solver.Dispatch(k,256,(riverTiles.count+255)/256,1);
        }else solver.Dispatch(k,bed.width/8,bed.height/8,1);
    }
    public void Step(int ticks){
        if(comparisonApplied || !read)return;
        Bind();
        // Use solver time, independent of render FPS and the texture animation clock.
        float amplitude=Mathf.Clamp01(supplySineStrength);
        double cyclesPerTick=1.0/(TickRate*Mathf.Max(.5f,supplySinePeriod));
        if(amplitude==0f)supplyPhase=0;
        for(int i=0;i<ticks;i++){
            if(amplitude>0f){
                CurrentSupply=supply*(1f+amplitude*Mathf.Sin((float)(supplyPhase*2.0*System.Math.PI)));
                solver.SetFloat("_Supply",CurrentSupply);
                supplyPhase+=cyclesPerTick;
                if(supplyPhase>=1.0)supplyPhase-=1.0;
            }
            Run(advance,write);
            if(pulseSeconds>0){
                pulseSeconds-=TickSeconds;
                if(pulseSeconds<=0)solver.SetVector("_Splash",impulse);
            }
            var swap=read;read=write;write=swap;
        }
        CompletedTicks+=(ulong)ticks;
        elapsed+=ticks*TickSeconds*surfaceSpeed;
        // Only the render surface is extended into dry cells.
        solver.SetInt("_First",first?1:0);
        solver.SetTexture(extend,"_Level",level);
        solver.SetTexture(extend,"_NextLevel",nextLevel);
        solver.SetTexture(extend,"_Bed",ActiveBed);
        solver.SetTexture(extend,"_Read",read);
        solver.Dispatch(extend,bed.width/8,bed.height/8,1);
        var tmp=level;level=nextLevel;nextLevel=tmp;
        first=false;
        solver.SetTexture(finish,"_Level",level);
        Run(finish,surface);
        props.SetTexture("_State",read);props.SetTexture("_Surface",surface);
        props.SetFloat("_StreamTime",elapsed);
        props.SetFloat("_StreamRate",surfaceSpeed*flowSpeed);
        props.SetVector("_RiverExtent",new Vector4(Extent.x,Extent.y,shapedBed?1f:0f,0));
        GetComponent<MeshRenderer>().SetPropertyBlock(props);
    }
    [Header("Mouse camera")]
    public bool cameraControls=true;
    [Range(.03f,.6f)] public float orbitSensitivity=.19f;
    [Range(.02f,.32f)] public float zoomSensitivity=.13f;
    [Range(1,8)] public float followDistance=3.2f;
    [Range(10,70)] public float followPitch=28f;
    Camera activeView;
    Vector3 homePosition, pivot, previousPointer;
    Quaternion homeRotation;
    Vector3 savedPivot, followOffset;
    Quaternion savedRotation;
    float savedRadius,radius;
    bool dragging,following;

    void ResetView(){
        Transform t=view.transform;
        t.SetPositionAndRotation(homePosition,homeRotation);
        radius=Mathf.Max(.4f,Vector3.Dot(new Vector3(.05f,.32f,0)-homePosition,t.forward));
        pivot=homePosition+t.forward*radius;
        dragging=false;
    }
    void ResetFollow(){
        radius=followDistance;
        followOffset=Vector3.zero;
        view.transform.rotation=Quaternion.Euler(followPitch,transform.eulerAngles.y,0);
        dragging=false;
    }
    void SetViewMode(){
        if(!view)return;
        Transform t=view.transform;
        if(activeView!=view){
            activeView=view;homePosition=t.position;homeRotation=t.rotation;
            following=false;ResetView();
        }
        if(ballMode==following)return;
        if(ballMode){
            savedPivot=pivot;savedRadius=radius;savedRotation=t.rotation;
            ResetFollow();
        }else{
            StopJump();
            pivot=savedPivot;radius=savedRadius;t.rotation=savedRotation;
            t.position=pivot-t.forward*radius;dragging=false;
        }
        following=ballMode;
    }

    // The keyboard never translates the camera. In follow mode, middle-drag
    // shifts the framing relative to the sphere instead of detaching the view.
    public void Navigate(Vector2 orbitPixels,Vector2 panPixels,float wheel){
        if(!view)return;
        SetViewMode();
        Transform t=view.transform;
        if(orbitPixels.sqrMagnitude>0){
            Vector3 e=t.eulerAngles;
            float pitch=Mathf.Clamp(Mathf.DeltaAngle(0,e.x)-orbitPixels.y*orbitSensitivity,3f,88f);
            t.rotation=Quaternion.Euler(pitch,e.y+orbitPixels.x*orbitSensitivity,0);
        }
        float metresPerPixel=2f*radius*Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad)/Mathf.Max(1,view.pixelHeight);
        Vector3 pan=-(panPixels.x*t.right+panPixels.y*t.up)*metresPerPixel;
        radius=Mathf.Clamp(radius*Mathf.Exp(-wheel*zoomSensitivity),following?ballRadius*2.8f:.22f,shapedBed?190f:32f);
        if(following && ballObject){
            followOffset=Vector3.ClampMagnitude(followOffset+pan,radius*.32f);
            pivot=ballObject.transform.position+Vector3.up*(ballRadius*.7f-.42f*jumpOffset)+followOffset;
        }else pivot+=pan;
        t.position=pivot-t.forward*radius;
    }

    void LateUpdate(){
        if(comparisonApplied || !Application.isPlaying || !view)return;
        SetViewMode();
        bool mouseEnabled=cameraControls && Application.isFocused;
        if(mouseEnabled && Input.GetKeyDown(KeyCode.Home)){
            if(following)ResetFollow();else ResetView();
        }
        Vector3 mouse=Input.mousePosition;
        bool orbit=mouseEnabled && Input.GetMouseButton(1),pan=mouseEnabled && Input.GetMouseButton(2);
        Vector2 delta=dragging ? (Vector2)(mouse-previousPointer) : Vector2.zero;
        previousPointer=mouse;dragging=orbit||pan;
        if(following || dragging || (mouseEnabled && Input.mouseScrollDelta.y!=0))
            Navigate(orbit?delta:Vector2.zero,pan?delta:Vector2.zero,mouseEnabled?Input.mouseScrollDelta.y:0);
    }


    [Header("Water interaction")]
    public bool ballMode;
    [Range(.09f,.48f)] public float ballRadius=.205f;
    [Range(.5f,6f)] public float ballSpeed=3.8f;
    [Tooltip("小球推水的最大半径（米），与球体显示尺寸独立。球离水时自动收缩。")]
    [Range(.04f,.8f)] public float wakeRadius=.19f;
    [Tooltip("移动与挡水产生的推力倍率。设为 0 可关闭推水，跳跃落水仍有涟漪。")]
    [Range(0,1.5f)] public float pushStrength=.34f;
    [Tooltip("指尖点水的扰动半径（米），与小球范围独立。")]
    [Range(.06f,1.2f)] public float pointerRadius=.33f;
    GameObject ballObject;
    Material ballMaterial;
    Vector2 ballPos=new Vector2(1.15f,-.85f);
    Vector4 ballForce;
    float sampledY=.27f;
    bool awaitingHeight,uiPress;
    Rect Panel=>new Rect(14,14,DropFruit!=null?446:336,46);
    void OnGUI(){
        if(comparisonApplied || !Application.isPlaying)return;
        var old=GUI.backgroundColor;
        GUI.Box(Panel,GUIContent.none);
        GUI.backgroundColor=ballMode||FruitMode?Color.white:new Color(.31f,.92f,.94f);
        if(GUI.Button(new Rect(20,20,104,34),"Pointer  [1]"))SelectMode(1);
        GUI.backgroundColor=ballMode&&!driftMode?new Color(1,.62f,.26f):Color.white;
        if(GUI.Button(new Rect(130,20,104,34),"Ball  [2]"))SelectMode(2);
        GUI.backgroundColor=ballMode&&driftMode?new Color(.25f,.83f,1f):Color.white;
        if(GUI.Button(new Rect(240,20,104,34),"Drift  [3]"))SelectMode(3);
        if(DropFruit!=null){
            GUI.backgroundColor=FruitMode?new Color(.62f,.92f,.38f):Color.white;
            if(GUI.Button(new Rect(350,20,104,34),"Fruit  [4]"))SelectMode(4);
        }
        GUI.backgroundColor=old;
    }
    void DisposeBall(){
        if(ballObject){if(Application.isPlaying)Destroy(ballObject);else DestroyImmediate(ballObject);}
        if(ballMaterial){if(Application.isPlaying)Destroy(ballMaterial);else DestroyImmediate(ballMaterial);}
        ballObject=null;ballMaterial=null;awaitingHeight=false;
    }
    void CreateBall(){
        ballObject=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ballObject.name="Stone Run | moving sphere";
        ballObject.hideFlags=HideFlags.DontSave;
        ballObject.transform.SetParent(transform,false);
        ballObject.GetComponent<Collider>().enabled=false;
        ballMaterial=new Material(ballShader ? ballShader : Shader.Find("Universal Render Pipeline/Lit")){hideFlags=HideFlags.DontSave};
        ballMaterial.SetColor("_BaseColor",new Color(1f,.34f,.054f));
        ballMaterial.SetFloat("_Smoothness",.36f);
        ballObject.GetComponent<MeshRenderer>().sharedMaterial=ballMaterial;
    }
    void SampleLevel(){
        if(awaitingHeight || !SystemInfo.supportsAsyncGPUReadback)return;
        int x=Mathf.Clamp((int)((ballPos.x/Extent.x+.5f)*bed.width),0,bed.width-1);
        int y=Mathf.Clamp((int)((ballPos.y/Extent.y+.5f)*bed.height),0,bed.height-1);
        awaitingHeight=true;
        var src=surface;
        AsyncGPUReadback.Request(src,0,x,1,y,1,0,1,request=>{
            if(!this || src!=surface)return;
            awaitingHeight=false;
            if(!request.hasError){
                Vector4 sample=request.GetData<Vector4>()[0];
                if(!DriftMode)sampledY=sample.x;
            }
        });
    }
    // Input is camera-relative. Up/down adjusts the sphere's clearance over
    // the moving free surface. No force is applied when the ball is airborne.
    [Range(.3f,5)] public float liftSpeed=1.7f;
    [Range(.15f,2.5f)] public float jumpHeight=.86f;
    const float Gravity=9.81f;
    float altitude,contactRadius,jumpOffset,jumpVelocity;
    bool jumping,enteredWater;
    Vector4 landing;
    float pulseSeconds;

    public void Jump(){
        if(!ballMode || jumping)return;
        jumping=true;enteredWater=false;
        jumpVelocity=Mathf.Sqrt(2f*Gravity*jumpHeight);
    }
    void StopJump(){
        jumping=false;enteredWater=false;
        jumpOffset=jumpVelocity=pulseSeconds=0;
        landing=Vector4.zero;
    }
    public void DriveBall(Vector3 axes,float dt){
        if(!view || !ballMode)return;
        SetViewMode();
        Vector3 forward=Vector3.ProjectOnPlane(view.transform.forward,transform.up).normalized;
        Vector3 right=Vector3.Cross(transform.up,forward).normalized;
        Vector3 dir=transform.InverseTransformDirection(forward*axes.z+right*axes.x);
        altitude=Mathf.Clamp(altitude+axes.y*liftSpeed*dt,-.9f,6f);
        var steering=new Vector2(dir.x,dir.z)*ballSpeed;
        if(DriftMode)Drift(dt,steering);
        else MoveBall(ballPos+steering*dt,dt);
    }

    void MoveBall(Vector2 target,float dt){
        Vector2 old=ballPos;
        Vector2 limit=Extent*.5f-Vector2.one*Mathf.Max(.3f,ballRadius);
        ballPos=Vector2.Max(-limit,Vector2.Min(limit,target));
        Vector2 velocity=(ballPos-old)/Mathf.Max(.0001f,dt);
        ballForce=new Vector4(ballPos.x,ballPos.y,velocity.x,velocity.y);
        if(!ballObject)CreateBall();
        ballObject.SetActive(true);
        float level=DriftMode||SystemInfo.supportsAsyncGPUReadback?sampledY:RestLevel(ballPos);
        float floor=ActiveBed.isReadable?ActiveBed.GetPixelBilinear(.5f+ballPos.x/Extent.x,.5f+ballPos.y/Extent.y).r:-10f;
        float y=Mathf.Max(floor+ballRadius,level+ballRadius*.22f+altitude);
        altitude=Mathf.Max(altitude,Mathf.Min(0,floor+ballRadius*.78f-level));
        if(jumping){
            jumpOffset+=jumpVelocity*dt-.5f*Gravity*dt*dt;
            jumpVelocity-=Gravity*dt;
            if(jumpVelocity<0 && !enteredWater && y+Mathf.Max(0,jumpOffset)-ballRadius<=level && floor<level-.01f){
                enteredWater=true;
                landing=new Vector4(ballPos.x,ballPos.y,Mathf.Min(560,-jumpVelocity*110),0);
                pulseSeconds=.075f;
            }
            if(jumpOffset<=0 && jumpVelocity<0){jumpOffset=jumpVelocity=0;jumping=false;}
            y+=jumpOffset;
        }
        float above=Mathf.Clamp01((y-level)/ballRadius);
        contactRadius=ballRadius*Mathf.Sqrt(1-above*above);
        ballObject.transform.localPosition=new Vector3(ballPos.x,y,ballPos.y);
        ballObject.transform.localScale=Vector3.one*(ballRadius*2f);
        if(!DriftMode)SampleLevel();
    }
    static float Axis(KeyCode plus,KeyCode minus){
        return (Input.GetKey(plus)?1:0)-(Input.GetKey(minus)?1:0);
    }
    void Update(){
        if(ShowingBake!=comparisonApplied)SyncComparison();
        if(comparisonApplied || !Application.isPlaying || !read)return;
        if(Input.GetKeyDown(KeyCode.Alpha1))SelectMode(1);
        if(Input.GetKeyDown(KeyCode.Alpha2))SelectMode(2);
        if(Input.GetKeyDown(KeyCode.Alpha3))SelectMode(3);
        if(Input.GetKeyDown(KeyCode.Alpha4))SelectMode(4);
        SetViewMode();
        Vector3 mouse=Input.mousePosition;
        bool overPanel=Panel.Contains(new Vector2(mouse.x,Screen.height-mouse.y));
        if(Input.GetMouseButtonDown(0))uiPress=overPanel;
        impulse=Vector4.zero;
        if(ballMode){
            if(Application.isFocused && Input.GetKeyDown(KeyCode.Space))Jump();
            Vector3 axes=new Vector3(Axis(KeyCode.D,KeyCode.A),Axis(KeyCode.R,KeyCode.F),Axis(KeyCode.W,KeyCode.S));
            DriveBall(Application.isFocused?Vector3.ClampMagnitude(axes,1):Vector3.zero,Mathf.Min(Time.deltaTime,.05f));
        }else{
            if(ballObject && ballObject.activeSelf)ballObject.SetActive(false);
            if(FruitMode){
                if(view && Application.isFocused && !overPanel && Input.GetMouseButtonDown(0) &&
                   view.pixelRect.Contains(mouse) && !Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift))
                    DropFruit?.Invoke(view.ScreenPointToRay(mouse));
            }else if(view && Input.GetMouseButton(0) && !uiPress && !overPanel && view.pixelRect.Contains(mouse)){
                var worldRay=view.ScreenPointToRay(mouse);
                var ray=new Ray(transform.InverseTransformPoint(worldRay.origin),transform.InverseTransformVector(worldRay.direction));
                if(PickSurface(ray,out float dist)){
                    var hit=ray.GetPoint(dist);impulse=new Vector4(hit.x,hit.z,210,0);
                }
            }
        }
        AdvanceTime(Time.deltaTime);
    }

    // Keep the CFL-safe step fixed. Limit backlog on hitches, preserving fractional ticks.
    public void AdvanceTime(float seconds){
        if(comparisonApplied || !simulate || !read || seconds<=0)return;
        float rate=Mathf.Clamp(flowSpeed,.25f,4f);
        int budget=autoTickBudget ? Mathf.CeilToInt(TickRate*rate/24f) : Mathf.Clamp(maxTicks,1,64);
        tickRemainder+=(double)seconds*TickRate*rate;
        int due=(int)tickRemainder;
        tickRemainder-=due;
        if(due>0)Step(Mathf.Min(due,budget));
    }
}
}
