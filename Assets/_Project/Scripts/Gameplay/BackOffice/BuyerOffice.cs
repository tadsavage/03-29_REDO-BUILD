using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A placed Buyer's Office (Tools > Back Office > Build Office Prefab). The Buyer (<see cref="BuyerService"/>) works at the desk of
/// the first office she can find: she walks to <see cref="DoorPoint"/> (the glass door), then to <see cref="SeatPoint"/> beside her chair.
/// Like <see cref="BreakRoom"/>, only enabled instances count: the build-mode ghost and an undone placement are never an office.
/// </summary>
public class BuyerOffice : MonoBehaviour
{
    private static readonly List<BuyerOffice> s_all = new();
    /// <summary>The list this kind of office is on (<see cref="HrOffice"/> has its own).</summary>
    protected virtual List<BuyerOffice> Registry => s_all;
    public static IReadOnlyList<BuyerOffice> All => s_all;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_all.Clear();

    private Transform _seat, _door;
    private Seat _chair;
    private Renderer _keyboard, _mouse, _monitor;
    private Transform _mouseT;
    private Vector3 _mouseHome;
    private GameObject _screen;
    private Light _screenLight;
    private float _screenFlicker;

    protected virtual void Awake()
    {
        _seat = transform.Find("BuyerSeat");
        _door = transform.Find("BuyerDoor");
        foreach (var s in GetComponentsInChildren<Seat>(true)) if (!IsVisitorSeat(s)) { _chair = s; break; }
        foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
        {
            if (r.name == "Keyboard") _keyboard = r;
            else if (r.name == "Mouse") _mouse = r;
            else if (r.name == "Monitor") _monitor = r;
        }
        if (_mouse != null) { _mouseT = _mouse.transform; _mouseHome = _mouseT.localPosition; }
    }

    /// <summary>A desk in a drag-out room: the chair and the computer are separate placed pieces.</summary>
    public void Bind(Transform desk, Seat chair, Renderer keyboard, Renderer mouse, Renderer monitor)
    {
        _desk = desk;
        _chair = chair; _keyboard = keyboard; _mouse = mouse; _monitor = monitor;
        if (chair != null) chair.buyerOnly = true;
        if (_mouse != null) { _mouseT = _mouse.transform; _mouseHome = _mouseT.localPosition; }
    }

    private Transform _desk;
    public bool IsBoundTo(Transform desk) => _desk != null && _desk == desk;

    /// <summary>Where they stand to sit down, facing the desk, and the square outside the door.</summary>
    public void SetPoints(Vector3 stand, Quaternion facing, Vector3 door)
    {
        _seat.SetPositionAndRotation(stand, facing);
        _door.position = door;
    }

    /// <summary>One buyer per desk: the nearest one nobody else sits at, else simply the nearest.</summary>
    public static BuyerOffice For(EmployeeIdentity e)
    {
        BuyerOffice best = null; float bestD = float.MaxValue;
        foreach (var o in s_all)
        {
            if (o == null || o.Chair == null || (o.Chair.Occupant != null && o.Chair.Occupant != e)) continue;
            float d = o.Chair.Occupant == e ? -1f : (o.transform.position - e.transform.position).sqrMagnitude;
            if (d < bestD) { bestD = d; best = o; }
        }
        return best != null ? best : Nearest(s_all, e.transform.position);
    }

    /// <summary>The chair across the desk (HR only).</summary>
    protected virtual bool IsVisitorSeat(Seat s) => false;

    private void OnEnable() { if (!Registry.Contains(this)) Registry.Add(this); }
    private void OnDisable() { Registry.Remove(this); SetScreen(false); }

    /// <summary>Her office chair (buyer-only), or null on an office built before chairs could be sat in.</summary>
    public Seat Chair => _chair;
    /// <summary>The middle of the keyboard's top, or null.</summary>
    public Vector3? KeyboardPoint => _keyboard != null ? _keyboard.bounds.center + Vector3.up * _keyboard.bounds.extents.y : (Vector3?)null;
    public Vector3? MousePoint => _mouse != null ? _mouse.bounds.center + Vector3.up * _mouse.bounds.extents.y : (Vector3?)null;

    /// <summary>Slides the mouse by <paramref name="offset"/> (world, flat) from where it rests; Vector3.zero puts it back.</summary>
    public void NudgeMouse(Vector3 offset)
    {
        if (_mouseT == null) return;
        offset.y = 0f;
        _mouseT.localPosition = _mouseHome + (_mouseT.parent != null ? _mouseT.parent.InverseTransformVector(offset) : offset);
    }

    /// <summary>The monitor glows blue while she sits at it (a glowing panel on the screen side and a faint blue light on her face).</summary>
    public void SetScreen(bool on)
    {
        if (on && _screen == null) BuildScreen();
        if (_screen != null) _screen.SetActive(on);
        if (!on) NudgeMouse(Vector3.zero);
    }

    private void BuildScreen()
    {
        if (_monitor == null) return;
        var b = _monitor.bounds;
        // The screen faces the chair: the monitor's flat axis that points toward it.
        Vector3 toChair = (_chair != null ? _chair.transform.position : SeatPoint) - b.center; toChair.y = 0f;
        Vector3 face = Mathf.Abs(toChair.x) > Mathf.Abs(toChair.z) ? new Vector3(Mathf.Sign(toChair.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(toChair.z));
        float depth = Mathf.Abs(face.x) > 0f ? b.extents.x : b.extents.z;
        float width = Mathf.Abs(face.x) > 0f ? b.size.z : b.size.x;

        _screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
        _screen.name = "ScreenGlow";
        Destroy(_screen.GetComponent<Collider>());
        var mr = _screen.GetComponent<MeshRenderer>();
        mr.sharedMaterial = BreakProps.Screen;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _screen.transform.SetParent(transform, true);
        // A quad shows its face toward -Z: point its +Z away from the chair. Sits a hair in front of the monitor, a bit above its middle
        // (the stand is the bottom of the bounds).
        _screen.transform.rotation = Quaternion.LookRotation(-face, Vector3.up);
        _screen.transform.position = b.center + face * (depth + 0.004f) + Vector3.up * b.size.y * 0.08f;
        _screen.transform.localScale = new Vector3(width * 0.86f, b.size.y * 0.68f, 1f);

        var lightGo = new GameObject("ScreenLight");
        lightGo.transform.SetParent(_screen.transform, false);
        lightGo.transform.position = _screen.transform.position + face * 0.25f;
        _screenLight = lightGo.AddComponent<Light>();
        _screenLight.type = LightType.Point;
        _screenLight.color = new Color(0.45f, 0.7f, 1f);
        _screenLight.range = 1.6f;
        _screenLight.intensity = 0.9f;
        _screenLight.shadows = LightShadows.None;
    }

    private void Update()
    {
        // A gentle flicker while it is on, like a page scrolling.
        if (_screenLight == null || !_screen.activeSelf) return;
        _screenFlicker += Time.deltaTime;
        _screenLight.intensity = 0.8f + Mathf.PerlinNoise(_screenFlicker * 1.7f, 0.3f) * 0.35f;
    }

    /// <summary>Where she stands to work (facing the desk).</summary>
    public Vector3 SeatPoint => _seat != null ? _seat.position : transform.position;
    public Quaternion SeatRotation => _seat != null ? _seat.rotation : transform.rotation;
    /// <summary>Just outside the glass door.</summary>
    public Vector3 DoorPoint => _door != null ? _door.position : transform.position;

    /// <summary>The office nearest <paramref name="from"/>, or null when none is placed.</summary>
    public static BuyerOffice Nearest(Vector3 from) => Nearest(s_all, from);

    protected static BuyerOffice Nearest(List<BuyerOffice> all, Vector3 from)
    {
        BuyerOffice best = null; float bestD = float.MaxValue;
        foreach (var o in all)
        {
            if (o == null) continue;
            float d = (o.transform.position - from).sqrMagnitude;
            if (d < bestD) { bestD = d; best = o; }
        }
        return best;
    }
}
