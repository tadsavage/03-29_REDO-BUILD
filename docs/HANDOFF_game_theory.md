# Handoff: game theory, or "why would I play this again tomorrow?"

Last updated: 2026-12-27, evening. Kept up to date from the chat "GAME THEORY".

**What this is:** the one document another agent needs to carry on the design of the player's goal, the hook, the customer ladder and the campaign.
**What it is not:** an approved build plan. Every line below is marked with one of these:

| Mark | Meaning |
|---|---|
| **DECIDED** | Mr Savage decided it |
| **IN THE GAME** | Read in the code on 2026-12-27 |
| **PROPOSAL** | An agent's idea. Mr Savage has not agreed to it |
| **OPEN** | Needs his answer |

## 1. Start here

1. Read this file, then the two pages it builds on. They hold more detail than this file, and pictures:
   - `docs/Customer_Ladder/index.html` (the ladder, six buttons)
   - `docs/Campaign/index.html` (Uncle Tug's story, demo, phone, tutorial, menus)
2. Read the skills `roadmap`, `order-system` and `warehouse-strategy` before proposing changes.
3. Run `git status` and check whether another session is working. See section 9.
4. The next step in this conversation is the open question in section 8.

About the person: call them Mr Savage (project files also say Tad). Solo developer, 30 years in warehouses. Wants straight, critical feedback in plain language, one question at a time. Nothing is built or committed without their OK.

## 2. The question

Mr Savage's words: "Let's say I play for 1 hour and the next day, what hooks me in to say to myself, I want to play this game some more? What mechanics should I be focussing on? ... It can't just be money. Money should just be the means to an end. What is the player goal?"

His comparisons: World of Warcraft = levels and better gear, going up. SimCity = unlock more, huge population.

**DECIDED:** money is the means, never the goal.

## 3. The proposed answer (PROPOSAL)

**Goal in one line:** turn a run-down shed full of misfits into the warehouse nobody can replace.

- Money pays for it.
- Reputation measures it. It is the ladder.
- The crew is why you care.

It fits what is already decided: Uncle Tug's rusty one-door building is the shed, and the ladder is the climb.

**A goal and a hook are two different things.** The goal is why you play for 40 hours. The hook is why you come back tomorrow, and it is nearly always unfinished business. The feeling to aim for:

> "The biggest order I've ever signed ships at 6 a.m., my best loader just threatened to quit, and I'm one good day from the freezer contract."

Three kinds of unfinished business, on three clocks:

| Clock | What is unfinished | Where it comes from |
|---|---|---|
| Tonight | A truck due in the morning | Orders and the Scheduler |
| This week | A person: about to quit, level up, get married | Crew systems |
| This month | The next rung, the next door | Reputation and building |

**Rule to test every idea against:** when the player quits, can they name one thing they are waiting for on each clock?

### The three mechanics, in order

1. **The customer ladder (main).** Each rung must change HOW you play, not only make numbers bigger. Sections 4 and 5.
2. **A crew you get attached to.** This is what sets the game apart and what gets clipped and told to friends. Most of it is built: levels, skills, traits, morale, grudges, romance, fights, awards.
3. **A rival with a face.** HAL, the playtest bot, already runs a whole warehouse and gets a score. As a story: the automated warehouse across town, saying people are obsolete. The player proves him wrong. Roadmap step 7, so not now. The name "HAL 9000" comes from the film *2001*: use another name in anything sold.

**Main risk:** the game has a very large number of systems. Without a ladder that hands them out one by one, a new player sees a pile of features and no reason to go on. Finish the ladder before adding systems.

## 4. The ladder today (IN THE GAME)

One reputation score, 0 to 1,000 (`ReputationService.cs`):

| Rung | From |
|---|---|
| Unknown | 0 |
| Known | 100 |
| Respected | 300 |
| Preferred | 600 |
| Untouchable | 850 |

| What happens | Points |
|---|---|
| Order on time and complete | +5 |
| On time, 90% or more of the cases | +2 |
| Shipped with less than 90% | -8 |
| Late | -10 |
| Order cancelled | -25, unless the order carries its own cost |
| Buying goods | about +1 per $2,000 spent, per purchase order (`ShipmentService`: +1 supplier level per $1,000, half of it counts) |
| A supplier's opinion moves for another reason | half of the change |

- A customer contract can require reputation (`ContractData.ReputationRequired`). Locked ones show on the Contracts window with the points still missing, and are announced when they open (`OrderArrivalService`).
- Moving up a rung only gives a line in the message log ("You're now Known in this business!").
- Each signed customer also has a trust number: +1 on time, -5 per missed deadline.
- Each supplier has a partnership level that opens rarer goods and better prices.

**Money buys reputation (found 2026-12-27).** In Mr Savage's recorded 3-day runs most points cannot have come from orders: block 1001 went 0 to 164 with 9 orders shipped, 3 of them late. Orders can give 45 at most. The supplier level stops at 100, but the reputation points keep coming after that. This worked against his rule that money is only the means.

**DECIDED 2026-12-27: only good work earns reputation.** Buying still raises that supplier's own level (better prices, rarer goods), but adds nothing to reputation. Letting a supplier down still costs reputation. Code: `ReputationService.FromPartnership`. The climb gets slower, so he wants a new playtest, and the demo's length has to be looked at again afterwards.

**What is missing (the full game's list; see the demo rule below before treating it as work):**

- Only three contract assets exist: `Contract_Starter` (0), `Contract_HighVolume` (100), `Contract_WholesaleTrailer` (250, a retired kind that is treated as bulk). **Nothing new opens above 250.**
- Bulk offers ignore the ladder: an unknown company gets the same ones as a famous one.
- The second customer orders less than the first (about 220 cases a day against 450).
- 25 companies exist, 3 have a fixed contract.
- Text and code disagree: moving up says "New suppliers will take your call", but suppliers are no longer locked by reputation (comment in `VendorRegistry.cs`).

*Correction:* earlier in this chat the agent said that mostly cash decides what a player can have. That was too simple. A ladder exists, but its upper three quarters are empty.

**DECIDED 2026-12-27: the demo stops at 250 reputation.** Nothing above 250 is missing work for now, so do not build or propose it before the demo is out.

## 5. The ladder to come (nothing here is built)

**DECIDED by Mr Savage, 2026-12-27:**

- The higher the rung, the more customers pay and the more they expect.
- Slip below a customer's rung and they warn you first, then leave.
- A rung gives the RIGHT to a bigger building. The player still has to pay for it.
- Order of goods: dry grocery, frozen, produce, meat, luxury.

**First-guess numbers, to react to:**

| Rung | Who calls | On time | Complete | Late fee | Trust per miss | Most doors |
|---|---|---|---|---|---|---|
| Unknown | Small local shops | 80% | 85% | 15% | -3 | 1, room for a 2nd |
| Known | Regional brands, first frozen | 90% | 90% | 20% | -5 | 4 |
| Respected | Grocery chains, produce | 95% | 95% | 25% | -8 | 8 |
| Preferred | Meat buyers | 97% | 98% | 30% | -10 | 12 |
| Untouchable | Luxury: wagyu, oysters, lobster | 99% | 99% | 35% | -15 | No limit |

**Slipping a rung:** the customer calls, a 5-day countdown shows with the points needed, then they leave for 30 days. Accepted orders still ship and still pay. Small local shops never leave this way. At most one customer leaves per day.

**Fairness:** expectations are visible before signing. Saying no and staying small is a real way to play. A higher rung must earn more, or it is a trap.

**What each kind of goods adds:**

| Goods | Pays | What makes it hard |
|---|---|---|
| Dry grocery | Normal | Nothing special, you learn the job |
| Frozen | About 20 to 25% more | A freezer, and extra pay for people in it |
| Produce | OPEN | 5 to 6 days of life, losing the temperature loses the room, inspections. Skill: buy the right amount |
| Meat | 30 to 40% markup | Customers visit and expect a spotless floor and good records |
| Luxury | The most | Easy accounts to lose |

Already built for this: cooling, room temperatures, ice, freezer clothes, code dates, rot, dumpster. Missing: freezer pay, temperature records, customer visits, the inspector, the wholesaler.

## 6. The campaign (plan; see `docs/Campaign/index.html`)

**Story:** Uncle Tug Dudley retires. You inherit his small, dirty warehouse, one lame customer and almost no money. Clean up, get noticed, earn a second door, climb.

**DECIDED:**

- The March demo ends when door two opens. Later the same day he also said the game ends at 250 reputation in the demo. How the two fit together is OPEN, see section 8.
- Nobody tells the player to buy door two. They must want it: idle crew on the clock, a truck waiting in the yard, a full Scheduler column, and a day-end sum of what waiting cost.
- The payoff has to land: the waiting truck pulls straight in, both doors run, the phone rings with "I see you've expanded".
- The first warehouse ships dry grocery only. No cooling, temperatures or code dates.
- Menus start small. The build menu has 129 items, day one needs about 18. Hidden, not greyed out. The shipping door is there from day one with its price, and nobody points at it.
- Tug's place gets asphalt and parking spots for the employees: they must not drive over the grass (his wish, 2026-12-27, built the same evening with six bays, says the session that builds it; the worn look comes in its step 2).
- Uncle Tug coaches the whole tutorial by text message, with loudspeaker clips recorded by Mr Savage. No supervisors during the tutorial.
- Fixed door times first. Later a buyer measures and offers to tighten them, and never changes them without a yes.
- No AI in the finished game: all messages are written beforehand.
- New things you unlock fall from above as big tiles and fly to their button. Idea approved, for after the demo.

**Measured in the game, 2026-12-27** (eight trucks; 2 pickers, 1 reach truck, 1 dock stocker, 1 receiver; two runs each): one door finished at 12:01, two doors at 8:50 and 8:32. One door handles about 5 trucks in an 8-hour shift. **The second door is only worth it from the sixth truck on, so demand in the demo has to grow to that point.** This was tested in a two-door building with one door closed, not in Tug's.

**Why this matters here:** door two is the demo's answer to the hook question. It is one wish, planted early, visible all the time, priced, and paid off at the end.

**Suggested order (from the campaign page):**

1. Finish the bug fixes and play a full evening on them
2. Tutorial with Uncle Tug and his guide
3. Campaign from the first morning to door two = the March demo
4. The drive to the customer
5. The rest of the ladder

## 7. Gaps this conversation found (PROPOSAL)

Not covered by the existing pages, worth raising with Mr Savage:

1. **Quitting is not designed.** The day-end screen (`DailyObjectivesHud.ShowRecap`) lists today's goals met or missed, the week so far, and a CONTINUE button. It only looks back. It could also show what waits tomorrow: the 6 a.m. truck, who is unhappy, points to the next rung. Cheapest hook of all, since the data exists.
2. **Climbing a rung is only a log line.** It is the biggest moment in the game and deserves a show like payday or a level-up.
3. **The crew and the ladder are separate.** Tie them: a rung could ask for people, not only doors and percentages, and the awards show could name who got you there.
4. **There is no ending.** PARKED by Mr Savage, 2026-12-27: not a worry yet. "Untouchable" at 850 is a status, not a finish. Options: beating the rival, Tug coming back to see the place, or a last customer nobody has ever kept.
5. **Demo players never climb far.** Orders alone: 250 takes at least 50 perfect ones, about 10 game days at 5 outbound trucks a day (a game day is 72 real minutes at 1x). Real runs, made while buying still earned points, were faster: 41, 102, 164 and 168 points in 3 days (a fifth run earned nothing), in warehouses bigger than Tug's. How long it takes in Tug's one-door building is not measured. Mr Savage thinks 70 to 75 minutes is a good demo length.

## 8. Open questions for Mr Savage

0. **The demo's length, after the playtest.** PROPOSAL: big moments pay big points (first truck out on time, cleaning the place, winning over the grumpy customer), and the demo runs over about three short game days, so the player gets a "tomorrow".
1. **Asked, not answered yet:** "When did you last keep playing past the point you meant to stop, and what were you waiting to see happen?" The answer probably names the hook the game already has.
2. Does the goal in section 3 feel right in his own words?
3. The demo's finish: door two, 250 reputation, or both? For example, 250 earns the right to door two, and opening it is the finale. (PROPOSAL)
4. Is the rival part of the story from the start (a name on the phone, a lost customer) or only in step 7?
5. All first-guess numbers in section 5.

## 9. State of the work

- **This chat built nothing in the game.** It made this document and gave the chat its own reading voice (a setting outside the project).
- The files `docs/Customer_Ladder/`, `docs/Campaign/` and the notes were made on 2026-12-27 in other work, and are committed in `7149d3ec7`. This file is committed and pushed on `polyperfect-men`.
- **Other sessions were working in the same folder on 2026-12-27 around 17:50:** "Game design progress and March demo feasibility" and "Pallet jack dual-driver fix verification". Uncommitted code in the folder may be theirs. Do not revert it, and do not edit the same files.
- Tug's warehouse is being built in the session "Game design progress and March demo feasibility". Its plan is APPROVED; step 1 (it works) is built, the looks and Furgy come after he has seen it.
- The `roadmap` skill still names step 1 as current. `CLAUDE.md` says the step 1 gate closed on 2026-12-04, and block 45 failed after it. The next roadmap step is the tutorial.

## 9b. Agreed small fixes, waiting for Unity

Three sessions share one Unity. Agreed order: Tug's warehouse (done), then a HAL block, a bit over an hour, about to start on the evening of 2026-12-27 (session "Pallet jack dual-driver fix verification"), then these. **No script or asset edits before that session writes that its block is done.** Not started in the project yet:

1. **DONE 2026-12-27 (night), only the playtest is left. Only good work earns reputation.** `ReputationService.HandleVendorPartnershipChanged`: pass on losses only, through a new tested function `FromPartnership`. `PurchasingPanel`: the text "+N REPUTATION GAIN" becomes "+N PARTNERSHIP". Test: a gain of 1, 12 or 300 gives 0; a loss of 10 gives -5, of 20 gives -10. Playtest in a NEW company afterwards. The `order-system` skill already describes this rule and says that the code is still to come: correct that line when it is in.
2. **Feet slide while people stand (his wish: feet planted, hips move).** Read in the files, not yet proven in Unity: the standing clip (`Animations/Anims/Idle.anim`), `Carry_Case`, `ReceivingBasic` and all mood clips have "bake sideways movement into the pose" (Root Transform Position XZ) OFF, and the avatars do not apply root motion. So the hips' sway is thrown away and the feet slide instead. Foot IK is also off in `MaleStaff` / `FemaleStaff`. `Waving.anim` already has it ON and is the one to compare with. Walking speed (1.4 m/s) was matched to the walking clips on purpose. Fix to try: bake XZ ON for clips that stay on the spot, one clip first, measure the feet before and after. Keep it OFF for clips that travel (`Running`, `Standing`, `Smoking`): baking those made people "moonwalk" on 2026-12-15 (`MoodClipLibraryBuilder`, which resets this setting on every rebuild and needs a list of exceptions). Walking is a separate check: step speed against walking speed.
3. **Fewer sunglasses: about 5%.** `ModularAvatarAssembler.OptionalSlotChance["glasses"]` is 0.30 and black shades are the only pair with a weight. He sees about 75%: count real employees first, something else may add to it. Trap: skipping the glasses also skips a dice roll, which would change the later clothes of people who already work there. Keep the number of rolls the same, or roll glasses on a separate dice.

## 10. Where things are

| Topic | Place |
|---|---|
| Order of work, scope guard | skill `roadmap` |
| Parked ideas, rival (section 6) | `FUTURE_IDEAS.md` |
| Tutorial notes, loudspeaker clips | `docs/superpowers/specs/2026-12-27-tutorial-notes.md` |
| Tug's warehouse | `docs/superpowers/specs/2026-12-27-tug-warehouse-notes.md`, `...-design.md` |
| Door times, the buyer | `docs/superpowers/specs/2026-12-27-dock-booking-time-design.md` |
| Crew numbers | `Assets/_Project/Docs/Shifts_Morale_Traits_Design.md` |
| Reputation, contracts, offers | `Assets/_Project/Scripts/1. FSM/Core/Inventory/`: `ReputationService.cs`, `ContractData.cs`, `OrderArrivalService.cs`, `VendorEconomyService.cs` |
| Reputation and contract windows | `Assets/_Project/Scripts/UI_UX/`: `ReputationPanel.cs`, `ContractsPanel.cs` |
| Rules for working in this project | `CLAUDE.md`, "Hard rules" |

## 11. Change log

- 2026-12-27, late night: "only good work earns reputation" is in the code; section 4 describes the old rule for buying goods. Supplier drivers earn a little: +1 for a door on time, +1 for a fast unload.
- 2026-12-27: first version. Goal and hook proposed, existing ladder and campaign plans pulled together, code checked.
- 2026-12-27, later: demo stops at 250 reputation, ending parked, day-end screen described from the code.
- 2026-12-27, evening: buying goods turned out to be a main source of reputation; time to 250 corrected.
- 2026-12-27, night: decided that only good work earns reputation.
- 2026-12-27, night: three small fixes noted in 9b (reputation, sliding feet, sunglasses).
