# HUD phase 3: build mode (short design)

Approved by Mr Savage on 2026-12-21 ("Sounds right, go ahead"). Parent spec: `2026-12-20-hud-redesign-design.md`.

## Intent
Build mode should look and feel like its own mode, and a first-day player should find "a rack" or "a dock door"
without opening every list.

## What it does
- **Tint:** B (or the dock's Build button) fades in a faint blueprint-blue grid over the world (~0.25 s). Leaving build mode
  fades it out. Drawn under every HUD element, so the HUD and world labels stay readable.
- **Catalogue tray:** one wide panel above the dock (the dock's build slot), replacing the category cards and their
  pop-up list:
  1. Tool row: the existing Move / Sell / Undo / Redo / Walls down / Walls up / Roof buttons, smaller, plus the hint
     "Build mode · Esc to leave · Right-click to cancel".
  2. Category chips; the selected one is yellow.
  3. A scrolling grid of item cards (icon, name, price). Cards you cannot afford are greyed out (still clickable: the
     placement rules already refuse what you cannot pay for).
- The tray remembers the last category (PlayerPrefs `BuildCatalog.Last`).
- DOORS board, alerts and log behave as now in build mode.

## Categories (display only: no item data changes)
Racking · Docks & doors · Walls · Floors · Grounds · Parking · Equipment · Pallets & cases · Break room & offices ·
Safety · Decor · Waypoints (dev overlay only).
- Docks & doors = ShippingDoor, Rollup Door, ManDoor, Exit Stairs (out of Walls / Barriers).
- Grounds = Grounds + Grounds 2.0 (its Curb goes to Parking).
- Equipment = Vehicles. Pallets & cases = Inventory (my call: it was not in the approved list, but those items need a home).
- Break room & offices = Offices + vending machines, benches, chairs, filing cabinet, water cooler, work station (out of Flavor).
- Safety = Barriers + Loss Prevention + Extinguisher.
- Decor = everything else from Flavor (trees, plants, lights, bins, ...).
- An item from a category the table does not know goes to Decor, so nothing new is ever lost.

## Approaches
- **A. Grouping table + new tray presenter (chosen):** a pure `BuildCatalog` maps (source category, item name) to a group
  (unit-tested); `BuildCatalogTray` draws the tray from the scene's existing category lists. Scene unchanged.
- B. Re-author the scene's category lists by hand: no code table, but every new item needs a scene edit and the scene
  is not committed from this PC.
- C. Group by `ObjDataSO.category`: simplest, but that field mixes things too (Grass curb is "Barrier", lights are "Flavor").

## Left to the builder
USS values, card size, the grid texture, element names.
