# CLAUDE.md

## 2027-01-02: ROOM SIGNS OVER THE DOORS, DINGY BILLBOARDS - compiled, EditMode 1056/1057 (the jump height one), seen in Play on his quicksave, NOT committed

- Design `docs/superpowers/specs/2027-01-02-door-signs-billboards-design.md`. Free, automatic, never saved. `Gameplay/Signs/SignRules.cs` = which wall, where, which picture (tested); `WallSigns.cs` = hangs them on the wall piece (sizes, heights, brightness at the top).
- Plate over the door of every room, outside. Billboard on the inside of every straight wall LONGER than 30 squares (doors and windows count as wall), on 4 plain wall pieces under a roof, not inside a room, without racks within 3 squares if the wall has such a place. Always the same place for the same walls.
- 12 pictures (safety, theft, bad motivation), none twice before all have hung, themes take turns. A new one = a function in `python Art/Tools/wall_signs.py` + one line in `SignRules.Posters`.
- Anything hung on a door piece is painted rusty by `TugLook.Paint` unless its renderer is named `WallSigns.Part` (that is why the no smoking signs on dock doors look rusty).
- Seen: break room, buyer's office, dingy bathroom, two billboards, walls half down and lowered, a wall piece out and back. NOT seen: HR office, maintenance shop and upstairs signs, the other 10 billboards in the game, Good / Toaster, night, a build, selling a room. Old one-piece offices (items 941-943 in old saves) get no plate.
- **FOUND, not fixed, older:** lower the walls and raise them again and every wall is clean white: `WallVisibilityManager` records the walls' materials before `WarehouseGrime` paints them (175 of 175 in his quicksave) and puts those back.

## 2027-01-01: GTAO + SCREEN SPACE REFLECTIONS (puddles) - seen in Play after a forklift fire, NOT committed

- Ambient occlusion = GTAO on Ultra and Good. SSR = Ultra only (renderer feature + `Ultra_Volume`); cost about 2-3 ms in the Editor.
- **URP 17.7's blurred (rough) SSR picture came out one flat shade here (D3D11); only roughness 0 shows the room.** Puddles sample it sharp: `WH_PUDDLE_MIRROR` in `Wetness.hlsl`, floors only, in `TugOld` and `AntiTileLit` (their DepthNormals must write the same smoothness as ForwardLit).
- The old cavifree outline pass on Ultra and Good is replaced by `Assets/Settings/SquareDarken.shader` (blend only, same multiply-by-itself darkening the mirror shader expects). Saves about 17 ms on Ultra, 2 ms on Good.
- Sprinklers too: foot rings (`FireSprinklerSystem.UpdateFeet`, everybody in `DuckUnder.Everybody` + the boss; crew NOT seen) and water on the lens (`LensRain.cs` + shader; ignores walls and inner ceilings).
- NOT seen: night, outdoors, a build, `Warehouse/Lit` surfaces up close, Good/Toaster after the shader change.

## 2027-01-01: UNITY REBUILDING THE UI MID-PLAY - guard added, tested with a forced rebuild, NOT committed

- Seen once: every UIDocument got a fresh tree (dead buttons, the aisle setup and Dev Tools windows showed, looked like a crash). Trigger UNKNOWN.
- `UI_UX/UIRebuildGuard.cs` hangs the old tree back inside the new one and writes a `[UIRebuildGuard]` warning with what was going on: **if that line shows up in Editor.log / Player.log, read it**. Switching a document off, or giving it another UXML or PanelSettings, is left alone.

## 2026-12-31: COMPANY SIGN TWICE AS SOLID, ALSO ON THE BACK WALL - seen in Play, NOT committed

- `WarehouseFrontSign` with `Back` = the second sign on the opposite wall (`WarehouseGrime` adds both). `FrontSign.shader` needed an explicit `Core.hlsl` include under URP 17.7.
- FIXED same day, the pink after the 6000.7 / URP 17.7 upgrade: `Warehouse/Lit` is a COPY of URP's Lit + LitInput (only additions: the name, the include, `_PresetGlossScale`): **after every URP upgrade copy both again**. `Grime / RackDirt / RoofWater / Wear / FrontSign` now include `Core.hlsl` before `Lighting.hlsl` (needed since 17.7). All 22 project shaders compile, seen in Play on Ultra; Toaster and a build not looked at.

## 2026-12-31: ROOMS MAY STAND APART FROM THE WAREHOUSE - compiled, checked in Play by command, NOT committed

- The foundation already came with a room; the "Must touch the warehouse" rule is gone (his OK). Such a door opens onto the yard and gets a one-person climb link (`DockLedgeSetup.DoorLink`, made in `RoomService.DoorStep`): the wide ledge links do not connect between door jambs.
- Machines cannot climb: a detached maintenance shop is not reachable by them. NOT seen: a real mouse drag, a real employee climbing with the animation, save + load, a detached shop or bathroom.

## 2026-12-30: BOSS FILE, ID BADGES FOR EVERYBODY - compiled, EditMode 1047/1048 (the jump height one), seen in Play, committed (handoff: docs/HANDOFF_2026-12-30.md)

- One badge look for boss and crew: `UI_UX/IdBadge.cs` (off-white plastic, real punched slot, lanyard, sizes and colours at the top). Boss = `BossCard.cs` (V: click yourself; newest 5 titles, Boss File button), crew = `EmployeeInfoUI.cs`. The crew badge no longer resizes; its photo shrinks (`FitHeight`) if somebody has too much text.
- Staff Files > Management = `UI_UX/BossFileView.cs`: Meat = "Manager Stats" (dials, grade, trends; click a card for its chart), Potatoes = "The data that MATTERS!" (safety sign, threat meter, sticky notes, blame pie, titles). Drawings `BossCharts.cs`, all jokes `Gameplay/Boss/BossLines.cs` (a new one = one line), opening = `Enter` (real time, works paused).
- Trends: `BossRecord.days` = one entry a day, 60 kept, written at midnight and whenever the file is read. Reputation and jobs use history the game already had (`BossTrends`).
- Counts live in `BossFile` / `SaveData.bossFile` (zero in old saves); a new title = one line in `BossFileRules.Titles`. Respect, Fear, Grade, Threat are made-up formulas there, nothing uses them yet.
- NOT seen: a real mouse, a real midnight adding a day, a real save + load (text only), the animations in motion, sounds, maximized, 4:3.

## 2026-12-30: FORKLIFT DAMAGE, REPAIR WINDOW, CROWNSON - compiled 0 errors, EditMode 1041/1042 (JumpInMotion jump height expects 1.4-1.8, gets 2.0), partly seen in Play, committed (handoff: docs/HANDOFF_2026-12-30.md)

- V crashes: label on a 25% white rounded box that shakes, pieces fly off (`ForkliftDebris`, own arithmetic, come to rest as `Litter.part` for the porter), forks snap at damage 90 (`MachineCondition.ForksOff`, saved), at 100 blast + smoke to the roof (`ForkliftBlast.cs`) + real fire (`FirePlace.Machine`). Only player crashes explode, not wear.
- Maintenance > PMs and > Repair (`MaintenanceUI.Open(repair)`); faults = words from damage (`MaintenanceRules.Faults`), no gameplay effect yet. Outside repair = Crownson: 24 game h to arrive, 1 h per 10% (`CrownsonKit` = beige suit, badge, belt, chest).
- NOT seen: real keys / driving, a whole Crownson visit (van, two techs), the crew or fire engine at a forklift fire, the porter sweeping a piece, the box shaking in motion, save + load, sounds.

## 2026-12-29: GATE ARM LAMPS WIG-WAG - compiled, test render in the editor, NOT seen in Play, committed

- `Gameplay/GateArmLamps.cs` on `Arm_Lights` (GuardShack prefab, both arms; replaces `EmissionPulse` there, ManDoor still uses it): the two lamps flash turn about (0.6 s, unscaled time), halo like the dock lamps. It splits the mesh at runtime and pushes the back lenses out of the grey rim that hid them. Strength = `Glow` at the top.

## 2026-12-29: UP TO 5 CLIPBOARDS AT ONCE - compiled, ClipboardMotion tests passed, seen on the title menu (messages by command), committed

- NOT seen: in the running game under the top bar, the slide as motion (stills only), a click on one of several, 4:3.
- A second message gets its own clipboard (it used to replace the paper): it wedges into the middle of the row, the others slide apart (`ClipboardMotion.Wedge / Place / Trail`, `SlideSmooth`). A 6th pulls the oldest up. The exact same words again only knock the one that is up.
- `UIToast` = one `Card` per clipboard (`_cards` all, `_row` the hanging ones left to right).

## 2026-12-29: STALL DOORS SHUT THEMSELVES - compiled, timing checked in Play on one spawned stall, committed

- `BathroomStall`: doors start shut; one left open 3 real seconds with no `User` swings shut with a creak (`StallCreak`, from `Art/Tools/bathroom_boss_sounds.py`; that script also rewrites the pee and urinal sounds differently: restore those after running it). Only a SHUT door is solid, as before.
- NOT seen: in V with the boss, the creak by ear, the other two bathroom tiers.

## 2026-12-29: DOCK LAMPS AND MIRROR LIGHTS - compiled 0 errors, seen in Play, committed

- Dock lamps: `DockLightController` sets the whole look (lit = bright + drawn halo `Resources/Dock/LampGlow`, unlit = dark glass). No trailer: inside red, outside green. Docked: inside green, outside red. Leaving: the rollup door shuts, both green 1.2 s, then the truck moves and inside turns red (`TruckController.ClosingUp`, `RollupDoorController.HoldClosed`).
- Every sink mirror has a lamp bar and a soft spot light (`Gameplay/Sanitation/MirrorLamp.cs`, strengths at the top, tuned on the dingy bathroom in V).
- Seen in Play (Tug's building): all lamp states, a real outbound truck docking and pulling away, the dingy mirror on foot. NOT seen: the modern and executive mirrors, Toaster, an inbound truck, a save mid-departure, frame time.

## 2026-12-29: THE MIRRORS REFLECT - compiled, seen in Play (executive bathroom, on foot), NOT committed

- `Gameplay/Sanitation/WallMirror.cs`: `WallMirror.Attach(glass, front)` on any flat upright glass (the sinks do it in `BathroomSink.Start`), `MirrorEyes` renders the 3 nearest in view (Toaster 1). Shader `Resources/Bathrooms/Mirror`. In first person the body is drawn for the mirror only.
- **The cavity pass (Good / Ultra) multiplies the picture by itself**, so a texture camera's picture shown in the world gets it twice (nearly black): the mirror shader takes the root first. Remember this for any other picture-in-the-world.
- NOT seen: dingy and modern in the game, Toaster, frame time, a real mouse, a standalone build. Vehicles' side mirrors are part of their models and do not reflect.

## 2026-12-29: PRODUCE KEEPS 32 TO 41 F - EditMode passed, a frozen pallet and its card seen in Play

- `Core/Inventory/ColdChain.cs` = every number (tested): 36 ideal, 4 game hours outside on one side = lost. Time adds up per pallet (`PalletMasterRecord.WarmHours / ColdHours`, saved), never given back, counted every 10 game min in `SpoilageService.CheckColdChain`. Not on trucks. A spot with no cooled room is 75 F.
- Too warm = the usual green rot. Too cold = blue cases and ice (`RotFx.Freeze`), no smell. Pallet card says why. Only Produce (`ColdChain.Needs`).
- A tint on a pallet must be re-applied: `PalletLoadBatcher` builds a new combined mesh later (that also left burnt pallets untinted).
- Not covered: cases picked onto a selector's pallet; a staged order's pallet turns only once it is no longer order freight. NOT seen: the clock running it for real, the warm case on a produce card, the alert before it is lost.

## 2026-12-29: CLIPBOARD: 7 SECONDS, PLUCKED BY A CLICK, LOOSE SHEETS, RED AND BLACK MARKER - compiled, EditMode 1031/1031, seen in Play, committed

- Every toast hangs 7 s (`UIToast.Stay`); the `duration` argument of `Show` is ignored now. A click drops it off the screen and 3 sheets flutter away (`ClipboardMotion.Pluck / Flutter`, tested). A message that comes while it falls gets a new drop afterwards.
- Red = bold / coloured parts, money, order and PO numbers, numbers, SHOUTED words, trouble words; with none, the last word (`ClipboardInk`, tested). To make something red from a caller: put it in <b>.
- While it hangs it blocks world clicks under it; the click that drops it does not go through.
- Seen in Play (click by command): hanging, falling, sheets. NOT seen: a real mouse, the sheets at full frame rate, 4:3, V, a standalone build.

## 2026-12-29: ZACH, THE BATHROOM ATTENDANT - compiled outside Unity 0 errors, NOT run in Play, committed

- Executive bathroom. He fiddles at his shelf, waves at everybody who comes or goes, and with the boss on foot keeps moving while paused (`BathroomStand`). FIXED: the polyperfect controllers start on a T-pose and only leave it as time passes: play the `Idle` state at once on anybody spawned with them.
- Sounds by Mr Savage (`Audio/peepee.wav`, `sink_running.wav`, `zach_humming.ogg` -> `python Assets/_Project/Audio/Tools/bathroom_recordings.py`): pee loops at full volume while at the urinal or sitting (loud on purpose, he wants it annoying), the tap softer, Zach starts humming 3.7 s into a visit until the boss leaves. Compiled, not heard.
- F near him (V) = 4 fresheners, keys 1-4 or click; the first time also "Do you actually work here?", whose answer leaves one reply only ("Uh, OK. Never mind."), then he carries on. `Gameplay/Sanitation/ScentRules.cs` = names, lines, numbers (tested). Every day one bottle is good and one bad: **never show which anywhere**; only what people say near the boss tells (8 h), +2 / -2 Appreciated once a person (`BossHands.Sniff`). Saved in `SanitationState.scent`.

## 2026-12-29: COMMODITIES (grocery, produce, frozen, meat, luxury) - compiled 0 errors, EditMode 1026/1026, seen in Play, committed

- 45 new items (`CommodityCatalog` = every number; item numbers 40.... produce, 50.... frozen, 60.... meat, 70.... luxury: never change one, saves use it) and 9 vendors (`CommodityItemBuilder.Houses`). **A vendor deals in ONE commodity, an order asks for ONE commodity** (tested).
- Buttons instead of dropdowns: `UI_UX/CommodityBar.cs` = the strip (Purchasing, Vendors, Item Listing, Slotting; choice kept per screen in PlayerPrefs `Commodity.<screen>`; red number = items short) and `Tag` / `Named` for item lines. **A new list of items shows the commodity with one of those two.** Purchasing has no ALL on purpose.
- Customers ask for a commodity only while the building has it or it is on order (`CommodityDemand`, nothing saved); luxury only in small orders, never bulk. HAL blocks, broker, spot deals, test pallets: grocery only (`AllSkus.Grocery()`): **new code that picks random items must use that or `CommodityDemand.ForOrder`.**
- Shelf life in the warm (`CommodityRules.Life`): grocery 3-7 days, produce 3-5, meat 2-4, frozen 2-3, luxury 6-10; a cold room makes it longer as before. Putaway does not choose a cold room by itself: slot the item in one.
- Rebuild: pictures `python Art/Tools/commodity_icons.py [name]`, then `Tools > Commodities > Build Items` (about 40 s). Own picture sheet `Resources/Cases/CaseAtlasFresh`; grocery cases untouched. Open cases = `CaseOpenModel` (box first, then goods), skins `FreshSkinPaint`. `PalletLoadBatcher` leaves out goods with a case on top (blueberry pallet 53,000 -> 7,900 triangles).
- Pallet for packing: 1.0 across x 1.25 along, gap 0.02 (dock), 1.22 and 0.05 (build menu): `CommodityCatalog.Ti` fits both. A gaylord is one case, Ti 1 Hi 1, whole pallet picks only. FIXED: the test pallet tool and an old load path did not set `linkedSku` and packed a made-up case size.
- Right after a rebuild the preview may show the old sheet on new models for a moment: not a fault.
- Seen in Play (empty warehouse, by command): Purchasing, Vendors, Item Listing, Slotting, Work Queue, 16 pallets on the dock, 400 rolled bulk offers (none mixed). Then one real delivery followed from start to finish (10 pallets, LTL truck): gaylords stacked two high in trailer and lane, in a pick slot and a reserve slot, one pulled whole, case picks 3 at a time, mixed pallets, 55 of 55 cases shipped; save + load in memory with the order staged (stock, dates, pallets the same); a gaylord made to expire went to the dumpster by itself and the reserve one replaced it; a thief took a case of carrots. NOT seen: a real mouse, a natural customer order for new goods, the rotten look close up, frame time, 4:3, a HAL block, a standalone build.
- FIXED on that run (any goods): an order could ship before the loader reported its pallets, so 0 pallets were counted and the pallet fee was lost (`OrderService.PalletsThatShipped`, tested). The run's order was fined $580: every dock stocker on that save starts at 09:00, the pickup was 08:00 to 09:00.

## 2026-12-28: GRAPHICS PROFILE UNDER THE FPS - compiled, seen in Play at 16:9 and 4:3, committed

- The FPS box on the top bar shows the profile in small text; a click cycles Good -> Ultra -> Toaster (`GraphicsPresetManager.CycleByPlayer`, also used by the dev card). Locked while a HAL block runs.
- **Rule:** a player's profile choice is saved twice: PlayerPrefs `GraphicsPreset` (int, written by `ApplyPreset`) and `GraphicsPresetName` (read by the HUD at startup). Write both, or the old one comes back.
- NOT seen: a real mouse, a real HAL block, a restart of the game.

## 2026-12-28: SANITATION PORTER, rebuilt on main - compiled 0 errors, EditMode 965/965, one short run in Play, committed

- Built 12-24 on `feat/sanitation-porter`, never merged, so the sanitation worker only had mop and toilet jobs. Rebuilt on `feat/sanitation-porter-on-main`; do NOT merge the old branch (older code, a second skylight system). Handoff with the full to-do list: `docs/HANDOFF_2026-12-24_sanitation_porter.md`.
- Items: Sanitation Jack **1020**, Plastic / Wood / Garbage Dumpster **1021 to 1023** (the old 1005-1008 are taken). Rebuild: `Tools > Sanitation > Build Items` with Main.unity open, then save the scene.
- Littering comes from main's traits now: `TraitEffects.Litter` (Neat Freak x0.3, Slob x2.5, Cuts Corners x2.5 more). HAL blocks: off.
- Seen in Play (Tug's building, jack, can, dumpster, porter and 14 pieces of litter added by command): porter took the jack, swept all 14, emptied into the dumpster.
- NOT seen: litter dropped by the crew by itself, the film job, a full dumpster or its pickup, save + load, second floor (litter code predates it), a real mouse, sounds.

## NEXT SESSION: people systems (approved by Mr Savage 2026-12-22; fatigue fix + risk gauge built)

- **Accidents:** design `docs/superpowers/specs/2026-12-22-accidents-design.md` (approved), plan `docs/superpowers/plans/2026-12-22-accidents.md`. Task 1 is DONE (compiled 0 errors, EditMode 79/79, not watched over a week in Play): `EmployeeStatSystem.NightRest` gives scheduled people 10 fatigue back after a worked day, because +15 a shift and -20 a day off took a normal 5-day week to 100 for good. Now 0-25. Tasks 2 to 6 are built, see the sections below. Left: the 3-day block checks at the end of the plan.
- **Before the accidents if he still wants that order:** skill affecting speed (today only guards use `skillLevel`), and unhappy people warning then quitting (`EmployeeLifecycleService.Resign` has no caller). Both need a short design and his OK first.
- **On hold (his call):** real physics (ragdolls, blood, hitting racks and product, equipment damage, maintenance shop). A month-size project of its own. After the people systems the next big job is the tutorial.
- First ask him for his bug list from the block he meant to play tonight; anything that stops orders from shipping comes first.

## 2026-12-28: TIME CLOCK 3x DEEP, 2.25x WIDE, 1.5x TALL - compiled, seen in Play (drag-out break room), NOT committed

- `TimeClock.Size` / `Wide` / `Tall` set the box; `TimeClock.Scaled` maps every part. `RoomClock.prefab` and its SO (`objHeight` 1.52) hold the baked numbers: change both together. Title menu clock is a separate prop, unchanged. NOT seen: somebody punching in at it, the old fixed break room.
## 2026-12-28: THE TOAST IS A CLIPBOARD - compiled 0 errors, EditMode 994/994, seen in Play, committed

- Drops from the top onto a nail under the top bar, jerks, swings 8 degrees and less each time, still after 2.8 s, is pulled up again. `UI_UX/Toast.cs` (same `UIToast.Show`), motion `ClipboardMotion` (tested), pictures `python Art/Tools/toast_clipboard.py` -> `Resources/Toast/`. A new message while it hangs changes the paper and knocks it. Size = `Big` in `Toast.cs`; it also turns faintly about its upright axis (`ClipboardMotion.Turn`, drawn in perspective by `DrawBoard`).
- Font = `MarkerFont` in `Toast.cs` (Permanent Marker, Google Fonts, Apache 2.0, license in `Fonts/PermanentMarker/`); writing shrinks from 45 to 15 px until it fits. Colour tags are stripped. Its document is a ROOT object now, so it is above every window.
- A strip of masking tape on the clip carries the owner's name in marker (`CompanyBrand.Owner()` = first name of PlayerPrefs `PlayerName`).
- Ballpoint doodles on the bare wood round the paper are part of the picture (the band "FORK bolt LIFT" is made up on purpose: no real band names or logos). Short notes are written uphill (`ClipboardMotion.WritingAngle`).
- `TopHUD/Toast.uss / .uxml` are unused. NOT seen: a real F5, 4:3, with somebody in V, a standalone build.

## 2026-12-28: RUST ON DOORS AND WINDOW WALLS, DIRTY MACHINES, RAINWATER ON THE ROOF - compiled 0 errors, EditMode 971/971, seen in Play, committed

- Every wall and door piece wears the same rust and dirt, inside and out, and cleans up with reputation. What a part gets = `TugLook.PartLook`; dirt along the foot = `WarehouseDirt.Feet(id)` (both tested): a new wall or door item needs its id there. Rust picture `Look/TugWear.png` + `Look/Wear.hlsl`, shared by doors and machines.
- FIXED: Tug's sign showed backwards on the inside. FIXED: a shipping door got a cobweb "window" beside it ("DoorPanel" contains "Pane").
- Machines: dirt and rust from damage 15 on, full at 85, at least half when the PM is late; smoke + glowing ash over the battery from 60 on (`MaintenanceRules.Grime / SmokeRate`, tested). Dirt = `MachineGrime`, drawn with `Graphics.RenderMesh`, never child objects (machine outlines are measured from renderers). Gone after a repair.
- Roof pools: `RoofPools` (where, shape; tested), `WarehouseDirt.Pools`, `Look/RoofWater.shader`. One per about 110 squares, never under accessories, units, skylights or ladders (`RoofDecor.Taken`). They dry up as reputation grows; at most two tyres a roof, gone at 60% clean. Hidden with the roof.
- Same day, his next wish: roof fixtures and floor lines too. Cooling units, skylights, roof ladders, vents and the caps on the roof's edge = `WarehouseDirt.Fixtures.cs` (drawn over their own meshes with `Look/Wear.shader`, `_Fades` 1; strengths `MetalWorn / GlassWorn / CapWorn`). Floor: `TugLook.FloorLook(id)` = which items (lanes 32, 33, 35 dusty with rubbed paint, tiles like the floor, barriers / fences / stairs / charger rusty; tested): a new floor or barrier item needs its id there. Lane names, lamps and pipe labels stay readable; spotless at reputation 300. EditMode 971/971. Seen in Play (test pieces by command): dirty, clean, roof see-through and hidden. About 1 ms a frame in the Editor (one run). NOT seen: a roof ladder, stairs, concrete steps. Left clean: racks (cobwebs only), the second floor deck, lights.
- NOT seen: a machine with only its PM late, a real repair by a mechanic (cleaned by command), pools beside a skylight or cooling unit, frame time, night, a standalone build.

## 2026-12-28: BATHROOMS IN V (doors, toilets, urinals, washing with F), GOSSIP ABOUT THE BOSS'S HANDS, CLOSER TO THE SINKS - compiled 0 errors, EditMode 993/993, seen in Play, NOT committed

- Sinks: "there" in `CrewStage` means within 1.1 m, so people washed from afar. `BathroomService.ArriveAt` walks the last steps onto the spot; the spot is 15 cm nearer (prefabs and `RoomPieceBuilder`). Measured: 24 cm from the basin, facing it. Whoever is not at the sink does not wash.
- V: `Actors/JumpInPlayer.Bathroom.cs` = the line on screen ("F Sit down"), sitting, peeing, washing, knocking on an occupied stall. Shut stall doors are solid (`StallDoors`). Works while paused. The crew does not take a stall or sink the boss is at (`Boss`).
- Urinals: `BathroomUrinal`, made in code when a bathroom is bound: 1 in a dingy one, up to 2 in the others, on free wall squares, never saved, free of charge, old bathrooms too. Only the boss uses them.
- Gossip: `BossHandsRules` (numbers, lines; tested; a new joke = one line), `BossHands` (who sees it, spreading, remarks), saved in `SanitationState.boss`. Lasts 2 game days or until somebody sees the boss wash. Talk only, no morale. Off in HAL blocks.
- CREDITS: title menu > CREDITS (`TitleMenuController.OpenCredits`, a new line = one `AddRow`): his farts (click = a sample), Big Suze "Concept, Game Design Consult", the art and sound makers. Compiled, EditMode 993/993, the page not yet seen on screen.
- FART NOISES BY MR SAVAGE (credit him with exactly these words): his four recordings `Audio/Fart_*.m4a`, cut, slowed and made louder by `Audio/Tools/fart_audio.py` -> `Resources/Bathrooms/Farts/`. The game plays whatever clips are in that folder; `Boss...` = with his voice, never the crew. `SeatNoises` (tested) = order, volume, pauses. The boss: from 0.7 s after sitting down until they get up. The crew: one right before the flush. Do not even out the volume faster than about 0.16 s in that script: it kills the flutter and leaves hiss.
- Sounds: `python Art/Tools/bathroom_boss_sounds.py` -> `Resources/Bathrooms/`. The Synty stall, seat and sink models have Read/Write on now, or the whole stall is one solid box in V.
- Seen in Play: Mr Savage used it himself with real keys (wash, sit, flush, doors; caught twice, 18 people knew within minutes, so `SpreadChance` went from 0.35 to 0.12, not watched since). NOT seen: forgiven after washing, knocking, the remarks on screen, a dingy or modern bathroom, upstairs, save + load of the gossip (tested as text only), 4:3, a standalone build; sounds not heard by ear.

## 2026-12-28: V MODE WALKS, SHIFT RUNS, CONTROLS CARD (H) - compiled 0 errors, EditMode 985/985, seen in Play, committed

- 2026-12-29 (his words, "a 4th as fast"): A / D turn 45 degrees a second, was 180 (`WoWCharacterMovement.turnSpeed`; the component is added at runtime, so the code value counts). Not yet tried in Play.
- Walk 2.5 m/s, left Shift held = 5 m/s (`JumpInMotion.WalkSpeed / RunSpeed`; the two clips in `JumpInPlayer.controller` are set to the same speeds: change both). Numpad / still switches the normal pace. This replaces "Run 7 m/s, no Shift" in the WoW controls section.
- `UI_UX/JumpInHelp.cs` = the card over the head; a new control = one line in `Move` or `Mouse`. Where it goes = `Spot` (tested): over the head, beside it without room, top middle in first person. Key `GameAction.WalkHelp`, open or not = PlayerPrefs `JumpIn.Help` (open the first time). Under the HUD, never takes the mouse.
- Seen with simulated keys: both speeds, H open and closed, five views, under a rack, leaving V. NOT seen: a real keyboard and mouse, the card beside the head, 4:3, with a window open, in the bathroom.

## 2026-12-28: EVERYBODY DUCKS UNDER LOW THINGS (crew, guards, visitors, the boss on foot) - compiled 0 errors, EditMode 975/975, seen in Play, committed

- Less than 6 inches over the head or hat = back bent, knees soft, hips back (his three pictures). Starts 0.3 real s ahead; not when a wall or pallet blocks the way. Under anything built, not only racks (rolling doors, stairs), never under machines, goods or lowered walls.
- `Actors/DuckPose.cs` = height (read from the drawn body, hat included, again when the clothes change) and the pose, shared. `DuckUnder` = everybody else, `JumpInPlayer.Duck.cs` = the boss. Numbers `JumpInMotion.Duck*` (tested). `LowThings` = solid copies of what stands near people, in a physics scene of its own.
- **A new kind of person: call `DuckUnder.Attach(animator)` with the Animator of the body that is DRAWN.** The crew gets it in `EmployeeSpawner`, plumber, mechanic and cooling tech through `CleanupService.Extra`.
- Nobody's route changed: staff paths go round racks, so it shows where they cut through (it did by itself: a supervisor under racks and under a rolling door, a guard leaning in).
- The boss's collider ducks along (`WalkerHeight`): at 1.8 m it stopped dead at the first beam (1.83 m). Our avatars have NO mapped `Chest` bone (`GetBoneTransform` gives null): take the neck's parent.
- Seen (some led under a freezer rack by command, at 1x, 5x and paused): modular workers, fixed models, cold gear, a visiting mechanic; heads at most 1.62 m under the 1.82 m beam in the measured second run (first run up to 1.79, still under it). The boss both ways 1.54 m. Paused = the pose holds still. Median frame with 32 people 29.2 ms with, 30.2 without.
- V camera (his report: under a rack it popped into first person): something low overhead now makes the camera duck too (`WoWMoveRules.ClearPitch`, tested; `PivotDrop`), it flattens until the way back is clear; a wall behind still pushes it in. Seen through the camera, both ways, zoom 3.5 / 8 / 12 m: never first person (before: about 35 frames a pass). NOT seen: a real mouse turning it under there, a dock door, man doors, a low room.
- Known: icicles hang lower than the beam and still touch a cap. NOT seen: paramedics, firemen, exterminator, vending man, plumber, Betty (same code, not watched), second floor, real keys, jumping under a beam, the suited boss, a standalone build.
- Testing: a save without a guard shack refuses V; `FindFirstObjectByType` does not find objects with `HideFlags.DontSave`.

## 2026-12-27: LEVELS SLOWER WITH CATCH-UP, FEWER SUNGLASSES - compiled 0 errors, EditMode 942/942, leveling NOT seen in Play, committed

- His aim: everybody reaches level 2 within a three day demo, later levels take longer. Cost 70, 120, 150, 180, then +30. Everybody gets 3 per full hour on the clock (12 h a day at most), work adds up to 12 a day, below the crew average x1.5 (`GrowthRules`, `GrowthService`, tested).
- Assumes the demo is played at 3x (an hour = about 2.5 game days). The wheel (level 5) is out of the demo. Quests: `FUTURE_IDEAS.md`, not to be built yet.
- Sunglasses: about 8% of the floor crew (`ModularAvatarAssembler.GlassesChance`), was 30%.

## 2026-12-27: FEET STAY PLANTED WHEN PEOPLE STAND - compiled 0 errors, EditMode 940/940, measured in Play, committed

- Cause: standing clips had "bake sideways movement into the pose" OFF and avatars apply no root motion, so the hips' sway was thrown away and the feet slid instead. ON now for `Idle.anim`, `ReceivingBasic.anim` and 17 mood clips (list `KeepSway` in `MoodClipLibraryBuilder`, so a rebuild keeps it).
- Idle: feet 6.1 cm -> 2.3 / 2.8 cm, hips 0.7 -> 5.9 cm. Seen in Play by numbers (feet 2.1 / 2.4, hips 4.8). Watched by Mr Savage 2026-12-27: looks good.
- Never turn it on for a clip that travels, turns, sits or lies down (walks, falls, Running, `DS_Drive`: tried, feet 41 cm). A new standing mood clip: measure first, then add its name to `KeepSway`.
- Left: dock stocker drivers' feet move about 10 cm in `DS_Drive` (the clip itself).

## 2026-12-27: ONLY GOOD WORK EARNS REPUTATION - compiled 0 errors, EditMode 940/940, checked in Play by command, committed

- His rule: money must not buy reputation. `ReputationService.FromPartnership` (tested): a supplier's level going UP adds nothing, going DOWN still costs half. Buying still raises that supplier's own level (+1 per $1,000). The text on ordering says "+N PARTNERSHIP" now.
- Checked: $30,000 bought = supplier +30, reputation 0; supplier -20 = reputation -10; a complete order on time +5.
- His call: supplier drivers count a little. A door on time +1, a fast unload +1 (`ReputationService.DriverGain`, tested; `TruckController.EarnDriverReputation`), nothing once the driver has waited 2 h (first penalty). Seen in Play with real trucks in Tug's building.
- Reputation in blocks and saves from before this is not comparable. Not done: the new playtest in a NEW company that shows how slow the climb is now.
- Text that is still wrong: going up a rung says "New suppliers will take your call", but suppliers are not locked by reputation.
- The tutorial is ON HOLD (his words). Draft: `docs/superpowers/specs/2026-12-27-tutorial-design.md`, not approved, not committed.

## 2026-12-27: TUG'S WAREHOUSE, steps 2 and 3: RUSTY LOOK, PITCHED ROOF, FURGY - compiled 0 errors, EditMode 932/932, seen in Play, committed (branch `feat/tug-warehouse-look`)

- `TugLook`: the pieces that came with the building carry "tug" in `PlacedObject.customData` (saved), one shader `TugOld` paints them by their place; whatever the player buys stays clean. Walls the game swaps (T, office window) inherit it. `TugRoof` = the pitched roof over the flat one, comes off when an outside wall changes or something stands on the roof. `TugYard` = junk + Furgy. All pictures: `Art/Tools/tug_look.py`; models `tug_junk.py`, `furgy.py`; barks `furgy_bark.py`.
- Furgy (`TugDog`, numbers `TugDogRules`, tested) has no collider and no agent: nobody waits for a dog. Sleeps on the island behind the guard shack (9 pm to 6 am and naps), barks at trucks at most every 20 real s, jumps SIDEWAYS out of the way of anything that rolls (100 truck runs straight at him at 10 m/s, in curves and backing: 0 hits, closest 1.4 m; never across to the other side of a truck, else he sits tight), greets the boss in V.
- **Way in (EditMode 933/933, seen in Play by simulated clicks, committed):** title menu > TUTORIAL > ENTER TUG'S WAREHOUSE. The menu sets `TugWarehouse.EnterNext` (never saved), `GameContext.Start` asks `TakeEntry()` once and loads the building; opening view = `TugWarehouse.Load`. No HAL challenge there (`AutoObserveSuppressed`), so slot 7 is not written; it starts again after that game is saved and loaded. The lessons will hang on this same button.
- The starting save `TugWarehouse.json` is stored WITH the look. After changing the plan: build and store it again (step 1 below).
- Same door test as before, whole day at 5x: done 11:57 (11:58 and 12:00 without the look), 4 deliveries + 4 pickups, no fines, no truck touched the junk. Median frame 28.7 ms in the Editor.
- Gotchas: Blender's FBX exporter turns parts nested three deep (`bake_space_transform`): export them one level up and hang them on in code. A piece's object name differs between built and loaded ("Office Wall" / "OfficeWall(Clone)"): never recognise it by name. `Furgy.fbx` and `TugJunk.fbx` have Read/Write on; neither is in the walkable floor.
- NOT seen: a truck in the side lot, a natural day with shifts and breaks, the crew parking, a whole day of trucks since the last dodge rules (only the runs below), a standalone build, the barks by ear.

## 2026-12-27: UNCLE TUG'S WAREHOUSE, step 1 "it works" - compiled 0 errors, EditMode 922/923 (the old `WallHeights`), seen in Play, committed

- The one-door building the campaign starts in. Design `docs/superpowers/specs/2026-12-27-tug-warehouse-design.md` (approved). Step 2 = rust, stains, sign, pitched roof, weeds; step 3 = Furgy the corgi. Each only after he has looked at the one before.
- Code `Scripts/Gameplay/Campaign/`: `TugWarehousePlan` (numbers only, tested), `TugWarehouse` (`Load()`, `StartCash` 60000 = a first guess). The starting save `Resources/Campaign/TugWarehouse.json` is GENERATED: change the plan, start a new company in Play, `Tools > Campaign > Build Tug's Warehouse`, then `Store As Tug's Starting Save`. Nothing in the game loads it yet.
- 15 x 29 squares inside: one door, 5 lanes, 2 aisles (72 rack spaces, up on the left, back on the right), office, break room, dingy bathroom (his wife's wish), asphalt from the gate to the door and six parking bays (his wish).
- Door test, two whole days without breaks or shifts (crew: 2 pickers, 1 reach truck, 1 dock stocker, 1 receiver; 4 deliveries of 8 + 4 pickups of 6 or 7 pallets): done at 12:00 and 11:58, everything complete, no fines, no truck waiting, pickers idle about half the time. Run BEFORE the asphalt went down. After it: five cars in through the gate, parked, out again.
- **Layout rule:** the stack of empty pallets needs open floor on all sides. Beside the chargers, or two stacks side by side, the pallet jacks block each other.
- FIXED: with the walls lowered the upper levels of racks beside a wall vanished and left their labels in the air (`WallVisibilityManager.HideFloatingObjectsAbove` skips racks now).
- Testing gotchas: a JSON stored during Play is only picked up by `Resources.Load` after Play ends (read the file itself). Moving the calendar forward rots stock that is already there and can unlock avatar items in `_Saves/avatar_unlocks.json`: set the date first, put the file back.
- NOT seen: a day with trucks on the new asphalt, a truck in the side lot, a natural day with shifts and breaks, the crew walking in from their parked cars, second floor, a standalone build. Known: the receiver, hanging out near the break room, gave up a walk 4 times in run 1 (10 s without progress), no delay for the trucks.

## 2026-12-27: IDLE PEOPLE HANG OUT, NO MORE WAVING - compiled 0 errors, EditMode 912/913 (the old `WallHeights`), seen in Play, committed

- Design `docs/superpowers/specs/2026-12-27-idle-hangouts-design.md`. Floor crew ON FOOT without a job for 3 game min: break room, smoke outside, chat, bathroom (one at a time), else a wall. Drivers on a machine stay on it. Off in HAL blocks, not saved, no effect on rest, morale, fires or snacks.
- `Actors/EmployeeSystem/`: `HangoutRules` (numbers, tested), `HangoutService` (who, where), `HangoutLines` (jokes; a new one = one line), `BreakActivity.HangIn / HangSmoke / Hanging`. The "!!" alarm is now only for somebody stuck on the way.
- **RULE: hanging out never makes anybody unavailable. New code that takes a person calls `HangoutService.StopFor(e)` first**, before it tells them where to walk.
- Not in lanes, on the dock apron, in aisles, at chargers, on asphalt or within 3 m of a door. `YardRoadService.IsDrivable` also says yes to the warehouse floor: use `HangoutService.OnRoad`'s test for "is this road".
- Between the parked cars only when the lot is within 60 m on foot, else outside along the building.
- Stuck walks per 50 s at 5x on his quicksave, with 1, 0, 7, 1 and without 5, 2: same order. The big ones are people squeezing between parked machines and walls at the dock (old, not fixed). After the door rule (42 s runs): 1 and 4, two of them one hanging person at (12.5, 36), and one "!!" for a moment.
- NOT seen: standing between parked cars, a natural day with shifts on, a save in the middle of it, second floor. Later: chess at the table, supervisors finding people in the bathroom.

## 2026-12-27: DOOR TIMES, DELIVERIES AT THE BOOKED DOOR, TUG'S VOICE, ROOF OPENS - compiled 0 errors, EditMode 905/906 (the old `WallHeights`), seen in Play, committed

- Design `docs/superpowers/specs/2026-12-27-dock-booking-time-design.md`. Numbers = `DockTimes` (tested): slot = 30 min swap + 7 a pallet, driver 45 min early. When the player counts as late = the old 19 a pallet (`DockScheduleService.PromisedEndMinute`), so nobody is fined sooner. Bookings in old saves keep their length. HAL scores before / after (block 48 and earlier) are not comparable.
- FIXED: a delivery took ANY free door at random and left 2 h or more early. Now `DoorPick` (tested) / `TruckYardManager.DoorForDelivery`: its booked door; another one only if nobody needs it meanwhile; after an hour past its slot anything free. `ShipmentService.DispatchDue` looks every 5 game min.
- Door test (4 deliveries of 8 + 4 pickups of 7 pallets, crew 2 pickers, 1 reach truck, 1 dock stocker, 1 receiver; two runs each): one door done at 12:01 / 12:01 with no truck waiting, two doors 08:50 / 08:32, no fines. One door = 90 min a truck, so about 16 a day at most. With two doors the PICKERS are the limit, not the dock.
- Tug's level-up lines 1 to 7 = `Resources/Audio/TugLevelUp1..7`, words in `LevelUpShow.Tug`. "Always on" roof opens for the show (`RoofService.OpenForShow / Shown`; the button and its setting stay); before, that setting kept the show from ever playing.
- FIXED: Shift Manager > COVERAGE crashed (10 jobs, 9 colours). Job and colour are one list now (`ShiftManagerPanel.Jobs`).
- Testing gotcha: after an EditMode run wait until Main.unity is open again before entering Play, or Play starts in an empty scene.
- NOT seen: a delivery that has to wait for its door, the hour of patience running out, a HAL block since, a real one-door building, two of the seven clips are the only ones seen in the show.

## 2026-12-27: SUPERVISOR'S END-OF-SHIFT CALL, CLOSED FOR THE NIGHT - compiled 0 errors, EditMode 889/890 (the old `WallHeights`), seen in Play, committed

- His rule: an hour before the last people who can load (or pick, if picking is left) go home, a SUPERVISOR on shift comes with "we're not done yet": overtime 2 / 4 / 6 h or send them home. Pauses the game. No supervisor = nobody says a word, the trucks leave, then "Closed for the night ... Way to go, dummy."
- **RULE for anything a supervisor brings to the player: it says "Supervisor NAME"** (`ShiftCallService.Title`). He wants to see what a supervisor is worth; Staff Files > Leadership counts warnings and orders saved.
- Code `Actors/EmployeeSystem/`: `ShiftCallRules` (numbers, tested), `ShiftCallService` (who, which trailers, credit), `UI_UX/ShiftCallUI`; `SaveData.shiftCall`. Off in HAL blocks.
- Closed = no dock stocker scheduled for the last hour and the next two. Then `DockScheduleService.DriverPatience` is 0 instead of 8 h: outbound drivers leave at their deadline. A next crew that is in time for a trailer = no call. Deliveries keep their own 8 h.
- In this call whoever refuses overtime still works to the end of the shift (the Actions menu version sends them home).
- Gotcha: `DockScheduleService.IsComplete` says yes as soon as an outbound order is LOADING; do not use it for "is it loaded".
- Seen in Play (test save, crew hours set by command): the call, 2 h overtime, both trailers shipped and credited; no supervisor: one truck left empty, one with 7 pallets, the window. NOT seen: "Send them home", nobody willing to stay, the call a full hour ahead, a delivery in the list, the line in Staff Files, a load between call and closing, a real mouse, a natural day.

## 2026-12-27: SKILLS WINDOW: SUBMIT / BANK 'EM - compiled 0 errors, EditMode 890/891 (the old `WallHeights`), seen in Play, NOT committed

- Points placed in Staff > Skills are kept only with SUBMIT (slam, chosen skills gold, thud, closes after about 1 s). BANK 'EM, the X and every other way of closing give them back, for everybody looked at since it opened (`SkillTreeUI._before`, `SkillBook.Copy / Restore`, tested).
- Slam sound = `Placement/ThudHeavy1` + `ThudMetal1`. Known: a save made while the window is open holds the points placed so far.
- NOT seen: a real mouse, 4:3, SUBMIT during the level-up show; the sound was not heard by ear.

## 2026-12-27: FREIGHT LEFT BEHIND (starved loading jobs, loaded jack at shift end) - FIXED, compiled 0 errors, EditMode 884/885 (the old `WallHeights`), seen in Play, committed

- OG2287: not blocked at the end, STARVED. Load jobs were sorted by lane letter across all trailers; another trailer's jobs in 1B to 2C were filed again and again and always came before 2D / 2E. Now `LoadJobOrder` (tested): the trailer with the earliest deadline first, then door and lane. A lane whose pass left pallets behind waits 10 game min (`_lanePutOffUntil`).
- OG2311: 45 game min after a shift ends people were taken off their machine, freight or not. With freight they now have 120 (`ShiftDutyService.FinishesJob`, tested). A picker over 45 min stops picking, breaks off the drive to the next bay (`StopBayLeg`), stages what is aboard, parks, goes home; the rest is filed as another trip.
- Seen in Play (quicksave; shift end and a second trailer made by hand): 2D (due first) loaded before 1B, both trailers shipped; a picker 46 min over in the middle of a drive delivered, parked outside the lanes and left. NOT seen: a natural shift end, a reach truck or dock stocker with a pallet at 45 min, the 10 min wait of a failed lane, a night without crew.
- By design, not changed: with nobody on shift nothing gets loaded; a truck leaves 8 h after its deadline.
- Testing gotcha: the day-end recap sets the time scale to 0 at midnight; a probe that runs past it must set it again.

## 2026-12-27: PALLETS LOST WHEN AN ORDER CLOSES - FIXED, compiled 0 errors, EditMode 879/880 (the old `WallHeights`), seen in Play, committed

- Releasing a trailer (driver gives up, Release button) or Close Route shipped the order at once, also with a pallet on the dock stocker's forks: that one drove off unpaid. Now `TruckController.WhenLoaderClear`: the stocker sets down the pallet in hand and takes no more (`ReleasePending`), then it runs (120 s at most). New code that ships an order directly must ask `MustWaitForLoader` first.
- Close Route while somebody was still picking cancelled the WHOLE order, pallets on the trailer included (unpaid). `CompleteReturnedOrder` now ships and bills what is aboard; `MatchPickedToPallets` keeps cases put back off the bill.
- A pallet left on a jack after its order closed was destroyed with its cases (`TryRescueStrandedJack`): they go back into stock now.
- Seen in Play (quicksave, the last pallet put in the lane by command): release mid-carry, Close Route with and without a picker (279 billed = 279 aboard), stranded jack 81 -> 108 cases. NOT seen: the driver giving up by himself, the real buttons, cases put back by a picker while pallets are aboard, a release in the middle of a dig-out.
- Block 45 (OG6513): its log is gone, so which of these it was is not proven.
- The two open cases (OG2287, OG2311) = section above.

## 2026-12-27: ERRORS WHILE LOADING A SAVE - FIXED, compiled 0 errors, EditMode 879/880 (the old `WallHeights`), seen in Play, committed

- REAL: two pallets on one fork position. `OutboundPalletPersistence.SetDownCarried` restarted a selector's run after the FIRST pallet was back on the jack; the run took a new empty one onto the free spot, then the saved second one landed inside it. Now all pallets first, then `ResumeRun`. Saves that already hold a double lose the extra EMPTY one (`IsDoubledEmpty`, tested).
- REAL: for one frame after the respawn nobody is known to be off shift: a selector on the way home took a job and got stuck. No task can be claimed while `PlacementSystem.IsLoading`.
- FALSE ALARM: "pallet record with no pallet", "A Chep & A Chep": the bot checked a half-loaded world. It waits for `IsLoading` now. Anything new that checks the world must too.
- Floor errors ("Failed to create agent"): people were put down before the walkable floor existed. The first load holds game time until `NavMeshManager.IsReady` (15 s at most); `MheTravel.Leg` waits for the floor too. Bought character models: copy them with `EmployeeSpawner.VisualCopy` (stripped before they wake up).
- Load with no floor at all: 147 errors -> 8 (machines being created, harmless); loads in a running game 14 -> 0.
- NOT seen: a save that really holds a double being loaded (rule tested only), a whole day after a load, a standalone build.

## 2026-12-27: WORKERS GAVE UP REACHABLE JOBS - FIXED, compiled 0 errors, EditMode 873/874 (the old `WallHeights`), seen in Play, committed

- Four causes: (1) Unity's route budget (100 steps a frame) was far too small, routes took up to 8 real s: `NavMeshManager.PathIterationsPerFrame` = 2000, same frame rate. (2) The "no progress for 10 s" check did not see progress on a long way round (`agent.remainingDistance` is Infinity until the last stretch): `Actors/SeekProgress.cs` measures the route (tested). (3) Only the orange 80" rack blocked the route map, so reach trucks were sent THROUGH the other seven and stood there: `BuildingData` gives every rack without an obstacle the same box. (4) `MheTravel` legs timed out while the game was PAUSED.
- An invalid path is asked again 3 times before a person gives the job back.
- Same save, about 45 s at 5x: people giving up 21 (40 s) -> 2 and 1, reach truck legs failing 2 to 4 -> 0 and 0.
- Known: somebody boxed in by others still gives up after 10 s (right), and `AiNavigation` "persistently stuck" then rebakes the whole mesh: a hitch of about 0.5 s.
- NOT seen: a whole day of play, 48" and half racks in Play, the selector with no progress on an order (OG1340) again.

## 2026-12-27: DAY AND NIGHT ARE BACK (night 9 pm to 5 am) - compiled 0 errors, EditMode 865/866 (the old `WallHeights`), seen in Play, committed

- It had only been held at noon (`lockToMidday` in Main.unity, since 2026-11-01). Now fully dark 21:00 to 05:00, dusk 19:30 to 21:00, dawn 05:00 to 06:30. Hours = `nightFrom`, `nightTo`, `twilightHours` on `DayNightCycle` in the scene (the scene wins over the code); arithmetic `DaylightRules` (tested).
- Night brightness = `nightAmbient` in the scene (0.68 / 0.75 / 0.92). The old 0.10 / 0.13 / 0.22 was black since the exposure went down in November. No moon light: it hardly showed.
- Cameras that draw into a texture (avatar shop, negotiation, item creator) get the daytime ambient (`LightPreview`); the game camera and anything that sets its own ambient do not.
- Seen in Play (clock set by command): Good, Ultra, Toaster at night, dusk, dawn, noon, the clock running through dusk. NOT seen: the preview windows themselves (a test camera only), guards' flashlights, a whole night of play, a standalone build.

## 2026-12-27: SKYLIGHTS NO LONGER SOLD, ROOF FROM INSIDE - compiled 0 errors, EditMode 866/867 (the old `WallHeights`), seen in Play, committed

- FIXED: while a building stood open for 6 s (a long wall out, being extended) every skylight on it was sold without a word, so the next save had none. Now they wait, hidden, and come back with the roof; sold only when the floor under them is gone (`Skylights.Lost`, tested). A room built under one no longer sells it.
- Cooling units follow the same rule now (`CoolingService.CheckRoofs`): hidden while the building is open, sold only when the building under them is gone. Roof Ladders too (`RoofLadders.Lost`, tested): they wait, hidden, while their wall or the roof behind it is open; sold when the building behind is gone, was extended past them, or a door took their wall. Known: if a building is made smaller but its foundation stays, what stood on that part waits hidden for ever (sold only once the foundation goes).
- His roof rules: the camera zooms through the roof in every mode (`CameraLift` is gone). Always on = solid from inside too. Regular = see-through from outside below the zoom threshold, always solid with the camera inside (`WallSeeThrough.RoofGhosted`, tested; squares under inner walls count as inside). Roof not shown = no shafts, dust, pool or sun patch.
- The drawn roof only had a top, so from inside it was invisible in every mode. `RoofShade.Underside` = the ceiling, with openings under the skylights.
- Seen in Play (camera and walls by command): three modes from outside, close and inside looking up, a wall out and back, save + load. NOT seen: a real mouse, Jump In (V) under it, a room built under a skylight, the second floor view, a standalone build.

## 2026-12-27: CONCRETE STEPS (item 1019, $1,200, Build > Docks & doors) - compiled 0 errors, EditMode 858/859 (the old `WallHeights`), seen in Play, committed

- 1 square wide, 2 long, 6 steps up to a foundation's floor (1.106 m); no railing, so flights side by side make one wide stair. Rebuild: `Tools > Grounds 2.0 > Build Concrete Steps` with Main.unity open, then save the scene.
- `Building/ConcreteSteps.cs`: walking ramp added to the bake by `NavMeshManager.AddConcreteStepsSources`; too steep for machines. `DockLedgeSetup` leaves out its climbing link where steps lead up. `CanUseStairs` stays off (hard-coded for the metal Exit Stairs).
- Seen in Play (by command): two directions, three side by side, an agent walking up, undo / redo, save + load. NOT seen: a real mouse, drag-placing a row, the boss on foot (V) on them, a standalone build.

## 2026-12-27: PAYDAY SHOW (order money on screen) - compiled 0 errors, EditMode 853/854 (the old `WallHeights`), seen in Play, committed

- Under $10,000 = crooked cardboard sign, one coin, a moth, laugh track; $10,000 = green sign + cash register; $15,000 = gold sign, light, notes, coins, short sting; $30,000 = bulbs, rain of money, confetti, band + applause. The good ones fly into the money box.
- `UI_UX/Hud/PaydayRules.cs` (limits, times, jokes; tested; a new joke = one line), `PaydayShow.cs` (drawing + `PaydaySound`), queue still `ShippedFanfare.Show(order, amount)`. Closing orders by hand in the Work Queue uses it too (`MoneyFlightFx` is gone). HAL blocks: short green sign, silent. HUD SOUNDS off = silent.
- Sounds are synthesised: `python Art/Tools/payday_fx.py` -> `Resources/Payday/`; a real recording under the same name replaces one. `AudioManager.MusicDuck` turns the background song down while the band plays.
- NOT seen: a real truck shipping, closing by hand in the Work Queue, a HAL block, a load in the middle, 4:3, a standalone build; sounds not heard by ear.

## 2026-12-26: PODIUM AWARDS SHOW, WORKER OF THE DAY - compiled 0 errors, EditMode 853/854 (the old `WallHeights`), seen in Play, committed

- Spec / plan `docs/superpowers/{specs,plans}/2026-12-26-podium-show*`. Replaces the flat silhouettes lineup. Plays after Continue, Load or New Career, before the loading screen; never for HAL. Click / Space = next, Esc = straight to work. Switch: title settings "AWARDS SHOW" and Menu > Settings (PlayerPrefs `Podium.Show`).
- Five best of the last play session, real avatars, 5th place first; the winner lifts a golden forklift. Nobody on staff = the rat with popcorn. Places 1 to 3 may only say TRUE things; his 50 jokes are for 4th and 5th.
- Ranking = experience earned per hour against the normal for the job + points for deeds (`PodiumRules`, tested), never the number of jobs. A session under 60 worked minutes keeps the one before.
- At midnight: Worker of the Day, Most Pallets, Most Cases, company records (`AwardRules` tested, `AwardService`, `SaveData.awards`), morning alert, Staff > Records & awards, AWARDS in Staff Files. Off in HAL blocks.
- Code `Actors/EmployeeSystem/Podium/` and `UI_UX/Podium/`. The stage is GENERATED: change `PodiumStageBuilder`, then `Tools > Podium > Build Stage`. Test in Play on the title menu: `Tools > Podium > Play Now With The Newest Save`; `PodiumShow.Hold` freezes it.
- Gotchas: a material made in code needs `globalIlluminationFlags = BakedEmissive` or URP switches its glow off on saving. After the show the screen stays black on purpose until the game has loaded. The live Unity log may be `%LOCALAPPDATA%/Unity/Editor/Editor.log`: check the file times.
- Seen in Play: all five places, clapping, the disliked one covering their face, trophy, confetti, two people only, the rat, Continue into the running game, a real midnight with three awards and the alert, both windows, save + load in memory, Space, Esc, switch off. 6.9 ms a frame in the Editor (title alone 3.3).
- DISCO (same night, his wish): dimmer room, two mirror balls, six coloured beams throughout. Winner's finale = lights out 0.7 s, then the sign (3x, two lines, lower) comes on blinding and calms down in 2.6 s; everybody dances, confetti, a synthesised disco loop, 18 rats run past in front (every third wears shades). All of it = `UI_UX/Podium/PodiumDisco.cs`; sign brightness `Glare` (tested), number of rats `Rats`, room brightness `Room`. The dots are a cubemap cookie: only `TitleMenu_URP` allows light cookies. EditMode 832/833. Finale 7.2 ms a frame in the Editor. The music was not heard by ear. Flat cyan things = the Editor still compiling a shader the first time.
- SOUND (2026-12-27): Mr Savage narrates (his recording `Audio/Recap_Fork_Yeah!.m4a`, loudspeaker effect, length kept). All sound = `UI_UX/Podium/PodiumSound.cs`; it starts `VoiceAt` = 1 s into the show: change only that if it is early or late. The show's lengths (`Intro`, `Person`, `PartyAt`) are timed to it. Horns count 1, 2, 3, 4 toots, then one long; everything else goes quiet while he talks. Rebuild: m4a -> wav, then `python Assets/_Project/Audio/Tools/podium_audio.py in.wav Assets/_Project/Resources/Podium`.
- PHOTOBOMB: one upright rat slides in during the rats, looks left, right, blinks over his shades, slides out (`PodiumDisco.Peek*`, tested; built by `Peeker`). Gotchas: `Animator.speed` is not saved in a prefab (disable the Animator to freeze it); Unity's built-in `Sphere.fbx` is TWO metres across, `New-Sphere.fbx` one.
- NOT seen: the crowd booing somebody close up, a real mouse, New Career and Load from the list, the two settings buttons, 4:3, a standalone build; sounds not heard by ear.

## 2026-12-26: MANAGER AVATAR CREATOR - compiled 0 errors, EditMode 811/812 (the old `WallHeights`), seen in Play, committed

- Design / plan `docs/superpowers/{specs,plans}/2026-12-26-manager-avatar-creator*`. How it is built and its rules: "Manager avatar creator" under Hard rules.
- Checked again in the evening on his quicksave (started by command): the creator over the running game and everything put back after closing, the vest scene with his own manager, a new look while on foot, one employee noticing it, the 24-Hour Vet Helmet at 08:00 on day 2. Same run for the fires: break room and roof fire from alarm to bill ($1,200 once each), sweeping, buying back. No errors in the log.
- Testing gotcha: right after it opens in the Editor the stage can be flat cyan for a few seconds. That is Unity compiling shaders, not a fault.
- NOT seen: a standalone build, a real mouse in this check.

## 2026-12-26: FIRES, FIRE DEPARTMENT, OFFICE SMOKERS, NO SMOKING SIGNS - compiled 0 errors, EditMode 777/778 (the old `WallHeights`), seen in Play, committed

- Design / plan `docs/superpowers/{specs,plans}/2026-12-26-fires*` (approved). Numbers: `Shifts_Morale_Traits_Design.md`. Off in HAL blocks. Sprinklers = a later round.
- **HIDDEN, never put it in any game text (Mr Savage):** overdue maintenance on a cooling unit makes a roof fire more likely.
- Contents only: walls, racks, roof and floor never burn. Order freight and stacks of empty pallets do not burn either.
- Code `Scripts/Gameplay/Fire/`: `FireRules` (every number, tested), `FireService` (start, spread, 911) + `.Damage` (what is lost, remains, buying back) + `.Crew` (fight, film, walk out, walk back), `FireVisit` (engine, hose men, bill), `FireFx`, `FireUI`, `FireLines`, `OfficeSmoking`, `NoSmokingSigns`. Saved in `SaveData.fire`.
- Test in Play: `Tools > Fire > Test in Play`. Rebuild pieces: `python Art/Tools/fire_fx.py`, `fire_truck.py` (Blender), then `Tools > Fire > Build Fire Pieces`.
- 911 clips = his recordings `Resources/Audio/Fire911One/Two` through `Intercom.Alternate`; they stop when the fire is out.
- `ShiftDutyService.WaitOutFire`: people who are not on the clock yet leave too. Idle people stay where they stand, so whoever is sent somewhere has to be sent back (`FireService.GoBack`).
- Seen in Play (fires started by command): break room, HR office upstairs, roof, stock; extinguishers, burnt hands, filming, hoses up the spiral stair, $1,200 / $10,000 (chemicals set by hand) / ambulance +$500, sweeping, buying the desk back, save + load in a fire, everybody out and back in, a smoker in the buyer's office, signs.
- NOT seen: a fire starting by itself, a real shop fire, a burnt pallet going to the dumpster, all 3 to 4 rounds of the 911 clips, a guard smoking at the shack since the sign, the engine with no road, 4:3, a standalone build; sounds not heard by ear.
- Known: people jam at a single exit door for a few minutes when the whole crew comes back at once ("no progress" warnings).

## 2026-12-26: WOW-STYLE CONTROLS, NOW THE JUMP IN (V) CONTROLS - compiled 0 errors, EditMode 764/765 (the old `WallHeights`), seen in Play, committed

- `Scripts/Actors/WoWControls/` (namespace `WoWControls`, usable on its own): `WoWPlayerInput` (keys, in the Inspector) -> `WoWCameraController` (orbit, zoom, collision, cursor) -> `WoWCharacterMovement` (motor). Contracts in `CharacterCommand.cs`; an AI implements `ICharacterInput`. Arithmetic in `WoWMoveRules` (tested).
- V: hold right mouse = steer, left = look, both = run; W / S, A / D turn, Q / E sidestep, Space, F = use (was E), wheel 0 to 25 m, Num Lock auto-run, numpad / walk. Run 7 m/s, no Shift. The pointer is free unless a button is held; every V starts 3.5 m behind the boss.
- `JumpInPlayer` puts motor + input on the walker (own physics scene) and the camera controller on the game camera; it runs after them (order 10) and only follows: body, legs (`JumpInMotion.BodyTurn`, animator `StepDirection` -1 = backwards), doors, floors, using things.
- **World clicks: ask `WorldClickPick.LeftClick`, never `leftButton.wasPressedThisFrame`:** on foot a click counts when the button is let go without a drag.
- `JumpInSolids.Sight` copies what lies between the player and a far camera, `Ceiling` = a lid under the roof (only while the roof is shown).
- Testing gotcha: with Unity not in front, `JumpInPlayer.Blocked` stops all keys. Call `Enter` / `Leave` by reflection and replace `_input.KeyboardBlocked`.
- Seen in Play (simulated keys and mouse, game paused): the scene and its skip by click, all movement, jump 1.6 m, zoom, 24 far views under a roof, click / drag on a pallet, F on a pallet, V in and out. NOT seen: a real mouse, the game running, F on people / vending machines, doors and stairs since this change, second floor, 4:3, a standalone build.

## 2026-12-26: TRAITS, BONUS WHEEL, ROOKIE HABITS, THEFT (skills round 2A) - compiled 0 errors, EditMode 760/761 (the old `WallHeights`), seen in Play, committed

- Design `docs/superpowers/specs/2026-12-26-employee-skills-round2-design.md` (approved). Numbers: `Shifts_Morale_Traits_Design.md`. Off in HAL blocks. 2B (second jobs) and 2C (skill trees for the other jobs) only after he has played 2A; the union comes LAST, with its own design.
- **First skill point at level 2, none at level 1** (his rule). Whoever already spent the old first point keeps the skill and gets the next point one level later (`SkillBook.Left`).
- 27 trait pairs. Every 5th level = one spin of the wheel (swap a trait). Traits also come from life (`TraitLife`), rookies have bad habits, some people steal a case (never the last one of a slot); the alert comes the next morning, a named thief gets a write-up that ends in a final warning.
- Code `Scripts/Actors/EmployeeSystem/`: `EmployeeTraits` (the pairs), `Growth/TraitRules` (numbers, tested), `TraitEffects` (what they do, asked by the other systems), `TraitWheel`, `TraitLife`; `UI_UX/TraitUI`, `TraitWheelUI`. Icons, sounds: `python Art/Tools/skill_icons.py`, `levelup_fx.py` (rerunning rewrites old icons slightly: restore those). `HiringTraitLoader`, `strengths.json`, `weaknesses.json` are gone.
- 3 days with 10 rookies at 5x: 8 orders / 59 pallets shipped, 10 late or fined ($22,260), cash 159k to 17k, levels 2 to 5, 19 shows and 1 spin by themselves, 5 accidents (round 1: 4 / 48 shipped, 6 fined, 16 shows, 2 accidents). One theft by itself. One run each: too few to call either better.
- Seen in Play: old save, wheel, Hiring Board, Staff Files, info card, skill window; theft takes exactly 1 case from slot and pallet; save + load with thefts and a waiting spin; morning alerts, write-up, HR meeting (thefts set by hand, the decision called by command).
- NOT seen: a real mouse, sounds by ear, a named theft by itself, each trait's effect on screen, a HAL block, 4:3, a standalone build.
- Testing: an accident window pauses the game until OK is pressed, so an unattended run stops there.

## 2026-12-26: JUMP IN (V): THE BOSS PUTS ON A VEST - compiled 0 errors, EditMode 734/735 (the old `WallHeights`), seen in Play, committed

- First V after the Main scene loads: camera sweeps to the boss, they put on a hi-vis vest, say one of three lines, camera swings behind (3.5 m), player takes over. Any key / click skips. Later V: straight in, vest on. An F9 in the same session does not play it again.
- Spec / plan `docs/superpowers/{specs,plans}/2026-12-26-boss-vest-intro*`. `Actors/BossIntroRules` (timing, lines, orbit; tested; a new line = one case + `Lines`), `JumpInPlayer.Intro.cs` (camera, arms by code), `BossVest` (since later that day the CREW'S vest `Male_Vest_Safety-Orange`, fitted to the suit and split in two halves; tie and collar are tucked under it while both halves are on).
- Seen in Play (started by command, game paused): the whole scene, leaving in the middle, second V. NOT seen: the skip by a real key or click, the other two lines on screen, a wall close to the boss, a standalone build.

## 2026-12-26: JUMP IN (V): SOLID WAREHOUSE, STAIRS, REAL JUMP - compiled 0 errors, EditMode 730/731 (the old `WallHeights`), seen in Play, committed

- The warehouse's own colliders are click areas (triggers) and stop nobody. `Actors/JumpInSolids` keeps solid copies of everything DRAWN within 8 m in a physics scene of its own; the walker (`JumpInWalker`, CharacterController) lives there, the visible body follows it and only carries a trigger for doors. Clicks, placement, trucks, staff never see the copies. Never add solid colliders to prefabs for the player.
- Not solid on purpose: people, vines / grass / shrubs, leaves of swinging doors, effects (see-through, not glass). `JumpInSolids.IsSolid`. Dock shutters are solid and roll up from either side (`UpdateDockDoors`).
- Doors also open while the game is paused (`JumpInPlayer.DoorDelta`, `UpdateDoors`). Climbing to the second floor switches `FloorView`; leaving puts the old floor back.
- Jump 1.6 m (`JumpInMotion`, tested). Two states in `Resources/JumpIn/JumpInPlayer.controller`, played by `JumpPhase` = how fast the body rises or falls, no clock.
- In a build a mesh without Read/Write becomes a box: anything the player must walk INSIDE or climb needs Read/Write on (`Stairs_Spiral.fbx` has it now).
- Seen in Play (simulated keys): walls, dock edge, stair side, racks, dumpster, pallet stack (blocked, then jumped onto), exit stairs, spiral stair up and down, man door, dock door both ways, paused and running, V in and out. NOT seen: a real mouse / keyboard, the break-room table from above, a moving machine or truck hitting him, industrial stair, a trailer, a standalone build.

## 2026-12-25: TITLE TRUCK (from GitHub Copilot's branch; its flat lineup is gone, see the podium show)

- Title warehouse: `TitleTruckPass` (added by the controller at runtime) sends a silhouette of the LTL truck slowly past the open dock door, first after 6 s, then every 30 to 60 s, either way. Meshes only, `TitleMenu/Resources/TitleTruck/` (own shader that takes little fog). Scene file not touched. Seen in Play left to right only; no engine sound.
- Brought over file by file from branch `tadsavage-startup-lineup-cinematic`. **Its roof commit `2592a28b6` was left out on purpose** (a second skylight system): do not merge that branch whole.

## 2026-12-25: THE ROOF SHADES, SKYLIGHTS YOU BUY - compiled, seen in Play on all three presets, committed

- `Building/Roof/RoofShade` = one shadows-only mesh over every roofed square, so the inside is shaded even with the roof faded or hidden. Skylight holes are cut into it (`RoofShadeRules.Cut`, tested).
- Skylight = item 1017, $6,000, Build > Equipment. `Skylights` (records, `SaveData.skylights`, numbers) / `SkylightService` / `Skylight` (bluish grey-white shafts, floor pool, dust: his choice of colour) / `SkylightTools` (place, sell, move). Not a grid object: Delete and Move ask it themselves. Rebuild: `Tools > Roof > Build Skylight`.
- Shadow distance raised: Good 60 -> 75, Toaster 35 -> 75 (at 35 the shade stopped short when zoomed out). No frame time difference measured in the Editor.
- Seen in Play: buy, place, delete, drag with a simulated mouse; undo / redo, sell, save + load by command. NOT seen: his own mouse, a skylight over a second floor or over racks, night, a standalone build.
- Later: the shafts fall STRAIGHT down (his arrows; no lean, R only turns the glass) and reach the floor (`Skylight.ShaftFade`, tested; the old fade used `SmoothStep` as an edge function).
- Then (his words): half the strength, and a cone twice as wide at the floor (`Skylight.Spread`, pool and dust follow). Seen in Play; light on vs off within 0.5 ms on Ultra, Good and Toaster (Editor).
- 2026-12-27 (his words): light by the room under it: freezer full, chiller (36 to 55 F) 75%, anything else 50% (`Skylight.StrengthIn`, tested; fades when the room changes); cone 3x as wide at the floor; half the dust, everywhere. The small sharp patch on the floor is the real sun through the opening: not dimmed. EditMode 863/864 (the old `WallHeights`), seen in Play (chiller by setting the room to 45 F), committed.

## 2026-12-25: ASPHALT RULES - EditMode 714/715 (the old `WallHeights`), seen in Play, committed

- His rules: asphalt is first down, last out. Everything outside the parking family goes on top of it (stairs too). Asphalt laid on parking / curbs / lanes removes them, and asphalt pieces its own size or smaller; a curb removes the asphalt under it (any size, whole). Undo returns them. Delete takes what is on top first.
- `FSM/Core/FSM/Commands/PavingRules.cs` (tested). Parking paint sits 1 cm above plain asphalt (`ParkingPieceSnap`), so overlaps in old saves no longer flicker. Paint never goes on paint (refused).
- NOT seen: a real mouse, drag-placing asphalt, moving it, a swipe delete.

## 2026-12-25: LEVELS, EXPERIENCE, SKILL TREES, LEVEL-UP SHOW (round 1) - compiled 0 errors, EditMode 696/697 (the old `WallHeights`), seen in Play, NOT committed

- Design / plan `docs/superpowers/{specs,plans}/2026-12-25-employee-skills*` (approved). Numbers: `Shifts_Morale_Traits_Design.md`. Off in HAL blocks. Round 2 = traits every 5th level, second jobs, Self-Starter ("Not available yet" now); the union comes LAST. Both only after he has played round 1.
- Everybody is hired at level 1, top 20, 1 point a level from level 2 on. A skill opens when the one above it is full (yellow line). People in old saves keep their level.
- Code `Scripts/Actors/EmployeeSystem/Growth/`: `GrowthRules` (numbers, tested), `SkillBook` (trees and texts, tested), `GrowthService` (`Award` = the only place people level up), `SkillEffects` (factors, asked by the driving / picking code), `SkillActions` (skills that do something). `UI_UX/SkillTreeUI.cs` = Staff > Skills, `LevelUpShow.cs` + `GlassShards.cs` = the show (Menu > Settings: every level / every 5th / card only; test: `LevelUpShow.Test(record)`). Icons, sounds: `python Art/Tools/skill_icons.py`, `levelup_fx.py`.
- A new skill = one line in `SkillBook` + where it works. `EmployeeRecord.skill` is only worked out from the level now: never add to it.
- FIXED on the way: the first Hiring Board had NO order selectors (nine guaranteed jobs threw all eight out); at least 4 stay (`HiringService.SelectorsKept`).
- 3 days with 10 rookies at 5x (new two-door company, HAL's buying and booking, people systems on): 4 orders / 48 pallets shipped, 6 fined, levels 2 to 4, 16 shows by themselves, 2 accidents. Picking paid too little experience (22 a selector against 32 to 103 for the rest), now 8 a trip instead of 3: NOT run again since.
- Seen in Play: window and show at 16:9 and 4:3, cards, on foot, on a moving reach truck, skipped, Esc, two at once, fired or loaded in the middle, a tool in hand, all three settings, save + load. Speed factors: walking +15% measured, drive / dock +15% and forks +24% read from the machine, not timed. No cost in frame time (one 0.1 s hitch when it starts).
- NOT seen: a real mouse on the tree, a level above 5, most of the "does something" skills firing (Hype Man, Janitor, Plumber, Driver Likes Them), a show upstairs or under the always-on roof, a standalone build; sounds not heard by ear. `Resources/Audio/TugLevelUp1..7` do not exist yet: Tug's line is only text until Mr Savage records them.
- New hires can arrive up to 95% tired (old rule): with a rookie's higher risk that means accidents on day one.

## 2026-12-25: FREEZER AND COOLER CLOTHES - compiled 0 errors, EditMode 703/704 (the old `WallHeights`), seen in Play

- 138 garments (69 each for men and women, made by code in `Art/ColdGear/source`) in the AOD. Below 36 F everybody in the room wears coat, bib, boots, gloves and cap or ski mask; 36 to 55 F lighter tops, long pants, sometimes boots / gloves / cap. On at once, off after 20 game minutes in the warm. Off in HAL blocks.
- Code `Scripts/Actors/ModularAvatar/`: `ColdGearRules` (every number, tested), `ColdWardrobe` + `ColdWardrobeService` (over the running avatar, never a rebuild). AOD: "WORN IN" chips per part, badges, Cooler / Freezer filter, "Stocking Cap / Ski Mask" row in Pimp My Employee. Details, rebuild steps: skill `ModularAvatarSystem`, last addendum.
- One-piece staff models (supervisor, guard, cleaner, mechanic, techs, exterminator, office, boss, HR) change too: `ColdWardrobe.WearStaff`, with their own head, hat and hands cut out of the model (`Resources/ColdGear/<Gender>_Staff.fbx`). Guards have their own black coats with a badge (`-Guard`, nobody else gets them). In the cooler a hard hat, ball cap or guard cap stays on.
- Staff seen in Play (16 hired by command, all six models, men and women): freezer and cooler, idle and gestures, everyday look back exactly (16 of 16), save + load (same outfits), a guard walking and tip-toeing. NOT seen: a new model (truck driver / paramedic has no pieces and just stays as it is), the van exterminator, plumber and other visitors (not employees, they never change), staff on a machine, frame time with staff.
- Seen in Play (autosave_a, crew hired and room temperature set by command): both sets front and back, walking, jumping, on two machines, change at 20 min, save + load (same outfits), everyday clothes back exactly, AOD window. 12 people in view: no difference in frame time.
- NOT seen: a HAL block, a gear piece picked by hand for one person, somebody walking through a door between rooms by themselves, breaks / accidents / scenes in the gear, a standalone build. A cap or scarf can clip in a wild pose.

## 2026-12-25: COOLING THAT WORKS, TECHS, ROOF LADDER, ICE - compiled 0 errors, EditMode 660/661, seen in Play, NOT committed

- Spec `docs/superpowers/specs/2026-12-25-cooling-techs-ladder-ice-design.md`. Fans turn, hum close by, ON / OFF per room, outside temperature, setpoint -25 to 60 F, icy panel. 220 kW a unit; stock up to 4x as long at -10 F.
- **HIDDEN, never put it in any game text (Mr Savage):** a unit with overdue maintenance has half the strength (`CoolingRules.NeglectedStrength`).
- 32 F and below (`ColdFx`, strongest at -10): frost, icicles, corner ice, sparkles, breath, frosted screen edges (camera inside). Art and sounds: `python Art/Tools/cold_art.py`; model pieces and ladder: `Tools > Cooling > Build Cooling Unit`.
- Roof Ladder (item 1016, $4,500): `RoofLadders` (his `Models/Ladder_To_Roof.fbx` is untouched), way over the roof = `RoofPath`. Not a grid object: Delete and Move ask it themselves, like the units.
- `CoolingTechs` = the service company's van (service $3,000, repair $20,000) and our own Refrigeration Tech (`EmployeeRole`, always one on the Hiring Board, parts $500 / $6,000). Poses by code = `TechPoses`, words = `CoolingLines`. No ladder: window + camera, 60 real seconds, then he leaves and keeps $3,000.
- Gotchas: the NavMesh is baked from every drawn mesh, also on Ignore Raycast: anything effects lay on the floor needs `CoolingUnit.NotFloor(go)` (the frost once cut the break room off). `CrewStage` drops people for whom `BreakService.IsFree` is false. Right after a load the staff list is empty for a moment: never read that as "let go" (`CoolingTechs.Long`).
- FIXED: a unit was sold by itself when a room was built under it (its wall counted as "no roof").
- Seen in Play (his autosave, units and most orders by command; the ladder he put up himself with the mouse): everything above, both visits (ladder in time / he gives up), ladder sold and tech fired while on the roof, undo, save + load in a repair, a room without a unit stays 75 F. Frame time 31.9 ms with the ice, 30.7 without.
- NOT seen: a breakdown or maintenance by itself over days, moving a ladder by mouse, several units broken at once, a HAL block, 4:3, a standalone build; sounds not heard by ear.
- `RoomLevelTests.WallHeights` fails (expects 4.3, gets 9.0): not from this work, the committed second floor rule changed and the test did not.

## 2026-12-25: ROOF BUTTON HAS THREE MODES - compiled 0 errors, seen in Play, committed

- Each press: regular (green, fades zoomed in, as before) -> always on (light blue) -> always off (red). `RoofService.Mode` / `Next`, saved in the old `Roof.Show` pref (0 off, 1 regular, 2 always on). Tints: `.roof-mode--*` in `HudDock.uss` and `BuildCatalog.uss`.
- Always on = solid at any zoom, no holes, also with lowered walls. The second floor view and HAL blocks still hide it. (The camera lift onto the roof was removed 2026-12-27.)
- Seen in Play (simulated click on the dock button, camera set by command): all modes at 3 zooms, yard, walls half down, second floor view. NOT seen: a real mouse, the tooltip, a cooling unit close up.

## 2026-12-25: SECURITY GUARD PATROL (gate duty or patrol, nine comedy bits) - compiled 0 errors, EditMode 650/650, seen in Play, NOT committed

- Design / plan `docs/superpowers/{specs,plans}/2026-12-25-guard-patrol*` (approved). Staff Files: "Gate duty" / "Patrol" (or the Actions menu). Nobody at the gate = trucks drive in unchecked. Off in HAL blocks.
- Personality by the guard's guid, saved: Try-Hard (speed trap, barrier salute, notepad), Slacker (secret smoke, break room sniff, nightstick), Paranoid (tip-toe, badge check, confiscating); 80% their own bits. Drivers never stop, people on foot do. Confiscated things come out of thin air, never the player's.
- Code `Scripts/Actors/GuardPatrol/`: `GuardPatrolRules` (tested), `GuardBehaviorData` (every number; asset `Resources/GuardBehaviorData`, works while playing), `SecurityGuardPatrol` + `.Bits`, `GuardPoses` (arms and legs by code), `GuardProps` (meshes by code), `PatrolStops` (finds racks, doors, barriers; `PatrolWaypoint` is optional), `GuardLines`. Icons + sounds: `python Art/Tools/guard_fx.py`. No Animator parameters, nothing to wire.
- Test in Play: guard on Patrol, then `guard.GetComponent<SecurityGuardPatrol>().Force(GuardBit.X)`.
- Morale: 2 points off Appreciated (Fun in the break room), at most twice a day per worker. It was 4 in the design; numbers: `Shifts_Morale_Traits_Design.md`.
- Seen in Play (autosave_a, bits started by command + 4.7 game hours left alone with two guards): all nine bits, held workers let go, gate duty in the middle of a bit and back, patrol and personality after a load, cards, Staff Files, Hiring Board. Frame rate the same with and without.
- NOT seen: a real mouse on the buttons, a soda put down at the shack, a smoker caught, a hit in the break room, a driver ticketed, a guard's shift end or break in the middle of a bit, upstairs, a HAL block, 4:3, a standalone build; sounds not heard by ear.
- Gotchas: about one rack in three has no reachable floor beside it: try several (`BesideRack`). A long Play run autosaves over `autosave_a` / `_b`: restore them.

## 2026-12-25: AISLE PLACARDS on the rack ends - compiled 0 errors, EditMode 643/643, seen in Play, NOT committed

- AISLE / number / arrow (up = travel goes ahead, down = it comes towards you) on both ends of every section of rack. Details: skill `racking-system`, last section. Code `Racking/AislePlacardRules.cs` (tested) + `AislePlacards.cs`; materials `Resources/Racking/`.
- Seen in Play (his quicksave): 3 aisles from both ends, reverse, rename, a bay switched off (all by command). NOT seen: an aisle set up by hand through the dialog, 48" and half-bay racks, a standalone build.
- Found, not fixed: in that save the racks at bay 01-16 have levels 0 and A swapped (the floor rack is called A).

## 2026-12-25: SIDE DOCK EFFECTS EXPLAIN THEMSELVES (snide hover tooltips) - compiled 0 errors, EditMode 643/643, seen in Play, NOT committed

- Rest the mouse on any effect of the living dock: headline names the cause, a quip, then the real number and when it stops (morale also names the crew's lowest feeling). FLAMES / GLOW = LOW CASH, never equipment; smoke = morale.
- `Hud/DockMoodLines.cs` = all the words (tested; a new joke = one line), `Hud/DockMood.Hover.cs` = what is drawn under the pointer (`At`). The sheets still never take the mouse; buttons, widgets and windows go first. A new effect needs a `DockCause` (small bits: the `why` of `Add`). Smoking Morale tab: its own tooltip carries the explanation (`TabNote`). For drawn things: `RuntimeTooltip.ShowBeside / HideFor`.
- Seen with a simulated mouse and pretended cash / morale: flames, smoke, shimmer, coins, marshmallows, fireflies, the Morale tab, giving way to a button. NOT seen: a real mouse, tips on the fireman, steam, rain / rainbow, reels and the wisp, open widgets, 4:3.
- Testing gotcha: with Unity unfocused the left button can be stuck "pressed": queue a whole `MouseState`, not only the position.

## 2026-12-25: MAINTENANCE SHOP (round 1 of 3) - compiled 0 errors, EditMode 643/643, seen in Play, NOT committed

- Design / plan `docs/superpowers/{specs,plans}/2026-12-24-maintenance-shop*` (approved). Round 2 = driver mistakes and hits (machines, racks, doors), round 3 = the shop fixes racks, doors and toilets: only after he has played round 1. Numbers: `Shifts_Morale_Traits_Design.md`. Off in HAL blocks.
- Wall calendars "Colonel Chen's Easy Grip Tools" (EditMode 650/650, seen in Play, walls up / half / lowered) hang over the tool chests, welder and tire rack; two chests show two months (`ToolCalendar`). Mr Savage's own four pictures, only the lettering is new: `python Art/Tools/shop_calendars.py`, then `Tools > Rooms > Build Shop Pieces`. The plain calendar stays: it shows the next PM date.
- Every machine has damage 0-100 (`MachineCondition`, saved behind the battery in `PlacedObject.customData`); 100 = broken after the job in hand. Until round 2 only driving wears it.
- Shop = drag-out room (item 1005, from 8x8, wide door, 1 to 3 bays, every bay has a checked way in). A new job, Mechanic (`EmployeeRole` 15), always on the first Hiring Board. PM every 3 / 7 / 14 days or off. Outside mechanic: 3x the price, no shop needed.
- Code `Scripts/Gameplay/Maintenance/`: `MaintenanceRules` (every number, tested), `MachineCondition` (one machine), `MaintenanceService` (who does what: walk, revive, drive in, work, drive out) + `.Outside` (the van), `MaintenanceShop` (bays + the way in), `ShopDoor`; `UI_UX/MaintenanceUI.cs` = Staff > Maintenance, the workbench, alerts. Rebuild pieces, tools and van: `Tools > Rooms > Build Shop Pieces` with Main.unity open; pictures + sounds: `python Art/Tools/shop_art.py`.
- FIXED (old bug): `AgentAnimation` undid `CrewStage`'s turning every frame, so people in scenes (talks, fights, weddings, lessons) did not face what they look at.
- Gotchas: a sold machine is only switched off (for undo): check `isActiveAndEnabled`, not only null. A machine may stand in the shop as good as new: `Mend()` = damage gone, `Fixed()` = back to work. Never `StopCoroutine` a `MheTravel` leg: let it end by its abort.
- Unity ate 11 GB after many recompiles and the game view went black ("Resolving a destination texture that is NULL"): the PC was out of memory, not a game bug. Restart Unity.
- No idle machine parks in a room or in front of a shop (`RoomRules.NoParking`, asked by `MheParking.IsClear`). After a repair the mechanic parks it anywhere on clear floor, never on the nearest: two of them there once shut the way in.
- `MHEOperatorSlot.AcceptsOperator` is false for a switched-off (sold) machine: a driver who got on vanished with it.
- Seen in Play (test save, mechanics hired by command, most breakdowns set by hand): six machines broken in a row all repaired in the shop; 33 hours unattended at 5x with two mechanics on shifts, a breakdown by natural wear and a PM by its date; hand-over at shift end, firing, machine / shop sold (undo too), save + load during a repair, two bays at once, the van with two machines, window and alerts at 16:9 and 4:3 (simulated mouse), HAL block off. No cost in frame time.
- NOT seen: a real mouse, sounds by ear, a mechanic hurt while driving, a load after the parts are paid (the save text was read, `paid=1`), a trailer half unloaded when the only dock stocker breaks, weeks of play, a standalone build.
- Known, left alone: moving a machine by hand calls its outside mechanic off (money back); a limping machine sometimes goes at a quarter speed instead of half.

## 2026-12-24 (late night): UPSTAIRS ROOM IN AN OUTSIDE WALL = ONE WALL, NOT TWO - compiled 0 errors, EditMode 530/530, seen in Play, NOT committed

- Where an upstairs room's wall stands on a wall that runs up (`SecondFloor.RunsUp`), the lower wall ends just under the deck's surface and the room's own wall goes on to the top of the building walls (4.36 m, not 3.3). Heights: `SecondFloorRules.OuterLower / OuterUpper`, set in `RoomService.FitHeights`; worked out, never saved; selling the room gives the wall back.
- Where the outside wall goes on past the room, half a square of it still stands above the deck (`SecondFloorRules.GoesOn`, `RoomWallHeight.Arm`), only while the walls are fully up.
- These upstairs walls are drawn from the ground view too (walls fully up): they are the outside of the building.
- Seen in Play (his quicksave): inside, outside, corners, ground view, half and fully lowered, sell + undo by command. NOT seen: a real mouse, a bathroom upstairs against an outside wall, the roof on.

## 2026-12-24 (night): SECOND FLOOR AGAINST AN OUTSIDE WALL - compiled 0 errors, EditMode 520/520, seen in Play, committed

- The deck has two kinds of edge, picked by the game (same item): in the open = beam + railing; against a wall that runs up past it = floor only, up to the middle of that wall. A ground floor room wall that is the outside of the building keeps its full 9 m under a deck (glass below, solid above), so the old gap above it is gone.
- `SecondFloor.Walled` (deck squares with such a wall on them: no walking, no furniture), `Beside` (such walls next to the deck), `Outdoors`; worked out, never saved, followed through `RoofService.Version`. Rules `SecondFloorRules.OpenSides` / `FloorQuarters` (tested), the cut floor pieces `DeckLook.Floor`.
- New: a deck may be drawn onto plain building walls ($250 a square like the rest; not doors), a building wall may be put up along a deck's edge, and an upstairs room may use the outer wall's squares.
- "Outside" = no roof over it, and off the foundation or the building is closed (`RoomService.OutsideBuilding`): while a building is still open, rooms on its floor keep the lowered walls and railings.
- Seen in Play (his quicksave, decks and one room laid by command): his office block from inside and outside, a plain wall both ways, ground view, walls lowered, a wall taken out and put back, every open square reachable from the ground, save + load in memory. NOT seen: a real mouse, people walking up there after this change, a wall dragged by hand along a deck's edge.

## 2026-12-24 (evening): SECOND FLOOR COLUMNS + bathroom warning fix - compiled 0 errors, EditMode 516/516, seen in Play, committed

- Concrete columns (yellow to 5 ft, white above) under the deck: corners, edges, rows inside, at most 6 squares (7.95 m) apart. `SecondFloor/DeckColumnRules` = where (tested), `DeckColumns` = what counts as free, picture, blocking. Worked out, never saved, free of charge. A taken square moves its column up to 2 squares or leaves it out: none on the dock apron, lanes, in rooms, between racks, beside doors, chargers or a stair's foot. NavMesh obstacle + `MachineClearance.SolidAt` keep people and machines off them. Texture: `python Art/Tools/column_concrete.py`.
- Bathroom warning starts after the floor crew has been on site for 60 game minutes (`BathroomRules.Holding`, `SanitationState.crewMinutes`), never with nobody hired; an old save's false warning is hidden and cleared.
- Gotcha: a mesh that gets more submeshes after it was first drawn keeps being drawn with the old layout: assign a new Mesh.
- Seen in Play (the quicksave, deck laid by command): both floors, a vending machine put on a column's square, save + load in memory, selling the deck, the warning 60 min after a hire. NOT seen: a machine or person going round a column, a room under the deck, a real mouse, days of play.

## 2026-12-24: SECOND FLOOR (deck by the square, two stairs, rooms upstairs) - compiled 0 errors, EditMode 511/511, seen in Play, committed

- Design / plan `docs/superpowers/{specs,plans}/2026-12-24-second-floor*`. Build > Break room & offices: Second Floor Deck ($250 a square, item 1002), Industrial Stair ($12,000, 1003), Spiral Stair ($7,500, 1004). Floor button in the dock (only once a deck exists, never in HAL blocks) switches ground / second floor view. Rooms, vending and decoration may go up; racks, machines and pallets may not.
- A second `PlacementGrid` (`Level` 1, surface at 5.75). `SceneLookup.Grid` = ground, `SceneLookup.On(level)` / `Finalizer(level)` / `Validator(level)`: never find a grid, finalizer or validator with a scene search. Everything on squares needs its level (`PlacedObject.level`, `RoomRecord.level`, `Mess.level`). Distances between people: `SameFloor`, never flat x/z alone.
- Code `Scripts/Building/SecondFloor/`: `SecondFloorRules` (every number, tested), `SecondFloor` (what may go where, laying, selling), `FloorView` (what is drawn and clicked), `DeckLook` (railings), `SecondFloorStair`. Walls: `Rooms/RoomWallHeight` (3.3 m upstairs, 4.3 m under a deck; nothing is squashed). Rebuild the pieces: `SecondFloorSetup.BuildAll()`. Railings, wall heights and stair openings are worked out, never saved.
- The stairs' paint lives in `Models/BlenderFiles/MHE/Stairs_Compilation.blend` (UVs laid out for painting).
- Upstairs things are only not DRAWN from the ground view: a switched-off object leaves the registry and the save.
- Seen in Play: both stairs in all 4 turns walked, a buyer at an upstairs desk, a night shift of 11 people using the upstairs break room while orders were picked and loaded, bathroom, clog, cleaner, plumber, selling with people upstairs, save + load, old saves, HAL start, 16:9 and 4:3. Median frame 28 ms with and without the floor view.
- NOT seen: a real mouse, days of play, an accident / ambulance, HR meeting, romance scene or party upstairs, a standalone build.
- Known: stair rails are yellow, deck rails orange; speech bubbles of people upstairs may show in the ground view; in the second floor view things on the ground cannot be hovered; ceiling lights block a deck on their square.

## 2026-12-24: HEAD 2.0 LOWPOLY + 13 HAIRDOS - compiled 0 errors, seen in Play, committed

- In the game as normal Avatar 2.0 parts. Details, hat rule, eyelid rule, what was not seen: skill `ModularAvatarSystem`, last addendum. Backup of the old master .blend / FBX / parts: `_AvatarBackups/2026-12-24_before_Head_2.0-LowPoly/`.
- Adding parts can change the random look of existing women.

## 2026-12-24: RATS + CONTRACT EXTERMINATOR (round 1 of 3) - compiled, EditMode 447/447, seen in Play, committed

- Design / plan `docs/superpowers/{specs,plans}/2026-12-24-rodents*` (approved). Round 2 = rat phobia, morale, a "BuzzReel" video (-200 reputation), inspector. Round 3 = 1.25 m mother rat after 10 days. Both only after he has played round 1.
- Rats come from old rot or messes, double at 02:00 (max 24), grow with age, nest in pallets at dawn and ruin them (brown sludge; destroy only). Staff > Pest Control: never / monthly / weekly / daily, or send him now. Off in HAL blocks. Saved in `SaveData.pests`.
- Code `Scripts/Gameplay/Pests/`: `PestRules` (every number, tested), `PestService`, `NestFx`, `ExterminatorVisit` (the vending van, painted), `PestUI`; bodies = `RatBehavior` managed mode.
- The "Rat Mesh" NavMeshSurface is INACTIVE in Main.unity; `NavMeshManager.NotifyRatAppeared` switches it on. Without it rats stand frozen.
- Seen in Play (slot 3, rats added and clock jumped by hand): one arriving from rot, breeding, nests, ruined pallets, pallet card, save + load, the window, the van and man, rats hidden by morning. NOT seen: a real mouse, days of real play, nest droppings close up, a monthly or daily contract firing, the van fallback with no road.
- Testing gotcha: jumping days with `RestoreTime` can finish the running player block (writes `Block_N.md` + `player_scoreboard.json`): put them back.

## 2026-12-24: BATHROOMS, CLOGS, FIRST CLEANER (build 1 of 3) - compiled 0 errors, EditMode 440/440, seen in Play, NOT committed

- Design / plan `docs/superpowers/{specs,plans}/2026-12-24-bathrooms*` (approved). Build 2 = full sanitation (carts, brooms, rounds, trash), build 3 = stains, spills, cobwebs, pests: only after he has played build 1. Numbers + simulation: `Shifts_Morale_Traits_Design.md`. Off in HAL blocks.
- Dingy $8,000 / modern $32,000 / executive $128,000 (items 999-1001, pieces 986-998), drag-out rooms like the offices. Floor crew only. No bathroom = 3 days of warning, then people go outside (worse than dingy).
- Code `Scripts/Gameplay/Sanitation/`: `BathroomRules` (every number, tested), `Bathroom` (tiles, stalls), `BathroomService` (visits), `MessService` (all messes, `SaveData.sanitation`; a new kind of dirt = a new `MessKind`), `CleanupService` (sanitation worker, plumber), `MessUI` (card), `ToolHands` (mop, plunger, washing: arms set by code). Rebuild pieces: `Tools > Rooms > Build Bathroom Pieces` with Main.unity open; tiles, graffiti, sounds: `python Art/Tools/bathroom_art.py`.
- The first Hiring Board always has a cleaner now (`EnsureMinimumRole`). Bathrooms are refused on staging lanes (offices are not).
- Test in Play: `BathroomService.GoNow(e)`, `MessService.Clog(bathroom, stall, null)`.
- polyperfect people whose controller is "Controller Overide 3" SQUAT when they stand still (man_butler, man_post, man_plumber); give them "Overide 2".
- Seen in Play (slot 3 + autosave): drag-out with a simulated mouse, all three rooms, 9 of 10 people going by themselves in 164 min, line, washing, shoe shine, clog, spreading, footprints, card by simulated click, sanitation, plumber's visit (arrival time set by hand), going outside, save + load in memory with a clog and a plumber on order, sell + undo, a cleaner hired from the board driving in and punching in.
- NOT seen: a real mouse, a clog or a slip from the roll itself, morale over days, a puddle going out of the door, a room sold with somebody inside, a bathroom sharing a glass office wall, a HAL block, 4:3, a standalone build; sounds not heard by ear.

## 2026-12-24: VENDING MACHINES (snacks, orders, the vending guy) - compiled 0 errors, EditMode 413/413, seen in Play, NOT committed

- Design / plan `docs/superpowers/{specs,plans}/2026-12-24-vending-machines*`. Every machine (ids 80, 81, 976) works by itself: 6 slots of 12, 12 products (junk / okay / good), crew buy at the start of a break. Junk earns more, good food lifts Fun. Window = click a machine or Staff > Vending. Money: income "Vending", expense "Vending Stock" (goods + $40 a visit). Off in HAL blocks. Numbers + simulation: `Shifts_Morale_Traits_Design.md`.
- Code `Scripts/Gameplay/Vending/`: `VendingRules` (every number, tested), `VendingService` (runtime, money, `SaveData.vending`), `VendingMachine` (look, drop, kick, door), `VendingDelivery` (van, vendor, watchers), `VendingVan`, `VendingArt`, `VendingLines`; `BreakActivity.Vending.cs` (the buyer), `UI_UX/VendingUI.cs`.
- Van + hand truck: `Art/Tools/vending_van.py` (Blender, from the ambulance body, which is untouched), then `Tools > Vending > Build Van`. Sounds + icon: `python Art/Tools/vending_fx.py`.
- A place in line is taken on ARRIVAL. The end of a break waits for somebody at the machine (`BreakActivity.Shopping`). A machine gone for 60 s = sold: its paid order is given back.
- FIXED (old bug): people walking to a mug, a chair or a machine on a break went sideways at a quarter of the speed, because `OwnsFacing` stopped `AgentAnimation` from turning them. `BreakActivity.WalkingOver` hands the turning back while they walk.
- Seen in Play (autosave_b): buying from start to finish, line of four, a stuck item and the kick (forced), two whole van visits (order time set by hand), the crowd watching, the window, a simulated click on a machine, save + load in memory with a paid order, red and blue machines, the refund.
- NOT seen: a real mouse, a delivery at its own time, an empty machine, auto reorder firing, days of play, two machines in one visit, a warehouse without a gate, a HAL block, 4:3, a standalone build; the cheer / groan after filling was not caught on screen; sounds not heard by ear.
- Unity crashed once during the test (graphics driver, PC out of memory: 16 GB, many sessions open). Nothing was lost.

## 2026-12-24: LIVING SIDE DOCK (heat, smoke, coins, rainbow) - compiled 0 errors, EditMode 405/405, seen in Play, NOT committed

- Design / plan `docs/superpowers/{specs,plans}/2026-12-24-living-side-dock*`. Cash under $40k / $25k / $15k = red, orange, flames; morale under 45 / 25 = smoke, embers + a wisp across the screen about every 2 min; back over 45 after 1 bad game hour = rain, then rainbow; 75+ = shimmer. ORDER money of $20k / $35k / $50k = coins, bulbs, three corgis (refunds never). Fireman, marshmallows, fireflies. Off in HAL blocks. Menu > Settings > LIVELY DOCK: Full / Calm / Off (PlayerPrefs `Hud.LivelyDock`).
- Code `Scripts/UI_UX/Hud/`: `DockMoodRules` (every number, tested), `DockMood` (reads the game twice a second), `DockMood.Show` (all the drawing), `DockFxLayer` (mesh sheets, never take the mouse). Sounds: `python Art/Tools/dock_fx.py` -> `Resources/DockMood/`.
- Test in Play: `DockMood.Current.Pretend(cash, morale, perfectOrders)` (null, null = back to the real game) and `.Jackpot(amount)`.
- The `Back` sheet is hidden by open widgets: anything that must be seen there has to start at a widget's edge.
- Median frame, Editor: off 29.6 ms, everything burning 29.5, jackpot 30.2.
- Seen in Play (states set by hand; coins also through real `MoneyService` order money): every effect, widgets open and closed, paused, Calm, Off, the Settings button by command, a load (no coins). NOT seen: any of it coming up by itself over days, the 1-hour rule and a real perfect night (rules tested only), a HAL block, 4:3, a real mouse, a standalone build; the sounds not heard by ear.

## 2026-12-24: SUPERVISORS step 4 (grudges, complaints, pranks, quitting over a boss, turnarounds, fights) - compiled 0 errors, EditMode 460/460, seen in Play, committed

- Plan `docs/superpowers/plans/2026-12-24-supervisors-step4.md`, numbers `Shifts_Morale_Traits_Design.md`. `TroubleRules` (every number, tested), `SupervisorTrouble` (hour, midnight, the player's answers, alerts) + `.Pranks` (sign, cushion, pulling a fight apart), `BossTalkUI` = the word with a supervisor (alert, Staff Files, Actions "Talk About Leading"). Saved on `BossOpinion` and `Leadership`; pranks and signs are not saved. The supervisor design is complete.
- `SupervisorRules.Change` also moves the grudge (2x the lost respect). `Leadership.onBest` (a warning) hides bad traits in `SupervisorRules.Has`; a supervisor can end up with NO traits (weakness worked off).
- Seen in Play (slot 3, supervisors hired by command, states set by hand): complaints + alert, the window, a sign put on and worn while walking, the cushion, a fist fight broken up twice, midnight (looking for another job over a boss, a turnaround, an ignored complaint), course (sent home), talks until a trait flipped, warning, save + load, Staff Files.
- NOT seen: any of it starting by itself over days, a supervisor failing to stop a fight or catching a punch, the sign being found, a prank caught with an HR office (called by hand without one), jealous remarks, a real mouse, the sign text after its last size change, 4:3, a HAL block; the cushion sound not heard by ear.

## 2026-12-24: SUPERVISORS step 3 (coaching, praise, lessons, focus, skill = speed) - compiled 0 errors, EditMode 425/425, seen in Play, committed

- Plan `docs/superpowers/plans/2026-12-24-supervisors-step3.md`, numbers `Shifts_Morale_Traits_Design.md`. `CoachRules` = every number (tested), `SupervisorCoaching` = what supervisors start by themselves + the focus (asked by `HrService` before each walk). New `TalkKind`s Praise / Coach / Train never open the card. Focus saved on `lead.focus`, the rest on `EmployeeRecord.taught`. Step 4 = section above.
- `WorkPace.Skill` = hand work only (x0.88 to x1.12: picking, receiving bar, fork lift), 1 in HAL blocks. `EmployeeStatSystem.AddSkill` is the only place people level up.
- FIXED, older faults: `CrewStage` left the last metre of a walk active, so AiNavigation called the person stuck and sent them to a waypoint in the middle of a scene (use `CrewStage.StandStill`); `BreakService.SendDriversBackToMachines` took drivers out of talks and scenes; speech bubbles hung 2 m too high over some people (meshes with a 4 m box).
- Seen in Play (slot 3, supervisors hired by command, some values set by hand): lessons ordered and by themselves (drivers and people on foot), a queue of lessons, overtime cutting a lesson short and going before waiting lessons, praise, coaching (started by command), somebody sent for coffee, focus buttons (shown, not clicked), save + load in a lesson (the lesson is lost, the rest kept). NOT seen: coaching after a mistake they caught themselves, praise not earned, Push / Safety on the floor, faster picking / receiving / forks on screen, a level-up, a real mouse, days of play, 4:3, a HAL block.

## 2026-12-24: SUPERVISORS step 2 (conversations, step-in card) - compiled 0 errors, EditMode 381/381, seen in Play, committed

- Plan `docs/superpowers/plans/2026-12-24-supervisors-step2.md`, numbers + simulation `Shifts_Morale_Traits_Design.md`. `SupervisorTalks` = orders, walking over, talking, outcome; `SupervisorTalkUI` = card on the right. Overtime / Send Home go through `SupervisorTalks.Order` first; `EmployeeOvertimeService.AskStraight` / `SendHomeStraight` = the old way. New Actions "Send Boss: Cheer Up" / "Get Moving". Steps 3 and 4 = sections above.
- The worker is held by `CrewStage`, the supervisor by `SupervisorTalks.IsBoss` (HrService keeps its hands off both). Clips by exact name: `MoodClipLibrary.Exact` ("Talking" also matches "Sitting Talking" with `Named`).
- Seen in Play (slot 3, supervisors hired by command, some moods set by hand): all four orders, yes / blow-up / refusal, all three endings the player can give bar "Back up", no answer, two cards in a row, a bonus charged, waiting for a break and for a driver on a machine, both supervisors leaving on the way, no supervisor, a load in the middle of an order. NOT seen: a real mouse on the card or in the Actions menus, bargaining and "talk them round" on screen, a supervisor and HR wanting the same person, a load with the card open, 4:3, a HAL block, days of play.

## 2026-12-24: SUPERVISORS step 1 (leadership traits, respect, fear) - compiled 0 errors, EditMode 369/369, seen in Play, committed

- Design / plan `docs/superpowers/{specs,plans}/2026-12-24-supervisors*` (approved; big talks = the player steps in). Step 2 = section above. Left: 3 coaching / praise / training + skill changes speed, 4 trouble. Off in HAL blocks.
- `SupervisorRules` (numbers, tested) / `SupervisorLines` / `SupervisorService` (called from `HrService`, which still owns patrols and catching). Saved on `EmployeeRecord.lead` + `.bossOpinions`. Rules + simulation: `Shifts_Morale_Traits_Design.md`.
- Seen in Play (slot 3, two hired by command): pace up in sight and back at once when out of sight, telling-off (by hand), round lines, opinions drifting over hours, Hiring Board, Staff Files (both sides), info card, both fields in the save data. NOT seen: somebody caught by a supervisor by themselves, a small thing let go, the crew's remarks on screen, a real load of a save with opinions, a real mouse, days of play.

## 2026-12-24: PLACEMENT DROP (8 ft fall, slam, bounce, thud, dust) - compiled 0 errors, EditMode 357/357, seen in Play, NOT committed

- Everything placed or moved falls 2.44 m, squashes, bounces three times and locks; a dragged row lands as a wave. Runs on unscaled time (works while paused). Numbers: `Scripts/Building/Placement/DropMotion.cs` (tested); `PlacementDrop.cs` = the show, `PlacementFx.cs` = thud + dust. Sounds and puffs: `python Art/Tools/placement_fx.py` -> `Resources/Placement/`.
- Only the PICTURE falls: the real object stands in its final place from the first frame with `Renderer.forceRenderingOff`, so grid, saves, NavMesh and undo never see it in the air. Loads and silent placements do not drop. Wall-mounted things and people only get thud + dust.
- Offices and cooling units use the same thud + dust (`RoomDropIn.Puff`). Deleting still has the old dust.
- Seen in Play (by command): vending machine, rack, wall, row of 8 chairs, 15 foundations, a move, undo mid-fall, Ultra and Toaster. Median frame time the same with and without. NOT seen: a real mouse, an office or cooling unit landing, a save mid-fall, a really dark scene, a standalone build; sounds not heard by ear.
- Dust brightness = `_BaseColor` 2 in `PlacementDust.mat`; the renderer pivot 0.4 keeps puffs from cutting into the floor.

## 2026-12-24: AMMONIA COOLING part 1 (item 985, Build > Equipment > Cooling Unit) - compiled 0 errors, EditMode 357/357 (with the LTL tests), checked in Play, NOT committed

- Spec / plan `docs/superpowers/{specs,plans}/2026-12-24-ammonia-cooling*`. **Part 2 (ammonia release: explosion, cloud, ambulances, police, firemen, news) only after Mr Savage has played part 1.**
- $75,000 a unit, on the roof of a closed building. Every closed room has its own temperature and setting (30-60 F, starts at 36). 100 kW a unit at full power, $0.42 a kWh, charged hourly to "Utilities" (`FinanceCategory.Utilities`, was the unused "Electricity"). Service $3,000 every 240 running hours; overdue = 10% a day to break down: repair $20,000, or (30%) replace $75,000. At 36 F code dates last twice as long. Off in HAL blocks.
- Code `Scripts/Gameplay/Cooling/`: `CoolingRules` (every number, tested), `CoolingRooms` (closed rooms), `CoolingService` (runtime, money, alerts, `SaveData.cooling`), `CoolingUnit` (look), `CoolingBuildState` (placing, moving), `CoolingCommands`; widget `Hud/CoolingWidget.cs`. Model, item, build menu: `Tools > Cooling > Build Cooling Unit`; colours and pipe labels `python Art/Tools/cooling_atlas.py`.
- Units are NOT grid objects (the grid has one floor): Delete and Move find them with `CoolingUnit.UnderMouse()`, and they are drawn only while `RoofService.Visible`, see-through with their roof piece.
- Seen in Play (closed building of 738 squares, simulated mouse): placing three, refused on top of another, moving, selling, undo / redo, hidden with the roof off or the walls down, see-through when zoomed in, cooling 75 -> 36 F and holding (300 -> 160 kW), the Utilities line, alerts, smoke, repair from start to finish, replace-or-remove, setpoint, all dated stock moved one day after two days, save + load (also mid-repair, after a Play restart, and an old save without cooling). Breakdowns were set by hand. NOT seen: a real mouse, a breakdown that came from the roll itself, two cooled rooms at once, the Service and Replace buttons, turning with R, the small tray version of the widget, a HAL block, 4:3, a standalone build.
- Known: Delete reaches THROUGH the roof (as before): only a cooling unit under the mouse is taken first. About 1 to 2 units hold a 700-square building; three are plenty.
- Testing gotcha: a simulated mouse must be written with `InputState.Change` in `InputSystem.onAfterUpdate`, and pictures taken with `ScreenCapture.CaptureScreenshot`; the MCP screenshot tool draws a frame with the mouse at 0,0.

## 2026-12-24: LTL TRUCKS (short trailer for loads of 12 pallets or less) - compiled 0 errors, EditMode 357/357, seen in Play, NOT committed

- Deliveries and pickups of 12 pallets or less come on `Resources/Prefabs/Truck_LTL` (automatic, HAL blocks too, no price change). Trailer 6.9 m instead of 8.9 (half was too short: Mr Savage had 8 feet put back), one axle of its own at the back, 10 floor spots. A load of 11 or 12 that is nearly all too tall to stack still gets the regular truck: rules in `LtlRules` (tested).
- The prefab is BUILT from the regular truck: after changing `Truck_SavageDev`, run `Tools > Trucks > Rebuild LTL Truck` (`Gameplay/Editor/LtlTruckBuilder.cs`, length = `Cut`). If `Cut` changes, check `LtlRules.FloorSlots` / `FirstColumn` too.
- It keeps the regular slot numbers (columns 1-5, no column 0), so saves and the loader fit. `TruckController.TrailerCut` moves the docked spot and the guard's rear check. Saved as `TruckSnapshot.isLtl`; a truck already in an old save stays regular.
- Seen in Play: gate check with the doors open, back-in, 12 pallets unloaded, a 6-pallet pickup loaded and shipped, save + load at the door. NOT seen: the "(LTL)" text on the truck card, a pickup close to 12 pallets, the side-lot wait, a HAL block, a standalone build.

## 2026-12-24: PLASTIC WRAP ON PALLETS - compiled 0 errors, EditMode 324/324, seen in Play, committed

- Stock wears clear film from the docked trailer on, except in a pick slot. At a pick slot the reach driver steps off, cuts it (right-arm sweep), it peels off, they get back on (about 3.3 s). After the last pick the selector walks two laps round the jack with the film: about 4 s for one pallet, 5.6 s for two. Design `docs/superpowers/specs/2026-12-24-plastic-wrap-design.md`.
- Code `Scripts/Gameplay/Wrap/`: `WrapShape` (film mesh + walking loop, tested), `PalletWrap` (who wears it, checked every second), `WrapActing` / `WrapArms` (quick steps, arm pose); `ReachTruckOperator.Wrap.cs`, `OrderSelectionTaskDriver.Wrap.cs`; shader `Resources/Wrap/PalletWrap.shader` (visibility = `_Clear` + the crease / pull numbers in `frag`).
- The film FOLLOWS the pallet from outside (`PalletWraps` root): a mesh under a pallet would count as its height. Stock film is not saved (worked out from where it stands); picked pallets save `OutboundPalletSnapshot.wrapped`.
- Frame time at 65 wrapped pallets, Editor: no difference with and without (about 30 ms both).
- Seen in Play (slot 3 save): reserve and pick slots, one restock cut, wraps of one pallet, save + load. The two-pallet lap was seen with a copied pallet put on the jack by hand. NOT seen: the slightly slower arm sweep after its last change, a pallet straight from the dock to a pick slot, inbound trailers, a job torn down while the driver stands beside the truck, a standalone build, a HAL block.

## 2026-12-24: NEW CASE ART (all 50 items + the loose build-menu cases) - compiled 0 errors, EditMode 317/317, seen in Play, committed

- Every case is painted by code: about 60% tan (32 of 50), the rest grey / white / grayish yellow, coloured tape, item picture big on the sides, some white packing labels, stencils (FRAGILE, NOT A CHAIR...). Sizes and stacking unchanged. The look follows from the item number, so it is always the same.
- Rebuild after changing the art, a picture or an item: `Tools > Cases > Rebuild All Cases` (about 10 s). Code `Scripts/Gameplay/Cases/` (`CaseLook` = colours and choices, `CaseArt` = layouts, `CaseCanvas` = painter, `CaseModel` = mesh + material), `Gameplay/Editor/CaseArtBuilder.cs`. Stickers and letters: `python Art/Tools/case_stamps.py`, then rebuild.
- All cases share ONE material and texture (`Resources/Cases/CaseAtlas`). Never give a case its own material: sharing is what cut the draw calls (stress test 5075 -> 2700). Player-made items (Item Creator) get their own `_Own` mesh / picture / material and the rebuild leaves them alone.
- Frame time before -> after, Editor, save slot 3 (median ms): Ultra normal 29.5 -> 30.5, close 32.9 -> 30.9; Good 11.4 -> 12.0, 13.4 -> 13.0; Toaster 9.9 -> 10.7, 10.9 -> 11.1 (second run); with 200 extra pallets 31.0 -> 28.9 / 13.6 -> 11.9 / 13.6 -> 12.5. So about the same normally, a little faster when full.
- Seen in Play: racks and pallets close and at normal zoom, loose cases, rot on the new cases, ghost look and back, the Item Creator preview. NOT seen: a real mouse in the Item Creator, a case in a worker's hands, a standalone build, the redrawn corgi mark in Play.
- Known: the Item Creator preview is blurry (pallet too). Popcorn 122495, Bread 193587, Cereal 304759, Crackers 615873 have a box that differs from the item's stated size (left as it was). About 155 old materials in `Cases/Materials` and `Cs_102435_Mustard` are unused (not deleted). Build-menu pictures of the loose cases show the old look; `Cardboard` / `Cardboard2` were not redone.
- Gotcha: a Play run can write `ProjectSettings/TimeManager.asset` (time scale 0). Put it back before a commit.

## 2026-12-23: CODE DATES, ROT AND THE DUMPSTER - compiled 0 errors, EditMode 304/304, checked in Play on a save with crew, committed

- Stock turns 3 to 7 days (random, `SpoilageRules`) after it comes in, in a rack or a pick slot; old saves start counting at first load. Rotten = cloud, flies, slime, no picking / shipping, rats, green workers who lose morale (max 15 a day). Off in HAL blocks. Spec / plan `docs/superpowers/{specs,plans}/2026-12-23-code-dates-dumpster*`.
- Code: `SpoilageService` (dates, turning, alerts), `RotFx`, `Nausea`, `Gameplay/Waste/` (`WasteRules` tested, `WasteService` = state + jobs, `Dumpster`, `WasteTruck`, `WasteUI`), `ReachTruckOperator.Dump.cs` (`WorkTaskType.Dump`). Saved in `SaveData.waste`.
- Dumpster = Dock > Dumpster: $5,000 once (GL "Garbage"), 10 pallets, that door is out of use until it is hauled away. Goods are not charged twice: "Goods Thrown Out" in the Money report is information only.
- FIXED while testing: the flatbed's back wheels flew off. All wheels of `Truck_SavageDev` have their pivot at the truck's origin: turn them about the mesh centre (`RotateAround`), never `Rotate`.
- Seen in Play: rot in racks and pick faces, delivery, 9 pallets thrown out (rack, pick face, lane), pickup and the door free again, card, window, alert, report row, green workers and their recovery, one rat, two save + loads (part-full box; a truck with a rotten pallet on its forks). Pallets were made to turn by setting their date back by hand.
- NOT seen: a real mouse on the buttons, stock turning by itself over days, the day-before warning, the 10th pallet, a job for a rotten pallet with no dumpster, 4:3.
- FIXED 2026-12-24 (Mr Savage could not order: recurring holds, not drawn on the Scheduler, sat on every door): only trucks due within 12 h count. They are moved to another door (same time, else the nearest open time that day), and later ones are moved when they get that close (`DoorClearing`, tested; `DockScheduleService.ClearDoor`). EditMode 311/311, the move seen in Play..
- Test save: slot 3 "ROT TEST" (10 pallets turn at midnight).
- Known: Broker pallets keep their own 4-day date; stock claimed by a job or already order freight does not turn; deleting a door with a dumpster loses the $5,000; the waste truck and freight trucks do not see each other at the gate; a trip under way starts over after a load.

## 2026-12-23: DRAG-OUT HR OFFICE + BREAK ROOM, HR INTERCOM - compiled 0 errors, EditMode 291/291, checked in Play by command, committed

- HR Office (item 943, from 6x6) and Break Room (item 941, from 7x6) are drawn like the Buyer's Office, window walls included. Contents, prices, limits: `docs/superpowers/plans/2026-12-23-drag-hr-break-rooms.md`.
- Intercom: `Intercom.Say(clip)` (`1. FSM/Core/Managers/Intercom.cs`), one at a time, others queue. Clips `Resources/Audio/`: `HrIntercom` (person sets off to HR), `GmDonuts` / `GmPizza` (treat bought), `GmLoadersBehind` / `GmSelectorsBehind` (truck within 60 min of its deadline: 50% once per truck and crew, 90 s apart, `HudAlertsRuntime.CallBehind`).
- The clips are Mr Savage's recordings (`Audio/*.m4a`) with a loudspeaker effect; the two "behind" ones are also slowed, pitch kept (factor 1.524 selectors, 1.6 loaders). He liked the HR one. Unity cannot import m4a: convert to WAV, then filter (`Audio/Tools/pa_voice.py in.wav out.wav [2.0 = half speed]`: band 450-3400 Hz, peak at 1.7 kHz, tanh overdrive, slaps at 93 / 171 / 287 ms, comb reverb).
- Seen: both rooms built, window walls, sell + undo, save + load, the announcement playing. NOT seen: a real mouse drag, an HR meeting or a break inside the new rooms, moving single pieces; the sound not heard by ear.

## 2026-12-23: DRAG-OUT BUYER'S OFFICE (item 942) - compiled 0 errors, EditMode 257/257, checked in Play with simulated mouse, NOT committed

- Spec / plan `docs/superpowers/{specs,plans}/2026-12-23-drag-offices*`. Code `Scripts/Building/Rooms/`: `RoomRules` (all rules + prices, tested), `RoomBuildState` (drag, door, chair, desk, 2 plants; also carries extras and moves), `RoomService` (records, one `BuyerOffice` per chair + desk), `BuildRoomCommand` (build / sell / edit), `RoomDropIn`, `RoomBuildUI` (flag + price). Pieces 965-973 come from `RoomPieceBuilder`. Saved in `SaveData.rooms` + `storedOfficeExtras`.
- Nothing is charged before the last plant. Extras (chair + desk $2,500, cooler $500, rug $300, plant $150) are in Build > Break room & offices, inside an office only. Delete: extra = stored (free to place again), anything else = "Sell the whole office?". Offices sharing a wall sell in reverse order. Roomy office = up to +MaxMorale on Appreciated (never stored in the feeling).
- Loading a game now CLEARS undo / redo (old commands duplicated things). Dock doors are refused on a wall an office uses.
- With walls fully lowered a click passes through walls: sell by clicking furniture, or raise the walls.
- Old fixed offices in saves still work. HR Office and Break Room are still the fixed ones: next, each with its own short plan.
- Ghost colours (same day): what is on the mouse = baby blue, already placed = faded green, red = not here. The wall under the door in hand is hidden.
- The build panel slides behind the dock at once when an item to place is picked (2026-12-27); with a tool (Move, Delete) when the mouse leaves it; rest on the "Build menu" tab (not while dragging), press BUILD / B, or click it to bring it back. Rules `Hud/BuildPanelTuck.cs` (tested), slide `DepartmentDockLayout.TuckBuild`.
- FIXED (same day): a wall meeting a wall that runs east-west got its T turned 180 degrees (build mode and offices alike), leaving a gap. `WallTeeRotationTests`. Ts already placed that way stay until rebuilt; selling an office straightens them.
- Dust puff where each office piece lands (same day): `Building/DustPuff.cs`, shared with the roof, soft round specks (they were hard squares).
- Window walls (same day, Mr Savage's rule): a plain building wall on an office side that faces outdoors (no roof beyond it) becomes the office's half-glass wall, never at corners; solid again when the office is sold or undone. `RoomRules.WindowSquares` (tested), `RoomService.SyncWindows`, originals saved in `SaveData.officeWindows`; older offices get windows on load. Only re-checked when an office comes, goes or loads: extending the building past a window leaves it until then.
- NOT seen: a real mouse, 4:3 screens, two buyers working in one office at the same time. Known: an extra can be put on a square where someone stands.

## 2026-12-23: 1x1 FOUNDATION (item 964, Build > Grounds) - compiled 0 errors, checked in Play on an old save, NOT committed

- $28 + the usual $85 floor tile per square, no hourly cost. Click = one, drag = filled rectangle.
- FIXED (old bugs, the 2x2 had them too): a slab laid over asphalt could not be deleted or moved (the asphalt under it counted as "on it" / was picked up instead); cancelling a move left the slab's floor tiles off the grid, so a save lost them.
- Move is press, drag, release. A simulated click-then-click test proves nothing.
- Delete works top down: a swipe over a slab on asphalt takes the slab only, the next swipe the asphalt. The four recent-build quads no longer open the build menu (item goes on the mouse; an open menu stays open).
- Painting 20x20 squares took 0.85 s; ledge links then rebuild in about 0.5 s (648 foundations): `DockLedgeSetup` compares every pair, watch it if huge floors get common.

## 2026-12-23: PALLET CARD (click a stock pallet) - compiled 0 errors, EditMode 200/200, checked in Play on an old save, NOT committed

- Look A, picked by Mr Savage: the pallet's own label (item art on a pallet, vendor badge, rubber-stamp status, here -> going to, order strip, barcode). `UI_UX/PalletCard.cs` = drawing + live facts (4x a second), `UI_UX/PalletCardText.cs` = all the wording (tested). Opened from `PlacementStateMachine.HandleIdleHover`; one card at a time. Order freight keeps `OrderPalletCard`, Ctrl+click keeps the Pallet Builder; the hover box hides while the card is open.
- NEW saved field: who supplied a pallet (`PalletMasterRecord.VendorId`, `PalletSnapshot.vendorId`), stamped in `TrailerOffloadController` when it comes off the truck. Older pallets say "Not recorded".
- FIXED: a pallet a reach truck had just racked read IN TRANSIT until the next load (it goes under the scene folder "Inventory"). Use `PalletLifecycleResolver.IsAtRest` for stock pallets; `IsOnFloorTransform` still does not know that folder.
- Seen in Play with simulated mouse and keys: rack, lane with a live putaway, on the forks, not received, reserved for an order (that job was made by hand), item without art (picture taken off for the test), a real truck's vendor, save + load, X / Esc / Tab / same pallet / elsewhere. Also seen: the switch to the order card once a pick makes the pallet order freight, and "In stock" right after racking. NOT seen: his own mouse, dragging the card, 4:3.

## 2026-12-23 (late): HR, WRITE-UPS, FIRING CROWDS, ROMANCE - all 4 steps built, compiled 0 errors, EditMode 193/193, checked in Play, NOT committed

- Design (approved: "Just build everything"): `docs/superpowers/specs/2026-12-23-hr-discipline-romance-design.md`. Numbers + simulation: `Shifts_Morale_Traits_Design.md`. All off in HAL blocks. Unions stay parked. The TUTORIAL has to explain it (Mr Savage).
- HR: `HrRules` (tested) / `HrLines` / `HrService` (+ `.Meeting`) / `HrMeetingUI`, HR Office placeable id 943 (Build > Break room & offices; rebuild with `Tools > Back Office > Build HR Office`). Needs the office, an HR person and (to catch people) a Supervisor; without them nothing happens. Per person `EmployeeRecord.hr`, company `SaveData.hr` (`HrState`, romances too).
- `CrewStage` = people joining a scene (step off the machine, walk, look, clips, lines, back to work). Use it for any new scene; `IsHeld` keeps work off them, `Leave` gives them back.
- Firing: `FiringCrowd`; the fired person packs up until the crowd is there (5 to 25 s), then walks out. Cheers / watches / angry / protests by likability.
- Romance: `RomanceRules` (tested) / `RomanceLines` / `RomanceService` (+ `.Scenes`) / `WeddingSet`. Test in Play: `RomanceService.Test(0 tryst, 1 yelling, 2 fists, 3 shooting, 4 wedding, a, b, jealous)`. A shooting needs the victim's parked car, else it is a fist fight.
- One small write-up per day (my addition, `HrState.smallDay`): the second one that day is only "Hey. Knock it off."
- Seen in Play: meetings with all three answers, a wedding from start to married, a fist fight with a broken nose, a shooting (ambulance came, shooter gone), a tryst behind a trailer, cheering and protesting crowds, a couple arriving in one car, save + load with open sheets and romances, HR file in Staff Files. All romance scenes were started by hand. NOT seen: a romance growing by itself over days, a real mouse click on the meeting buttons, placing the office by hand, the couple going home in one car, 4:3.
- Testing gotchas: a test session in Play can write `autosave_a` (back up `Assets/_Saves` first, it happened here and was put back). Scripts can be locked for some seconds after leaving Play: retry the write.

## 2026-12-23 (night): RUDER CREW, crumpled survey forms, flirting - compiled 0 errors, EditMode 182/182, seen in Play, NOT committed

- Mr Savage wants warehouse humour: swearing and innuendo are fine in crew lines. `SurveyLines` 167, `RemarkLines` 186.
- Forms: `SurveyUI.DrawPaper` = low-poly crumpled sheet as a flat-shaded mesh (angrier = rougher), `SurveyDoodles` = pen drawings as text (a new one = one line), pen colours, scribbles, coffee rings. All from the form's own seed, nothing extra saved.
- `FlirtLines`: about 1 in 3 people (fixed by their guid) flirt with the nearest coworker, who answers 3 s later; whether a pair clicks is fixed too. Talk only, no effect on the numbers.
- Break room walls in a BUILD: no fault expected (checked 2026-12-27 in code and on the prefabs, NOT in a real build). `Breakroom_Compilation.blend` still has Read/Write off, but the walls do not block through their meshes: `BuildingData.WalkInRoomObstacles` puts a carving box on each wall of the old one-piece room, and the drag-out room uses the office wall pieces with boxes of their own. Read/Write is not needed. (This note used to say people could walk through them.)

## 2026-12-23 (end of day): THE SURVEY (step 4, the last step of the morale design) - compiled 0 errors, EditMode 180/180, checked in Play on an old save, NOT committed

- `SurveyRules` / `SurveyLines` / `SurveyService` / `SurveyUI` = Staff > Survey, saved in `SaveData.survey` + `EmployeeRecord.surveyTalk`. Rules + simulation: `Shifts_Morale_Traits_Design.md`. HR has a job now. The score moves `HiringService.Cap`, refill speed and applicants' experience. Off in HAL blocks.
- Handwriting = `Resource_Fonts/Grandstander-Medium.ttf` (OFL), only on the forms. A dock tray with more than 6 cards uses narrower ones.
- Seen in Play: an HR person hired from the board, the offer, the forms through a real midnight and 07:00, all four answers, right and wrong guesses, a page turned, promise kept / broken, the lying form, save + load, applicants at score 75 / 44 / 20. Also the first accident that came from the roll itself (medium, exhausted crew). NOT seen: a real mouse click on the forms, a second survey by itself after 7 days, 4:3 screens.
- Test gotcha: check `EditorApplication.isPlaying` in every `execute_code` meant for Play. A failed compile keeps Unity out of Play and the calls then run on the open scene.

## 2026-12-23 (last): REMARKS AND TREATS (step 3 of the morale design) - compiled 0 errors, EditMode 173/173, checked in Play on an old save, NOT committed

- `RemarkLines` (all the lines) / `CrewRemarks` (when); `TreatRules` / `TreatService` / `TreatsUI` = Staff > Treats, saved in `SaveData.treats`, money line `FinanceCategory.CrewTreats`, new `BreakKind.Pizza`, icon `bar_treats.png`. Rules + simulation: `Shifts_Morale_Traits_Design.md`. Off in HAL blocks.
- Speech bubbles wrap long lines and hide while a widget or window is over them (`UIInputGuard.IsCovered`).
- FIXED: the top bar's "Today" was always one change behind: `MoneyService` raised its events before adding to today's totals.
- Seen in Play: buying all three, the money, 16 people called to pizza, eating / dancing / mugs back, repeats shown in the window, save + load, remarks by mood, the Staff menu. NOT seen: a real mouse click on the buttons, a week of natural remarks, pizza with shift schedules, 4:3 screens.

## 2026-12-23 (later): RAISES AND QUITTING (step 2 of the morale design) - compiled 0 errors, EditMode 165/165, checked in Play on an old save, NOT committed

- `JobTalkRules` (tested) / `JobTalkService` / `JobTalkUI`, saved in `EmployeeRecord.jobTalk`. Rules + simulation: `Shifts_Morale_Traits_Design.md`. Off in HAL blocks.
- HUD alerts can open a window now: `HudAlerts.Keep(..., click, clickHint)`.
- Seen in Play (days pushed on by hand): the three alerts, the asking window, "Ask me in 3 days" pressed, the promise falling due and broken, a raise cancelling a notice, save + load in between, a quitter finishing the job and leaving, a guard quitting. NOT seen: real midnights over a week, a quitter driving off in their own car, a click on an alert card, the notice and offer windows on screen.

## 2026-12-23: FIVE FEELINGS drive morale (step 1 of the morale design) - compiled 0 errors, EditMode 153/153, checked in Play on an old save, NOT committed

- Design `docs/superpowers/specs/2026-12-23-morale-survey-design.md`. All four steps are built.
- Morale drifts toward the average of Safe / Paid / Schedule / Appreciated / Fun instead of toward 50. `MoraleRules` = numbers (tested), `EmployeeFeelings` = runtime + the texts, `EmployeeRecord.feelings` = saved. Off in HAL blocks (old rule there). Rules table + simulation: `Shifts_Morale_Traits_Design.md`.
- Seen in Play: `autosave_b` loads with everyone's morale unchanged; an order, an accident, a midnight and a save + load (all triggered by hand) moved and kept the numbers; Staff Files bars and the info card line. NOT seen: a week of real play, the tooltips with a mouse, coffee / party / backlog / send-home hooks firing.

## 2026-12-23: recent-builds quad beside BUILD in the dock - compiled 0 errors, EditMode 135/135, checked in Play at 16:9 and 4:3, NOT committed

- Four quarter buttons = last four items PLACED (top left newest, then right, then the row below); a listed item moves to the front. `Hud/RecentBuilds.cs` (ids in PlayerPrefs `BuildCatalog.Recent`, tested by `RecentBuildsTests`), recorded only in `BuildState` (so HAL, loads, Move and undo / redo do not count). Drawn by `DepartmentDockLayout` (`Quad` width per dock density); a click = `BuildMenuUI.PickRecent` = enter build + `BuildCatalogTray.ShowPicked` + the card pick.
- Two tool quads sit to its right (same day): Move / Delete / Undo / Redo, then Raise / Lower / Roof / corgi. They call `BuildMenuUI.RunTool`, the same path as the build bar tool row, work outside build mode, and MOVE / DELETE / ROOF are lit while on. Clicked every quarter in Play.
- 2026-12-23 (evening): the red X is gone (Mr Savage), its quarter is a CORGI (`tool_corgi.png`) = `DepartmentDockLayout.PressCorgi`: the Dev cards + the Dev Console, works without the dev overlay and does not switch it on; again = closes both. Dropping a held item is Esc or right-click. Compiled 0 errors, EditMode 200/200, clicked in Play at 16:9 with simulated mouse events, committed. Testing gotcha: wait for the loading screen to go (about 50 s after Play) before clicking, a load closes windows.
- A right-click anywhere on the build menu (buttons included) closes it, same as pressing Build again: `DepartmentDockLayout.CloseBuildOnRightClick` (trickle-down on the build slot, closes on release, so the button under it never fires). Hint reads "Right-click to close this menu  ·  Esc to cancel build". Esc itself unchanged. Checked in Play.
- Simulated input is dropped while the Unity window is unfocused; set `InputSystem.settings.backgroundBehavior = IgnoreFocus` for the test run and put it back.
- Testing gotcha: `MouseState.WithButton` changes the struct it is called on; use a copy for the press or the release never goes out.

## 2026-12-22 (night): lowered shipping doors level with the walls - compiled 0 errors, EditMode 131/131, seen in Play, NOT committed

- `WallVisibilityManager` measured a wall's top with hidden renderers included; the ShippingDoor's invisible TruckPivot spheres are 25 cm higher, so doors dropped 25 cm too far. Now `VisibleTopY` (visible parts only). All wall pieces measured equal at Full 10.112 / Mid 6.611 / Lowered 3.110.

## 2026-12-22 (night, last): ACCIDENTS happen on the floor - compiled 0 errors, EditMode 129/129, watched in Play, NOT committed

- One roll per hour worked (`AccidentRules.HourWorked` + `ChancePerHour`; a skipped night never rolls). A hit marks the person: no new work, the job in hand is finished, then they fall. Scene code = `AccidentService.Scene.cs`; `HurtBody` takes over the body (fall clips `Tripping` / `Fall Flat` keep their last pose, so no lying clip is needed) and gives it back. `AccidentService.IsHeld` gates new work, `IsDown` takes them out of the floor crew.
- Small ($500): limps to the break room for 30 min, alert only. Medium ($2,500): camera + pause + window, limps to the car, 2 days. Serious ($10,000): same window, stays down for the ambulance, 4 days. Lost limb ($25,000): ambulance, half never return, else 10 days. Death ($150,000). Money line "Medical", charged when the window is closed (so the out-of-cash prompt never comes first).
- Injury and cause always belong together: `AccidentInjuries.All` (one line per way to get hurt, picked by what is around: own machine, rack, coworker driving close by, who is then named). Food poisoning has its own roll per break (`AccidentService.Rested`), not the risk gauge.
- Gone for good = `EmployeeRecord.injuryFate` (saved). `AccidentService.LeaveForGood` moves them to the former staff (`Deceased` / new `MedicallyRetired`) once they and their car are off the property. `Recover` and Let go refuse them. Up to 2 free people on foot come and stand with them. Back at work = morale up and a 15 min party (waits up to an hour for company).
- The camera aims beside the window and looks down at 74 degrees (`ZoomOnto(..., minPitch)`), otherwise the window or the racks hide them. ConfirmationModal's message is Work Sans now.
- Test: `Tools > Employees > Test Accident` (all sizes + food poisoning) in Play.
- Seen in Play: all three, on foot and off a reach truck, helpers, limp, home by car, recovery -> drives in -> party; save + load while down (person is at home). All were triggered by hand. NOT seen: one that came from the roll itself, a 3-day block, trucks at the gate at the same time, people without a car.
- Simulated (rules only, not the game), per person per 5-day week: normal 8 h days 0; 4 h overtime a day with breaks 0.15; the same at 90 fatigue with no breaks about 5, coffee hardly helps. If that is too harsh, change `ChancePerHour` / `HourGain`.
- Rule: someone who just stepped off a machine must fall AWAY from it (machines are not in the NavMesh, so `LieRoom` sees free floor there).

## 2026-12-22 (late night): AMBULANCE picks up injured workers - compiled 0 errors, EditMode 116/116, watched in Play, NOT committed

- Trigger = `EmployeeLifecycleService.OnInjured` -> `AmbulanceService`: finish the job, lie down (`BreakActivity.LieHurt`), ambulance in (`EmployeeCar.EmergencyRun`), two paramedics + stretcher, out, then `ShiftDutyService.SendHomeInjured` (home until recovered, then drives in as usual). Off in HAL blocks. Limit 60 game min, then taken home without the scene. Only SERIOUS accidents (and injuries set by other code) use it. Test: `Tools > Employees > Test Accident > Serious` in Play.
- Prefab `_Project/Resources/Prefabs/Ambulance.prefab`; parts FBX, palette texture (was packed inside the .blend, so Unity never got it), lamp + stretcher materials in `_Project/Models/Ambulance/`. Mr Savage's own .blend / FBX are untouched. Strobe, siren (synthesised, `Audio/SoundClips/AmbulanceSiren.wav`), wheels = `AmbulanceVehicle`.
- Seen in Play: two full pickups, a save + load during one (person is at home), recovery -> drives back in and punches in. Not seen: a person hurt while driving a machine carried all the way out, trucks at the gate at the same time, the 60 min fallback; the siren was not judged by ear.
- Known: paramedics and stretcher walk through machines / chairs in their way. The model has red crosses (a protected symbol): change before release.
- Rule: a pose set in LateUpdate needs the Animator on AlwaysAnimate; an off-screen one writes the raw clip pose for a frame when it comes into view.

## 2026-12-22 (night): RISK gauge, coffee, lie-down - compiled 0 errors, EditMode 114/114, checked in Play, committed

- `EmployeeRecord.accidentRisk` (0-100) + `coffeesThisShift`. Numbers in `AccidentRules` (tested), runtime in `AccidentService` (floor crew only, off in HAL blocks). The accidents: section above.
- Fills per minute worked (not while driving in, at the time clock, resting). Down: break 25, coffee 15 / 8 / 0, lie-down 50, going home 60, a whole day off = 0 (`DayEnded`, called from `ShiftDutyService.OnNewDay`). Missed break +5.
- Actions menus (info card, Roster): "Get a Coffee", "Lie Down (1 h)" -> `AccidentService.TryAction` -> `BreakService.SendOnBreak(e, BreakKind, out why)`. RISK bar (live) on info card, Roster, Staff Files, hover card; alerts at 70 (amber) and 90 (red) in `HudAlertsRuntime`.
- The cards now also say when someone is on a break / coming in / leaving (`BreakService.Describe ?? ShiftDutyService.Describe`).
- Seen in Play: filling, coffee -15 then -8, break -25, lie-down -50, lying pose held, going home -60, both alerts, break / duty texts, info card, Roster, Staff Files; both fields are in the save data. NOT seen: a real load of a save with risk in it, the third coffee.
- FIXED (EditMode 105/105): new hires jammed at the shipping door by the break room (30 to 100+ game minutes). The ShippingDoor prefab keeps the NavMesh block for its LEFT FRAME on the rolling panel (`Door.001`, two RollupDoorControllers share it). While the panel moved the block stopped carving, so paths cut through the frame, but it still held people back, and a worker standing there kept the door moving. `RollupDoorController.PinObstacle` moves the block to a still object `DoorFrameNavBlock`. Five hires then walked straight through and punched in 08:35-08:56. Rule: never put a carving obstacle for a fixed thing on a part that moves.
- SAFETY is a tag now, not a bar (Mr Savage): `AccidentRules.CareTag` = "Careless" under 40, "Careful" from 75, nothing between; only for floor jobs (`BreakService.IsFloorRole`). Shown on the Hiring Board, info card (role line), hover card (LVL line), Roster chip, Staff Files > Personality. The stat (`record.safety`) still scales how fast risk fills. The "Safety First" strength now sets it to 80-95 when the applicant is made (strengths are not kept after hiring), never together with "Cuts Corners". Morale widget: "Highest risk" replaced the Safety meter.
- Lying down: the "Laying Idle" clip imports UPRIGHT and 1.2 m up (so do the other lying clips: Sleeping Idle, Laying Breathless, Fallen Idle). `BreakActivity.LayOnFloor` tips the body onto its back and sets it on the floor; foot IK must be off for it (`MoodClipPlayer.Play(footIK: false)`). `BreakRoom.TryTakeFloorSpot` picks the clearest floor, 2 m+ from the time clock. Task 4 (the hurt person on the floor) needs the same treatment. Check poses with a screenshot: the clip name and weight looked right while the body floated.
- The one "no progress toward task target ... 23 m short, path PathComplete" per person on that walk is a false alarm: the route loops round the building; they never stop.

## 2026-12-22 (evening): FPS on the top bar, "Time:" gone from the clock - compiled 0 errors, seen in Play at 16:9 and 4:3, committed

- `TopBarUI.BuildFps` / `TickFps`: last box on the right, after MENU, always on, fixed 104 px wide, half-second average on unscaled time (also right while paused). Green 60+, yellow 30+, red below. The dev overlay FPS card (`DevHudWindow`) is unchanged.
- Dock badges: Dock = orders not booked on a door yet; Work = `WorkQueuePanel.LiveWorkCount()`: the rows of the Work Queue window from Open up to Loading (no Loaded / cancelled / no-stock, column filters ignored). Window and badge share `ListedTasks` / `ListedOrders` / `OrderRowPlan`, so change row rules there. Unreleased orders do not count (Mr Savage). Checked in Play: 0 with an empty queue, 2 after releasing two orders, still 2 with one being picked, 1 with one Loaded (last two states forced by hand).

## 2026-12-22: left SIDE DOCK with slide-out widgets - compiled 0 errors, EditMode 72/72, checked in Play at 16:9 and 4:3, committed

- What: a strip on the left edge (`Hud/SideDock.cs`, style `Resources/UI/SideDock.uss`) with one tab per widget: Doors, Schedule, Shifts, Morale, Message log. Click a tab = slides in / out; the top button = all in / out (`GameAction.SideWidgets` has no default key since 2026-12-22: Q turns the camera). Esc: closes the build menu but keeps an item being placed / moved on the mouse (`BuildMenuUI.CloseBuildMenu`; Delete is put away), the next Esc or any right click drops it to Idle, then Esc = pause menu. TopBarUI and PlacementStateMachine both read Esc in either order: `ClosedByEscapeFrame` / `OwnsEscape` keep one press to one step. Drag a widget or its tab up / down to reorder, right to take it into the game, onto the bottom bar to dock it there, and any card back onto the strip.
- One card class for all of it: `DockableHudCard` now has `Place` (Floating / Tray / Side), `Side` (a `HudSideInfo`: title, icon, heights, status, full window) and `ApplyPlace`. Saved in PlayerPrefs `<key>_Place`, `_SideOrder`, `_SideY`, `_SideOpen`. `SideDockLayout` = pure height / position maths (tested): widgets shrink to their minimum to fit, then the longest-open one closes.
- New widget = subclass `HudWidget` (`Collect` always runs, for the tab number; `Refresh` only while on screen; `Build(place)`) + one line in `BuildMenuUI.BuildSideDock`. Floating cards share `HudCardHeader`. Drawn icons: `HudIcon` (the morale face follows the score), `HudGlyph`.
- The DOORS board of phase 2 is gone (`HudPhase2View` = alerts only). The old log title bar is hidden; its floating size is 420 x 380. Roster, Hiring, Staff files, New item and the employee card now open at x = 476, beside the widgets; the Roster is shorter so the Staff tray stays visible.
- Build mode on a narrow (4:3) screen: the widgets wait behind the strip (`_squeezed`), saved state untouched.
- Dragging gotcha: start-of-drag moves must be followed on the PANEL (`SideDock.Listen`), not the frame: a quick flick leaves the frame before the 6 px threshold and the drag was lost.
- FIXED later the same day (compiled 0 errors, EditMode 72/72, checked in Play with real Input System mouse events, committed): after the 6 px threshold the frame CAPTURES the pointer, and then ONLY the frame gets move / up events (panel listeners heard 0), so the first real drag never ended, the capture stayed, every HUD click was swallowed and `EventSystem.IsPointerOverGameObject()` was true everywhere (no camera orbit). The frame now has its own move / up handlers, `EndFrameDrag` always releases the capture, `Close(slot)` ends a drag first. Rule: listen for move / up on the element that captures, and release on every way out. Test drags with `InputSystem.QueueStateEvent(Mouse.current, MouseState)`, not hand-made PointerEvents.
- `UIInputGuard` now also says "over UI" when `BuildMenuUI.IsPointerOverBuildMenu` is true (strip, open widgets, floating cards).
- Checked with synthetic pointer events, real docked trucks (waiting to unload) and a hired crew. Not seen: a trailer being picked / loaded / unloaded in the Doors widget (progress bar, READY, LATE), the morale trend over a day, more than 3 doors, a real mouse, the sounds.

## 2026-12-21 (late night): leftover fonts + bottom bar fit - compiled 0 errors, checked in Play at 16:9 and 4:3, committed

- Lilita One is gone from the in-game windows, popups and toasts (20 code files + 9 USS + HUD.uxml now use `ReadableFont` / `resource("Resource_Fonts/WorkSans-Bold")`). Kept on purpose: AOD, the scheduler BACKFILL stamp, the door number on truck cards (all asked for earlier), main menu + loading screen. HAL keeps Orbitron. Reports, message log, dock schedule and dev cards had the Unity default font: Work Sans now. Later the same night (Mr Savage: "Switch them") Nunito Sans went too: Contracts, Scheduler, Shifts (`StaffUIKit`), Negotiation, Save/Load and the main menu's Resume Shift popup use `ReadableFont`; only the AOD still loads Nunito. Its fake-bold outlines were removed. Work Sans is wider: the recurring-order card (body 296, stats 16 px), Scheduler pool tiles (250) and QUICKSAVE label (122) got more room. The Save/Load window now draws above the HUD (`UILayers.WindowAboveHud + 1`, solid panel): the bottom bar used to cover its last slot.
- Never put `FontStyle.Bold` on top of a Work Sans face (smudged): `ReadableFont.Apply(el, bold, size)`.
- `BuildMenuUI.FitTray` (4x a second): the dock has 3 sizes (`DepartmentDockLayout.Sizes`, the only source of its width; the USS widths are overridden) and takes the roomiest that leaves the docked cards on screen; then the log narrows (544 -> 320); then the side cards are cut off at the dock. Only 4:3 + dev overlay reaches that last step.
- Docked log: FEED/ALL sits under A- / A+, so text no longer runs under it. DOORS board also slides away while a report window is open. The `[PlaytestBot]` status line shows only with the dev overlay. On-screen hints name the dock path ("Staff > Hiring") instead of the old number keys.
- Not seen in Play: dialogs (release trailer, ready to close, bankruptcy), speech bubbles, truck / pallet cards, shipped fanfare.
- Editing gotcha: a JS regex `^\s*` with /m matches between \r and \n and leaves a lone \r; Git then shows the whole file as changed. Check `git diff --stat` after a scripted edit.

## 2026-12-21 (late night): Work Sans on the whole top bar + goals card, cards fold / slide - compiled 0 errors, checked in Play, committed

- Fonts: `HudPhase2View.EnsureBuilt` puts `ReadableFont` on every text in the top bar; `PlayerScoreHud` sets its own (it is inserted later) + the falling score text; `DailyObjectivesHud.L` covers the goals card and the end-of-day recap (recap not seen on screen). The door board already had it.
- Motion (`HudFx`): `Fold(el, open)` by height (children need flexShrink 0) for the goals list, `Slide(el, show, dx)` for the door board when build mode starts / ends. Both can be interrupted halfway and hand inline style back when done. Heights / offsets sampled in Play: smooth, no jumps.
- The goals card is switched OFF in Mr Savage's own settings (PlayerPrefs `DailyObjectives.v2.hidden` = 1); the dock's Objectives tray card shows it again. Not a bug.

## 2026-12-21 (night): hand-placed cases / pallets stack again - FIXED, compiled 0 errors, checked in Play, NOT committed

- Cause: commit `d73388f97` (2026-09-07) made `PlacementGrid.UpdateStackPositions` skip category "Inventory" (right: a rebuild used to flatten real pallets). But `PlacementFinalizer` put everything at floor height and relied on that method to lift it, so hand-placed items all sat inside each other at floor level. Do NOT remove the skip.
- Fix: `FSM/Math/InventoryStacking.cs` (`RestY` = real mesh top of what stands in the cell) used by PlacementFinalizer, MoveCommand, PreviewController (ghost). DeleteCommand drops the items above into the gap (`SettleAbove`) and Undo raises them back. BuildState: pointing at a case / pallet aims at ITS cell (the normal hover cell is the ground behind it: 3 cells off for a 3.8 m stack). Cells with a rack keep the old floor height.
- Checked in Play through the real commands + a ray at a stack: cases, pallet stacks, cheps, a mix, on terrain / foundation / asphalt, delete bottom + undo, move onto a stack. Not tested: a real mouse drag, moving by hand (Move still aims at the ground cell), a running shift.
- Loose cases (Inventory prefabs without `PalletBuilder`: Cases, Cardboard, Cs_*) are now SAVED too, in `placedObjects` with their exact transform: `PlacementSystem.IsHandPlacedLooseCase` = standing on their own in the grid (not on a pallet, machine, trailer or in a hand). `SavedObject.inventoryPalletId` keeps the link to their inventory record; without it `PalletInventoryTracker` would log them as new stock after every game start (an F9 in the same session hides that, so test with a Play restart). Checked: 3 in-session round trips + one across a Play restart, same heights, same ids, 56 records before and after. Cases lost from older saves do not come back. Mr Savage's current save has two StackPlts at the same spot (-20.59, 1.11, 25.79), placed while stacking was broken.

## 2026-12-21 (night): build catalogue highlights - FIXED, compiled 0 errors, checked in Play with full mouse presses, NOT committed

- Real cause of the stuck blue: `GlobalButtonUX` paints every clicked Button an INLINE rgba(0.35,0.55,0.95,0.55) and only removes it on FocusOut. Chips / cards are `focusable = false`, so it never came off, and no USS (even `!important`) beats inline. Two earlier USS fixes were aimed at the Unity theme and did nothing. Fix: `GlobalButtonUX.WantsHighlight` skips buttons that cannot take focus and everything inside `.bc-bar` (click sound still plays).
- Picked item = yellow `bc-card--on` (stays lit while you place, moves to the next pick); `BuildCatalogTray.ResetHighlights()` (from `BuildMenuUI.ApplyHudMode`) clears it when build mode ends.
- Same pass: Work Sans on tool row, hint, chips, cards, alert bell / X, dock keys; build menu text 20% bigger; panel width 1120 -> 942 (= the dock; it ran off the right screen edge).
- Testing gotcha: `NavigationSubmitEvent` runs a Button's action but raises no `ClickEvent`, so it misses root click hooks like GlobalButtonUX. Send PointerDownEvent + PointerUpEvent (`GetPooled(new Event{...mousePosition})`) to `panel.visualTree`. When a USS rule seems ignored, read `element.style.X.keyword` first: `Undefined` = an inline value is set.

## 2026-12-21 (night): asphalt raised after F5 / F9 (hollow foundation, green gaps) - FIXED, compiled 0 errors, checked with a real QuickLoad, NOT committed

- Cause, all in `ParkingPieceSnap.Snap` (asphalt lays its paint on the ground under it): (1) the Foundation placeable is category "Grounds", not "Foundation", so the 2026-12-21 "foundation covers asphalt" test (`category == "Foundation"`) never matched; (2) the "skip anything on a foundation cell" rule also skipped the TERRAIN under the foundation, so every hit was refused, `Snap` returned early and the paint stayed at its authored 1.062 m: asphalt hovering at foundation-top height with the grass showing through the gaps. It only showed after a LOAD (foundations already in the grid when the asphalt snaps); live placement was fine.
- Fix: `IsFoundation(data)` (category Foundation OR name starts "Foundation"); terrain = a Ground-layer hit that is NOT a PlacedObject (floor tiles are on the Ground layer too); floor tiles are judged by their own collider centre (a ray through a cell corner can land on either neighbour). Measured with `PlacementSystem.QuickLoad()` on the user's quicksave (264 foundations, 70 asphalt pieces): raised 3 -> 0. Screenshot looked right.
- Not saved-data damage: nothing in the save changes; loading again fixes an affected session.

## 2026-12-21 (late): HUD redesign phase 4 - motion + sound pass - compiled 0 errors, EditMode 66/66, partly checked in Play, NOT committed

- `Hud/HudFx.cs`: `Sound(name)` (only names already in SoundLibrary; silent if missing or switched off), `Pop`, `Shake`, `Flash`. They hand inline style back to the stylesheet when done (`StyleKeyword.Null`), so USS hover lifts keep working. Master switch = PlayerPrefs `Hud.Sounds` (default on), button "HUD SOUNDS" in Menu > Settings (built in code beside PLAIN MATERIAL).
- Sounds: department press UIClick, second press UI_Close, tray card UIClick + pop, build catalogue chip UIClick, card UIClick + pop (cannot afford = InvalidPlace, still picks), entering / leaving build mode UI_Open / UI_Close (in `BuildMenuUI.ApplyHudMode`, so Esc counts), new alert UI_Open (danger = HalAlert) + bell shake (not for alerts already there at start), alert X = UI_Close.
- Motion: money label flashes green / red + small pop on a change of $100 or more (`TopBarUI.Refresh`), dock badge pops when its count changes.
- Not done from the proposal: goals card / door board easing (left as they are). Sound choices are by name only, not heard by me: Mr Savage to judge (alert chime may want a different library entry).
- Checked in Play: all five sound names exist in the library, Pop / Shake leave no inline scale / translate behind, an alert raised while running registered. Not seen / heard by hand.

## 2026-12-21 (night): HUD redesign phase 3 - build catalogue + blueprint tint - compiled 0 errors, EditMode 66/66, checked in Play, NOT committed

- Design `docs/superpowers/specs/2026-12-21-hud-phase3-build-design.md`, plan `docs/superpowers/plans/2026-12-21-hud-phase3-build.md`.
- B = one catalogue panel above the dock (built into the old build bar in the dock's build slot): tool row (Delete / Lower / Raise / Roof / Move / Redo / Undo, the old utility buttons restyled) + hint, category chips (selected = yellow), scrolling grid of item cards (icon, name, price; red price + faded when you cannot afford it, still clickable). The old category cards and pop-up list are hidden (USS) and never opened. Last category in PlayerPrefs `BuildCatalog.Last`.
- Categories are regrouped in code, display only (`Hud/BuildCatalog.cs`, tested by `BuildCatalogTests`): Racking, Docks & doors, Walls, Floors, Grounds (incl. Grounds 2.0), Parking, Equipment, Pallets & cases, Break room & offices, Safety, Decor (old Flavor), Waypoints (dev overlay only). Single items moved by NAME (dock doors out of Walls, vending / benches / chairs out of Flavor, Extinguisher to Safety). An unknown scene list lands in Decor. A new item in the scene's lists shows up by itself; add its name to `BuildCatalog.ByName` only to move it.
- `Hud/BuildModeTint.cs`: blue wash + 48 px grid, own root UIDocument at sortingOrder -100 (under every HUD layer), 0.25 s fade, driven from `BuildMenuUI.ApplyHudMode`.
- Seen in Play: tint, tray, Racking + Decor grids, a card click entered BuildState with the item, a department key left build (tray hidden, tint off), Waypoints chip only with the dev overlay. Not tested by hand: real mouse clicks / hover animations, the poor-card look with low cash.
- Same day: dev overlay key moved ` -> F2 -> 9 (number row; Mr Savage's ` was taken). F1 = tooltips, F3/F4/F10-12 free.

## 2026-12-21: HUD redesign phase 2 - alerts, door board, floor feed, goals card - compiled 0 errors, EditMode 39/39, checked in Play, NOT committed

- Plan `docs/superpowers/plans/2026-12-21-hud-phase2.md`. Code in `Scripts/UI_UX/Hud/`: `HudAlerts` (data + rules, tested by `HudAlertsTests`), `HudAlertsRuntime` (1 s checks), `HudPhase2View` (bell, stack, door board). All self-bootstrapping, on the top bar document.
- ALERTS box in the top bar (before MENU) with a count (red if any danger). Cards hang under it at top right, newest first, max 5 + "N more"; a new one slides in; click = camera glides there (`FreeLookCamera.ZoomOnto`), X = dismiss; click ALERTS to fold the list. Never pauses or moves anything by itself.
- Alert rules (Mr Savage approved the list): truck at the door-wait spot 5+ game min; outbound order within 60 min of its deadline (amber) or past it (red); loaded trailer still docked 30+ min past its deadline; worker injured; cash under $15,000; fine charged (one-shot); "made no progress on order" warning (one-shot, 10 real min). State alerts clear themselves; a dismissed one stays hidden until its condition clears and comes back.
- DOORS board, right edge above the tray: per door what is docked now (order + % picked / loaded, ready / PO unloading), red when late, and the next booking. Click a row = fly to the door.
- Systems Log = floor feed: FEED button (default) shows money, trucks / doors / orders, warnings and gate guard lines; ALL shows everything (PlayerPrefs `SystemsLog.ShowAll`).
- Objectives = "TODAY'S GOALS" navy card, top left under the money plate, +/- fold on the header. New PlayerPrefs keys (`DailyObjectives.v2.*`) so old spots and the old hide reset once.
- Warehouse Material: Menu > Settings > WAREHOUSE VIEW button (`BuildMenuUI.ToggleWarehouseMaterial`), still also in the dev overlay.
- Seen in Play (slot 1 "pre-Hire Load", 3 doors): bell + count, test alert cards, click flew the camera to door 1, X cleared it, board rows, goals card. Not yet seen: real alerts from a running shift, a docked truck row, the Settings button, the docked FEED button position.
- 2026-12-21: asphalt / curbs (`canOverlapBufferCells`) are now IGNORED by placement (Mr Savage): any object may stand on them (`PlacementValidator`, was Barrier / Flavor only), they add no stack height (`GetStackHeight` / `GetStackHeightIgnoringWalls` skip them; their objHeight is 1) and `IsOccupied` does not count them. Striped stall pieces unchanged. Tested in Play: vending machine, bench, rack placed on a 4x4 blank asphalt, all at Y 0.00. Also: the DOORS board hides in build mode, and ALERTS takes the money label's font once it has resolved.
- 2026-12-21 (later): ground / foundations may also go down OVER asphalt (validator's ground rule skips paving). Asphalt then stays at yard level and the foundation covers it: the grid always puts paving at Y 0 (`UpdateStackPositions`, was the ground top, which lifted a whole 4x4 piece 1.1 m onto a foundation laid over one corner), and `ParkingPieceSnap` ignores Foundation hits and floor tiles on a foundation cell. Seen in Play: foundation over half a 4x4 asphalt, the other half flat on the grass (`Assets/Screenshots/Asphalt_Ground.png`). Saves that already have lifted asphalt should drop back down on load (grid rebuild), not checked.

## 2026-12-20 (night): HUD redesign phase 1 - department dock - compiled 0 errors, EditMode 31/31, checked in Play, committed

- Spec `docs/superpowers/specs/2026-12-20-hud-redesign-design.md`, plan `docs/superpowers/plans/2026-12-20-hud-phase1-dock.md`, proposal page `docs/HUD_Redesign/index.html` (Mr Savage chose layout A).
- Bottom centre = the department dock (`Scripts/UI_UX/Hud/`): 1 Sales, 2 Purchasing, 3 Dock, 4 Inventory, 5 Work, 6 Staff, 7 Reports, B Build, ` Dev (dev overlay). A key / click opens the department's first window and a card tray of its windows above the dock; again = closes both; Tab / X closes fold it. Red badges: open offers (Sales), unbooked orders (Dock), open tasks (Work).
- Data vs look: `HudCatalog` (departments + actions, tested by `HudCatalogTests`), `HudActionsRuntime` (opens / is-open / badge per action id), `DepartmentDockLayout` (draws, `Resources/UI/HudDock.uss`). Layout B or C = a new presenter over the same catalog.
- Keys: `KeyBindings` gained Dept* / BuildMode / DevOverlay; the old per-window actions default to None and `MigrateToHudV2` deletes their saved rebinds once (PlayerPrefs `Keys.HudV2`). Tested.
- Build mode: the build bar lives in the dock's build slot (a strip above the dock), item lists open above it (`PositionSubmenuNow`). The old Tool Bars rail, its six spare bars and the mode tabs were DELETED 2026-12-20 after Mr Savage tried the dock (BuildMenu.uxml now holds only the build bar + mini dock schedule; `HudMode` is Build / Play only).
- Top bar: "Your score: N (left of the capital, `PlayerScoreHud`, gold while beating HAL; ONE click opens the HAL summary window, whose header now lists time left, HAL's best and your best) | $capital | Today: +/-$profit | time | Rep: New (instead of red Unknown(0)) | speeds | MENU". Speeds (2026-12-26, Mr Savage): Pause, 1/4, 1/2, 1x, 2x, 5x, 10x, always shown; 3x and 8x are gone. The DevHud FPS card and the OPEN ORDERS card show only with the dev overlay. A speed with no button (HAL at 3x) lights nothing.
- Tray cards dock LEFT or RIGHT only now (the centre is the dock); a card saved in the centre moves right.
- Known: with the dev overlay on, the dock is ~150 px wider and pushes the dock schedule partly off the right edge; on 4:3 screens the tray is too narrow (panel is 1920 wide at 16:9 only). Not tested by hand: real key presses and mouse hover/press animations.

## 2026-12-20 (evening): gate guard floating at car-hood height - compiled 0 errors, tested in Play with a fake raised patch, NOT committed

- Cause: the NavMesh had walkable patches 0.9-1.4 m up (car hood / roof height) left from vehicles standing in the yard when it was baked (69 raised triangles near the gate in Mr Savage's live session). A guard whose agent was switched on / warped near one snapped onto it, floated, and could not path anywhere (walked in place). A side session (stopped by the usage limit) had already: left `EmployeeCar.All` out of the bake (`NavMeshManager.BuildMarkups`), made the guard's scripted walks flat (`StepToward`), added `SampleFloor` + `ShackDeck` (shack platform baked walkable, guard stands on its top at 0.24).
- Its `SampleFloor` judged the floor from where the guard stood, so once he was up on a patch the patch passed as floor. Now `GuardController.GroundY` (the door step's NavMesh height) is the reference, and `KeepFeetOnFloor` (every 0.25 s in Update) warps him back down if he is 0.45 m+ above the floor; it logs "[GuardController] X was N m above the floor ... put back on the ground". Tested: a 1 m box beside the post baked an island at 1.07; switching the agent on from above it landed at 0.02; warping onto it was put back to 0.02 within a frame.
- Not proven: that cars are really left out of the bake (a test car gave no island whether registered or not, so the source of the live patches is not pinned down; trucks or street cars are other suspects). Not seen: the whole smoke -> car arrives sequence by eye.
- Exit-gate car jam (Mr Savage: two cars leaving at shift end locked noses at the merge, everyone behind them stuck). Cause: both saw the other "ahead" in `VehicleAhead`'s cone and stopped until the 25 s give-up, then drove on together. Fix in `EmployeeCar` (side session's code, finished + checked here): leaving cars take turns at the gate: each waits at a hold point `MergeHoldBack` (9 m) before the lot/exit-road merge until `GateOwner` is free; nearest to the gate goes next; the turn passes once the owner is 3 m past its gate stop; `MergeTurnMaxSeconds` (120) takes the turn back from a stuck owner (warning). Tie-break: two rolling cars that see each other = the older trip (`_ticket`) goes. Only the car that raised the exit arm lowers it. Also `NavPath` samples at the same level (`SampleAtLevel`): a 1 m-high walkable plate on a parking tile used to make every exit path partial. Cars carry a carving `NavMeshObstacle` when standing (they are left out of the bake). Seen in Play at a real shift end: 7 cars left one at a time ("its turn at the exit gate (N still waiting)"), 0 tie-breaks needed, 0 timeouts, 0 "blocked for 25 s".

## 2026-12-20: auto-filling ROOF + fire marshal rack rule - compiled 0 errors, Roof EditMode tests 18/18, seen in Play, NOT committed

- Spec `docs/superpowers/specs/2026-12-20-roof-design.md`, plan `docs/superpowers/plans/2026-12-20-roof.md`. Code in `Assets/_Project/Scripts/Building/Roof/`; materials `Assets/Resources/Materials/Roof/`.
- The roof is DERIVED from the walls, never saved. `RoofLayout.Compute(walls, foundation)`: closed areas (flood fill from the grid edge) + U shapes (free wall ends paired, the open side closed by a straight tip-to-tip line, cells whose centre is inside that polygon; arms 10 and 20 give a staircase middle ~15). Foundation = objName starting "Foundation"; wall = category "Walls".
- `RoofService` (made at scene load, no scene edit): chunk meshes 4x4 cells (`RoofMeshBuilder`: white membrane + seams, grey coping caps on walls, layered edge on open sides: membrane / yellow insulation / ribbed steel / I-beam). Deck = median wall stack top (10.11 measured) - 0.9. No colliders, no shadows, layer Ignore Raycast. While dragging walls (`WallBuildState`) the would-be roof floats as a pale preview; on release panels drop with a bounce + dust and merge into chunks. Hooks: `MarkDirty()` after every wall `RecomputeArea` in Place/DragPlace/DeleteCommand, `RebuildInstant()` after save load, plus a 1 s wall-hash check for scripted builds.
- Visible = ROOF button (`BtnRoof`, PlayerPrefs `Roof.Show`, default on) AND walls fully raised AND not a HAL block (`RoofService.ForceHidden`, log "Roof hidden for this HAL block."). `WallSeeThrough`: zoom < 24 = whole roof ghost (WallFadeGhost), >= 30 = solid (the camera's max zoom is 45 in Main.unity: never set a roof threshold above that; first version used 70/55 and the roof was ALWAYS ghosted); side hole only together with a wall hole and not from high above.
- Fixed the same day (Mr Savage): walls fully Lowered turned the whole neighbourhood transparent. `WallVisibilityManager.GhostAllLightFixtures` ghosted every renderer under each Light's PARENT, and street lights sit under `Neighborhood`. Now only lights on a `PlacedObject`. Seen in Play: town 0/3043 renderers ghosted, 47 fixture renderers ghosted.
- Gotcha: adding a serialized field to a component in the OPEN scene stores its first code default in the in-memory scene; changing the default later does nothing until the value is set by hand (SerializedObject) or the scene is reloaded.
- HAL: layouts `Small_two_door_setup_NavTesting` and `Three_Drs` had a 4th rack level, which the fire marshal rule refuses. Mr Savage chose to drop it (2026-12-20): their level-3 rack steps were removed (34 and 42 pieces; both now 3 levels, loaded fine through `HalLayout.Load`). A new-company HAL block from them has fewer reserve slots than before, so its scores are not comparable with older blocks. Saves that already have 4-level racks keep them.
- Fire marshal (Mr Savage): a rack whose top would be within 1 m of the ceiling is invalid (`RoofCeiling.IsRackTooTall` in `PlacementValidator` step 1b; ceiling = ground + 9 - 0.9): red preview, buzzer + `ConfirmationModal.ShowNotice` with "Do not show this message again" (PlayerPrefs `FireMarshalRackHeight`). Measured: 3 orange 80" levels (top 7.11) fit, a 4th does not. Existing too-tall racks only log a warning on load.
- Not yet seen: a real mouse drag in the Editor (tested through the same command + `Preview` calls), the tick / buzzer sounds by ear, a HAL block with the roof hidden.

## 2026-12-17: blank asphalt tiles + curbs in the Parking tab; parking no longer carves the NavMesh - compiled 0 errors, seen in Play, NOT committed

- `Tools > Parking > Build Parking Kit` (`ParkingSetup.ExtraPieces`) now also builds ids 956-963: Asphalt 1x1 / 2x2 / 4x4 / 8x8 (Synty `Road_Small_02`'s plain asphalt, one quad per cell with a quarter of its texture rect, so the grain matches the stall pieces) and Curb / Curb Corner (outside) / Curb Corner (inside) / Curb End (1 cell each: an asphalt cell + a 15 cm bevelled concrete curb on its near (-Z) edge, rotate to put it on another side; Synty has no raised curb, so the curb is built in code from the atlas' grey swatches, as a `Surface/Curb` child that casts shadows). No `ParkingStall` children: cars never park on them. Cost 0 like the other parking pieces. Scene saved (8 lines: the tab entries).
- 2026-12-27: Curb End (right), id 1018 = mirror image of Curb End (no turn gives it). Seen beside the original in the Editor; not placed in Play yet.
- FOUND + FIXED: every parking piece carved a 10.8 m NavMesh hole (category "Parking" fell through to `BuildingData`'s "standard blocking object" branch; measured: no NavMesh at any lot centre). The kit now sets `pathfindingClear = 1, navArea = 0` on ALL parking pieces (950-963): no obstacle, not baked, the ground under them stays walkable; `MachineClearance` treats them as non-solid. Checked in Play (quicksave): 48 pieces, 0 obstacles, all on NavMesh; Human paths from the grass over the curb row into the lot, onto side curbs and blank tiles = PathComplete. Curbs do not block anyone (people step over 15 cm; vehicles follow scripted routes; `YardRoadService` counts all category "Parking" as drivable).
- Not re-watched: a car parking end to end after this change (stall count unchanged at 15, stall code untouched). Screenshot: `Assets/Screenshots/Parking_Curbs_2026-12-17.png`.
- 2026-12-18 ("new tiles vanish on reopening" - not a data bug: the build item list was a 320 px scroll box (~4 cards), the new pieces sit below the 6 lots, and the list KEPT its scroll offset between opens; the new icons were near-black): `BuildMenuUI.OpenSubmenu` resets the scroll to the top on every open (now and once after layout), `.buildmenu-submenu-root` max-height 320 -> 600 px (~8 cards; Flavor's 28 still scroll, stays above the tray), and `ParkingSetup.BuildIcon` lights + lifts the dark tones of blank/curb icons (curbs drawn at an angle). Seen in Play by hand: 8 cards, opens at the top after scrolling to the bottom, icons readable.

## 2026-12-17: Toaster made faster (slow laptop 19 FPS in a build) - compiled 0 errors, measured in Play, NOT yet tested on the laptop, NOT committed

- Measured on this PC (RTX 3050 laptop, Game view 4K, FrameTimingManager, 200-frame A/B per setting): Toaster GPU 7.7 ms. Cavitoon cavity pass = ~35% of it (needs a depth+normals prepass + colour copy), render scale 0.75 saves ~35%, HDR / post / shadow distance ~0. CPU scripts are light (~2-3 ms), so the slow laptop is most likely GPU-bound.
- Changes: `Toaster_URP` render scale 1 -> 0.75; `Toaster_Renderer` cavity samples 8 -> 4; `GraphicsPresetManager.ApplyPreset`: Toaster = VSync OFF + 60 FPS cap, Ultra/Good = VSync on (VSync snapped a ~34 ms frame to 20 FPS). Result: Toaster GPU 7.7 -> 4.6 ms (-41%, repeated twice). UI is not affected by render scale.
- Later the same day (Mr Savage asked): cavity feature switched OFF on `Toaster_Renderer` (`m_Active: 0`). Measured earlier: GPU 3.4 ms with scale 0.75 (was 4.6 with 4 samples, 7.7 originally). Seen in Play: Toaster renders, no outline, 59 FPS at the 60 cap. Ultra/Good keep the cavity.
- BUSY-SHIFT CPU PROFILE (2026-12-17, Editor, Good, 3x, ~2000 frames): average frame fine (median 13.9 ms, scripts ~2-3 ms total, no per-frame hotspot), but 32 frames over 33 ms = HITCHES. Measured causes (event handlers wrapped with stopwatches): `OrderService.OnMinuteForLanes` ~90 ms every 3rd game minute, almost all in `SettleFloatingOutboundPallets` (80-100 ms: every pallet vs every pallet, `GetComponentsInChildren<Renderer>` inside the inner loop, ~220 renderers per pallet, 65 pallets); `ShipmentService.OnHourChanged` 305 ms once (a rerun cost 0.4 ms, so likely the truck spawn); `WorkQueueSystem.OnHourChanged` 53 ms. Every `FindObjectsByType` / `FindAnyObjectByType` costs ~5 ms on this PC (12.9k objects): `TrailerOffloadController.OffloadOnePallet` (4 finds, ~20 ms spikes) and `ReachTruckOperator` putaway (2 finds, ~20-28 ms spikes). 55 `FindAnyObjectByType<PlacementGrid>` and 53 pallet `FindObjectsByType` call sites in Scripts.
- FIXED (same day, compiled 0 errors, checked in Play, NOT committed): (1) `SettleFloatingOutboundPallets` gathers each pallet's bounds once (same test, same order). (2) New `Gameplay/SceneRegistry.cs`: `SceneRegistry<T>.Active()` (PalletData / PalletMasterLink / OutboundPalletBuilder add themselves in Awake, leave in OnDestroy; returns those on active GameObjects = what `FindObjectsByType<T>()` returned; outside Play it falls back to the real search because Awake does not run on edit-time objects) and `SceneLookup.Grid` (cached `FindAnyObjectByType<PlacementGrid>`). Statics reset on SubsystemRegistration. 53 grid + 49 pallet searches replaced in 41 runtime files (Editor folders and `FindObjectsInactive.Include` calls untouched). Checked live: registry sets identical to `FindObjectsByType` for all three types, same grid; lookup 0.02 ms (was ~5). Busy shift again (Good, 3x, 2000 frames): frames over 33 ms 32 -> 5; `OnMinuteForLanes` ~90 ms -> ~16 ms average (max 124 -> 42). The two runs had different pallet counts (65 vs 27), so treat the frame counts as indicative. A NEW component type that code enumerates often should add itself to `SceneRegistry` the same way.
- Toaster FPS cap REMOVED (Mr Savage): VSync off, `targetFrameRate = -1`. Seen in Play: 84 FPS (cap was 60). On this PC Toaster ~= Good in FPS (75-84 vs 77): this machine is CPU-bound (~9-12 ms main thread incl. Editor), so Toaster's GPU savings only show on a GPU-bound machine like the slow laptop. Good showing ~80-90 FPS in the EDITOR is not real VSync (the Game view does not sync); a build on a 60 Hz screen shows 60.

## 2026-12-16: fired employees drive off angry - compiled 0 errors, watched twice in Play, NOT committed

- `EmployeeTerminationService.Terminate`: if the person is not at home and has a PARKED car, `ShiftDutyService.Forget` (shifts stop managing them) and `EmployeeTerminationWalk.BeginToCar`: red tint, Banging Fist clip + angry face, walk to the car (`DoorPoint`), hidden, then `EmployeeCarService.DepartWithGateScene`: the car backs out and stops on its way-out route at the point nearest the guard (`EmployeeCar.LeaveFrom(..., atGate, stopNear)`, `SplitAtNearest`), they get out, face the guard, Yelling + Taunt clips (by clip name, from the mood clip library), back in, the car drives off the property, the avatar is destroyed. No parked car = the old storm-off on foot.
- The gate bubble uses `Resources/Emotes/emote_angryGate.png` if it exists (Mr Savage wants his own picture there), else `emote_faceAngry`. Made 2026-12-16 (64 x 76, twice the usual bubble, from his screenshot in `Pictures/Screenshots`, import settings copied from `emote_faceAngry`); loads in the Editor, not yet seen over a fired worker in Play.
- Seen in Play (Eric Stewart): stop right by the gate booth, out, yelling at it, drove off. Gate scene = Yelling, then Mr Savage's rude gesture clip `Fighting/Male_Regular_Body@Insult` (2.7 s, one-shot). It is sorted as `MoodClipKind.Fight`, which nothing plays at random, so only the gate scene uses it (by name). Seen playing on the avatar at the gate (weight rising), not yet seen on screen.

## 2026-12-16: Employee List (key 4) rebuilt as STAFF FILES; Roster (key 3) = on the property only - compiled 0 errors, seen in Play, NOT committed

- Maximize bug (found live): under `ResizableWindow`'s scale transform the Staff Files ScrollViews drew NOTHING (content laid out, opaque, in view). Cause = the ScrollView content's default `UsageHints.GroupTransform`; `NoGroupTransform` sets it to None. The Roster maximizes fine with the default. Window size lives in `StaffFiles.uss` (`#employee-modal.modal-panel`), not inline: the X (`DraggableWindow.ResetToOriginal`) clears inline width/height.
- Roster (key 3) now lists ONLY warehouse staff on the property (Mr Savage): `ShiftDutyService.IsOnProperty` = Active, not injured, not SystemManaged, not Home, and if Arriving their car is through the truck gate (`EmployeeCarService.NotThroughGateYet`: queued at home, or car Stage < ThroughGate). TruckDriver role never shows. The 1 s ticker rebuilds the list when that set changes. Tested: suspending one person dropped the roster from 10 to 9. NOT yet seen: a real arrival through the gate or a night-shift worker at home (the test save is all day shift).

- Key 3 = who is on the floor now; key 4 = everyone ever employed (live registry + `FormerEmployeeArchive`), for research. `EmployeeListPanelController` keeps the UXML frame (overlay / modal / title / close) and builds the body in code; style = `Resources/UI/StaffFiles.uss` (`sf-*`). Window 1180 x 760.
- Left: search, status chips with counts (All / On site / Off shift / Away / Former), job filter, sort; former staff always listed last, faded. Someone is ALWAYS selected (first in the list). Right: hero (portrait, live status badge + "what they're doing now" line refreshed every 1 s, tenure, Find on the floor), How they're doing (bars + pace / mood chips, injury box), Work record, Schedule, Pay, Personality (mood meter + traits), History, actions (leave / suspend / bring back / recovered / Let go = click twice).
- New `EmployeeCareer` (on `EmployeeRecord.career`, saved with the record): hours + overtime per day (`EndOfDay`, from `ShiftDutyService.OnNewDay`), last 14 days, jobs / pallets / cases from `WorkQueueSystem.OnTaskCompleted` (by `AssignedToEmployeeGuid`; cases = the task's plan lines), and a history (`Note`: hired, injured, recovered, status changes, let go / quit). Everything starts at zero in older saves; the headline rate (cases or pallets per hour on the clock) needs 30 min on the clock before it shows.

## 2026-12-16: Employee Roster (key 3) redesigned as crew cards - compiled 0 errors, seen in Play, NOT committed

- `EmployeeRosterUI.BuildCard`: job-colour left stripe + portrait frame (`RoleColors`, shared with the Hiring Board), job pill, ID, a LIVE status (dot + text, `RefreshLive` every 1 s while open, working dots pulse via a 50 ms scheduler; "Patrolling" = idle), stat bars that fill on open (`PlayEntrance`, target % in the fill's `userData`), red glow on fatigue >= 80 / morale or safety < 25, chips LVL / mood (Happy >= 75, Okay >= 45, Grumpy >= 25, Miserable) / Exhausted (fatigue >= 75) / Pace (tooltip = `WorkPace.Describe`), `HudDropdownStyle` Actions. Footer = crew summary (on staff / working / tired / unhappy) + shift-click hint. Shift-click find still works (same handler). All Work Sans; Lilita is gone from `EmployeeRoster.uss`. Not tested by hand: the shift-click and Actions on the new cards.

## 2026-12-16: Hiring Board redesigned as applicant cards - compiled 0 errors, seen in Play, NOT committed

- `HiringBoardUI.BuildCard` now builds a profile card (3 across, `HiringBoard.uss` "Applicant cards" block): role-coloured band (`RoleColor`) + VETERAN (8+ yrs) / ROOKIE (<=2) / DEAL! tag, big portrait, 10 experience pips, + strength / − weakness chips (tooltips kept), a pitch line (`ApplicantPitch.For`: one line per strength + one per weakness; add lines when traits are added to `Resources/EmployeeAssets/*.json`), asking wage coloured green (cheap for the role) to orange (pricey), COUNTER / HIRE. Cards drop in on open (`PlayEntrance`). Sort headers are now pills in the filter bar (same element names). Title "NOW HIRING". All board text except the title is Work Sans (`resource("Resource_Fonts/...")` in the USS; WorkSans-MediumItalic copied there for the quote).

## 2026-12-16: employee cards readable - compiled 0 errors, seen in Play, NOT committed

- Hover card (`EmployeeWorldBanners`): long names wrap to two lines; the "Work pace N% (why)" line moved off it. Info panel (`EmployeeInfoUI.BuildExtraLines`, built in code, not in HUD.uxml): role name under the employee ID (above the picture), work pace at the bottom under the task line.
- Font: Mr Savage finds Lilita One (cartoony) hard to read with glasses. New `ReadableFont` (Work Sans SemiBold / Bold, copied into `Resources/Resource_Fonts` so builds have them) is on BOTH employee cards only. The rest of the HUD (top bar, toasts, other panels, HUD.uss) is still Lilita One. A free face built for low vision, if wanted: Atkinson Hyperlegible (Braille Institute, Google Fonts, OFL).
- Later the same day: info-panel header centred (name / ID tight under it / role); bar values, LVL, task line and work pace 25% bigger (15 / 28 / 20 / 18 px). `HudDropdownStyle.Apply(DropdownField)` gives a dropdown the HUD look (navy field, blue rim, Work Sans) and styles Unity's popup list inline when it opens (the list is added to the panel root, outside our USS). The inline list styling did NOT work (Mr Savage saw a white list); fix = `Resources/UI/HudDropdown.uss` attached to the panel ROOT (`HudDropdownStyle.AttachMenuSheet`), seen working live in Play (sheet attached by hand before the code compiled).

## 2026-12-15 (late night): punch-in clip + sound, green DONE, brighter portraits - compiled 0 errors, checked in Play, NOT committed

- Time clock: the person at the front plays the Mixamo "Entering Code" clip (`MoodClipKind.PunchIn`, appended to the enum) via `TimeClock.BeginPunch`; key beeps over the first 2 s, then `TimeClock.Punched` plays a stamp + rising two-tone beep (procedural `AudioClip`s, 3D from the clock, 8-45 m) and the light flashes green 1.2 s. Called from `ShiftDutyService.AdvanceClock`. Seen in Play: clip on at full weight, sound plays. Not seen: a real arrival end to end at normal zoom. A worker whose `BreakActivity` is busy has the clip stopped at once (break poses own the body).
- Shift Manager: DONE turns green when everyone has a schedule, nothing is unconfirmed and there is no RED warning (yellow notes are fine). Seen in Play.
- Portraits: ambient 0.46, key 2.0, fill 1.3 from the camera (was 0.30 / 1.5 / 0.38 from the right). Note `Main.unity` sets the booth's `_studioLightIntensity` to 0.25, which scales all three lights. Existing portraits are cached on disk (`Custom_<employeeGuid>`) and keep the old look until re-shot (`GeneratePortraitForRecord` overwrites the same file). The 10 employees of the save loaded in Play were re-shot 2026-12-15; employees only in other saves were not.
- Follow-up fixes (same night): (1) workers reached the clock still coasting at 1.4 m/s, so `EmployeeBodyLanguage` called it walking and cut the clip on frame one, and they slid past facing the clock. `ShiftDutyService.HoldAtClock` now stops the agent, zeroes its velocity, shuffles them onto `TimeClock.PunchSpot` and faces them every tick; `IsPunchingIn` exempts them from the walking check; `ReleaseFromClock` on every exit. The clock box now hangs at hand height (keypad ~1.1 m). Measured on a real arrival: clip on for the whole punch, left hand within 0.11 m of the keypad, facing within ~7 deg. (2) "Moonwalking" smokers: Mixamo clips had their travel/turning BAKED INTO THE POSE (Running 3.4 m, Standing 0.4, Smoking 0.25). The builder now imports with `lockRootRotation = lockRootPositionXZ = false`, so that motion goes to root motion, which the avatar Animator never applies: measured 0.06 m for both. Height stays baked. `BreakActivity.TryStartLightUp` also stops the agent. (3) Cigarette ember: emission 8/1.9/0.1 (was 3.2/0.75/0.04), point light 2.2 range 1.0 (was 0.9 / 0.7).

## 2026-12-15 (late): the neighborhood vanished - fixed with a fallback, compiled 0 errors, seen in Play, NOT committed

- Cause: commit `d902bd424` ("C:\dev\BUILD", the other PC) saved `Main.unity` with the six `Neighborhood_Merged` pieces holding NO mesh (`m_Mesh: {fileID: 0}`). Their meshes live in `Assets/_Project/NeighborhoodMerged/`, which is gitignored (over 100 MB), so a PC that has not run the merge loads blanks, and the original Buildings/Trees/Props/StreetLights/Ground are switched off.
- Fix: `NeighborhoodSky.Awake` checks the merged pieces; any missing mesh -> the originals go back on, the merged object goes off, and one warning is logged ("[Neighborhood] The merged neighborhood meshes are missing..."). Seen in Play: full town, 74 fps on Toaster.
- For the faster merged version on a PC: `Tools > Neighborhood > Merge + Atlas (apply)`, then save the scene. That writes that PC's asset IDs into the scene, so the other PC falls back again until it runs the merge too: do not expect merged meshes to survive a commit.

## 2026-12-15 (night): Mixamo mood clips, crew cheers, smoking routine, room-filling smoke - compiled 0 errors, seen in Play, NOT committed

- Mr Savage's clips live in `Assets/_Project/Animations/Anims/{Awake,Breakroom,Fighting,Happy,Injured,Sad,Tired}` (62 FBX). `Tools > Employees > Rebuild Mood Clip Library` (`Actors/Editor/MoodClipLibraryBuilder.cs`) imports them as Humanoid (avatar copied from the male body, root locked, one-shots not looped) and sorts them BY NAME into `Resources/MoodClipLibrary.asset` (`MoodClipKind`: Happy, Celebrate, Angry, Sad, Tired, Chill, Exercise, Nap, Seated, Office, Fight, Hurt, LightUp). A new clip needs its name added to the builder's `Sort` table.
- `MoodClipPlayer`: one PlayableGraph per worker, its own output on the VISIBLE avatar Animator, faded by output weight, so the staff controllers are untouched. `EmployeeBodyLanguage`: 65% of mood gestures play a real clip; punched-in workers waiting for their shift kill time with Chill / Exercise (fresh) / Nap (exhausted) / Happy / Angry clips. A clip stops when they walk, carry or BreakActivity owns the body.
- `CrewReactions`: an order shipped on time = +1 morale for everyone on site (quiet, one log line) and standing people cheer / clap / dance; shipped late = groans or yelling. Off in HAL blocks. Seen in Play by invoking the handler on a fake order.
- Smokers' breaks start with the full Mixamo "Smoking" routine (Breakroom/…@Smoking, 17.9 s, `Step.LightUp`): the cigarette appears in whichever hand first reaches the mouth; every time that hand leaves the mouth, smoke puffs. Then mug / chair as before.
- Smoke (`BreakProps.Smoke` / `SmokePuff`): transparent matte grey, life 4.5-6.6 s (was 1.5-2.2), swells ~4x, drifts and lingers, starts 28 cm in front of the lips. Not yet seen: 4-5 smokers at once at normal zoom; sphere edges can show on the biggest puffs (soft particles would fix that).
- Gotcha: `Mathf.SmoothStep(a, b, t)` BLENDS a..b; it is not an edge function. Use `InverseLerp` + `x*x*(3-2x)`.

## 2026-12-15 (later): mood you can see and feel - built, compiled 0 errors, seen working in Play (slot quicksave), NOT committed

- The cloud "Phase 1 morale ledger" handoff (branch `claude/pensive-mayer-ep3uv4`) predates this code; most of it already exists. Do not run its plan.
- `WorkPace` (morale + fatigue -> x0.60..1.15 walk speed, animation speed, selector hand-work waits; HAL blocks x1.00) and `EmployeeBodyLanguage` (slump / hunch / stand tall, yawn, stretch, fist shake, head shake, fist pump, emotes). Rules + numbers: `Assets/_Project/Docs/Shifts_Morale_Traits_Design.md`, last section. Employee banner shows "Work pace N% (why)".
- Seen in Play (screenshots): exhausted worker walks head-down, yawn (hand to mouth), stretch (both arms up), fist shake (fist jabbed forward, leaning in), fist pump (arm straight up), emotes. Not yet seen: a whole shift of natural gestures at normal camera zoom, emote size at that zoom, and the effect of pace on throughput.
- Bug found + fixed: "is this person visible?" checks that read the FIRST renderer hit the hidden logic-only worker mesh (`WorkerFemaleMesh`, disabled) under the modular avatar, so they treated everyone as invisible. Fixed in `EmployeeBodyLanguage` and in `EmployeeMorale.IsVisible`, which had been hiding the "+2 morale" text for those people. Any new visibility test must check ANY renderer.
- Test trick: workers keep walking (shift system, time clock), so gestures are skipped. To pose them, disable their NavMeshAgent and call the private `StartGesture` by reflection; set `FreeLookCamera.SetFollowTarget` + `_distance`/`_yaw`/`_pitch` to frame them.

## 2026-12-15: shift arrival, time clock, cars saved in every state, new-hire schedules (tested live in Play, slot 1)

- **Cars are saved wherever they are** (`SaveData.parkedCars` is now `List<EmployeeCarService.CarSnapshot>`): parked, at the gate, driving in, backing out, leaving, plus drivers still queued to drive in. `EmployeeCar.Step` + the remaining leg of the drive (`RemainingLeg`) are saved; `ArriveFrom` / `LeaveFrom` resume at that step. Duty state is saved too (`SaveData.dutyStates`, `ShiftDutyService.Capture/BeginLoad/RestoreDuty`); while a load is in progress `ShiftDutyService` holds (max 20 s) so it does not act on respawned employees. Round-trip tested through JsonUtility: 13 cars (5 moving, 7 queued, 1 parked) came back at the same spots and steps.
- **Workers arrive 45 game minutes before their shift** (`ShiftDutyService.ArriveLeadMinutes`; `NightSkipService` wakes 15 min before that). They drive in, walk to the **time clock** on the break room's RIGHT wall (`TimeClock.cs`, placeholder grey box with a blinking red light built at runtime; Blender model to come), line up 0.85 m apart, punch in for **5 REAL seconds** (stands still while paused), then wait in the break room until the shift starts (or go straight to work if it already has). Phases `ToClock` / `Waiting` (appended to the saved enum). The clock has two mounts (`Tools/Breakroom/Add Time Clock`): outside face and inside face of `Wall_RIght`; the first whose stand spot is reachable from the break room floor is used (in slot 1 a yellow rail blocks the outside, so the inside one is used). A worker on the clock path is always taken off any machine (a save load re-boards drivers).
- **New hires start with NO schedule**: closing the Hiring Board opens the Shift Manager with a notice; leaving it with unscheduled people asks "Are you sure?"; today's row cannot be scheduled before now.
- **Portrait backdrops by gender** (`EmployeePhotoBooth`): men pale blue-grey, women pale pink-grey.

## 2026-12-10: employees drive to work (parking lot system) - built + tested live, NOT committed

- **Parking kit:** `Tools > Parking > Build Parking Kit` (`Gameplay/Editor/ParkingSetup.cs`) turns Synty `SM_Gen_Env_Road_Parking_01..06` into placeables (ids 950-955, build-bar tab "Parking", prefabs in `Prefabs/Parking`), scaled 1.06 to fill whole cells (8x8 / 8x4), plus `Resources/Prefabs/EmployeeCar.prefab`. Each piece has `ParkingStall` children (forward = drive-in direction) and `ParkingPieceSnap` (lays the paint on the ground under it: terrain layer or a Grounds/Floor tile).
- **Runtime:** `EmployeeCarService` (queues cars, one at a time, only while no truck is queued at the gate) + `EmployeeCar` (spawn -> gate stop -> arm up -> through -> nearest free stall -> lane run-in, 90 degree arc R 3.6, straight to the middle; leaving = reverse out, pivot, exit). No free stall / no lot: car stops just inside the gate, driver walks in, car vanishes. Colour is rolled once per employee and kept in `EmployeeRecord.carColorHex` (tint of the white Synty body via `_BaseColor`).
- **Hook:** `ShiftDutyService` (new `Phase.Arriving`): shift start = `EmployeeCarService.TryArrive`; shift end = walk to the parked car (`DoorPoint`), then `Depart`. Falls back to the old walk-in/out when there is no gate or car prefab. Parked cars ARE saved (2026-12-15: `SaveData.parkedCars`, `EmployeeCarService.CaptureParked/RestoreParked/ClearAllCars`, restored at the end of `PlacementSystem.RespawnEmployeesAfterDestroyFlush`); cars still driving in/out are not. Tested live in Play on slot 1 (3x): sent an order selector home and recalled her (`record.sentHomeUntilMinute`): she drove in, parked, walked to work, was sent home, walked to the car, and it backed out and left. Found + fixed: a false "arrived" on the walk-out sent the car off with nobody in it (the arrival callback now requires being within 6 m of the car).
- Known limits: trucks do not avoid cars (a truck arriving while a car dwells at the gate stop can overlap it for a few seconds); lot paint placed over a prop stays at ground level. Mesh/Prefab assets under `Assets/_Project/Models/Parking` are generated and committed with the kit.

## PASS-OFF — 2026-12-05 NIGHT: 5-door layout, block 45 FAILED (86.2), two-drivers-on-one-jack fix built + tested, NOT yet seen in a block

- **Setup now:** HAL starts from window **Slot 2** = `slot_1_data.json` "Clean Start Block 5dr" (`startFromSlot = 2` in the execute_code settings line; the asset on disk still says 1). Orders +35% since block 44 (`OrderArrivalService`, commit `84ac655ee`).
- **Blocks:** 43 = 98.9 PASS, 44 = 100.0 PASS (after the +35% order change), **45 = 86.2 FAIL**: 11 shipped / 87 plt, 7 fined ($14.2k), +$134k. Gate breakers: (1) Kimberly Taylor "made no progress on order OG3500" (stuck machine), (2) OG6513 "closed with a LOADING pallet (8 cs) that never made the trailer" (lost pallet, not investigated). Fines: day-3 trailers held Loaded for hours by ONE open OrderSelect task nobody claimed (OG3502 waited 7.5 h) - not investigated.
- **OG3500 cause (real bug):** jack #4 was on TWO MheTravel legs at once: EquipmentBattery's "park at a station" ChargeTrip (started for a full jack left off a charger, helper = the selector) and her pick run's chep-stack leg on the same jack. Each re-issued its own destination, the path "flipped" (PATH-WATCH lines: steering alternated between the chep park spot and the charger route), the jack shuttled x 6-26 for 19 game min, watchdog fired. The static NavMesh was fine (probe: straight PathComplete from every point).
- **CONFIRMED 2026-12-27:** staged in Play (full jack on a charging trip, pick released mid-drive): the trip dropped itself in 0.7 s, one driver from then on. Block 46 (89.6) had no jack warning but never triggered the case.
- **FIXED 2026-12-27, the same warning on reach trucks / dock stockers (20x in block 46; compiled 0 errors, EditMode 890/891 with the old `WallHeights`, seen in Play, committed):** false alarms. `StopCoroutine` / `StopAllCoroutines` never runs a leg's `finally`, so the machine stayed "travelling" and kept stoppingDistance 0. **RULE: whoever force-stops a coroutine that may be in a `MheTravel.Leg` calls `MheTravel.ForceEnd(machine, driver)` right after, and passes itself as `driver` to the leg.** Jobs call `EquipmentBattery.EndIdleWork` before their first drive (`BeginActiveTask`, `DockEquipmentCommandeerRegistry.Commandeer`). Seen (by command): 3 jobs taken while parking, 1 dock stocker taken over, 2 jack drives cut off: 0 warnings, settings back. **Block 48 (3 days, same start as 46): 0 warnings against 20**, 241 reach truck jobs against 248. NOT seen: the stuck-task watchdog, a mechanic's drive cut off by a load, a selector fired mid-drive.
- **FIXED 2026-12-27: crew frozen and invisible after a slow load** (block 47 is INVALID, score 56.7). Compiled 0 errors, EditMode 921/922 (the old `WallHeights`), seen in Play, committed. A load over 20 s let `ShiftDutyService` send people home before the saved states were back; `RestoreDuty` then hid them a second time and forgot they had been on. Now `LoadHold` (tested) counts at most 0.5 s a frame, and `RestoreDuty` switches everybody back on first. Seen: a load frozen for 25 s, 25 people hidden for 1 s, then all 31 on.
- **FIXED with it: `PlaytestBot.EnsureOperatorsBoarded`** never found a machine (it looked for object names that do not exist); now `BreakService.FindMachineFor`, only for people between jobs. Seen: 10 drivers stopped by command, HAL sent all 10, all 5 machines manned.
- **RULE: machines never go through doors for people only** (`PeopleDoor`, tested; `NavMeshManager.AddPeopleDoorSources`). A new door that machines need = leave it out there, like the maintenance shop door (ids 1006, 1007). In block 48 forklifts were routed through the one at (9.9, 40.4); why its frame let them is NOT found. Seen: frame blockers off, 8 of 8 doors open for machines without the rule, 0 of 8 with it; people still get through. NOT seen: a shop door in Play since.
- **Block 49 (3 days, all four fixes, same start as 46 and 48) = 83.2:** 0 two-legs warnings, 0 machines at a people's door, drives given up 2 (46: 22, 48: 23, same count: "giving the leg up" in the log), 272 reach truck jobs, 8 shipped, 78 pallets, 4 fined ($5,666), +$65,919. New, not looked at: ORPHAN-OUTBOUND, a pallet in 2B-3 whose order was gone (day 2 01:45). All in commit 3ce1eab92.
- **Fix (committed in `1d96a073c`, compiled 0 errors, tested live with Mary Lopez on jack #1):** `EquipmentBattery.YieldToPickRun` + `NavTo` aborts its leg when `PickRunHasJack()`; `ChargeTrip` drops the trip (log: "a selector's pick run took this jack - dropping the trip to the charger"). `OrderSelectionTaskDriver.DriveJackTo` waits up to 3 s for any other leg on the jack to end ("waited N s for it to let go"). `MheTravel.Leg` warns "another travel leg is already driving this machine - two legs at once" if it ever happens again. Machine change: the gate streak restarts at block 46.
- Logs written by code run INSIDE `execute_code` do not reach Editor.log (hook `Application.logMessageReceived` in the same call to see them); coroutine logs started there do.

## PASS-OFF — 2026-12-04: STEP 1 GATE CLOSED (blocks 34, 35, 36 passed in a row, no warehouse/machine code change between them)

**Blocks on this PC "Screamer" (slot 1, 3x, planner off), all on the code of commit `a97844d54` / `56f7a0b24`:**
| Block | Score | Gate | Notes |
|---|---|---|---|
| 31 | 80.0 | FAIL | 5 incidents / 8 total, 6 shipped (ran overnight, committed as `lastNight`) |
| 32 | 92.9 | FAIL | 2 incidents, 5 shipped |
| 33 | 96.2 | FAIL | 1 incident: a "made no progress" handoff (Kenneth) |
| 34 | 96.2 | PASS | 5 shipped, 0 fined; 1 incident = receiver refusal at 24.2 m (not a gate category) |
| 35 | 100.0 | PASS | 5 shipped / 37 plt, 0 bugs, +$49.7k |
| 36 | 81.4 | PASS | 7 shipped / 75 plt, 0 fined, +$64.2k; 3 incidents, none in a gate category (see below) |
Gate rule (`PlaytestBot.FloorBlocker` / `BlockPassed`): orders shipped, zero door deadlocks, zero stuck machines, zero lost pallets, positive profit. Blocks 34-36 each met it with no code change between them, so roadmap step 1 can close.

**Caveat:** the open-side detour (`93072b122`), the turn yield (`fa156264c`) and the straight yield (`1523e6b33`) never visibly fired in blocks 34-36. The clean run may be partly luck (blocks 31-33 on the same code failed or had a handoff). If a "made no progress" / "held up by 'PltJack_FULL'" handoff returns, the next step is Tad's unbuilt two-bay rule (a jack waits outside the aisle's low-end entrance while another working jack / reach truck is in that bay pair, with a time cap).

**Open, found in block 36 (real bugs, NOT gate categories, not yet investigated):**
- `TRUCK-STALLED` x2, state `DepartToApproach` 180 s: Truck for PO_IG2538 at (-2.0, 0, 33.0) on day 2 18:30 (PO IG2544 then got its door 28 min late), and the outbound truck for door 2 at (-12.6, 0, 33.0) on day 3 05:00. Cost 37 reliability points (score 100 -> 81.4). Blocks 34-35 had none.
- Receiver false-arrival refusal ("Arrival callback fired ... refusing to start receiving"): 12.7 m earlier, 24.2 m in block 34; not seen in 35-36. The guard works; the cause of the early arrival callback is unconfirmed.
- One `[AiNavigation] ... cannot reach task position (path invalid)` for Mark Smith (block 36 d1 14:33): minor.
- Still open from before: SKUs "no pick slot assigned - using limbo fallback" (may be fixed by the added pick slots; drop if the line does not recur), the 45 degree end-of-aisle park heading (intentional, added 2026-10-18 in `ComputeBayPark`; leave unless a jack is held by a parked jack at an aisle end).

**Next:** per `roadmap`, step 2 is the Tutorial, but do not start it unasked. Ask Tad whether to look at the truck stall first. Standing wishes: plain-English "biggest issue" after every block (real bug / bot decision / detector noise / save leftover), and a ding when a block fails the gate.
**Start-up facts and gate-check notes are in the 2026-12-03 sections below.** Block numbers come from `scoreboard.json` (next = 37).


## PASS-OFF — 2026-12-03 NIGHT (Tad moving to another PC): gate streak 0 of 3, three machine/warehouse fixes committed + pushed, NEXT = run block 31 with NO code change

**Read this section first; the older 2026-12-03 section below has the start-up facts and the gate-check helper note.**

**Blocks since the last note (slot 1, 3x, planner off, all on this PC "Screamer"):**
| Block | Score | Gate | Why |
|---|---|---|---|
| 28 | 87.4 | FAIL | DOOR-DEADLOCK: OG3343 sat Loaded 3.5 h "held for the hot restock" of SKUs 903561 / 999999 that had NO pick face (so no restock could ever be filed). |
| 29 | 96.2 | FAIL | One "made no progress" handoff (Kenneth OG2348): at the lane 1A pivot the jack's turn was held by another jack within 0.25 m (`MheClipGuard`), gave up after 15 s, stood until the watchdog fired. 7 shipped, 0 fined. |
| 30 | 90.0 | FAIL | Three handoffs (Kenneth OG3365, Gloria OG3360 x2): two jacks held each other in the low end of aisle 2; a straight move waited the full 18 s, the leg stalled 17 m short, watchdog fired. 6 shipped, 0 fined, +$66k. The turn yield below fired ~18 times in this block and each blocked turn resolved. |

**Fixes committed + pushed on `polyperfect-men` (all compiled 0 errors; each is a machine/warehouse change, so the streak restarts):**
1. `4d8161fc1` restock hold (`OrderService.ServiceAwaitingRestock`, `ReplenishmentService.HasNoPickFace`): a shorted SKU with NO pick face and nothing inbound is treated as hopeless after 60 game min (`NoFaceGiveUpMinutes`, `_noFaceSince`), so the order is released short and the trailer leaves. Seen working: block 29 and 30 had no restock deadlock. It has NOT visibly fired (no order was held on a faceless SKU).
2. `fa156264c` `MheTravel.Turn` jack yield: a jack whose turn makes no progress for 3-5 s (staggered by position) and is held by another machine drives 1 m straight along its own axis away from it, then turns again (max 2 per turn). Log: "its turn is held by 'X' - moving 1 m out of the way, then turning again." Proven live in block 30.
3. `1523e6b33` `MheTravel.Straight` jack yield: a jack whose STRAIGHT move is blocked 3-5 s backs up to 1.5 m away from the blocker, pauses 0.5 s, retries (max 2 per move). Log: "its straight move is held by 'X' - backing 1.5 m out of the way, then going on." NOT yet seen in a block.
Earlier today (still in the code): `c4e108799` "queued behind a working machine" (`WaitingBehindWorkingMachine`, `MheTravel.RecentlyHeldBy`), the rack-renumber migration (`RackAddressMigration`).

**Gate status: 0 of 3.** Blocks 31, 32 and 33 must each pass with NO warehouse/machine code change between them (harness-only changes are fine); the earliest the gate can close is block 33. A pass = orders shipped, zero door deadlocks, zero stuck machines (incl. any "made no progress on order" handoff), zero lost pallets, positive profit (`PlaytestBot.FloorBlocker` / `BlockPassed`).

**Next steps on the other PC:**
1. `git pull` with Unity CLOSED (branch `polyperfect-men`), open Unity, wait for compile (0 `error CS`; `Library/ScriptAssemblies/GameCore.Simulation.dll` newer than the `.cs` files), then follow the start-up in the 2026-11-30 NIGHT section (`refresh_unity` force/all/compile, `execute_code` with the settings line, `manage_editor play`, watch for "Block 31 started on day 1 at 3x" and "Graphics forced to Toaster for this HAL block."). Block numbers come from `scoreboard.json` (next = 31). Block 25-30 reports and the scoreboards are committed with this note so numbering carries over.
2. Run block 31 with NO code change; Tad wants a ding / push notification the moment a block fails the gate, and auto-continue to the next block only while the gate is passing. Also explain the single biggest issue in plain English after each block (real bug / bot decision / detector noise / save leftover).
3. If a block still shows "made no progress" with "held up by 'PltJack_FULL'" lines and no "backing 1.5 m" / "moving 1 m" yield lines before it, the yields did not cover it. The next step is Tad's full two-bay rule: a jack waits OUTSIDE the aisle's low-end entrance while another working jack (or a working reach truck) is in that bay pair, with a time cap so one stuck machine cannot hold the aisle. Not built.
4. Still open (unchanged): the pick-face record vs shelf disagreement; SKUs 864209 / 983721 (and 903561 / 999999 in block 28) "no pick slot assigned - using limbo fallback" / "2 item(s) need a pick face but no free pick slot fits" (the restock fix above only stops the hold, it does not give those SKUs a face); the 45 degree end-of-aisle park heading; one-off 12.7 m receiver refusal.
**Uncommitted on purpose:** `Assets/_Saves/slot_6_*` (a stray Test-Play save), `Assets/_Saves/metadata.json`, `BugLog_Block_1002/1003`: leave them.
**Gotchas this session:** `GetInstanceID()` is an error in this Unity (CS0619): do not use it. Every jack is named `PltJack_FULL(Clone)`, so name-based staggering does nothing (the yields stagger by position). The Monitor tool expires after 30 min: re-arm it. The Play-mode block replays old log lines to a `tail -n +N -F` watch, so count from a fixed start line.

## PASS-OFF — 2026-12-03: gate streak 0 again (blocks 25, 26 passed, 27 failed); jack "queued behind a working machine" fix built, NOT yet seen in a block

- **Blocks 25 / 26 / 27 on Screamer (slot 1, 3x, planner off):** 100.0 PASS (5 shipped, 0 bugs; the rack-renumber fix ran live twice at the start, "Moved ... 96 / 100 rack address(es)"), 95.8 PASS (4 shipped, 0 bugs, throughput 21 plt = bot demand), **92.9 FAIL** (57 plt, +$46k, two "made no progress on order" handoffs: Gloria Walker OG3333, Kenneth Martinez OG3329, both in the aisle-1 low end, same area as block 24's).
- **Cause:** a jack queued behind another jack whose selector was working a bay (or a reach truck on a task) stalled 15 s per leg, burned its 5 bay-leg retries, and the 10-game-minute watchdog (30 scaled s) fired. Waiting behind a working machine was treated as "stuck". Gloria's jack then stood in the aisle and blocked Kenneth's.
- **Fix (UNCOMMITTED, compiled 0 errors, NOT yet seen in a block; a warehouse/machine change, so the streak restarts at 0 on the next block):** `MheTravel.RecentlyHeldBy` (new `s_lastHeld`, set in `NoteHeldBy`, survives the gap between a failed leg and its retry). `OrderSelectionTaskDriver.WaitingBehindWorkingMachine` (PalletJack.cs): true while the last stall was held by another selector's jack that moved/picked within 5 game min and is not itself held by us, or by a BUSY reach truck. While true, `CheckNoProgress` does not run the clock and the two bay-leg retry counters do not burn; cap `HeldWaitCapGameMinutes` = 25 game min per wait (`_heldWaitGameMin`, reset when the jack moves/picks).
- **Not covered:** head-to-head jacks (each held by the other) and an idle blocker still trip the watchdog as before. If a block still shows a "made no progress" with "held up by 'PltJack_FULL'" lines before it, the next step is a real yield (one jack reverses out / waits outside the bay pair), i.e. Tad's two-bay rule below. The `GaveUp` paths (`gave up reaching bay`) are untouched.
- Next: run blocks with NO code change until 3 in a row pass. The gate-check helper used this session (`node gate_check.js scoreboard.json <block>`, same rules as `PlaytestBot.FloorBlocker`) lives in `%LOCALAPPDATA%\Temp\claude\gate\` and is not in git.

## PASS-OFF — 2026-12-01: step 1 gate streak is 1 of 3 (block 21 clean), next = run block 22 with NO code change

**Results on this PC (`C:\Users\tadsa\Documents\GitHub\03-29_REDO-BUILD`, slot 1, 3x, planner off).** Numbers continue from the scoreboard (the other PC's block 19 never reached git):
- **Block 19 = 100.0**, 0 bugs, 6 shipped / 44 plt, +$23k. First block on `7c2b364dc` (AisleFlow skips an unreachable aisle end point) plus the parking-bay timeouts and the pallet-on-pick-face guard. PASSED the gate, but code then changed, so it does not count toward the current streak.
- **Block 20 = 95.9, FAILED the gate**: one "made no progress on order OG2260" handoff (Kenneth Martinez, d2 11:54). NOT the aisle-1 jam first guessed: a loaded jack's turn at the lane 2A pivot was held back by `MheClipGuard` against an IDLE reach truck standing 2.5 m ahead; the turn gave up after 15 s, the jack stood, the 10-game-minute watchdog fired. The jack had asked the truck to "make way" (`MheTravel.NoteHeldBy`), but only dock stockers answered (block 20: 108 requests, 53 replies, all stockers).
- **Fix, commit `16a05b89b` (`EquipmentBattery.Update`)**: a non-dock-stocker, idle, not carrying, not on a charger machine that `MheTravel.IsHoldingUp` reports for 1 s runs `IdleRoutine` to a new out-of-the-way spot; 20 scaled-s cooldown. Log: "[EquipmentBattery] X: another machine is waiting on it - moving to a spot out of the way."
- **Block 21 = 99.4, PASSED** (4 shipped / 46 plt, 0 fined, +$80k, reliability 100, fill 93.7). The make-way line fired 9 times (all reach trucks), no handoff. Streak = **1 of 3**. Block 22 and 23 must run with NO code change; any change restarts the count.
- **Harness-only changes do NOT reset the streak (Tad, 2026-12-02).** Only changes to warehouse / machine behavior do. Commit `e9f729600` makes every HAL block switch graphics to Toaster at block start (`PlaytestBot`, restores the player's saved preset; log: "Graphics forced to Toaster for this HAL block."). Block 22 ran on Ultra at 7 fps and is suspect; the next block is the real block 22, streak still **1 of 3**. If that log line is missing, `GraphicsPresetManager.Instance` was null at start.
- **Block 23 (= the real block 22 for the streak) = 100.0, PASSED**: 0 bugs, 0 start-state leftovers, 5 shipped / 46 plt, 0 fined, +$34k net, make-way line fired 36 times. Streak = **2 of 3**; the next block must also run with no warehouse / machine change.
- **Truck cab roll fixed after block 23 (cosmetic, Tad's screenshot):** `Truck_SavageDev`'s `Tractor` sits under the Blender node `Truck_Savage_Drv` rotated (270,180,0), whose local Y is the truck's FORWARD axis, so `Quaternion.Euler(0, _cabYaw, 0) * _cabRest` ROLLED the cab 15-35 deg on Z while backing in instead of yawing it. Now `AngleAxis(_cabYaw, _cabYawAxis)` with the truck's up axis in the cab parent's space (`TruckController`). Checked on the prefab: 0 deg tilt, full yaw. Visual only (root path / docking untouched), so it should not reset the streak. Not yet watched in Play.
- **Block 24 = 85.0, FAILED** (streak back to 0): two "made no progress" handoffs (Kenneth OG2292 d2, Gloria OG3297 d3; a child session is diagnosing them) and one OVERLAP at 01-12-A0. The overlap was caused by Tad placing a rack at cell (34, 82) at the low end of aisle 01 mid-block: `RenumberAisle` relabelled every bay but left slot status, pick faces and tasks on the OLD names, so 10 real pallets were released as "Occupied but no pallet" and a putaway to "01-14-C0" landed on a full slot.
- **Fix (UNCOMMITTED, compiled 0 errors, tested live 2026-12-02):** new `Racking/RackAddressMigration.cs` (one batch old->new move of status, pick-face SKU, `LocationData` name, pallet location name, Work Queue tasks), called from `AisleInitializer.RenumberAisle`; `ReachTruckOperator` holds the slot object across legs (`SlotName/SlotFor`, `_activeReservedSlot`, `_carrySourceSlot`). Test: Occupied/Reserved state and a pick SKU set on 01-12-00 / 01-12-A0 / 01-14-B1, then a rack prepended at (34, 82) through `HalActions.Place`. All three moved to 01-14-00 / 01-14-A0 / 01-16-B1, the old names were left with the right (shifted) data, and the log read "Moved ... of 96 rack address(es)". The only releases were the two fake test pallets. This IS a warehouse change: the gate streak restarts on the next block.
- **Block 24 handoffs (child session's diagnosis, not fixed):** Kenneth OG2292 d2 = like block 20, a jack's turn at the aisle-1 start held by a reach truck AND another jack, gave up after 15 s, watchdog fired. Gloria OG3297 d3 = her jack in aisle 2 asked a jack 2.9 m ahead to make way, but make-way (`EquipmentBattery`, commit `16a05b89b`) only moves an IDLE, empty machine, so it never moved; her legs stalled 6-15 m short until the watchdog. Next machine fix = jack-vs-jack make-way. Block 18's "repeating" overlap at (22, 82) also had Racking spend ($2,720): very likely the same mid-block renumber, not a putaway bug. No building during gate blocks.
- Not yet seen firing in a block: the `ReplenishmentService.PalletStandingAtFace` guard (overlap prevention). The block 18 record-vs-shelf mismatch is still unrepaired.

**Tad's idea, NOT built (do it only if aisle jams show up again):** real-life "two-bay rule": a reach truck that is WORKING (putaway / replenishment) gets priority and everyone keeps 2 bays away in front and behind it; jacks whose next bay falls in that zone wait outside it or pick another bay first, until the truck moves off. Tad does NOT want a whole aisle handed to a reach truck (nobody would pick). Make it a local zone around the working truck that times out so one stuck truck cannot hold the aisle. Block 20 did not need it (the blocking truck was idle).

**Start-up on this PC (worked today):** Unity open and focused, `refresh_unity` (force/all/compile request), check `Library/ScriptAssemblies/GameCore.Simulation.dll` newer than the edited `.cs` and 0 `error CS`, `execute_code` (action "execute") with the settings line from the 2026-11-30 section, `manage_editor play`, then watch for "Block N started on day 1 at 3x". **On this PC the live log is the project's `Logs/Editor.log`** (the AppData one is stale); it is cumulative within a Unity session, so old "Block N started" lines match: grep for the exact next number. After a block the report is `Assets/_Project/Docs/Playtest/Block_N.md`. A "PLAYER block 1002 RESUMED" line appears before HAL starts: harmless leftover from Slot 1 (adds a START-STATE repeat line to `BugLog_Block_1002.md`, not scored).
**Still open:** pick-face record vs shelf disagreement; SKUs 864209 / 983721 "no pick slot assigned - using limbo fallback" ("2 item(s) need a pick face but no free pick slot fits" shows each block, cost nothing so far); the 45 degree end-of-aisle park heading; blocked-turn freezes beyond the timeouts; one-off 12.7 m receiver refusal (not seen since). Tad still wants the single biggest issue in plain English after each block, classed real bug / bot decision / detector noise / save leftover.

## PASS-OFF — 2026-11-30 NIGHT (Tad moving to another PC): step 1 gate count is 0, next = start-up then run block 19 (do NOT run it before pulling)

**Setup this session.** Tad built a clean two-door layout, saved in window "Slot 1" (`Assets/_Saves/slot_0_data.json`, "Clean Start Block", no orders). `PlaytestBotSettings.asset` has `startFromSlot: 1`
(window numbering). **Saves, blocks, metrics and scoreboards are now tracked in git** (`Assets/_Saves/*`; autosave*/bot_block_*/quicksave*/qa_* ignored), so a pull brings everything. HAL blocks now **stop Play by themselves**
at block end (`stopPlayAtBlockEnd`, `FinishBlock`). Block numbers come from the scoreboards (next HAL block = 19).

**HAL blocks on the new layout (3 days, 3x, slot 1, planner off):** 12-16 earlier, then 16 = 92.9, 17 = 85.8, 18 = 90.0. What changed between them:
- Block 16: after the AisleFlow corner fix (`5081a47ef`: aisle-end points 1.2 m off the wall, reachable, eased corners) the aisle-2 PathPartial jam stopped. HAL buys up to vendor minimums (`d508b86c8`) and signs bulk offers it can cover (`a5eb72024`, `BulkBuyToCover`).
- **Block 17** (4 x "made no progress on order", 3 orders): the stall was in the jack PARKING phase after staging. Two jacks held each other behind `MheClipGuard`; `MheTravel.Turn` / `Straight` waited 30 / 45 SCALED seconds
  = 10 / 15 GAME minutes (1 scaled s = 20 game s), which equals the selector's 10-game-minute no-progress watchdog, so the watchdog fired first and logged a stuck machine. **Fix (block 18 proved it: 0 handoffs):**
  `TurnWaitMax` 30 -> 15, `StraightWaitMax` 45 -> 18 (`MheTravel.cs`), and `ParkJack` gives up after 18 scaled s and leaves the jack where it stands (`OrderSelectionTaskDriver.PalletJack.cs`). Rule: a scripted wait must stay well under 10 game minutes.
- **Block 18 = 90.0** (54 plt, +$96.9k, 0 fined, reliability 80) but one **OVERLAP** at (22, 82), d3 13:45: pick face 01-16-00 held a half-picked pallet (74 cs left) while its record read Available, so a hot replenish (SKU 864209 from 02-01-A1)
  set a second pallet on it. Seen in blocks 14, 15, 18 at different cells = repeating. SKUs 864209 / 983721 also log "no pick slot assigned - using limbo fallback" (a pick-face assignment gap; related to the open "pallet recorded in ANOTHER SKU's pick face").
- **Fix just built (compiled, UNCOMMITTED until this note's commit, NOT yet seen in a block):** `ReplenishmentService.PalletStandingAtFace` (same 0.9 m / 0.8 m-height test as `LocationRegistry.ReleasePhantomOccupancy`) skips a pick face that has a pallet standing on it
  in both `ScanForReplenishmentNeeds` and `RequestHotInternal`. Log to look for: "[ReplenishmentService] Pick face X reads Available but pallet 'id' stands on it ... not replenishing it" (throttled 60 s). It only PREVENTS the stack;
  it does not repair the record. If that warning shows up, the real cause is whatever left the face's record free while a pallet stood there (suspects: the pallet's record under another SKU's face, or a status reset). Find it from the pallet id in the line.
- **Tooltips (UI, seen working, commit `55d9387f8` pushed):** inbound truck card lists PO items with red "N needed for OG#### (due ...)" lines; a shipped outbound order shows "N out of M plts. shipped" and ordered vs shipped per SKU (`LoadProgressCard.cs`).
- Tad's other requests this session are done (bigger Save/Load window + Nunito Sans, Resume Shift popup matches it, aisle-end curve).

**Gate status:** 0 of 3. Block 17 failed on stuck-machine handoffs, block 18 on the overlap. Three consecutive blocks with NO code change must each show shipped orders, zero door deadlocks, zero stuck machines, zero lost pallets, positive profit.
**Start-up on the new PC:** close Unity, `git pull` (branch `polyperfect-men`), open Unity, wait for compile (0 `error CS`; `Library/ScriptAssemblies/GameCore.Simulation.dll` newer than the `.cs` files), UnityMCP `set_active_instance`, then `refresh_unity` (force/all/compile) BEFORE Play,
then `execute_code`: `var s = UnityEngine.Resources.Load<GameCore.Diagnostics.PlaytestBotSettings>("PlaytestBotSettings"); s.startFromSlot = 1; s.buildOnly = false; s.gameSpeed = 3; s.pauseAtBlockEnd = false; s.plannerEnabled = false; s.stopPlayAtBlockEnd = true; GameCore.Diagnostics.HalBuilder.SetLaunchPrefs(); GameCore.Diagnostics.PlaytestBot.AutoObserveSuppressed = true;`
then `manage_editor play`; the log line "Block N started on day 1 at 3x" proves it began (read `%LOCALAPPDATA%\Unity\Editor\Editor.log`). A block takes ~70-75 real minutes and ends itself. Reports: `Assets/_Project/Docs/Playtest/Block_N.md` + `BugLog_Block_N.md`.
**Still open / not built:** pick-face record vs shelf disagreement (above); the 45 degree end-of-aisle park heading; possible blocked-turn freezes beyond the timeouts above; one-off receiver refusal at 12.7 m (block 14/15, not seen since); HAL-as-competitor AI is roadmap step 7, do not build unasked.
Tad still wants the single biggest issue in plain English after each block, classed real bug / bot decision / detector noise / save leftover.

## PASS-OFF — 2026-11-29 EVENING: seven jack / order-stock changes built for the NEXT block (compiled 0 errors, UNCOMMITTED, not yet seen in a block)

HAL block 10 = 63.6 (reliability 32.8, 4 fined, OG5058 stuck Staged with 12 unpickable cases). Causes found live, all in `memory/project-aisle-bay-pair-jam-2026-11-29.md`:
- **Jack jams in aisles** (not collisions: all machines are kinematic): a jack's heading followed the avoidance velocity (40-60 deg off its path), its 1.25 m avoidance radius left 5 cm to pass a parked jack in a 4 m aisle, a stalled jack re-rolled its avoidance priority and shoved the one in front (agent 4.1 m/s vs 1.6 desired), and the machine copied the agent with no speed limit. Fixed in `MheTravel.Leg` (jacks only), each behind a public static switch: `ShrinkJackRadius` (0.9), `JackFaceThePath`, `JackStepCap`, `JackStablePriority` all ON; `JackKeepClear` is OFF because it caused 23 stalls vs 1 in a smoke test (see the memory note for what a usable version needs).
- **Blank reserve slot after a failed pallet pick**: the lift clears the slot, the delivery leg fails in the jam, the abort sets the pallet back but never restored the slot record, so replenishment could not see the stock and an order waited for ever. `ReachTruckOperator._carrySourceAddress` + `RestoreSlotRecord` / `ReoccupyReserve`.
- **Restock hold with nothing to restock from** (`OrderService.ServiceAwaitingRestock`): real reason logged (`ReplenishmentService.RequestHot(sku, out reason)`), cut when `CanRestockSoon` is false and nothing is inbound, and a Staged order with everything aboard is released short (`ReleaseOrderShort` marks it Loaded) at slot end / driver give-up.
- Not fixed: a pallet recorded in ANOTHER SKU's pick face (BBQ Sauce in 02-01-00) is invisible to replenishment; the 45 degree end-of-aisle park heading; the blocked-turn (`MheClipGuard`) freeze; the truck watchdog gaps (`CheckStuckTask` ignores a truck with no active task or one carrying a pallet).
- **Test-Play trap:** entering Play auto-starts a player block after ~5 s and overwrites slot 7. Back up `slot_6_*`, `metadata.json` and the autosaves first and call `GameCore.Diagnostics.PlaytestBot.Instance.StopBot()` at once.
- `OrderSelectionTaskDriver.PalletJack.cs` and `Actors/AisleFlow.cs` (one-way aisles) hold ANOTHER session's uncommitted work: commit only your own hunks.

## PASS-OFF — 2026-11-28 EVENING (Tad moved PCs): read `docs/HANDOFF_2026-11-28_core_loop_blocks.md` FIRST

HAL blocks 1-5 = 48.8 / 69.3 / 62.2 / 76.2 / 60.4 (block 6 stopped). Biggest open issue: jacks and selectors stall (137 `[MheTravel]` stalls, "no progress" handoff loops hold trucks at the dock).
Pick slots were short (44 for 50 items); Tad built a new aisle in **Slot 7** (now 56 pick slots) - **saves are NOT in git: copy `slot_6_data.json` (+ thumb + metadata) from `%USERPROFILE%\AppData\LocalLow\SavageDev\Warehouse\Saves\`**.
Commits today: `5cf7160d6` (detector + start-state window), `ab822e741` (stranded-Loading repair), `e9f36e348` (forks 0.2 m + lower at job end, orphan pallet into a lane, one empty pallet per one-pallet trip).
Tad wants the single biggest issue in plain English after every block, classed as real bug / bot decision / detector noise / save leftover. Reach trucks must never drive with forks up.
**The step 1 gate was rewritten around the warehouse floor (Tad said yes, 2026-11-28):** 3 blocks in a row, no code change between them, each with orders shipped, zero door deadlocks, zero stuck machines, zero lost pallets, positive profit. On-time no longer gates (bot-driven). See the "Current focus" paragraph and `PlaytestBot.FloorBlocker`.

## PASS-OFF — 2026-11-28 morning: ON-TIME SCORE CHANGED (Tad asked; read with the night section below)

Commit `1a3bbab96` (compiled 0 errors, NOT yet seen in a live block). The on-time component (weight 10) is now two halves averaged 50/50; a half
with no orders drops out, neither = 0. Rule text lives in the `warehouse-strategy` skill ("On-time score"); code is the "ON-TIME SCORE" block in `PlaytestBot.cs`.
- **Outbound:** credit per order by how late it shipped vs `DockScheduleService.DeadlineMinute` (the fine's deadline): 1.0 up to 15 min late, straight
  line to 0 at 4 h (`OutGraceMinutes` / `OutZeroMinutes`), weighted by pallets. A booked order still unshipped past its deadline counts live, its credit
  falling while it waits. Outbound % = sum(credit x pallets) / sum(pallets).
- **Inbound:** pass/fail. On time = truck docked by the end of its booked slot, or check-in + 72 min (`GateToDoorMinutes`) if the driver checked in after
  the slot started. Still waiting past that / driver gave up = late; no-show = not counted. New static events `TruckController.InboundCheckedIn` / `InboundDocked`.
- **Hover the On-time row** (HAL summary window) for a live breakdown: each half's %, then every order that cost points, worst first, with the points it
  cost (they add up to the points missing). `PlaytestBot.OnTimeBreakdown`. Per-order entries + inbound pending/judged sets ride in `BotState` (player blocks survive a save).
- **Not comparable:** on-time numbers of blocks before 2026-11-28 used shipped-without-a-fine / all judged. The step 1 gate (>= 80% on time) uses the new number.
- Known gaps: an order shipped inside the 15 min grace still pays its fine but scores full credit; an order never booked on a door is not in the outbound half.
- Next block, check: the On-time goal row reads "out N% over P plt ... | in N%, X of Y POs at a door on time"; the hover lists late orders; an inbound late
  docking writes "inbound PO got a door late (N min past its due time)" in the report's late-orders list.

**Score box (commit `f765aa55c`, compiled 0 errors, NOT yet seen in game).** `PlayerScoreHud` (the live player score at the top / docked in the tray) now has
two more lines: a countdown "DAY N OF 3 - 1d 06h 12m left" (game time to midnight ending the last day, `BlockStartDay + daysPerBlock`; orange in the last
6 game hours) and "HAL's best" + "Your best" (best finished player block from `PlaytestBot.LoadPlayerHistory`, now public; green "NEW BEST PACE" while
the live score is above it). Box is 300 x 146 floating, 260 x 116 docked. Player blocks are 3 days (`PlaytestBotSettings.asset` daysPerBlock 3, unchanged).
- **The block stops itself** (Tad asked): `PlaytestBot.Update` checks every frame; at midnight ending day 3 `FinishBlock` scores, writes `Block_N.md` + the
  player scoreboard, sets `Time.timeScale = 0` and shows the results. Safe to stop Play after that. Stopping Play EARLIER leaves the block unscored unless
  the game was saved (the block rides in the save and resumes on load).
- Block 1101 (74.3) never finished, so "Your best" shows 1100's 63.8 unless 1101 was recorded. (Superseded: scores were reset, below.)

**Scores reset + HAL challenge from slot 7 (commits `ed8e2f53d` code, `afe781d30` archive; compiled 0 errors, NOT yet seen in game).**
- **Reset (Tad asked):** every old `Block_N.md`, `BugLog_Block_N.md`, `scoreboard.json`, `player_scoreboard.json`, `Scoreboard.md`, `changes.json`, `builds.csv`
  MOVED (not deleted) to `Assets/_Project/Docs/Playtest/Archive_old_scoring_2026-11-28/`. Old bests there: HAL 82.6 (block 80), Tad 63.8 (block 1100).
  Numbering restarts: HAL's next block is 1, the player's is 1001 (numbers come from the scoreboards). Do NOT move the old files back: new blocks would collide.
- **Old saved blocks are not resumed:** `BotState.scoringVersion` (`PlaytestBot.ScoringVersion` = 2). A save whose player block is older (e.g. slot 1
  `Built_Hired` holds block 1091) logs "...from before the 2026-11-28 score reset - not resuming it" and a fresh block starts. Bump `ScoringVersion` on the next reset.
- **Same conditions for HAL (Tad asked):** a FRESH player block (`StartBlock(true)`, not a resume) saves the game to **slot 7** ("HAL challenge: start of
  block N", `PlaytestBot.ChallengeSlot`, `SaveChallengeStart`) and logs "your starting point is saved in Slot 7". `PlaytestBotSettings.asset` now has
  `startFromSlot: 7`, so INITIATE HAL 9000 / NEW COMPANY loads slot 7 and HAL plays its own 3-day block from the same warehouse, stock, crew, cash, orders
  and clock (HalBuilder `fromSlot` path; its `StartBlock()` overrides the player state in the save). No slot 7 file = builds a new company as before.
  Slot 7 is overwritten at the start of every fresh player block: never keep a manual save there. Same rules both sides: 3 days, same scoring, planner off.
  Difference left: HAL runs at `gameSpeed` 3x.
- **Start-up note change:** the older start-up steps below set `s.startFromSlot = 0` in memory for a NEW-company HAL soak; that still works. For a
  head-to-head with Tad, leave it at 7 (the asset value).
- Next: Tad plays a 3-day block (check the slot 7 log line and the save window), then HAL runs from slot 7; compare the two reports.

**Jack spare pallet is clickable (commit `9315b3039`, compiled 0 errors, NOT yet seen in game; Tad asked).** The empty spare pallet a selector picks
up at the chep stack (rides the jack's tip until the order needs its second pallet) used to have its colliders switched off, so only the pallet being
picked opened a card. `SpawnSpareChep` now turns its colliders into triggers (a concave MeshCollider stays off) and adds `SpareChepClick` (Actors/SpareChepClick.cs,
holds the driver); `PlacementStateMachine`'s world click/hover maps a hit on it to `OrderSelectionTaskDriver.ClickTargetPallet` (= `ActivePallet()`), so
clicking either pallet opens the same order card. Once the second pallet starts it is a real `OutboundPalletBuilder` with its own card, as before.

**Player block 1001 (days 1-4) = 63.7, first block on the new scoring.** On-time ~92 (out 85% over 105 plt, in 100%, 31/31 POs), fill 93, throughput
84 plt vs 36, profit +$17k, reputation 0 -> 164. Reliability 30.5 again decides the score. Fines: OG3047, OG2044, OG6056 ($8,478). `Block_1001.md` on disk says
62.5: that is the STALE bot's report (below), not the real one. Fixes after it (commit `72d95bb94`, compiled 0 errors, NOT yet seen in game):
- **Two bots scored one block.** The bot's GameObject is `HideFlags.DontSave`, so it survives stopping Play; with Domain Reload off it kept running its block
  in the next Play session next to the new bot that resumed the block from the quicksave. Both finished (63.7 and 62.5); the stale one counted OG3047 twice
  and wrote the report last. Now `PlaytestBot.Ensure` destroys every other `PlaytestBot` (`DestroyStrays`, logs "Removed a second copy of the bot...") and
  `Update` destroys any bot that is not `Instance`. The duplicate 62.5 row was removed from `player_scoreboard.json` (backup in `%TEMP%\player_scoreboard_backup_2026-11-28.json`), so Tad's next block is 1002.
- **A finished player block restarted itself.** The auto-observer (`PlayerScoreHud.TryAutoObserve`) started "block 1003" on day 4 at once, and its
  `SaveChallengeStart` overwrote **slot 7 with the day-4 end state** (HAL can NOT replay block 1001 from it). `FinishBlock` (player) now sets
  `AutoObserveSuppressed = true`: no new block until a scene load. Slot 7 gets a fresh start when Tad's next block begins. Leftover `BugLog_Block_1003.md` is junk.
- **OG2044 sat Loaded at door 1 for 13 h (d2 17:00 -> d3 06:00, fined).** Pallet 1's plan task ended short, leaving 113489 x40 on a STOCKED face (02-02-00) on no
  live task's plan; the only live task (pallet 2) was planned for other SKUs with empty faces, so selectors handed it back for ever, and
  `FileContinuationSelect` never runs while any OrderSelect is live. New `OrderService.StockedCasesOutsideLivePlans`; `HandPlanTaskBack` drops the task's plan
  (`PlanText = null`) when such cases exist, so it becomes an ordinary trip. Log: "...sit on stocked pick faces and are on no live pallet's list - this pallet takes them instead (plan dropped)".
- **Not fixed, known:** the DOOR-DEADLOCK check (`PlaytestBot.CheckDoorDeadlocks`) matches an order to ANY outbound truck at its door number, so OG3045/OG3054
  (staged early for later trucks) were reported while the truck actually stuck was OG2044's. Also seen at the quicksave load (d1 23:07): slot 01-04-01 phantom
  Occupied x25, a ghost record in lane 2E, an A Chep overlap at (19, 86), and 4 `MHEBoundary` errors (jack at z 60-64 and reach truck at x -19.26 put outside).
- Next: Tad plays block 1002 and checks the slot 7 line at the start, a single DONE at the end with no new block, and the "plan dropped" line if a face runs dry; then HAL from slot 7.

**HAL blocks 1-2 from slot 7 + hot-restock fix (commit `1b8e5fb78`, compiled 0 errors, SEEN WORKING in block 2).** Both blocks started from the SAME
slot 7 (Tad's block 1001 END state, day 4, saved 12:04 by the accidental block 1003 - not Tad's start, so not a fair head-to-head; HAL also played days 4-6,
Tad days 1-3). Run at 3x, planner off, started via `execute_code` settings + `manage_editor play` (start-up steps above). Both runs logged "Removed a second
copy of the bot..." at Play start: the stray-bot fix works.
- **Block 1 = 48.8.** Four LOADED trailers sat 9-11 h "held for the hot restock" (OG4050, OG4055, OG5057, OG5058, all fined); doors were tied up, so OG5059
  waited 7 h at the gate for door 2 ($6,122) and inbound was 55% on time. Cause: `OrderService.ServiceAwaitingRestock` ended the hold ONLY when the driver
  gave up (8 h past the slot), against its own "the booked slot still wins" rule. Fix: a Loaded order whose slot is over and owes nothing on an inbound
  shipment (`AppointmentElapsed && !OwedStockInbound`, the ship-short valve's test) drops the hold; the shorted cases are cut and the trailer leaves. Log:
  "...its slot is over and the pick faces were not restocked in time - the shorted cases are cut, not billed, and the trailer leaves with what is aboard."
- **Block 2 = 69.3 (+20.5), ONLY that change.** On-time 81.6 (out 63%, in 100%, 18/18 POs), 4 late / $6,010 fines (was 9 / $15,731), net +$92k (was +$28k),
  reputation 164 -> 165 (was -> 57), 5 bug incidents (was 12), fill 86.7 (was 92.9: cutting short costs some fill). The cut fired 8 times.
- Still late in block 2: OG4050 held until 22:12 (slot end 17:30) because its SKUs WERE inbound (rule: wait while stock is coming); OG5058 loading not finished
  until d6 02:33; OG4068 (763 cs) still being picked at its deadline ($3,815). "plan dropped" (the OG2044 fix) has not fired yet in any block: still unproven.
- HAL's reports are `Block_01.md` / `Block_02.md` (HAL numbering restarted at 1 after the reset).
- **Block 3 = 62.2 (-7.0), NO code change since block 2, same slot 7 start**: step 1 gate attempt FAILED (on-time 71: out 49%, in 93%; 1 DOOR-DEADLOCK;
  OG5077 never released, OG6080 458 cs still picking at its deadline; reputation 164 -> 134; profit +$60k). Same start + same code swung 69.3 -> 62.2:
  never judge a change from one block. The gate count restarts.

**Reliability hover breakdown (commit `ba83ae142`, compiled 0 errors, NOT yet seen in the game window; Tad asked).** Hovering the Reliability row
(HAL summary window) now shows each bug key sorted into a plain-words group ("Reach truck navigation (couldn't get somewhere)", "Door deadlocks",
"Pallets with no matching record / pallet ID", "Rack slots marked full with nothing in them", "Staging lane locks left on", ...), worst first, with the
incident count, the points that group cost (shares of the real reliability loss, so they add up) and one example line; groups with a REPEATING key say
"(N stuck in a loop)". Code: `PlaytestBot.BugKind` (bug category first, then the machine the line names via `WhoIsIt`, then the kind of failure) and
`ReliabilityBreakdown` (replaces the old one-line "biggest offender" text in `ExplainRow`). Checked on all 29 bug keys in the HAL + player scoreboards:
every one lands in a sensible group. A new kind of bug falls into "<machine>: other problems" / "Other warnings": add a rule to `BugKind` when that happens.

## PASS-OFF — 2026-11-27 night (read this FIRST; the afternoon section below still holds the start-up steps and HAL block plan)

**Where we are.** Branch `polyperfect-men`, all code committed + pushed (last code commit `db4ce0528`). Tad played player blocks 1100-1101 on
`C:\Users\tadsa\Documents\GitHub\03-29_REDO-BUILD` and fixed bugs between them. Block 1100 (days 4-7) = **63.8**; block 1101 was running at **74.3**
(Tad's best; HAL's best is 82.6, block 80) but has no written report yet. In 1100 everything except bugs scored ~max (on time 86.7, fill 93.5, throughput
156 vs 36, profit +$191k, reputation 100); the bug score (50% weight) was 31.6 = ~34 of the 36 lost points. **Bugs decide the score now, not the economy.**

**Tonight's commits (all compiled 0 errors; only #3 seen working live):**
| Commit | Fix | Log line that proves it in the next block |
|---|---|---|
| `e432c6b2d` | Jack: a staging slot with freight on both sides -> stay on the jack and re-resolve (was: walk off, leave cases on the jack, OG3016); rescue a loaded jack whose select task was already closed (reopens it); HAL scores an order fined in an earlier block and shipped in this one as late (`BotState.finedIds`) | "…has freight on both sides…", "…its select task was already closed - reopening it…" |
| `59990aae9` | The slot finder hands out the first slot with a free TIER (lanes stack 2 high), so it re-handed the same boxed slot for ever (OG7033, 1A-3 between 1A-2 and 1A-4). Boxed -> `TryFindReachableStagingSlot` (same lane, then the order's other lanes); new `InventoryService.FreeStagingSlotsInLane` | "…has freight on both sides - staging in 1B-x instead." |
| `9606a50f1` | `UIInputGuard` passed the Input System mouse (y UP) to `ScreenToPanel` (y DOWN): every window blocked a top-to-bottom MIRRORED patch of the world (camera froze under a pallet card). Same bug fixed in `SystemsLogWindow` wheel scroll and `ToolsWindowController.IsPointerOverWindow`. **Tad confirmed it works.** | - |
| `721168c8f` | `OrderService.FileContinuationSelect` returned early for pallet-PLAN orders (old SCRATCHES path, removed long ago), so cases in a face that was empty when a one-way trip passed and refilled later were never picked: big orders shipped short (6 of 13 bug kinds in 1100, "Still owed … (behind)"). Plan orders now get one ordinary follow-up trip once every planned pallet is done. "Staging short" warns only if a stocked face was AHEAD of the trip; "returning it to Open" is logged only when it really happens (`WillReallyReturnToOpen`) | "…a follow-up trip picks the rest", then "filed another trip for N case(s)" |
| `fa55f455a` | HAL's VEHICLE-STATIONARY counted a Load task whose trailer had not arrived (OG7033's task filed d6, truck gated d7 08:14: 5 false reports). New `TrailerLoadController.LoadTaskHasTrailer` (the loader's own test) | no VEHICLE-STATIONARY for a dock stocker with no trailer docked |
| `db4ce0528` | A dock stocker battery trip stalled 65x, 11 m short, beside another stocker parked in its door pocket (1.4 x 3.2 m box on a ~4.6 m apron). `DockStockerHome.SomeoneWaitingOn` was a stub (false) since the 11-20 rework. A stalled `MheTravel.Leg` now records the standing machine ahead (`NoteHeldBy`, after one 5 s stall round); `MheTravel.IsHoldingUp` feeds `SomeoneWaitingOn` and the existing make-way rule moves the parked one | "…is held up by 'X' standing N m ahead - asking it to make way", then "…moving out of the way" |

**Known limits / still open:**
- Make-way only moves a MANNED, idle dock stocker parked in a door pocket. "held up by" with no "moving out of the way" = the blocker is unmanned or charging (not handled).
- Plan-order follow-up trips: if a stocked face is truly unreachable, empty follow-up trips could repeat (same risk small orders always had). Symptom: the same order's "staging short" warning over and over.
- WHY a gap opened at 1A-3 with pallets beyond it is unknown (suspect a reach-truck pallet pick dropped further down the lane).
- Block 1101 FLOATING/OVERLAP at 1A-1: two restored outbound pallets adopted into one slot by the save load at d6 10:01 (`OutboundPalletBuilder.AdoptFullPallet` from `PlacementSystem.ApplySaveData`). Not looked at.
- "could not reach the mouth of lane 3A/3C (try 1/4)" once each; not looked at.

**Next steps:** (1) Tad plays a player block (or HAL block 81 per the afternoon list) and checks the log lines above. (2) The afternoon section's step 1 gate list still applies.

**Tools/gotchas learned tonight:**
- On THIS PC the running Unity writes `%LOCALAPPDATA%\Unity\Editor\Editor.log`; the project's `Logs/Editor.log` is stale. Read it with `[IO.File]::Open(p,'Open','Read','ReadWrite')`.
- UnityMCP `execute_code` works here (the `unity-mcp` server did not load; `unityMCP` did). To catch game-view mouse input from it, hook `UnityEngine.InputSystem.InputSystem.onAfterUpdate`; `EditorApplication.update` never saw the presses. Write probe output to `Logs/*.txt`; a recompile removes the hook.
- `git commit -m` from PowerShell splits a message containing double quotes into pathspecs: write the message to a temp file and use `git commit -F`.
- The bot's `Note()` incidents are not in Editor.log; they are in `BugLog_Block_N.md` with game timestamps.

## PASS-OFF — 2026-11-27 afternoon (for the next PC; read this FIRST, then the 2026-11-26 section below for start-up steps)

**Where we are.** Branch `polyperfect-men`, everything committed + pushed (last code commit `b5d5a0de7`; this notes commit sits on top). Roadmap step 1 (close the core loop).
Navigation is clean: blocks 78, 79, 80 (3x, new company, `Small_two_door_setup_NavTesting`) all had **0 bugs**, 0 receiver refusals / walk-outs / unreachable targets.
The 2026-11-26 NEXT items 1 and 2 (door-end stand spot for receivers; stock-out log lists the whole order) are BUILT and tested (commit `7562d3810`).
Block 80 = **82.6**: 2 orders shipped, 0 late, but net profit **-$60**, fill 62.9%, throughput 5 plt vs 36. The step 1 gate is NOT met and its count restarts: code changed after block 80
(below), so the first block that counts is the next one, and three in a row need NO code change between them (>=80% on time, no deadlocked doors, no REPEATING bugs, positive profit, ideally 7-day).

**What happened today (all fixed, pushed):**
| Block | Score | Shipped / late | What it showed |
|---|---|---|---|
| 78 | 60.0 | 0 / 2 | 8 `[MheTravel]` stalls: a reach truck parked in the 1.6 m gap between two charging bays was penned in by the jacks' new 4 m outline boxes (`MheStandingObstacle`). Fix `e93ca1413`: a machine docked at a charging station (`PalletJackParkingSpot.StationWithin(pos, 1.6)`) gets no box. Block 79 = 0 stalls. |
| 79 | 60.0 | 0 / 2 | Two 50-line Seafood orders picked 0 cases ("every pick face is empty - handing the task back"). Cause: **`slotAssignments` was EMPTY** (HAL's one-shot build-time `AssignPickSlots` gave up silently; blocks 75-76 had assignments, 77-79 none). |
| 80 | 82.6 | 2 / 0 | After `EnsurePickFaces` (commit `a27679ef0`): "gave 31 item(s) a pick face" on day 1, 8 more d2, 6 more d3. |

**Code changes this session:**
- `PlaytestBot.EnsurePickFaces` (every `Decide` tick, after `ReleaseOrders`): any SKU owed to an order / inbound / on hand with NO pick face gets the next free pick slot (walking order, `PickFaceFits`). `HalBuilder` no longer assigns pick slots at build (it used up every slot on SKUs nobody ordered).
  Tad's rule, recorded in the `warehouse-strategy` skill: HAL checks and assigns pick faces EVERY time stock is coming, like a player slotting an item when its trailer arrives.
- `MheTravel.Leg`: a stall within `NearGoalAccept` (1.2 m) of the goal counts as ARRIVED (caller's precise drive finishes it); a farther stall still fails, and its warning now ends with `Surroundings(...)` (agent velocity / want / stopped / priority + agents and non-carving obstacles within 4 m).
  Reason: block 80 had 2 jack stalls "0.9 m short" of bay 01-06, path complete, never moved. NOT geometry (an idle jack drives that same leg fine; `stoppingDistance` is already 0 in the leg; the rack clamp is off within 1.5 m of the goal). Cause unknown: something dynamic held it. The next occurrence will say what.
- Trailer card (`WorldHoverPopupUI`): order lines are merged by **SKU, not by description** (two "Tea" SKUs showed "1plt @ 1cs" Tea still to load all block). New status line "On a jack / forks, not in the lane yet: N". `OrderPalletCard`: a pallet still on a jack reads "On a jack, on its way to staging" instead of "Staged | Lane 1A". Compiled, NOT yet seen in a live block.

**Checked and is NOT a bug:** an order showing "Loaded" while its last pallet is still on a jack. `MarkOrderLoaded` runs when the loader finishes the lane; the late pallet flips the order back to Loading (`TripEndStatus`) when it lands; `AutoCloseLoadedOrders` will not ship while a pallet is in hand / staged in the lane / any pick is live, and the trailer waits (8 h driver patience). Cost = lateness only.
Still unproven (from older notes): "closed with a STAGED/IN TRANSIT pallet that never made the trailer".

**Next steps, in order:**
1. Start-up as in the 2026-11-26 section below (pull with Unity closed, 0 `error CS`, DLL newer than the `.cs`, UnityMCP `set_active_instance`, `refresh_unity` force/all/compile before Play, then the `execute_code` settings + `manage_editor play`). Also set `s.plannerEnabled = false`. This session's instance was `03-29_REDO-BUILD@05427db5` on `C:\dev\03-29_REDO-BUILD`.
2. Run **block 81** (3x, new company, NO code change). Check: `slotAssignments` non-empty in `bot_block_81.json` (`%USERPROFILE%/AppData/LocalLow/SavageDev/Warehouse/Saves`; read the SAVE, not the live static, which is wiped when Play stops); the "gave N item(s) a pick face" action lines; the Tea row and the new "On a jack" line on a trailer card; any `[MheTravel]` stall line (now with the surroundings dump).
3. Two more clean blocks for the gate. Profit must go positive: net was -$60 at 2 shipped orders, so the economy (below) probably decides it.
4. Economy (after the loop is stable): throughput 5 vs 36, fill 62.9%, only 2 orders released per block. HAL buys ~46 of a 50-line order's SKUs (4 lines have no stock). Use the `warehouse-strategy` skill first.
5. Tad: eyeball jacks at pick faces. A STANDING jack is a 1.0 x 4.0 m box (none inside a charging bay now); a MOVING jack is still only its agent radius. If machines still hit a moving jack's rear, give moving machines a rear avoidance body.
6. Small leftovers: the 0.2 m receiving-range near-miss in `ReceiverReceivingWorkflow`; the door-end receiver rule has no log line of its own (add one if you need proof it fires).
Do NOT start the tutorial (roadmap step 2) or anything from `FUTURE_IDEAS.md` until step 1 closes.

**Tools/gotchas learned today:** this PC has no Python on PATH (edit CLAUDE.md with the editor tool, not Python/sed); a block paused at its end keeps the scene alive, so `execute_code` can inspect live orders / pallets / agents / obstacles, but any `.cs` edit recompiles on focus and ends that Play;
use `set_active_instance` again after a bridge drop; `OutboundPalletBuilder` instances carry `OrderId`, `Stage`, `PlannedPicklist`, `CaseCountsBySku`; to test a jack leg by hand set `agent.stoppingDistance = 0` first (the leg does).
Uncommitted on purpose (bot noise, never commit with code): `Block_78/79/80.md`, `BugLog_*`, `Scoreboard.md`, `scoreboard.json`, `builds.csv`, `Metrics/*.json`.

## PREVIOUS PASS-OFF — end of day 2026-11-26 (start-up steps below still apply; its NEXT items 1-2 are DONE, see above)

**Where we are.** Branch `polyperfect-men`, everything is committed + pushed (last code commit `fa1d08d24`). Roadmap step 1 (close the core loop), navigation half.
Receivers, doorways, rebakes, ship-short holds and jack outlines are fixed. Block 76 (3x, new company, `Small_two_door_setup_NavTesting`) scored **86.9 with 0 bugs**,
the first zero-bug block: 34 pallets received, 0 refusals, 0 walk-outs, 0 not-reachable, 0 `[MheTravel]` failures, 2 orders shipped, 0 late.
What is still weak is the ECONOMY, not travel: throughput 6 pallets vs target 36, fill rate 61%, because HAL releases orders for SKUs it never bought.
Uncommitted on purpose (bot noise, never commit with code): `Block_7x.md`, `BugLog_*`, `Scoreboard.md`, `scoreboard.json`, `builds.csv`, `Metrics/*.json`.

**Start-up on the next PC:**
1. Close Unity, `git pull` on `polyperfect-men`, open Unity, wait for the compile. `Logs/Editor.log` must have 0 `error CS`, and
   `Library/ScriptAssemblies/GameCore.Simulation.dll` must be newer than the pulled `.cs` files.
2. UnityMCP: read `mcpforunity://instances`, then `set_active_instance`.
3. Before EVERY Play: `refresh_unity` (mode force, scope all, compile request) so no second compile kills the run. Then `execute_code` (action "execute"):
   `var s = UnityEngine.Resources.Load<GameCore.Diagnostics.PlaytestBotSettings>("PlaytestBotSettings"); s.startFromSlot = 0; s.buildOnly = false; s.gameSpeed = 3;`
   `s.pauseAtBlockEnd = true; GameCore.Diagnostics.HalBuilder.SetLaunchPrefs();` then `manage_editor play`.
4. A 3-day block at 3x takes about 70-75 real minutes (~1 game hour per real minute). Note `wc -l Logs/Editor.log` first and read only NEW lines.
   `tail -f` watches delivered nothing on this Windows box: poll by line count instead. The report is `Assets/_Project/Docs/Playtest/Block_N.md`.

**Next steps, in order:**
1. **Door-end stand spot for receivers** (Tad approved, NOT built). `ReceivingTaskDriver.TryLaneAwareStand`: also try the lane's dock-door end (step along -`DepthAxis`
   past slot 1, onto the apron) and use whichever end is closer. Door end only while NO truck at all is docked at that door (inbound or outbound: check every
   `TruckController.DockedAt`; `HasInboundTruckDocked` checks inbound only) and `TrailerOffloadController.IsLanePendingInbound` is false. The 6 m cap stays (Tad confirmed).
2. **Stock-out log line lists the whole order** (Tad approved, NOT built). `OrderSelectionTaskDriver.DescribeRemaining` uses `SelectableRemaining(order, li, taskId)`,
   which leaves out cases held by other selectors (OG2035 said 9 cs owed, 37 were cut). Use `SelectableRemaining(order, li)` and tag lines held elsewhere.
3. Test 1+2 together in ONE 3x block (separate log lines). Pass = still 0 REPEATING bugs, receiver refusals ~0, no "too deep in its lane" pallet stuck all block.
4. **Tad: look at jacks at pick faces.** A STANDING jack is now a 1.0 x 4.0 m box to other machines (`MheStandingObstacle`). A MOVING jack is still only its agent
   radius; if machines still hit the rear of a moving jack, give moving machines a rear avoidance body too.
5. Step 1 gate: three consecutive clean blocks (>=80% on time, no deadlocked doors, no REPEATING bugs, positive profit), ideally 7-day.
6. Then the economy: HAL must buy what its released orders need (fill rate) and grow demand (throughput 6 vs 36). Use the `warehouse-strategy` skill first.
   Do NOT start the tutorial (step 2) or anything from `FUTURE_IDEAS.md` until step 1 closes.

**Rules that bit today:** never edit scripts during Play (the compile kills the block); `execute_code` needs `action: "execute"` and fully qualified names;
when editing CLAUDE.md from a shell, use a Python script file (sed/inline Python mangled backslashes in Windows paths).

## LATEST — Receivers fixed, first 0-bug block (block 76 = 86.9) (2026-11-26 evening, `C:\Users\tadsa\Documents\GitHub\03-29_REDO-BUILD`; read this FIRST, NEXT list at the end of this section)

The "OPEN" receiver bug in the Thanksgiving handoff below is fixed. It was not one bug but a chain, caught live with probes (method at the end).
All fixes compiled clean and are committed + pushed on `polyperfect-men`. Verified in HAL runs at **3x**, new company, `Small_two_door_setup_NavTesting`.

**Root causes and fixes:**
1. **Doorways cut off from the building (the "is not reachable ... 9-17 m short" failure).** `NavMeshManager.UpdateRoutine` reused its NavMeshModifier list for up to
   5 s. `BuildingData` adds each wall/door's `ignoreFromBuild` modifier when it is PLACED, so a bake inside that window (HAL builds in seconds) baked the newest walls
   and shipping doors as solid geometry. A door panel down at bake time left a ~0.5 m strip with NO mesh at z 38.0-38.4 across both doors: the door strip (z <= 37.8)
   was its own island, and a receiver standing there reached no lane. Fix: every bake reads `NavMeshModifier.activeModifiers` (the package's live list).
2. **Rebake storm.** `AiNavigation.UpdateRebakeTrigger` forced a whole-warehouse rebake every 25 scaled seconds while any employee showed the no-waypoint "?" (a
   HAL-built company has ZERO `Waypoint`s): 183 rebakes in one block. This storm usually re-healed fix 1's cut, which is why the bug looked intermittent.
   Fix: re-scan for waypoints every 10 s instead (a rebake cannot create waypoints). Now 4 rebakes per block, all at startup.
3. **False arrival on a wiped path.** Every rebake toggles the surfaces, wiping agent paths; for a frame the agent reads `hasPath=false, PathComplete, remainingDistance 0`,
   which the task-seek (and equipment-seek) arrival test took as "arrived" (caught: 56.5 m and 19.5 m from target). Fix: with no path, arrived only if really on the
   target; otherwise re-issue the destination.
4. **Walk-out stranded receivers on a sealed island.** `UnstickWalkOut` (a straight slide that ignores walls for people) escaped to "any mesh the agent can't reach",
   which included a sealed strip outside the east wall (z ~55, x 11-16). Fix: `TryFindEscapePoint` also requires a complete path to >= 20% of up to 24 floor-tile
   anchors at the agent's level (`CollectEscapeAnchors` / `ReachesAnAnchor`; waypoints are useless as anchors, there are none).
5. **Walk-out fired on congestion.** Two receivers on one stacked lane slot blocked each other; the walled-in escalation slid each ~12 m across the building every 3 s.
   Fix: escalate only when the path is NOT complete. And `SeekPosition` on an agent disabled by a walk-out no longer reports arrival instantly (it produced bursts of
   12 refusals at 4.8 -> 14.4 m); the seek is stored and resumed after the slide. Instant arrival is KEPT for other disabled agents (a selector riding a jack relies on it).
6. **Receiver stand position (handoff item 4).** `ReceivingTaskDriver.GetStandPosition` stood on the pallet's left/right, which inside a lane is the next lane, where the
   dock stocker drops the next pallet (boxed in -> walk-out). Now: never on a lane cell; beside the pallet only where that is open floor (an edge lane), else just past the
   lane's open end (+`DepthAxis`); two receivers never share a stand spot (`s_standSpots`, reset in a `SubsystemRegistration` hook). Pallets not on a lane: old rule.
   Receive range = the stand spot's real distance + 1.25 m, min 3 m, **cap 6 m** (was 3 m, relaxed to 4.5 m). **Tad confirmed 6 m (2026-11-26): keep it.** A pallet
   whose stand spot is still past the cap is NOT claimed (`StandTooFar`) until the pallets in front of it are put away; then the receiver may stand in an
   EMPTY lane cell once nothing more is due to drop in that lane (block 75 had 16,783 refusals on one deep pallet before this).

**Evening (2026-11-26) — blocks 74-76 at 3x, new company, `Small_two_door_setup_NavTesting`, all committed + pushed:**
| Block | Score | Reliability | Shipped / late | Change tested |
|---|---|---|---|---|
| 74 | 63.5 | 54.5 | 2 / 1 (OG2025 fined $2,205) | receiver fixes 1-6 above |
| 75 | 65.4 | 52.2 | 2 / 0 | ship-short valve + stock-out log |
| 76 | **86.9** | **100 (0 bugs)** | 2 / 0 | deep-lane receiving + jack outline box |
Block 76: 34 received, 0 refusals, 0 walk-outs, 0 not-reachable, 0 no-progress, 0 `[MheTravel]` failures. FIRST zero-bug block. Throughput still 6 plt vs 36, fill 61%.

7. **Ship-short valve (`OrderService.AutoCloseLoadedOrders` + `OwedStockInbound`).** Block 74's OG2025 sat Loaded from d2 16:19 to d3 05:23 (8 h past its slot, fined) for
   5 pallet picks of SKUs with NO stock and NOTHING inbound; the valve only cut once the driver gave up (8 h). Now it also cuts once the slot is over if no SKU the order
   still owes is on a live inbound shipment. Block 75 OG2030: cut at slot end, shipped 17:30, deadline 17:38, not fined.
8. **"Staging short ... (behind)" was never a path bug:** every listed pick face had qty 0 (stock-out). `OrderSelectionTaskDriver.LogShortTrip`: a face WITH stock this
   trip couldn't take = the old bug warning; all owed faces empty = a plain `Debug.Log` stock-out line (not counted by the bot).
9. **Deep-lane receiving (block 75: 16,783 refusals on ONE pallet, receivers 6.2-6.6 m vs the 6 m cap).** `ReceivingTaskDriver.StandTooFar`: a pallet whose stand spot
   needs more than the cap is not claimed (logged once "too deep in its lane") until the pallets in front are put away; `TryLaneAwareStand` may then stand in an EMPTY
   lane cell (`LaneCellHasPallet`) when `TrailerOffloadController.IsLanePendingInbound` is false.
10. **Jack clipping (Tad's screenshot: machines rolling into a jack's 2nd pallet position, reach trucks driving over its back half).** `MheStandingObstacle` was a 0.9 m
   capsule on the pivot; now a non-carving BOX fitted to the machine's renderers (body, forks, carried pallets; skips `VehicleShadow*` and riders with their own agent),
   re-fitted every 0.5 s while standing. Measured live: jack 1.0 x 4.0 m, dock stocker 1.4 x 3.2, reach truck 1.3 x 2.9. Non-carving on purpose (carving would cut the
   selector's spot beside his jack). NOT covered: a MOVING jack is still only its agent radius to others. Not yet confirmed by eye: Tad to watch a busy pick aisle.

**Why fill rate is low (bot, not warehouse):** HAL releases orders for SKUs it never bought. OG2035: 5 of 18 lines (37 cs) had no stock all block (never purchased /
received) and were cut. Economy/bot-demand work, kept OUT of travel work (see roadmap).

**NEXT (in order):**
1. **Door-end stand rule for receivers (Tad approved, NOT built).** In `ReceivingTaskDriver.TryLaneAwareStand`, also try the lane's DOOR end (step along -`DepthAxis` past
   slot 1, onto the apron) and stand at whichever end is closer; door end only while NO truck (inbound OR outbound - check every `TruckController.DockedAt`;
   `StagingLaneAssignmentService.HasInboundTruckDocked` checks inbound only) is docked at that door and `IsLanePendingInbound` is false. Slot-1 pallets then receive
   from ~1.5 m; the 6 m cap stays.
2. **Stock-out log lists only this task's share (Tad approved, NOT built).** `DescribeRemaining` uses `SelectableRemaining(order, li, taskId)`, which subtracts other
   selectors' reservations, so OG2035's line said "2 SKUs, 9 cs" while 37 cs over 5 SKUs were cut. List the ORDER-wide remainder and tag lines held elsewhere.
3. Test 1+2 in ONE block (both small, separate log lines), then two more clean blocks toward the step 1 gate (3 consecutive clean blocks, ideally 7-day).
4. Tad: eyeball jacks at pick faces for clipping; if moving jacks still get hit, give moving machines a rear avoidance body too.
5. Thanksgiving list leftovers: jack stall 1.4 m short of 01-03 (not seen since). The stuck walk-out is still a straight slide that ignores walls for people.

**How the bug was caught (reuse this):** `execute_code` installs `Application.logMessageReceived` / `EditorApplication.update` hooks that persist into Play (Domain
Reload is off for Play entry, but any compile wipes them: reinstall after every compile). They write to `Logs/NavProbe*.txt`, never the console, so the bot does not count
them. The decisive tools were: a per-frame "seek ended far from its target" watcher (state the frame before), a door-strip -> lanes `CalculatePath` check, a
`SamplePosition` profile along a line (found the 0.5 m gap), and `NavMeshBuilder.CollectSources` with the manager's own markups (showed door/wall meshes being baked).
Also learned: after a forced compile, Unity can recompile AGAIN at the first asset refresh in Play (portraits written by hiring), which kills the run: use
`refresh_unity` with scope all / mode force BEFORE Play so the import and compile happen together.

## HANDOFF — Happy Thanksgiving (2026-11-26, morning; the receiver "OPEN" item below is FIXED, see LATEST above)

Branch `polyperfect-men`, everything below is committed and pushed. Pull with Unity CLOSED, then open Unity.

**NEXT STEPS, in order (Tad, 2026-11-26: "make a note of next steps for my next session on another PC"):**
1. `git pull` with Unity closed; open Unity; wait for the compile; check `Logs/Editor.log` for `error CS` (expect 0). Confirm the UnityMCP bridge with `mcpforunity://instances`.
2. **Catch the intermittent receiver navigation failure** (details under OPEN below). Run a new-company HAL block as in "How to run the test", and BEFORE the failures start install the
   `Application.logMessageReceived` diagnostic hook via `execute_code`. When the first `is not reachable` / `cannot reach task position` warning appears, dump the reachability grid from
   that employee's position (both agent types) and the carving-obstacle count around them, WITHOUT stopping Play. Then fix the root cause (suspects: lane-mouth carving from floor pallets,
   a navmesh rebake in progress, an employee on the yard layer under the building).
3. Run at 3x, not 8x, for any result you intend to trust (8x steps are 0.33 s per frame and can cause their own travel failures).
4. Small fixes after that: the 0.2 m arrival-vs-receiving-range near-miss in `ReceiverReceivingWorkflow` (4.7 m vs max 4.5 m); the jack stall 1.4 m short of rack bay 01-03; the
   "no reachable pick location ... staging short" warnings on big Seafood orders.
5. Then the step 1 gate: three consecutive clean blocks (>=80% on time, no deadlocked doors, no REPEATING bugs), ideally 7-day. Throughput (0-2 pallets vs target 36) is an economy /
   bot-demand problem, NOT travel: keep it out of the navigation work.
6. Do NOT start the tutorial (roadmap step 2) or anything from `FUTURE_IDEAS.md` until the loop closes. Never commit the bot's report / metrics files with a code change.

**Fixed today (3 commits, all compiled clean):**
1. `4a601bb45` `ReachTruckOperator`: the "resume already assigned task" path started `PalletPickRoutine` without `TryBindPalletPickSource`, so a PalletPick with no PalletId
   (cleared on save load) ran with an empty pallet id and aborted "missing pallet". It now binds first (or hands the task back).
2. `b7c4f033b` `MheTravel.Leg`: the "lost path" check ran BEFORE the arrival check. A long frame (low fps / 8x: a reach truck moves 1-2 m a frame) steps the agent straight onto
   the goal, it consumes its path (hasPath false), the leg read that as lost, re-seated the agent a frame behind the machine and failed after 12 re-asserts, 0.7-2.4 m short.
   Arrival is now judged on the agent first. Also logs a warning "GOAL OUTSIDE BUILDING" if a leg's snapped goal fails `MHEBoundary.IsInside` (never fired yet).
   `[MheTravel]` failures per 3-day block at 8x: **134 -> 4 -> 2 -> 2**.
3. `41f43b54d` `AiNavigation`: no false "cannot reach task position (path invalid)" warning when the employee is already within 1 m of the target (it was a false bug incident).

**HAL blocks (new company, 3 days, 8x, `Small_two_door_setup_NavTesting`, bot planner off, no code change between 75/76/77):**
| Block | Score | Reliability | Shipped | `[MheTravel]` fails | Notes |
|---|---|---|---|---|---|
| 74 (before fix 2) | 28.2 | 36 | 0 | 134 | |
| 75 | 44.4 | 21 | 2 | 4 | receiver flood (below) |
| 76 | 60.2 | 67 | 2 | 2 | clean, 6 bug incidents |
| 77 | 20.2 | 20 | 0 | 2 | receiver flood again: 274 unreachable-target events, 303 refused receiving |

**OPEN, the next thing to do: intermittent human-receiver navigation failure.** In blocks 75 and 77 (not 74/76) two receivers (75: Ann Peterson / Ruth Murphy; 77: Joshua Ramirez /
Jonathan Scott) log `[AiNavigation] ... task target (...) is not reachable - the partial path ends 12-17 m short` ~25x each (REPEATING), then `[ReceiverReceivingWorkflow] Arrival callback
fired ... employee is N m away (max 4.5m) - refusing to start receiving`, `receive workflow cancelled (out of range)`. Targets are staging-lane slots (x -8..-3 and +4.6..5.6, z 43-49).
Block 77 also had a reach truck `PathPartial` 22.7 m short of lane 2A (0.61, 50.31) from (-21.67, 54.59) (static `NavMesh.CalculatePath` also said PathPartial).
- What was ruled out: a PERMANENT gap. In block 76 a grid of floor points (x -30..12, z 38..58) was reachable from the yard spawn (-15.3, 0.04, 18.5) AND from inside (7.7, 47) in both
  directions. Idle employees at the yard spawn are selectors waiting for work (normal). A one-off `PathInvalid` from the yard to (5.6, 1.14, 48.1) at day 1 10:25 (block 76) was
  gone minutes later, so the cut is TRANSIENT or crew/state dependent.
- Prime suspects (not tested): carving `NavMeshObstacle`s on floor pallets / lane contents closing a lane mouth or aisle; a navmesh rebake in progress; an employee on the yard-level
  layer (y ~0.03) under the building footprint (a `stuck ... (12.00m to mesh)` line at y 0.0-0.3 inside x 11-13, z 43-45).
- How to catch it next time (this was tried once and Play ended before it fired): BEFORE the failures, install a hook with `execute_code`
  (`Application.logMessageReceived`; on a warning containing "is not reachable" / "cannot reach task position": find the employee `GameObject`, record position, `agent.isOnNavMesh`,
  `NavMesh.CalculatePath` status + end point to the target, `SamplePosition` of the target, count of carving obstacles within 3 m of the agent and the target). The moment a failure
  appears, ALSO dump a reachability grid like the one above from the failing employee's position (B reachable / . not) for BOTH agent types. Do not stop Play first.
- Smaller things: "arrival callback ... 4.7 m away (max 4.5 m)" is a 0.2 m tolerance near-miss in `ReceiverReceivingWorkflow`; "no reachable pick location ... staging short" on the big
  Seafood orders (pick faces `(behind)` other stock); one jack stall 1.4 m short of rack bay 01-03; one jack kept being dragged back by `MHEBoundary` near (3, 48.5) in an early block-75 run.
- The economy side is weak and separate from travel: 0-2 pallets shipped vs target 36, bot releases only 0-4 orders per block (see the demand cap notes below). Step 1 gate = three
  consecutive 7-day blocks (>=80% on time, no deadlocked doors, no REPEATING bugs); today's 3-day blocks at 8x are a regression check only.

**How to run the test (UnityMCP bridge, Unity focused, `Logs/Editor.log` is the evidence):**
1. `mcpforunity://instances` then `set_active_instance`. Check `Library/ScriptAssemblies/GameCore.Simulation.dll` is newer than the edited `.cs` and `Logs/Editor.log` has no `error CS`.
2. `execute_code` (edit mode): `var s = Resources.Load<GameCore.Diagnostics.PlaytestBotSettings>("PlaytestBotSettings"); s.startFromSlot = 0; s.buildOnly = false; s.gameSpeed = 8;`
   `s.pauseAtBlockEnd = true;` then `GameCore.Diagnostics.HalBuilder.SetLaunchPrefs();` then `manage_editor play`. HAL builds a new company, hires, buys, books and runs a 3-day block.
   These settings are changed IN MEMORY only (the asset on disk still says buildOnly 1, gameSpeed 3, startFromSlot 0). A domain reload resets them: set them again before each Play.
   (`startFromSlot = 1` instead loads slot 0 "FreshPlaytest 11-12" but that save has no crew / POs and does nothing: do not use it for a soak.)
3. Watch `Logs/Editor.log` by line number, NOT by text: it is cumulative across Play sessions and old "Block N started" / "BLOCK N DONE" lines match forever. Note `wc -l` before Play.
   The `Block N started` line proves the run began; then check the clock advances (`SimulationTimeService` in `GameCore.Economy`, `.Day/.Hour/.Minute`).
4. A script compile fired right after Play started once ("Requested script compilation ... Reloading assemblies"), which wipes the services (clock null, timeScale 0, editor looks hung).
   If the clock is null, stop Play and start again. Never edit scripts during a run.
5. 8x gives ~2.5 game-minutes per real second (the editor only manages 7-13 fps; each frame is capped at `maximumDeltaTime` 0.33 s), so a 3-day block is ~25-30 real minutes. Coarse steps
   can themselves cause travel failures: re-check anything odd at 3x. A WRITTEN `Block_N.md` (in `Assets/_Project/Docs/Playtest`) has the score, bug table and stack traces; the bot also
   rewrites `BugLog_*`, `Scoreboard.md`, `builds.csv`, `Metrics/*.json` (uncommitted noise: do not commit them with a code change).

**This clone:** today ran on `C:\dev\03-29_REDO-BUILD` (UnityMCP bridge live). The other PC is `C:\Users\tadsa\Documents\GitHub\03-29_REDO-BUILD`; same repo and branch.

## CURRENT WORK — NavmeshAgentRework: clean slate (2026-11-20)

Tad scrapped ALL the custom machine traffic code (MheMotor, MhePlanner, MheAisleMap, MheTraffic, the NavGrid / GridPlanner family, aisle turns / gates,
MheAvoidanceObstacle, test bench) because reach trucks crashed into everyone and jacks stuck on racks, forklifts and the foundation edge. Deleted with `git rm`
(recoverable from commit `725e4614c`). What exists now:

- **`MheTravel`** (`Actors/MheTravel.cs`) is the ONLY travel code: `Leg` = plain NavMeshAgent (updatePosition stays false, the transform copies `agent.nextPosition`),
  `Turn`, `Straight`. All machines + people avoidancePriority 50 (`AiNavigation.MachineAvoidancePriority`, `MheTravel.AvoidancePriority`). Callers: the 3 dock stocker
  `SeekViaNavMesh` bodies, `EquipmentBattery.NavTo/Face/MoveStraight`, `ReachTruckOperator.RtLeg` (`ReachTruckOperator.Travel.cs`), jack `DriveJackTo/JackFace/JackMoveStraight`.
- **One walkable area.** NavMeshManager no longer paints Dock Apron / Rack Aisle; ObjData `navArea` 3/4/6 and prefab modifier areas 3/4/5 were reset to 0; area names
  in `ProjectSettings/NavMeshAreas.asset` cleared. Only Walkable (0) and Not Walkable (1, walls/barriers) remain. NavMeshManager still builds the floor / stair /
  dock-top sources (needed for any walkable surface).
- **Dock stocker:** scripted choreography (offload/load, `DriveInternal` transforms, agent off while commandeered) UNCHANGED. Idle pockets: `DockStockerHome.WallGap` = 1.325 m.
- **Traffic code stripped too (2026-11-20, second pass):** deleted `EquipmentTraffic`, `EquipmentTrafficAgent`, `AisleTraffic`, `EquipmentTrafficTests`; removed the reach truck's
  `SeekViaNavMesh`, pass / go-round / jam-recovery / aisle gate / untangle code and the dock stocker spacing guard + yield-reverse in `AiNavigation`. `DockStockerHome` has no traffic
  knowledge (a restless stocker keeps still). Still present and still used by scripted moves: `MachineClearance`, `MheParking`, `DockApron`.
- **PathInvalid fixed (2026-11-20).** Causes found, all in how machines were set up, not the mesh: (1) prefab agent area masks (89 / 217 / 345) excluded the old custom areas, so jacks could
  not path anywhere near them: `AiNavigation.SetupAgentType` and `MheTravel.Leg` now set `areaMask = AllAreas`; (2) goal snapping used the default (Rat) agent type: now the agent's own;
  (3) a re-enabled agent keeps its old internal position: `Leg` always `Warp`s it onto the machine; (4) `ReachTruckOperator.Update`'s Manual-phase enforcement switched the agent off every frame
  (`_inTravelLeg` now exempts a leg); (5) other code (parking, watchdogs) disables an agent mid-leg: `GoIdle*` refuse while `MheTravel.IsTravelling`, and `Leg` re-seats the agent and
  re-issues the destination (12 times) when it finds it off or its path cleared. A rack anchor in an aisle has no MHE mesh: the leg ends at the nearest mesh point (8 m) and the caller's precise drive finishes.
  A 2-minute run at 3x: 24 legs, 0 `[MheTravel]` failures.
- **Dock stocker "fell below the floor" loop FIXED (2026-11-20).** A save loaded with a free dock stocker standing inside a trailer: the apron rule called that "inside", but there is no floor mesh in a trailer, so its agent
  dropped to the yard layer (y 0) and `MHEBoundary` put it back into the trailer, over and over. `MHEBoundary` now only remembers / restores spots with floor-level mesh under them and falls back to the mesh just inside
  the nearest dock door. Also: pallets under a machine no longer carve (`BuildingData.OnTransformParentChanged`). Still open: one reach truck task aborts with an empty pallet id (not a travel failure).

## PREVIOUS WORK (superseded 2026-11-20: all of this code is deleted) — One motor for every machine (MHE traffic rework, 2026-11-18, read this first)

All machine travel (pallet jacks, reach trucks, dock stockers, charge / park trips) now goes through **`MheMotor`**
(`Assets/_Project/Scripts/Actors/Mhe/`). Machines' NavMeshAgents no longer steer them. Full write-up, rules and test results:
`Assets/_Project/Docs/Playtest/MheTraffic_2026-11-18.md`. Short version:

- **Planner (`MhePlanner`)**: open floor = `NavMesh.CalculatePath` (MHE agent; new NavMesh area 8 "Rack Aisle", painted by
  `NavMeshManager.AddAisleSources`, is EXCLUDED), points pushed off walls / pallets for the machine's real size, a straight line-up before a headed
  goal, a straight "back out" first when starting somewhere tight. Inside an aisle = the aisle's own lane (`MheAisleMap`: faces, ends, travel =
  higher bays = the chevron), in by an end, gentle lane changes (18 deg, cap 30), out by an end. Jacks: low-bay end in, far end out, never back
  up more than 1.5 m. Reach trucks: either end, REVERSE along the lane instead of turning round, keep right / go round when traffic comes the other way.
- **Motor (`MheMotor`)**: pure pursuit on the machine's centre, turns about its centre. Sensor sweeps the full outline (forks, carried pallets)
  along the route: stops 0.25 m from machines (+0.6 m behind a moving one), 0.2 m from people, short of racks / walls / floor pallets. Right of way
  RT > DS > jack (a lower rank treats a higher rank's next stretch as occupied). Standoffs: the lower rank / the follower makes way (back off, or
  pull aside on open floor). Standing machines are driven round. Work spots: a leg's destination is reserved; another machine whose destination
  clashes and is not the nearer one stops at a holding line until the owner sets off. Aisle entry gate: one direction of moving traffic at a time.
- **Anti-clip guard** (`MheMotor.LateUpdate`, every machine, every frame): any move by anything (agent, hand-driven RT lane / rack moves) that comes
  within 0.1 m of another machine is undone. A motor machine that something keeps pushing into gets out of its way.
- **Jack specifics**: pick stop = parallel to the aisle, facing the chevron, 0.5 m off the face, pallet level with the slot; selector works in the gap
  and walks round the jack's end. `SpreadTripStarts` is OFF (trips always start at the lowest aisle/bay). Staging pivot: the jack's CENTRE drives
  onto the pivot point, turns, reverses in. The no-progress watchdog ignores a jack on a motor leg (the motor has its own limits: 2 min traffic,
  7 s no progress).
- **Test bench**: HAL tab > TEST SCENARIO > **RUN MHE TRAFFIC TEST (slot 6, 4 orders, 3x)**, or `GameCore.Actors.MheTestBench.Run(6, 4, 3f, 8f)`
  in Play. `MheTrafficProbe` logs `[MheProbe] CLIP / TOO CLOSE / IN RACK / ANGLE / HELD / FAILED`; `[MheTest]` lines give per-minute summaries.
  The bench suppresses the day-end recap (`DailyObjectivesHud.SuppressRecap`), which otherwise pauses the game.
- Old code still in the files but no longer called for travel: `ReachTruckOperator.SeekViaNavMesh` / grid leg / aisle gates, the dock stockers'
  `SeekViaNavMesh` bodies (now one-line motor calls), `OrderSelectionTaskDriver.AisleTurns.cs`.
- **This machine**: on 2026-11-18 Unity ran on THIS clone (`C:\Users\MURILLO\...\03-29-26 REDO`) with the UnityMCP bridge live, so tests were run
  directly. Check `mcpforunity://instances` first; the bridge drops for a few seconds on every Play entry / save load.

## PREVIOUS WORK — Pallet jacks back on the plain NavMeshAgent (2026-11-17; movement superseded by MheMotor above)

Tad scrapped the heavy scripted jack movement (grid planner legs, queue / pass / walk-out traffic code, jack avoidance tuning) because every change
made behaviour hard to predict. **Pallet jacks now use the NavMeshAgent for everything, and the driver deviates from it at exactly two points.**
Full description + what is verified: `Assets/_Project/Docs/Playtest/NavProgress_2026-11-17.md`. Short version:

- **Staging a pallet** (`JackStageRoutine`): pick lane + cell + slot, CLAIM the lane (`InventoryService.TryClaimLane`, closes it to every other machine
  from the moment it is chosen; released after the pivot), NavMesh to the lane's pivot point (`LaneAnchorPoint`, `StageAnchorOut` = 2.5 m out from the open
  end), turn on the spot to face away, reverse in until the pallet is on the cell centre, lower, raise forks, straight forward to the pivot, nav resumes.
- **Picking** (`DriveBayLeg`): nav to the aisle mouth (in line), then up the aisle to the pick's anchor (`ComputeBayPark`, jack parallel to the aisle); jack yaw is
  held within 25 degrees of an aisle's direction during every nav leg (`SteerJackYaw`, `AisleHeadingMaxDeg`); selector steps off, walks to the face, picks every
  case, walks back; next stop up to 3 bays ahead in the SAME aisle = straight guarded move (`TryStraightHop`), anything else = nav (out of an aisle by its far
  end, into the next by its low-bay end); a jack found moved off its stop between cases drives back (`RecoverIfMovedFromPark`). `MheAvoidanceObstacle` is on jacks.
- Pick order = ascending slot name (`OrderPickPath.SequenceKey`: aisle, bay, level, position). `SpreadTripStarts` can start a trip past the lowest slot.
- `AiNavigation.DriverOwnsMovement` (set while a driver holds a jack) switches off the jack's own patrol / stuck-rebake / walk-out; this was the "bouncing
  between waypoints" bug. A "selector pallet" holds only the LOOSE cases: full pallets of a line go to reach trucks as pallet picks (`FileReleasedOrderTasks`).
- Deleted: `OrderSelectionTaskDriver.GridLeg.cs`, `.JackTraffic.cs`, the jack grid switch. Reach trucks and dock stockers still have the grid switches (OFF by default).
  `OrderSelectionTaskDriver.AisleTurns.cs` (`DriveAisleTurn`, turn markers) is no longer called: dead code, not yet deleted.
- **Test save:** HAL tab (Dev Console key 1) > TEST SCENARIO > **BUILD 'ORDER SELECTION TEST' SAVE (slot 6)**: stocks every item, 10 unreleased case-pick orders,
  stops HAL, saves slot 6. Load the "three doors aisle" warehouse first. Book the orders on the Scheduler and release them yourself.
- **Status:** committed + pushed (`c27176ccc` on `polyperfect-men`). Compiles (Roslyn gate, 0 errors). Tad's first tests: "working better". Not proven: charging-bay
  lining up / one jack per station, hit recovery, aisle direction vs layout (aisle 2 enters at its low-bay end: confirm that matches the building), the stranded-load
  cleanup (deletes pallets of finished orders left on a jack), the rider's own `AiNavigation` "stuck... walking out" lines. Diagnostic: a short trip logs
  "staging short ... Still owed (pick faces with stock): ..." listing each pick face's stock.
- **TWO COMPUTERS (important):** Tad's Unity runs on `C:\Users\tadsa\Documents\GitHub\03-29_REDO-BUILD`; Claude's sessions have run on `C:\Users\MURILLO\...\03-29-26 REDO`.
  Same GitHub repo (`tadsavage/03-29_REDO-BUILD`), branch `polyperfect-men`. A Claude session cannot see Tad's Unity, console, logs or saves, and the MCP editor bridge is
  not connected: changes reach Tad ONLY by commit + push, then he pulls with Unity CLOSED. Ask him to paste console lines or screenshots instead of looking for logs.
- **Next:** Tad playtests; he sends console lines / screenshots of anything wrong. Then the A/B plan below (jacks on the NavMesh first), then delete the dead aisle-turn code.

## OLDER WORK — Grid navigation + traffic testing (2026-11-12; the JACK parts of this were removed on 2026-11-16/17, see above)

The MHE navigation (NavMeshAgent + `AiNavigation` seek + scripted moves + avoidance obstacles) is being replaced one role at a time by a grid
planner. Everything below is committed and pushed on `polyperfect-men`, and **every grid switch is OFF by default**. The 2026-11-02 playtest-benchmark
notes (blocks 29-33, the bot throughput cap, the cross-aisle layout, the `AiNavigation` backstop fixes) are archived verbatim in
`docs/history/09_playtest_benchmark_2026-11-02.md`. Handoff notes from the other session: `Assets/_Project/Docs/Playtest/HANDOFF_2026-11-12_nav.md`
and `HalStressScenario.md`.

### What exists (`Assets/_Project/Scripts/Navigation/`)

- `NavGrid` (data: blocked static + dynamic, per-cell cost, exit directions, aisle id + travel heading, no-smooth) <- `NavGridBuilder` (from `PlacementGrid`;
  a cell is blocked by a solid placed object (`MachineClearance.IsSolidData`) or by having no floor/foundation; aisles imported from live racks via
  `rackAisleFacing`, travel = toward higher bay numbers; a free cell touching a blocked one gets a clearance cost). `NavGridService` holds it and rebuilds
  when the placed-object count changes or after 30 s.
- `GridPlanner`: A* over (cell, 4 headings): forward, quarter turn, reverse (x2 cost). The machine's real outline is tested at every state. Jacks
  (`FollowAisleTraffic`) must face the aisle's travel direction on every aisle cell their outline touches and never back up an aisle; reach trucks go either
  way; dock stockers `AvoidAisles`. `PlanNearest` moves an unusable goal to the nearest fitting cell (<= 2 cells) and reports how far (the NavMesh snaps goals
  silently). Smoothing cuts open-floor staircases but keeps a 0.25 m margin to blocked cells and never enters aisles or their mouths.
- `NavDynamicLayer`: unmanned machines + floor pallets, refreshed at plan time (RT / dock stocker legs inflate machines by the 1 m vehicle buffer).
  **Manned machines are NOT in the grid** (the queue / buffer code handles them), so the planner has no notion of a crowd.
- `IMachineMover` (the seam) / `GridMachineMover` (generic: plan, scripted drive with `MachineClearance.StepBlocked`, re-plan round a stationary machine, no
  fallback). Used by the dock stockers.
- Role dispatch, each replacing ONLY the travel leg and keeping the queue / 1 m buffer / solid guard / aisle-exit stop: `JackLeg` in
  `OrderSelectionTaskDriver.GridLeg.cs` (replaces `JackNavLeg`); `RtLeg` in `ReachTruckOperator.GridLeg.cs` (5 call sites of `SeekViaNavMesh`); the three dock stocker
  `SeekViaNavMesh` copies (`TrailerLoadController` x2, `TrailerOffloadController`) hand to `GridMachineMover.DockStockerLeg`.
- **Tools > Navigation**: three checkable switches (Pallet Jacks / Reach Trucks / Dock Stockers = PlayerPrefs `NavGrid.Jacks/RT/DS`), "All back to NavMesh",
  and "Audit Reachability (in Play, paused)" (`NavAudit`, writes `Logs/NavAudit.txt`). The block start line prints which nav it ran on
  (`NavGridService.FlagSummary`). The switches are shared state: a script that sets them changes YOUR ticks.
- Tests: `GridPlannerTests` (16) + `EquipmentTrafficTests` (14) = 30 of the 35 EditMode tests, all passing (2026-11-14).
- 2026-11-14 review of blocks 42-51 and the next steps: `Assets/_Project/Docs/Playtest/NavReview_2026-11-14.md`. Step 1 done: the planner's
  start cells are exempt from `Fits` (every grid "no route" was "NoPath, 1 expanded" from a start overlapping a neighbour or an aisle cell).
  Step 2 (idle part) done: idle dock stockers wait in door pockets on the dock apron (`Actors/DockStockerHome.cs`, `EquipmentBattery`
  IdleRoutine / RestlessRoutine), no laps, make way when something is held behind them. Block 54: 0 stocker stuck (was 12), 0 cross-door failures.
  A dock stocker's pivot is near its FRONT (body ~2.6 m behind it): place it by its outline, and a full turn does not fit the 4.6 m apron.

### Evidence so far (be honest about what is NOT proven)

- NavAudit on the quicksave Play loads by default ("three doors aisle", 1208 placed objects, 2 aisles): all 60 pick locations reachable by jack AND reach truck on the grid AND the NavMesh, 0
  disagreements, goal shift 0.0 m. So layout geometry is not the problem; failures are dynamic (traffic, guards, stock).
- Live: jacks and reach trucks drove grid legs in short runs with no `[GridNav]` errors, and jacks followed aisle direction. The dock stocker leg was verified
  only through the generic mover on a jack. **Never run in a scored or recorded block.** A NavMesh baseline and a grid run both completed no putaway in ~130
  game-seconds on that quicksave (empty pick faces), so there is no throughput claim either way.

### Starting a run from a save (2026-11-12)

- `PlaytestBotSettings.startFromSlot`: 0 = INITIATE HAL 9000 builds a new company; 1-8 = it loads that save slot (numbered as in the save window; slot 8 =
  `slot_7_data.json`) and starts HAL's block from it with no building or hiring. Code: `HalBuilder.SetLaunchPrefs` (main menu button and HAL tab NEW COMPANY),
  the `fromSlot` branch in `HalBuilder.Start`, a slider on the HAL tab. A missing slot file falls back to building. The asset currently says 1.
- The HAL stress scenario (HAL tab > TEST SCENARIO > BUILD THE SCENARIO) builds large case-pick orders on a fully stocked warehouse and saves to **slot 8**.
- A loaded save restarts HAL's block, and a block number is reused until a block finishes. `plannerEnabled` fires one growth change at each block start
  unless `changes.json` already has a row for that block number: turn it off for any A/B so the crew is identical. For traffic recordings stop the bot first
  (`PlaytestBot.Instance.StopBot()`).
- Unity throttles when it is not focused (about 0.15 game-seconds per real second even at "8x"), and `execute_code` times out during a scene reload: live
  checks take minutes, and a long block needs a focused Unity.

### Test method and baseline (the other session's recorder)

`JackTrafficRecorder`: 5x, 08:13 -> 12:00, a few real minutes per run. Clean slot 8, jacks on the NavMeshAgent, 6 runs: crew picking 8-20%, held 39-62%; 69% of
held samples are the dock/staging corridor (z 48-59), where jacks, dock stockers and reach trucks all contend. Runs are chaotic (picking 3-21%, held up to
87% from the same start): never judge from one run.

### Next steps (agreed order)

1. Rerun NavAudit on the slot 8 layout (same building, expect the same result).
2. A/B on slot 8, ONE switch at a time (jacks first), 3-6 runs per arm, bot stopped, recorder on; compare held share and corridor share to the baseline above.
3. Grid wins -> make it the default. It does not -> try manned machines as a soft cost in the planner.
4. Then continuous HAL blocks (`pauseAtBlockEnd = 0`: `FinishBlock` ends with `if (S.pauseAtBlockEnd) Time.timeScale = 0f; else StartBlock();`, so the company carries cash,
   reputation and stock forward and the planner's growth changes compound unattended): run as a batch, then stop. `saveAtBlockEnd` still writes `bot_block_N`.
5. Delete the old NavMesh movement code only after a switch has held up over several blocks. Humans, rats and trucks stay on the NavMesh.

### Still true / open from the 2026-11-02 benchmark (details in the history file)

- Throughput is capped by the bot, not the warehouse: only `Contract_Starter` is ever on offer, bulk orders need 12 free pallets, so demand never grows.
- NavMesh goals at the floor edge or inside the rack block are snapped 1-1.6 m and reported as arrived; the grid refuses them (GoalBlocked / NoPath).
- Fill rate was falling because of stock-outs, not reachability.
- "B" was never done: the intended placement rule is *no lane cell more than one row from open floor* (staging at most 2 deep between aisles), which would make
  HAL's layouts correct by construction.

### Geometry reference (`three doors` / `three doors aisle`)

`PlacementGrid`: `CellSize 1.325`, `Origin (-66.3, 0.005, -66.3)`, 100 x 100 cells (about 8% have floor). World position = `Origin + cell * 1.325 + 0.6625`.

```
RACKS       x -37.81 .. -19.26   z 37.71 .. 49.64    (96 cells)
SHIP LANES  x -13.96 .. +9.89    z 41.69, 43.01, [cross-aisle], 46.99   (45 cells after the fix)
DOCK DOORS  x -11.31, -2.04, +7.24    z 36.39
FOUNDATION  x -47.09 .. +11.21   z 36.39 .. 49.64   (the loaded saves show floor up to z ~58)
```

The X aisles between the three lane groups are 3.97m (1.83m walkable after erosion). The Z cross-aisle is 2.83m clear / 1.83m walkable.

### Gotchas worth keeping

- Saves: `SaveSystem.SaveFolder` returns `Assets/_Saves` only if it is non-empty, otherwise `persistentDataPath/Saves` (`%USERPROFILE%/AppData/LocalLow/SavageDev/Warehouse/Saves`).
  Slot files are `slot_<index>_data.json`; the save window shows index + 1. Check the slot names in `metadata.json` before assuming which warehouse a slot holds.
- `PlaytestBot` is created with `HideFlags.DontSave`, so it does not show up in a GameObject search. Use the console (`[PlaytestBot] Block N started...`) to tell
  whether a block is running.
- `HalBuilder` has no editor menu item. It is launched by **INITIATE HAL 9000 on the main menu** (PlayerPrefs `HalAutoStart`) or the HAL tab's NEW COMPANY. With
  `buildOnly = 1` it builds, hires the crew, then pauses and hands over so you can save the result as a baseline.
- Editing any `.cs` while in Play mode triggers a domain reload that kills the running block (and strands reach trucks mid-carry). Stop the bot first.
- Static state survives between Play sessions (Domain Reload is off): `NavGridService` resets its statics in a `SubsystemRegistration` hook; any new static cache must too.


This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## ALWAYS consult the system skills first

When a task touches one of these systems, invoke its skill (`.claude/skills/<name>/SKILL.md`) BEFORE reading or editing code, and keep it current (add new gotchas/changes to the skill, not only to this file):

| Skill | Covers |
|---|---|
| `roadmap` | The agreed 7-step plan and scope guard; read at the start of planning and whenever a new idea comes up |
| `work-queue` | WorkQueueSystem task model, WorkQueuePanel (key 7), row phases, columns, live-signature refresh |
| `order-system` | Inbound (vendors, POs, shipments, Purchasing key 9) and outbound (contracts, negotiation, orders, scheduler key 0, close-out, fines), reputation |
| `inventory-system` | Pallets, SKUs, slots/locations, putaway, replenishment, staging lanes, persistence, inventory UIs |
| `finance-system` | MoneyService, EconomyService, PayrollService, FinanceCategory/GL lines, TopBar finance panels |
| `warehouse-strategy` | Tad's real planning rules (full-pallet vs case-pick, work-backwards timing, buy/book/release order) and how HAL 9000's decisions encode them; read before changing bot decisions, and add every new rule he explains |
| `physics-system` | PLANNED (not built): dormant-rigidbody cases, rack collapse, damage; see `FUTURE_IDEAS.md` |
| `lane_setup` | Dock doors, lane naming, LaneConfig |
| `racking-system` | Racks, chevrons, aisles, location naming |
| `ModularAvatarSystem` | Avatars, AOD, Blender pipeline |
| `unity:ui-uitk` | General UI Toolkit rules (note: most panels here are programmatic with inline styles) |

## Project Overview

This is a Unity 6 (URP) warehouse/facility builder simulation game. Players place objects on a 2D grid in a 3D world, with a simulated economy (money + time) and full save/load support.

**Unity Version:** 6 (project name: `03-29-26 REDO`)
**Render Pipeline:** Universal Render Pipeline (URP) 17.3.0
**Input System:** Unity Input System 1.18.0

## Development Commands

All development is done through the **Unity Editor** — open the project in Unity 6, then:

- **Play/Test:** Press Play in the Editor
- **Build:** File → Build Settings → Build
- **Run Tests:** Window → General → Test Runner (uses `com.unity.test-framework`)
- **Editor Tools (custom menus):**
  - `Tools/ObjData/Auto‑Assign Unique IDs` — assigns unique IDs to all `ObjDataSO` assets after creating new ones
  - `Tools/Checklist/Open Checklist JSON` — opens the dev checklist file
  - Window → `Build Phase Checklist` — shows the in-Editor checklist window

**Quicksave/Quickload (in Play Mode):**
- `F5` — quicksave to `autosave`
- `F9` — quickload from `autosave`
- `F6` — open the slot-based save/load window

**UI hotkeys (in Play Mode, number row — rebound from F1–F4 on 2026-06-26 to make room for 5):**
- `1` — Dev Console (`ToolsWindowController` — currently non-functional, see BUGS & ISSUES)
- `2` — Hiring Board
- `3` — Employee Roster
- `4` — Employee List
- `5` — Shift Manager (first draft, UI-only — see Economy & Financial Reporting System below)

## Architecture

### Core Systems

**Placement FSM** (`Assets/1. Scripts/1. FSM/`)

The heart of the game. `PlacementStateMachine` drives a stack-based FSM with five states:
- `IdleState` — hover inspection, popup display
- `RaycastPlacementState` — grid hover without placement
- `BuildState` — place new objects (click or click-drag for multi-place)
- `MoveState` — pick up and re-place existing objects
- `DeleteState` — remove objects with destruction animation

`PlacementController` translates UI button events (from `BuildMenuUI`) into FSM transitions. The FSM owns a `CommandHistory` for undo/redo (Ctrl+Z / Ctrl+Y, also available via UI buttons). ESC or RMB pops the state stack back to the previous state.

**Key rule:** Only `IdleState` drives the hover popup (`WorldHoverPopupUI`). All other states must not show it.

**PlacementGrid** (`Assets/1. Scripts/1. FSM/7. Math/PlacementGrid.cs`)

2D array of cell stacks (`List<PlacedObject>[,]`). Manages object stacking, height tracking, and world↔cell coordinate conversion. Default cell size is `1.33f` units. Object ordering within a cell is: Foundations/Grounds → Floors → normal objects.

After a save is loaded or objects are manually placed in the Editor, call `grid.RebuildFromRegistry()` to sync the internal grid state with `PlacedObjectRegistry`.

**Command Pattern** (`Assets/1. Scripts/1. FSM/6. Commands/`)

Every placement/delete/move action is wrapped in an `ICommand` and pushed to `CommandHistory`. Multi-cell drag-place uses `DragPlaceCommand`; batching uses `CommandBatch`. Commands execute immediately on `Push()` and support `Undo()`/`Redo()`.

**GameContext** (`Assets/1. Scripts/1. FSM/7. Math/TimeAndMoney/GameContext.cs`)

Scene singleton (`[DefaultExecutionOrder(-100)]`) that owns and initializes `MoneyService` and `SimulationTimeService`. Wires hourly cost deduction and daily spending resets. Reads `PlayerPrefs` for difficulty and save-slot routing in `Start()`, then bakes the NavMesh synchronously.

Difficulty levels (set via Main Menu, stored in `PlayerPrefs("Difficulty")`):
- `0` — Clerk (easy): $120k starting capital, 100% sell-back
- `1` — Supervisor (normal): $100k starting capital, 75% sell-back
- `2` — Manager (hard): $80k starting capital, 50% sell-back

**⚠️ Difficulty balance needs review** — numbers are placeholder, not playtested.

**MoneyService / SimulationTimeService**

Plain C# classes (not MonoBehaviours) held by `GameContext`, registered with `ServiceLocator`. `SimulationTimeService` runs at 1 real-second = 1 in-game-minute. `MoneyService` fires `OnMoneyChanged` on any balance change; hourly costs are applied via event subscription. `MoneyService` now takes a `sellBackRate` (0–1 float) that scales all deletion refunds — `DeleteCommand` uses `_money.SellBackRate` to compute the adjusted refund.

`MoneyService`, `EconomyService`, and `PayrollService` together drive the full economy — see [Economy & Financial Reporting System](#economy--financial-reporting-system) below for the complete picture (GL_Line cost tracking, wage tiers, overtime, the 4 TopBar reporting panels).

### Data Model

**ObjDataSO** (`Assets/1. Scripts/3. ScriptableObjects/SO Scripts/ObjDataSO.cs`)

ScriptableObject describing a placeable item: `id` (unique int), `prefab`, `cost`, `hourlyCost`, `category`, `GL_Line`, `footprint` (Vector2Int), optional `customShapeOffsets`, stacking rules, pathfinding flags, and special behavior flags (`isFloor`, `ClearsGridAfterPlacement`, `ignorePlacementRules`).

`GL_Line` is the General Ledger line for hourly-cost reporting — see [Economy & Financial Reporting System](#economy--financial-reporting-system) below. It's a plain hand-editable string per asset (no runtime default-computation); the `Tools/ObjData/Auto-Assign GL Lines` one-time batch (run via `Unity_RunCommand`, not an Editor menu item yet) populated it across all 105 assets from `category` with named overrides.

`GetFootprintOffsets(rotation)` returns the rotated cell offsets for a placement. The convention is: pass `-currentRotation` to get footprint offsets (negated because world rotation and grid rotation are inversed).

**ObjDataRegistry** (`Assets/1. Scripts/3. ScriptableObjects/SO Scripts/ObjDataRegistry.cs`)

ScriptableObject list of all `ObjDataSO` assets. Lookup by `id` via `GetByID(int)`. After creating new `ObjDataSO` assets, run `Tools/ObjData/Auto‑Assign Unique IDs` to ensure no ID collisions.

**PlacedObject** (`Assets/3. UI/3.SaveLoadSystem/SaveLoadScripts/PlacedObject.cs`)

MonoBehaviour on every placed prefab. Stores `gridX`, `gridY`, `rotation` (in 90° increments), and a reference to its `ObjDataSO`. Automatically registers/unregisters with the static `PlacedObjectRegistry` via `OnEnable`/`OnDisable`/`OnDestroy`. Nested `PlacedObject` children (e.g. items on a pallet) skip registration to avoid being saved at (0,0).

**BuildingData** (`Assets/1. Scripts/1. FSM/8. Data/BuildingData.cs`)

Stores the root cell, rotation (degrees), footprint offsets, and data reference for a placed object. Used by `MoveState` and `PlacementGrid` to know where an object's root and footprint cells are.

### Save System

**PlacedObjectRegistry** (static) — global `HashSet<PlacedObject>` of all active placed objects.

**PlacementSystem** (`Assets/3. UI/3.SaveLoadSystem/SaveLoadScripts/PlacementSystem.cs`) — serializes/deserializes the world state to/from JSON via `ObjDataRegistry` IDs. The quicksave (F5/F9) path writes to `Assets/_Saves/autosave.json` using the legacy `SaveSystem` static class.

**SaveManager** (`Assets/3. UI/3.SaveLoadSystem/SaveLoadScripts/SaveManager.cs`) — manages up to 8 named save slots. Each slot has a game data JSON file and a thumbnail PNG. Metadata (names, timestamps, file references) is persisted to `Assets/_Saves/metadata.json`.

Save files are stored at `Application.dataPath + "/_Saves/"` (inside the project's `Assets` folder — intentional for this prototype).

### Audio

**AudioManager** — singleton MonoBehaviour that persists across scenes. Sound effects are defined in a `SoundDefinition` ScriptableObject and played by name: `AudioManager.Play("soundName")`. Music plays probabilistically on an interval with fade-in/fade-out.

### Editor Tools (`Assets/10. Editor/`)

- **ObjDataRegistryEditor** — custom Inspector for `ObjDataRegistry`
- **ObjDataIDAssigner** — menu item to auto-assign unique IDs to all `ObjDataSO` assets
- **Build PhaseChecklistWindow** — in-Editor task tracker reading from a JSON file

### Input

Input is handled via the Unity Input System. `PlacementActions` is the generated C# wrapper for `InputSystem_Actions.inputactions`. States subscribe/unsubscribe their action bindings in `OnEnter`/`OnExit`. Global shortcuts (Ctrl+Z, Ctrl+Y, ESC, RMB) are handled directly in `PlacementStateMachine.Update()`.

### Key Conventions

- **Rotation convention:** rotations are stored in 90° increments as integers on `PlacedObject.rotation`. In `BuildingData` and state logic, rotation is stored as float degrees. Pass `-currentRotation` to `GetFootprintOffsets()`.
- **Cell stacking order matters:** Foundations and Grounds go at index 0; Floors go after grounds; normal objects append to the top. `PlacementGrid` enforces this in `AddStackObject`.
- **Undo disables objects, not destroys:** Undo for placement calls `SetActive(false)` on the GameObject so it can be re-enabled on redo, keeping the same instance alive.
- **`FindFirstObjectByType` usage:** `PlacementStateMachine.Start()` uses `FindFirstObjectByType` to locate shared systems — these must all be present in the scene at startup.

---

## Game Vision

This is a warehouse simulation game with a serious logistics core and a whimsical/absurdist chaos layer on top — think Sims 4 build mode meets real operations management meets escalating insanity.

**Current phase:** Build mode only. The placement system, grid, economy, and save/load are the foundation. The actual gameplay loop comes next.

**Player character:** The player is **Tug Dudley**, the warehouse manager / "The Boss." This name appears in the welcome overlay and is stored via `PlayerPrefs("PlayerName")`.

**Design principle:** The chaos should *emerge from* the simulation, not be bolted on. Serious systems create the conditions for absurd outcomes.

---

### Keybindings (rebound 2026-06-26; 6–8 revised 2026-07-29)

**1** = Dev Console (`ToolsWindowController`), **2** = Hiring Board, **3** = Employee Roster,
**4** = Employee List, **5** = Shift Manager, **6** = **Wholesale Contracts** (`ContractsPanel`),
**7** = Work Queue, **8** = New Item / Slotter. All via `Keyboard.current.digitNKey`, not the numpad.
**9** = Purchasing, **0** = Scheduler (dock appointment book). Tab closes all panels. Quicksave/load (F5/F6/F9) are unrelated F-keys, untouched. Panel registration rules are under Hard rules below.

**6 was Slot Assignment until 2026-07-29.** `SlotAssignmentPanel` now has no number key and is opened
by clicking a rack (`PlacementStateMachine` → `ShowForAisle`).


---

## Hard rules (each one cost real time — keep these current)

**Unity / tooling**
- **Compile gate DLL:** the game scripts build into `Library/ScriptAssemblies/GameCore.Simulation.dll` (Assembly-CSharp.dll is a 15 KB stub). Time THAT dll against the edited `.cs`.
- Private (non-`[NonSerialized]`) arrays on a MonoBehaviour come back EMPTY, not null, after an Editor reload: lazy-init with a length check (GraphicsPresetManager, 2026-11-05).
- **Never edit scripts while Play is running.** A recompile is a domain reload: `ServiceLocator`/`EventManager`/service objects are wiped and the UI looks alive while nothing runs. Stop Play, edit, let it compile, then Play. (Domain Reload is OFF for Play entry, so *statics persist between Play sessions* — clear static caches explicitly.)
- **Compile gate:** newest `Library/ScriptAssemblies/*.dll` mtime must be newer than the edited `.cs`, then grep `Logs/Editor.log` (project-relative, not `%LOCALAPPDATA%`) for `error CS`. A compile error leaves the OLD assembly running silently. `Unity_ValidateScript` is a syntax check only. Unity only compiles while its window has OS focus.
- Never `git reset` / `git pull` while Unity is open. `Debug.Log` is muted by `DebugLogSwitch` (warnings/errors show; toggle `Tools > Logging`). `read_console` is unreliable — read `Logs/Editor.log` / Player.log (`%USERPROFILE%/AppData/LocalLow/SavageDev/Warehouse/`).
- Never call `get_components` on Camera/Transform via the MCP bridge (crashes the Editor). `Unity_RunCommand`/`execute_code` mid-Play compiles are unsafe.
- Never use `FindAnyObjectByType`/`FindObjectsByType` in a per-frame path (scene is huge).
- Never borrow PanelSettings with a bare `FindAnyObjectByType<UIDocument>()` — use `SharedPanelSettings.Find()`.
- Graphics presets (2026-11-08): bloom/DoF live in `Assets/Settings/{Good,Ultra,Toaster}_Volume.asset` (each URP asset points at its own profile). A RUNNING game does not re-read an edited Volume asset: cycle the in-game Graphics Profile button (Good→Ultra→Toaster→Good) to reload it, and leave it on the player's preset. Unity re-saves these assets itself (strips a trailing space), so re-read before a second edit. Bloom is a small part of the "vaseline" look (measured: ~8 brightness levels on a wall light); the glowing white blobs on pallets/forklifts are the Bokeh DoF smearing blown-out white surfaces (the scene was ~39% pure-white pixels). Tad likes the DoF - do not touch it. Fixed by EXPOSURE, not bloom: Good/Ultra now run ColorAdjustments postExposure -1.5 (contrast/saturation 0) + Neutral Tonemapping (pure white 39% -> 4%; -1.0 only got 18%). That is the knob for scene brightness; check a night scene if it ever looks too dark.

**Builds**
- A build boots **MainMenu**, Editor Play boots Main. Anything loaded at runtime must live under a `Resources/` folder (`#if UNITY_EDITOR AssetDatabase.Load…` is null in a player; never load by path — use a ScriptableObject reference like `SharedMaterials`). Read `[InputHealth]` lines in Player.log first when a build "doesn't respond".
- Release build: `Tools > Build > Release Windows Build` (IL2CPP, DX11).

**UI Toolkit**
- A fixed-`height` flex child also needs `flexShrink = 0`. Per-frame-changing text needs a fixed width. `ExecuteLater` reschedules; use `.StartingIn()` for a first delay. Toggle modals via the `display` style, not `SetActive`. UXML roots must declare `xmlns:xsi`.
- Feedback UI/FX ticks on `Time.unscaledDeltaTime` (particles: `useUnscaledTime`).
- Floating labels must not be world-space canvases (the tilt-shift DoF blurs them): call `WorldLabelOverlay.Convert(canvas)` after building. A Render Objects pass at `AfterRenderingPostProcessing` breaks the render graph under 4x MSAA (2026-11-07) - don't retry it.
- Bottom HUD layout (2026-11-08): the ORDERS/BUILD/STAFF/REPORTS groups live in an auto-hiding LEFT rail built in code (`BuildMenuUI.BuildRailAndTray`, `.hud-rail` USS); the bottom bar is only a widget tray (`WidgetTray`, and `ActiveBar` now returns it). The tray has LEFT/CENTER/RIGHT dock zones (`TrayZone(i)`); DevHud, SystemsLog, the mini dock schedule and PlayerScoreHud all dock/float through `DockableHudCard` (left-drag 6px to lift; placement saved in PlayerPrefs `HudCard_*`). A card that is a direct child of a UIDocument root gets forced to PickingMode.Ignore by `RaycastController.Start()` - that is why the FPS card "wouldn't move"; `DockableHudCard` re-asserts picking every 250 ms. Synthetic PointerEvents in Play fight the real mouse (same pointer id) - test drags by hand.
- Rail groups (2026-11-08): seven tabs - ORDERS, BUILD, STAFF, REPORTS, UTILITIES, DEV TOOLS, UI CONTROL. A group = a tab in `ModeTabs` + a `BottomBar*UI` bar in `BuildMenu.uxml` + a `HudMode` value; `BuildRailAndTray` moves every bar into the flyout, `ApplyHudMode`/`ActiveBar`/`SyncPointerOverBuildMenu`/`RegisterBarPointerGuards` each list them, so adding an 8th means touching all of those. UTILITIES = Pallet Builder, Item Creator, AOD; DEV TOOLS = Dev Console (key 1), Dev Settings, HAL 9000, Balance; UI CONTROL = Objectives (`DailyObjectivesHud.Toggle`, persisted in PlayerPrefs `DailyObjectives.hidden`). Buttons are wired in `BuildMenuUI.WireToolButtons` and lit by `SyncToolSelection` (polled). The top bar no longer has ITEMS/AOD, and Dev Console left the STAFF bar (`PlayBtn1` is gone on purpose). The four dev tools are ONE `ToolsWindowController` window showing one tool at a time (`ToggleTab`, `ActiveTab`; tab strip hidden, title per tool); the Pallet Builder is the pallet section of the settings content (`_tab == "pallet"`, `ApplySettingsFilter`). Ctrl+clicking a pallet still opens it. Testing note: when Unity Hub steals focus the Input System sees no mouse; `InputState.Change(Mouse.current.position, ...)` via `execute_code` plus a Button's `clickable.clicked` backing field (reflection) drives the rail without the OS mouse.
- `worldBound` FOLLOWS a `translate` slide transform (2026-11-08): a slid-out panel's rect sits OFF-screen (x = -W..0), so a "cursor over it?" test against it fires for a cursor pushed past the screen edge, shows the panel, the rect moves, the test fails, it hides, repeat = a left/right jerk (the left rail did this). Test a sliding panel at its SHOWN rect, and give open vs stay-open different zones (hysteresis). The rail's visual states are in `buildmenuNEW.uss` (`.hud-rail ...`); editing a USS in Play hot-reloads it (no domain reload) but re-imports it, so its pre-existing invalid-property warnings (`-unity-text-letter-spacing`, `-unity-text-wrap`, moved icon GUIDs) fire again as `BUG: REPEATING` toasts and pollute a bot block.
- A second UIDocument for an overlay layer (2026-11-08, OrderFlowWidget's fly layer): (1) a UIDocument on a CHILD GameObject of an object that already has a UIDocument is NESTED inside the parent's document and its sortingOrder is ignored - the flyers drew under every window. Make it a ROOT object (`DontDestroyOnLoad`). (2) Build it like `UIToast.MoveToOwnLayer`: GameObject INACTIVE -> AddComponent -> assign `panelSettings` + `sortingOrder` -> `SetActive(true)`. Enabling first and configuring after made UI Toolkit assert in `RepaintPanels` the next time another window opened ("Assertion failed" / "VisualElements cannot change their render data..."), which the playtest bot's log hook then amplified into a `BUG: REPEATING` toast loop. Sort layers: HUD 999999, windows `UILayers.WindowAboveHud` 1000000, flyers +5, ConfirmationModal +10, toasts +100. Debug UI in Play with `execute_code` (reflection on the widget's private fields, `UQueryExtensions.Q`, listing every UIDocument's sortingOrder) instead of squinting at screenshots, whose capture latency is 1-2 s.
- World-blocking modals (2026-11-08): the pause menu, its settings overlay and the Save/Load window register with `UIModalGuard.PushBlocking(this, stillOpenCheck)` and `Pop` on close. While one is up, and for `UIModalGuard.WorldGraceSeconds` (0.3 s) after, `UIModalGuard.IsBlockingWorld` is true: `UIInputGuard.IsPointerOverUIToolkit` and `RaycastController.CheckIfPointerOverUI` answer true everywhere, `HandleIdleHover` hides the world tooltips, and (via `IsCapturing`) hotkeys, F5/F9 and the camera stand down. Do not rely on a scrim being "pickable" to block the world: the order-pallet cards live in the same HUD root and drew OVER the menu, and a click on the frame the menu hides used to land on the pallets behind it. Use `UIInputGuard.RaiseToFront(el)` to put an overlay above every sibling at every level. Any new full-screen modal that should freeze the world does the same.
- The HUD renders dark UI colours LIFTED (a dark blue `rgb(46,98,140)` shows as pale cyan, white text on it is hard to read): judge colours in the Game view, not by the number. Unity's Button theme paints focused/hover buttons itself - use `!important` (the base sheet does) to win. `letter-spacing` is the valid USS property, `-unity-text-letter-spacing` is not (do NOT bulk-fix the old uses: that would switch -1px tracking on across the HUD).
- New hotkey panel: implement `IUIPanel`, call `RegisterUI`, route the key through `UIKeyBindingManager.ToggleUI` — skipping any step fails silently. Sub-popups register as auxiliaries.
- HUD (2026-12-20): windows are reached through the department dock. A new window = one `HudAction` line in `HudCatalog` (under the department a player would guess) + one case in `HudActionsRuntime` (Open / IsOpen / Badge). Do not add new number keys per window; the number row is departments.
- `RuntimePanelUtils.ScreenToPanel` wants y DOWN from the top; `Mouse.current.position` is y UP from the bottom. Always pass `new Vector2(m.x, Screen.height - m.y)` (see `BuildMenuUI.TryScreenToPanel`). Unflipped, a hit test is mirrored top-to-bottom (2026-11-27: every window blocked the camera in a mirrored patch of floor).
- A new placeable must be added to **both** `ObjDataRegistry` and the `BuildMenuUI` category list; run `Tools/ObjData/Auto-Assign Unique IDs`.

**Simulation / data**
- **Game clock rate (2026-11-10): 20 game seconds per real second at 1x** (Skyrim; was 60 = 1 real second per game minute). It is `SimulationTimeService.GameSecondsPerRealSecond` - one constant. The HUD speed buttons are `Time.timeScale` only (the clock's own `TimeSpeed` stays 1; setting both compounds). Anything that means "game minutes" but counts `Time.deltaTime` / `Time.time` must go through `GameClock` (`DeltaMinutes`, `ToMinutes`): done for `EquipmentBattery`, the jack watchdogs (`NoProgressGameMinutes`, held, dead-jack rider) and `OpsMetrics.Record` (callers still pass Time.time differences). Movement, animation and "real seconds" rules stay on `Time.deltaTime`. The clock-driven systems (wages, hourly costs, dock appointments, deadlines, truck dwell) read the sim clock and need nothing. Play starts paused (`ProjectSettings/TimeManager.asset` m_TimeScale 0).
- `transform.parent != null` does NOT mean "carried" (restored pallets sit under PlacedObjectsContainer). Use `OutboundPalletBuilder.IsOnFloor`.
- Any "within X metres" test on something moving by `speed*deltaTime` must cap the step or sweep the test (frame-rate dependence broke every reach-truck grab).
- A coroutine's `finally` does NOT run on `StopCoroutine`/destroy. Release locks/reservations explicitly (`ReleaseLaneLock`, `ReleaseStagingReservation`).
- Money: new distinct GL_Line ⇒ add a case in `FinanceCategory.ForGLLine`; one-time costs go through `MoneyService.Deduct`; restoring a balance is `RestoreCapital`, never `SetMoney` (it books a fake expense).
- Restore anything on load via the existing paths and call `RebuildFromRegistry()` for grid and economy. Don't read `Time.timeScale`-scaled time for UI.
- MHE navigation: rack approach anchors are at SHELF height — project to floor before NavMesh use. Machines never descend (yard-level NavMesh layer under the building). Parking an operated machine's nav = `GoIdleKeepOperator`, never `GoIdle`. Only `SetDriveMode` may flip the vehicle agent.
- **Machine travel goes through `MheMotor.Drive` / `MheMotor.Leg` (2026-11-18).** Never re-enable a machine's NavMeshAgent to move it, and never
  write a new hand-driven travel loop: the motor's sensor, right of way and the anti-clip guard are what keep machines apart.
- **Machines NEVER drive through racks, walls, barriers, other machines or pallets — NavMesh or not (Tad, 2026-11-07).** "No NavMesh there" is never a licence to slide through. Aisles have no MHE NavMesh, so jacks are scripted in them. Any new scripted machine move (turn, slide, walk-out) must step through `MachineClearance.StepBlocked` (`Actors/MachineClearance.cs`). Rack colliders are only click triggers on the beams, so physics can't see racks; the guard uses PlacementGrid solid cells plus each object's renderer outline. Floor shadow decals (`VehicleShadow_*`) are not part of a machine's footprint.
- **Pallet jack traffic (2026-11-07, `OrderSelectionTaskDriver.JackTraffic.cs`):** behind a manned jack with no room to pass → WAIT, with no time limit (the old 6 s "go anyway" caused the weaving and driving through). Two jacks blocking each other → the one with more room ahead goes. Queued 5 REAL seconds on the way to a bay → the selector steps off and walks to pick, max 10 m walking distance, routed round racks and jacks. A run resumed from a save must `SetJackDrive(false)` (it didn't, and the jack's own agent patrolled off with the selector).
- Two NavMesh agent types matter: default 0 is "Rat"; workers use "Human", vehicles "MHE" — query with the agent's own type.

**Avatars** (full detail: skill `ModularAvatarSystem`)
- Blender `Female_Body_Reg-White.blend` is the single source. Export ONLY with the `Unity_Avatar` preset, armature + every mesh, to `2. FBX/female_regular_body.fbx` (male: `Male/2. FBX/Male_Regular_Body.fbx`). Never leave a second FBX with the same mesh names in the folder. Stop Play → Scan & Rebuild Library → Finalize All Pending after every re-export. Empty material slots arrive as grey `Lit`.
- Never move humanoid-mapped bones (Eye_L/R, EyeEnd) in Blender. NSFW parts: weight 0, female, Dirty Dev gate.

**Manager avatar creator (2026-12-26;** spec `docs/superpowers/specs/2026-12-26-manager-avatar-creator-design.md`**)**
- Scene `AvatarCreator` from the title menu; mid-game (Settings > EDIT MANAGER APPEARANCE) the PREFAB `Resources/AvatarCreator/AvatarCreatorStage` opens 2000 m below the game. Never load a scene for it: about 15 services wipe their state on every `sceneLoaded`. Never swap the URP asset in a running game either (it has crashed); the in-game cameras use `Portrait_Renderer` instead.
- Scene and prefab are GENERATED: change `AvatarCreatorSceneBuilder`, then Tools > Avatar Creator > Build Scene. Glasses and horned hard hat: `ManagerPartsBuilder` (weight 0, so the crew never gets them).
- The profile (`manager_profile.json`, `avatar_unlocks.json`) is GLOBAL, next to the saves, not inside one. In tests set `ManagerProfileStore.FolderOverride` (every recompile clears it) or you overwrite Tad's own manager.
- Jump In (V) shows the profile's manager; without a profile it is still the suited boss. `BossLookReactions`: each employee remembers the look they last saw (`EmployeeRecord.seenBossLook`) and comments once on a new one; lines are in `BossLookRules`.
- New unlockable: an `AvatarItemData` asset in `Resources/AvatarItems` + `AvatarUnlockManager.UnlockAchievementItem(id)`.
- Hand-made mesh normals: scale tiny vectors up before `Normalize()` (under 0.00001 it returns zero). A zero normal + bloom = the whole screen goes white.

**No interruptions (Tad, 2026-11-12):** bugs go to the LOG only. `BugFocus.Show` pauses nothing, moves no camera, writes no quicksave and shows no toast (it used to replace `quicksave.json`); HAL's purple pop (`PlaytestBot.HalPop`) writes to the Systems Log. The offload's "no room in any staging lane" and "using Door X instead" modals are log lines (`TrailerOffloadController`). Do not add new modal notices for things the sim can handle by itself.

**Process**
- **Verify the thing, not the value you set** — screenshot, measure, read the runtime log. Simulate risk mechanics a few hundred times before believing them.
- Change ONE thing per HAL playtest block so scores are comparable. Don't build anything from `FUTURE_IDEAS.md` unasked; use the `roadmap` skill when new ideas appear.
- Never commit unasked. "Wipe the slate" for HAL = delete HAL data only, never Tad's own saves.
- Tad's Unity/Blender may run on a different clone than this one: if "I don't see it", check `git ls-tree origin/<branch>` before assuming code is wrong.

---

## Latest session notes (2026-11-04, player block 1029, score ~61-63)

Details also in `Assets/_Project/Docs/Playtest/Cleanup_Plan_2026-11-04.md`. Commits `1101b7332` (UI + plan) and `e98eb8ad5` (fixes). **Fixes below are compiled but NOT yet proven in a played block** — run a block with no code changes and look for the new log lines.

- **Phantom pick face (OG3814).** `LocationRegistry.ReleasePhantomOccupancy` compared x/z only, so a reserve pallet on the beam ABOVE an empty pick face made it read "physical" for ever: face stayed Occupied/blank, `ReplenishmentService` skipped it, order's planned pallets were picked off empty shelves. Now also compares height (0.8 m). Rack levels share x/z — never test slot occupancy in 2D.
- **Planned pallets must not be burned.** A plan `OrderSelect` task whose selector finds every pick face empty used to finish Complete with 0 cases, so the order could never finish (and was cut at ship time). `OrderSelectionTaskDriver.HandPlanTaskBack` (used by both the on-foot and jack paths) returns it to Available and stands the selector down 45 s. Log line: "every pick face is empty - handing the task back".
- **Stale duplicate PalletPick (OG8851).** `RefilePalletPickShortfalls` re-filed a pick for a staged pallet whose pick was already Complete (its Putaway task was still live); the extra "Still to pick: 1" held a fully loaded truck. `TryFindStagedPalletAwaitingPutaway` now skips pallets with a Complete PalletPick, and `OrderService.CancelStalePalletPicks` (every 3 game-min) cancels unclaimed picks once an order `IsFullyPicked`. Log: "is fully picked - cancelled a leftover pallet pick".
- **Post-load phantoms.** `PalletInventoryTracker.SuppressPhantomsUntil` (set 4 s after `ApplySaveData`) stops it registering unidentified pallets as new "A Chep" stock before restored pallets are re-linked (was the OVERLAP/FLOATING pairs after F9).
- Null guards: `NegotiatorGestures.PoseArm`, `TrailerLoadController.PlaceCarriedInTrailer`. `PlaytestBot.OnLog` ignores its own `[PlaytestBot]` lines (it counted "PLAYER BLOCK DONE" as REPEATING). **Bug counts before/after this are not comparable.**
- UI: Accept Order tooltip shows pallet counts; Scheduler item table has an `Ord Qty` column (green covered / orange covered by inbound / red potential scratch — orange not yet seen live); message log default height 720 (clears the bottom bar).
- Earlier this session: carried/staged pallet persistence across F5/F9, jack charge-trip + double-parking fixes, case-pick x3 / pallet-pick +25% revenue, time-study metrics (TaskWait/TaskRun/JackMount/ReplenishA-C/ForkLift). Right-click "Charge Battery" menu removed (battery system stays).
- **Still open:** edge-of-floor / in-rack NavMesh targets ("cannot reach task position", "stuck, walking out"); "closed with a STAGED/IN TRANSIT pallet that never made the trailer" (watch after the duplicate-pick fix); jack staging stall (`jackBlocked`); economy dials stacked untested (revenue multipliers, handling fees, contract gates — HAL scores not comparable to old blocks); metrics tabs per-role filter.
- Gotchas learned: `execute_code` needs fully qualified names (`GameCore.Services.ServiceLocator`, `GameCore.Inventory.OrderService`, `GameCore.Labor.WorkQueueSystem`); after Play stops, statics persist but scene objects are gone, so pallet/location reads are NOT representative — check logs instead. Orders are shown by `OrderNumber` (OG####) but keyed by GUID `OrderId`.

## Current focus (as of 2026-11-02)

**Roadmap step 1 of 7: close the CORE LOOP** (see `roadmap` skill). **THE GATE WAS REWRITTEN 2026-11-28 (Tad):** step 1 closes only when THREE consecutive HAL (or player) blocks, with NO code change between them, each show: orders shipped, **zero door deadlocks, zero stuck machines** (REPEATING / VEHICLE-STATIONARY / machine outside the building / a selector's "made no progress on order" handoff), **zero lost pallets** (no record / no task / floating / overlap / ghost / "never made the trailer"), and **positive profit**. Leftovers from the loaded save (START-STATE) stay out of the SCORE but DO count against the gate (they are real save/load bugs). On-time % no longer gates (it mostly measured the bot); it stays in the score and on the table. Code: `PlaytestBot.FloorBlocker` / `BlockPassed`; the HAL summary window's PASSING/FAILING banner reads the `exit` rows from `GetGoalRows`. Then step 2 (Tutorial). Older note: HAL blocks 27–28 scored ~58–59. Open items: rack double-booking overlaps, unreleased big orders, click-on-avatar/equipment info cards not opening (`[ClickProbe]` logs), staged pallets not persisted, reach-truck/dock-stocker reliability near NavMesh islands.

---

## Where the detail went

Full session history was moved out of this file on 2026-11-02 (it was 406 KB / ~100K tokens, loaded every session). It is all preserved verbatim, grouped by topic — `Read` the matching file only when working in that area:

| File | Contents |
|---|---|
| `docs/history/01_architecture_and_racking.md` | Pallet persistence, racking/aisle system, hybrid NavMesh MHE drive, dock lanes |
| `docs/history/02_ideas_waves_todo.md` | Lighting/Rat/Employee ideas, Wave 4/5 refactor, old TODO + bug lists |
| `docs/history/03_economy_inventory_loop.md` | Economy/payroll/Money, TopBar panels, Shift Manager, panel exclusivity, loop chunks |
| `docs/history/04_contracts_purchasing.md` | Contracts, scheduler, purchasing/vendors/Broker, reputation |
| `docs/history/05_graphics_ui_lanes_aug.md` | Graphics presets, floor collider, unscaled time, staging/lane locks |
| `docs/history/06_avatar_sep_oct.md` | AOD, modular avatar pipeline, Pimp My Employee |
| `docs/history/07_oct_gameplay_log.md` | Oct log: negotiation, release flow, batteries, soak tests, builds, HAL, metrics |
| `docs/history/08_latest_2026-10-31.md` | Latest addenda |
| `docs/history/09_playtest_benchmark_2026-11-02.md` | Playtest benchmark blocks 29-33: bot throughput cap, `AiNavigation` backstop fixes, cross-aisle layout (the old CURRENT WORK block) |

The system skills (table at top) are the first stop; these files are the archive. Original untouched copy: `docs/CLAUDE.md.backup-2026-11-02`. Add new session notes to the matching topic file (or a new `docs/history/` file), and put only *rules that always apply* in the Hard rules section above.
