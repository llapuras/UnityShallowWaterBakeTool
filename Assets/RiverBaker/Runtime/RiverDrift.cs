using UnityEngine;
namespace StoneRun {
public sealed partial class StoneRunRiver {
    [Header("Drift  [3]")]
    [Tooltip("漂流速度倍率。漂流会采样局部流速，保留横流、回流和滞流。")]
    [Range(.25f,3f)] public float driftSpeed=1f;
    [Tooltip("开启后使用大河道贴图的水位及方向，并按实际米制尺寸映射交互。")]
    public bool shapedBed;
    public Vector2 riverExtent=new Vector2(48,144);
    public bool DriftMode=>ballMode && driftMode;
    public Vector2 BallPosition=>ballPos;
    Vector2 Extent=>shapedBed ? riverExtent : new Vector2(10,20);
    const int TickRate=360;
    float TickSeconds=>1f/TickRate;
    bool driftMode;
    Vector2 driftVelocity;
    float heading;
    float RestLevel(Vector2 p)=>shapedBed ? bed.GetPixelBilinear(.5f+p.x/Extent.x,.5f+p.y/Extent.y).b : .245f-p.y*.032f;
    bool PickSurface(Ray ray,out float distance){
        if(!shapedBed)return new Plane(new Vector3(0,1,.032f),new Vector3(0,.24f,0)).Raycast(ray,out distance);
        distance=0;
        var box=new Bounds(Vector3.zero,new Vector3(Extent.x,28,Extent.y));
        if(!box.IntersectRay(ray,out float entry))return false;
        for(float t=entry;t<entry+Extent.magnitude+30;t+=.18f){
            var p=ray.GetPoint(t);
            if(Mathf.Abs(p.x)>Extent.x*.5f+.001f||Mathf.Abs(p.z)>Extent.y*.5f+.001f)break;
            if(p.y>RestLevel(new Vector2(p.x,p.z)))continue;
            float a=Mathf.Max(0,t-.18f),b=t;
            for(int j=0;j<6;j++){
                float m=(a+b)*.5f;p=ray.GetPoint(m);
                if(p.y>RestLevel(new Vector2(p.x,p.z)))a=m;else b=m;
            }
            distance=b;return true;
        }
        return false;
    }
    void ResetDrift(){
        driftVelocity=Vector2.zero;
        if(shapedBed||DriftMode)ReturnUpstream();
    }

    void ReturnUpstream(){
        float z=-Extent.y*.5f+(shapedBed?3f:1f);
        Vector2 best=new Vector2(0,z);
        float deepest=float.NegativeInfinity;
        // Choose only the restart position at the inlet.
        for(int x=0;x<bed.width;x++){
            var p=new Vector2(((x+.5f)/bed.width-.5f)*Extent.x,z);
            var cell=ActiveBed.GetPixelBilinear((x+.5f)/bed.width,z/Extent.y+.5f);
            if(shapedBed && cell.a>=100f)continue;
            float depth=RestLevel(p)-cell.r;
            if(depth>deepest){deepest=depth;best=p;}
        }
        ballPos=best;sampledY=RestLevel(best);altitude=0;
        driftVelocity=Vector2.zero;StopJump();ballForce=Vector4.zero;
    }

    internal System.Action<Ray> DropFruit;
    internal bool FruitMode { get; private set; }
    public void SelectMode(int mode){
        if(mode<1 || mode>4 || (mode==4 && DropFruit==null))return;
        bool wasDrifting=DriftMode;
        FruitMode=mode==4;ballMode=mode==2 || mode==3;driftMode=mode==3;
        SetViewMode();
        if(DriftMode&&!wasDrifting&&bed){
            if(ballPos.y>=Extent.y*.5f-Mathf.Max(.3f,ballRadius)-.005f ||
                WaterClearance(ballPos)<=.012f)ReturnUpstream();
            altitude=0;driftVelocity=Vector2.zero;
            if(SampleCurrent(ballPos,out var field)){
                var velocity=new Vector2(field.g,field.b);
                heading=velocity.sqrMagnitude>.01f?Mathf.Atan2(velocity.x,velocity.y)*Mathf.Rad2Deg:0f;
                if(view)view.transform.rotation=Quaternion.Euler(followPitch,transform.eulerAngles.y+heading,0);
            }
        }
    }

    void Drift(float dt,Vector2 steering){
        if(!DriftMode||!view||!bed||dt<=0)return;
        if(ballPos.y>=Extent.y*.5f-Mathf.Max(.3f,ballRadius)-.005f)ReturnUpstream();
        Vector2 current=Vector2.zero;
        if(SampleCurrent(ballPos,out var field)){
            sampledY=field.r;
            if(simulate && field.a>.008f)current=new Vector2(field.g,field.b)*driftSpeed*flowSpeed;
        }
        driftVelocity=Vector2.Lerp(driftVelocity,current,1-Mathf.Exp(-5f*dt));
        Vector2 travel=(driftVelocity+steering)*dt;
        MoveBall(FloatTravel(ballPos,travel,ballRadius),dt);
        if(driftVelocity.sqrMagnitude<.04f)return;
        float yaw=Mathf.Atan2(driftVelocity.x,driftVelocity.y)*Mathf.Rad2Deg;
        float delta=Mathf.DeltaAngle(heading,yaw)*(1-Mathf.Exp(-3*dt));
        heading+=delta;
        view.transform.Rotate(Vector3.up,delta,Space.World);
    }
}
}
