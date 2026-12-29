using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using SaveLoadSystem;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace GameCore.TitleMenu
{
    /// <summary>
    /// The title screen (scene TitleMenu; the logo carries the player's company, see CompanyBrand). Drives the UI Toolkit menu (TitleMenu.uxml / .uss), its own
    /// selection model (mouse, keyboard WASD / arrows / Enter / Esc, gamepad d-pad / stick / A / B) and hand-rolled tweens,
    /// and tells <see cref="TitleCameraController"/> which focal point to glide to for each sub-menu.
    ///
    /// It keeps every behaviour of the old MainMenu (MainMenuManager): PlayerPrefs "PlayerName", "Difficulty",
    /// "IsNewGame", "FromMainMenu", "LoadSlotIndex", "LastSaveName"; graphics preset / resolution / volumes; save slots;
    /// INITIATE HAL 9000 (HalBuilder.SetLaunchPrefs) and the HAL 9000 / Balance settings (HalDevTabs), now under Sandbox.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class TitleMenuController : MonoBehaviour
    {
        [Header("Scene")]
        [Tooltip("Exact name of the game scene to load.")]
        public string gameSceneName = "Main";
        public TitleCameraController cameraRig;

        [Header("Sound hooks (empty = a built-in synthesized blip)")]
        public AudioClip barcodeBeep;
        public AudioClip clipboardClick;
        [Range(0f, 1f)] public float sfxVolume = 0.35f;

        [Header("Radio (lo-fi tracks go here)")]
        public AudioClip[] radioTracks;
        [Tooltip("Name shown on the radio for each track (same order). Empty = the clip's name.")]
        public string[] radioTitles;
        [Range(0f, 1f)] public float radioVolume = 0.6f;

        /// <summary>Hooks for other sound systems: fired on every selection move / confirm, and when a radio track starts.</summary>
        public static event Action BarcodeBeep;
        public static event Action ClipboardClick;
        public static event Action<AudioClip> RadioTrackStarted;

        // ── Prefs (same keys as MainMenuManager) ──────────────────────────────────────────────
        private const string GameVolumeKey = "GameVolume";
        private const string MusicVolumeKey = "MusicVolume";
        private const string RadioOnKey = "TitleRadioOn";

        private static readonly string[] DifficultyNames = { "CLERK", "SUPERVISOR", "MANAGER" };
        private static readonly string[] DifficultyNotes =
        {
            "$120k to start  ·  full refund on sell-back",
            "$100k to start  ·  75% back on sell-back",
            "$80k to start  ·  50% back on sell-back",
        };
        private static readonly string[] PresetNames = { "Ultra", "Good", "Toaster" };   // GraphicsPresetManager.Preset order
        private static readonly Vector2Int[] Resolutions =
        {
            new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440), new Vector2Int(3840, 2160),
        };

        // ── UI ─────────────────────────────────────────────────────────────────────────────
        private VisualElement _root, _stack, _panel, _modal, _hal, _fade, _logo, _radio, _radioEq;
        private ScrollView _panelBody, _halScroll;
        private Label _panelTitle, _panelForm, _panelNote, _panelStamp, _continueSub, _radioTrack, _hints;
        private readonly List<VisualElement> _eqBars = new List<VisualElement>();

        // ── Selection model ───────────────────────────────────────────────────────────────
        private class Item
        {
            public VisualElement el, bar, content;
            public Label value, sub;
            public VisualElement[] segs;
            public TextField text;
            public Action activate;
            public Action<int> adjust;
            public Func<bool> enabled;
            public Action refresh;
            public bool IsEnabled => enabled == null || enabled();
        }

        private class MenuScreen
        {
            public string id, focal;
            public readonly List<Item> items = new List<Item>();
            public int index = -1;
            public Action back;
            public bool horizontal;
            public ScrollView scroll;       // keeps the selection in view
            public ScrollView scrollOnly;   // up/down scrolls this instead (HAL overlay)
        }

        private readonly List<MenuScreen> _screens = new List<MenuScreen>();
        private MenuScreen Current => _screens.Count > 0 ? _screens[_screens.Count - 1] : null;
        private MenuScreen _main;
        private Item _continueItem;
        private ManagerProfile _manager;     // null = the player has not made one yet

        // ── Saves ─────────────────────────────────────────────────────────────────────────
        private List<TitleSaveEntry> _saves = new List<TitleSaveEntry>();
        private TitleSaveEntry _newest;
        private readonly Dictionary<TitleSaveEntry, Item> _saveRows = new Dictionary<TitleSaveEntry, Item>();
        private readonly Dictionary<Item, TitleSaveEntry> _rowSave = new Dictionary<Item, TitleSaveEntry>();
        private VisualElement _preview, _previewPhoto;
        private Label _previewNoPhoto, _previewSlot, _previewName, _previewClock, _previewCash, _previewTitle, _previewSaved, _previewStamp;
        private TitleSaveEntry _previewed;
        private bool _previewShown;
        private int _previewFlip;

        // ── Input repeat ─────────────────────────────────────────────────────────────────
        private Vector2Int _heldDir;
        private float _heldTime, _nextRepeat;
        private bool _gamepadLast;
        private bool _busy;

        // ── Audio ─────────────────────────────────────────────────────────────────────────
        private AudioSource _sfx, _radioSrc;
        private AudioClip _synthBeep, _synthClick;
        private int _track = -1;
        private bool _radioOn;
        private bool _holdRadio;
        private bool _trackHeard;          // the current radio track has been heard playing
        private float _trackStartedAt;          // true while the boot splash plays (the radio starts when its title lands)

        private string _playerName;
        private LoadingScreenManager.Info _loadInfo;
        private readonly Dictionary<string, Texture2D> _thumbs = new Dictionary<string, Texture2D>();

        /// <summary>The save's screenshot, read once and kept (the load list, the preview card and the loading screen share it).</summary>
        private Texture2D Thumb(TitleSaveEntry e)
        {
            if (e == null || string.IsNullOrEmpty(e.ThumbPath)) return null;
            if (_thumbs.TryGetValue(e.ThumbPath, out var t)) return t;
            t = File.Exists(e.ThumbPath) ? SaveThumbnailCapture.LoadThumbnailFromDisk(e.ThumbPath) : null;
            if (t != null) { t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear; }
            _thumbs[e.ThumbPath] = t;
            return t;
        }
        private int _settingsTab;

        // ══════════════════════════════════════════════════════════════════════════════════
        // Lifecycle
        // ══════════════════════════════════════════════════════════════════════════════════

        private void CacheUi()
        {
            var doc = GetComponent<UIDocument>();
            _root = doc.rootVisualElement;
            if (_root == null) return;
            _root.pickingMode = PickingMode.Ignore;

            _stack = _root.Q("main-stack");
            _panel = _root.Q("panel");
            _panelBody = _root.Q<ScrollView>("panel-body");
            _panelTitle = _root.Q<Label>("panel-title");
            _panelForm = _root.Q<Label>("panel-form");
            _panelNote = _root.Q<Label>("panel-note");
            _panelStamp = _root.Q<Label>("panel-stamp");
            _modal = _root.Q("modal-quit");
            _hal = _root.Q("hal-overlay");
            _halScroll = _root.Q<ScrollView>("hal-scroll");
            _fade = _root.Q("fade");
            _logo = _root.Q("logo");
            ApplyBrand(null);
            _radio = _root.Q("radio");
            _radioEq = _root.Q("radio-eq");
            _radioTrack = _root.Q<Label>("radio-track");
            _continueSub = _root.Q<Label>("continue-sub");
            _hints = _root.Q<Label>("input-hints");
            _preview = _root.Q("preview");
            _previewPhoto = _root.Q("preview-photo");
            _previewNoPhoto = _root.Q<Label>("preview-nophoto");
            _previewSlot = _root.Q<Label>("preview-slot");
            _previewName = _root.Q<Label>("preview-name");
            _previewClock = _root.Q<Label>("preview-clock");
            _previewCash = _root.Q<Label>("preview-cash");
            _previewTitle = _root.Q<Label>("preview-title");
            _previewSaved = _root.Q<Label>("preview-saved");
            _previewStamp = _root.Q<Label>("preview-stamp");

            var version = _root.Q<Label>("version");
            if (version != null) version.text = $"BUILD {Application.version}";

            BuildShading();
            BuildBarcode();
            BuildEqualizer();
            if (_radio != null) _radio.RegisterCallback<ClickEvent>(_ => { Click(); NextTrack(); });
            if (_panelBody != null) _panelBody.verticalScrollerVisibility = ScrollerVisibility.Auto;
        }

        private void Start()
        {
            CacheUi();
            if (_root == null) return;
            if (cameraRig == null) cameraRig = FindAnyObjectByType<TitleCameraController>();

            Time.timeScale = 1f;   // the game scene may leave the clock paused
            _playerName = PlayerPrefs.GetString("PlayerName", "");
            LoadSettingsJson();
            // The boot splash (studio sting, title card, dock door) plays once per session, the first time the title
            // screen opens. Coming back from a game skips it.
            bool splash = TitleSplash.ShouldRun;
            _holdRadio = splash;
            SetupAudio();
            gameObject.AddComponent<TitleTruckPass>();   // a truck rolls past the open dock door now and then

            _saves = TitleSaveInfo.Scan();
            _newest = TitleSaveInfo.Newest(_saves);

            BuildMainScreen();
            PushScreen(_main);
            UpdateHints();
            if (splash) RunSplash();
            else PlayIntro(true);
#if !UNITY_EDITOR
            int res = Mathf.Clamp(PlayerPrefs.GetInt("ResolutionIndex", 1), 0, Resolutions.Length - 1);
            var r = Resolutions[res];
            if (Screen.width != r.x || Screen.height != r.y) Screen.SetResolution(r.x, r.y, Screen.fullScreenMode);
#endif
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            TickTweens(dt);
            PollSaveClocks();
            TickRadio();
            if (!_busy) HandleInput(dt);
        }

        // ══════════════════════════════════════════════════════════════════════════════════
        // Main screen
        // ══════════════════════════════════════════════════════════════════════════════════

        private void BuildMainScreen()
        {
            _main = new MenuScreen { id = "main", focal = "home", back = OpenQuit };
            _manager = ManagerProfileStore.Load();
            var actions = new Dictionary<string, Action>
            {
                [MainMenuFlowController.Continue] = ContinueShift, [MainMenuFlowController.New] = OpenCareer, [MainMenuFlowController.Load] = OpenLoad,
                [MainMenuFlowController.Sandbox] = OpenSandbox, [MainMenuFlowController.Tutorial] = OpenTutorial, [MainMenuFlowController.Avatar] = OpenAvatarCreator,
                [MainMenuFlowController.Settings] = OpenSettings, [MainMenuFlowController.Credits] = OpenCredits, [MainMenuFlowController.Quit] = OpenQuit,
            };
            bool hasManager = _manager != null;
            foreach (string id in MainMenuFlowController.Rows(hasManager))
            {
                string row = id;
                var item = WireStaticItem(_main, row, actions[row], () => MainMenuFlowController.IsOpen(row, hasManager, _newest != null));
                if (item == null) continue;
                item.el.BringToFront();      // the rows stand in this order
                item.el.EnableInClassList("is-disabled", !item.IsEnabled);
                if (row == MainMenuFlowController.Continue) _continueItem = item;
            }
            var avatarLabel = _root.Q<Label>("avatar-label");
            if (avatarLabel != null) avatarLabel.text = hasManager ? "EDIT MANAGER AVATAR" : "CREATE MANAGER AVATAR";
            RefreshContinueText();
        }

        private void OpenAvatarCreator()
        {
            if (_busy) return;
            _busy = true;
            SaveSettingsJson();
            Animate(_fade, Prop.Opacity, 1f, 0.35f, TitleEase.InOutSine, null, AvatarCreatorStage.OpenFromMenu);
        }

        private void OpenTutorial()
        {
            var s = OpenPanel("tutorial", "TUTORIAL", "ORIENTATION", "Uncle Tug's old place: one dock door, plenty of rust and a corgi named Furgy. The lessons are still being written, so for now look around and run it your own way.", null, "dock");
            var enter = AddRow(s, "ENTER TUG'S WAREHOUSE", "Starts fresh every time. Save it to keep it.", null, true);
            enter.activate = EnterTugsWarehouse;
            AddBack(s);
            ShowPanel(s);
            Select(s, s.items.IndexOf(enter), false);
        }

        // ── Credits: a new line = one AddRow ──────────────────────────────────────────────
        private void OpenCredits()
        {
            var s = OpenPanel("credits", "CREDITS", "TIME CARDS · ALL SHIFTS", null, null, "clipboard");
            AddSection(s, "SOUND");
            var star = AddRow(s, "Fart Noises by Mr Savage", "Performed live, by mouth. Click for a sample.", null, true);      // his words, exactly (2026-12-28)
            star.activate = PlayFart;
            AddRow(s, "Loudspeaker and Tug's voice", null, "Mr Savage");
            AddSection(s, "THE GAME");
            AddRow(s, "Idea and direction", null, "Mr Savage");
            AddRow(s, "Concept, Game Design Consult", null, "Big Suze");
            AddSection(s, "WITH ART AND SOUND FROM");
            AddRow(s, "Synty Studios", null, "");
            AddRow(s, "polyperfect", null, "");
            AddRow(s, "Kenney", null, "kenney.nl");
            AddRow(s, "Adobe Mixamo", null, "");
            AddBack(s);
            ShowPanel(s);
            Select(s, s.items.IndexOf(star), false);
        }

        private void PlayFart()
        {
            var all = Resources.LoadAll<AudioClip>(SeatNoises.Folder);
            if (_sfx == null || all.Length == 0) return;
            _sfx.Stop();      // one at a time
            _sfx.pitch = 1f;
            _sfx.PlayOneShot(all[UnityEngine.Random.Range(0, all.Length)], SfxLevel);
        }

        private void EnterTugsWarehouse()
        {
            if (_busy) return;
            if (string.IsNullOrEmpty(_playerName)) _playerName = "Tug Dudley";
            PlayerPrefs.SetString("PlayerName", _playerName);
            PlayerPrefs.SetInt("IsNewGame", 0);
            PlayerPrefs.SetInt("FromMainMenu", 1);
            PlayerPrefs.Save();
            TugWarehouse.EnterNext = true;
            _loadInfo = new LoadingScreenManager.Info { headline = "ORIENTATION", title = "Tug Dudley Warehousing", detail = "One door, some rust, one very good dog" };
            LoadGame("dock");
        }

        private Item WireStaticItem(MenuScreen screen, string name, Action activate, Func<bool> enabled = null)
        {
            var el = _root.Q(name);
            if (el == null) return null;
            var item = new Item
            {
                el = el,
                bar = el.Q(className: "tm-item__bar"),
                content = el.Q(className: "tm-item__content"),
                activate = activate,
                enabled = enabled,
            };
            Register(screen, item);
            return item;
        }

        private void RefreshContinueText()
        {
            if (_continueSub == null) return;
            if (_manager == null) { _continueSub.text = "Make your manager first"; return; }
            if (_newest == null) { _continueSub.text = "No shift on file  ·  start a New Career"; return; }
            string clock = _newest.HasClock ? _newest.ClockText : _newest.SavedAt.ToString("MMM dd  h:mm tt").ToUpper();
            _continueSub.text = $"{clock}  —  {_newest.Name}";
        }

        private void ContinueShift()
        {
            if (_newest == null) return;
            LoadEntry(_newest);
        }

        // ══════════════════════════════════════════════════════════════════════════════════
        // Sub-panels
        // ══════════════════════════════════════════════════════════════════════════════════

        private MenuScreen OpenPanel(string id, string title, string form, string note, string stamp, string focal)
        {
            var s = new MenuScreen { id = id, focal = focal, scroll = _panelBody };
            s.back = ClosePanel;
            _panelBody.Clear();
            _panelTitle.text = title;
            _panelForm.text = form;
            _panelNote.text = note ?? "";
            _panelNote.style.display = string.IsNullOrEmpty(note) ? DisplayStyle.None : DisplayStyle.Flex;
            _panelStamp.text = stamp ?? "";
            _panelStamp.style.display = string.IsNullOrEmpty(stamp) ? DisplayStyle.None : DisplayStyle.Flex;
            return s;
        }

        /// <summary>Slides the button stack out and the manifest card in, then hands it the selection.</summary>
        private void ShowPanel(MenuScreen s)
        {
            bool alreadyOpen = Current != null && Current != _main && Current.scroll == _panelBody;
            if (alreadyOpen) _screens.RemoveAt(_screens.Count - 1);

            if (!alreadyOpen)
            {
                Animate(_stack, Prop.Opacity, 0f, 0.2f, TitleEase.InQuad, null, () => _stack.style.display = DisplayStyle.None);
                Animate(_stack, Prop.X, -70f, 0.25f, TitleEase.InCubic);
                _panel.style.display = DisplayStyle.Flex;
                Animate(_panel, Prop.Opacity, 1f, 0.35f, TitleEase.OutCubic, 0f, null, 0.1f);
                Animate(_panel, Prop.X, 0f, 0.5f, TitleEase.OutCubic, -48f, null, 0.1f);
                // No rotation here: a rotated parent stops UI Toolkit drawing the text inside the clipped ScrollView.
                Animate(_panel, Prop.Y, 0f, 0.55f, TitleEase.OutBack, 18f, null, 0.1f);
            }
            PushScreen(s);
            _panelBody.scrollOffset = Vector2.zero;
        }

        private void ClosePanel()
        {
            if (Current == null || Current == _main) return;
            HidePreview();
            PopScreen();
            Animate(_panel, Prop.Opacity, 0f, 0.2f, TitleEase.InQuad, null, () => { if (Current == _main) _panel.style.display = DisplayStyle.None; });
            Animate(_panel, Prop.X, -40f, 0.22f, TitleEase.InCubic);
            _stack.style.display = DisplayStyle.Flex;
            Animate(_stack, Prop.Opacity, 1f, 0.35f, TitleEase.OutCubic, null, null, 0.08f);
            Animate(_stack, Prop.X, 0f, 0.45f, TitleEase.OutCubic, null, null, 0.08f);
        }

        // ── New Career ───────────────────────────────────────────────────────────────────
        private void OpenCareer()
        {
            var s = OpenPanel("career", "NEW CAREER", "FORM I-9 · HIRING", "Sign the time card, pick your title, and the dock is yours.", "HIRED", "dock");
            AddSection(s, "EMPLOYEE");

            var nameRow = AddRow(s, "NAME", null, null);
            var field = new TextField { maxLength = 28, isDelayed = false };
            field.AddToClassList("tm-name-field");
            field.value = string.IsNullOrEmpty(_playerName) ? "Tug Dudley" : _playerName;
            nameRow.content.Add(field);
            field.RegisterValueChangedCallback(e => ApplyBrand(e.newValue));   // the logo follows the name as it is typed
            nameRow.value.style.display = DisplayStyle.None;
            nameRow.text = field;

            int diff = Mathf.Clamp(PlayerPrefs.GetInt("Difficulty", 1), 0, 2);
            var diffRow = AddChoice(s, "TITLE", () => DifficultyNames[diff], d =>
            {
                diff = (diff + d + 3) % 3;
                PlayerPrefs.SetInt("Difficulty", diff);
            });
            diffRow.sub.style.display = DisplayStyle.Flex;
            var baseRefresh = diffRow.refresh;
            diffRow.refresh = () => { baseRefresh(); diffRow.sub.text = DifficultyNotes[diff]; };
            diffRow.refresh();

            AddSection(s, "");
            var start = AddRow(s, "CLOCK IN", "Start a new warehouse from an empty lot", null, true);
            start.activate = () => StartCareer(field.value, diff);
            nameRow.activate = () =>
            {
                if (IsTyping()) { field.Blur(); Select(s, s.items.IndexOf(start), true); }
                else field.Focus();
            };
            field.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                {
                    field.Blur();
                    Select(s, s.items.IndexOf(start), true);
                }
            }, TrickleDown.TrickleDown);
            AddBack(s);
            ShowPanel(s);
            Select(s, s.items.IndexOf(start), false);
        }

        private void StartCareer(string name, int difficulty)
        {
            name = (name ?? "").Trim();
            if (string.IsNullOrEmpty(name)) name = "Tug Dudley";
            _playerName = name;
            PlayerPrefs.SetString("PlayerName", name);
            if (_manager != null && _manager.name != name) { _manager.name = name; ManagerProfileStore.Save(_manager); }   // one person, one name
            PlayerPrefs.SetInt("Difficulty", difficulty);
            PlayerPrefs.SetInt("IsNewGame", 1);
            PlayerPrefs.SetInt("FromMainMenu", 1);
            PlayerPrefs.Save();
            _loadInfo = new LoadingScreenManager.Info
            {
                headline = "NEW HIRE",
                title = name,
                detail = $"{DifficultyNames[difficulty][0]}{DifficultyNames[difficulty].Substring(1).ToLower()}  ·  an empty lot on Harbor Ave",
            };
            LoadGame("dock", true);
        }

        // ── Load Manifest ────────────────────────────────────────────────────────────────
        private void OpenLoad()
        {
            var s = OpenPanel("load", "LOAD MANIFEST", "BILL OF LADING", null, null, "racks");
            _saveRows.Clear();
            _rowSave.Clear();
            _previewed = null;
            var sorted = new List<TitleSaveEntry>(_saves);
            sorted.Sort((a, b) => b.Ticks.CompareTo(a.Ticks));
            if (sorted.Count == 0)
            {
                var none = AddRow(s, "NOTHING ON FILE", "Start a New Career to make your first save", null);
                none.enabled = () => false;
                none.el.AddToClassList("is-disabled");
            }
            foreach (var e in sorted)
            {
                var entry = e;
                var row = AddRow(s, entry.Name.ToUpper(), "", entry.SlotLabel, true);
                row.el.AddToClassList("tm-row--save");
                var thumb = new VisualElement();
                thumb.AddToClassList("tm-thumb");
                Texture2D tex = Thumb(entry);
                if (tex != null) thumb.style.backgroundImage = new StyleBackground(tex);
                else
                {
                    var l = new Label(entry.IsQuicksave ? "F5 / F9" : entry.SlotLabel);
                    l.AddToClassList("tm-thumb__label");
                    thumb.Add(l);
                }
                row.content.Q(className: "tm-row__left").Insert(0, thumb);
                row.activate = () => LoadEntry(entry);
                row.refresh = () => row.sub.text = SaveSubText(entry);
                row.refresh();
                _saveRows[entry] = row;
                _rowSave[row] = entry;
            }
            AddBack(s);
            ShowPanel(s);
        }

        private static string SaveSubText(TitleSaveEntry e)
        {
            string saved = "saved " + e.SavedAt.ToString("MMM dd  h:mm tt").ToUpper();
            return e.HasClock ? $"{e.ClockText}  ·  {saved}" : saved;
        }

        // ── Load Manifest preview card ─────────────────────────────────────────────────────
        private void ShowPreview(TitleSaveEntry e)
        {
            if (_preview == null || e == null || e == _previewed) return;
            _previewed = e;
            FillPreview(e);
            if (!_previewShown)
            {
                _previewShown = true;
                _preview.style.display = DisplayStyle.Flex;
                Animate(_preview, Prop.Opacity, 1f, 0.35f, TitleEase.OutCubic, 0f, null, 0.18f);
                Animate(_preview, Prop.Y, 0f, 0.7f, TitleEase.OutBack, 60f, null, 0.18f);
                Animate(_preview, Prop.Rotate, 2.2f, 0.8f, TitleEase.OutBack, -7f, null, 0.18f);
            }
            else
            {
                // Swap photos: a quick drop and a new tilt, like the next print on the pile.
                _previewFlip++;
                Animate(_preview, Prop.Opacity, 1f, 0.22f, TitleEase.OutCubic, 0.55f);
                Animate(_preview, Prop.Y, 0f, 0.38f, TitleEase.OutBack, 14f);
                Animate(_preview, Prop.Rotate, _previewFlip % 2 == 0 ? 2.2f : -1.4f, 0.42f, TitleEase.OutBack);
            }
        }

        private void FillPreview(TitleSaveEntry e)
        {
            var tex = Thumb(e);
            _previewPhoto.style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
            _previewNoPhoto.style.display = tex != null ? DisplayStyle.None : DisplayStyle.Flex;
            _previewSlot.text = e.IsQuicksave ? "QUICKSAVE  ·  F5" : e.SlotLabel;
            _previewName.text = e.Name.ToUpper();
            _previewClock.text = e.HasClock ? e.ClockText : "Reading the logbook...";
            _previewCash.text = e.HasMoney ? (e.Money < 0 ? "-$" + (-e.Money).ToString("N0") : "$" + e.Money.ToString("N0")) : "—";
            _previewCash.style.color = e.HasMoney && e.Money < 0 ? new Color(0.78f, 0.2f, 0.12f) : new StyleColor(StyleKeyword.Null);
            _previewTitle.text = e.Difficulty >= 0 && e.Difficulty < DifficultyNames.Length ? DifficultyNames[e.Difficulty] : "—";
            _previewSaved.text = e.SavedAt.ToString("MMM d  ·  h:mm tt").ToUpper();
            _previewStamp.style.display = e.IsHal ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void HidePreview()
        {
            if (_preview == null || !_previewShown) return;
            _previewShown = false;
            _previewed = null;
            Animate(_preview, Prop.Opacity, 0f, 0.2f, TitleEase.InQuad, null, () => { if (!_previewShown) _preview.style.display = DisplayStyle.None; });
            Animate(_preview, Prop.Y, 40f, 0.22f, TitleEase.InCubic);
        }

        private void LoadEntry(TitleSaveEntry e)
        {
            if (e.IsQuicksave)
            {
                PlayerPrefs.SetInt("LoadSlotIndex", -1);
                PlayerPrefs.SetString("LastSaveName", "quicksave");
            }
            else
            {
                PlayerPrefs.SetInt("LoadSlotIndex", e.SlotIndex);
                PlayerPrefs.SetString("LastSaveName", $"slot_{e.SlotIndex}");
            }
            PlayerPrefs.SetInt("IsNewGame", 0);
            PlayerPrefs.SetInt("FromMainMenu", 1);
            PlayerPrefs.Save();
            string when = e.HasClock ? e.ClockText + "  ·  " : "";
            _loadInfo = new LoadingScreenManager.Info
            {
                headline = "CLOCKING IN",
                title = e.Name,
                detail = when + e.SlotLabel.Substring(0, 1) + e.SlotLabel.Substring(1).ToLower() + "  ·  saved " + e.SavedAt.ToString("MMM d, h:mm tt"),
                picture = Thumb(e),
            };
            LoadGame("continue", !e.IsHal, e.DataPath);
        }

        // ── Sandbox (and the HAL 9000 dev entries) ───────────────────────────────────────
        private void OpenSandbox()
        {
            var s = OpenPanel("sandbox", "SANDBOX", "YARD PERMIT", "Free building with no orders is still on the drawing board. The HAL 9000 test pilot lives here for now.", null, "forklift");
            var free = AddRow(s, "FREE BUILD", "Unlimited budget, no deadlines", "SOON");
            free.enabled = () => false;
            free.el.AddToClassList("is-disabled");
            AddSection(s, "HAL 9000");
            AddRow(s, "INITIATE HAL 9000", "HAL builds or loads a company and plays a block", null).activate = InitiateHal;
            AddRow(s, "HAL 9000 SETTINGS", null, null).activate = () => OpenHal(false);
            AddRow(s, "BALANCE", null, null).activate = () => OpenHal(true);
            AddBack(s);
            ShowPanel(s);
        }

        private void InitiateHal()
        {
            if (string.IsNullOrEmpty(_playerName)) _playerName = "Tug Dudley";
            PlayerPrefs.SetString("PlayerName", _playerName);
            // A new company, or the save slot named in HAL's settings (startFromSlot): HalBuilder.SetLaunchPrefs decides and sets the flags.
            GameCore.Diagnostics.HalBuilder.SetLaunchPrefs();
            _loadInfo = new LoadingScreenManager.Info { headline = "HAL 9000", title = "Test pilot taking the floor", detail = "I'm sorry, Dave. The dock is mine now." };
            LoadGame("forklift");
        }

        private void OpenHal(bool balance)
        {
            if (_hal == null || _halScroll == null) return;
            _halScroll.Clear();
            var holder = new VisualElement();
            _halScroll.Add(holder);
            if (balance) HalDevTabs.BuildBalance(holder); else HalDevTabs.BuildHal(holder);

            var s = new MenuScreen { id = "hal", focal = Current?.focal, scrollOnly = _halScroll };
            s.back = () =>
            {
                PopScreen();
                Animate(_hal, Prop.Opacity, 0f, 0.15f, TitleEase.InQuad, null, () => _hal.style.display = DisplayStyle.None);
            };
            var closeRow = _root.Q("hal-close-row");
            closeRow.Clear();
            var close = MakeRow("CLOSE", null, null);
            closeRow.Add(close.el);
            close.activate = s.back;
            Register(s, close);

            _hal.style.display = DisplayStyle.Flex;
            Animate(_hal, Prop.Opacity, 1f, 0.2f, TitleEase.OutQuad, 0f);
            PushScreen(s);
        }

        // ── Settings ─────────────────────────────────────────────────────────────────────
        private static readonly string[] SettingsTabs = { "AUDIO", "GRAPHICS", "CONTROLS" };

        private void OpenSettings()
        {
            var s = OpenPanel("settings", "SETTINGS", "FORM PP-114 · REV 3", null, null, "clipboard");
            BuildSettingsRows(s);
            s.back = () => { CancelListen(); SaveSettingsJson(); PlayerPrefs.Save(); ClosePanel(); };
            ShowPanel(s);
        }

        private void BuildSettingsRows(MenuScreen s)
        {
            int keep = s.index;
            CancelListen();
            foreach (var it in s.items) it.el.RemoveFromHierarchy();
            s.items.Clear();
            s.index = -1;
            _panelBody.Clear();

            AddChoice(s, "SECTION", () => SettingsTabs[_settingsTab], d =>
            {
                _settingsTab = (_settingsTab + d + SettingsTabs.Length) % SettingsTabs.Length;
                _root.schedule.Execute(() => { BuildSettingsRows(s); Select(s, 0, false); });
            });

            switch (_settingsTab)
            {
                case 0:
                    AddSection(s, "VOLUME");
                    AddMeter(s, "GAME SOUNDS", () => PlayerPrefs.GetFloat(GameVolumeKey, 1f), v => SetVolume(GameVolumeKey, v));
                    AddMeter(s, "MUSIC", () => PlayerPrefs.GetFloat(MusicVolumeKey, 0.7f), v => SetVolume(MusicVolumeKey, v));
                    AddChoice(s, "DOCK RADIO", () => _radioOn ? "ON" : "OFF", _ => SetRadio(!_radioOn));
                    break;
                case 1:
                    AddSection(s, "GRAPHICS");
                    AddChoice(s, "QUALITY", () => PresetNames[CurrentPreset()].ToUpper(), d =>
                    {
                        int p = (CurrentPreset() + d + 3) % 3;
                        PlayerPrefs.SetInt("GraphicsPreset", p);
                        PlayerPrefs.SetString("GraphicsPresetName", PresetNames[p]);
                    }).sub.text = "";
                    AddChoice(s, "RESOLUTION", () =>
                    {
                        var r = Resolutions[ResolutionIndex()];
                        return $"{r.x} x {r.y}";
                    }, d =>
                    {
                        int i = (ResolutionIndex() + d + Resolutions.Length) % Resolutions.Length;
                        PlayerPrefs.SetInt("ResolutionIndex", i);
                        Screen.SetResolution(Resolutions[i].x, Resolutions[i].y, Screen.fullScreenMode);
                    });
                    AddChoice(s, "DISPLAY", () => Screen.fullScreenMode == FullScreenMode.Windowed ? "WINDOWED" : "FULLSCREEN", _ =>
                    {
                        Screen.fullScreenMode = Screen.fullScreenMode == FullScreenMode.Windowed
                            ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                    });
                    AddSection(s, "BEFORE THE SHIFT");
                    AddChoice(s, "AWARDS SHOW", () => PodiumShow.On ? "ON" : "OFF", _ => PodiumShow.On = !PodiumShow.On);
                    break;
                default:
                    AddSection(s, "ON THE FLOOR  ·  CLICK A ROW, THEN PRESS A KEY");
                    _bindRows.Clear();
                    foreach (var act in KeyBindings.All) AddBindRow(s, act);
                    var reset = AddRow(s, "RESET ALL TO DEFAULTS", null, "");
                    reset.activate = () =>
                    {
                        CancelListen();
                        KeyBindings.ResetAll();
                        foreach (var r in _bindRows.Values) { r.sub.style.display = DisplayStyle.None; r.refresh?.Invoke(); }
                    };
                    AddSection(s, "FIXED");
                    AddKeys("Undo / Redo", "CTRL+Z  CTRL+Y");
                    AddKeys("Cancel tool / back out", "ESC  ·  RMB");
                    AddSection(s, "IN THIS MENU");
                    AddKeys("Move", "W S  ·  ARROWS  ·  D-PAD");
                    AddKeys("Change a setting", "A D  ·  LEFT / RIGHT");
                    AddKeys("Select / Back", "ENTER / ESC  ·  A / B");
                    AddKeys("Next radio track", "M  ·  Y");
                    break;
            }
            AddBack(s);
            if (keep == 0) s.index = -1;
        }

        // ── Key rebinding ────────────────────────────────────────────────────────────────
        private readonly Dictionary<GameAction, Item> _bindRows = new Dictionary<GameAction, Item>();
        private GameAction? _listenFor;

        private void AddBindRow(MenuScreen s, GameAction act)
        {
            var it = AddRow(s, KeyBindings.ActionName(act), null, null);
            it.refresh = () =>
            {
                bool listening = _listenFor == act;
                it.value.text = listening ? "PRESS A KEY..." : $"[ {KeyBindings.KeyName(KeyBindings.Get(act))} ]";
                it.value.EnableInClassList("tm-row__value--changed", !listening && !KeyBindings.IsDefault(act));
            };
            it.activate = () => StartListen(act);
            it.refresh();
            _bindRows[act] = it;
        }

        private void StartListen(GameAction act)
        {
            CancelListen();
            _listenFor = act;
            foreach (var r in _bindRows.Values) r.sub.style.display = DisplayStyle.None;
            _bindRows[act].refresh();
            if (_hints != null) _hints.text = "PRESS A KEY     [ESC] CANCEL     [BACKSPACE] DEFAULT";
        }

        private void CancelListen()
        {
            if (_listenFor == null) return;
            var was = _listenFor.Value;
            _listenFor = null;
            if (_bindRows.TryGetValue(was, out var row)) row.refresh?.Invoke();
            UpdateHints();
        }

        /// <summary>While a row waits for a key: takes the next key press (ESC cancels, BACKSPACE resets that row). Returns true while listening.</summary>
        private bool HandleListen()
        {
            if (_listenFor == null) return false;
            if (Current == null || Current.id != "settings" || !_bindRows.ContainsKey(_listenFor.Value)) { CancelListen(); return false; }
            var kb = Keyboard.current;
            if (kb == null) return true;
            var act = _listenFor.Value;
            foreach (var kc in kb.allKeys)
            {
                if (!kc.wasPressedThisFrame) continue;
                var key = kc.keyCode;
                if (key == Key.Escape) { Click(); CancelListen(); return true; }
                GameAction? swapped;
                if (key == Key.Backspace || key == Key.Delete)
                {
                    swapped = KeyBindings.OwnerOf(KeyBindings.DefaultKey(act), act);
                    KeyBindings.ResetOne(act);
                }
                else if (KeyBindings.CanBind(key)) swapped = KeyBindings.Rebind(act, key);
                else { Beep(); return true; }   // a reserved key (ENTER, SHIFT...): keep waiting
                Click();
                _listenFor = null;
                foreach (var r in _bindRows.Values) r.refresh?.Invoke();
                if (swapped.HasValue && _bindRows.TryGetValue(act, out var row))
                {
                    row.sub.text = $"{KeyBindings.ActionName(swapped.Value)} now uses {KeyBindings.KeyName(KeyBindings.Get(swapped.Value))}";
                    row.sub.style.display = DisplayStyle.Flex;
                }
                UpdateHints();
                return true;
            }
            return true;
        }

        private static int CurrentPreset() =>Mathf.Clamp(PlayerPrefs.GetInt("GraphicsPreset", 0), 0, 2);
        private static int ResolutionIndex() => Mathf.Clamp(PlayerPrefs.GetInt("ResolutionIndex", 1), 0, Resolutions.Length - 1);

        private void AddKeys(string what, string keys)
        {
            var row = new VisualElement();
            row.AddToClassList("tm-keyrow");
            var a = new Label(what); a.AddToClassList("tm-keyrow__what");
            var b = new Label(keys); b.AddToClassList("tm-keyrow__key");
            row.Add(a); row.Add(b);
            _panelBody.Add(row);
        }

        private void SetVolume(string key, float v)
        {
            v = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(key, v);
            if (AudioManager.instance != null)
            {
                if (key == GameVolumeKey) AudioManager.instance.SetSfxVolume(v);
                else AudioManager.instance.SetMusicVolume(v);
            }
            if (key == MusicVolumeKey && _radioSrc != null) _radioSrc.volume = v * radioVolume;
        }

        [Serializable] private class SettingsJson { public float gameVolume = 1f; public float musicVolume = 0.7f; }
        private static string SettingsPath => Path.Combine(SaveSystem.SaveFolder, "settings.json");

        private void LoadSettingsJson()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return;
                var d = JsonUtility.FromJson<SettingsJson>(File.ReadAllText(SettingsPath));
                if (d == null) return;
                PlayerPrefs.SetFloat(GameVolumeKey, d.gameVolume);
                PlayerPrefs.SetFloat(MusicVolumeKey, d.musicVolume);
            }
            catch (Exception e) { Debug.LogWarning($"[TitleMenu] settings.json not read: {e.Message}"); }
        }

        private void SaveSettingsJson()
        {
            try
            {
                var d = new SettingsJson
                {
                    gameVolume = PlayerPrefs.GetFloat(GameVolumeKey, 1f),
                    musicVolume = PlayerPrefs.GetFloat(MusicVolumeKey, 0.7f),
                };
                if (File.Exists(SettingsPath))
                {
                    var old = JsonUtility.FromJson<SettingsJson>(File.ReadAllText(SettingsPath));
                    if (old != null && Mathf.Approximately(old.gameVolume, d.gameVolume) && Mathf.Approximately(old.musicVolume, d.musicVolume)) return;
                }
                Directory.CreateDirectory(SaveSystem.SaveFolder);
                File.WriteAllText(SettingsPath, JsonUtility.ToJson(d, true));
            }
            catch (Exception e) { Debug.LogWarning($"[TitleMenu] settings.json not written: {e.Message}"); }
        }

        // ── Clock Out ────────────────────────────────────────────────────────────────────
        private void OpenQuit()
        {
            if (_modal == null || Current?.id == "quit") return;
            var s = new MenuScreen { id = "quit", focal = "timeclock", horizontal = true };
            s.back = CloseQuit;
            var choices = _root.Q("quit-choices");
            choices.Clear();
            var stay = MakeRow("STAY", null, null);
            var leave = MakeRow("CLOCK OUT", null, null);
            choices.Add(stay.el); choices.Add(leave.el);
            stay.activate = CloseQuit;
            leave.activate = Quit;
            Register(s, stay); Register(s, leave);

            _modal.style.display = DisplayStyle.Flex;
            Animate(_modal, Prop.Opacity, 1f, 0.25f, TitleEase.OutQuad, 0f);
            var card = _modal.Q(className: "tm-modal__card");
            Animate(card, Prop.Y, 0f, 0.45f, TitleEase.OutBack, 40f);
            PushScreen(s);
        }

        private void CloseQuit()
        {
            if (Current?.id != "quit") return;
            PopScreen();
            Animate(_modal, Prop.Opacity, 0f, 0.18f, TitleEase.InQuad, null, () => _modal.style.display = DisplayStyle.None);
        }

        private void Quit()
        {
            _busy = true;
            Animate(_fade, Prop.Opacity, 1f, 0.6f, TitleEase.InOutSine, null, () =>
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            });
        }

        // ══════════════════════════════════════════════════════════════════════════════════
        // Row builders
        // ══════════════════════════════════════════════════════════════════════════════════

        private Item MakeRow(string label, string sub, string value, bool tall = false)
        {
            var el = new VisualElement();
            el.AddToClassList("tm-row");
            if (tall) el.AddToClassList("tm-row--tall");
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.AddToClassList("tm-item__bar");
            el.Add(bar);

            var content = new VisualElement();
            content.AddToClassList("tm-row__content");
            el.Add(content);

            var left = new VisualElement { pickingMode = PickingMode.Ignore };
            left.AddToClassList("tm-row__left");
            content.Add(left);
            var col = new VisualElement { pickingMode = PickingMode.Ignore };
            col.AddToClassList("tm-row__text-col");
            left.Add(col);
            var l = new Label(label) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("tm-row__label");
            col.Add(l);
            var subL = new Label(sub ?? "") { pickingMode = PickingMode.Ignore };
            subL.AddToClassList("tm-row__sub");
            subL.style.display = string.IsNullOrEmpty(sub) && !tall ? DisplayStyle.None : DisplayStyle.Flex;
            col.Add(subL);

            var v = new Label(value ?? "") { pickingMode = PickingMode.Ignore };
            v.AddToClassList("tm-row__value");
            content.Add(v);

            return new Item { el = el, bar = bar, content = content, value = v, sub = subL };
        }

        private Item AddRow(MenuScreen s, string label, string sub, string value, bool tall = false)
        {
            var it = MakeRow(label, sub, value, tall);
            _panelBody.Add(it.el);
            Register(s, it);
            return it;
        }

        private void AddSection(MenuScreen s, string label)
        {
            var el = new VisualElement();
            el.AddToClassList("tm-row");
            el.AddToClassList("tm-row--section");
            var l = new Label(label);
            l.AddToClassList("tm-row__section-label");
            el.Add(l);
            _panelBody.Add(el);
        }

        private Item AddChoice(MenuScreen s, string label, Func<string> get, Action<int> change)
        {
            var it = AddRow(s, label, null, null);
            it.refresh = () => it.value.text = $"<   {get()}   >";
            it.adjust = d => { change(d); it.refresh(); };
            it.activate = () => it.adjust(1);
            it.refresh();
            return it;
        }

        private Item AddMeter(MenuScreen s, string label, Func<float> get, Action<float> set)
        {
            var it = AddRow(s, label, null, null);
            var meter = new VisualElement();
            meter.AddToClassList("tm-meter");
            it.segs = new VisualElement[10];
            for (int i = 0; i < 10; i++)
            {
                int idx = i;
                var seg = new VisualElement();
                seg.AddToClassList("tm-meter__seg");
                seg.RegisterCallback<ClickEvent>(e =>
                {
                    if (Current != s) return;
                    set((idx + 1) / 10f);
                    it.refresh();
                    Click();
                    e.StopPropagation();
                });
                meter.Add(seg);
                it.segs[i] = seg;
            }
            it.value.parent.Insert(it.value.parent.IndexOf(it.value), meter);
            it.refresh = () =>
            {
                int on = Mathf.RoundToInt(get() * 10f);
                for (int i = 0; i < 10; i++) it.segs[i].EnableInClassList("is-on", i < on);
                it.value.text = $"{on * 10}%";
            };
            it.adjust = d => { set(Mathf.Round(Mathf.Clamp01(get() + d * 0.1f) * 10f) / 10f); it.refresh(); };
            it.activate = () => it.adjust(get() >= 0.99f ? -10 : 1);
            it.refresh();
            return it;
        }

        private void AddBack(MenuScreen s)
        {
            AddSection(s, "");
            var back = AddRow(s, "BACK", null, "ESC");
            back.activate = () => s.back?.Invoke();
        }

        private void Register(MenuScreen screen, Item item)
        {
            screen.items.Add(item);
            item.el.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (_busy || Current != screen || !item.IsEnabled) return;
                _gamepadLast = false;
                Select(screen, screen.items.IndexOf(item), true);
            });
            item.el.RegisterCallback<ClickEvent>(e =>
            {
                if (_busy || Current != screen || !item.IsEnabled) return;
                if (item.text != null && e.target is VisualElement t && item.text.Contains(t)) return;   // clicks inside the name box type
                Select(screen, screen.items.IndexOf(item), false);
                Activate(item);
            });
        }

        // ══════════════════════════════════════════════════════════════════════════════════
        // Selection + input
        // ══════════════════════════════════════════════════════════════════════════════════

        private void PushScreen(MenuScreen s)
        {
            if (Current != null && Current.index >= 0 && Current.index < Current.items.Count && s != Current)
                Highlight(Current.items[Current.index], false);
            _screens.Add(s);
            if (!string.IsNullOrEmpty(s.focal)) cameraRig?.FocusOn(s.focal);
            int start = s.index >= 0 ? s.index : FirstEnabled(s);
            s.index = -1;
            Select(s, start, false);
        }

        private void PopScreen()
        {
            if (_screens.Count <= 1) return;
            var top = Current;
            if (top.index >= 0 && top.index < top.items.Count) Highlight(top.items[top.index], false);
            BlurText();
            _screens.RemoveAt(_screens.Count - 1);
            var now = Current;
            if (!string.IsNullOrEmpty(now.focal)) cameraRig?.FocusOn(now.focal);
            if (now.index >= 0 && now.index < now.items.Count) Highlight(now.items[now.index], true);
        }

        private static int FirstEnabled(MenuScreen s)
        {
            for (int i = 0; i < s.items.Count; i++) if (s.items[i].IsEnabled) return i;
            return -1;
        }

        private void Select(MenuScreen s, int i, bool sound)
        {
            if (s == null || i < 0 || i >= s.items.Count || i == s.index) return;
            if (!s.items[i].IsEnabled) return;
            if (s.index >= 0 && s.index < s.items.Count) Highlight(s.items[s.index], false);
            s.index = i;
            var it = s.items[i];
            Highlight(it, true);
            if (sound) Beep();
            if (s.scroll != null && it.el.parent == s.scroll.contentContainer)
                _root.schedule.Execute(() => s.scroll.ScrollTo(it.el));
            if (s.id == "load" && _rowSave.TryGetValue(it, out var save)) ShowPreview(save);
            if (it.text == null) BlurText();
            else if (_gamepadLast || Keyboard.current != null && !IsMouseRecent()) it.text.Focus();
        }

        private float _lastMouseMove = -10f;
        private bool IsMouseRecent() => Time.unscaledTime - _lastMouseMove < 0.5f;

        private void Highlight(Item it, bool on)
        {
            if (it == null) return;
            if (on)
            {
                var el = it.el;
                el.schedule.Execute(() => { if (IsSelected(it)) el.AddToClassList("is-selected"); }).StartingIn(45);
            }
            else it.el.RemoveFromClassList("is-selected");
            if (it.bar != null) Animate(it.bar, Prop.ScaleX, on ? 1f : 0f, on ? 0.24f : 0.16f, on ? (Func<float, float>)TitleEase.OutCubic : TitleEase.InQuad);
            if (it.content != null) Animate(it.content, Prop.X, on ? 14f : 0f, on ? 0.34f : 0.18f, on ? (Func<float, float>)TitleEase.OutBack : TitleEase.OutCubic);
        }

        private bool IsSelected(Item it)
        {
            var s = Current;
            return s != null && s.index >= 0 && s.index < s.items.Count && s.items[s.index] == it;
        }

        private void Activate(Item it)
        {
            if (it == null || !it.IsEnabled || it.activate == null) return;
            Click();
            it.activate();
        }

        private void Move(MenuScreen s, int step)
        {
            if (s.items.Count == 0) return;
            int i = s.index;
            for (int n = 0; n < s.items.Count; n++)
            {
                i = (i + step + s.items.Count) % s.items.Count;
                if (s.items[i].IsEnabled) { Select(s, i, true); return; }
            }
        }

        private static bool IsTyping(VisualElement fe)
        {
            for (var v = fe; v != null; v = v.parent)
                if (v.ClassListContains("unity-base-text-field")) return true;
            return false;
        }

        private bool IsTyping() => IsTyping(_root?.panel?.focusController?.focusedElement as VisualElement);

        private void BlurText()
        {
            if (_root?.panel?.focusController?.focusedElement is VisualElement fe && IsTyping(fe)) fe.Blur();
        }

        private void HandleInput(float dt)
        {
            var s = Current;
            if (s == null) return;
            if (HandleListen()) return;   // a Controls row is waiting for its new key
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            var mouse = Mouse.current;
            if (mouse != null && mouse.delta.ReadValue().sqrMagnitude > 1f) _lastMouseMove = Time.unscaledTime;
            bool typing = IsTyping();

            Vector2Int dir = Vector2Int.zero;
            bool kbAny = false, gpAny = false;
            if (kb != null)
            {
                if (kb.upArrowKey.isPressed || !typing && kb.wKey.isPressed) { dir.y += 1; kbAny = true; }
                if (kb.downArrowKey.isPressed || !typing && kb.sKey.isPressed) { dir.y -= 1; kbAny = true; }
                if (!typing && (kb.leftArrowKey.isPressed || kb.aKey.isPressed)) { dir.x -= 1; kbAny = true; }
                if (!typing && (kb.rightArrowKey.isPressed || kb.dKey.isPressed)) { dir.x += 1; kbAny = true; }
            }
            if (gp != null)
            {
                Vector2 st = gp.leftStick.ReadValue();
                if (gp.dpad.up.isPressed || st.y > 0.55f) { dir.y += 1; gpAny = true; }
                if (gp.dpad.down.isPressed || st.y < -0.55f) { dir.y -= 1; gpAny = true; }
                if (gp.dpad.left.isPressed || st.x < -0.55f) { dir.x -= 1; gpAny = true; }
                if (gp.dpad.right.isPressed || st.x > 0.55f) { dir.x += 1; gpAny = true; }
            }
            dir.x = Mathf.Clamp(dir.x, -1, 1);
            dir.y = Mathf.Clamp(dir.y, -1, 1);

            bool confirm = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || !typing && kb.spaceKey.wasPressedThisFrame)
                           || gp != null && gp.buttonSouth.wasPressedThisFrame;
            bool back = kb != null && kb.escapeKey.wasPressedThisFrame || gp != null && gp.buttonEast.wasPressedThisFrame;
            bool radio = kb != null && !typing && kb.mKey.wasPressedThisFrame || gp != null && gp.buttonNorth.wasPressedThisFrame;

            if (gp != null && (gpAny || gp.buttonSouth.wasPressedThisFrame || gp.buttonEast.wasPressedThisFrame)) SetDevice(true);
            else if (kbAny || confirm || back) SetDevice(false);

            // Fire once on press, then repeat while held.
            bool fire = false;
            if (dir != _heldDir) { _heldDir = dir; _heldTime = 0f; _nextRepeat = 0.38f; fire = dir != Vector2Int.zero; }
            else if (dir != Vector2Int.zero)
            {
                _heldTime += dt;
                if (_heldTime >= _nextRepeat) { fire = true; _nextRepeat += 0.11f; }
            }

            if (fire)
            {
                if (s.scrollOnly != null && dir.y != 0)
                    s.scrollOnly.scrollOffset += new Vector2(0f, -dir.y * 90f);
                else if (s.horizontal)
                    Move(s, dir.x != 0 ? dir.x : -dir.y);
                else if (dir.y != 0)
                {
                    if (typing) BlurText();
                    Move(s, -dir.y);
                }
                else if (dir.x != 0 && s.index >= 0 && s.items[s.index].adjust != null)
                {
                    s.items[s.index].adjust(dir.x);
                    Beep();
                }
            }

            if (confirm && s.index >= 0 && s.index < s.items.Count) Activate(s.items[s.index]);
            else if (back)
            {
                if (typing) BlurText();
                Click();
                s.back?.Invoke();
            }
            if (radio) NextTrack();
        }

        private void SetDevice(bool gamepad)
        {
            if (_gamepadLast == gamepad && _hints != null && !string.IsNullOrEmpty(_hints.text)) return;
            _gamepadLast = gamepad;
            UpdateHints();
        }

        private void UpdateHints()
        {
            if (_hints == null) return;
            _hints.text = _gamepadLast
                ? "[A] SELECT     [B] BACK     [Y] NEXT TRACK"
                : "[ENTER] SELECT     [ESC] BACK     [M] NEXT TRACK";
        }

        // ══════════════════════════════════════════════════════════════════════════════════
        // Loading the game
        // ══════════════════════════════════════════════════════════════════════════════════

        /// <param name="show">The podium first (<see cref="PodiumShow"/>), with the crew of <paramref name="save"/>; no save = nobody works there yet.</param>
        private void LoadGame(string focal, bool show = false, string save = null)
        {
            if (_busy) return;
            _busy = true;
            SaveSettingsJson();
            cameraRig?.FocusOn(focal);
            Animate(_fade, Prop.Opacity, 1f, 0.7f, TitleEase.InOutSine, null, () =>
            {
                void Load() => StartCoroutine(LoadAsync());
                if (!show || !PodiumShow.On || !PodiumShow.Play(GetComponent<UIDocument>(), TitleSaveInfo.ReadPodium(save), Load)) Load();
            }, 0.25f);
            if (_radioSrc != null) StartCoroutine(FadeOutRadio(0.9f));
        }

        private IEnumerator LoadAsync()
        {
            var screen = LoadingScreenManager.Spawn(_loadInfo);
            // The game's pipeline goes back in BEFORE the scene change, behind the loading screen: swapping it during
            // the change crashed Unity with the GPU Resident Drawer on. A few frames let the drawer settle first.
            // The title's own 3D set is switched off first, a few frames before the scene change, so the GPU Resident
            // Drawer lets go of its thousands of renderers in ordinary frames instead of all at once while the scene
            // unloads (that crashed Unity natively, 2026-12-07/08). The loading screen hides the empty view.

            foreach (var r in FindObjectsByType<Renderer>())
                if (r.gameObject.scene == gameObject.scene) r.enabled = false;
            for (int i = 0; i < 3; i++) yield return null;
            if (TitlePipelineOverride.Instance != null)
            {
                TitlePipelineOverride.Instance.SwitchToGamePipeline();
                for (int i = 0; i < 3; i++) yield return null;
            }
            // A plain (blocking) load, like pressing Play on Main. LoadSceneAsync crashed Unity natively with the GPU
            // Resident Drawer on (ObjectDispatcher job, 3 times, 2026-12-07/08), and bought nothing: GameContext loads
            // the save in one blocking frame anyway. The loading screen stays up (DontDestroyOnLoad); GameContext
            // closes it when the game is ready.
            SceneManager.LoadScene(gameSceneName);
        }

        private IEnumerator FadeOutRadio(float seconds)
        {
            float v0 = _radioSrc.volume;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                _radioSrc.volume = Mathf.Lerp(v0, 0f, t / seconds);
                yield return null;
            }
            _radioSrc.Stop();
        }

        // ══════════════════════════════════════════════════════════════════════════════════
        // Saves: fill in each save's in-game clock as the worker threads finish
        // ══════════════════════════════════════════════════════════════════════════════════

        private void PollSaveClocks()
        {
            foreach (var e in _saves)
            {
                if (!e.PollClock()) continue;
                if (e == _newest) RefreshContinueText();
                if (_saveRows.TryGetValue(e, out var row)) row.refresh?.Invoke();
                if (e == _previewed) FillPreview(e);
            }
        }

        // ══════════════════════════════════════════════════════════════════════════════════
        // Intro, shading, logo
        // ══════════════════════════════════════════════════════════════════════════════════

        /// <summary>Plays the boot splash over the title screen. The menu stays hidden (and input off) until the dock door
        /// has rolled up on the warehouse, then the logo and buttons drop in. The radio starts when the title card lands.</summary>
        private void RunSplash()
        {
            _busy = true;
            Set(_fade, Prop.Opacity, 0f);
            _fade.pickingMode = PickingMode.Ignore;
            if (_logo != null) Set(_logo, Prop.Opacity, 0f);
            if (_radio != null) Set(_radio, Prop.Opacity, 0f);
            foreach (var it in _main.items) Set(it.el, Prop.Opacity, 0f);
            TitleSplash.Show(GetComponent<UIDocument>(), default,
                onTitleImpact: () => { _holdRadio = false; if (_radioOn) NextTrack(); },
                onFinished: () =>
                {
                    _busy = false;
                    if (_holdRadio) { _holdRadio = false; if (_radioOn) NextTrack(); }
                    PlayIntro(false, -0.45f);
                });
        }

        private void PlayIntro(bool fadeFromBlack, float shift = 0f)
        {
            if (fadeFromBlack)
                Animate(_fade, Prop.Opacity, 0f, 1.6f, TitleEase.InOutSine, 1f, () => _fade.pickingMode = PickingMode.Ignore, 0.15f);
            if (_logo != null)
            {
                Animate(_logo, Prop.Opacity, 1f, 0.7f, TitleEase.OutCubic, 0f, null, 0.5f + shift);
                Animate(_logo, Prop.Y, 0f, 0.9f, TitleEase.OutBack, -36f, null, 0.5f + shift);
            }
            int n = 0;
            foreach (var it in _main.items)
            {
                Animate(it.el, Prop.Opacity, 1f, 0.5f, TitleEase.OutCubic, 0f, null, 0.8f + shift + n * 0.07f);
                Animate(it.el, Prop.X, 0f, 0.6f, TitleEase.OutCubic, -50f, null, 0.8f + shift + n * 0.07f);
                n++;
            }
            if (_radio != null)
            {
                Animate(_radio, Prop.Opacity, 1f, 0.6f, TitleEase.OutCubic, 0f, null, 1.4f + shift);
                Animate(_radio, Prop.Y, 0f, 0.6f, TitleEase.OutCubic, 30f, null, 1.4f + shift);
            }
            // Disabled items rest at their USS opacity after the fade-in.
            foreach (var it in _main.items)
            {
                var off = it;
                if (!off.IsEnabled) off.el.schedule.Execute(() => off.el.style.opacity = StyleKeyword.Null).StartingIn(1600 + n * 70);
            }
        }

        private void BuildShading()
        {
            var left = _root.Q("shade-left");
            if (left != null)
            {
                var tex = new Texture2D(256, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                for (int x = 0; x < 256; x++)
                {
                    float u = x / 255f;
                    float a = Mathf.Pow(1f - Mathf.SmoothStep(0f, 1f, u), 1.6f) * 0.82f;
                    var c = new Color(0.07f, 0.04f, 0.025f, a);
                    tex.SetPixel(x, 0, c); tex.SetPixel(x, 1, c);
                }
                tex.Apply();
                left.style.backgroundImage = new StyleBackground(tex);
            }
            var bottom = _root.Q("shade-bottom");
            if (bottom != null)
            {
                var tex = new Texture2D(2, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                for (int y = 0; y < 128; y++)
                {
                    float a = Mathf.Pow(1f - y / 127f, 2f) * 0.55f;   // row 0 = bottom
                    var c = new Color(0.07f, 0.04f, 0.025f, a);
                    tex.SetPixel(0, y, c); tex.SetPixel(1, y, c);
                }
                tex.Apply();
                bottom.style.backgroundImage = new StyleBackground(tex);
            }
            var stripe = _root.Q(className: "tm-logo__stripe");
            if (stripe != null)
            {
                const int w = 512, h = 12;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
                var amber = new Color(0.96f, 0.65f, 0.14f);
                var ink = new Color(0.13f, 0.11f, 0.09f);
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, ((x + y) / 12) % 2 == 0 ? amber : ink);
                tex.Apply();
                stripe.style.backgroundImage = new StyleBackground(tex);
            }
        }

        private void BuildBarcode()
        {
            var bc = _root.Q("barcode");
            if (bc == null) return;
            bc.Clear();
            var rng = new System.Random(48213);
            var ink = new Color(0.13f, 0.11f, 0.09f);
            void Bar(float w, bool black, float h = 1f)
            {
                var b = new VisualElement { pickingMode = PickingMode.Ignore };
                b.style.width = w;
                b.style.flexShrink = 0;
                b.style.height = Length.Percent(h * 100f);
                b.style.alignSelf = Align.FlexStart;
                if (black) b.style.backgroundColor = ink;
                bc.Add(b);
            }
            // Guard bars run long, like a UPC.
            Bar(2, true); Bar(2, false); Bar(2, true);
            for (int i = 0; i < 52; i++)
            {
                Bar(1 + rng.Next(0, 4), true, 0.86f);
                Bar(1 + rng.Next(0, 3), false, 0.86f);
                if (i == 25) { Bar(2, false); Bar(2, true); Bar(2, false); Bar(2, true); Bar(2, false); }
            }
            Bar(2, true); Bar(2, false); Bar(2, true);
        }

        // ══════════════════════════════════════════════════════════════════════════════════
        // Audio: hooks, synthesized fallbacks, radio
        // ══════════════════════════════════════════════════════════════════════════════════

        private void SetupAudio()
        {
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.spatialBlend = 0f;
            _sfx.ignoreListenerPause = true;

            _radioSrc = gameObject.AddComponent<AudioSource>();
            _radioSrc.playOnAwake = false;
            _radioSrc.spatialBlend = 0f;
            _radioSrc.loop = false;
            _radioSrc.volume = PlayerPrefs.GetFloat(MusicVolumeKey, 0.7f) * radioVolume;

            _synthBeep = SynthBeep();
            _synthClick = SynthClick();

            _radioOn = PlayerPrefs.GetInt(RadioOnKey, 1) == 1;
            if (_radioOn && !_holdRadio) NextTrack();
            else UpdateTrackLabel();
        }

        private float SfxLevel => PlayerPrefs.GetFloat(GameVolumeKey, 1f) * sfxVolume;

        /// <summary>Barcode-scanner beep: selection moves.</summary>
        private void Beep()
        {
            BarcodeBeep?.Invoke();
            var clip = barcodeBeep != null ? barcodeBeep : _synthBeep;
            if (_sfx == null || clip == null) return;
            _sfx.pitch = 1f + UnityEngine.Random.Range(-0.03f, 0.03f);
            _sfx.PlayOneShot(clip, SfxLevel * 0.6f);
        }

        /// <summary>Clipboard click: confirms and backs.</summary>
        private void Click()
        {
            ClipboardClick?.Invoke();
            var clip = clipboardClick != null ? clipboardClick : _synthClick;
            if (_sfx == null || clip == null) return;
            _sfx.pitch = 1f;
            _sfx.PlayOneShot(clip, SfxLevel);
        }

        private static AudioClip SynthBeep()
        {
            const int rate = 44100;
            int n = (int)(rate * 0.075f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Min(1f, t / 0.003f) * Mathf.Clamp01((0.075f - t) / 0.02f);
                float s = Mathf.Sin(2f * Mathf.PI * 2850f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 8550f * t);
                d[i] = s * env * 0.35f;
            }
            var clip = AudioClip.Create("TitleBeep", n, 1, rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        private static AudioClip SynthClick()
        {
            const int rate = 44100;
            int n = (int)(rate * 0.09f);
            var d = new float[n];
            var rng = new System.Random(7);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 110f);
                float tick = Mathf.Sin(2f * Mathf.PI * 1500f * t) * Mathf.Exp(-t * 140f) * 0.35f;
                float thump = Mathf.Sin(2f * Mathf.PI * 150f * t) * Mathf.Exp(-t * 35f) * 0.7f;
                d[i] = (noise * 0.55f + tick + thump) * 0.5f;
            }
            var clip = AudioClip.Create("TitleClick", n, 1, rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        private void SetRadio(bool on)
        {
            _radioOn = on;
            PlayerPrefs.SetInt(RadioOnKey, on ? 1 : 0);
            if (!on && _radioSrc != null) _radioSrc.Stop();
            if (on) { _track--; NextTrack(); }
            UpdateTrackLabel();
        }

        /// <summary>Plays the next radio track (hook: fill <see cref="radioTracks"/> with lo-fi clips).</summary>
        public void NextTrack()
        {
            if (radioTracks == null || radioTracks.Length == 0 || _radioSrc == null || !_radioOn) { UpdateTrackLabel(); return; }
            for (int n = 0; n < radioTracks.Length; n++)
            {
                _track = (_track + 1) % radioTracks.Length;
                if (radioTracks[_track] != null) break;
            }
            var clip = radioTracks[_track];
            if (clip == null) { UpdateTrackLabel(); return; }
            _radioSrc.clip = clip;
            _trackHeard = false;
            _trackStartedAt = Time.unscaledTime;
            _radioSrc.volume = PlayerPrefs.GetFloat(MusicVolumeKey, 0.7f) * radioVolume;
            _radioSrc.Play();
            RadioTrackStarted?.Invoke(clip);
            UpdateTrackLabel();
        }

        /// <summary>Writes the player's company ("TAD" / "DISTRIBUTION") onto the shipping-label logo. Null = the saved name.</summary>
        private void ApplyBrand(string playerName)
        {
            if (_root == null) return;
            string owner = CompanyBrand.Owner(playerName);
            var sender = _root.Q<Label>("logo-sender");
            if (sender != null) sender.text = CompanyBrand.Sender(playerName);
            SetLogoLine(_root.Q<Label>("logo-line1"), owner, -18f);
            SetLogoLine(_root.Q<Label>("logo-line2"), CompanyBrand.Kind, -10f);
        }

        private static void SetLogoLine(Label line, string text, float baseMarginBottom)
        {
            if (line == null) return;
            line.text = text;
            // 78 px fits about 7 letters across the 470 px label; longer words shrink to fit.
            int size = CompanyBrand.FitSize(text, 78, 7f, 34);
            line.style.fontSize = size;
            line.style.letterSpacing = 6f * size / 78f;
            line.style.marginBottom = size < 78 ? -2f : baseMarginBottom;   // a shrunk line keeps clear of the line below
        }

        private void UpdateTrackLabel()
        {
            if (_radioTrack == null) return;
            if (!_radioOn) _radioTrack.text = "Radio off";
            else if (_radioSrc != null && _radioSrc.clip != null && _radioSrc.isPlaying) _radioTrack.text = radioTitles != null && _track >= 0 && _track < radioTitles.Length && !string.IsNullOrEmpty(radioTitles[_track]) ? BrandTitle(radioTitles[_track]) : Pretty(_radioSrc.clip.name);
            else _radioTrack.text = "Static on 88.1  ·  no tapes loaded";
        }

        /// <summary>The theme song is the company's: "Company Theme" (or the old "Pacific Pallet Theme") -> "Tad Distribution Theme".</summary>
        private static string BrandTitle(string title)
        {
            string owner = CompanyBrand.Owner();
            string company = owner.Substring(0, 1) + owner.Substring(1).ToLowerInvariant() + " Distribution";
            return title.Replace("Pacific Pallet", company).Replace("Company Theme", company + " Theme");
        }

        private static string Pretty(string clipName) => clipName.Replace('_', ' ').Replace('-', ' ');

        private void TickRadio()
        {
            bool playing = _radioSrc != null && _radioSrc.isPlaying;
            if (playing) _trackHeard = true;
            // A streamed clip reports "not playing" for a moment while it loads: only move on once this track has
            // really played and ended (or never started within 6 s).
            bool ended = _trackHeard || Time.unscaledTime - _trackStartedAt > 6f;
            if (_radioOn && !_busy && _radioSrc != null && _radioSrc.clip != null && !playing && ended && radioTracks != null && radioTracks.Length > 0)
                NextTrack();

            float t = Time.unscaledTime;
            for (int i = 0; i < _eqBars.Count; i++)
            {
                float h = playing
                    ? 4f + Mathf.PerlinNoise(t * 3.2f, i * 1.7f) * 26f
                    : 3f + (Mathf.Sin(t * 1.4f + i * 0.9f) * 0.5f + 0.5f) * (_radioOn ? 5f : 1f);
                _eqBars[i].style.height = h;
            }
        }

        private void BuildEqualizer()
        {
            if (_radioEq == null) return;
            _radioEq.Clear();
            _eqBars.Clear();
            for (int i = 0; i < 5; i++)
            {
                var b = new VisualElement { pickingMode = PickingMode.Ignore };
                b.AddToClassList("tm-radio__bar");
                b.style.height = 4;
                _radioEq.Add(b);
                _eqBars.Add(b);
            }
        }

        // ══════════════════════════════════════════════════════════════════════════════════
        // Tweens (unscaled time, own easing curves)
        // ══════════════════════════════════════════════════════════════════════════════════

        private enum Prop { Opacity, X, Y, ScaleX, Rotate }

        private class Tween
        {
            public VisualElement el;
            public Prop prop;
            public float from, to, t, dur, delay;
            public Func<float, float> ease;
            public Action done;
        }

        private readonly Dictionary<(VisualElement, Prop), Tween> _tweens = new Dictionary<(VisualElement, Prop), Tween>();
        private readonly Dictionary<(VisualElement, Prop), float> _values = new Dictionary<(VisualElement, Prop), float>();
        private readonly List<(VisualElement, Prop)> _tweenKeys = new List<(VisualElement, Prop)>();

        private float Value(VisualElement el, Prop p)
        {
            if (_values.TryGetValue((el, p), out var v)) return v;
            return p == Prop.Opacity || p == Prop.ScaleX ? (p == Prop.ScaleX ? 0f : 1f) : 0f;
        }

        /// <summary>Tweens one property of an element from its current (or given) value. A new tween on the same
        /// element + property replaces the old one, starting from wherever it had got to.</summary>
        private void Animate(VisualElement el, Prop p, float to, float dur, Func<float, float> ease,
                             float? from = null, Action done = null, float delay = 0f)
        {
            if (el == null) return;
            float start = from ?? Value(el, p);
            if (from.HasValue) Set(el, p, start);
            _tweens[(el, p)] = new Tween { el = el, prop = p, from = start, to = to, dur = Mathf.Max(0.001f, dur), delay = delay, ease = ease ?? TitleEase.Linear, done = done };
        }

        private void TickTweens(float dt)
        {
            if (_tweens.Count == 0) return;
            _tweenKeys.Clear();
            _tweenKeys.AddRange(_tweens.Keys);
            foreach (var key in _tweenKeys)
            {
                if (!_tweens.TryGetValue(key, out var tw)) continue;
                if (tw.delay > 0f) { tw.delay -= dt; continue; }
                tw.t = Mathf.Min(1f, tw.t + dt / tw.dur);
                Set(tw.el, tw.prop, Mathf.LerpUnclamped(tw.from, tw.to, tw.ease(tw.t)));
                if (tw.t >= 1f)
                {
                    if (_tweens.TryGetValue(key, out var cur) && cur == tw) _tweens.Remove(key);
                    tw.done?.Invoke();
                }
            }
        }

        private void Set(VisualElement el, Prop p, float v)
        {
            _values[(el, p)] = v;
            switch (p)
            {
                case Prop.Opacity: el.style.opacity = v; break;
                case Prop.ScaleX: el.style.scale = new Scale(new Vector3(v, 1f, 1f)); break;
                case Prop.Rotate: el.style.rotate = new Rotate(new Angle(v, AngleUnit.Degree)); break;
                default:
                    el.style.translate = new Translate(new Length(Value(el, Prop.X)), new Length(Value(el, Prop.Y)));
                    break;
            }
        }
    }
}
