# Playtest block 48 — days 1–4

## Score: **76.7 (+20.0)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 90% over 99 plt, 9 shipped, 3 fined | in 100%, 36 of 36 POs at a door on time) | 10% | 95.0 (+78.1) |
| Fill rate | 10% | 99.2 (+99.2) |
| Throughput (88 plt vs target 36) | 10% | 100.0 (+100.0) |
| Revenue ($261,522) | not scored | 100.0 (+100.0) |
| Net Profit (+121,968) | 10% | 100.0 (+100.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 54.5 (-45.5) |
| Reputation (0 to 291) | 10% | 100.0 (+50.0) |

Orders shipped **9**, late/fined **3**, pallets shipped **88**. Cash $493,605 → $436,439 (-57,166). Stock at cost $0 → $179,134 (offsets stock bought in Net Profit).
Bot did: 4 contracts signed, 46 dock bookings, 12 orders released, 42 POs, 0 rush POs.

## Where the money went

Income **$261,522**. Expenses **$318,688** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 254,337 |
| Handling | 7,185 |

| Expense | $ |
|---|---|
| Inventory | 287,244 |
| Wages | 10,373 |
| Fines | 7,157 |
| Maintenance | 5,591 |
| Groundskeeping | 2,764 |
| Lease / Mortgage | 2,703 |
| Loss Prevention | 1,703 |
| Sanitation | 716 |
| Contract Labor | 437 |

## Late orders - state when it came due
- 2 x loaded but the truck had not left
- 1 x still loading

- day 3: OG3381 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $2,504. Lines 26, 634 cs, released=True.
- day 4: OG3383 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $2,411. Lines 28, 482 cs, released=True.
- day 4: OG3338 (Sneaky Pete's Seafood) was still loading when it came due. Fined $2,242. Lines 50, 506 cs, released=True.

## Change since last block
- Fixed / no longer seen: **0**
- New this block: **5**
  - ERROR|Assertion failed
  - REPEATING|x# and counting: Assertion failed
  - REPEATING|x# and counting: [OpsMetrics] save failed: Win# IO returned #. Path: C:\Users\MURILLO\Documents\GitHub\### REDO\Metrics\bot_metrics.json
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Edwards': could not reach the mouth of lane #D (try #/#) - waiting, then trying again.
  - WARN|Token refresh timed out after # seconds.

## Bugs found (5 distinct, 6 incidents)

| Incidents | Bug |
|---|---|
| 1 | ERROR — Assertion failed |
| 1 | REPEATING — x# and counting: Assertion failed |
| 1 | REPEATING — x# and counting: [OpsMetrics] save failed: Win# IO returned #. Path: C:\Users\MURILLO\Documents\GitHub\### REDO\Metrics\bot_metrics.json |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Kenneth Edwards': could not reach the mouth of lane #D (try #/#) - waiting, then trying again. |
| 1 | WARN — Token refresh timed out after # seconds. |

## Present when the block started (6, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._

- WARN: [AiNavigation] Employee_Elizabeth Jackson cannot reach equipment at (41.69, 1.11, 46.99) (path invalid) — seeking next available
- WARN: [AiNavigation] Employee_James Peterson cannot reach equipment at (60.24, 1.11, 61.56) (path invalid) — seeking next available
- WARN: [AiNavigation] Employee_Joshua Harris cannot reach equipment at (41.69, 1.11, 46.99) (path invalid) — seeking next available
- REPEATING: x25 and counting: Attempting to render to a depth only surface with no dummy color attachment
- WARN: [AiNavigation] Employee_Martha Brady cannot reach equipment at (41.69, 1.11, 46.99) (path invalid) — seeking next available
- WARN: [AiNavigation] Employee_Eric Lee cannot reach equipment at (41.69, 1.11, 46.99) (path invalid) — seeking next available

## First sightings (with stack traces)

- **WARN** (day 2): Token refresh timed out after 30 seconds.
- **REPEATING** (day 3): x25 and counting: [OpsMetrics] save failed: Win32 IO returned 1224. Path: C:\Users\MURILLO\Documents\GitHub\03-29-26 REDO\Metrics\bot_metrics.json
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Kenneth Edwards': could not reach the mouth of lane 1D (try 1/4) - waiting, then trying again.

## Bot actions (first 400)
- d1 gave 50 item(s) a pick face
- d1 PO IG1873 Blue Ridge Provisions: 6 plt $7,470
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 18 door 1
- d1 PO IG1874 Golden Grove Gourmet: 10 plt $18,930
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 19 door 2
- d1 PO IG1875 Coastal Cargo Exchange: 6 plt $6,732
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 20 door 3
- d1 PO IG1876 Bulk Basin Foods: 14 plt $6,617
- d1 signed bulk BULK_Chubby Chipmunk Cookies_D1_0
- d1 placed parked Inbound Bulk Basin Foods day 1 block 22 door 1
- d1 PO IG1877 Fairweather Trading Co.: 20 plt $14,071
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 24 door 3
- d1 PO IG1878 Bulk Basin Foods: 16 plt $8,884
- d1 placed parked Inbound Bulk Basin Foods day 1 block 26 door 2
- d1 PO IG1879 Homestead Market Co.: 11 plt $9,328
- d1 placed parked Inbound Homestead Market Co. day 1 block 31 door 1
- d1 booked Chubby Chipmunk Cookies day 2 block 2 door 2 (case-pick, 1 picklist(s) / 4 selector(s), 20 pallet pick(s) / 4 reach truck(s): stock ready hour 22 + 2.3h of work)
- d1 PO IG1880 Anchor Point Foods: 4 plt $2,560
- d1 placed parked Inbound Anchor Point Foods day 1 block 37 door 2
- d1 PO IG1881 Backdoor Bill's Overstock: 3 plt $912
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 37 door 3
- d1 PO IG1882 Ambrose Fine Foods: 5 plt $11,028
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 38 door 1
- d1 PO IG1883 Golden Grove Gourmet: 5 plt $9,840
- d1 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 39 door 3
- d1 PO IG1884 Backdoor Bill's Overstock: 2 plt $2,480
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 40 door 2
- d1 booked Sneaky Pete's Seafood day 2 block 12 door 3 (case-pick, 2 picklist(s) / 4 selector(s), 9 pallet pick(s) / 4 reach truck(s): stock ready hour 25 + 4.9h of work)
- d1 released 1 order(s): OG3380 (trailer 4.0 h away; 2.3 h work + 2 h)
- d1 released 1 order(s): OG3339 (trailer 7.0 h away; 5.1 h work + 2 h)
- d2 signed recurring Contract_HighVolume
- d2 PO IG2885 Fairweather Trading Co.: 18 plt $15,428
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 14 door 1
- d2 PO IG2886 Backdoor Bill's Overstock: 3 plt $2,008
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 16 door 2
- d2 PO IG2887 Blue Ridge Provisions: 3 plt $3,645
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 18 door 2
- d2 PO IG2888 Bulk Basin Foods: 19 plt $8,832
- d2 placed parked Inbound Bulk Basin Foods day 2 block 19 door 3
- d2 PO IG2889 Coastal Cargo Exchange: 5 plt $7,128
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (312 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 20 door 2
- d2 PO IG2890 Anchor Point Foods: 2 plt $1,072
- d2 placed parked Inbound Anchor Point Foods day 2 block 24 door 2
- d2 released 1 order(s): OG2335 (trailer 8.0 h away; 6.1 h work + 2 h)
- d2 PO IG2891 Homestead Market Co.: 5 plt $5,737
- d2 placed parked Inbound Homestead Market Co. day 2 block 26 door 1
- d2 released 2 order(s): OG2334 (trailer 7.0 h away; 8.4 h work + 2 h); OG2336 (trailer 8.5 h away; 8.2 h work + 2 h)
- d2 PO IG2892 Fairweather Trading Co.: 9 plt $8,990
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 26 door 2
- d2 PO IG2893 Golden Grove Gourmet: 6 plt $10,525
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 30 door 1
- d2 PO IG2894 Ambrose Fine Foods: 4 plt $11,280
- d2 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 32 door 2
- d2 PO IG2895 Blue Ridge Provisions: 3 plt $3,525
- d2 topped Blue Ridge Provisions up to its 120-case minimum (165 cs)
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 36 door 2
- d2 PO IG2896 Bulk Basin Foods: 11 plt $6,024
- d2 placed parked Inbound Bulk Basin Foods day 2 block 37 door 3
- d2 PO IG2897 Coastal Cargo Exchange: 4 plt $4,560
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 38 door 2
- d2 PO IG2898 Ambrose Fine Foods: 4 plt $9,024
- d2 topped Ambrose Fine Foods up to its 240-case minimum (276 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 41 door 2
- d2 PO IG2899 Homestead Market Co.: 2 plt $1,528
- d2 placed parked Inbound Homestead Market Co. day 2 block 44 door 1
- d2 PO IG2900 Fairweather Trading Co.: 7 plt $5,897
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 0 door 1
- d2 PO IG2901 Backdoor Bill's Overstock: 1 plt $304
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 44 door 2
- d2 PO IG2902 Ambrose Fine Foods: 5 plt $8,160
- d2 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 3 block 0 door 2
- d2 PO IG2903 Golden Grove Gourmet: 7 plt $11,820
- d2 topped Golden Grove Gourmet up to its 240-case minimum (250 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 3 block 0 door 3
- d2 PO IG2904 Backdoor Bill's Overstock: 3 plt $3,320
- d2 signed bulk Contract_WholesaleTrailer
- d2 placed parked Inbound Backdoor Bill's Overstock day 3 block 4 door 2
- d2 PO IG2905 Anchor Point Foods: 1 plt $672
- d3 placed parked Inbound Anchor Point Foods day 3 block 5 door 1
- d3 booked Sneaky Pete's Seafood day 3 block 24 door 2 (case-pick, 2 picklist(s) / 4 selector(s), 9 pallet pick(s) / 4 reach truck(s): stock ready hour 54 + 5.1h of work)
- d3 PO IG3906 Coastal Cargo Exchange: 10 plt $6,480
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 5 door 3
- d3 booked Grizzly Ridge Jerky day 3 block 24 door 1 (case-pick, 1 picklist(s) / 4 selector(s), 10 pallet pick(s) / 4 reach truck(s): stock ready hour 57 + 2.8h of work)
- d3 released 1 order(s): OG4390 (trailer 7.0 h away; 5.1 h work + 2 h)
- d3 released 2 order(s): OG3382 (trailer 10.5 h away; 10.6 h work + 2 h); OG5391 (trailer 6.5 h away; 6.1 h work + 2 h)
- d3 released 4 order(s): OG3337 (trailer 11.0 h away; 13.2 h work + 2 h); OG3338 (trailer 15.0 h away; 15.2 h work + 2 h); OG3381 (trailer 10.0 h away; 12.4 h work + 2 h); OG3383 (trailer 13.0 h away; 12.4 h work + 2 h)
- d3 signed bulk BULK_The Daily Grind Tofu_D3_0
- d3 PO IG3907 Backdoor Bill's Overstock: 2 plt $2,320
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 39 door 2
- d3 PO IG3908 Bulk Basin Foods: 13 plt $6,733
- d3 placed parked Inbound Bulk Basin Foods day 4 block 0 door 1
- d3 PO IG3909 Fairweather Trading Co.: 21 plt $13,084
- d3 placed parked Inbound Fairweather Trading Co. day 4 block 0 door 2
- d3 PO IG3910 Anchor Point Foods: 5 plt $2,604
- d3 placed parked Inbound Anchor Point Foods day 3 block 41 door 2
- d3 PO IG3911 Homestead Market Co.: 5 plt $4,024
- d3 placed parked Inbound Homestead Market Co. day 4 block 0 door 3
- d3 PO IG3912 Bulk Basin Foods: 7 plt $3,448
- d3 placed parked Inbound Bulk Basin Foods day 4 block 4 door 3
- d3 PO IG3913 Golden Grove Gourmet: 6 plt $11,340
- d3 topped Golden Grove Gourmet up to its 240-case minimum (270 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 4 block 9 door 1
- d3 PO IG3914 Ambrose Fine Foods: 10 plt $8,880
- d3 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d4 placed parked Inbound Ambrose Fine Foods day 4 block 9 door 3
