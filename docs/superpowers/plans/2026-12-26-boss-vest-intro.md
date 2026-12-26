# Boss Vest Intro Implementation Plan

**Goal:** First V of a loaded game plays the boss putting on a hi-vis vest, with a camera sweep and a line.
**Spec:** `docs/superpowers/specs/2026-12-26-boss-vest-intro-design.md`
**Architecture:** `JumpInPlayer` owns the camera and body; a new `BossIntro` part of it drives the scene on unscaled time.
`BossIntroRules` holds every number and line (tested). `BossVest` cuts the vest from the boss's skinned mesh.
Executed inline in this session (Mr Savage said "Build it"). No commit unless he asks.

## Tasks
- [ ] 1. `Actors/BossIntroRules.cs` + `Tests` (EditMode): phase at time t, lines with {PlayerName}, camera orbit path ends at azimuth 180 (behind) at the sweep's distance.
- [ ] 2. `Actors/BossVest.cs`: `BossVest.Wear(GameObject boss)` (skinned, follows bones), `BossVest.Held(Transform)` (the vest in the hands).
- [ ] 3. `Actors/JumpInPlayer.Intro.cs`: camera sweep, arm poses (LateUpdate after the Animator), speech bubble, skip, hand-over at 3.5 m third person; played flag reset on scene load.
- [ ] 4. Compile, run EditMode tests, watch in Play with screenshots.

## Review focus
- V again during the scene leaves cleanly (camera, cursor, vest, bubble all gone).
- Paused game: the whole scene still plays.
- A wall behind or in front of the boss: camera never goes through it.
- The V that started the scene must not also skip it.
- Vest missing or mesh unreadable (build): scene still runs, warning logged.
