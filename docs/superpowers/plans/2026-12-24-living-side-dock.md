# Living side dock: plan

**Spec:** `docs/superpowers/specs/2026-12-24-living-side-dock-design.md`. Built in this session, no commits unless Mr Savage asks.

1. `Hud/DockMoodRules.cs` (pure, tested by `DockMoodRulesTests`): `Heat(capital, was)` 0-3, `Smoke(morale, was)` 0-2, `Jackpot(amount)` 0-3,
   `IsPayday(reason)`, `Payday` (adds order money that lands within 1.5 s), `PerfectOrders(list, day)`.
2. `Hud/DockFxLayer.cs`: one element that draws soft discs, coins, tongues, glows as a vertex-coloured mesh.
3. `Hud/DockMood.cs` (reads the game, decides), `DockMood.Show.cs` (particles and scenes). Three layers: behind the widgets, inside the strip under
   the tabs, in front (coins). Made by `BuildMenuUI.BuildSideDock`.
4. `SideDock`: read-only access to the strip, tab and open-widget rectangles, plus `SetHeat(color)`.
5. Sounds: `python Art/Tools/dock_fx.py` -> `Resources/DockMood/`.
6. Settings button. 7. Tests, Play check of every level, frame time with and without.

**Watch for:** a load (money jumps, no coins), no crew (no smoke), dock widgets all closed, 4:3 screens, game paused (still moves).
