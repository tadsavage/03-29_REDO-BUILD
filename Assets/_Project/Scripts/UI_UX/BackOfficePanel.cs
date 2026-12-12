using System.Collections.Generic;
using GameCore.Economy;
using GameCore.Services;
using UnityEngine;
using UnityEngine.UIElements;
using K = StaffUIKit;

/// <summary>
/// BACK OFFICE (STAFF bar): specialist staff you pay by the hour for quality-of-life chores. Today: the Buyer (levels I and II).
/// A tick box hires her; ticking the other level swaps her. Pay follows the player's Admin wages (BackOfficeService).
/// No hotkey; opened from the STAFF bar through <see cref="Instance"/>. New specialists become another card in <see cref="Rebuild"/>.
/// </summary>
public class BackOfficePanel : IUIPanel
{
    public static BackOfficePanel Instance { get; private set; }

    private readonly VisualElement _overlay;
    private readonly VisualElement _body;
    private bool _open;
    private IVisualElementScheduledItem _tick;

    public BackOfficePanel(VisualElement root)
    {
        Instance = this;
        _overlay = new VisualElement { name = "BackOfficeOverlay", pickingMode = PickingMode.Position };
        _overlay.style.position = Position.Absolute;
        _overlay.style.left = _overlay.style.right = _overlay.style.top = _overlay.style.bottom = 0;
        _overlay.style.alignItems = Align.Center;
        _overlay.style.justifyContent = Justify.Center;
        _overlay.style.backgroundColor = new Color(0, 0, 0, 0.45f);

        var card = new VisualElement();
        card.style.width = 620;
        card.style.backgroundColor = K.Bg;
        K.Box(card, K.Border, 2, 14);
        K.Pad(card, 20, 22);

        var head = new VisualElement();
        head.style.flexDirection = FlexDirection.Row;
        head.style.alignItems = Align.Center;
        var titles = new VisualElement { style = { flexGrow = 1 } };
        titles.Add(K.Text("BACK OFFICE", 24, K.Title, true));
        titles.Add(K.Text("Specialists you pay by the hour. Hours 9 to 5, lunch at noon.", 13, K.Subtle));
        head.Add(titles);
        head.Add(K.Ghost("CLOSE", Hide, 13));
        card.Add(head);
        card.Add(K.Spacer(h: 14));

        _body = new VisualElement();
        card.Add(_body);
        _overlay.Add(card);
        _overlay.style.display = DisplayStyle.None;
        root.Add(_overlay);

        // A click on the dim backdrop (not the card) closes it.
        _overlay.RegisterCallback<PointerDownEvent>(e => { if (e.target == _overlay) Hide(); });
    }

    public bool IsOpen => _open;
    public void Toggle() { if (_open) Hide(); else Show(); }

    public void Show()
    {
        _open = true;
        Rebuild();
        _overlay.style.display = DisplayStyle.Flex;
        UIInputGuard.RaiseToFront(_overlay);
        if (ServiceLocator.TryGet(out BackOfficeService svc) && svc != null) { svc.OnChanged -= Rebuild; svc.OnChanged += Rebuild; }
        _tick ??= _overlay.schedule.Execute(Rebuild).Every(2000);
        _tick.Resume();
    }

    public void Hide()
    {
        _open = false;
        _overlay.style.display = DisplayStyle.None;
        _tick?.Pause();
        if (ServiceLocator.TryGet(out BackOfficeService svc) && svc != null) svc.OnChanged -= Rebuild;
    }

    public void Dispose() { if (_overlay.parent != null) _overlay.RemoveFromHierarchy(); if (Instance == this) Instance = null; }

    private void Rebuild()
    {
        if (!_open) return;
        _body.Clear();
        if (!ServiceLocator.TryGet(out BackOfficeService svc) || svc == null)
        {
            _body.Add(K.Text("The Back Office is not available yet.", 14, K.Subtle));
            return;
        }

        _body.Add(K.Text("BUYER", 13, K.Subtle, true));
        _body.Add(K.Spacer(h: 6));
        _body.Add(BuyerCard(svc, 1));
        _body.Add(K.Spacer(h: 8));
        _body.Add(BuyerCard(svc, 2));
        _body.Add(K.Spacer(h: 12));

        int adminCount;
        bool real = svc.RateFromAdmins(out adminCount);
        _body.Add(K.Text(real
            ? $"Pay follows your {adminCount} Admin employee(s): their average wage. Buyer II earns {BackOfficeService.LevelTwoPayMultiple:0.#}x."
            : $"No Admins on the payroll yet, so the Buyer is paid the typical admin rate (${BackOfficeService.DefaultAdminRate}/hr). Buyer II earns {BackOfficeService.LevelTwoPayMultiple:0.#}x.", 12, K.Faint));
        _body.Add(K.Text("More specialists will join this list later.", 12, K.Faint));
    }

    private VisualElement BuyerCard(BackOfficeService svc, int level)
    {
        bool on = svc.BuyerLevel == level;
        var row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
        row.style.alignItems = Align.Center;
        row.style.backgroundColor = on ? K.CardHi : K.Card;
        K.Box(row, on ? K.Orange : K.BlueEdge, 2, 10);
        K.Pad(row, 12, 14);

        var check = new Toggle { value = on };
        check.style.marginRight = 12;
        check.style.flexShrink = 0;
        check.RegisterValueChangedCallback(e => svc.SetBuyerLevel(e.newValue ? level : 0));
        row.Add(check);

        var mid = new VisualElement { style = { flexGrow = 1, flexShrink = 1 } };
        var top = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
        top.Add(K.Text(BackOfficeService.BuyerTitle(level), 18, K.Title, true));
        top.Add(K.Spacer(w: 10));
        top.Add(K.Text($"${svc.BuyerRate(level)}/hr", 15, K.Good, true));
        mid.Add(top);
        var blurb = K.Text(BackOfficeService.BuyerBlurb(level), 12, K.Subtle);
        blurb.style.whiteSpace = WhiteSpace.Normal;
        blurb.style.marginTop = 3;
        mid.Add(blurb);
        if (on) mid.Add(K.Text(svc.StatusText(), 12, svc.AtDesk() ? K.Good : K.Warn, true));
        row.Add(mid);
        return row;
    }
}
