# Icon redo: sheets, prompts and file names

Made 2026-12-20 from what is actually in the game (bottom bar, build menu, scene build categories, all VendorData and SkuData assets).

## How to use this

1. Paste the **STYLE BLOCK** first, then one sheet's **PROMPT** under it, into Nano Banana (or Perchance). One sheet per image.
2. Ask for a square image, as big as it allows (2048 x 2048 is ideal).
3. If a sheet comes out wrong (wrong count, icons touching, text appearing), regenerate it; don't fix it by hand.
4. Save each result as `Sheet_01.png`, `Sheet_02.png`, ... into `docs/Icon_Redo/Incoming/` and tell Rachel. She cuts each grid square into the file named in the key, removes the magenta, sizes it and wires it into the game.

Grid squares are read **left to right, top to bottom**: square 1 is top-left, square 5 is the end of the first row, square 6 starts the second row.
All final files go under `Assets/_Project/Resources/UI/Icons/<folder>/` as 256 x 256 transparent PNGs.

## STYLE BLOCK (paste this at the top of every sheet, unchanged)

```
Chunky cartoon game icon sheet for a cosy, slightly silly warehouse management game.
Every icon in the same style: thick dark navy outline (#14213D), bold saturated flat colours,
one soft cel-shaded shadow on the lower right, one small white highlight on the upper left,
slightly exaggerated rounded toy-like proportions, friendly and readable at small size,
viewed from a gentle 3/4 angle, centred in its square and filling about 80% of it.
Background: solid flat pure magenta (#FF00FF) everywhere, no gradient, no texture, no floor shadow,
no frames, boxes or borders around the icons. Do not use magenta or hot pink inside any icon.
Leave clear even gaps between icons; no icon may touch another or the edge of the image.
No words, letters or numbers anywhere unless the prompt asks for them.
Arrange the icons in a strict grid exactly as listed, read left to right, top to bottom.
This sheet is one of a set of 11. If a reference sheet is attached, match it exactly:
same outline thickness, same colour saturation, same shading and highlight, same lighting
direction, same camera angle, same icon size within each square, same magenta background
and the same spacing. The new icons must look like they were drawn by the same artist
on the same day.
```

## Keeping the sheets consistent (read before sheet 02)

The sheets are made separately, so they drift apart unless you hold them together:

1. **Make Sheet 01 first and get it right.** Regenerate until you love it. It becomes the "master" sheet for the whole set.
2. **Attach the master sheet to every later prompt** as a reference image (Nano Banana lets you add an image to the message). The last lines of the style block tell it to match that image. This matters more than anything written in the prompt.
3. **Never change the style block** between sheets, not even one word. If you want a different look, change it and start again from Sheet 01.
4. **Same chat, same settings.** Keep one Nano Banana conversation for the whole set when you can, and the same model and image size every time.
5. **Check each new sheet against the master** side by side before moving on: outline thickness, how bright the colours are, how big the icons sit in their squares. If one sheet is clearly thicker, darker or flatter, regenerate it.
6. **Count the icons** before you save a sheet. A sheet with 24 instead of 25, or icons in a different order, shifts every name after it. Regenerate it; don't fix it by hand.
7. **If one icon is bad but the sheet is good,** keep the sheet and note the square number. Rachel can cut the good ones, and that single icon can be redone later in a small 2 x 2 "patch" sheet with the master attached.

### Patch sheet prompt (for redoing single icons)

```
[STYLE BLOCK]
2 x 2 grid, matching the attached reference sheet exactly. Icons:
1 <description copied from the original sheet>
2 <...>
(leave unused squares empty magenta)
```

---

## Sheet 01: Side rail tabs and bottom bar (5 x 5, 25 icons) -> folder `Hud`

```
5 x 5 grid, 25 icons:
1 a big white shipping box with a green check mark sticker (orders)
2 a yellow hard hat on top of a hammer and wrench crossed (build mode)
3 three cartoon worker heads in hard hats side by side (staff)
4 a clipboard with a rising bar chart (reports)
5 a red toolbox with the lid open (utilities)
6 a green computer terminal with a bug on the screen (developer tools)
7 an eye with a slider control under it (screen display settings)
8 a box with a sparkle star and a plus sign (new item)
9 a clipboard with a checklist and a small forklift (work queue)
10 a truck driving to the right with an arrow pointing right (outbound orders)
11 a truck driving to the left with an arrow pointing into a warehouse door (inbound orders)
12 a wall calendar with a little truck on one day (order scheduler)
13 a product catalogue book open with small boxes on its pages (item listing)
14 a cork notice board with a "help wanted" paper pinned to it (hiring board)
15 a row of three name badges on a lanyard (crew roster)
16 a filing folder with a worker photo clipped to it (employee files)
17 a clock with a small calendar behind it (shifts)
18 a stack of gold coins and a dollar bill (financial report)
19 two gears turning with a small line graph (operations report)
20 a warehouse rack with a fill gauge beside it, half full (warehouse capacity)
21 a wooden pallet with boxes stacked neatly on it and a wrench (pallet builder)
22 a cardboard box with a pencil drawing a design on it (item creator)
23 a cartoon worker in a dressing-room mirror with a clothes hanger (avatar outfit designer)
24 a star-shaped target with a check mark (daily objectives)
25 two paint swatches, one grey concrete, one blue, with a paint roller (warehouse materials)
```

| Square | File name | What it is in the game |
|---|---|---|
| 1 | `tab_orders.png` | Side rail tab ORDERS |
| 2 | `tab_build.png` | Side rail tab BUILD |
| 3 | `tab_staff.png` | Side rail tab STAFF |
| 4 | `tab_reports.png` | Side rail tab REPORTS |
| 5 | `tab_utilities.png` | Side rail tab UTILITIES |
| 6 | `tab_devtools.png` | Side rail tab DEV TOOLS |
| 7 | `tab_uicontrol.png` | Side rail tab UI CONTROL |
| 8 | `bar_new_item.png` | New Item (key 5) |
| 9 | `bar_work_queue.png` | Work Queue (key 7) |
| 10 | `bar_outbound_orders.png` | Outbound Orders (key 8) |
| 11 | `bar_inbound_orders.png` | Inbound Orders / Purchasing (key 9) |
| 12 | `bar_order_scheduler.png` | Order Scheduler (key 0) |
| 13 | `bar_item_listing.png` | Item Listing |
| 14 | `bar_hiring_board.png` | Hiring Board (key 2) |
| 15 | `bar_roster.png` | Roster (key 3) |
| 16 | `bar_employees.png` | Employees / Staff Files (key 4) |
| 17 | `bar_shifts.png` | Shift Manager (key 6) |
| 18 | `bar_report_financial.png` | Financial report |
| 19 | `bar_report_operational.png` | Operational report |
| 20 | `bar_report_capacity.png` | Warehouse Capacity report |
| 21 | `bar_pallet_builder.png` | Pallet Builder |
| 22 | `bar_item_creator.png` | Item Creator |
| 23 | `bar_aod.png` | AOD (avatar outfits) |
| 24 | `bar_objectives.png` | Objectives |
| 25 | `bar_warehouse_material.png` | Warehouse Material |

---

## Sheet 02: Build tools, game speed, menu and dev tools (5 x 5, 22 icons) -> folder `Tools`

Squares 23-25 stay empty magenta.

```
5 x 5 grid, 22 icons, the last three squares empty:
1 a red bulldozer blade knocking over a small block (delete / demolish)
2 a white glove hand holding a small crate with four-way arrows around it (move)
3 a thick curved arrow pointing back to the left (undo)
4 a thick curved arrow pointing forward to the right (redo)
5 a brick wall section with a big green arrow pointing up (raise walls)
6 a brick wall section with a big orange arrow pointing down (lower walls)
7 a flat warehouse roof with a white membrane and grey edge, floating slightly (roof)
8 a blue floppy disk with a down arrow (save)
9 a manila folder with an up arrow coming out (load)
10 a round menu button with three horizontal lines (menu)
11 a big pause symbol, two thick vertical bars (pause)
12 a snail carrying a tiny clock, with the text "1/4" (quarter speed)
13 a turtle with the text "1/2" (half speed)
14 one fat play triangle (normal speed)
15 two fat play triangles (double speed)
16 three fat play triangles (triple speed)
17 a running rabbit with the text "5x" (5x speed)
18 a rocket with flames and the text "8x" (8x speed)
19 a computer terminal showing a green command prompt (dev console)
20 a cog wheel with a small wrench (dev settings)
21 a round glowing red camera eye in a black metal ring (HAL 9000 bot)
22 an old balance scale with a coin on one side and a box on the other (game balance)
```

| Square | File name | What it is in the game |
|---|---|---|
| 1 | `tool_delete.png` | Build bar DELETE |
| 2 | `tool_move.png` | Build bar MOVE |
| 3 | `tool_undo.png` | Build bar UNDO |
| 4 | `tool_redo.png` | Build bar REDO |
| 5 | `tool_raise_walls.png` | Build bar RAISE |
| 6 | `tool_lower_walls.png` | Build bar LOWER |
| 7 | `tool_roof.png` | Build bar ROOF |
| 8 | `top_save.png` | Top bar Save |
| 9 | `top_load.png` | Top bar Load |
| 10 | `top_menu.png` | MENU (ESC) |
| 11 | `speed_pause.png` | Speed: pause |
| 12 | `speed_quarter.png` | Speed: 1/4 |
| 13 | `speed_half.png` | Speed: 1/2 |
| 14 | `speed_1x.png` | Speed: normal |
| 15 | `speed_2x.png` | Speed: 2x |
| 16 | `speed_3x.png` | Speed: 3x |
| 17 | `speed_5x.png` | Speed: 5x |
| 18 | `speed_8x.png` | Speed: 8x |
| 19 | `dev_console.png` | Dev Console (key 1) |
| 20 | `dev_settings.png` | Dev Settings |
| 21 | `dev_hal.png` | HAL 9000 |
| 22 | `dev_balance.png` | Balance |

---

## Sheet 03: Build categories and waypoints (5 x 5, 21 icons) -> folder `BuildCategories` (1-13) and `BuildItems` (14-21)

Squares 22-25 stay empty magenta.

```
5 x 5 grid, 21 icons, the last four squares empty:
1 a potted plant next to a vending machine (decorations)
2 an office desk with a computer and a coffee mug (offices)
3 a yellow and black striped safety barrier (barriers)
4 a square of floor tiles with a painted yellow line (floors)
5 a cardboard box sitting on a wooden pallet (inventory)
6 a small orange forklift (vehicles)
7 a grey concrete block wall section (walls)
8 a tall orange steel warehouse pallet rack (racking)
9 a square of green grass on a slab of dirt (grounds)
10 a square of concrete with a curb and a patch of grass (grounds, version 2)
11 a parking space with white lines and a car (parking)
12 a security guard badge with a padlock (loss prevention)
13 a map pin with footprints leading to it (waypoints)
14 a blue map pin with a hard hat on top (worker waypoint)
15 a gold map pin with a necktie (boss waypoint)
16 a black map pin with a police-style cap (security waypoint)
17 an orange map pin with a forklift silhouette (forklift waypoint)
18 a red map pin with a truck silhouette (truck waypoint)
19 a green map pin with a spray can and a cartoon rat (exterminator waypoint)
20 a purple map pin with a clipboard (inventory control waypoint)
21 a brown map pin with a trucker cap (truck driver waypoint)
```

| Square | File name | What it is in the game |
|---|---|---|
| 1 | `cat_flavor.png` | Category Flavor |
| 2 | `cat_offices.png` | Category Offices |
| 3 | `cat_barriers.png` | Category Barriers |
| 4 | `cat_floors.png` | Category Floors |
| 5 | `cat_inventory.png` | Category Inventory |
| 6 | `cat_vehicles.png` | Category Vehicles |
| 7 | `cat_walls.png` | Category Walls |
| 8 | `cat_racking.png` | Category Racking |
| 9 | `cat_grounds.png` | Category Grounds |
| 10 | `cat_grounds2.png` | Category Grounds 2.0 |
| 11 | `cat_parking.png` | Category Parking |
| 12 | `cat_loss_prevention.png` | Category Loss Prevention |
| 13 | `cat_waypoints.png` | Category Waypoints |
| 14 | `item_900_worker_wp.png` | Worker WP (id 900) |
| 15 | `item_901_boss_wp.png` | Boss WP (901) |
| 16 | `item_902_security_wp.png` | Security WP (902) |
| 17 | `item_903_mhe_wp.png` | MHE WP (903) |
| 18 | `item_904_truck_wp.png` | Truck WP (904) |
| 19 | `item_905_exterminator_wp.png` | Exterminator WP (905) |
| 20 | `item_918_ic_wp.png` | IC WP (918) |
| 21 | `item_913_truckdriver_wp.png` | TruckDriver WP (913) |

---

> **Before sheets 04-08 (build items):** these icons show the actual 3D pieces you place. A drawn cartoon will never quite match the real model (wrong colour of rack, wrong door shape). The alternative is for Rachel to render every build item from its real model inside Unity, all at the same angle and lighting, with a cartoon outline added. That is free, exact and takes one pass. Decide this before generating 04-08: the prompts are here if you want the drawn look anyway.

## Sheet 04: Walls, floors, offices, vehicles (5 x 5, 23 icons) -> folder `BuildItems`

```
5 x 5 grid, 23 icons, the last two squares empty:
1 a T-shaped junction of grey concrete wall
2 a straight section of grey concrete wall
3 a grey wall section with a plain metal people door
4 an L-shaped corner of grey concrete wall
5 a wall section with a corrugated metal roll-up door, closed
6 a wall section with a loading dock door and a black rubber dock seal
7 a wall section with a glass double-door entrance
8 a narrow wall section with a high strip window near the top
9 a wide wall section with a high strip window near the top
10 a narrow wall section with a large window at eye level
11 a wide wall section with a large window at eye level
12 a plus-shaped cross junction of grey concrete wall
13 a square grey concrete floor tile
14 a floor tile with yellow shipping lane lines and a lane number box
15 a floor tile painted with orange forklift lane stripes
16 a floor tile with a green walking-path and footprints
17 a rough dark asphalt yard tile
18 a small break room with a table, chairs and a coffee machine
19 a small office with a desk, a phone and stacks of paper
20 a yellow manual pallet jack with long forks
21 a dock stocker forklift, a stand-up orange forklift with short mast
22 a tall reach truck forklift with a high mast and forks up
23 a charging station with a big lightning bolt and a pallet jack plugged in
```

| Square | File name | Build item (id) |
|---|---|---|
| 1 | `item_066_t_wall.png` | T-Wall (66) |
| 2 | `item_082_wall.png` | Wall (82) |
| 3 | `item_049_man_door.png` | ManDoor (49) |
| 4 | `item_017_corner.png` | Corner (17) |
| 5 | `item_060_rollup_door.png` | Rollup Door (60) |
| 6 | `item_063_shipping_door.png` | ShippingDoor (63) |
| 7 | `item_106_windowed_entrance.png` | Wall Windowed Entrance (106) |
| 8 | `item_102_hi_window_1.png` | Wall with Hi Window 1 cell (102) |
| 9 | `item_103_hi_window_2.png` | Wall with Hi Window 2 cells (103) |
| 10 | `item_104_window_1.png` | Wall with window 1 cell (104) |
| 11 | `item_105_window_2.png` | Wall with window 2 cells (105) |
| 12 | `item_919_cross_wall.png` | Cross-Wall (919) |
| 13 | `item_034_floor_tile.png` | Floor Tile (34) |
| 14 | `item_035_ship_lane.png` | Ship Lane (35) |
| 15 | `item_032_mhe_lane.png` | MHE Lane (32) |
| 16 | `item_033_pedestrian_lane.png` | Pedestrian Lane (33) |
| 17 | `item_200_yard_floor_tile.png` | Yard Floor Tile (200) |
| 18 | `item_941_break_room.png` | Break Room (941) |
| 19 | `item_942_buyers_office.png` | Buyer's Office (942) |
| 20 | `item_050_pallet_jack.png` | PalletJack (50) |
| 21 | `item_028_dockstocker.png` | Dockstocker (28) |
| 22 | `item_061_reach_truck.png` | ReachTruck (61) |
| 23 | `item_920_jack_parking.png` | Pallet Jack Parking (920) |

---

## Sheet 05: Barriers, racking, grounds (5 x 5, 25 icons) -> folder `BuildItems`

```
5 x 5 grid, 25 icons:
1 a long yellow steel safety barrier, three sections
2 a short yellow steel safety barrier, one section
3 a medium yellow steel safety barrier, two sections
4 an orange traffic cone with a white stripe
5 an L-shaped yellow safety barrier corner
6 a low yellow curb barrier, one section
7 a low yellow curb barrier, two sections
8 a yellow barrier in front of a roll-up door
9 a metal staircase with a green exit sign above it
10 a full-height orange pallet rack, short levels, empty
11 a full-height orange pallet rack, tall levels, empty
12 a full-height yellow pallet rack, short levels, empty
13 a full-height yellow pallet rack, tall levels, empty
14 a half-width orange pallet rack, short levels
15 a half-width orange pallet rack, tall levels
16 a half-width yellow pallet rack, short levels
17 a half-width yellow pallet rack, tall levels
18 a raised grey concrete foundation slab
19 a square of short bright green lawn
20 a square of darker thick lawn
21 a square of lawn with a few daisies
22 a square of lawn with a small dirt patch
23 a square flower bed with colourful flowers
24 a square concrete yard pad with oil stains
25 a square concrete yard pad with painted yellow lines
```

| Square | File name | Build item (id) |
|---|---|---|
| 1 | `item_002_barrier_3sq.png` | Barrier 3sq (2) |
| 2 | `item_003_barrier_1sq.png` | Barrier1sq (3) |
| 3 | `item_004_barrier_2sq.png` | Barrier2sq (4) |
| 4 | `item_005_barrier_cone.png` | Barrier Cone (5) |
| 5 | `item_006_barrier_corner.png` | Barrier Corner (6) |
| 6 | `item_007_barrier_low_1sq.png` | Barrier Low 1 sq (7) |
| 7 | `item_008_barrier_low_2sq.png` | Barrier Low 2sq (8) |
| 8 | `item_009_barrier_rollup.png` | Barrier Rollup (9) |
| 9 | `item_065_exit_stairs.png` | Exit Stairs (65) |
| 10 | `item_051_rack_full_orange_48.png` | Full Bay Orange 48" (51) |
| 11 | `item_052_rack_full_orange_80.png` | Full Bay Orange 80" (52) |
| 12 | `item_053_rack_full_yellow_48.png` | Full Bay Yellow 48" (53) |
| 13 | `item_054_rack_full_yellow_80.png` | Full Bay Yellow 80" (54) |
| 14 | `item_055_rack_half_orange_48.png` | Half Bay Orange 48" (55) |
| 15 | `item_056_rack_half_orange_80.png` | Half Bay Orange 80" (56) |
| 16 | `item_057_rack_half_yellow_48.png` | Half Bay Yellow 48" (57) |
| 17 | `item_058_rack_half_yellow_80.png` | Half Bay Yellow 80" (58) |
| 18 | `item_917_foundation.png` | Foundation (917) |
| 19 | `item_040_grass1.png` | Grass1 (40) |
| 20 | `item_041_grass2.png` | Grass2 (41) |
| 21 | `item_042_grass3.png` | Grass3 (42) |
| 22 | `item_043_grass4.png` | Grass4 (43) |
| 23 | `item_038_flowerbed.png` | Ground1 (38) |
| 24 | `item_045_yard_pad_a.png` | Yard Pad A (45) |
| 25 | `item_101_yard_pad_b.png` | Yard Pad B (101) |

---

## Sheet 06: Parking and grounds 2.0 (5 x 5, 21 icons) -> folder `BuildItems`

```
5 x 5 grid, 21 icons, the last four squares empty:
1 three parking spaces in a row with white lines, version A
2 three parking spaces in a row with white lines and wheel stops, version B
3 six parking spaces, two rows back to back
4 one long parking space in a tall lot
5 one parking space with a low curb
6 one parking space with a high curb
7 a small square of plain black asphalt
8 a square of plain asphalt, 2 by 2 tiles
9 a square of plain asphalt, 4 by 4 tiles
10 a big square of plain asphalt, 8 by 8 tiles
11 an asphalt tile with a straight concrete curb along one edge
12 an asphalt tile with a curb wrapping round an outside corner
13 an asphalt tile with a curb on an inside corner
14 an asphalt tile with a curb that ends in a rounded end
15 a parking lot square with a painted arrow
16 a smooth concrete slab
17 a lush green grass square
18 a raised concrete curb piece
19 a blue vending machine full of snacks
20 a red vending machine full of drinks
21 a water cooler with a big blue bottle on top
```

| Square | File name | Build item (id) |
|---|---|---|
| 1 | `item_950_parking_row_a.png` | Parking Row x3 (A) (950) |
| 2 | `item_951_parking_row_b.png` | Parking Row x3 (B) (951) |
| 3 | `item_952_parking_double_row.png` | Parking Double Row x6 (952) |
| 4 | `item_953_parking_bay_tall.png` | Parking Bay x1 (Tall Lot) (953) |
| 5 | `item_954_parking_bay_low.png` | Parking Bay x1 (Low) (954) |
| 6 | `item_955_parking_bay_high.png` | Parking Bay x1 (High) (955) |
| 7 | `item_956_asphalt_1x1.png` | Asphalt (1x1) (956) |
| 8 | `item_957_asphalt_2x2.png` | Asphalt (2x2) (957) |
| 9 | `item_958_asphalt_4x4.png` | Asphalt (4x4) (958) |
| 10 | `item_959_asphalt_8x8.png` | Asphalt (8x8) (959) |
| 11 | `item_960_curb.png` | Curb (960) |
| 12 | `item_961_curb_corner_outside.png` | Curb Corner (outside) (961) |
| 13 | `item_962_curb_corner_inside.png` | Curb Corner (inside) (962) |
| 14 | `item_963_curb_end.png` | Curb End (963) |
| 15 | `item_930_parking_lot.png` | Parking Lot (930) |
| 16 | `item_931_concrete_slab.png` | Concrete Slab (931) |
| 17 | `item_932_grass.png` | Grass (932) |
| 18 | `item_933_curb.png` | Curb, Grounds 2.0 (933) |
| 19 | `item_080_vending_blue.png` | Vending Machine (Blue) (80) |
| 20 | `item_081_vending_red.png` | Vending Machine (Red) (81) |
| 21 | `item_909_water_cooler.png` | Water Cooler (909) |

---

## Sheet 07: Inventory and loss prevention (5 x 5, 21 icons) -> folder `BuildItems`

```
5 x 5 grid, 21 icons, the last four squares empty:
1 an empty blue wooden pallet (CHEP style)
2 a small pile of three cardboard cases
3 a stack of five empty wooden pallets
4 a small regular brown cardboard case
5 a large brown cardboard case
6 a medium brown cardboard case
7 a medium white cardboard case
8 a small dark brown cardboard case
9 a square brown cardboard case
10 a big plain cardboard moving box, flaps closed
11 a long slim cardboard box
12 a small guard shack with a window and a striped gate arm
13 a security side gate with a little booth
14 a white semi truck with a box trailer
15 a red semi truck with a box trailer and a star logo
16 a red brick wall section
17 a short chain-link fence section
18 a medium chain-link fence section
19 a long chain-link fence section
20 a chain-link fence corner
21 a grey concrete jersey barrier
```

| Square | File name | Build item (id) |
|---|---|---|
| 1 | `item_001_a_chep.png` | A Chep (1) |
| 2 | `item_016_cases.png` | Cases (16) |
| 3 | `item_064_stack_plts.png` | StackPlts (64) |
| 4 | `item_021_cs_reg_brn.png` | Cs Reg Brn (21) |
| 5 | `item_018_case_lrg_brn.png` | Case Lrg Brn (18) |
| 6 | `item_019_cs_med_brn.png` | Cs Med Brn (19) |
| 7 | `item_020_cs_med_wht.png` | Cs Med Wht (20) |
| 8 | `item_022_cs_sml_dk_brn.png` | Cs Sml Dk Brn (22) |
| 9 | `item_023_cs_sqr_brn.png` | Cs Sqr Brn (23) |
| 10 | `item_014_cardboard_box.png` | Cardboard Box (14) |
| 11 | `item_015_cardboard_box_alt.png` | Cardboard Box Alt (15) |
| 12 | `item_047_guard_shack.png` | Guard Shack (47) |
| 13 | `item_107_sidelot.png` | Sidelot (107) |
| 14 | `item_068_truck.png` | Truck (68) |
| 15 | `item_069_truck_savagedev.png` | Truck, Savage Dev (69) |
| 16 | `item_013_brick_wall.png` | Brick Wall (13) |
| 17 | `item_024_cyclone_1m.png` | Cyclone Fence 1 mtr (24) |
| 18 | `item_025_cyclone_2m.png` | Cyclone Fence 2 mtr (25) |
| 19 | `item_026_cyclone_3m.png` | Cyclone Fence 3 mtr (26) |
| 20 | `item_027_cyclone_corner.png` | Cyclone Fence Corner (27) |
| 21 | `item_048_jersey_barrier.png` | Jersey Barrier (48) |

---

## Sheet 08: Decorations (Flavor) (5 x 5, 25 icons) -> folder `BuildItems`

```
5 x 5 grid, 25 icons:
1 a caged industrial wall light glowing yellow
2 a round ceiling light glowing yellow
3 a red fire extinguisher
4 a grey metal garbage can with a lid
5 a cheeky grey cartoon rat
6 a tall dark green fir tree
7 a clump of tall water reeds
8 a tuft of regular grass
9 a cluster of tall plant stalks
10 a round green shrub
11 a grey rounded stone
12 a tall thin cypress tree
13 a round leafy tree
14 a boxy trimmed tree
15 a curtain of green ivy vines
16 a big green dumpster with a lid
17 a blue plastic trash can
18 a wooden raised garden bed with vegetables
19 a simple wooden bench
20 a metal and wood bench with armrests
21 a black rolling office chair
22 a grey metal filing cabinet with three drawers
23 a green park bench with curly iron legs
24 an office desk with a monitor and keyboard
25 a framed wall poster with a retro 1950s pin-up style illustration, fully clothed
```

| Square | File name | Build item (id) |
|---|---|---|
| 1 | `item_201_light_wall.png` | Light Wall (201) |
| 2 | `item_915_round_light.png` | Round Light (915) |
| 3 | `item_031_extinguisher.png` | Extinguisher (31) |
| 4 | `item_036_garbage_can.png` | Garbage Can (36) |
| 5 | `item_059_rat.png` | Rat (59) |
| 6 | `item_070_fir_tree.png` | Fir Tree (70) |
| 7 | `item_071_reeds.png` | Reeds (71) |
| 8 | `item_072_grass_regular.png` | Grass Regular (72) |
| 9 | `item_073_stalks.png` | Stalks (73) |
| 10 | `item_074_shrub.png` | Shrub (74) |
| 11 | `item_075_stone.png` | Stone (75) |
| 12 | `item_076_italian_tree.png` | Italian Tree (76) |
| 13 | `item_077_round_tree.png` | Round Tree (77) |
| 14 | `item_078_square_tree.png` | Square Tree (78) |
| 15 | `item_079_vines.png` | Vines (79) |
| 16 | `item_029_dumpster.png` | Dumpster (29) |
| 17 | `item_067_trash_can.png` | Trash Can (67) |
| 18 | `item_037_garden_bed.png` | Garden Bed (37) |
| 19 | `item_098_bench1.png` | Bench1 (98) |
| 20 | `item_099_bench2.png` | Bench2 (99) |
| 21 | `item_906_computer_chair.png` | Computer Chair (906) |
| 22 | `item_907_filing_cabinet.png` | Filing Cabinet (907) |
| 23 | `item_908_park_bench.png` | Park Bench (908) |
| 24 | `item_910_work_station.png` | Work Station (910) |
| 25 | `item_940_betty_pages.png` | Betty Pages (940) |

---

## Sheet 09: Vendor logos (5 x 5, 25 icons) -> folder `Vendors`

For this sheet only, add this line under the style block: `Each icon is a round company badge / emblem, like a sticker logo, with a simple picture inside and no words.`

```
5 x 5 grid, 25 round company emblems, no words:
1 an elegant gold crest with a silver cloche dome (Ambrose Fine Foods, posh and snooty)
2 a navy ship anchor over a tin can (Anchor Point Foods, plain staples)
3 a shady door left ajar with a crate behind it and a wink (Backdoor Bill's Overstock, dodgy)
4 blue mountains with a candy bar sun rising (Blue Ridge Provisions, snacks)
5 a man's shadowy face under a fedora, eyes hidden (The Broker, mysterious)
6 a wide basin full of grain sacks (Bulk Basin Foods, bulk basics)
7 a cargo ship on waves with a teapot on deck (Coastal Cargo Exchange, sauces and teas)
8 a stone cornerstone block with a wheat stalk (Cornerstone Staples, cheap staples)
9 a dock crane lifting a crate with a "sale" tag shape, no letters (Dockside Closeouts)
10 a sun peeking behind a cloud over a trading scale (Fairweather Trading Co., middle of the road)
11 a golden tree full of nuts and dried fruit (Golden Grove Gourmet, pricey)
12 a cosy house with a slightly crooked roof (Halloran Household, cheap but unreliable)
13 a tartan shield with a coffee cup and a maple leaf (Highland Reserve Traders, coffee and syrup)
14 a farmhouse with a sauce jar beside it (Homestead Market Co., condiments)
15 a strong iron gate with a loaf of bread in front (Iron Gate Staples, essentials)
16 a closing-time clock and a stack of pallets with a sale sticker shape (Last Call Liquidators)
17 a compass rose with a neat delivery truck (Meridian Provisions, premium and reliable)
18 a water mill wheel and a family picnic basket (Millbrook Family Foods)
19 a row of pantry shelves with a frying pan (Pantry Row Distributors, breakfast and oil)
20 a river with a teapot and a broom (Riverside Housewares)
21 a dented crate with a handshake over it (Salvage Row Traders)
22 a steady shopping cart with a check mark (Steady Supply Grocers)
23 a snowy mountain peak with a coffee bean (Summit Peak Specialty)
24 a sailing ship with grape vines growing on the sails (Vessel & Vine Imports)
25 an olive branch and a wine barrel (Vintner's Row Imports, olive oil and roast)
```

| Square | File name | Vendor |
|---|---|---|
| 1 | `vendor_ambrose_fine_foods.png` | Ambrose Fine Foods |
| 2 | `vendor_anchor_point_foods.png` | Anchor Point Foods |
| 3 | `vendor_backdoor_bills_overstock.png` | Backdoor Bill's Overstock |
| 4 | `vendor_blue_ridge_provisions.png` | Blue Ridge Provisions |
| 5 | `vendor_the_broker.png` | The Broker |
| 6 | `vendor_bulk_basin_foods.png` | Bulk Basin Foods |
| 7 | `vendor_coastal_cargo_exchange.png` | Coastal Cargo Exchange |
| 8 | `vendor_cornerstone_staples.png` | Cornerstone Staples |
| 9 | `vendor_dockside_closeouts.png` | Dockside Closeouts |
| 10 | `vendor_fairweather_trading.png` | Fairweather Trading Co. |
| 11 | `vendor_golden_grove_gourmet.png` | Golden Grove Gourmet |
| 12 | `vendor_halloran_household.png` | Halloran Household |
| 13 | `vendor_highland_reserve_traders.png` | Highland Reserve Traders |
| 14 | `vendor_homestead_market.png` | Homestead Market Co. |
| 15 | `vendor_iron_gate_staples.png` | Iron Gate Staples |
| 16 | `vendor_last_call_liquidators.png` | Last Call Liquidators |
| 17 | `vendor_meridian_provisions.png` | Meridian Provisions |
| 18 | `vendor_millbrook_family_foods.png` | Millbrook Family Foods |
| 19 | `vendor_pantry_row_distributors.png` | Pantry Row Distributors |
| 20 | `vendor_riverside_housewares.png` | Riverside Housewares |
| 21 | `vendor_salvage_row_traders.png` | Salvage Row Traders |
| 22 | `vendor_steady_supply_grocers.png` | Steady Supply Grocers |
| 23 | `vendor_summit_peak_specialty.png` | Summit Peak Specialty |
| 24 | `vendor_vessel_and_vine.png` | Vessel & Vine Imports |
| 25 | `vendor_vintners_row_imports.png` | Vintner's Row Imports |

---

## Sheets 10 and 11: Products

Each product shows **the product itself** (the jar, bag, can), not a cardboard case, so the player can tell them apart at a glance. No brand names or labels with writing: use colour and shape. Two SKUs share a name (Tea 134958 / 347610, Crackers 102435 / 615873): each pair gets one icon, so 48 icons for 50 products.

Current state, for the record: 2 products have no icon (Popcorn, Canned Corn) and at least 12 show the wrong picture (Olive Oil shows granola bars, Maple Syrup shows a map, Coffee shows cereal, Spaghetti shows juice, Booty Cheese shows water, and so on).

### Sheet 10 (5 x 5, 23 icons) -> folder `Products`

```
5 x 5 grid, 23 grocery product icons, the last two squares empty:
1 a stack of square golden crackers
2 a red hot sauce bottle with a chilli pepper on it
3 a green glass bottle of olive oil with an olive branch
4 two granola bars, one unwrapped
5 a red and white striped bucket of popcorn
6 a small pile of almonds
7 a steaming cup of tea with a tea bag string
8 a small box of raisins with raisins spilling out
9 a jar of applesauce with a red apple beside it
10 a clear blue water bottle
11 a tin can of peaches with a peach half on top
12 a tin can of pineapple rings
13 a bowl of chunky red salsa with a tortilla chip
14 a bag of tortilla chips with triangle chips falling out
15 a pouch of colourful gummy fruit snacks
16 a jar of purple grape jam with a spoon
17 a squeeze bottle of dark brown barbecue sauce
18 a loaf of sliced bread
19 a bottle of creamy salad dressing with a lettuce leaf
20 a carton of soy milk with a soybean pod
21 a half coconut with white coconut milk carton
22 a tin can of tomatoes with a red tomato on top
23 a box of pancake mix with a short stack of pancakes
```

(Squares 24 and 25 empty magenta; 23 products on this sheet.)

| Square | File name | Product (item number) |
|---|---|---|
| 1 | `sku_crackers.png` | Crackers (102435, 615873) |
| 2 | `sku_105672_hot_sauce.png` | Hot Sauce (105672) |
| 3 | `sku_113489_olive_oil.png` | Olive Oil (113489) |
| 4 | `sku_118432_granola_bars.png` | Granola Bars (118432) |
| 5 | `sku_122495_popcorn.png` | Popcorn (122495) |
| 6 | `sku_129481_almonds.png` | Almonds (129481) |
| 7 | `sku_tea.png` | Tea (134958, 347610) |
| 8 | `sku_141256_raisins.png` | Raisins (141256) |
| 9 | `sku_145982_applesauce.png` | Applesauce (145982) |
| 10 | `sku_148972_water.png` | Water (148972) |
| 11 | `sku_152431_canned_peaches.png` | Canned Peaches (152431) |
| 12 | `sku_158942_canned_pineapple.png` | Canned Pineapple (158942) |
| 13 | `sku_164923_salsa.png` | Salsa (164923) |
| 14 | `sku_172495_tortilla_chips.png` | Tortilla Chips (172495) |
| 15 | `sku_178439_fruit_snacks.png` | Fruit Snacks (178439) |
| 16 | `sku_182491_fruit_preserves.png` | Fruit Preserves (182491) |
| 17 | `sku_189432_bbq_sauce.png` | BBQ Sauce (189432) |
| 18 | `sku_193587_bread.png` | Bread (193587) |
| 19 | `sku_194831_salad_dressing.png` | Salad Dressing (194831) |
| 20 | `sku_198432_soy_milk.png` | Soy Milk (198432) |
| 21 | `sku_201495_coconut_milk.png` | Coconut Milk (201495) |
| 22 | `sku_209875_canned_tomato.png` | Canned Tomato (209875) |
| 23 | `sku_215678_pancake_mix.png` | Pancake Mix (215678) |

### Sheet 11 (5 x 5, 25 icons) -> folder `Products`

```
5 x 5 grid, 25 grocery product icons:
1 a bag of wavy potato chips
2 a black pepper grinder with peppercorns
3 a box of breakfast cereal with a bowl of cereal and milk
4 a jar of peanut butter with peanuts beside it
5 a white jar of mayonnaise with a butter knife
6 a paper sack of flour with a puff of flour dust
7 a tall yellow bottle of vegetable oil
8 a tin can of baked beans with beans showing
9 a small dark soy sauce bottle with a red cap
10 a tin can of tuna with a fish on it
11 a glass jug of amber maple syrup with a maple leaf
12 an orange juice carton with an orange slice
13 a bowl of macaroni and cheese
14 a honey jar with a wooden honey dipper and a bee
15 a bag of white sugar with a few sugar cubes
16 a bag of rolled oats with a bowl of oatmeal
17 a salt shaker with salt grains
18 a tin can of sweetcorn with a corn cob
19 a bag of white rice with a few grains
20 a clear bottle of white vinegar
21 a pile of chocolate chip cookies
22 a red ketchup squeeze bottle
23 a bundle of dry spaghetti with a fork twirling some
24 a bag of coffee beans with a steaming coffee mug
25 a big wedge of yellow cheese with holes
```

| Square | File name | Product (item number) |
|---|---|---|
| 1 | `sku_248905_potato_chips.png` | Potato Chips (248905) |
| 2 | `sku_276945_pepper.png` | Pepper (276945) |
| 3 | `sku_304759_cereal.png` | Cereal (304759) |
| 4 | `sku_421698_peanut_butter.png` | Peanut Butter (421698) |
| 5 | `sku_435689_mayonnaise.png` | Mayonnaise (435689) |
| 6 | `sku_482913_flour.png` | Flour (482913) |
| 7 | `sku_517634_vegetable_oil.png` | Vegetable Oil (517634) |
| 8 | `sku_520894_canned_beans.png` | Canned Beans (520894) |
| 9 | `sku_564219_soy_sauce.png` | Soy Sauce (564219) |
| 10 | `sku_638412_tuna.png` | Tuna (638412) |
| 11 | `sku_649320_maple_syrup.png` | Maple Syrup (649320) |
| 12 | `sku_659083_juice.png` | Juice (659083) |
| 13 | `sku_678132_macaroni_cheese.png` | Macaroni Cheese (678132) |
| 14 | `sku_732408_honey.png` | Honey (732408) |
| 15 | `sku_750426_sugar.png` | Sugar (750426) |
| 16 | `sku_792146_oats.png` | Oats (792146) |
| 17 | `sku_801236_salt.png` | Salt (801236) |
| 18 | `sku_856320_canned_corn.png` | Canned Corn (856320) |
| 19 | `sku_864209_rice.png` | Rice (864209) |
| 20 | `sku_897034_white_vinegar.png` | White Vinegar (897034) |
| 21 | `sku_903561_cookies.png` | Cookies (903561) |
| 22 | `sku_912457_ketchup.png` | Ketchup (912457) |
| 23 | `sku_975031_spaghetti.png` | Spaghetti (975031) |
| 24 | `sku_983721_coffee.png` | Coffee (983721) |
| 25 | `sku_999999_booty_cheese.png` | Booty Cheese (999999) |

---

## Totals

| Sheet | Icons |
|---|---|
| 01 Rail tabs and bottom bar | 25 |
| 02 Tools, speed, menu, dev | 22 |
| 03 Build categories and waypoints | 21 |
| 04 Walls, floors, offices, vehicles | 23 |
| 05 Barriers, racking, grounds | 25 |
| 06 Parking, grounds 2.0, vending | 21 |
| 07 Inventory, loss prevention | 21 |
| 08 Decorations | 25 |
| 09 Vendor logos | 25 |
| 10 Products A | 23 |
| 11 Products B | 25 |
| **Total** | **256** |

Not included (say if you want them): the main menu screen, the mouse cursors, the emote bubbles over workers, the employee portraits (those are photographed from the 3D avatars), and the text-only buttons inside windows (OK / Cancel / Hire and similar).
