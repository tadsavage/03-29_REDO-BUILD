# Rodents round 1 - plan

Design: `docs/superpowers/specs/2026-12-24-rodents-design.md`. Code: `Assets/_Project/Scripts/Gameplay/Pests/`.
Do not commit unless asked. Other sessions share this folder: touch only the files below.

1. `PestRules.cs` (pure: state, arrival, nightly doubling, gnawing, visit) + `Tests/EditMode/PestRulesTests.cs`.
2. `PestService.cs`: hourly steps, ruin through `SpoilageService.Spoil`, bodies, droppings, save (`SaveData.pests`).
3. `RatBehavior`: managed mode (no own breeding, ageing or gnawing; run home). `SpoilageService` stops spawning rats.
4. `RotFx`: brown sludge for rat-ruined pallets. `PalletCard`: says rats did it.
5. `ExterminatorVisit.cs` (van + man) and `PestUI.cs` (Staff > Pest Control).
6. Compile, EditMode tests, watch in Play.
