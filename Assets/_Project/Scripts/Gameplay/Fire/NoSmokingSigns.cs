using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The no smoking signs (Mr Savage, 2026-12-26): one in every office, one on the yard side of every other dock door, one beside the guard shack's door.
/// Worked out from what stands there, never saved and free. They hang on the wall piece itself, so they move, sink and go with it. Nobody obeys them.
/// </summary>
public class NoSmokingSigns : MonoBehaviour
{
    private static NoSmokingSigns s_instance;
    private static Material s_picture, s_plate;
    private static readonly Dictionary<string, Transform> s_rooms = new();
    private static readonly Dictionary<Transform, Transform> s_others = new();
    private float _next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_picture = s_plate = null; s_rooms.Clear(); s_others.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("NoSmokingSigns");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<NoSmokingSigns>();
    }

    public static bool IsOffice(RoomRecord r) => r != null && (RoomType)r.type is RoomType.BuyerOffice or RoomType.HrOffice;
    /// <summary>The sign in this office, or null.</summary>
    public static Transform In(RoomRecord r) => r != null && s_rooms.TryGetValue(r.id, out var t) ? t : null;

    private void Update()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 2f;
        foreach (var id in new List<string>(s_rooms.Keys)) if (s_rooms[id] == null || RoomService.Get(id) == null || !s_rooms[id].gameObject.activeInHierarchy) Take(s_rooms, id);
        foreach (var r in RoomService.All) if (IsOffice(r) && !s_rooms.ContainsKey(r.id)) Office(r);
        foreach (var t in new List<Transform>(s_others.Keys)) if (t == null || s_others[t] == null) s_others.Remove(t);
        foreach (var d in DockSlot.All)
            if (d != null && d.DoorNumber % 2 == 1 && !s_others.ContainsKey(d.transform)) s_others[d.transform] = Make(d.transform, new Vector3(2.3f, 2.1f, -0.18f), Vector3.back, 0.85f);
        foreach (var s in ShackDeck.Shacks)
            if (s != null && !s_others.ContainsKey(s.transform)) s_others[s.transform] = Make(s.transform, new Vector3(0.895f, 1.62f, 0.7f), Vector3.right, 0.34f);
    }

    private static void Take(Dictionary<string, Transform> from, string id) { if (from[id] != null) Destroy(from[id].gameObject); from.Remove(id); }

    /// <summary>On a straight wall with nothing standing in front of it, as far from the door as there is.</summary>
    private static void Office(RoomRecord r)
    {
        var grid = SceneLookup.On(r.level);
        if (grid == null) return;
        Vector2Int door = default; foreach (var p in r.pieces) if (RoomRules.IsDoor(p.id)) door = p.Cell;
        RoomRecord.Piece best = null; Vector2Int into = default; float far = -1f;
        foreach (var p in r.pieces)
        {
            if (p.id != RoomRules.WallId || RoomRules.IsCorner(r.Rect, p.Cell)) continue;
            var step = p.x == r.x ? Vector2Int.right : p.x == r.x + r.w - 1 ? Vector2Int.left : p.y == r.y ? Vector2Int.up : Vector2Int.down;
            bool free = true;
            foreach (var q in r.pieces) if (q.Cell == p.Cell + step) free = false;
            float d = (p.Cell - door).sqrMagnitude + (free ? 1000f : 0f);
            if (d > far) { far = d; best = p; into = step; }
        }
        var wall = best != null ? RoomService.Find(grid, best) : null;
        if (wall == null) return;
        var dir = wall.transform.InverseTransformDirection(new Vector3(into.x, 0f, into.y));
        s_rooms[r.id] = Make(wall.transform, dir * 0.20f + Vector3.up * 2.0f, dir, 0.62f);
    }

    /// <summary><paramref name="facing"/> = away from the wall, in the parent's own directions.</summary>
    private static Transform Make(Transform on, Vector3 at, Vector3 facing, float width)
    {
        if (s_picture == null) { s_picture = Resources.Load<Material>("Fire/NoSmokingSign"); s_plate = Resources.Load<Material>("Fire/SignPlate"); }
        var go = new GameObject("NoSmokingSign") { layer = on.gameObject.layer };
        go.transform.SetParent(on, false);
        go.transform.localPosition = at; go.transform.localRotation = Quaternion.LookRotation(-facing);
        void Part(PrimitiveType kind, Vector3 pos, Vector3 size, Material m)
        {
            var p = GameObject.CreatePrimitive(kind); Destroy(p.GetComponent<Collider>());
            p.layer = go.layer; p.transform.SetParent(go.transform, false); p.transform.localPosition = pos; p.transform.localScale = size;
            var r = p.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        float h = width * 1.25f;
        Part(PrimitiveType.Cube, Vector3.zero, new Vector3(width, h, 0.02f), s_plate);
        Part(PrimitiveType.Quad, new Vector3(0f, 0f, -0.013f), new Vector3(width, h, 1f), s_picture);
        return go.transform;
    }
}
