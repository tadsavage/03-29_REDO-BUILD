# Roof that blocks the sun, skylights, light shafts (approved by Mr Savage 2026-12-24)

**Why:** the inside of a roofed building should look like an inside: shaded, with pretty sunlight only where glass lets it in. Must stay readable and cheap.

- **Shade:** wherever a building has a roof the sun is blocked, also while the roof is hidden or see-through and while the walls are lowered. Everywhere, HAL blocks too (it is only a look).
- **Sun:** tilted 35 degrees from straight overhead, so rays slant in through windows and doors.
- **Skylights** (Build > Walls & roof), snap to the roof, can be moved, sold, undone, redone. Not over a wall, a cooling unit or another skylight, never past the roof.

| Size | Squares | Price |
|---|---|---|
| Small | 1 x 1 | $2,500 |
| Medium | 2 x 2 | $5,000 |
| Large | 4 x 3 (R turns it) | $12,500 |

- A skylight is a real hole in the roof and in its shadow, with a frame and a glass dome.
- **Shafts:** soft warm beams from skylights and from windows the sun reaches, slow shimmer, flecks of dust drifting in them like on the title screen (Mr Savage, same day); fewer on Toaster.
- No running cost. Resale follows the difficulty, like everything else.

## Approaches
1. **Shadow-only copy of roof and walls + one mesh of analytic beams (picked):** real sun patches on everything, one extra draw call each.
2. Sun cookie painted from the roof: also darkens the roof's own top, and own shaders ignore it. Dropped.
3. True volumetric fog: too slow, needs a depth texture on every preset. Dropped.

Anti-goals: a dark, unreadable floor; frame rate loss on Toaster.
