using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static JobTalkUI;

/// <summary>After a fire (2026-12-26): what burnt, what new ones cost, and one button that puts them all back where they stood.</summary>
public class FireUI : MonoBehaviour, IUIPanel
{
    private static FireUI s_instance;
    private UIDocument _doc;
    private VisualElement _card;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    public static void Open()
    {
        if (s_instance == null)
        {
            var go = new GameObject("[FireUI]") { hideFlags = HideFlags.HideInHierarchy };
            go.SetActive(false);   // settings first, then on
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<FireUI>();
            s_instance._doc = go.AddComponent<UIDocument>();
            s_instance._doc.panelSettings = SharedPanelSettings.Find();
            s_instance._doc.sortingOrder = UILayers.WindowAboveHud + 1f;
            go.SetActive(true);
        }
        s_instance.Hide();
        s_instance.Show();
        AudioManager.Play("UIClick");
    }

    public bool IsOpen => _card != null;

    public void Show()
    {
        var lost = FireService.Lost();
        if (IsOpen || lost.Count == 0) return;
        var registry = FindAnyObjectByType<BuildMenuUI>()?.registry;
        var root = _doc.rootVisualElement;
        Center(root);
        _card = Card("fire", 520f);
        root.Add(_card);
        _card.Add(TitleRow("What the fire took", Hide));
        _card.Add(Text("Swept up and gone. New ones go exactly where the old ones stood.", 16, Dim));
        var list = new ScrollView { style = { maxHeight = 320f, marginTop = 10f, marginBottom = 10f } };
        foreach (var g in lost.GroupBy(t => (t.id, t.price)).OrderByDescending(g => g.Sum(t => t.price)))
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, flexShrink = 0f, paddingTop = 3f, paddingBottom = 3f, paddingRight = 10f } };
            string name = registry != null && registry.GetByID(g.Key.id) is { } d ? d.objName : "Something";
            row.Add(Text(g.Count() > 1 ? $"{name}  x{g.Count()}" : name, 17, Ink));
            row.Add(Text($"${g.Sum(t => t.price):N0}", 17, Ink, true));
            list.Add(row);
        }
        _card.Add(list);
        int price = FireService.LostPrice();
        bool can = GameCore.Services.ServiceLocator.TryGet<GameCore.Economy.MoneyService>(out var money) && money != null && money.CanAfford(price);
        if (!FireService.AllSwept) _card.Add(Text("More is still lying under the soot. Have the rest of the floor cleaned to get everything in one go.", 14, new Color(1f, 0.72f, 0.25f)));
        var buy = Btn($"Put it all back  ·  ${price:N0}", Good, () => { if (FireService.BuyBack()) AudioManager.Play("UIClick"); Hide(); });
        buy.SetEnabled(can);
        _card.Add(buy);
        if (!can) _card.Add(Text("You can't afford it right now.", 14, new Color(1f, 0.72f, 0.25f)));
        _card.Add(Btn("Leave the space empty", Plain, () => { FireService.Forget(); AudioManager.Play("UIClick"); Hide(); }));
        UIKeyBindingManager.Instance?.RegisterAuxiliary(this);
    }

    public void Hide()
    {
        if (!IsOpen) return;
        _card.RemoveFromHierarchy();
        _card = null;
    }

    private void Update() { if (_card != null && (UIModalGuard.IsBlockingWorld || FireService.Lost().Count == 0)) Hide(); }
}
