using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using Unity.Collections;
using static UnityEngine.Mathf;
namespace StoneRun.EditorTools {
public class RiverGeometry {
    public Vector3 origin;
    public Quaternion rotation;
    public Vector2 extent;
    public int w,h,rows,cols;
    public float dx,length;
    public Matrix4x4 world,local;
    public struct Row { public float x,y,width,slope,distance; }
    public Row[] samples;
    Vector3[] p;
    float[] width,slope;
    public RiverGeometry(RiverPath path){
        var knots=path.points;int n=knots.Count;
        if(n<2)throw new Exception("请先添加至少两个控制点。");
        dx=Max(.0390625f,path.spacing);
        p=new Vector3[n];width=new float[n];slope=new float[n];
        var first=path.transform.TransformPoint(knots[0].position);
        Vector3 axis=path.transform.TransformPoint(knots[n-1].position)-first;axis.y=0;
        if(axis.magnitude<.5f)throw new Exception("首尾水平距离至少需要 0.5 m。");
        float lo=-180,hi=180;
        for(int i=0;i<n;i++){
            p[i]=path.transform.TransformPoint(knots[i].position)-first;
            width[i]=Max(.25f,knots[i].width);
            if(i==0)continue;
            var d=p[i]-p[i-1];d.y=0;
            if(d.magnitude<.05f)throw new Exception("相邻控制点过近，请拉开距离。");
            float a=Vector3.SignedAngle(axis,d,Vector3.up);
            lo=Max(lo,a-87);hi=Min(hi,a+87);
        }
        if(hi<lo)throw new Exception("曲线折返超出单河段范围。请将回头弯拆成两段，保证每段沿下游方向前进。");
        rotation=Quaternion.AngleAxis(Clamp(0,lo,hi),Vector3.up)*Quaternion.LookRotation(axis);
        float low=0,high=0;
        for(int i=0;i<n;i++){
            p[i]=Quaternion.Inverse(rotation)*p[i];
            low=Min(low,p[i].y);high=Max(high,p[i].y);
            if(i>0 && p[i].z-p[i-1].z<.01f)throw new Exception("相邻点沿下游方向的间隔太小。");
        }
        for(int i=0;i<n;i++){
            var d=p[Min(i+1,n-1)]-p[Max(0,i-1)];
            slope[i]=d.x/d.z;
        }
        h=Max(8,CeilToInt(p[n-1].z/(dx*8))*8);
        if(h>SystemInfo.maxTextureSize)throw new Exception("河段太长，请增大网格间距。");
        float min=float.PositiveInfinity,max=float.NegativeInfinity;
        samples=new Row[h+1];
        for(int j=0;j<=h;j++){
            var r=At(j*dx);
            min=Min(min,r.x-r.width*.5f);max=Max(max,r.x+r.width*.5f);
            if(j>0)length+=new Vector2(r.x-samples[j-1].x,dx).magnitude;
            r.distance=length;samples[j]=r;
        }
        w=CeilToInt(((max-min)/dx+4)/8)*8;
        extent=new Vector2(w*dx,h*dx);
        var center=new Vector3((min+max)*.5f,(low+high)*.5f,extent.y*.5f);
        origin=first+rotation*center;
        world=Matrix4x4.TRS(origin,rotation,Vector3.one);local=world.inverse;
        for(int i=0;i<n;i++){p[i].x-=center.x;p[i].y-=center.y;}
        for(int j=0;j<=h;j++){samples[j].x-=center.x;samples[j].y-=center.y;}
        rows=CeilToInt(length/Max(.04f,path.along));cols=Clamp(path.across,2,512);
        if(w>SystemInfo.maxTextureSize || (long)w*h>16777216 || (long)(rows+1)*(cols+1)>2000000)
            throw new Exception($"网格过大 ({w} × {h})，请增大间距或减少细分。");
    }
    // Hermite centerline and smooth width. Each cross-section has a single Z so bends never fold the sheet.
    public Row At(float z){
        int i=0;while(i<p.Length-2 && p[i+1].z<z)i++;
        var a=p[i];var b=p[i+1];float dz=b.z-a.z,t=Clamp01((z-a.z)/dz),s=t*t*(3-2*t);
        return new Row{x=Lerp(a.x,b.x,s)+dz*t*(1-t)*((1-t)*slope[i]-t*slope[i+1]),
            y=Lerp(a.y,b.y,t),width=Lerp(width[i],width[i+1],s),
            slope=Clamp(6*t*(1-t)*(b.x-a.x)/dz+(1-4*t+3*t*t)*slope[i]+(3*t*t-2*t)*slope[i+1],-95,95)};
    }
    public Mesh Sheet(){
        int stride=cols+1,count=(rows+1)*stride;
        var v=new Vector3[count];var uv=new Vector2[count];var grid=new Vector2[count];
        var idx=new int[rows*cols*6];
        int k=0,seg=1;
        for(int j=0;j<=rows;j++){
            float d=length*j/rows;
            while(seg<h && samples[seg].distance<d)seg++;
            float z=(seg-1+InverseLerp(samples[seg-1].distance,samples[seg].distance,d))*dx;
            var r=At(z);
            for(int i=0;i<=cols;i++){
                int a=j*stride+i;float u=(float)i/cols;
                v[a]=new Vector3(r.x+(u-.5f)*r.width,r.y,z-extent.y*.5f);
                uv[a]=new Vector2(u,d/length);
                grid[a]=new Vector2(.5f+v[a].x/extent.x,z/extent.y);
                if(i==cols||j==rows)continue;
                idx[k++]=a;idx[k++]=a+stride;idx[k++]=a+1;
                idx[k++]=a+1;idx[k++]=a+stride;idx[k++]=a+stride+1;
            }
        }
        var m=new Mesh{name="River Surface",indexFormat=count>65535?IndexFormat.UInt32:IndexFormat.UInt16,
            vertices=v,uv=uv,uv2=grid,triangles=idx};
        m.RecalculateNormals();m.RecalculateTangents();var bounds=m.bounds;bounds.Expand(new Vector3(0,8,0));m.bounds=bounds;
        return m;
    }
    void Triangle(Vector3 a,Vector3 b,Vector3 c,float[] field){
        int x0=Max(0,CeilToInt(Min(a.x,Min(b.x,c.x))/dx+w*.5f-.5f));
        int x1=Min(w-1,FloorToInt(Max(a.x,Max(b.x,c.x))/dx+w*.5f-.5f));
        int y0=Max(0,CeilToInt(Min(a.z,Min(b.z,c.z))/dx+h*.5f-.5f));
        int y1=Min(h-1,FloorToInt(Max(a.z,Max(b.z,c.z))/dx+h*.5f-.5f));
        b-=a;c-=a;float det=b.x*c.z-b.z*c.x;if(Abs(det)<1e-10f)return;
        for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
            float u=(x+.5f-w*.5f)*dx-a.x,v=(y+.5f-h*.5f)*dx-a.z;
            float s=(u*c.z-v*c.x)/det,t=(b.x*v-b.z*u)/det;
            if(s>=-.0001f&&t>=-.0001f&&s+t<=1.0001f)field[y*w+x]=Max(field[y*w+x],a.y+b.y*s+c.y*t);
        }
    }
    void Raster(Mesh m,Transform tr,float[] field){
        using(var data=MeshUtility.AcquireReadOnlyMeshData(m)){
            var src=data[0];var matrix=local*tr.localToWorldMatrix;
            using(var storage=new NativeArray<Vector3>(src.vertexCount,Allocator.TempJob)){ var verts=storage;
                src.GetVertices(verts);
                for(int i=0;i<verts.Length;i++)verts[i]=matrix.MultiplyPoint3x4(verts[i]);
                for(int j=0;j<src.subMeshCount;j++){
                    var sub=src.GetSubMesh(j);if(sub.topology!=MeshTopology.Triangles)continue;
                    using(var ids=new NativeArray<int>(sub.indexCount,Allocator.TempJob)){
                        src.GetIndices(ids,j);
                        for(int i=0;i<ids.Length;i+=3)Triangle(verts[ids[i]],verts[ids[i+1]],verts[ids[i+2]],field);
                    }
                }
            }
        }
    }
    public int hits,wet,inlets;
    public Texture2D Bed(RiverPath path){
        var field=new float[w*h];for(int i=0;i<field.Length;i++)field[i]=float.NegativeInfinity;
        hits=wet=inlets=0;
        bool Use(Component c)=>c.gameObject.scene==path.gameObject.scene && ((1<<c.gameObject.layer)&path.layers.value)!=0
            && !c.GetComponentInParent<StoneRunRiver>() && !(c.TryGetComponent<MeshRenderer>(out var rend) && rend.sharedMaterial && rend.sharedMaterial.HasProperty("_BakedFlow"));
        var seen=new HashSet<MeshFilter>();
        if(path.meshes)foreach(var f in UnityEngine.Object.FindObjectsOfType<MeshFilter>()){
            if(!Use(f)||!f.sharedMesh||!f.TryGetComponent<MeshRenderer>(out var renderer)||!renderer.enabled)continue;
            Raster(f.sharedMesh,f.transform,field);seen.Add(f);
        }
        Physics.SyncTransforms();
        if(path.colliders)foreach(var c in UnityEngine.Object.FindObjectsOfType<Collider>()){
            if(!Use(c)||!c.enabled||c.isTrigger||c is TerrainCollider)continue;
            if(c is MeshCollider mc && mc.sharedMesh){
                if(!mc.TryGetComponent<MeshFilter>(out var f)||!seen.Contains(f)||f.sharedMesh!=mc.sharedMesh)Raster(mc.sharedMesh,c.transform,field);
                continue;
            }
            var b=c.bounds;var center=local.MultiplyPoint3x4(b.center);float radius=b.extents.magnitude;
            int x0=Max(0,FloorToInt((center.x-radius)/dx+w*.5f)),x1=Min(w-1,CeilToInt((center.x+radius)/dx+w*.5f));
            int y0=Max(0,FloorToInt((center.z-radius)/dx+h*.5f)),y1=Min(h-1,CeilToInt((center.z+radius)/dx+h*.5f));
            for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
                var start=world.MultiplyPoint3x4(new Vector3((x+.5f-w*.5f)*dx,center.y+radius+1,(y+.5f-h*.5f)*dx));
                if(c.Raycast(new Ray(start,Vector3.down),out var hit,radius*2+2))field[y*w+x]=Max(field[y*w+x],hit.point.y-origin.y);
            }
        }
        var terrains=new List<Terrain>();
        if(path.terrain)foreach(var t in Terrain.activeTerrains)if(Use(t)&&t.terrainData)terrains.Add(t);
        var bed=new Texture2D(w,h,TextureFormat.RGBAFloat,false,true){name="Channel",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        var pixels=bed.GetPixelData<Color>(0);
        for(int j=0;j<h;j++){
            var r=At((j+.5f)*dx);
            for(int i=0;i<w;i++){
                int id=j*w+i;float x=(i+.5f-w*.5f)*dx;
                if(Abs(x-r.x)>r.width*.5f){pixels[id]=new Color(r.y+1,0,r.y,128);continue;}
                float floor=field[id];
                if(terrains.Count>0){
                    var pos=world.MultiplyPoint3x4(new Vector3(x,0,(j+.5f-h*.5f)*dx));
                    foreach(var t in terrains){
                        var q=pos-t.transform.position;var size=t.terrainData.size;
                        if(q.x>=0&&q.z>=0&&q.x<=size.x&&q.z<=size.z)floor=Max(floor,t.SampleHeight(pos)+t.transform.position.y-origin.y);
                    }
                }
                if(float.IsNegativeInfinity(floor))floor=r.y-path.depth;else hits++;
                float depth=Max(0,r.y-floor);
                if(depth>0)wet++;
                float source=j*dx<path.inlet?depth:0;if(source>0)inlets++;
                pixels[id]=new Color(floor,source,r.y,r.slope);
            }
        }
        bed.Apply(false,false);return bed;
    }
}
}

