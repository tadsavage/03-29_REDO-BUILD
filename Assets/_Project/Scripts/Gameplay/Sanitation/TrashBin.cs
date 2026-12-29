using System;
using UnityEngine;

/// <summary>What is in a trash can, a yard dumpster or the bin of a Sanitation Jack (2026-12-24). Saved by <see cref="LitterService"/>.
/// <c>_fills</c>: one pile per <see cref="TrashKind"/>, the one there is most of shows and rises.</summary>
public class TrashBin : MonoBehaviour
{
    [SerializeField] private int _capacity = LitterRules.CanCapacity;
    [SerializeField] private bool _dumpster;
    [SerializeField] private TrashKind _only;
    [SerializeField] private Transform[] _fills;
    [SerializeField] private float _low, _high;

    [NonSerialized] public TrashLoad load = new();
    private int _shown = -1;

    public int Capacity => _capacity;
    public bool Full => load.Total >= _capacity;
    /// <summary>The kind of a yard dumpster, null for a can or a jack.</summary>
    public TrashKind? Only => _dumpster ? _only : null;
    public bool IsCan => !_dumpster && _jack == null;
    private SanitationJack _jack;

    private void Awake() => _jack = GetComponentInParent<SanitationJack>(true);
    private void OnEnable() { SceneRegistry<TrashBin>.Add(this); Show(); }
    private void OnDestroy() => SceneRegistry<TrashBin>.Remove(this);

    /// <summary>Throws pieces in; returns how many fit.</summary>
    public int Take(TrashKind kind, int n)
    {
        n = Mathf.Clamp(n, 0, _capacity - load.Total);
        load.Add(kind, n);
        Show();
        return n;
    }

    /// <summary>Call after changing <see cref="load"/> from outside.</summary>
    public void Show()
    {
        int n = load.Total, most = (int)load.Most();
        if (_fills == null || _fills.Length == 0 || n * 4 + most == _shown) return;
        _shown = n * 4 + most;
        for (int i = 0; i < _fills.Length; i++)
        {
            if (_fills[i] == null) continue;
            _fills[i].gameObject.SetActive(n > 0 && i == most);
            var p = _fills[i].localPosition; p.y = Mathf.Lerp(_low, _high, n / (float)_capacity); _fills[i].localPosition = p;
        }
    }

    /// <summary>A real, placed one: not a build-menu ghost.</summary>
    public bool Placed => Root != null && Root.isActiveAndEnabled && Root.data != null;
    public PlacedObject Root => _root != null ? _root : _root = GetComponentInParent<PlacedObject>();
    private PlacedObject _root;
    public bool IsJack => _jack != null;

    /// <summary>The nearest trash can with room (or the nearest full one).</summary>
    public static TrashBin NearestCan(Vector3 at, float range, bool full = false)
    {
        TrashBin best = null; float least = range * range;
        foreach (var b in SceneRegistry<TrashBin>.Active())
        {
            if (b == null || !b.IsCan || b.Full != full || !b.Placed) continue;
            var d = b.transform.position - at; d.y = 0f;
            if (d.sqrMagnitude < least) { least = d.sqrMagnitude; best = b; }
        }
        return best;
    }

    /// <summary>A second line for the hover box of a can, a dumpster or a Sanitation Jack; empty for anything else.</summary>
    public static string HoverLine(Component thing)
    {
        var b = thing.GetComponentInChildren<TrashBin>();
        return b != null ? "\n" + b.Describe() : "";
    }

    public string Describe()
    {
        if (load.Total == 0) return "Empty";
        var parts = new System.Collections.Generic.List<string>();
        if (load.garbage > 0) parts.Add($"Garbage {load.garbage}");
        if (load.plastic > 0) parts.Add($"Plastic {load.plastic}");
        if (load.wood > 0) parts.Add($"Wood {load.wood}");
        return $"{string.Join(", ", parts)} ({load.Total} of {_capacity})";
    }

#if UNITY_EDITOR
    public void Setup(int capacity, TrashKind? only, Transform[] fills, float low, float high)
    { _capacity = capacity; _dumpster = only.HasValue; _only = only ?? default; _fills = fills; _low = low; _high = high; }
#endif
}
