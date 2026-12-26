using GameCore.Building.Roof;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RoofAccessoriesBuilder
{
    const string Source = "Assets/_Project/Models/BlenderFiles/PROPS/Roof_Accessories_Compilation.blend";
    const string Target = "Assets/_Project/Resources/Prefabs/RoofAccessories.prefab";

    [MenuItem("Tools/Roof/Build Roof Accessories")]
    public static void Build()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        if (source == null) { Debug.LogError("[RoofDecor] Source model not found: " + Source); return; }
        var scene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("RoofAccessories");
        SceneManager.MoveGameObjectToScene(root, scene);
        try
        {
            foreach (Transform part in source.transform)
            {
                var wrapper = new GameObject(part.name);
                wrapper.transform.SetParent(root.transform, false);
                var model = Object.Instantiate(part.gameObject, wrapper.transform, false);
                model.transform.localPosition = Vector3.zero;
                var renderers = model.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) { Debug.LogError("[RoofDecor] No mesh in " + part.name); return; }
                var bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                wrapper.AddComponent<RoofDecorProp>().size = new Vector2(bounds.size.x, bounds.size.z);
                foreach (var t in wrapper.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
                foreach (var collider in wrapper.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
            }
            PrefabUtility.SaveAsPrefabAsset(root, Target);
            Debug.Log("[RoofDecor] Built " + source.transform.childCount + " accessories at " + Target);
        }
        finally
        {
            Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
