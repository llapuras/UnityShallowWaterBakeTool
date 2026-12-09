using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace StoneRun.EditorTools {
internal static class RiverComparison {
    internal static bool IsBake(GameObject prefab){
        if(!prefab||!EditorUtility.IsPersistent(prefab)||!PrefabUtility.IsPartOfPrefabAsset(prefab)
            ||prefab.transform.childCount!=0||prefab.GetComponent<StoneRunRiver>())return false;
        var m=prefab.GetComponent<MeshRenderer>();
        var f=prefab.GetComponent<MeshFilter>();
        return f&&f.sharedMesh&&m&&m.enabled&&m.sharedMaterial&&
            m.sharedMaterial.shader.name=="StoneRun/Baked Stream"&&
            m.sharedMaterial.GetTexture("_BakedFlow")&&m.sharedMaterial.GetTexture("_BakedFoam");
    }

    static GameObject Child(StoneRunRiver r){
        var go=r.comparisonSurface;
        return go&&go.transform.parent==r.transform?go:null;
    }
    internal static GameObject Linked(StoneRunRiver r){
        var go=Child(r);
        return go?PrefabUtility.GetCorrespondingObjectFromSource(go):null;
    }
    // Older captures predate bedGuid. Require the same name, grid extent and vertex count.
    internal static GameObject Latest(StoneRunRiver r,string folder){
        if(!r||!r.bed||!AssetDatabase.IsValidFolder(folder))return null;
        var mesh=r.GetComponent<MeshFilter>().sharedMesh;
        if(!mesh)return null;
        string bedId=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(r.bed));
        var extent=r.shapedBed?r.riverExtent:new Vector2(10,20);
        GameObject result=null;
        DateTime newest=DateTime.MinValue;
        foreach(var id in AssetDatabase.FindAssets("t:Prefab",new[]{folder})){
            var path=AssetDatabase.GUIDToAssetPath(id);
            var json=Path.ChangeExtension(path,".json");
            if(!File.Exists(json))continue;
            var date=File.GetLastWriteTimeUtc(json);
            if(date<=newest)continue;
            RiverAssets.Metadata info;
            try{info=JsonUtility.FromJson<RiverAssets.Metadata>(File.ReadAllText(json));}
            catch(ArgumentException){continue;}
            catch(IOException){continue;}
            if(info==null||info.extent!=extent||
                (string.IsNullOrEmpty(info.bedGuid)?info.name!=r.name:info.bedGuid!=bedId))continue;
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!IsBake(prefab)||prefab.GetComponent<MeshFilter>().sharedMesh.vertexCount!=mesh.vertexCount)continue;
            newest=date;result=prefab;
        }
        return result;
    }
    static bool LinkedSourceUnchanged(GameObject child){
        if(!PrefabUtility.IsAnyPrefabInstanceRoot(child))return false;
        if(PrefabUtility.GetAddedComponents(child).Count!=0||PrefabUtility.GetRemovedComponents(child).Count!=0)return false;
        var overrides=PrefabUtility.GetPropertyModifications(child);
        if(overrides==null)return true;
        foreach(var mod in overrides)
            if(mod.propertyPath!="m_IsActive"&&!PrefabUtility.IsDefaultOverride(mod))return false;
        return true;
    }
    internal static void Switch(StoneRunRiver r,GameObject prefab,bool baked){
        if(!r||!r.isActiveAndEnabled||EditorUtility.IsPersistent(r))throw new Exception("请先启用场景中的目标河流。");
        if((baked||prefab)&&!IsBake(prefab))throw new Exception("请选择包含河面 Mesh、Flow Map 和 Foam Map 的烘焙 Prefab。");
        var previous=Child(r);
        bool replace=prefab&&Linked(r)!=prefab;
        bool editor=!Application.isPlaying;
        const string action="Switch river preview";
        if(editor)Undo.IncrementCurrentGroup();
        int group=Undo.GetCurrentGroup();
        try{
            GameObject child=previous;
            if(replace){
                // Local identity preserves the complete transform, even with scaled ancestors.
                child=(GameObject)PrefabUtility.InstantiatePrefab(prefab,r.transform);
                if(!child)throw new Exception("无法创建烘焙实例。");
                if(editor){
                    Undo.RegisterCreatedObjectUndo(child,action);
                    Undo.RecordObject(r,action);
                }
                child.SetActive(false);
                r.comparisonSurface=child;
                if(previous){
                    // Keep user-added objects or overrides instead of deleting them with the preview.
                    if(editor&&(previous.transform.childCount!=0||!LinkedSourceUnchanged(previous))){
                        Undo.RecordObject(previous,action);
                        previous.SetActive(false);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(previous);
                    }else if(editor)Undo.DestroyObjectImmediate(previous);
                    else{previous.SetActive(false);UnityEngine.Object.Destroy(previous);}
                }
            }
            if(child){
                if(editor)Undo.RecordObjects(new UnityEngine.Object[]{child,child.transform},action);
                child.transform.localPosition=Vector3.zero;
                child.transform.localRotation=Quaternion.identity;
                child.transform.localScale=Vector3.one;
                child.SetActive(baked);
                if(editor){
                    PrefabUtility.RecordPrefabInstancePropertyModifications(child.transform);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(child);
                    if(PrefabUtility.IsPartOfPrefabInstance(r))PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
            }
            r.SyncComparison();
            SceneView.RepaintAll();
            EditorApplication.QueuePlayerLoopUpdate();
        }finally{
            if(editor)Undo.CollapseUndoOperations(group);
        }
    }
}
}
