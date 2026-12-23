using System;
using UnityEngine;
using UnityEngine.UIElements;
using static JobTalkUI;

/// <summary>Staff > Treats (2026-12-23): buy the crew donuts, pizza or a family day. The game keeps running behind it.
/// Own UIDocument above the HUD windows, registered as an auxiliary panel so Esc and Tab close it.</summary>
public class TreatsUI : MonoBehaviour, IUIPanel
{
    private static TreatsUI s_instance;
    private UIDocument _doc;
    private VisualElement _card;
    private Action _refresh;
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    public static bool Shown => s_instance != null && s_instance._card != null;

    public static void Toggle()
    {
        if (Shown) { s_instance.Hide(); return; }
        if (s_instance == null)
        {
            var go = new GameObject("[TreatsUI]") { hideFlags = HideFlags.HideInHierarchy };
            go.SetActive(false);   // settings first, then on
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<TreatsUI>();
            s_instance._doc = go.AddComponent<UIDocument>();
            s_instance._doc.panelSettings = SharedPanelSettings.Find();
            s_instance._doc.sortingOrder = UILayers.WindowAboveHud + 1f;
            go.SetActive(true);
        }
        s_instance.Show();
    }

    public bool IsOpen => _card != null;

    public void Show()
    {
        if (IsOpen) return;
        Build();
        UIKeyBindingManager.Instance?.RegisterAuxiliary(this);
    }

    public void Hide()
    {
        if (!IsOpen) return;
        _card.RemoveFromHierarchy();
        _card = null; _refresh = null;
    }

    private void Update()
    {
        if (_card == null) return;
        if (UIModalGuard.IsBlockingWorld) { Hide(); return; }
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0f) return;
        _tick = 0.5f;
        _refresh?.Invoke();
    }

    private void Build()
    {
        var root = _doc.rootVisualElement;
        Center(root);
        _card = Card("treats", 620f);
        root.Add(_card);
        _card.Add(TitleRow("Treats for the crew", Hide));
        _card.Add(Text("They make people feel appreciated, for a while. The same treat again within 3 days works half as well, then hardly at all.", 15, Dim));
        Row(Treat.Donuts, "Everyone at work feels a little more appreciated.");
        Row(Treat.Pizza, "Everyone at work feels appreciated and has fun. The floor crew takes 15 minutes in the break room. Badly paid people get half out of it.");
        Row(Treat.FamilyDay, "Everyone on staff, at work or at home, feels appreciated and has a lot of fun.");
        _refresh?.Invoke();
    }

    private void Row(Treat t, string what)
    {
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, backgroundColor = RowBg, marginTop = 10f, flexShrink = 0f,
            paddingLeft = 14f, paddingRight = 14f, paddingTop = 10f, paddingBottom = 10f } };
        Box(row, new Color(1f, 1f, 1f, 0.08f), 1f, 6f);
        var left = new VisualElement { style = { flexGrow = 1f, flexShrink = 1f, flexBasis = 0f, marginRight = 14f } };
        left.Add(Text(TreatService.Name(t), 18, Ink, true));
        left.Add(Text(what, 14, Dim));
        var state = Text("", 14, Dim, true);
        state.style.marginTop = 4f;
        left.Add(state);
        row.Add(left);
        var buy = Btn($"${TreatRules.Cost(t):N0}", Good, () => { if (TreatService.Buy(t)) Click(); _refresh?.Invoke(); });
        buy.style.width = 110f; buy.style.marginTop = 0f;
        row.Add(buy);
        _card.Add(row);
        _refresh += () =>
        {
            string no = TreatService.WhyNot(t);
            int n = TreatService.Guests(t).Count, repeat = TreatService.RepeatNow(t);
            buy.SetEnabled(no == null);
            state.text = no ?? $"For {n} {(n == 1 ? "person" : "people")}. " + (repeat == 0 ? "Full effect." : (repeat == 1 ? "Half the effect today" : "Hardly any effect today") + $", full again on {GameWeek.Label(TreatService.FreshOn(t))}.");
            state.style.color = no != null ? new Color(1f, 0.55f, 0.50f) : repeat == 0 ? EmployeeMorale.UpColor : new Color(1f, 0.72f, 0.25f);
        };
    }

    private static void Click() => AudioManager.Play("UIClick");
}
