using System.Collections.Generic;
using UnityEngine;

/// <summary>Marks the porter's pallet jack: the blue bin on its forks, broom, mop and bucket (2026-12-24). Order selectors never take one
/// (<see cref="MHEOperatorSlot.IsSelectorJack"/>). Every bin has its own stencilled number, saved with what is in it.</summary>
public class SanitationJack : MonoBehaviour
{
    [SerializeField] private TrashBin _bin;
    [SerializeField] private Transform _broom, _mop, _bucket;
    [SerializeField] private MeshFilter[] _plates;       // where the number goes: its own +X is reading direction, -Z looks at the reader
    [SerializeField] private float _digit = 0.09f;

    private int _number;
    private Mesh _mesh;

    public TrashBin Bin => _bin;
    public Transform Broom => _broom;
    public Transform Mop => _mop;
    public Transform Bucket => _bucket;

    public int Number
    {
        get => _number;
        set { if (value < 100000 || value > 999999) return; _number = value; Paint(); }
    }

    private void Awake() { if (_number == 0) Number = Random.Range(100000, 1000000); }
    private void OnDestroy() { if (_mesh != null) Destroy(_mesh); }

    private void Paint()
    {
        if (_plates == null) return;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        string s = _number.ToString();
        float high = _digit * 2f;
        for (int i = 0; i < s.Length; i++)
        {   // the digits of SanitationAtlas: 96 x 192 each, from pixel row 128
            int d = s[i] - '0', n = v.Count; float x = (i - s.Length * 0.5f) * _digit;
            float u0 = d * 96f / 1024f, u1 = (d + 1) * 96f / 1024f, w0 = 1f - 320f / 512f, w1 = 1f - 128f / 512f;
            v.Add(new Vector3(x, -high * 0.5f)); v.Add(new Vector3(x, high * 0.5f)); v.Add(new Vector3(x + _digit, high * 0.5f)); v.Add(new Vector3(x + _digit, -high * 0.5f));
            uv.Add(new Vector2(u0, w0)); uv.Add(new Vector2(u0, w1)); uv.Add(new Vector2(u1, w1)); uv.Add(new Vector2(u1, w0));
            t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
        }
        if (_mesh == null) _mesh = new Mesh { name = "BinNumber" };
        _mesh.Clear(); _mesh.SetVertices(v); _mesh.SetUVs(0, uv); _mesh.SetTriangles(t, 0); _mesh.RecalculateNormals(); _mesh.RecalculateBounds();
        foreach (var p in _plates) if (p != null) p.sharedMesh = _mesh;
    }

#if UNITY_EDITOR
    public void Setup(TrashBin bin, Transform broom, Transform mop, Transform bucket, MeshFilter[] plates, float digit)
    { _bin = bin; _broom = broom; _mop = mop; _bucket = bucket; _plates = plates; _digit = digit; }
#endif
}
