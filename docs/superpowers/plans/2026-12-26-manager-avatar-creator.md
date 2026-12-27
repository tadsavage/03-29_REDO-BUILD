# General Manager avatar creator: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Players make their own General Manager before the first game, and play as them in Jump In (V).

**Architecture:** A `ManagerProfile` JSON beside the saves is the only record. `AvatarAppearanceController` turns a profile into an avatar
through the existing `ModularAvatarAssembler.Build` with every slot overridden, then recolours atlas cells, shapes the body and
scales the height. The creator scene, the badge portrait and Jump In all use that one path.

**Tech stack:** Unity 6000.6.0f1, URP, UI Toolkit, Input System, NUnit EditMode tests (`Assets/_Project/Tests/EditMode`).

**Spec:** `docs/superpowers/specs/2026-12-26-manager-avatar-creator-design.md`

## Global constraints

- Height 152 to 213 cm. Employee ID `WHSE-XXX`. Title `GENERAL MANAGER`, dept `WAREHOUSE`.
- Panels `#1E293B` / `#263345`, 1 px borders, Work Sans.
- Music uses PlayerPrefs `MusicVolume`; name also goes to PlayerPrefs `PlayerName`.
- NSFW button only in `UNITY_EDITOR || DEVELOPMENT_BUILD`, and it is `DirtyDev.Enabled`.
- Employees must look exactly as before: never change shared meshes, materials, or the assembler's random order.
- Other people's uncommitted files (fires) are in the tree: do not touch or commit them. No commits unless asked.
- A shipped build cannot read meshes without Read/Write: anything read at runtime needs it on.

## Review focus

- Damaged or half-written profile file: treated as no profile, the file is kept aside, nothing throws.
- A saved part that no longer exists, is locked, or is NSFW with the switch off: that slot falls back, the avatar still builds.
- Empty, blank or 60-character name: blank cannot be confirmed; long is cut to 28.
- Typing A, D or F in the name box: the camera does not move.
- Existing saves but no profile: Continue and Load stay visible but disabled, and work again after creation.

## Tasks

### Task 1: profile, unlocks, colours

**Files:** create `Scripts/Actors/Manager/ManagerProfile.cs`, `ManagerProfileStore.cs`, `ManagerPalette.cs`, `AvatarItemData.cs`,
`AvatarUnlockManager.cs`; test `Tests/EditMode/ManagerProfileTests.cs`.

**Produces:**
- `enum ManagerBody { Regular, Skinny, BigBoned }`
- `class ManagerProfile { string name, employeeId, gender; ManagerBody body; float heightCm; int skin, hairColor, browColor; List<Worn> worn; }`,
  `Worn { string key, part; int color }` (color -1 = as authored), `Get(key)`, `Set(key, part, color)`, `Clean()`, `static NewId(Random)`,
  `static HeightText(float cm)` returning `5' 6" / 168 cm`
- `static ManagerProfileStore { bool Exists; ManagerProfile Load(); void Save(ManagerProfile); event Saved; string FolderOverride }`
- `static AvatarUnlockManager { bool IsUnlocked(string itemId); bool UnlockAchievementItem(string itemId); event Unlocked }`

- [x] Tests first: height clamps and text; name trimmed / cut to 28 / blank invalid; save + load round trip; broken file = `Exists` false and
  kept as `.broken`; unlock persists, second unlock returns false.
- [x] Run EditMode tests for the class: they fail, then implement, then pass.

### Task 2: avatar from a profile

**Files:** create `Scripts/Actors/Manager/AvatarAppearanceController.cs`, `ManagerCatalog.cs`, `ManagerRecolor.cs`; test `ManagerCatalogTests.cs`.

**Produces:** `ManagerCatalog.Items(gender, key)` (visible parts, NSFW and locks applied), `ManagerCatalog.Randomize(profile, Random)`,
`static GameObject AvatarAppearanceController.BuildAvatar(ManagerProfile)`, component method `Apply(ManagerProfile)`.

- [x] Tests: randomize 200 times never picks NSFW (switch off), locked, or other-gender parts and stays in the height range; a missing part still builds.
- [x] Recolour = a private copy of the atlas with only the wanted cells repainted, one material per avatar and colour set.

### Task 3: creator scene

**Files:** create `Scripts/UI_UX/AvatarCreator/{AvatarCreatorUI,AvatarCameraController,WarehouseAmbientPatrol}.cs`, `AvatarCreator.uxml/.uss`,
`Editor/AvatarCreatorSceneBuilder.cs`, scene `Assets/_Project/AvatarCreator/AvatarCreator.unity` (added to the build list).

- [x] Builder menu `Tools > Avatar Creator > Build Scene`: pedestal, warehouse, volume (Bokeh depth of field, fog), badge camera, patrol, UI.
- [x] Screen per the spec, horizontal scrollbar visible, confirm window, badge portrait refreshes on each change of look.
- [x] Check in Play: screenshot at 16:9 and 4:3 against the mockup, every control used once with simulated input.

### Task 4: menu and mid-game editing

**Files:** create `Scripts/UI_UX/TitleMenu/MainMenuFlowController.cs`; modify `TitleMenuController.cs`, `TitleMenu.uxml`, `TopBarSettingsPanel.cs`.

- [x] `MainMenuFlowController.IsOpen(string id, bool hasProfile, bool hasSave)` tested for every row; rows Create / Edit Manager Avatar and Tutorial added.
- [x] Mid-game: the stage PREFAB opens far below Main (loading a scene would wipe the services), the game is paused and hidden, then restored exactly (time scale, camera, lights, render settings).

### Task 5: Jump In (V)

**Files:** modify `JumpInPlayer.cs`, `JumpInPlayer.Intro.cs`, `BossVest.cs`; first-day unlock hook on `GameEvents.Time.OnDayChanged`.

- [x] Body from the profile, suited man as fallback; vest scene checked for man and woman, short and tall, with and without a vest in the outfit.

### Task 5b: the crew notices a new look

**Files:** create `Scripts/Actors/Manager/BossLookRules.cs` (what changed, familiarity, lines), `BossLookReactions.cs` (who sees the boss, when);
modify `EmployeeRecord` / `SaveData` (the look each person last saw); test `BossLookRulesTests.cs`.

**Produces:** `[Flags] enum LookChange { None, Hair, Outfit, Body, Gender }`, `static LookChange BossLookRules.Compare(ManagerProfile seen, ManagerProfile now)`,
`static string BossLookRules.Line(LookChange, familiarity, int pick, string bossName)`.

- [x] Tests: no change = `None`; each kind detected; gender wins over the rest; every kind and familiarity has several lines; back to the old look = `None`.
- [x] Old saves: nobody has a stored look, so the current one is stored silently and nobody reacts to it.
- [x] Play: change hair and man / woman mid-game with a crew; each reacts once, spread out; save + load does not repeat; a new hire says nothing.

### Task 6: new art

- [x] Skinny / Big-Boned: one shape rule applied to body and garments alike, seams between parts stay closed.
- [x] Brows, three glasses, horned hard hat as normal AOD parts; helmet locked by its `AvatarItemData`.

### Task 7: finish

- [x] Full EditMode run (only the known `WallHeights` failure allowed), 0 compile errors, notes added to `CLAUDE.md`.
