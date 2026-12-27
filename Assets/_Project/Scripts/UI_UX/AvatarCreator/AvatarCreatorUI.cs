using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>The avatar creator's screen: shows and changes one <see cref="ManagerProfile"/>. Nothing is stored before CONTINUE.</summary>
[RequireComponent(typeof(UIDocument))]
public class AvatarCreatorUI : MonoBehaviour
{
    [SerializeField] private AvatarCreatorStage _stage;
    [SerializeField] private AvatarAppearanceController _appearance;
    [SerializeField] private AvatarCameraController _camera;
    [Tooltip("Loops while this is its own scene. During a game the game's music goes on.")]
    [SerializeField] private AudioSource _music;
    [SerializeField, Range(0f, 1f)] private float _musicLoudness = 0.6f;
    [Tooltip("Everything made from the profile goes on this layer, so the badge camera sees only the manager.")]
    [SerializeField] private int _avatarLayer = 27;

    private const string MusicKey = "MusicVolume", NameKey = "PlayerName";
    private const float WheelStep = 0.09f;
    private static readonly Color TileColor = new Color32(0x33, 0x41, 0x55, 255);

    private AvatarPartLibrary _lib;
    private ManagerProfile _me;
    private bool _editing;                                   // there was a manager already
    private Dictionary<string, string> _shown = new();       // what is really worn, after locks and the NSFW switch
    private readonly Dictionary<string, ManagerProfile> _otherLook = new();   // the clothes of the man come back when the woman is left again
    private readonly Queue<(VisualElement tile, IAvatarPart part)> _pictures = new();
    private int _tab;
    private string _slot = "torso";                          // which worn thing the colours belong to
    private RenderTexture _portrait;
    private bool _dirty;

    private VisualElement _root, _view, _confirm, _tabs, _clothColor;
    private TextField _name, _confirmName;
    private Label _itemName, _confirmError;
    private ScrollView _items;
    private Slider _height, _zoom;

    private void Start()
    {
        _root = GetComponent<UIDocument>().rootVisualElement;
        _lib = ModularAvatarAssembler.LoadLibrary();
        if (_root == null || _lib == null) { Debug.LogError("[AvatarCreator] No screen or no avatar parts."); return; }

        var saved = ManagerProfileStore.Load();
        _editing = saved != null;
        _me = saved ?? NewManager();

        _view = _root.Q("view");
        _confirm = _root.Q("confirm");
        _tabs = _root.Q("tabs");
        _items = _root.Q<ScrollView>("items");
        _itemName = _root.Q<Label>("item-name");
        _clothColor = _root.Q("cloth-color");
        _confirmError = _root.Q<Label>("confirm-error");
        WireHeader();
        WireIdentity();
        WireView();
        WireConfirm();
        _root.Q<Button>("random").clicked += () => { ManagerCatalog.Randomize(_lib, _me, new System.Random()); _otherLook.Clear(); FillAll(); };
        if (_editing)
        {
            _root.Q<Label>("title").text = "GENERAL MANAGER // EDIT APPEARANCE";
            _root.Q<Label>("subtitle").text = "FACILITY ENROLLMENT // DOSSIER ON FILE";
            _root.Q<Button>("create").text = "SAVE CHANGES";
            _root.Q<Label>("confirm-title").text = "UPDATE YOUR DOSSIER";
        }

        _portrait = new RenderTexture(288, 360, 24, RenderTextureFormat.ARGB32) { name = "ManagerBadge", antiAliasing = 4 };
        _camera.BadgeCamera.targetTexture = _portrait;
        _root.Q("portrait").style.backgroundImage = Background.FromRenderTexture(_portrait);
        _camera.KeysBlocked = () => IsTyping || IsConfirming;
        _appearance.Changed += OnAvatar;
        DirtyDev.Changed += OnDirtyDev;
        FillAll();
        Rebuild();
        _camera.Snap();
    }

    private void OnDestroy()
    {
        DirtyDev.Changed -= OnDirtyDev;
        if (_appearance != null) _appearance.Changed -= OnAvatar;
        if (_portrait != null) { _portrait.Release(); Destroy(_portrait); }
    }

    private void Update()
    {
        if (_me == null) return;
        if (_dirty) Rebuild();          // at most once a frame, however many clicks
        else if (_pictures.Count > 0)   // one picture a frame: opening a tab never stops the show
        {
            var (tile, part) = _pictures.Dequeue();
            if (tile.panel != null) tile.Q("picture").style.backgroundImage = AODPreviewStage.GetOrCaptureThumbnail(_lib, part, AvatarCreatorStage.InGame ? TileColor.gamma : TileColor);
        }
        if (IsConfirming && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ShowConfirm(false);
    }

    private ManagerProfile NewManager()
    {
        var p = new ManagerProfile { name = ManagerProfile.CleanName(PlayerPrefs.GetString(NameKey, "")), employeeId = ManagerProfile.NewId(new System.Random()), skin = 3 };
        ManagerCatalog.Dress(_lib, p);
        return p;
    }

    private bool IsTyping => _root.focusController?.focusedElement is VisualElement e && (e is TextField || e.GetFirstAncestorOfType<TextField>() != null);
    private bool IsConfirming => _confirm.resolvedStyle.display == DisplayStyle.Flex;

    // ── The avatar ──

    private void Rebuild()
    {
        _dirty = false;
        _appearance.Apply(_me);
        _camera.SetHeight(_me.heightCm);
    }

    private void OnAvatar(GameObject avatar)
    {
        foreach (var t in avatar.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = _avatarLayer;
    }

    private void OnDirtyDev() { RefreshNsfw(); FillAll(); }

    /// <summary>After any change of look.</summary>
    private void Changed()
    {
        _shown = ManagerCatalog.Resolve(_lib, _me);
        _dirty = true;
    }

    // ── Header ──

    private void WireHeader()
    {
        _root.Q<Button>("back").clicked += () => _stage.Close();
        var volume = _root.Q<Slider>("music");
        float level = PlayerPrefs.GetFloat(MusicKey, 0.7f);
        volume.SetValueWithoutNotify(level);
        if (_music != null)
        {
            _music.loop = true;
            _music.volume = level * _musicLoudness;
            if (!AvatarCreatorStage.InGame && _music.clip != null) _music.Play();
        }
        volume.RegisterValueChangedCallback(e =>
        {
            PlayerPrefs.SetFloat(MusicKey, e.newValue);
            if (_music != null) _music.volume = e.newValue * _musicLoudness;
            if (AudioManager.instance != null) AudioManager.instance.SetMusicVolume(e.newValue);
        });
        var nsfw = _root.Q<Button>("nsfw");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        nsfw.clicked += () => DirtyDev.Enabled = !DirtyDev.Enabled;
        RefreshNsfw();
#else
        nsfw.style.display = DisplayStyle.None;
#endif
    }

    private void RefreshNsfw()
    {
        var b = _root.Q<Button>("nsfw");
        b.text = DirtyDev.Enabled ? "NSFW: ON" : "NSFW: OFF";
        b.EnableInClassList("is-on", DirtyDev.Enabled);
    }

    // ── Left side ──

    private void WireIdentity()
    {
        _name = _root.Q<TextField>("name");
        _name.RegisterValueChangedCallback(e => { _me.name = e.newValue; FillBadge(); });
        LeaveOnEnter(_name, null);
        _height = _root.Q<Slider>("height");
        _height.RegisterValueChangedCallback(e =>
        {
            _me.heightCm = Mathf.Round(e.newValue);
            _root.Q<Label>("height-text").text = ManagerProfile.HeightText(_me.heightCm);
            _appearance.SetHeight(_me.heightCm);
            _camera.SetHeight(_me.heightCm);
        });
    }

    private void FillAll()
    {
        Changed();
        _name.SetValueWithoutNotify(_me.name);
        _root.Q<Label>("id").text = _me.employeeId;
        _height.SetValueWithoutNotify(_me.heightCm);
        _root.Q<Label>("height-text").text = ManagerProfile.HeightText(_me.heightCm);
        FillBadge();
        FillLooks();
        FillTabs();
        FillItems();
    }

    private void FillBadge()
    {
        string shown = ManagerProfile.CleanName(_me.name);
        _root.Q<Label>("badge-name").text = shown.Length > 0 ? shown.ToUpperInvariant() : "- - -";
        _root.Q<Label>("badge-id").text = _me.employeeId;
    }

    private void FillLooks()
    {
        Segments("gender", new[] { "MAN", "WOMAN" }, _me.gender == "female" ? 1 : 0, i => SetGender(i == 1 ? "female" : "male"));
        Segments("body", new[] { "SKINNY", "REGULAR", "BIG-BONED" }, _me.body == ManagerBody.Skinny ? 0 : _me.body == ManagerBody.Regular ? 1 : 2,
            i => { _me.body = i == 0 ? ManagerBody.Skinny : i == 1 ? ManagerBody.Regular : ManagerBody.BigBoned; });
        Swatches(_root.Q("skin"), ManagerPalette.Skin, _me.skin, false, i => _me.skin = i);
        Swatches(_root.Q("hair-color"), ManagerPalette.Hair, _me.Get("hair")?.color ?? -1, true, i => _me.Set("hair", _shown["hair"], i));
        Swatches(_root.Q("brow-color"), ManagerPalette.Hair, _me.browColor, true, i => _me.browColor = i);
        Stepper("head", "HEAD", "head");
        Stepper("glasses", "GLASSES", "glasses");
        Stepper("hair", "STYLE", "hair");
        Stepper("beard", "BEARD", "facialhair");
    }

    private void SetGender(string gender)
    {
        if (gender == _me.gender) return;
        _otherLook[_me.gender] = _me.Copy();
        _me.gender = gender;
        if (_otherLook.TryGetValue(gender, out var before)) _me.worn = before.worn;
        else ManagerCatalog.Dress(_lib, _me);
        FillAll();
    }

    private void Segments(string holder, string[] names, int on, Action<int> pick)
    {
        var row = _root.Q(holder);
        row.Clear();
        for (int i = 0; i < names.Length; i++)
        {
            int k = i;
            var b = new Button(() => { pick(k); Changed(); FillLooks(); }) { text = names[i] };
            b.AddToClassList("ac-button");
            b.EnableInClassList("is-on", i == on);
            row.Add(b);
        }
    }

    private void Swatches(VisualElement row, Color32[] colors, int on, bool original, Action<int> pick)
    {
        row.Clear();
        for (int i = original ? -1 : 0; i < colors.Length; i++)
        {
            int k = i;
            var b = new Button { text = i < 0 ? "/" : "", tooltip = i < 0 ? "As it was made" : "" };
            b.clicked += () =>
            {
                pick(k);
                Changed();
                foreach (var other in row.Children()) other.EnableInClassList("is-on", other == b);
            };
            b.AddToClassList("ac-swatch");
            b.EnableInClassList("is-on", i == on);
            if (i >= 0) b.style.backgroundColor = (Color)colors[i];
            row.Add(b);
        }
    }

    /// <summary>"&lt; name &gt;" through everything this slot can be. Hidden when there is nothing to choose.</summary>
    private void Stepper(string holder, string caption, string key)
    {
        var row = _root.Q(holder);
        row.Clear();
        var names = new List<string>(); var parts = new List<string>();
        if (ManagerCatalog.MayBeEmpty(key)) { names.Add("None"); parts.Add(""); }
        foreach (var p in ManagerCatalog.Items(_lib, _me.gender, key))
            if (ManagerCatalog.IsUnlocked(p)) { names.Add(ManagerCatalog.NameOf(p)); parts.Add(p.ObjectName); }
        row.style.display = parts.Count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
        if (parts.Count < 2) return;
        var label = new Label(caption); label.AddToClassList("ac-caption"); label.AddToClassList("ac-stepper__caption");
        var name = new Label(names[Mathf.Max(0, parts.IndexOf(_shown[key]))]); name.AddToClassList("ac-stepper__name");
        Button Arrow(string text, int by)
        {
            var b = new Button(() =>
            {
                int at = (Mathf.Max(0, parts.IndexOf(_shown[key])) + by + parts.Count) % parts.Count;
                _me.Set(key, parts[at], _me.Get(key)?.color ?? -1);
                name.text = names[at];
                Changed();
            }) { text = text };
            b.AddToClassList("ac-button"); b.AddToClassList("ac-small");
            return b;
        }
        row.Add(label); row.Add(Arrow("<", -1)); row.Add(name); row.Add(Arrow(">", 1));
    }

    // ── Wardrobe ──

    private void FillTabs()
    {
        _tabs.Clear();
        for (int i = 0; i < ManagerCatalog.Wardrobe.Length; i++)
        {
            int k = i;
            var b = new Button(() => { _tab = k; FillTabs(); FillItems(); _items.scrollOffset = Vector2.zero; }) { text = ManagerCatalog.Wardrobe[i].title };
            b.AddToClassList("ac-button");
            b.EnableInClassList("is-on", i == _tab);
            _tabs.Add(b);
        }
    }

    private void FillItems()
    {
        var keys = ManagerCatalog.Wardrobe[_tab].keys;
        if (!keys.Contains(_slot) || _shown[_slot].Length == 0) _slot = keys.FirstOrDefault(k => _shown[k].Length > 0) ?? keys[0];
        _items.Clear();
        _pictures.Clear();
        if (keys.Any(ManagerCatalog.MayBeEmpty))
        {
            var none = Tile("NONE", keys.All(k => !ManagerCatalog.MayBeEmpty(k) || _shown[k].Length == 0));
            none.clicked += () => { foreach (var k in keys) if (ManagerCatalog.MayBeEmpty(k)) _me.Set(k, "", -1); Changed(); FillItems(); };
        }
        foreach (var key in keys)
            foreach (var part in ManagerCatalog.Items(_lib, _me.gender, key))
            {
                string slot = key; var p = part;
                bool open = ManagerCatalog.IsUnlocked(p), on = _shown[key] == p.ObjectName;
                var extra = ManagerCatalog.Extra(p.ObjectName);
                var tile = Tile("", on);
                var picture = new VisualElement { name = "picture", pickingMode = PickingMode.Ignore };
                picture.AddToClassList("ac-item__picture");
                tile.Add(picture);
                if (extra != null) picture.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);   // special items are shown whole (horns)
                if (extra != null && extra.icon != null) picture.style.backgroundImage = new StyleBackground(extra.icon);
                else _pictures.Enqueue((tile, p));
                string says = open ? ManagerCatalog.NameOf(p) : ManagerCatalog.NameOf(p) + ": " + (string.IsNullOrEmpty(extra.unlockHint) ? "locked" : extra.unlockHint);
                tile.RegisterCallback<PointerEnterEvent>(_ => _itemName.text = says);
                tile.RegisterCallback<PointerLeaveEvent>(_ => ShowItemName());
                if (!open)
                {
                    tile.AddToClassList("is-locked");
                    var bar = new Label("LOCKED") { pickingMode = PickingMode.Ignore };
                    bar.AddToClassList("ac-item__lock");
                    tile.Add(bar);
                    continue;
                }
                tile.clicked += () => Wear(slot, p.ObjectName);
            }
        ShowItemName();
        FillClothColors();
    }

    private Button Tile(string text, bool on)
    {
        var b = new Button { text = text };
        b.AddToClassList("ac-item");
        b.EnableInClassList("is-on", on);
        _items.Add(b);
        return b;
    }

    /// <summary>A second click takes it off again, where that is allowed.</summary>
    private void Wear(string key, string part)
    {
        bool off = _shown[key] == part && ManagerCatalog.MayBeEmpty(key) && _slot == key;
        if (ManagerCatalog.IsHat(key)) foreach (var k in ManagerCatalog.Wardrobe[0].keys) _me.Set(k, "", -1);
        _me.Set(key, off ? "" : part, -1);
        _slot = key;
        Changed();
        FillItems();
    }

    private void ShowItemName()
    {
        var part = _lib.AllParts.FirstOrDefault(p => p.ObjectName == _shown[_slot]);
        _itemName.text = part != null ? ManagerCatalog.NameOf(part) : "None";
    }

    private void FillClothColors()
    {
        bool any = _shown[_slot].Length > 0;
        Swatches(_clothColor, ManagerPalette.Cloth, _me.Get(_slot)?.color ?? -1, true, i => _me.Set(_slot, _shown[_slot], i));
        _clothColor.SetEnabled(any);
    }

    // ── Middle: turning and zooming ──

    private void WireView()
    {
        int held = -1;
        _view.RegisterCallback<PointerDownEvent>(e => { _name.Blur(); held = e.pointerId; _view.CapturePointer(held); });
        _view.RegisterCallback<PointerMoveEvent>(e => { if (_view.HasPointerCapture(e.pointerId) && e.pointerId == held) _camera.Drag(e.deltaPosition.x); });
        _view.RegisterCallback<PointerUpEvent>(e => { if (_view.HasPointerCapture(e.pointerId)) _view.ReleasePointer(e.pointerId); held = -1; });
        _view.RegisterCallback<WheelEvent>(e => _camera.Zoom -= Mathf.Sign(e.delta.y) * WheelStep);

        _root.Q<Button>("turn-left").clicked += () => _camera.Turn(45f);
        _root.Q<Button>("turn-right").clicked += () => _camera.Turn(-45f);
        _root.Q<Button>("zoom-out").clicked += () => _camera.Zoom -= 0.2f;
        _root.Q<Button>("zoom-in").clicked += () => _camera.Zoom += 0.2f;
        _root.Q<Button>("view-body").clicked += () => _camera.Zoom = 0f;
        _root.Q<Button>("view-face").clicked += () => _camera.Zoom = 1f;
        _zoom = _root.Q<Slider>("zoom");
        _zoom.RegisterValueChangedCallback(e => _camera.Zoom = e.newValue);
        _camera.ZoomChanged += ShowZoom;
        ShowZoom(_camera.Zoom);
    }

    private void ShowZoom(float zoom)
    {
        _zoom.SetValueWithoutNotify(zoom);
        _root.Q<Button>("view-body").EnableInClassList("is-on", !_camera.OnFace);
        _root.Q<Button>("view-face").EnableInClassList("is-on", _camera.OnFace);
    }

    // ── Confirming ──

    private void WireConfirm()
    {
        _confirmName = _root.Q<TextField>("confirm-name");
        _confirmName.RegisterValueChangedCallback(_ => _confirmError.style.visibility = Visibility.Hidden);
        LeaveOnEnter(_confirmName, Continue);
        _root.Q<Button>("create").clicked += () => ShowConfirm(true);
        _root.Q<Button>("confirm-back").clicked += () => ShowConfirm(false);
        _root.Q<Button>("confirm-go").clicked += Continue;
    }

    private void ShowConfirm(bool show)
    {
        if (show)
        {
            _confirmName.SetValueWithoutNotify(ManagerProfile.CleanName(_me.name));
            _confirmError.style.visibility = Visibility.Hidden;
            _root.Q<Label>("confirm-text").text = _editing
                ? "This goes on your badge and in the file. Your warehouse, your money and your problems stay as they are."
                : "One last look at the paperwork. This is the name on your badge, your office door, and every complaint.";
        }
        else
        {
            _me.name = _confirmName.value;
            _name.SetValueWithoutNotify(_me.name);
            FillBadge();
        }
        _confirm.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        if (show) _confirmName.schedule.Execute(() => _confirmName.Focus());
    }

    private void Continue()
    {
        if (!IsConfirming) return;
        if (!ManagerProfile.IsNameValid(_confirmName.value)) { _confirmError.style.visibility = Visibility.Visible; return; }
        _me.name = ManagerProfile.CleanName(_confirmName.value);
        try { ManagerProfileStore.Save(_me); }
        catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
        {
            Debug.LogError($"[AvatarCreator] Could not save the manager: {e.Message}");
            _confirmError.text = "The file could not be written. Check the disk and try again.";
            _confirmError.style.visibility = Visibility.Visible;
            return;
        }
        PlayerPrefs.SetString(NameKey, _me.name);
        PlayerPrefs.Save();
        _stage.Close();
    }

    private static void LeaveOnEnter(TextField field, Action then)
    {
        field.RegisterCallback<KeyDownEvent>(e =>
        {
            if (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter) return;
            field.Blur();
            then?.Invoke();
        }, TrickleDown.TrickleDown);
    }
}
