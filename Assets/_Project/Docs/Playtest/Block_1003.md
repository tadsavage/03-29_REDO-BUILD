# Playtest block 1003 — days 1–4

## Score: **76.6** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 50% over 196 plt, 12 shipped, 17 fined | in 97%, 35 of 36 POs at a door on time) | 10% | 73.5 |
| Fill rate | 10% | 92.4 |
| Throughput (139 plt vs target 36) | 10% | 100.0 |
| Revenue ($451,613) | not scored | 100.0 |
| Net Profit (+193,429) | 10% | 100.0 |
| Cash health (floor $15,000) | 0% | 100.0 |
| Reliability (bugs) | 50% | 60.0 |
| Reputation (0 to 102) | 10% | 100.0 |

Orders shipped **12**, late/fined **17**, pallets shipped **139**. Cash $500,000 → $521,648 (+21,648). Stock at cost $0 → $123,226 (offsets stock bought in Net Profit).
Bot did: 0 contracts signed, 0 dock bookings, 0 orders released, 0 POs, 0 rush POs.

## Where the money went
*A save load zeroed the money ledger during this block, so this covers only the time since the load.*

Income **$349,355**. Expenses **$47,298** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 340,922 |
| Handling | 8,433 |

| Expense | $ |
|---|---|
| Fines | 37,287 |
| Wages | 3,892 |
| Maintenance | 2,609 |
| Lease / Mortgage | 1,320 |
| Groundskeeping | 1,278 |
| Transportation | 851 |
| Pallet Lease and Repair | 38 |
| Loss Prevention | 19 |
| Sanitation | 4 |

## Late orders - state when it came due
- 10 x never released
- 4 x loaded but the truck had not left
- 2 x still being picked
- 1 x staged but no trailer loaded it

- day 2: OG2080 (Caffeine Fiend Coffee) was staged but no trailer loaded it (door 5). Fined $13,877. Lines 3, 1519 cs, released=True.
- day 2: OG2072 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $351. Lines 16, 97 cs, released=True.
- day 2: OG2083 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $1,972. Lines 22, 418 cs, released=True.
- day 2: OG2071 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $1,898. Lines 22, 434 cs, released=True.
- day 2: OG2073 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $2,306. Lines 27, 536 cs, released=True.
- day 2: OG2084 (Barnacle Bill's Bait & Bite) was still being picked (533/551 cs). Fined $2,568. Lines 20, 551 cs, released=True.
- day 3: OG2085 (Barnacle Bill's Bait & Bite) was still being picked (426/451 cs). Fined $2,070. Lines 50, 451 cs, released=True.
- day 3: OG3090 (Happy Cow Creamery) was never released to the floor. Fined $177. Lines 7, 47 cs, released=False.
- day 3: OG3091 (Happy Cow Creamery) was never released to the floor. Fined $154. Lines 5, 45 cs, released=False.
- day 3: OG3087 (Barnacle Bill's Bait & Bite) was never released to the floor. Fined $286. Lines 14, 62 cs, released=False.
- day 3: OG3092 (Happy Cow Creamery) was never released to the floor. Fined $449. Lines 13, 78 cs, released=False.
- day 3: OG3074 (Sneaky Pete's Seafood) was never released to the floor. Fined $380. Lines 13, 88 cs, released=False.
- day 3: OG3086 (Barnacle Bill's Bait & Bite) was never released to the floor. Fined $2,337. Lines 50, 483 cs, released=False.
- day 3: OG3088 (Barnacle Bill's Bait & Bite) was never released to the floor. Fined $2,184. Lines 50, 491 cs, released=False.
- day 3: OG3076 (Sneaky Pete's Seafood) was never released to the floor. Fined $2,052. Lines 19, 454 cs, released=False.
- day 3: OG3075 (Sneaky Pete's Seafood) was never released to the floor. Fined $1,980. Lines 24, 588 cs, released=False.
- day 4: OG3089 (Happy Cow Creamery) was never released to the floor. Fined $2,246. Lines 18, 561 cs, released=False.

## Bugs found (6 distinct, 8 incidents)

| Incidents | Bug |
|---|---|
| 2 | WARN — [AiNavigation] Employee_Sam Rodriguez cannot reach task position at (#, #, #) (path invalid) — abandoning the walk and handing the task back. |
| 2 | WARN — [OrderService] Order OG# closed with a IN TRANSIT pallet (# cs) that never made the trailer - not billed, returning it to stock. |
| 1 | WARN — [AiNavigation] Employee_Abigail Gutierrez cannot reach task position at (#, #, #) (path invalid) — abandoning the walk and handing the task back. |
| 1 | WARN — [AisleFlow] 'Employee_Deborah Smith': could not reach the aisle entry for 'bay ## (aisle circuit #/#)' - trying the direct route. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Deborah Smith': could not reach the mouth of lane #B (try #/#) - waiting, then trying again. |
| 1 | WARN — [InventoryService] Lane #B claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked. |

## Present when the block started (1, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._

- GHOST-SLOT: RECORD 4f20ff8f 856320 x40 cell=(-1, -1) lane= - no object

## First sightings (with stack traces)

- **WARN** (day 3): [AisleFlow] 'Employee_Deborah Smith': could not reach the aisle entry for 'bay 02-01 (aisle circuit 7/13)' - trying the direct route.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Deborah Smith': could not reach the mouth of lane 2B (try 1/4) - waiting, then trying again.
- **WARN** (day 3): [InventoryService] Lane 2B claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- **WARN** (day 3): [OrderService] Order OG2073 closed with a IN TRANSIT pallet (57 cs) that never made the trailer - not billed, returning it to stock.

## Bot actions (first 400)
