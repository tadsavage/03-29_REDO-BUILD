using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// The off-white placards on the ends of the racks: AISLE, the number, and an arrow (up = travel goes ahead, down = it comes towards you).
/// Worked out from the finished aisles twice a second, never saved: setting up, extending, renaming, reversing or deleting an aisle and
/// loading a game all come out right by themselves. The placards are NOT children of the racks, because everything that reads rack addresses
/// goes through the texts under a rack. Rules: <see cref="AislePlacardRules"/>.
/// </summary>
public class AislePlacards : MonoBehaviour
{
    const float Often = 0.5f;
    const float Thick = 0.02f;
    const float Proud = 0.006f;   // print in front of the board

    static readonly Color s_ink = new Color(0.06f, 0.06f, 0.06f);

    readonly List<AislePlacardRules.Rack> _racks = new();
    readonly List<GameObject> _shown = new();
    Mesh _up, _down;
    Material[] _materials;
    TMP_FontAsset _font;
    int _signature;
    float _next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        var go = new GameObject("AislePlacards");
        DontDestroyOnLoad(go);
        go.AddComponent<AislePlacards>();
    }

    void Update()
    {
        // Unscaled: aisles are set up while the game is paused too.
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + Often;
        int now = Look();
        if (now == _signature) return;
        _signature = now;
        Hang();
    }

    int Look()
    {
        _racks.Clear();
        int sum = 0;   // the registry has no fixed order, so the racks are added up
        foreach (var p in PlacedObjectRegistry.All)
        {
            if (p is null || p.data is null || p.data.category != "Racking" || p == null) continue;
            var body = Body(p);
            if (body == null) continue;
            var b = body.bounds;
            var rack = new AislePlacardRules.Rack
            {
                Aisle = p.isRackLive ? p.rackAisle : -1,
                Facing = new Vector2(p.rackAisleFacing.x, p.rackAisleFacing.z),
                Travel = new Vector2(p.rackTravelDir.x, p.rackTravelDir.z),
                Min = new Vector2(b.min.x, b.min.z), Max = new Vector2(b.max.x, b.max.z),
                Floor = p.transform.position.y, Top = b.max.y,
            };
            _racks.Add(rack);
            if (rack.Aisle >= 0 && _font == null) _font = p.GetComponentInChildren<TextMeshPro>(true)?.font;
            unchecked { sum += System.HashCode.Combine(rack.Aisle, rack.Facing, rack.Travel, rack.Min, rack.Max, rack.Top); }
        }
        return _racks.Count == 0 ? 0 : unchecked(sum * 31 + _racks.Count);
    }

    // The steel itself; the address labels are separate small meshes on the same prefab.
    static MeshRenderer Body(PlacedObject p)
    {
        if (p.TryGetComponent<MeshRenderer>(out var own)) return own;
        MeshRenderer best = null;
        float size = 0f;
        foreach (var r in p.GetComponentsInChildren<MeshRenderer>())
        {
            float s = r.bounds.size.sqrMagnitude;
            if (s > size) { size = s; best = r; }
        }
        return best;
    }

    void Hang()
    {
        foreach (var go in _shown) if (go != null) Destroy(go);
        _shown.Clear();
        foreach (var p in AislePlacardRules.Plan(_racks)) _shown.Add(Make(p));
    }

    GameObject Make(AislePlacardRules.Placard p)
    {
        _materials ??= new[] { Resources.Load<Material>("Racking/PlacardBoard"), Resources.Load<Material>("Racking/PlacardInk") };
        if (_up == null) { _up = Board(true); _down = Board(false); }

        var go = new GameObject($"AislePlacard {AislePlacardRules.Number(p.Aisle)} {(p.Ahead ? "ahead" : "towards")}");
        go.layer = LayerMask.NameToLayer("Ignore Raycast");
        go.transform.SetParent(transform, false);
        // Local -Z looks at the reader, as for any text.
        go.transform.SetPositionAndRotation(p.Position + p.Outward * (Thick + 0.005f), Quaternion.LookRotation(-p.Outward, Vector3.up));
        go.AddComponent<MeshFilter>().sharedMesh = p.Ahead ? _up : _down;
        go.AddComponent<MeshRenderer>().sharedMaterials = _materials;
        Print(go.transform, "AISLE", 0.325f, 1.75f);
        Print(go.transform, AislePlacardRules.Number(p.Aisle), 0.09f, 4.4f);
        return go;
    }

    void Print(Transform board, string text, float y, float size)
    {
        var go = new GameObject(text) { layer = board.gameObject.layer };
        go.transform.SetParent(board, false);
        go.transform.localPosition = new Vector3(0f, y, -Proud);
        var t = go.AddComponent<TextMeshPro>();
        if (_font != null) t.font = _font;
        t.rectTransform.sizeDelta = new Vector2(AislePlacardRules.Width, 0.4f);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.alignment = TextAlignmentOptions.Capline;   // centred on the capitals, not on the line
        t.horizontalAlignment = HorizontalAlignmentOptions.Center;
        t.fontSize = size;
        t.color = s_ink;
        t.text = text;
    }

    // Board = submesh 0, arrow = submesh 1. The front looks along local -Z.
    static Mesh Board(bool up)
    {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var board = new List<int>();
        var ink = new List<int>();
        float w = AislePlacardRules.Width * 0.5f, h = AislePlacardRules.Height * 0.5f;

        void Face(List<int> to, Vector3 normal, params Vector3[] p)
        {
            int at = v.Count;
            foreach (var q in p) { v.Add(q); n.Add(normal); }
            for (int i = 2; i < p.Length; i++)
            {
                // Wound by the wanted normal, so a mirrored arrow cannot come out inside out.
                bool ok = Vector3.Dot(Vector3.Cross(p[i - 1] - p[0], p[i] - p[0]), normal) > 0f;
                to.Add(at); to.Add(at + (ok ? i - 1 : i)); to.Add(at + (ok ? i : i - 1));
            }
        }

        Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        Face(board, Vector3.back, P(-w, -h, 0), P(-w, h, 0), P(w, h, 0), P(w, -h, 0));
        Face(board, Vector3.forward, P(-w, -h, Thick), P(-w, h, Thick), P(w, h, Thick), P(w, -h, Thick));
        Face(board, Vector3.up, P(-w, h, 0), P(-w, h, Thick), P(w, h, Thick), P(w, h, 0));
        Face(board, Vector3.down, P(-w, -h, 0), P(-w, -h, Thick), P(w, -h, Thick), P(w, -h, 0));
        Face(board, Vector3.left, P(-w, -h, 0), P(-w, h, 0), P(-w, h, Thick), P(-w, -h, Thick));
        Face(board, Vector3.right, P(w, -h, 0), P(w, h, 0), P(w, h, Thick), P(w, -h, Thick));

        const float middle = -0.25f, half = 0.13f, neck = 0.0f, stem = 0.05f, head = 0.14f;
        float s = up ? 1f : -1f;
        Vector3 A(float x, float y) => P(x, middle + y * s, -Proud);
        Face(ink, Vector3.back, A(-stem, -half), A(-stem, neck), A(stem, neck), A(stem, -half));
        Face(ink, Vector3.back, A(-head, neck), A(0f, half), A(head, neck));

        var mesh = new Mesh { name = up ? "AislePlacardUp" : "AislePlacardDown", subMeshCount = 2 };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetTriangles(board, 0);
        mesh.SetTriangles(ink, 1);
        mesh.RecalculateBounds();
        return mesh;
    }
}
