using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace StoneRun.EditorTools {
    // Command-line smoke check. Run only in a disposable, unsaved batch scene.
    public static class RiverBakeCheck {
        static void Require(bool ok,string message) {
            if(!ok) throw new InvalidOperationException(message);
        }
        public static void Run() {
            if(!Application.isBatchMode) throw new InvalidOperationException("Batch mode only");
            try {
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
                Require(GraphicsSettings.currentRenderPipeline,"URP is missing");
                var window=ScriptableObject.CreateInstance<RiverBakerWindow>();
                UnityEngine.Object.DestroyImmediate(window);
                var path=new GameObject("BakeCheck").AddComponent<RiverPath>();
                path.folder="Assets/RiverBakes/Checks";
                path.water=AssetDatabase.LoadAssetAtPath<Material>("Assets/RiverBaker/Materials/RiverWater.mat");
                Require(path.water && !ShaderUtil.ShaderHasError(path.water.shader),"Water shader failed");
                foreach(string slot in new[]{"_FoamTex","_FoamNormalMap","_Noise","_Sky"})
                    Require(path.water.GetTexture(slot),"Missing "+slot);
                path.points.Add(new RiverPath.Knot(new Vector3(0,1,-5),4));
                path.points.Add(new RiverPath.Knot(new Vector3(1,.8f,0),5));
                path.points.Add(new RiverPath.Knot(new Vector3(0,.6f,5),4));
                var stone=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                stone.transform.position=new Vector3(1,.8f,0);
                var r=RiverAssets.Bake(path);
                Require(r.view && r.ballShader,"Interaction references missing");
                var home=r.view.transform.position;
                r.SelectMode(2);
                var start=r.BallPosition;
                r.DriveBall(Vector3.right,.05f);
                Require(r.ballMode&&!r.DriftMode && (r.BallPosition-start).magnitude>.01f,"Ball movement");
                r.Navigate(new Vector2(7,4),Vector2.zero,1);
                Require(Vector3.Distance(home,r.view.transform.position)>.01f,"Camera follow");
                r.Jump();
                r.DriveBall(Vector3.zero,.04f);
                r.SelectMode(3);
                start=r.BallPosition;
                for(int i=0;i<12;i++)r.DriveBall(Vector3.zero,.025f);
                Require(r.DriftMode && r.BallPosition.y>start.y,"Drift");
                r.SelectMode(1);
                Require(!r.ballMode&&!r.DriftMode&&Vector3.Distance(home,r.view.transform.position)<.001f,"Pointer mode");
                Debug.Log("RIVER_INTERACTION_PASS");
                r.Step(90);
                Require(r.CompletedTicks==90,"Simulation did not advance");
                var liveMaterial=new Material(path.water);
                liveMaterial.SetFloat("_FoamFlowSpeed",.72f);
                liveMaterial.SetFloat("_FoamCycleDuration",1.9f);
                liveMaterial.SetFloat("_FoamFlowSmoothing",.32f);
                r.GetComponent<MeshRenderer>().sharedMaterial=liveMaterial;
                var dir=RiverAssets.Export(r,new RiverAssets.Options{height=true,folder=path.folder});
                foreach(string suffix in new[]{".asset",".obj","_Flow.exr","_Foam.png","_Height.exr",".mat",".prefab",".json"})
                    Require(Directory.GetFiles(dir,"*"+suffix).Length==1,"Missing "+suffix);
                var file=Directory.GetFiles(dir,"*.prefab").Single().Replace('\\','/');
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(file);
                Require(prefab&&!prefab.GetComponent<StoneRunRiver>(),"Prefab has solver");
                var mat=prefab.GetComponent<MeshRenderer>().sharedMaterial;
                Require(mat.GetTexture("_BakedFlow")&&mat.GetTexture("_BakedFoam")&&!ShaderUtil.ShaderHasError(mat.shader),"Baked shader failed");
                foreach(var key in new[]{"_FoamFlowSpeed","_FoamCycleDuration","_FoamFlowSmoothing"})
                    Require(mat.HasProperty(key)&&Mathf.Approximately(mat.GetFloat(key),liveMaterial.GetFloat(key)),"Baked foam mismatch "+key);
                Debug.Log("FOAM_EXPORT_PASS");
                var renderer=r.GetComponent<MeshRenderer>();
                RiverComparison.Switch(r,prefab,false);
                var child=r.comparisonSurface;
                Require(child&&!child.activeSelf,"Inactive comparison instance");
                RiverComparison.Switch(r,prefab,true);
                r.Step(15);
                Require(r.ShowingBake&&renderer.forceRenderingOff&&r.CompletedTicks==90,"Pause live simulation");
                Require(child==r.comparisonSurface&&child.transform.localToWorldMatrix==r.transform.localToWorldMatrix,"Comparison alignment");
                RiverComparison.Switch(r,null,false);
                Require(!renderer.forceRenderingOff&&!child.activeSelf&&!r.ShowingBake,"Return to live water");
                Debug.Log("RIVER_COMPARISON_PASS");
                var sizing=new RiverAssets.Options{resolution=RiverAssets.MapResolution.AutoPOT};
                Require(sizing.MapSize(1232,3688)==new Vector2Int(1024,4096),"POT size");
                sizing.down=1;
                Require(sizing.MapSize(256,512)==new Vector2Int(128,256),"Half size");
                sizing.folder=path.folder;sizing.meshType=0;sizing.height=true;
                sizing.resolution=RiverAssets.MapResolution.Custom;
                sizing.customWidth=157;sizing.customHeight=83;
                var customDir=RiverAssets.Export(r,sizing);
                foreach(string suffix in new[]{"_Flow.exr","_Foam.png","_Height.exr"}){
                    var mapPath=Directory.GetFiles(customDir,"*"+suffix).Single().Replace('\\','/');
                    var map=AssetDatabase.LoadAssetAtPath<Texture2D>(mapPath);
                    Require(map&&map.width==157&&map.height==83,"Custom dimensions "+suffix);
                }
                Require(r.CompletedTicks==90,"Resolution change advanced simulation");
                Debug.Log("MAP_RESOLUTION_PASS");
                var v=prefab.GetComponent<MeshFilter>().sharedMesh.vertices;
                Require(v.Length>0&&v.All(p=>!float.IsNaN(p.y)&&!float.IsInfinity(p.y)),"Invalid surface");
                Debug.Log($"RIVER_CHECK_PASS  ticks={r.CompletedTicks} grid={r.bed.width}x{r.bed.height} vertices={v.Length}");
                EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
