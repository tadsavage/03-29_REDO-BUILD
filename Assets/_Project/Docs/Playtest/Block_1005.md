# Playtest block 1005 — days 1–4

## Score: **58.6** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 9% over 46 plt, 0 shipped, 7 fined | in 63%, 12 of 19 POs at a door on time) | 10% | 36.3 |
| Fill rate | 10% | 0.0 |
| Throughput (0 plt vs target 36) | 10% | 0.0 |
| Revenue ($0) | not scored | 0.0 |
| Net Profit (-66,650) | 10% | 0.0 |
| Cash health (floor $15,000) | 0% | 98.9 |
| Reliability (bugs) | 50% | 100.0 |
| Reputation (0 to 0) | 10% | 50.0 |

Orders shipped **0**, late/fined **7**, pallets shipped **0**. Cash $500,000 → $396,586 (-103,414). Stock at cost $0 → $61,764 (offsets stock bought in Net Profit).
Bot did: 0 contracts signed, 0 dock bookings, 0 orders released, 0 POs, 0 rush POs.

## Where the money went
*A save load zeroed the money ledger during this block, so this covers only the time since the load.*

Income **$0**. Expenses **$42,272** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|

| Expense | $ |
|---|---|
| Inventory | 21,240 |
| Fines | 13,723 |
| Maintenance | 2,810 |
| Lease / Mortgage | 1,626 |
| Groundskeeping | 1,424 |
| Loss Prevention | 698 |
| Wages | 452 |
| Transportation | 289 |
| Sanitation | 10 |

## Late orders - state when it came due
- 7 x never released
- 5 x inbound PO got a door late

- day 2: IG1737: inbound PO got a door late (255 min past its due time).
- day 2: IG1746: inbound PO got a door late (267 min past its due time).
- day 2: IG1739: inbound PO got a door late (225 min past its due time).
- day 2: IG1747: inbound PO got a door late (155 min past its due time).
- day 2: IG1740: inbound PO got a door late (226 min past its due time).
- day 2: OG4162 (The Happy Herd Co.) was never released to the floor. Fined $6,300. Lines 2, 540 cs, released=False.
- day 2: OG2154 (Sneaky Pete's Seafood) was never released to the floor. Fined $370. Lines 12, 102 cs, released=False.
- day 2: OG2153 (Sneaky Pete's Seafood) was never released to the floor. Fined $1,724. Lines 50, 403 cs, released=False.
- day 2: OG2152 (Sneaky Pete's Seafood) was never released to the floor. Fined $2,492. Lines 18, 468 cs, released=False.
- day 3: OG3156 (Sneaky Pete's Seafood) was never released to the floor. Fined $206. Lines 5, 47 cs, released=False.
- day 3: OG3157 (Sneaky Pete's Seafood) was never released to the floor. Fined $810. Lines 29, 191 cs, released=False.
- day 3: OG3155 (Sneaky Pete's Seafood) was never released to the floor. Fined $1,821. Lines 18, 401 cs, released=False.

## Bugs found (0 distinct, 0 incidents)

| Incidents | Bug |
|---|---|

## Present when the block started (1, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._

- REPEATING: x25 and counting: Attempting to render to a depth only surface with no dummy color attachment

## First sightings (with stack traces)

_none_

## Bot actions (first 400)
