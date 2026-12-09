using UnityEngine;
using System.Collections.Generic;
namespace StoneRun {
[DisallowMultipleComponent]
public class RiverPath : MonoBehaviour {
    [System.Serializable] public struct Knot {
        public Vector3 position;
        public float width;
        public Knot(Vector3 p,float w){position=p;width=w;}
    }
    public List<Knot> points=new List<Knot>();
    public StoneRunRiver output;
    public Material water;
    public LayerMask layers=-1;
    public bool meshes=true,terrain=true,colliders=true;
    public float spacing=.078125f, along=.18f, depth=.65f, inlet=1.3f;
    public int across=48;
    public string folder="Assets/RiverBakes";
}
}
