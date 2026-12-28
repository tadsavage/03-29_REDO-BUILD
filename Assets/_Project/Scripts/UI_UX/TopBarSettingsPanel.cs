using UnityEngine;
using UnityEngine.UIElements;

public class TopBarSettingsPanel : MonoBehaviour
{
    // Graphics presets
    private Button _igBtnScreamin, _igBtnGood, _igBtnToaster;

    // Difficulty
    private Button _igBtnClerk, _igBtnSupervisor, _igBtnManager;

    // Autosave
    private readonly System.Collections.Generic.Dictionary<int, Button> _igAutoSaveButtons = new();

    // Resolution & audio
    private DropdownField _igResolutionDropdown;
    private Slider _igGameVolumeSlider, _igMusicVolumeSlider;
    private int _igCurrentResIdx = 1;
    private int _igPendingResIdx = -1;

    private Button _igBtnWarehouseMaterial;

    private Button _igBtnHudSounds;

    private Button _igBtnLivelyDock;
    private Button _igBtnLevelShow;

    private void RefreshLivelyDockButton()
    {
        if (_igBtnLivelyDock != null) _igBtnLivelyDock.text = "LIVELY DOCK: " + GameCore.Hud.DockMood.Setting.ToString().ToUpperInvariant();
    }

    private void RefreshHudSoundsButton()
    {
        if (_igBtnHudSounds != null) _igBtnHudSounds.text = GameCore.Hud.HudFx.SoundsOn ? "HUD SOUNDS: ON" : "HUD SOUNDS: OFF";
    }

    private void RefreshWarehouseMaterialButton()
    {
        if (_igBtnWarehouseMaterial != null)
            _igBtnWarehouseMaterial.text = BuildMenuUI.WarehouseMaterialOn ? "PLAIN MATERIAL: ON" : "PLAIN MATERIAL: OFF";
    }

    // UI state
    private VisualElement _igSettingsOverlay;
    private VisualElement _igResConfirmOverlay;

    private static readonly Resolution[] CommonResolutions =
    {
        new Resolution { width = 1280, height = 720  },
        new Resolution { width = 1920, height = 1080 },
        new Resolution { width = 2560, height = 1440 },
        new Resolution { width = 3840, height = 2160 },
    };

    private const string GameVolParam  = "GameVolume";
    private const string MusicVolParam = "MusicVolume";

    public void Init(VisualElement hudRoot)
    {
        _igSettingsOverlay    = hudRoot.Q<VisualElement>("in-game-settings-overlay");
        _igResConfirmOverlay  = hudRoot.Q<VisualElement>("ig-res-confirm-overlay");
        _igBtnScreamin        = hudRoot.Q<Button>("ig-btn-screamin");
        _igBtnGood            = hudRoot.Q<Button>("ig-btn-good");
        _igBtnToaster         = hudRoot.Q<Button>("ig-btn-toaster");
        _igBtnClerk           = hudRoot.Q<Button>("ig-btn-diff-clerk");
        _igBtnSupervisor      = hudRoot.Q<Button>("ig-btn-diff-supervisor");
        _igBtnManager         = hudRoot.Q<Button>("ig-btn-diff-manager");
        _igResolutionDropdown = hudRoot.Q<DropdownField>("ig-resolution-dropdown");
        _igGameVolumeSlider   = hudRoot.Q<Slider>("ig-slider-game-volume");
        _igMusicVolumeSlider  = hudRoot.Q<Slider>("ig-slider-music-volume");

        // Graphics preset buttons
        _igBtnScreamin?.RegisterCallback<ClickEvent>(_ => ApplyGraphicsPreset("Ultra"));
        _igBtnGood?.RegisterCallback<ClickEvent>(_ => ApplyGraphicsPreset("Good"));
        _igBtnToaster?.RegisterCallback<ClickEvent>(_ => ApplyGraphicsPreset("Toaster"));

        // Difficulty buttons
        _igBtnClerk?.RegisterCallback<ClickEvent>(_ => ApplyDifficulty(0));
        _igBtnSupervisor?.RegisterCallback<ClickEvent>(_ => ApplyDifficulty(1));
        _igBtnManager?.RegisterCallback<ClickEvent>(_ => ApplyDifficulty(2));

        // Autosave interval + load
        foreach (int h in AutoSaveSettings.Choices)
        {
            var b = hudRoot.Q<Button>($"ig-btn-autosave-{h}");
            if (b == null) continue;
            int hours = h;
            _igAutoSaveButtons[h] = b;
            b.RegisterCallback<ClickEvent>(_ => { AutoSaveSettings.Hours = hours; RefreshAutoSaveButtons(); });
        }
        hudRoot.Q<Button>("ig-btn-load-autosave")?.RegisterCallback<ClickEvent>(_ =>
        {
            var ps = FindAnyObjectByType<PlacementSystem>();
            if (ps != null && ps.LoadNewestAutoSave()) Close();
        });
        RefreshAutoSaveButtons();

        // Warehouse view (HUD phase 2, 2026-12-21): the plain-material view lives here now that the old UI CONTROL bar is gone.
        _igBtnWarehouseMaterial = hudRoot.Q<Button>("ig-btn-warehouse-material");
        _igBtnWarehouseMaterial?.RegisterCallback<ClickEvent>(_ => { BuildMenuUI.ToggleWarehouseMaterial(); RefreshWarehouseMaterialButton(); });
        RefreshWarehouseMaterialButton();

        // HUD sounds switch (HUD phase 4): built in code next to the warehouse-view button, same look.
        if (_igBtnWarehouseMaterial != null && _igBtnWarehouseMaterial.parent != null)
        {
            _igBtnHudSounds = new Button { name = "ig-btn-hud-sounds" };
            foreach (var c in _igBtnWarehouseMaterial.GetClasses()) _igBtnHudSounds.AddToClassList(c);
            _igBtnHudSounds.clicked += () => { GameCore.Hud.HudFx.SoundsOn = !GameCore.Hud.HudFx.SoundsOn; RefreshHudSoundsButton(); GameCore.Hud.HudFx.Sound("UIClick"); };
            var par = _igBtnWarehouseMaterial.parent;
            par.Insert(par.IndexOf(_igBtnWarehouseMaterial) + 1, _igBtnHudSounds);

            // The living side dock: Full / Calm / Off, same look.
            _igBtnLivelyDock = new Button { name = "ig-btn-lively-dock" };
            foreach (var c in _igBtnWarehouseMaterial.GetClasses()) _igBtnLivelyDock.AddToClassList(c);
            _igBtnLivelyDock.clicked += () =>
            {
                GameCore.Hud.DockMood.Setting = (GameCore.Hud.DockMood.Level)(((int)GameCore.Hud.DockMood.Setting + 1) % 3);
                RefreshLivelyDockButton(); GameCore.Hud.HudFx.Sound("UIClick");
            };
            par.Insert(par.IndexOf(_igBtnHudSounds) + 1, _igBtnLivelyDock);

            // The level-up show: every level / every 5th / a card only.
            _igBtnLevelShow = new Button { name = "ig-btn-level-show" };
            foreach (var c in _igBtnWarehouseMaterial.GetClasses()) _igBtnLevelShow.AddToClassList(c);
            _igBtnLevelShow.clicked += () =>
            {
                LevelUpShow.Setting = (LevelUpShow.Level)(((int)LevelUpShow.Setting + 1) % 3);
                _igBtnLevelShow.text = LevelUpShow.SettingText; GameCore.Hud.HudFx.Sound("UIClick");
            };
            _igBtnLevelShow.text = LevelUpShow.SettingText;
            par.Insert(par.IndexOf(_igBtnLivelyDock) + 1, _igBtnLevelShow);

            // The manager's looks: same screen as in the title menu, over the paused game.
            var manager = new Button(AvatarCreatorStage.OpenInGame) { name = "ig-btn-manager-look", text = "EDIT MANAGER APPEARANCE" };
            foreach (var c in _igBtnWarehouseMaterial.GetClasses()) manager.AddToClassList(c);
            par.Insert(par.IndexOf(_igBtnLevelShow) + 1, manager);

            // The podium before the game.
            var podium = new Button { name = "ig-btn-podium", text = PodiumShow.SettingText };
            foreach (var c in _igBtnWarehouseMaterial.GetClasses()) podium.AddToClassList(c);
            podium.clicked += () => { PodiumShow.On = !PodiumShow.On; podium.text = PodiumShow.SettingText; GameCore.Hud.HudFx.Sound("UIClick"); };
            par.Insert(par.IndexOf(manager) + 1, podium);
            // They do not fit in one line: two by two.
            par.style.flexWrap = Wrap.Wrap; par.style.height = StyleKeyword.Auto; par.style.justifyContent = Justify.SpaceBetween;
            foreach (var child in par.Children())
            { child.style.flexBasis = Length.Percent(48.5f); child.style.flexGrow = 0f; child.style.flexShrink = 0f; child.style.marginLeft = child.style.marginRight = 0f; child.style.marginBottom = 6f; }
        }
        RefreshHudSoundsButton();
        RefreshLivelyDockButton();

        // Settings done button
        hudRoot.Q<Button>("ig-settings-done")?.RegisterCallback<ClickEvent>(_ => Close());

        // Resolution confirmation
        hudRoot.Q<Button>("ig-btn-res-yes")?.RegisterCallback<ClickEvent>(_ => OnResolutionAccepted());
        hudRoot.Q<Button>("ig-btn-res-no")?.RegisterCallback<ClickEvent>(_ => OnResolutionCancelled());

        // Volume sliders
        if (_igGameVolumeSlider  != null) _igGameVolumeSlider.RegisterValueChangedCallback(evt => SetVolume(GameVolParam, evt.newValue));
        if (_igMusicVolumeSlider != null) _igMusicVolumeSlider.RegisterValueChangedCallback(evt => SetVolume(MusicVolParam, evt.newValue));

        BuildResolutionDropdown();
        ApplyStoredSettings();
    }

    public void Open()
    {
        RefreshWarehouseMaterialButton();
        // The profile may have been changed outside this menu (the FPS box, the dev card).
        var gfx = GraphicsPresetManager.Instance;
        if (gfx != null) HighlightPreset(gfx.CurrentPreset.ToString());
        if (_igSettingsOverlay != null)
        {
            _igSettingsOverlay.style.display = DisplayStyle.Flex;
            _igSettingsOverlay.pickingMode   = PickingMode.Position;
            UIModalGuard.PushBlocking(this, () => _igSettingsOverlay != null && _igSettingsOverlay.style.display == DisplayStyle.Flex);
            UIInputGuard.RaiseToFront(_igSettingsOverlay);
        }
    }

    public void Close()
    {
        UIModalGuard.Pop(this);
        if (_igSettingsOverlay != null)
        {
            _igSettingsOverlay.style.display = DisplayStyle.None;
            _igSettingsOverlay.pickingMode   = PickingMode.Ignore;
        }
        if (_igResConfirmOverlay != null)
        {
            _igResConfirmOverlay.style.display = DisplayStyle.None;
            _igResConfirmOverlay.pickingMode   = PickingMode.Ignore;
        }
        _igPendingResIdx = -1;
    }

    private void RefreshAutoSaveButtons()
    {
        int current = AutoSaveSettings.Hours;
        foreach (var kv in _igAutoSaveButtons)
        {
            if (kv.Key == current) kv.Value.AddToClassList("gfx-btn--active");
            else kv.Value.RemoveFromClassList("gfx-btn--active");
        }
    }

    private void ApplyStoredSettings()
    {
        string preset = PlayerPrefs.GetString("GraphicsPresetName", "Ultra");
        ApplyGraphicsPreset(preset, notify: false);

        int diff = PlayerPrefs.GetInt("Difficulty", 0);
        ApplyDifficulty(diff);

        float gv = PlayerPrefs.GetFloat(GameVolParam, 1f);
        float mv = PlayerPrefs.GetFloat(MusicVolParam, 0.7f);
        if (_igGameVolumeSlider  != null) _igGameVolumeSlider.SetValueWithoutNotify(gv);
        if (_igMusicVolumeSlider != null) _igMusicVolumeSlider.SetValueWithoutNotify(mv);

        // SetValueWithoutNotify above only moves the SLIDER — it deliberately skips the
        // RegisterValueChangedCallback that actually calls SetVolume()/AudioManager.SetSfxVolume. That
        // meant AudioManager's real playback volume was never synced to the stored setting until the
        // player opened this panel and nudged a slider by hand — the exact "sound doesn't come on until
        // I touch the settings" symptom. Push both values through for real, right here at Init, so
        // playback is correct the moment the HUD boots rather than whenever the panel is next opened.
        SetVolume(GameVolParam, gv);
        SetVolume(MusicVolParam, mv);
    }

    private void ApplyGraphicsPreset(string preset, bool notify = true)
    {
        var mgr = FindAnyObjectByType<GraphicsPresetManager>();
        if (mgr != null)
            mgr.ApplyPreset((GraphicsPresetManager.Preset)System.Enum.Parse(
                typeof(GraphicsPresetManager.Preset), preset), notify);

        HighlightPreset(preset);
        PlayerPrefs.SetString("GraphicsPresetName", preset);
    }

    private void HighlightPreset(string preset)
    {
        _igBtnScreamin?.RemoveFromClassList("gfx-btn--active");
        _igBtnGood?.RemoveFromClassList("gfx-btn--active");
        _igBtnToaster?.RemoveFromClassList("gfx-btn--active");
        switch (preset)
        {
            case "Ultra":   _igBtnScreamin?.AddToClassList("gfx-btn--active"); break;
            case "Good":    _igBtnGood?.AddToClassList("gfx-btn--active");     break;
            case "Toaster": _igBtnToaster?.AddToClassList("gfx-btn--active");  break;
        }
    }

    private void ApplyDifficulty(int level)
    {
        PlayerPrefs.SetInt("Difficulty", level);
        _igBtnClerk?.RemoveFromClassList("gfx-btn--active");
        _igBtnSupervisor?.RemoveFromClassList("gfx-btn--active");
        _igBtnManager?.RemoveFromClassList("gfx-btn--active");
        switch (level)
        {
            case 0: _igBtnClerk?.AddToClassList("gfx-btn--active");      break;
            case 1: _igBtnSupervisor?.AddToClassList("gfx-btn--active"); break;
            case 2: _igBtnManager?.AddToClassList("gfx-btn--active");    break;
        }
    }

    private void BuildResolutionDropdown()
    {
        if (_igResolutionDropdown == null) return;

        var choices = new System.Collections.Generic.List<string>();
        foreach (var r in CommonResolutions)
            choices.Add($"{r.width} x {r.height}");
        _igResolutionDropdown.choices = choices;

        int w = Screen.width, h = Screen.height;
        _igCurrentResIdx = 1;
        for (int i = 0; i < CommonResolutions.Length; i++)
            if (CommonResolutions[i].width == w && CommonResolutions[i].height == h)
                _igCurrentResIdx = i;
        _igResolutionDropdown.SetValueWithoutNotify(choices[_igCurrentResIdx]);

        _igResolutionDropdown.RegisterValueChangedCallback(evt =>
        {
            int idx = _igResolutionDropdown.index;
            if (idx < 0 || idx >= CommonResolutions.Length || idx == _igCurrentResIdx) return;
            _igPendingResIdx = idx;
            if (_igResConfirmOverlay != null)
            {
                _igResConfirmOverlay.style.display = DisplayStyle.Flex;
                _igResConfirmOverlay.pickingMode   = PickingMode.Position;
            }
        });
    }

    private void OnResolutionAccepted()
    {
        if (_igPendingResIdx >= 0 && _igPendingResIdx < CommonResolutions.Length)
        {
            var r = CommonResolutions[_igPendingResIdx];
            Screen.SetResolution(r.width, r.height, Screen.fullScreen);
            _igCurrentResIdx = _igPendingResIdx;
            PlayerPrefs.SetInt("ResolutionIndex", _igCurrentResIdx);
        }
        _igPendingResIdx = -1;
        if (_igResConfirmOverlay != null)
        {
            _igResConfirmOverlay.style.display = DisplayStyle.None;
            _igResConfirmOverlay.pickingMode   = PickingMode.Ignore;
        }
    }

    private void OnResolutionCancelled()
    {
        if (_igResolutionDropdown != null)
            _igResolutionDropdown.SetValueWithoutNotify(_igResolutionDropdown.choices[_igCurrentResIdx]);
        _igPendingResIdx = -1;
        if (_igResConfirmOverlay != null)
        {
            _igResConfirmOverlay.style.display = DisplayStyle.None;
            _igResConfirmOverlay.pickingMode   = PickingMode.Ignore;
        }
    }

    private void SetVolume(string param, float linear)
    {
        if (AudioManager.instance != null)
        {
            if (param == GameVolParam)  AudioManager.instance.SetSfxVolume(linear);
            else                        AudioManager.instance.SetMusicVolume(linear);
        }
        PlayerPrefs.SetFloat(param, linear);
    }
}
