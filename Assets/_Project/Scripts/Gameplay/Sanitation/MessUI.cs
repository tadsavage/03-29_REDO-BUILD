using UnityEngine;
using UnityEngine.UIElements;
using static JobTalkUI;

/// <summary>Click a puddle or the blocked toilet (2026-12-24): what happened, how bad it is, and who should clean it up. The game keeps running.</summary>
public class MessUI : MonoBehaviour, IUIPanel
{
    private static MessUI s_instance;
    private UIDocument _doc;
    private VisualElement _card, _body;
    private int _id;
    private string _shown;
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    public static void Open(int id)
    {
        if (s_instance == null)
        {
            var go = new GameObject("[MessUI]") { hideFlags = HideFlags.HideInHierarchy };
            go.SetActive(false);   // settings first, then on
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<MessUI>();
            s_instance._doc = go.AddComponent<UIDocument>();
            s_instance._doc.panelSettings = SharedPanelSettings.Find();
            s_instance._doc.sortingOrder = UILayers.WindowAboveHud + 1f;
            go.SetActive(true);
        }
        s_instance.Hide();
        s_instance._id = id;
        s_instance.Show();
        AudioManager.Play("UIClick");
    }

    public bool IsOpen => _card != null;

    public void Show()
    {
        if (IsOpen || MessService.Get(_id) == null) return;
        var root = _doc.rootVisualElement;
        Center(root);
        _card = Card("mess", 500f);
        root.Add(_card);
        _card.Add(TitleRow(MessService.Get(_id).IsSoot ? "Burnt floor" : "Toilet trouble", Hide));
        _body = new VisualElement { style = { flexShrink = 0f } };
        _card.Add(_body);
        _shown = null;
        Refresh();
        UIKeyBindingManager.Instance?.RegisterAuxiliary(this);
    }

    public void Hide()
    {
        if (!IsOpen) return;
        _card.RemoveFromHierarchy();
        _card = _body = null;
    }

    private void Update()
    {
        if (_card == null) return;
        if (UIModalGuard.IsBlockingWorld) { Hide(); return; }
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0f) return;
        _tick = 0.4f;
        Refresh();
    }

    /// <summary>Redrawn only when something it says has changed, so a button is never replaced under the mouse.</summary>
    private void Refresh()
    {
        var m = MessService.Get(_id);
        if (m == null) { Hide(); return; }
        string noCrew = CleanupService.WhyNoSanitation(), noMoney = CleanupService.WhyNoPlumber(), status = m.Order == MessOrder.None ? null : CleanupService.Status(m);
        string now = $"{m.cells.Count}|{m.leaking}|{m.order}|{noCrew}|{noMoney}|{status}";
        if (now == _shown) return;
        _shown = now;
        _body.Clear();

        if (m.IsSoot) { Soot(m, noCrew, status); return; }
        var room = RoomService.Get(m.room);
        string where = room != null ? "the " + RoomRules.TitleOf((RoomType)room.type) : "a bathroom";
        _body.Add(Text($"{m.by} blocked a toilet in {where} at {GameWeek.Clock((int)(m.since % 1440))}.", 16, Ink));
        bool bad = m.cells.Count > 6;
        var size = Text($"{BathroomRules.Size(m.cells.Count)}: {m.cells.Count} square{(m.cells.Count == 1 ? "" : "s")} of floor" +
            (!m.leaking ? "." : m.cells.Count < BathroomRules.MaxCells ? ", and it is still spreading." : "."), 18, bad ? new Color(1f, 0.55f, 0.50f) : new Color(1f, 0.72f, 0.25f), true);
        size.style.marginTop = 8f; size.style.marginBottom = 6f;
        _body.Add(size);
        _body.Add(Text(m.leaking ? "That toilet is closed. Everybody who walks through this gets angry, and some slip." : "The toilet works again. The floor still has to be mopped.", 15, Dim));

        if (status != null)
        {
            var s = Text(status, 17, Ink, true); s.style.marginTop = 14f;
            _body.Add(s);
            return;
        }
        var send = Btn("Send sanitation  ·  free", Good, () => { CleanupService.SendSanitation(MessService.Get(_id)); AudioManager.Play("UIClick"); Refresh(); });
        send.style.marginTop = 14f; send.SetEnabled(noCrew == null);
        _body.Add(send);
        if (noCrew != null) _body.Add(Text(noCrew, 14, new Color(1f, 0.72f, 0.25f)));
        var call = Btn($"Call a plumber  ·  ${BathroomRules.PlumberPrice:N0}", Plain, () => { CleanupService.CallPlumber(MessService.Get(_id)); AudioManager.Play("UIClick"); Refresh(); });
        call.SetEnabled(noMoney == null);
        _body.Add(call);
        _body.Add(Text(noMoney ?? "Fixes the toilet and mops up too. About two hours until the van is here.", 14, noMoney != null ? new Color(1f, 0.72f, 0.25f) : Dim));
    }

    private void Soot(Mess m, string noCrew, string status)
    {
        _body.Add(Text($"There was a fire {m.by}. {m.cells.Count} square{(m.cells.Count == 1 ? " is" : "s are")} still black, and what burnt lies on {(m.cells.Count == 1 ? "it" : "them")}.", 16, Ink));
        if (FireService.StillBurning(m)) { _body.Add(Text("It is still burning. Nobody mops that.", 17, new Color(1f, 0.55f, 0.50f), true)); return; }
        _body.Add(Text("Once the floor is clean you can put new things there.", 15, Dim));
        if (status != null) { var s = Text(status, 17, Ink, true); s.style.marginTop = 14f; _body.Add(s); return; }
        var send = Btn("Send sanitation  ·  free", Good, () => { CleanupService.SendSanitation(MessService.Get(_id)); AudioManager.Play("UIClick"); Refresh(); });
        send.style.marginTop = 14f; send.SetEnabled(noCrew == null);
        _body.Add(send);
        if (noCrew != null) _body.Add(Text(noCrew, 14, new Color(1f, 0.72f, 0.25f)));
    }
}
