# Employee skills, round 1: levels, skill tree, the show

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** people earn experience by working, level up to 20 with a jackpot show, and the player spends skill points along yellow paths in a skill tree.
**Architecture:** `GrowthRules` (every number) and `SkillBook` (what skills exist, what opens what) are pure and tested. `GrowthService` gives experience and says "level up"; `SkillEffects` is the only place that turns skills into factors, and the existing systems multiply by it. `SkillTreeUI` and `LevelUpShow` only draw.
**Tech Stack:** Unity 6 URP, C#, UI Toolkit in code + USS, NUnit EditMode tests, Python for art.
**Spec:** `../specs/2026-12-25-employee-skills-design.md`. Texts, icons, colours: `docs/Skills_Design/data.js`, look: `docs/Skills_Design/index.html`.

## Global Constraints
- Off in HAL blocks: `GrowthService.Active => EmployeeFeelings.Active`; when off every factor is 1 and no experience is given.
- Never edit scripts while Play runs. After each task: compile, 0 `error CS` in `Logs/Editor.log`, `GameCore.Simulation.dll` newer than the edits, EditMode run through unityMCP `run_tests`. Known red before this work: `RoomLevelTests.WallHeights`.
- **No commits** unless Mr Savage asks (project rule; replaces the commit steps). His tree has many uncommitted changes: never revert a file, back up `Assets/_Saves` before a Play test.
- Text: Work Sans through `ReadableFont`, never bold on top of it. No scene searches per frame. UI motion on unscaled time.
- Paths below are relative to `Assets/_Project/Scripts/`; EMP = `Actors/EmployeeSystem/`.
- Class names are new; run a search for each before creating it.

## Review Focus
1. A save from before this work: levels stay, points appear, nobody gets a show on load. (Task 1, 3)
2. A person fired, sent home or hurt while their show waits or runs: it ends quietly, the camera comes back. (Task 6)
3. Points spent, then the window closed by Esc, Tab, X or a load: closing keeps them, a load throws them away. (Task 5)
4. One big award that jumps two levels: two points, one show. (Task 1)
5. Someone gets a new role id not in the book (truck driver, inventory control): Basics only, no error. (Task 2)

## Files
| File | Does |
|---|---|
| `EMP/Growth/GrowthRules.cs` new | numbers: experience, level curves, prices |
| `EMP/Growth/SkillBook.cs` new | the 33 skills of round 1, trees, paths, spending |
| `EMP/Growth/GrowthService.cs` new | awards, level-ups, migration, retraining |
| `EMP/Growth/SkillEffects.cs` new | skills -> factors, asked by the other systems |
| `EMP/Growth/SkillActions.cs` new | skills that do something: Hype Man, Janitor's Best Friend, Hot Streak, Damage Detective |
| `UI_UX/SkillTreeUI.cs`, `Resources/UI/SkillTree.uss` new | the window |
| `UI_UX/LevelUpShow.cs`, `UI_UX/GlassShards.cs` new | the show |
| `Art/Tools/skill_icons.py`, `Art/Tools/levelup_fx.py` new | icons -> `Resources/Skills/`, sounds -> `Resources/Skills/` |
| `Tests/EditMode/GrowthRulesTests.cs`, `SkillBookTests.cs` new | tests |

---

### Task 1: Rules and the saved data
**Files:** create `GrowthRules.cs`, `GrowthRulesTests.cs`; modify `EMP/EmployeeRecord.cs`.
**Produces:**
```csharp
[Serializable] public class SkillRank { public string id; public int n; }
[Serializable] public class EmployeeGrowth { public bool started; public int xp; public List<SkillRank> skills = new(); public int favorDay; }
// EmployeeRecord: public EmployeeGrowth growth = new();   skillLevel is now 1..20
public static class GrowthRules {
  public const int Top = 20, RetrainCost = 1000;
  public static int Need(int level);                                  // 0 at Top
  public static int Add(EmployeeGrowth g, ref int level, int xp);     // returns levels gained
  public static float Curve(int level, float l1, float l5, float l10, float l20);
  public static float HandPace(int level); public static float Mistakes(int level); public static float Risk(int level); public static float WageShare(int level);
  public static float SkillNumber(int level, int xp);                 // the old 0..100 field
  public static int TaskXp(WorkTaskType t);                           // OrderSelect 3, ChargeMHE 0, everything else 1
  public static float LessonXp(int level);
}
```
- [ ] Tests, failing first:
```csharp
Assert.AreEqual(20, GrowthRules.Need(1)); Assert.AreEqual(70, GrowthRules.Need(6)); Assert.AreEqual(0, GrowthRules.Need(20));
int total = 0; for (int l = 1; l < 5; l++) total += GrowthRules.Need(l); Assert.AreEqual(140, total);
var g = new EmployeeGrowth(); int lv = 1; Assert.AreEqual(2, GrowthRules.Add(g, ref lv, 55)); Assert.AreEqual(3, lv); Assert.AreEqual(5, g.xp);
lv = 20; g.xp = 0; Assert.AreEqual(0, GrowthRules.Add(g, ref lv, 999)); Assert.AreEqual(0, g.xp);
Assert.AreEqual(.85f, GrowthRules.HandPace(1), .001f); Assert.AreEqual(1f, GrowthRules.HandPace(5), .001f); Assert.AreEqual(1.08f, GrowthRules.HandPace(10), .001f); Assert.AreEqual(1.15f, GrowthRules.HandPace(20), .001f);
Assert.AreEqual(1.6f, GrowthRules.Mistakes(1), .001f); Assert.AreEqual(.4f, GrowthRules.Mistakes(20), .001f);
Assert.AreEqual(1.3f, GrowthRules.Risk(1), .001f); Assert.AreEqual(.7f, GrowthRules.Risk(20), .001f);
Assert.AreEqual(1.25f, GrowthRules.WageShare(20), .001f); Assert.AreEqual(10f, GrowthRules.LessonXp(1), .01f); Assert.AreEqual(4f, GrowthRules.LessonXp(20), .01f);
Assert.AreEqual(0f, GrowthRules.SkillNumber(1, 0)); Assert.AreEqual(100f, GrowthRules.SkillNumber(20, 0));
```
- [ ] Implement. `SkillNumber` = `(level - 1 + xp / Need) / 19 * 100`. Levels below 1 count as 1, above 20 as 20.
- [ ] Tests green.

### Task 2: The skill book
**Files:** create `SkillBook.cs`, `SkillBookTests.cs`.
**Consumes:** `EmployeeGrowth`.
**Produces:**
```csharp
public sealed class Skill { public string id, tree, name, icon, text, joke; public int max, index; public bool later; }
public sealed class SkillTree { public string id, name; public Color color; public int columns; public Skill[] skills; }
public static class SkillBook {
  public static IReadOnlyList<SkillTree> All { get; }                 // the five trees
  public static IReadOnlyList<SkillTree> For(EmployeeRole role);      // Basics first, then the job's tree if it has one
  public static Skill Get(string id); public static Skill Above(Skill s);   // null in the first row
  public static int Rank(EmployeeGrowth g, string id); public static int Spent(EmployeeGrowth g); public static int Left(EmployeeGrowth g, int level);
  public static bool IsOpen(EmployeeGrowth g, Skill s);               // no skill above, or the one above is full
  public static string WhyNot(EmployeeGrowth g, int level, Skill s);  // null = may be bought
  public static bool Spend(EmployeeGrowth g, int level, string id); public static void Retrain(EmployeeGrowth g);
  public static string Describe(Skill s, int ranks);                  // "{5}" -> 5 x ranks
}
```
Ids are `tree.name` in snake case without punctuation: `basics.quick_feet`, `sel.pedal_down`, `reach.never_drives_empty`. They are saved: never rename one. Order, ranks, texts and jokes exactly as `T.basics/sel/reach/dock/recv` in `data.js`; Self-Starter has `later = true`.
`WhyNot` texts, checked in this order: "Not available yet.", "Full.", "First fill {name}.", "No points left."
- [ ] Tests, failing first:
```csharp
Assert.AreEqual(5, SkillBook.All.Count); Assert.AreEqual(33, SkillBook.All.Sum(t => t.skills.Length));
foreach (var t in SkillBook.All) Assert.AreEqual(t.id == "basics" ? 18 : 14, t.skills.Sum(s => s.max));
Assert.AreEqual(33, SkillBook.All.SelectMany(t => t.skills).Select(s => s.id).Distinct().Count());
var eye = SkillBook.Get("sel.eagle_eye"); Assert.AreEqual("sel.pedal_down", SkillBook.Above(eye).id);
var g = new EmployeeGrowth(); Assert.AreEqual("First fill Pedal Down.", SkillBook.WhyNot(g, 6, eye));
for (int i = 0; i < 2; i++) Assert.IsTrue(SkillBook.Spend(g, 6, "sel.pedal_down")); Assert.IsFalse(SkillBook.Spend(g, 6, "sel.eagle_eye"));
Assert.IsTrue(SkillBook.Spend(g, 6, "sel.pedal_down")); Assert.IsTrue(SkillBook.Spend(g, 6, "sel.eagle_eye")); Assert.AreEqual(2, SkillBook.Left(g, 6));
Assert.AreEqual("Full.", SkillBook.WhyNot(g, 6, SkillBook.Get("sel.pedal_down")));
Assert.AreEqual("Walks 10% faster.", SkillBook.Describe(SkillBook.Get("basics.quick_feet"), 2));
Assert.AreEqual(1, SkillBook.For(EmployeeRole.TruckDriver).Count);
```
- [ ] Implement; tests green.

### Task 3: Experience, levels, and the level instead of the skill number
**Files:** create `GrowthService.cs`; modify the files below.
**Produces:**
```csharp
public static class GrowthService {
  public static bool Active { get; }
  public static event Action<EmployeeRecord, int> OnLevelUp;          // record, new level
  public static void Award(EmployeeRecord r, float xp);               // keeps fractions per person until the next whole point
  public static void EnsureStarted(EmployeeRecord r);                 // old saves: level kept, xp 0, never raises OnLevelUp
  public static bool Retrain(EmployeeRecord r);                       // $1,000
}
```
- [ ] `Award`: `GrowthRules.Add`, set `r.skill = SkillNumber`, `EmployeeCareer.Note(r, "Reached level N", 1)`, raise `OnLevelUp` once however many levels were gained. Subscribe to `WorkQueueSystem.OnTaskCompleted` like `EmployeeCareer.Hook` (detach first).
- [ ] Awards at the end of finished work only, not when called off: `TrailerOffloadController.OffloadOnePallet` 1; `CleanupService.Clean` before `End` 4; `MaintenanceService` where `Mend()` is called 8 / checkup 4; `CoolingTechs` own tech, job done 10; `GuardController.EndPreCheck(cleared: true)` 3; `BuyerService.AddExperience` 3; `HrService.Meeting.Decide` 6 to `hr`; `SupervisorTalks.Finish` 3 to the boss. Roles without one of these and without queue jobs: 2 per hour worked, from `EmployeeStatSystem.DailyTick` (`workedMinutes / 60 * 2`).
- [ ] `EmployeeStatSystem`: remove the daily +0.5 skill; `AddSkill` goes away. `SupervisorTalks.Taught` awards `LessonXp` x the factors now inside `CoachRules.LessonGain` (which loses its 1.6 and its skill term) or 2 for coaching; its text reads "+6 experience". `SupervisorCoaching` picks the lowest level instead of the lowest skill and stops at level 20.
- [ ] Curves: `CoachRules.SkillPace(float skill)` becomes `GrowthRules.HandPace(int level)` in `WorkPace.Skill` and `MaintenanceRules.BayMinutes(..., int level, ...)` (its caller already passes the level where the 0 to 100 skill belongs, so every mechanic works at rookie speed today: that bug goes with it). `HrRules.MistakeChance`: the level factor becomes `GrowthRules.Mistakes(level)`. `AccidentService.cs:91-92`: times `GrowthRules.Risk(level)`. `MoraleRules.GoingRate`: `Mathf.LerpUnclamped(min, max, WageShare(level))`. `JobTalkUI` / `SurveyUI`: clamp to 20 instead of 5. `GuardStats`, `SupervisorRules.GoodChance`, `TroubleRules.TalkGain` stay as they are (they clamp at 5).
- [ ] `HiringCandidateGenerator`: level 1, `skill` 0, asking wage `Lerp(min, max, 0..0.15) x ambition`; `EmployeeGenerator` level 1. The board's years, pips and VETERAN / ROOKIE / DEAL tags are hidden until round 2 replaces them. Loading a save sets waiting applicants to level 1.
- [ ] Change the tests that pin the old numbers (`CoachRulesTests` SkillPace and LessonGain, `MaintenanceRulesTests` BayMinutes, `MoraleRulesTests` GoingRate) to the values in the spec's table, not to whatever comes out.
- [ ] All tests green. Play on a copy of slot 3: levels unchanged after load, no shows, one finished putaway adds 1, a save + load keeps experience.

### Task 4: What the 32 usable skills do
**Files:** create `SkillEffects.cs`, `SkillActions.cs`; modify as listed.
**Produces:** `static float SkillEffects.Up(EmployeeRecord r, string id, float each)` = `1 + each x rank`; `Down(r, id, each)` = `1 - each x rank`; both 1 when growth is off or `r` is null. `static float CrewPace(EmployeeIdentity e)`: Hype Man and Born Leader, looked up twice a second, not per call.
- [ ] Test `Up` / `Down` with a record holding ranks 0, 1 and 3, and null.

| Skill | Where |
|---|---|
| Quick Feet | `AgentAnimation.cs:53` and the walking part of `EmployeeBodyLanguage.cs:76`; not inside `WorkPace.For` (that is capped at 1.15) |
| Safety Nerd | `AccidentService.cs:91-92` |
| Everybody's Friend | `HrService.Liked` adds 8 per rank, cap 100, never stored |
| Coffee Powered | fatigue at `EmployeeStatSystem.cs:100`; `AccidentRules.CoffeeRelief(cups, extra)`: cups 3 (and 4) also give 8; same limit in `SupervisorCoaching.cs:83` and the text in `AccidentService.cs:132` |
| Janitor's Best Friend | after a finished job, a mess within 8 m that nobody has: `CleanupService` job for them, 2 a shift per rank |
| Hype Man | their truck finished: people within 10 m at that moment, 4% per rank for 30 min |
| Plumber's Buddy | 60% roll in `CleanupService` when nobody is ordered for a clog within 2 min and they are free |
| Born Leader | people within 10 m, 5% |
| Pedal Down, Heavy Foot | `MheTravel` line 423, times the driver's factor; the jack step cap reads `agent.speed`, so it follows |
| Fast Hands | the `WorkPace.Scale` calls in `OrderSelectionTaskDriver*` that handle cases |
| Eagle Eye | `HrService.HourOnTheFloor` mistake chance |
| Strong Back | fatigue, selectors only |
| Wrap Star / Snip Snip | `WrapWalkSpeed` / `CutSeconds` + `CutWalkSpeed` |
| Hot Streak | 3 `OrderSelect` jobs in a row without a mistake notice: 10% hand speed until their next break. Not saved |
| High Rise | `ReachTruckOperator.cs:2951` and `:2748` |
| Slick Willy, Easy on the Machine | wear in `MachineCondition.Tick`, by who is on it |
| Light on the Pedal (both) | drain at `EquipmentBattery.cs:556`, divided by the factor |
| Never Drives Empty | `ReachTruckOperator.TryClaimAndStart`: among jobs of the SAME highest priority the nearest start; priority still rules |
| Dock Whisperer / Pallet Tetris Master | `DriveSpeed`, `TurnSpeed`, `ForkLiftSpeed` in the offload / load controller, not `StackSeatLowerSpeed` |
| Hurry-Up Offense | the same speeds while any booked outbound order is within 60 min of `DeadlineMinute` |
| The Driver Likes Them | `DockScheduleService.cs:2082-2103`: 30 min later once a day (`growth.favorDay` of the loader) |
| Fast Scanner | `ReceivingFillBar.cs:81` |
| Damage Detective | 2% per rank per pallet received: +$150 under a new income line "Vendor Claims" (`FinanceCategory`), one log line |
| Code-Date Hawk | `PalletMasterRecord.KeepsLonger` (saved in `PalletSnapshot`), set on receiving, added to the date at `SpoilageService.cs:96` |
| Clipboard Sprint | walking speed while on a `Receive` job |
| Nose for Rats | `PestService.cs:102` times `Down(best receiver at work, .25)` |
| Golden Stamp | 1% of `ShipmentData.TotalCost` off when any receiver has it: new saved `Discount`; charge at `ShipmentService.cs:268`, and every refund (`:331`, `:559`) gives back only what was paid |

- [ ] Money test: order of $10,000 with the stamp costs $9,900, cancelling gives back $9,900.
- [ ] In Play, with ranks set by command, measure one of each kind against rank 0: walking speed, jack speed, fork speed, receiving time, trailer time, battery. Write the numbers down.
- [ ] Machines: 10 min at 3x with Pedal Down 3 and Heavy Foot 3 on everybody, `[MheTravel]` warnings not above the same run without.

### Task 5: The skill window and the cards
**Files:** create `SkillTreeUI.cs`, `SkillTree.uss`, `skill_icons.py`; modify `HudCatalog.cs`, `HudActionsRuntime.cs`, `EmployeeInfoUI.cs`, `EmployeeRosterUI.cs`, `EmployeeListPanelController.cs`, `EmployeeWorldBanners.cs`.
**Produces:** `SkillTreeUI.Open(EmployeeRecord r)`, `Toggle()`, `Shown`; `VisualElement SkillTreeUI.PointsBar` (the show lands there).
- [ ] `skill_icons.py`: draws the round 1 glyphs of `data.js` with headless Edge on a clear background, cuts them to 128 px white PNGs `Resources/Skills/icon_<name>.png`, plus `bar_skills.png` for the dock. The colour tile is drawn by the window.
- [ ] Window as in the mockup: left the person (portrait, job, level, experience bar, tree tabs, next / previous person), middle the points and the tree, right the skill picked. Own document like `TreatsUI`, registered as an auxiliary panel.
- [ ] **Paths:** one element per skill below the first row, drawn with `generateVisualContent` from the bottom of the icon above to the top of its own icon, with an arrow head; `rgb(255,210,60)` and 8 px wide when open, dashed `rgb(141,120,54)` when closed. When a skill becomes full its line fills from top to bottom in 0.35 s, then the next skill pops (`HudFx.Pop`).
- [ ] Spending works on a copy of the ranks; right click takes a point back (only one spent since opening, and only if nothing below depends on it). `Hide()` writes the copy; a load drops it (window closed without writing).
- [ ] Retrain button: "Start over, $1,000", asks first, gone when no points are spent.
- [ ] Staff > Skills in the dock ("levels and skill points", first person with free points), badge = number of people with free points. Info card, Roster and Staff Files: Skill bar out, level + experience bar + learned skills in, button "Skills". Hover card: SKILL row becomes experience.
- [ ] `HudCatalogTests` updated; tests green. Looked at in Play at 16:9 and 4:3: open, closed and full paths, a person without a job tree, Esc / Tab / X.

### Task 6: The show
**Files:** create `LevelUpShow.cs`, `GlassShards.cs`, `levelup_fx.py`; modify `TopBarSettingsPanel.cs`, `FreeLookCamera.cs` (public `Yaw`, `Pitch`).
**Consumes:** `GrowthService.OnLevelUp`, `SkillTreeUI.Open` / `PointsBar`, `CrewStage`, `ConfettiFx.Play`, `Intercom.Say`, `FreeLookCamera.GlideTo`.
**Produces:** `LevelUpShow.Setting` (Every / Fifth / Card, PlayerPrefs `LevelUp.Show`), `LevelUpShow.Test(EmployeeRecord r)`.
- [ ] `levelup_fx.py` makes `LevelUpMusic` (about 7 s: drum roll, brass hits, casino bells), `PointWhoosh`, `GlassBreak`. The Tug lines are looked up as `Resources/Audio/TugLevelUp1` to `7`; no file = text only.
- [ ] Order: 0 s camera glide, rays, "LEVEL 4!" sign, music, confetti; 0.5 s crew runs over (up to 6 from `CrewStage.Available` + `BreakService.IsBetweenJobs` within 25 m), Celebrate / Happy clips; 1.5 s Tug; 4.5 s point and window slide in; 5.3 s hit, 40 shards fly, glass sound; 6.2 s the point settles in `PointsBar`; 8 s the crew goes back to work, the window stays, the camera returns when it closes.
- [ ] Wait while anything is on the mouse, a window or `UIModalGuard` is up, or an accident window is open. After 60 real seconds, or with another one waiting: alert through `HudAlerts.Keep`, key `level:<guid>`, a click opens the window; it goes when the points are spent.
- [ ] Any click or key ends it at once: window open, crew released, music faded, camera back. The same path runs if the person is gone, hurt, off duty, or a save loads.
- [ ] Settings button "LEVEL-UP SHOW: EVERY LEVEL / EVERY 5TH / CARD ONLY".
- [ ] In Play: on foot, on a jack mid-job, two at once, during placement, skipped at 2 s and at 5.4 s, person fired during it, load during it, all three settings. Frame time with and without.

### Task 7: A whole company of rookies, and the papers
- [ ] New company, 3 days at 3x with a level 1 crew and the points spent as they come. Write down experience per shift and per job: selectors, dock stockers and reach drivers should be within 30% of each other; if not, change `TaskXp`, nothing else.
- [ ] If fewer orders ship than Mr Savage's last block by more than a quarter, tell him with the numbers. Do not soften the rookies without asking.
- [ ] `Shifts_Morale_Traits_Design.md`: rules and numbers. `CLAUDE.md`: a short section with what was seen and NOT seen.
