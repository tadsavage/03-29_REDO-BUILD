using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Writes the cloth colours of every avatar part into Resources before Play and before a build (see <see cref="PartColours"/>).</summary>
public class PartColoursBaker : IPreprocessBuildWithReport
{
    private const string AssetPath = "Assets/_Project/Resources/" + PartColours.ResourcePath + ".asset";

    public int callbackOrder => 0;
    public void OnPreprocessBuild(BuildReport report) => Bake();

    [InitializeOnLoadMethod]
    private static void BeforePlay() => EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.ExitingEditMode) Bake(); };

    [MenuItem("Tools/Avatar Creator/Bake Part Colours (runs before every Play and build)")]
    public static void Bake()
    {
        var lib = ModularAvatarAssembler.LoadLibrary();
        if (lib == null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
        var asset = AssetDatabase.LoadAssetAtPath<PartColours>(AssetPath);
        if (asset == null) { asset = ScriptableObject.CreateInstance<PartColours>(); AssetDatabase.CreateAsset(asset, AssetPath); }
        var before = asset.parts;
        var now = new List<PartColours.Entry>();
        foreach (var p in lib.AllParts)
        {
            var prefab = lib.PrefabFor(p);
            if (prefab == null) continue;
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name != p.ObjectName) continue;
                var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
                if (mesh == null) continue;
                now.Add(new PartColours.Entry { part = p.ObjectName, cloth = PartColours.Read(mesh) });
                break;
            }
        }
        if (before.Count == now.Count && before.Zip(now, (a, b) => a.part == b.part && a.cloth.SequenceEqual(b.cloth)).All(same => same)) return;
        asset.parts = now;
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }
}
