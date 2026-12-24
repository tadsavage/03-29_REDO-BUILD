# Roof shade, skylights, light shafts: plan

**Goal / spec:** `docs/superpowers/specs/2026-12-24-skylights-roof-light-design.md`. Built in one session on `feat/skylights-roof-shade`, nothing committed unless asked.

**Constraints:** no per-frame scene searches; statics reset on SubsystemRegistration; runtime assets under `Resources/`; the far view on Toaster must be shaded too (shadow distance); measure before and after.

1. **Rules (tested)** `Building/Skylights/SkylightRules.cs`: sizes, prices, `Footprint`, `Hits`. Tests `SkylightRulesTests`.
2. **Shade** `Building/Light/SunShade.cs`: `ShadeMesh` (tested: skylight squares left open, walls with a window keep the opening), one ShadowsOnly renderer rebuilt when the roof version or the skylights change. `DayNightCycle`: sun tilt.
3. **Skylights** service, view, build state, commands, save, Delete / Move hooks; `RoofService.SetHoles`.
4. **Shafts** `Building/Light/LightShafts.cs` + `Resources/Light/LightShaft.shader`: one mesh for all beams, thickness worked out per pixel, dust particles.
5. **Assets** `Editor/SkylightSetup.cs`: models, items 1002-1004, build menu, icons.
6. **Check** tests, Play with pictures, save + load, frame rate, CLAUDE.md.

**Likely to bite:** wall under a skylight's roof removed (sold after 6 s, like cooling units); cooling unit placed on a skylight (refused); old saves without skylights; loading while one is in hand; beams with the roof hidden.
