# Plastic wrap on pallets

Approved by Mr Savage 2026-12-24 ("they should do it at the last pick ... 3 to 4 seconds per pallet - just a quick wrap").

- **Why:** pallets should look and move like in a real warehouse: wrapped in reserve, cut open at the pick face, wrapped again before shipping.
- **Stock:** every stock pallet wears clear film from a docked trailer on, in lanes and reserve. Whole pallets picked for a customer keep it.
- **Cut:** at a pick slot (restock, or straight from the dock) the reach truck stops lined up in front of the slot with the pallet on its forks. The driver steps off, walks to the pallet's side, makes one big right-arm sweep up and down, the film falls away, they get back on and set the pallet down.
- **Wrap:** when picking is done, before driving to staging, at the last pick stop: two quick laps round the pallets (about 3 s each), low band on lap one, high band on lap two, film per pallet. Short pallets too. Skipped on a flat battery (film just appears).
- **Look:** clear, light sheen, creases; the case art shows through. The film hugs what is on the pallet and never counts as part of its height.
- **Saves:** stock is worked out from where it stands; picked pallets save a `wrapped` flag. Caught mid-wrap = loads fully wrapped.
- **HAL:** same for its crew.

**Approaches:** (a) film as a child mesh of the pallet: simplest, but stacking and the overlap check measure every mesh under a pallet. (b) a follower outside the pallet, like the rot effect: chosen. (c) film baked into the case textures: no growing, no cutting.

**Where to wrap:** outside the aisle (room, no blocking) or at the last pick. He chose the last pick, quick.

Not in it: no film cost, no film roll or knife model, no wrap for pallets built by hand without cases.
