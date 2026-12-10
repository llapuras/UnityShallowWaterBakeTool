using UnityEngine;
using System.Collections.Generic;

namespace StoneRun.RuntimeDemo {
    [ExecuteAlways, DefaultExecutionOrder(-150), DisallowMultipleComponent, RequireComponent(typeof(StoneRunRiver))]
    public sealed class RuntimeStoneBed : MonoBehaviour {
        public Transform rocks;
        [Tooltip("在游戏视图按住 Shift 和鼠标左键拖动一块石头。")]
        public bool dragInGame=true;
        [Tooltip("打开配置资产可编辑 Fruit Models 数组。")]
        public FruitDropLibrary fruitLibrary;
        RiverFruitDrops fruitDrops;
        StoneRunRiver river;
        readonly List<RiverStone> stones=new List<RiverStone>();
        Texture2D ground,dynamicMap;
        Vector2[] baseline,composite;
        RiverStone grabbed;
        Plane dragPlane;
        Vector3 grabOffset;
        public Texture2D CurrentBed=>dynamicMap;
        void OnEnable(){
            river=GetComponent<StoneRunRiver>();
            if (!fruitLibrary) fruitLibrary = Resources.Load<FruitDropLibrary>("StoneRunFruit");
            fruitDrops = new RiverFruitDrops(river);
            river.DropFruit = DropFruit;
            river.RefreshBed=Sync;
            Sync();
        }
        void DropFruit(Ray ray) => fruitDrops.Drop(ray, fruitLibrary);
        void OnDisable(){
            if (river) river.DropFruit = null;
            fruitDrops?.Clear();
            fruitDrops = null;
            if(river){
                river.RefreshBed=null;river.CapturingStone=false;
                river.UseBed(null);
            }
            if(dynamicMap){if(Application.isPlaying)Destroy(dynamicMap);else DestroyImmediate(dynamicMap);}
            ground=dynamicMap=null;grabbed=null;
        }
        // The asset contains only the fixed terrain plus the source mask.
        // Never change that asset, or feed the previous frame's rocks back into it.
        public void Sync(){
            if(!river||!river.bed)return;
            bool full=!dynamicMap||ground!=river.bed;
            if(full){
                if(dynamicMap){if(Application.isPlaying)Destroy(dynamicMap);else DestroyImmediate(dynamicMap);}
                ground=river.bed;
                if(ground.format!=TextureFormat.RGFloat||!ground.isReadable){river.UseBed(null);return;}
                baseline=ground.GetPixelData<Vector2>(0).ToArray();
                composite=new Vector2[baseline.Length];
                dynamicMap=new Texture2D(ground.width,ground.height,TextureFormat.RGFloat,false,true){
                    name="Runtime obstacles",hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Point};
            }
            int count=stones.Count;
            stones.Clear();
            if(rocks)rocks.GetComponentsInChildren<RiverStone>(true,stones);
            bool changed=full||count!=stones.Count;
            var inverse=transform.worldToLocalMatrix;
            foreach(var stone in stones)changed|=stone.Rebuild(inverse,ground.width,ground.height,full);
            if(!changed)return;
            System.Array.Copy(baseline,composite,baseline.Length);
            foreach(var stone in stones){
                float weight=stone.obstruction;
                foreach(var cell in stone.columns){
                    int k=cell.index;
                    float height=Mathf.Lerp(baseline[k].x,cell.height,weight);
                    composite[k].x=Mathf.Max(composite[k].x,height);
                }
            }
            dynamicMap.SetPixelData(composite,0);dynamicMap.Apply(false,false);
            river.UseBed(dynamicMap);
        }
        void EndDrag(){
            if(river.CapturingStone){
                river.CapturingStone=false;
                river.UseBed(dynamicMap);
            }
            grabbed=null;
        }
        void StartDrag(Ray ray){
            if(Physics.Raycast(ray,out var hit,river.view.farClipPlane)){
                var stone=hit.collider.GetComponent<RiverStone>();
                if(stone&&rocks&&stone.transform.IsChildOf(rocks)){
                    grabbed=stone;
                    dragPlane=new Plane(transform.TransformDirection(new Vector3(0,1,.032f)),hit.point);
                    grabOffset=stone.transform.position-hit.point;
                }
            }
        }
        void MoveDrag(Ray ray){
            river.CapturingStone=grabbed;
            if(grabbed&&dragPlane.Raycast(ray,out float t))grabbed.transform.position=ray.GetPoint(t)+grabOffset;
        }
        void Update(){
            if(!Application.IsPlaying(gameObject)||!river)return;
            if (!river.ShowingBake) fruitDrops?.Update(Mathf.Min(Time.deltaTime, .05f), fruitLibrary ? fruitLibrary.waterDensity : 1000f);
            if(!dragInGame||!river.view||river.ShowingBake||!Input.GetMouseButton(0)||!Application.isFocused){
                EndDrag();return;
            }
            var ray=river.view.ScreenPointToRay(Input.mousePosition);
            if(Input.GetMouseButtonDown(0)&&(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift))){
                StartDrag(ray);
            }
            MoveDrag(ray);
        }
    }
}
