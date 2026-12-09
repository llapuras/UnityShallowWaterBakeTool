using UnityEngine;
using UnityEngine.Rendering;

namespace StoneRun {
[ExecuteAlways, RequireComponent(typeof(MeshRenderer), typeof(MeshFilter))]
public sealed class StoneRunRiver : MonoBehaviour {
    public ComputeShader solver;
    public Texture2D bed;
    public bool shapedBed=true;
    public Vector2 riverExtent=new Vector2(10,20);
    Vector2 Extent=>shapedBed?riverExtent:new Vector2(10,20);
    const int TickRate=360;
    const float TickSeconds=Dt;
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
    [Tooltip("河流模拟倍率。只加快水位、流动和浮沫的时间。")]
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
    RenderTexture Allocate(string label,RenderTextureFormat format=RenderTextureFormat.ARGBFloat) {
        var rt=new RenderTexture(bed.width,bed.height,0,format,RenderTextureReadWrite.Linear){
            name=label,enableRandomWrite=true,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave
        };
        rt.Create(); return rt;
    }
    void OnEnable(){ResetStream();}
    void OnDisable(){Release();}
    void Release(){
        if(riverTiles!=null){riverTiles.Release();riverTiles=null;}
        foreach(var rt in new[]{read,write,surface,level,nextLevel}) if(rt){
            rt.Release();if(Application.isPlaying) Destroy(rt);else DestroyImmediate(rt);
        }
        read=write=surface=level=nextLevel=null;
    }
    [ContextMenu("Reset Stream")]
    public void ResetStream(){
        Release();
        if(!solver || !bed || !SystemInfo.supportsComputeShaders)return;
        init=solver.FindKernel("Initialize");advance=solver.FindKernel("Advance");finish=solver.FindKernel("Surface");
        read=Allocate("Stream state A");write=Allocate("Stream state B");surface=Allocate("Stream surface");
        extend=solver.FindKernel("Extend");
        level=Allocate("Water level A",RenderTextureFormat.RFloat);
        nextLevel=Allocate("Water level B",RenderTextureFormat.RFloat);
        first=true;supplyPhase=0;
        elapsed=0;tickRemainder=0;CompletedTicks=0;
        props=new MaterialPropertyBlock();
        BindRiverTiles();
        Bind();Run(init,read);
        if(riverTiles!=null)Run(init,write);
        Step(0);
    }
    void Bind(){
        solver.SetVector("_Size",new Vector4(bed.width,bed.height,Extent.x/bed.width,TickSeconds));
        solver.SetInt("_Shaped",shapedBed?1:0);
        if(riverTiles!=null){
            solver.SetBuffer(advance,"_Tiles",riverTiles);
            solver.SetInt("_TileCount",riverTiles.count);
        }
        CurrentSupply=supply;
        solver.SetFloat("_Supply",CurrentSupply);solver.SetFloat("_Friction",friction);
        solver.SetFloat("_FoamGain",foamGain);solver.SetFloat("_Decay",foamDecay);
    }
    void Run(int k,RenderTexture dest) {
        if(k!=finish)solver.SetTexture(k,"_Bed",bed);
        if(k!=init)solver.SetTexture(k,"_Read",read);
        solver.SetTexture(k,"_Write",dest);
        if(k==advance && riverTiles!=null){
            solver.Dispatch(k,256,(riverTiles.count+255)/256,1);
        }else solver.Dispatch(k,bed.width/8,bed.height/8,1);
    }
    public void Step(int ticks){
        if(!read)return;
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
            var swap=read;read=write;write=swap;
        }
        CompletedTicks+=(ulong)ticks;
        elapsed+=ticks*TickSeconds*surfaceSpeed;
        // Only the render surface is extended into dry cells.
        solver.SetInt("_First",first?1:0);
        solver.SetTexture(extend,"_Level",level);
        solver.SetTexture(extend,"_NextLevel",nextLevel);
        solver.SetTexture(extend,"_Bed",bed);
        solver.SetTexture(extend,"_Read",read);
        solver.Dispatch(extend,bed.width/8,bed.height/8,1);
        var tmp=level;level=nextLevel;nextLevel=tmp;
        first=false;
        solver.SetTexture(finish,"_Level",level);
        Run(finish,surface);
        props.SetTexture("_State",read);props.SetTexture("_Surface",surface);
        props.SetFloat("_StreamTime",elapsed);
        props.SetVector("_RiverExtent",new Vector4(Extent.x,Extent.y,shapedBed?1f:0f,0));
        GetComponent<MeshRenderer>().SetPropertyBlock(props);
    }
    void Update(){
        if(Application.isPlaying)AdvanceTime(Time.deltaTime);
    }
    // Keep the CFL-safe step fixed. Limit backlog on hitches, preserving fractional ticks.
    public void AdvanceTime(float seconds){
        if(!simulate || !read || seconds<=0)return;
        float rate=Mathf.Clamp(flowSpeed,.25f,4f);
        int budget=autoTickBudget ? Mathf.CeilToInt(TickRate*rate/24f) : Mathf.Clamp(maxTicks,1,64);
        tickRemainder+=(double)seconds*TickRate*rate;
        int due=(int)tickRemainder;
        tickRemainder-=due;
        if(due>0)Step(Mathf.Min(due,budget));
    }
}
}
