using UnityEngine;
namespace StoneRun {
public sealed partial class StoneRunRiver {
    [Header("Drift  [3]")]
    [Tooltip("漂流速度倍率。漂流会采样局部流速，并沿河床较深的通道避开石群。")]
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
    Vector2 sampledFlow;
    float[] route;
    float driftVelocity,heading;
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
        route=null;sampledFlow=Vector2.zero;driftVelocity=0;
        if(shapedBed||DriftMode)ReturnUpstream();
    }
    // Find a downstream corridor once per bed. Penalize shallow cells and narrow rock gaps.
    void BuildRoute(){
        // The guide only chooses a corridor. Collision, buoyancy and flow use full resolution.
        int stride=shapedBed && bed.width>1024 ? 4 : 1;
        int w=bed.width/stride,h=bed.height/stride;
        Color[] map;
        if(stride==1)map=ActiveBed.GetPixels();
        else{
            map=new Color[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                map[y*w+x]=bed.GetPixelBilinear((x+.5f)/w,(y+.5f)/h);
        }
        int margin=Mathf.CeilToInt(ballRadius*w/Extent.x)+1;
        var cost=new float[w];var next=new float[w];var parent=new int[w*h];
        for(int y=0;y<h;y++){
            float z=((y+.5f)/h-.5f)*Extent.y;
            for(int x=0;x<w;x++){
                int i=y*w+x;float depth=(shapedBed?map[i].b:.245f-.032f*z)-map[i].r;
                float clear=depth;
                for(int j=-margin;j<=margin;j++){
                    int m=y*w+Mathf.Clamp(x+j,0,w-1);
                    clear=Mathf.Min(clear,(shapedBed?map[m].b:.245f-.032f*z)-map[m].r);
                }
                float best=float.PositiveInfinity;
                for(int k=Mathf.Max(0,x-3);k<=Mathf.Min(w-1,x+3);k++){
                    float val=cost[k]+.12f*(k-x)*(k-x);
                    if(val<best){best=val;parent[i]=k;}
                }
                next[x]=best+Mathf.Max(0,.07f-clear)*12+Mathf.Max(0,.12f-depth)*60
                    +.07f/Mathf.Max(.035f,clear)+.01f*Mathf.Abs(x-w*.5f)/w;
            }
            var tmp=cost;cost=next;next=tmp;
        }
        int col=0;for(int i=1;i<w;i++)if(cost[i]<cost[col])col=i;
        route=new float[h];
        for(int y=h-1;y>=0;y--){route[y]=((col+.5f)/w-.5f)*Extent.x;col=parent[y*w+col];}
    }
    float RouteX(float z){
        float r=Mathf.Clamp((z/Extent.y+.5f)*route.Length-.5f,0,route.Length-1);
        int k=(int)r;return Mathf.Lerp(route[k],route[Mathf.Min(k+1,route.Length-1)],r-k);
    }
    Vector2 Downstream(float z,float d)=>new Vector2(RouteX(z+d)-RouteX(z-d),2*d).normalized;
    void ReturnUpstream(){
        if(route==null)BuildRoute();
        float z=-Extent.y*.5f+(shapedBed?3f:1f);
        ballPos=new Vector2(RouteX(z),z);sampledY=RestLevel(ballPos);
        altitude=0;sampledFlow=Vector2.zero;StopJump();ballForce=Vector4.zero;
    }
    public void SelectMode(int mode){
        bool wasDrifting=DriftMode;
        ballMode=mode!=1;driftMode=mode==3;
        if(DriftMode&&!wasDrifting&&bed){
            if(route==null)BuildRoute();
            altitude=0;driftVelocity=0;
            if(ballPos.y>Extent.y*.5f-.6f)ReturnUpstream();
        }
        SetViewMode();
        if(DriftMode&&!wasDrifting&&view){
            var dir=Downstream(ballPos.y,1.4f);
            heading=Mathf.Atan2(dir.x,dir.y)*Mathf.Rad2Deg;
            view.transform.rotation=Quaternion.Euler(followPitch,transform.eulerAngles.y+heading,0);
        }
    }
    void Drift(float dt,Vector2 steering){
        if(!DriftMode||!view||!bed||dt<=0)return;
        if(route==null)BuildRoute();
        if(!simulate){MoveBall(ballPos+steering*dt,dt);return;}
        if(ballPos.y>=Extent.y*.5f-Mathf.Max(.4f,ballRadius+.05f))ReturnUpstream();
        Vector2 dir=Downstream(ballPos.y,.22f);
        float speed=Mathf.Max(.72f,Vector2.Dot(sampledFlow,dir));
        driftVelocity=Mathf.Lerp(driftVelocity,speed,1-Mathf.Exp(-4*dt));
        // Give upstream input enough authority to paddle against even fast currents.
        float brake=Mathf.Clamp01(-Vector2.Dot(steering,dir)/Mathf.Max(.01f,ballSpeed));
        float travel=driftVelocity*dt*driftSpeed*flowSpeed*(1-brake);
        float z=ballPos.y+dir.y*travel;
        float x=RouteX(z);
        // Carry the sphere with the sampled current, and ease it back towards the corridor.
        float offset=ballPos.x-RouteX(ballPos.y);
        float crossFlow=sampledFlow.x*dir.y-sampledFlow.y*dir.x;
        float want=x+Mathf.Clamp(crossFlow*.085f,-ballRadius,ballRadius);
        float carried=x+offset;
        // Suspend centering while steering. Release eases back without snapping to the guide.
        float assist=1-Mathf.Clamp01(steering.magnitude/Mathf.Max(.01f,ballSpeed));
        x=Mathf.MoveTowards(carried,want,dt*assist*Mathf.Min(ballSpeed,1.3f+Mathf.Abs(offset)*2));
        MoveBall(new Vector2(x,z)+steering*dt,dt);
        Vector2 look=Downstream(ballPos.y+.75f,.8f);
        float yaw=Mathf.Atan2(look.x,look.y)*Mathf.Rad2Deg;
        float delta=Mathf.DeltaAngle(heading,yaw)*(1-Mathf.Exp(-3*dt));
        heading+=delta;
        view.transform.Rotate(Vector3.up,delta,Space.World);
    }
}
}
