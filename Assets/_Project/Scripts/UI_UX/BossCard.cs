using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

/// <summary>The boss's ID badge (Mr Savage, 2026-12-30): click yourself in V. Drawn by <see cref="IdBadge"/>, like every employee's:
/// company, live photo, name, badge number, the newest titles and the Boss File button. X or a right-click closes it.</summary>
public static class BossCard
{
    private static VisualElement s_root;
    private static GameObject s_camera;
    private static RenderTexture s_photo;

    public static bool IsOpen => s_root != null && s_root.panel != null;

    /// <summary>head = the boss's head bone, body = who turns and walks.</summary>
    public static void Show(Transform head, Transform body)
    {
        Close();
        VisualElement host = null;
        foreach (var doc in Object.FindObjectsByType<UIDocument>())
        {
            var info = doc.rootVisualElement?.Q<VisualElement>("employee-info-panel");
            if (info != null) { host = info.parent; break; }
        }
        if (host == null) { Debug.LogWarning("[BossCard] The HUD is not there; no card."); return; }
        var infoUi = Object.FindAnyObjectByType<EmployeeInfoUI>();
        if (infoUi != null) infoUi.Hide();

        var facts = BossFile.Facts();
        var profile = ManagerProfileStore.Load();
        string badgeNo = profile?.employeeId ?? "WHSE-001";

        var root = new VisualElement { name = "boss-badge" };
        var card = IdBadge.Dress(root);
        card.RegisterCallback<PointerDownEvent>(e => { if (e.button == 1) { Close(); e.StopPropagation(); } });
        card.Add(IdBadge.Header("MANAGEMENT", out _));
        var photo = IdBadge.Photo();
        if (head != null && body != null) photo.style.backgroundImage = Background.FromRenderTexture(Shoot(head, body));
        card.Add(photo);
        var name = IdBadge.Name();
        IdBadge.SetName(name, string.IsNullOrEmpty(profile?.name) ? "The Boss" : profile.name);
        card.Add(name);
        card.Add(IdBadge.Number(badgeNo));
        card.Add(TitleList(facts.record));
        card.Add(Foot(badgeNo));
        card.Add(IdBadge.CloseButton(Close));

        host.Add(root);
        s_root = root;
        IdBadge.Swing(root);
        root.schedule.Execute(() => Aim(head, body, 0.2f)).Every(16);
    }

    public static void Close()
    {
        s_root?.RemoveFromHierarchy();
        s_root = null;
        if (s_camera != null) Object.Destroy(s_camera);
        s_camera = null;
        if (s_photo != null) { s_photo.Release(); Object.Destroy(s_photo); }
        s_photo = null;
    }

    // ─── Parts ────────────────────────────────────────────────────────────────────────────────────────
    /// <summary>The newest title on a dark plate, the older ones under it.</summary>
    private static VisualElement TitleList(BossRecord record)
    {
        var box = new VisualElement { pickingMode = PickingMode.Ignore };
        box.style.marginTop = 12f;
        box.style.paddingLeft = box.style.paddingRight = IdBadge.Margin;
        bool first = true;
        foreach (var t in BossFileRules.Shown(record))
        {
            var line = IdBadge.Text(t.name, first ? 16 : 14, first ? Color.white : IdBadge.Ink, first);
            line.pickingMode = PickingMode.Position;
            line.style.paddingTop = line.style.paddingBottom = first ? 5f : 3.5f;
            if (first)
            {
                line.style.backgroundColor = IdBadge.Navy;
                line.style.marginBottom = 3f;
                IdBadge.Round(line, 5f);
            }
            else
            {
                line.style.borderBottomWidth = 1f;
                line.style.borderBottomColor = IdBadge.Hair;
            }
            RuntimeTooltip.Attach(line, t.why);
            box.Add(line);
            first = false;
        }
        if (box.childCount > 1) box[box.childCount - 1].style.borderBottomWidth = 0f;
        return box;
    }

    private static VisualElement Foot(string badgeNo)
    {
        var foot = new VisualElement { pickingMode = PickingMode.Ignore };
        foot.style.marginTop = 10f;
        foot.style.paddingLeft = foot.style.paddingRight = IdBadge.Margin;
        var bars = new PalletCard.Barcode(IdBadge.Ink) { Code = badgeNo };
        bars.style.flexGrow = 0f;
        bars.style.height = 24f;
        foot.Add(bars);

        var file = IdBadge.Button("Boss File", () =>
        {
            Close();
            if (EmployeeListPanelController.Instance != null) EmployeeListPanelController.Instance.OpenBossFile();
        });
        file.style.alignSelf = Align.Center;
        file.style.width = 112f;
        file.style.marginTop = 12f;
        foot.Add(file);
        return foot;
    }

    /// <summary>A live head-and-shoulders camera on the boss; it sees 1.4 m, so the warehouse behind them is cut away.</summary>
    private static RenderTexture Shoot(Transform head, Transform body)
    {
        s_photo = new RenderTexture(492, 558, 24, RenderTextureFormat.ARGB32) { name = "BossBadge", antiAliasing = 4 };
        s_camera = new GameObject("[BossBadgeCamera]") { hideFlags = HideFlags.DontSave };
        var cam = s_camera.AddComponent<Camera>();
        cam.targetTexture = s_photo;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = IdBadge.Backdrop;
        cam.fieldOfView = 28f;
        cam.nearClipPlane = 0.2f;
        cam.farClipPlane = 1.4f;
        cam.GetUniversalAdditionalCameraData().SetRenderer(EmployeePhotoBooth.PortraitRendererIndex());
        Aim(head, body, 1f);
        return s_photo;
    }

    /// <summary>Straight in front of the face. follow = how much of the way it goes: the sway of the idle pose stays visible, but never leaves the frame.</summary>
    private static void Aim(Transform head, Transform body, float follow)
    {
        if (s_camera == null || head == null || body == null) return;
        var cam = s_camera.transform;
        Vector3 to = head.position + body.forward * 0.95f;
        cam.position = (to - cam.position).sqrMagnitude > 0.09f ? to : Vector3.Lerp(cam.position, to, follow);   // walking or turning: at once
        cam.rotation = Quaternion.LookRotation(-body.forward);
    }
}
