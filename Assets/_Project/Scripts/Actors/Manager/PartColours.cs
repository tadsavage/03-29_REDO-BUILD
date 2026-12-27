using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Which palette squares are the cloth of each avatar part. Most meshes cannot be read while playing, so the list is
/// written into this asset right before every Play and every build (PartColoursBaker). Nobody has to keep it up to date.</summary>
public class PartColours : ScriptableObject
{
    public const string ResourcePath = "AvatarItems/PartColours";

    [Serializable] public class Entry { public string part; public List<int> cloth = new(); }

    public List<Entry> parts = new();

    private static Dictionary<string, List<int>> _known;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => _known = null;

    public static List<int> ClothOf(string part, Mesh mesh)
    {
        if (_known == null)
        {
            _known = new Dictionary<string, List<int>>();
            var baked = Resources.Load<PartColours>(ResourcePath);
            if (baked != null) foreach (var e in baked.parts) _known[e.part] = e.cloth;
        }
        if (_known.TryGetValue(part, out var cloth)) return cloth;
        return _known[part] = Read(mesh);
    }

    public static List<int> Read(Mesh mesh)
    {
        var uses = new Dictionary<int, int>();
        if (mesh != null && !mesh.isReadable && Application.isPlaying) return new List<int>();
        if (mesh != null)
            foreach (var uv in mesh.uv) { int s = ManagerPalette.Square(uv); uses.TryGetValue(s, out int n); uses[s] = n + 1; }
        return ManagerPalette.ClothSquares(uses);
    }
}
