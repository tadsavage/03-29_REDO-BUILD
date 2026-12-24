using UnityEngine;
using UnityEngine.UIElements;
using static JobTalkUI;

/// <summary>Staff &gt; Pest Control (2026-12-24): how many rats, what they have cost, how often the exterminator comes. The game keeps running.</summary>
public class PestUI : MonoBehaviour, IUIPanel
{
    private static PestUI s_instance;
    private UIDocument _doc;
    private VisualElement _card, _body;
    private string _shown;
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    public static bool Shown => s_instance != null && s_instance._card != null;
    public static void Toggle() { if (Shown) s_instance.Hide(); else Open(); }

    public static void Open()
    {
        if (s_instance == null)
        {
            var go = new GameObject("[PestUI]") { hideFlags = HideFlags.HideInHierarchy };
            go.SetActive(false);   // settings first, then on
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<PestUI>();
            s_instance._doc = go.AddComponent<UIDocument>();
            s_instance._doc.panelSettings = SharedPanelSettings.Find();
            s_instance._doc.sortingOrder = UILayers.WindowAboveHud + 1f;
            go.SetActive(true);
        }
        if (Shown) return;
        s_instance.Show();
        AudioManager.Play("UI_Open");
    }

    public bool IsOpen => _card != null;

    public void Show()
    {
        if (IsOpen) return;
        var root = _doc.rootVisualElement;
        Center(root);
        _card = Card("pests", 640f);
        root.Add(_card);
        _card.Add(TitleRow("Pest control", Hide));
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
        var s = PestService.State;
        var contract = (PestContract)s.contract;
        string why = PestService.WhyNotCall();
        int days = s.since < 0 ? 0 : (int)((PestService.Now - s.since) / 24) + 1;
        string now = $"{s.rats.Count}|{s.nests.Count}|{s.ruined.Count}|{s.contract}|{s.nextVisit}|{days}|{why}";
        if (now == _shown) return;
        _shown = now;
        _body.Clear();

        _body.Add(Text(s.rats.Count == 0 ? "No rats that anyone knows of." : $"{s.rats.Count} {(s.rats.Count == 1 ? "rat" : "rats")} in the building, day {days}. {s.nests.Count} pallets with a nest.", 20, s.rats.Count == 0 ? Good : Color.white));
        if (s.ruined.Count > 0) _body.Add(Text($"Pallets ruined by rats so far: {s.ruined.Count}. They can only go in a dumpster.", 16, Dim));
        _body.Add(Text("Rot and dirty floors bring them in. They double every night and get bigger, and bigger rats ruin pallets faster.", 16, Dim));

        _body.Add(Text($"Contract: ${PestRules.VisitCost:N0} a visit, at 09:00. More visits keep more out and catch more.", 16, Color.white));
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, flexShrink = 0f, marginTop = 6f, marginBottom = 10f } };
        foreach (PestContract c in System.Enum.GetValues(typeof(PestContract)))
        {
            var pick = c;
            var b = Btn(c.ToString(), c == contract ? Good : Plain, () => { AudioManager.Play("UIClick"); PestService.SetContract(pick); _tick = 0f; });
            b.style.width = 138f; b.style.height = 36f; b.style.marginRight = 8f;
            row.Add(b);
        }
        _body.Add(row);
        if (s.nextVisit >= 0) _body.Add(Text($"Next visit: day {s.nextVisit / 24}, {GameWeek.Clock((int)(s.nextVisit % 24) * 60)}.", 16, Dim));

        var call = Btn($"Send him now (${PestRules.CallCost:N0})", why == null ? Good : Plain, () => { AudioManager.Play("UIClick"); if (PestService.WhyNotCall() == null) PestService.Visit(true); _tick = 0f; });
        call.style.height = 40f;
        _body.Add(call);
        if (why != null) _body.Add(Text(why, 15, Dim));
    }
}
