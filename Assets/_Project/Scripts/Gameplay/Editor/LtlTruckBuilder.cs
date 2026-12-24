using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Makes Resources/Prefabs/Truck_LTL from the regular truck (2026-12-24): a prefab variant with a short trailer. The cab stays where it is and
/// the trailer's rear comes forward by <see cref="Cut"/>. The box is shortened between nose and rear, so the door frame keeps its shape. It has
/// one axle at the very back (the front one of the tandem goes); the side skirts are squeezed to fit. Run again after changing the truck.
/// </summary>
public static class LtlTruckBuilder
{
    private const string Source = "Assets/_Project/Prefabs/LossPrevention/Truck_SavageDev.prefab";
    private const string Target = "Assets/_Project/Resources/Prefabs/Truck_LTL.prefab";
    private const string MeshPath = "Assets/_Project/Models/LtlTrailerMesh.asset";

    /// <summary>Metres taken out of the 8.86 m box. Half (4.43) looked too short: Mr Savage had 8 feet (2.44 m) put back.</summary>
    public const float Cut = 1.99f;

    [MenuItem("Tools/Trucks/Rebuild LTL Truck")]
    public static void Build()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
        try
        {
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var trailer = go.transform.Find("TrailerMesh");
            var filter = trailer.GetComponent<MeshFilter>();
            filter.sharedMesh = SaveMesh(Shorten(filter.sharedMesh, trailer));

            foreach (Transform t in trailer)
            {
                if (t.name.StartsWith("WheelFront")) t.gameObject.SetActive(false);
                else if (t.name.StartsWith("SavageDecal")) t.position += Vector3.forward * (Cut * 0.5f);
                else t.position += Vector3.forward * Cut;
            }
            foreach (Transform t in go.transform)
                if (t.name.StartsWith("Trlr")) t.position += Vector3.forward * Cut;

            var box = go.GetComponent<BoxCollider>();
            box.center += Vector3.forward * (Cut * 0.5f);
            box.size -= Vector3.forward * Cut;

            var so = new SerializedObject(go.GetComponent<TruckController>());
            so.FindProperty("trailerCut").floatValue = Cut;
            so.FindProperty("trailerRearAxleLocalOffset").vector3Value = new Vector3(0f, 0.54f, -8.145f + Cut);
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(go, Target);
            Debug.Log("[LtlTruckBuilder] Built " + Target);
        }
        finally { Object.DestroyImmediate(go); }
    }

    private static Mesh SaveMesh(Mesh mesh)
    {
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (old == null) { AssetDatabase.CreateAsset(mesh, MeshPath); return mesh; }
        // Same asset, so the prefab keeps its link. Filled through the Mesh API: CopySerialized leaves the old shape on the graphics card.
        old.Clear();
        old.vertices = mesh.vertices; old.normals = mesh.normals; old.tangents = mesh.tangents; old.uv = mesh.uv; old.triangles = mesh.triangles;
        old.RecalculateBounds();
        EditorUtility.SetDirty(old);
        AssetDatabase.SaveAssetIfDirty(old);
        return old;
    }

    private static Mesh Shorten(Mesh source, Transform at)
    {
        var verts = source.vertices;
        var tris = source.triangles;
        var part = Parts(verts, tris, out int count);
        var bounds = new Bounds[count];
        var seen = new bool[count];
        var local = new Vector3[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            local[i] = at.TransformPoint(verts[i]);   // the truck stands at the origin: world = truck space, z along the trailer
            int p = part[i];
            if (!seen[p]) { seen[p] = true; bounds[p] = new Bounds(local[i], Vector3.zero); }
            else bounds[p].Encapsulate(local[i]);
        }

        for (int i = 0; i < verts.Length; i++)
        {
            Bounds b = bounds[part[i]];
            Vector3 v = local[i];
            if (b.max.z > -1f) v.z = Squeeze(v.z, -8f, -1f, -1f);                       // the box itself
            else if (b.center.z > -6f) v.z = Mathf.LerpUnclamped(-4.75f, -2.55f, Mathf.InverseLerp(-5.68f, -2.95f, v.z));   // side skirts + brackets
            else v.z = Squeeze(v.z, -7.45f, -6.22f, -5f);                              // rear chassis, axle, mudguards, bumper
            verts[i] = at.InverseTransformPoint(v);
        }

        var keep = new List<int>(tris.Length);
        for (int i = 0; i < tris.Length; i += 3)
        {
            Bounds b = bounds[part[tris[i]]];
            if (b.center.z > -7.43f && b.center.z < -6f) continue;   // the front tandem's mudguards and axle
            keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]);
        }

        var mesh = Object.Instantiate(source);
        mesh.name = "LtlTrailerMesh";
        mesh.vertices = verts;
        mesh.triangles = keep.ToArray();
        // Unused vertices of the dropped parts would still count in the bounds.
        mesh.Optimize();
        Compact(mesh);
        return mesh;
    }

    /// <summary>Behind <paramref name="rear"/>: moved forward whole. From there to <paramref name="front"/>: squeezed, so front ends at <paramref name="frontTo"/>.</summary>
    private static float Squeeze(float z, float rear, float front, float frontTo) =>
        z <= rear ? z + Cut : z >= front ? z + (frontTo - front) : Mathf.Lerp(rear + Cut, frontTo, Mathf.InverseLerp(rear, front, z));

    private static void Compact(Mesh mesh)
    {
        var tris = mesh.triangles;
        Vector3[] v = mesh.vertices, n = mesh.normals; Vector4[] t = mesh.tangents; Vector2[] uv = mesh.uv;
        var map = new Dictionary<int, int>(); var order = new List<int>();
        for (int i = 0; i < tris.Length; i++)
        {
            if (!map.TryGetValue(tris[i], out int to)) { to = order.Count; map[tris[i]] = to; order.Add(tris[i]); }
            tris[i] = to;
        }
        T[] Pick<T>(T[] a) => a.Length == 0 ? a : order.ConvertAll(i => a[i]).ToArray();
        mesh.Clear();
        mesh.vertices = Pick(v); mesh.normals = Pick(n); mesh.tangents = Pick(t); mesh.uv = Pick(uv);
        mesh.triangles = tris;
        mesh.RecalculateBounds();
    }

    /// <summary>Which connected piece each vertex belongs to (vertices at the same place count as joined).</summary>
    private static int[] Parts(Vector3[] verts, int[] tris, out int count)
    {
        var parent = new int[verts.Length];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        int Root(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
        var at = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < verts.Length; i++)
        {
            var key = Vector3Int.RoundToInt(verts[i] * 1000f);
            if (at.TryGetValue(key, out int j)) parent[Root(i)] = Root(j); else at[key] = i;
        }
        for (int i = 0; i < tris.Length; i += 3) { parent[Root(tris[i])] = Root(tris[i + 1]); parent[Root(tris[i])] = Root(tris[i + 2]); }
        var ids = new Dictionary<int, int>(); var result = new int[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            int r = Root(i);
            if (!ids.TryGetValue(r, out int id)) ids[r] = id = ids.Count;
            result[i] = id;
        }
        count = ids.Count;
        return result;
    }
}
