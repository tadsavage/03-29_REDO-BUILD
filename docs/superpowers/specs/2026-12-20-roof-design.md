# Auto-filling roof — design (2026-12-20, session "Raise the Roof")

## Intent and why

While Mr Savage (Tad) builds walls, a flat roof fills in **by itself** as soon as the walls form a three-sided (or closed)
area. It is the "WOW" moment of building: the roof ripples in panel by panel while the player drags a wall, and drops into
place when the left mouse button comes up. It should feel like a polished indie-game feature and be good clip material
(roadmap step 6, demo/trailer). It is outside the current roadmap step (1, core loop); Tad chose to build it anyway.

## Goals

- A roof appears automatically over any area the walls close on at least three sides. No roof tool, no button to place it.
- **Live while dragging walls**: the roof preview grows as the drag grows; **left mouse up = everything locks in**.
- **Interesting low-poly architecture**, not a flat square (reference image from Tad: white membrane roof with seams, concrete
  parapet with a chunky grey coping cap, and a cut-away layered edge: membrane / yellow insulation / ribbed steel deck / steel beam).
- Uses the **same see-through behaviour and material as the walls** (`WallSeeThrough`, `Resources/Materials/WallFadeGhost`).
- A **ROOF show/hide button next to RAISE / LOWER**. Walls at any height other than fully raised = roof hidden automatically.

## Non-goals (for now)

- Rooftop fixtures (skylights, vent hoods, AC units, pipes): Tad dropped them for this pass; they come later.
- Pitched roofs, multiple storeys, mezzanines, roof cost/maintenance, roof as a placeable item, roof physics or damage.

## Anti-goals (failure even if it "works")

- The roof blocks clicks on pallets, workers, racks or the floor. It must never take a mouse ray.
- The roof darkens the warehouse interior (shadows) or hides what the player is working on.
- Visible flicker / pop at the moment the preview turns into the final roof.
- Frame drops on the slow laptop (Toaster preset) from thousands of roof objects.
- An L-shaped wall (two sides) or a stray wall line gets a roof.

## The fill rule (agreed with Tad)

Grid cells only (`PlacementGrid`, cell 1.325 m). A **wall cell** is any cell holding a placed object of category `"Walls"`
(walls, corners, T/cross walls, window walls, man/rollup/shipping doors — every multi-cell footprint cell counts).
A cell can only get roof if it has a **foundation** (`"Foundation"` / `"Grounds"` category) under it.

1. **Closed areas:** foundation cells that cannot reach the grid edge without crossing a wall cell (4-way flood fill from
   outside) are roof cells. This handles rectangles, L-shaped and any concave closed buildings correctly (no hull filling a notch).
2. **Three-sided areas (the U):** for each connected group of wall cells, find its **free ends** (wall cells with exactly one
   wall neighbour). For a pair of free ends whose wall path between them makes **at least two turns in the same direction**
   (a U, not an L), draw a straight rasterised "virtual wall" between the two tips, then apply rule 1 with the virtual walls
   included. Arms of 10 and 20 cells therefore give a staircase edge that reaches ~15 cells in the middle row (Tad's sketch,
   confirmed). Works the same whichever arm is longer.
3. A virtual wall that would cross a real wall cell or leave the foundation is not used (no roof spills across other walls).
   More than two free ends in a group: pair them nearest-first among pairs that pass the U test. (Builder may refine.)
4. One-cell-wide gaps between arms still fill (Claude's call; an unfilled strip would look like a bug).
5. Wall cells themselves get no membrane: the roof deck runs to the inner face of the wall and the wall becomes the parapet.
   Interior walls inside a roofed area are simply roofed over.
6. Diagonal staircase cells: a cell is roof if its centre is inside the virtual line (Claude's call; builder may use any
   standard rasteriser as long as it matches Tad's sketch).

The rule is a **pure function** `bool[,] walls, bool[,] foundation -> bool[,] roof` with no Unity dependencies, so it is unit
tested in EditMode and is fast enough to re-run every time the drag changes.

## Approaches considered (Tad picked 3)

1. **One generated mesh per roof**, rebuilt on every wall change. Cheapest to draw, handles any shape, but no per-panel
   animation and the see-through hole would need a different technique from the walls.
2. **One prefab-style piece per cell** like walls. Per-panel animation and see-through work exactly like walls, but thousands
   of objects on a big warehouse (scene is already ~13k objects; the slow laptop is GPU/CPU limited).
3. **Hybrid (picked):** individual animated panels while dragging and during the drop; once settled, merged into **chunk
   meshes of about 4 x 4 cells**. Fine enough for a see-through hole over what the player looks at, few objects at rest.
   Cost: most code; preview and merged chunks must look identical (no flicker on swap).

## How it looks (decided)

- **Height:** the roof deck sits below the top of a standard `Wall` (9 m collider, pivot at the cell) so the top of the walls
  stands up as a **parapet** (~0.8-1.0 m above the deck; builder measures the real wall top in Play). Taller pieces (shipping
  doors) just stand higher.
- **Coping:** chunky grey cap (slight overhang both sides, small bevel) generated on top of every wall cell that borders a roof
  cell, split into segments (one per cell, with a small notch/joint) so it reads like the reference, not one long bar.
  Corners get a mitred/overlapping corner piece.
- **Membrane:** white-to-light-grey panels, 2 x 1 cells each (or similar) with thin darker seam lines, a tiny upturn where the
  deck meets a parapet. Low poly, flat colours, simple bevels. No textures needed (vertex colours or 2-3 tiny materials).
- **Exposed edge** (any roof edge with no wall, e.g. the U staircase): the layered section is shown — membrane, yellow
  insulation, ribbed (corrugated) steel deck, a steel I-beam under it running along the edge. Staircase steps show this on both faces.
- **Underside**: plain deck (rarely seen: the roof is ghosted when zoomed in and hidden when walls are lowered).
- All geometry is generated in code (Tad has no models). Materials live under a `Resources/` folder (builds).

## How it behaves (decided)

- **While dragging walls** (`WallBuildState` drag): the fill rule runs on placed walls + the cells of the current drag.
  New roof cells appear as **preview panels** (semi-transparent white, matching the build-ghost feel) rippling inward from
  the walls, staggered by distance from the nearest wall, each with a soft click/tick (rate-limited). Cells that stop
  qualifying as the drag shrinks fade out.
- **On left mouse release** (drag committed): preview panels turn solid and **drop in** from ~1.5 m above with an ease-out and a
  small settle bounce, staggered by the same ripple order, a light dust puff at landing; coping caps rise up onto the walls the
  same way. When the last panel lands (well under 1 s), they are **merged into chunk meshes** and the individual panels are
  destroyed in the same frame (identical geometry and material: no visible change).
- **Single-click wall placement, delete, move, undo/redo, auto corner swaps** (`PlaceCommand`, `DragPlaceCommand`,
  `DeleteCommand`, `MoveCommand`, `WallConnectivityManager.Recompute`) trigger a recompute; new roof cells drop in, removed
  ones lift and fade out (short reverse animation), unchanged chunks are untouched.
- **Load / new game:** roof is **derived from the walls, never saved**. After a save loads (and after `RebuildFromRegistry`),
  the roof is rebuilt instantly with no animation.
- Animations use unscaled time (feedback UI rule) so they play while paused.
- Roof renderers **cast no shadows** and have **no colliders** (no raycast blocking, no NavMesh effect, no carving).
  Coping may cast shadows (small, outside).

## See-through (decided with Tad: option 1, "fade by zoom")

Normal play looks DOWN into the building, so a solid roof would hide the floor. Tad picked:

- **Zoom fade:** zoomed far out (`FreeLookCamera` distance above a threshold) the roof is **solid** — admire the building.
  Zooming in, the **whole roof** (deck + coping) crossfades to the **same `WallFadeGhost` material** the walls use, so the
  building outline stays readable and the floor shows through. Use a band (e.g. fade between two distances) with hysteresis so
  it never flickers at the threshold. Thresholds are tuned in Play with Tad (builder picks starting values).
- **Side view:** when the camera is out over the yard looking in (the existing `WallSeeThrough` gate), roof chunks in the sight
  corridor ghost like the walls do. Bounds test against the corridor (the roof has no colliders).
- Implemented inside `WallSeeThrough` (same script, same material, same swap-and-restore technique), per Tad's request.
  Swapping shared materials per chunk is fine; if a smooth crossfade needs an alpha ramp, the builder may use a
  MaterialPropertyBlock or a short swap — the end states must be exactly "normal material" and "WallFadeGhost".

## Settled by Claude after the builder check (Tad may overrule)

- **ROOF defaults to ON.** Existing saves get a roof on first load (built instantly, no animation).
- **HAL playtest blocks force the roof OFF** at block start (like the forced Toaster graphics), restoring the player's setting
  after; HAL builds walls in seconds and gains nothing from roof recomputes.
- **One flat deck height per connected roof area**, measured from the main warehouse floor (foundation top) to the top of a
  standard `Wall` minus the parapet height. Taller pieces (shipping doors) stick up above it; foundations at other heights
  (dock top, yard) do not change it.

## Show / hide (decided)

- New **ROOF** button beside RAISE / LOWER in the same bottom-bar utility group (`BuildMenuUI`, around the "lower"/"raise"
  util buttons), lit when the roof is shown. State kept in PlayerPrefs.
- Roof is visible only when **ROOF is on AND walls are Full** (`WallVisibilityManager.CurrentMode == Full`). Lowering walls
  (Mid or Lowered) hides roof + coping; raising back to Full shows them again if ROOF is on. A short fade/slide is nice to have;
  an instant hide is acceptable.
- When the roof is hidden, the live preview while dragging is still shown (so building still has its WOW), but the committed
  roof stays hidden. (Claude's call.)

## Fire marshal rule: racks stay 1 m under the ceiling (Tad, 2026-12-20)

Racks (and the cases/pallets on them) are the only things that go up high. They must never clip into the roof.

- **Ceiling height** = the roof deck height (the same number the roof uses). It applies to every rack placement on the
  warehouse floor, **whether or not a roof has filled in there yet** (Claude's call: otherwise a legal rack could be buried
  later when a wall closes the area).
- **Rack top** = top of the rack frame plus the tallest pallet that can sit on its top level (Tad: "the rack, and then the
  cases in the rack"). Racks are stackable pieces (`isStackable`, `objHeight`), so the check is on the stack's top after placing.
- A rack whose top would be **less than 1.0 m below the ceiling** is **invalid**: its preview turns red (the same red as any
  other invalid placement) and clicking does not place it. Drag-placing skips those cells like other invalid cells.
- When the player clicks to place one: a **buzzer** sound and a **small modal**: "Due to Fire Marshal restrictions, rack must
  be at least 1 meter below the height of the ceiling." with an **OK** button and a **"Do not show this message again"** tick
  box (PlayerPrefs). Once ticked: red preview + buzzer only, no modal.
- The check lives in the placement validator (`PlacementValidator`), so build, move and undo/redo all respect it.
- Existing saves with a rack already too tall: left alone (not deleted), a warning is logged. (Claude's call.)

## Constraints

- Unity 6, URP, Forward+; Toaster preset must stay fast (no extra render passes, few draw calls, no shadows from the deck).
- No per-frame `FindObjectsByType` / `FindAnyObjectByType` (use `SceneLookup.Grid`, `PlacedObjectRegistry`).
- Statics survive Play sessions (Domain Reload off): reset in a `SubsystemRegistration` hook.
- Never edit scripts during Play; compile gate = `Library/ScriptAssemblies/GameCore.Simulation.dll` newer than the `.cs`,
  0 `error CS` in `Logs/Editor.log`.
- Runtime-loaded assets under `Resources/`.

## Left to the builder

- File layout (suggested `Assets/_Project/Scripts/Building/Roof/`: `RoofLayout` (pure rule), `RoofMeshBuilder`, `RoofService`
  (MonoBehaviour: recompute, preview, animate, chunks, show/hide), plus the `WallSeeThrough` / `BuildMenuUI` hooks).
- Exact dimensions (parapet height, coping size, panel size, layer thicknesses), colours and timings — tune by screenshot.
- Chunk size (about 4 x 4) and how a chunk is rebuilt when only part of it changes.
- How the drag's pending cells are read from `WallBuildState` (`_dragCells`) for the live preview.
- Sound: reuse an existing soft UI click via `AudioManager` or a procedural tick, rate-limited.

## Verification

- EditMode tests for the fill rule: closed rectangle, closed L-shaped building (notch NOT roofed), U with arms 10 / 20
  (middle row ~15), mirrored U, L-only (no roof), stray line (no roof), one-cell gap, U whose closing line would cross
  another wall, cells without foundation.
- Play checks with screenshots: drag a U then close it, delete a wall (roof lifts away), undo/redo, save + load, ROOF button,
  LOWER/RAISE, see-through hole from outside looking in, clicking a pallet under the roof, Toaster FPS before/after on a full
  warehouse.
