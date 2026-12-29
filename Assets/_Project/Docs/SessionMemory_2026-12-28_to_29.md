# Session Memory — 2026-12-28 Evening to 2026-12-29 Morning

Combined log of everything built, fixed, verified, and pushed across both the **Claude Code** sessions and the **Antigravity** session.

---

## 1. Warehouse Dirt, Racks & Cobwebs (Antigravity + `8f94065b4` / `efce6d8bb`)

- **Previous Claude Code foundation (`efce6d8bb`, 19:09)**:
  - Rust and dirt on every wall, door, and window piece (Tug's sign no longer mirrored inside).
  - Worn machines get dirty and smoke over the battery, cleaning up after repair.
  - Murky rainwater pools and spare tyres on the old roof.
  - Cooling units, skylights, vents, ladders, roof edge caps, lanes, walkways, barriers, fences, stairs, and chargers all wear grime that fades with reputation (`_WhClean`, gone at `300`).
- **Rack dirt & label staining (Antigravity)**:
  - Added `Assets/_Project/Resources/Campaign/Look/RackDirt.shader` and `Assets/_Project/Scripts/Gameplay/Campaign/WarehouseDirt.Racks.cs`.
  - **Horizontal top dust**: upward-facing beam/rail surfaces gather matte dusty gray coating modulated by world-space noise.
  - **90-degree edge rust**: cached per-quad local-metre UV overlay meshes (`UV0` = coords, `UV1` = size) give exact edge distance with zero triangle-diagonal artifacts, clumping rust organically along rack bends/edges.
  - **Bottom upright tar/oil/rust lip**: thin glossy dark tar-like lip right where uprights meet the ground (`ws.y ≈ 0`) with rusty oily staining creeping upward.
  - **Label yellow staining**: translucent aged yellow staining on `Label*` plates (`_IsLabel = 1`) at `Transparent-20` so `TMP_Label` text (`3000`) stays razor-sharp.
  - Shared palette materials and rack prefabs remain untouched; everything fades out with `_WhClean`.
- **Cobwebs (Antigravity)**:
  - Updated `WarehouseDirt.cs` (`Cobweb()`): `256×256` resolution with thinner, firmer-core anti-aliased strands (`radius = 1.45f`) so they stay delicate up close and survive mipmapping.
  - Recolored to light dusty grayish-brown (`168, 155, 138` → `204, 192, 175`) with `_MinLight = 0.85f` in `Grime.shader` so they stay visible in shadows without turning stark white (floor drifts/wall drips unaffected).
  - Removed all upward-pointing cobwebs (`Vector3.up`) on rack tops and lower window sills so every web hangs downward.
  - Added consistent hanging cobwebs in both upper-left and upper-right corners of wall windows (`Pane`) and big office/room-front glass panes (`Glass*`).
- **Verified**: `WarehouseGrimeTests` EditMode 7/7 passed; Unity URP renders inspected.

---

## 2. Female AOD Head: **Betty** (Antigravity `/boost` + Blender 5.2, pushed in `8f94065b4`)

- Built in Blender 5.2 (`Female_Head_Betty.blend`, `1,666` verts, `1,396` polys) matching the stylized faceted low-poly female reference portrait (warm peach-olive faceted skin planes, subtle cheek blush, slate blue-gray irises with catchlights & lashes, arched brows, rose-mauve lips, black choker, wavy shoulder-length charcoal hair with blunt bangs & tapered staggered back ends).
- **Where to find Betty**:
  - **In the AOD UI**: Open the AOD panel → **Female** → **Head** → **`Female_Head_Betty`**.
  - **Blender source**: `Assets/_Project/__Avatar_System2.0/Female/Regular_Body_Type/1. Blender/Female_Head_Betty.blend`
  - **FBX**: `Assets/_Project/__Avatar_System2.0/Female/Regular_Body_Type/2. FBX/Female_Head_Betty.fbx`
  - **Texture & Material**: `Assets/_Project/__Avatar_System2.0/Textures/Betty/Female_Head_Betty_Albedo.png` & `Assets/_Project/__Avatar_System2.0/Textures/Betty/Female_Head_Betty.mat` (`Universal Render Pipeline/Lit`, `_Smoothness = 0.24`)
  - **Finalized AOD Prefab & Asset (females only)**: `Assets/_Project/__Avatar_System2.0/Female/Regular_Body_Type/3. Prefab (post AOD Submit)/Female_Head_Betty.prefab` & `Female_Head_Betty.asset` (`finalizedPrefab` wired)
- Key fixes caught during verification:
  - Fixed 100× FBX armature scale mismatch.
  - Tagged vertices by part so hair (including lower tips) is `100% Head_M`, choker is `100% Neck_M`, and only the 8-vertex neck seam blends `Chest_M` / `Neck_M` / `Head_M`.
  - Added `Female_Head_Betty` carve-out in `ModularAvatarImporter.TargetFor(...)` so future `Scan & Rebuild` passes preserve `Female_Head_Betty.mat` instead of overwriting with `AA_atlas-LPAP.mat`.
  - Ran `ScanAndRebuild(false)` and visually verified front/3/4/side/back URP renders on both `Portrait_Renderer` and `Ultra_Renderer` (Layer 9 `Avatars`).
- **Open manual check**: toggle **Betty** on a female avatar in Play Mode via the AOD UI to confirm live animation deformation, neck-seam alignment, and hat/glasses/accessory clearance.

---

## 3. AOD & Item Creator / Pallet Builder Preview Blur Fix (`3d5969a56`)

- **Root cause**: `8f94065b4` had left `DepthOfFieldMode.Bokeh` active (`55mm`, `f/3.5`) on a local `BoxCollider` (`isGlobal = false`) volume, so close-up previews stayed blurry or fell back to `Ultra_Volume` (`200mm / 20m` Bokeh DoF).
- **Fix**:
  - `AODPreviewStage.cs` and `ItemCreatorPanel.cs`: forced `_previewDof.mode.Override(DepthOfFieldMode.Off)`, set `vol.isGlobal = true` (isolated strictly on `PreviewVolumeLayer = 31` so no game camera is affected), and removed the `BoxCollider`.
  - Both previews now stay sharp at every size, zoom distance, and angle.

---

## 4. Reputation-Driven Foliage Weathering & Bloom (`3d5969a56`)

- Added `Assets/_Project/Resources/Campaign/Look/FoliageLife.shader` and `Assets/_Project/Scripts/Gameplay/Campaign/WarehouseFoliage.cs` (booted alongside `WarehouseDirt` in `WarehouseGrime.cs`).
- Driven by the global `_WhClean` (`0` = reputation 0, `1` = reputation 300):
  - **Reputation 0**: parched brown-dirt grass, withered twiggy brown trees/shrubs with sparse dry leaf tufts (opaque—no alpha-clip holes into the sky on closed low-poly canopies), and withered brown flowerbeds with no blooms.
  - **Mid (~150)**: grass grows back in patchy green spots, canopies mottle olive/yellow-green, flowerbeds green up.
  - **Max (300)**: lush glowing green grass, vibrant emerald trees/shrubs, blooming pink/colorful flowers.
- Covers `g2_Grass` (`Dio_Grass` submesh only), `grd_Grass1..4`, `veg_Grass*`, `veg_Tree*`, `veg_FirTree`, `veg_Shrub`, `veg_Vine`, `OfficePlant`, `grd_Flowerbed`, plus scene `Neighborhood_Grass` and `PalettesVegetationPackFree` renderers.
- Verified with a 3-stage Unity URP strip render (`0.0`, `0.5`, `1.0`).

---

## 5. Litter / Garbage & 24-Hour Vet Helmet Checks (Antigravity)

- **Litter / garbage**: Confirmed live in Play Mode that `LitterService` is active and working — Day 1 ~3:55 PM had `67` pieces inside the `11` trash cans (`4` full) and `2` pieces spilled on the floor near `(29.07, 1.17, 40.37)` and `(29.66, 1.11, 41.16)` with `8` floor workers on the clock and `2` sanitation porters. `CanRange = 20f` catches almost everything until cans fill up; `LitterCan`/`LitterPaper` render small (`~0.18–0.20m`) from zoomed-out views.
- **24-Hour Vet Helmet**: Confirmed `Assets/_Project/Resources/AvatarItems/24HourVetHelmet.asset` (`24_hour_vet_helmet` → `Neutral_Hat_HardhatViking`) exists, `Neutral_Hat_HardhatViking` is in `AvatarPartLibrary.finalizedParts`, `BossLookReactions.cs` unlocks it at 24 hours on the job, and local `Assets/_Saves/avatar_unlocks.json` already contains `"24_hour_vet_helmet"`.

---

## 6. Speed-Aware Predictive Door Opening (`b6802f82a`)

- Added `Assets/_Project/Scripts/Gameplay/DoorApproach.cs` and `Assets/_Project/Tests/EditMode/DoorApproachTests.cs`.
- Samples smoothed velocities once per frame for the V-mode player (`JumpInPlayer.Feet` with `JumpInPlayer.DoorDelta` so it works while paused), employees (`EmployeeRegistry`), and machines (`MachineCondition.All`).
- Predicts time-to-arrival (`|along| / closingSpeed <= openSeconds + leadMargin`) and projected sideways crossing offset so doors open right as you arrive (never when walking away, parallel past, or on another floor).
- Wired into `ManDoorController.cs`, `EntranceDoorController.cs`, `RollupDoorController.cs` (also prevents duplicate open/close restarts while preserving `_forcedOpen`), and `ShopDoor.cs`.
- Fixed Unity 6.6 `GetInstanceID()` obsolete error and `IEnumerable<EmployeeIdentity>` iteration; verified 9/9 test cases directly against the live compiled class in Unity.

---

## 7. Claude Code Commits from Last Night (2026-12-28 to 2026-12-29)

| Commit | Time | Summary |
|---|---|---|
| `40b2bd552` | Dec 28 16:56 | `ahhhhahhhhahhh` (checkpoint) |
| `efce6d8bb` | Dec 28 19:09 | Rust and dirt on doors, machines, roof fixtures, floor lanes; rainwater pools & spare tyres on old roof; all dirt fades by reputation 300 |
| `f8f52c328` | Dec 28 19:23 | Everyone on foot ducks under low racks (<6 in clearance); V-mode camera ducks behind boss instead of snapping to first-person |
| `8f8c2cc4a` | Dec 28 19:48 | V mode walks by default (`2.5 m/s`), `Shift` runs (`5 m/s`), controls card on `H` |
| `7828aa0dc` | Dec 28 20:04 | Toast turned into a swinging clipboard hanging on a nail (`Permanent Marker`, `Art/Tools/toast_clipboard.py`) |
| `3ef0b8ffc` | Dec 28 20:23 | Name tape, ballpoint doodles, and uphill slanted writing on clipboard toast |
| `8a743fd1c` | Dec 28 20:41 | Bathrooms in V mode, boss gossip, fart noises, credits, bigger time clock, graphics profile box under FPS |
| `37de2eea2` | Dec 28 20:41 | Save slot 3 and save list |
| `206014da6` | Dec 28 20:47 | Merge `main`: sanitation porter, litter, trash cans, and dumpsters |
| `8f94065b4` | Dec 29 03:40 | Commodities (produce, frozen, meat, luxury: 45 items, cases, vendors, labels, unpaid pallet fee fix), Zach the bathroom attendant (idle/waves, fresheners, lines, humming), bathroom sounds, slower V-mode turn, plus waiting assets (bathroom pieces, warehouse dirt, clipboard toast, Betty head, tool maps). EditMode: `1030/1031` (`SecondFloorGridTests.TheGrid_IsNeverTheUpperOne` flaked in full run, passed alone) |
| `3d5969a56` | Dec 29 04:03 | *(Antigravity)* Disable preview DoF blur (`AODPreviewStage`, `ItemCreatorPanel`) and add reputation-driven foliage weathering (`FoliageLife.shader`, `WarehouseFoliage.cs`) |
| `b6802f82a` | Dec 29 07:33 | *(Antigravity)* Speed-aware predictive door opening (`DoorApproach.cs`, all 4 door controllers, `DoorApproachTests.cs`) + waiting cold-chain/spoilage files (`ColdChain.cs`, `ColdChainTests.cs`, etc.) |
| `4a791fe7a` | Dec 29 07:44 | Turn frozen produce blue (fix tint lost on combined load mesh, burnt pallets too), note produce 32–41°F temperature rules in `CLAUDE.md` and inventory skill. EditMode: **`1040/1040 passed`** |

---

## 8. Suggested Follow-Ups for Today

1. Toggle **Betty** on a female avatar in Play Mode via the AOD UI (check animations, neck seam, and accessory clearance).
2. Walk/run through swinging, entrance, roll-up, shipping, and shop doors in V mode (and watch forklifts hit shipping doors) to tune `leadMargin` / `holdSeconds` if desired.
3. Tune litter visibility/pacing if you want more trash on the floor sooner (`CanRange`, `DropsPerHour`, `FloorChance`, or `LitterView` scale).
4. Optional: clear the minor `implicit truncation` warning on line 115 of `FoliageLife.shader`.
