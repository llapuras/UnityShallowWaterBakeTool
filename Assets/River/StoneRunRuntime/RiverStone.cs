using UnityEngine;
using System.Collections.Generic;

namespace StoneRun.RuntimeDemo {
    // The mesh stays centred on its own pivot. Cache sparse columns for this rock only.
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshFilter),typeof(MeshRenderer))]
    public sealed class RiverStone : MonoBehaviour {
        [Tooltip("关闭时石头仍可见，但水流不再绕开它。")]
        public bool blocksWater=true;
        [Range(0,1),Tooltip("调节石头从河床突出、参与挡水的比例。")]
        public float obstruction=1;
        internal struct Column {public int index;public float height;}
        internal readonly List<Column> columns=new List<Column>();
        MeshFilter filter; MeshRenderer visual;
        Mesh cached;
        Vector3[] source,verts;
        int[] indices;
        Matrix4x4 prior;
        float amount;
        bool visible;
        internal bool Rebuild(Matrix4x4 inverse,int w,int h,bool full){
            if(!filter)filter=GetComponent<MeshFilter>();
            if(!visual)visual=GetComponent<MeshRenderer>();
            var mesh=filter?filter.sharedMesh:null;
            bool active=isActiveAndEnabled&&blocksWater&&obstruction>0&&visual&&visual.enabled&&mesh;
            var m=inverse*transform.localToWorldMatrix;
            if(!full&&active==visible&&(!active||(cached==mesh&&prior==m&&amount==obstruction)))return false;
            visible=active;columns.Clear();
            if(!active)return true;
            if(cached!=mesh){
                cached=mesh;source=mesh.vertices;indices=mesh.triangles;verts=new Vector3[source.Length];
            }
            prior=m;amount=obstruction;
            float dx=w/10f,dz=h/20f;
            for(int j=0;j<source.Length;j++){
                var v=m.MultiplyPoint3x4(source[j]);
                verts[j]=new Vector3((v.x+5)*dx-.5f,v.y,(v.z+10)*dz-.5f);
            }
            // Project the actual triangles at cell centres. Ignore free-standing
            // rock columns once their underside clears the river's rest surface.
            spans.Clear();
            for(int i=0;i<indices.Length;i+=3){
                var a=verts[indices[i]];var b=verts[indices[i+1]];var c=verts[indices[i+2]];
                int x0=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.x,Mathf.Min(b.x,c.x))));
                int x1=Mathf.Min(w-1,Mathf.FloorToInt(Mathf.Max(a.x,Mathf.Max(b.x,c.x))));
                int y0=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.z,Mathf.Min(b.z,c.z))));
                int y1=Mathf.Min(h-1,Mathf.FloorToInt(Mathf.Max(a.z,Mathf.Max(b.z,c.z))));
                var u=b-a;var v=c-a;float det=u.x*v.z-u.z*v.x;
                if(Mathf.Abs(det)<1e-8f)continue;
                for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
                    float s=((x-a.x)*v.z-(y-a.z)*v.x)/det;
                    float t=((y-a.z)*u.x-(x-a.x)*u.z)/det;
                    if(s<-.00001f||t<-.00001f||s+t>1.00001f)continue;
                    int k=y*w+x;float level=a.y+s*u.y+t*v.y;
                    if(spans.TryGetValue(k,out var r))spans[k]=new Vector2(Mathf.Min(r.x,level),Mathf.Max(r.y,level));
                    else spans[k]=new Vector2(level,level);
                }
            }
            foreach(var pair in spans){
                float z=(pair.Key/w+.5f)/dz-10;
                if(pair.Value.x<=.245f-.032f*z+.035f)
                    columns.Add(new Column{index=pair.Key,height=pair.Value.y});
            }
            return true;
        }
        readonly Dictionary<int,Vector2> spans=new Dictionary<int,Vector2>();
    }
}
