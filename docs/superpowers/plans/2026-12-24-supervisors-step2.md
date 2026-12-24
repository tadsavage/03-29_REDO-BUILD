# Supervisors step 2: conversations

**Goal:** overtime, going home and two new orders (cheer up, get moving) are delivered in person by the nearest supervisor, and can go well or badly.
**Spec:** `../specs/2026-12-24-supervisors-design.md` (approved). Step 1 is built.

## Rules that hold everywhere
- No supervisor on shift, a person not on the clock, a Buyer, a guard or a supervisor themselves, or a HAL block = exactly as before.
- The game keeps running. One card at a time, 30 real seconds; it stands still while the game is paused.
- An order never gets lost: no free moment within 60 game minutes (overtime: 10 before the shift ends) = it is settled the old way.
- A talk under way is not saved. What came of it is.

## Files
| File (`Actors/EmployeeSystem/`) | Does |
|---|---|
| `SupervisorTalkRules.cs` | every number: how it lands (Glad, Fine, Haggle, Sulk, Refuse, BlowUp), what it does, the supervisor's own way |
| `SupervisorTalkLines.cs` | what they say |
| `SupervisorTalks.cs` | queue, walking over, talking, waiting for the player, the outcome |
| `SupervisorTalkUI.cs` | the step-in card |
| `EmployeeOvertimeService.cs` | split into "ask" (a talk, or straight) and "agreed / refused / goes home" |
| `HrService*.cs`, `SupervisorService.cs`, `WorkPace.cs` | no patrols, HR walks or breaks in the middle of a talk; the pace push |
| `OvertimeAskModal.cs`, info card, Roster | who will ask and the real chance of a no; the two new actions |

## Tasks
- [x] Rules + `SupervisorTalkRulesTests` (order of the outcomes, traits matter, fear stops a no but not a blow-up, shown chance = rolled chance)
- [x] Lines, scene, orders, fallbacks
- [x] Card and menu actions
- [x] Compile, all EditMode tests, watch every kind in Play with a good and a bad supervisor
- [x] `Shifts_Morale_Traits_Design.md`, `CLAUDE.md`

## Most likely to go wrong
1. The worker never has a free moment (long pick run): settled the old way at the limit.
2. The supervisor goes home, on a break or gets hurt on the way: the next one takes over, else the old way.
3. The worker goes on a break or gets hurt in the middle: before the talk = later; after it began = it is settled at once.
4. Two orders for the same person: the second is refused with a message.
5. The same person cheered up five times a day: every repeat lands worse.
