using HoneyTrap;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HoneyTrapUIInstaller
{
    [MenuItem("Tools/Honey Trap/1. Add UI to current scene")]
    static void Install()
    {
        var existing=Object.FindFirstObjectByType<HiveUI>();
        if(existing){Selection.activeGameObject=existing.gameObject;return;}
        var go=new GameObject("Honey Trap UI");
        Undo.RegisterCreatedObjectUndo(go,"Add Honey Trap UI");
        var ui=Undo.AddComponent<HiveUI>(go);
        ui.koreanFont=AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/OTF/NEXON Football Gothic L.otf");
        Selection.activeGameObject=go;EditorSceneManager.MarkSceneDirty(go.scene);
    }
    [MenuItem("Tools/Honey Trap/2. Bind pickups under selected model")]
    static void Bind()
    {
        var root=Selection.activeGameObject;
        if(!root || !root.scene.IsValid()){Debug.LogWarning("Hierarchy에서 씬에 배치한 모델을 선택하세요.");return;}
        int count=0;
        foreach(var t in root.GetComponentsInChildren<Transform>(true))
        {
            bool royal=t.name.StartsWith("royal_jelly_",System.StringComparison.OrdinalIgnoreCase);
            if(!royal && !t.name.StartsWith("honey_",System.StringComparison.OrdinalIgnoreCase))continue;
            var filter=t.GetComponent<MeshFilter>();
            if(!filter || !filter.sharedMesh)continue;
            var item=t.GetComponent<HivePickup>();
            if(!item){item=Undo.AddComponent<HivePickup>(t.gameObject);item.IsRoyal=royal;item.pickupId=t.name;EditorUtility.SetDirty(item);}
            if(!t.GetComponent<Collider>())
            {
                var box=Undo.AddComponent<BoxCollider>(t.gameObject);
                box.center=filter.sharedMesh.bounds.center;box.size=filter.sharedMesh.bounds.size;box.isTrigger=true;
            }
            count++;
        }
        EditorSceneManager.MarkSceneDirty(root.scene);Debug.Log($"연결된 채집 아이템 {count}개",root);
    }
}
