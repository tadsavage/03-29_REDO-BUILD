# Playtest block 49 — days 1–4

## Score: **83.2 (+6.5)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 50 plt, 8 shipped, 4 fined | in 100%, 44 of 44 POs at a door on time) | 10% | 100.0 (+5.0) |
| Fill rate | 10% | 98.6 (-0.6) |
| Throughput (78 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($187,720) | not scored | 100.0 (0.0) |
| Net Profit (+65,919) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 66.7 (+12.1) |
| Reputation (0 to 306) | 10% | 100.0 (0.0) |

Orders shipped **8**, late/fined **4**, pallets shipped **78**. Cash $493,605 → $357,365 (-136,240). Stock at cost $0 → $202,159 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 55 dock bookings, 13 orders released, 46 POs, 0 rush POs.

## Where the money went

Income **$187,720**. Expenses **$323,960** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 183,837 |
| Handling | 3,883 |

| Expense | $ |
|---|---|
| Inventory | 294,007 |
| Wages | 10,373 |
| Fines | 5,666 |
| Maintenance | 5,591 |
| Groundskeeping | 2,764 |
| Lease / Mortgage | 2,703 |
| Loss Prevention | 1,703 |
| Sanitation | 716 |
| Contract Labor | 437 |

## Late orders - state when it came due
- 3 x still being picked
- 1 x staged but no trailer loaded it

- day 3: OG3427 (Barnacle Bill's Bait & Bite) was still being picked (0/90 cs). Fined $432. Lines 14, 90 cs, released=True.
- day 3: OG3429 (Barnacle Bill's Bait & Bite) was still being picked (0/41 cs). Fined $278. Lines 7, 41 cs, released=True.
- day 3: OG3337 (Sneaky Pete's Seafood) was staged but no trailer loaded it (door 1). Fined $2,714. Lines 31, 610 cs, released=True.
- day 4: OG3338 (Sneaky Pete's Seafood) was still being picked (488/506 cs). Fined $2,242. Lines 50, 506 cs, released=True.

## Change since last block
- Fixed / no longer seen: **3**
  - ERROR|Assertion failed
  - REPEATING|x# and counting: Assertion failed
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Edwards': could not reach the mouth of lane #D (try #/#) - waiting, then trying again.
- New this block: **2**
  - ORPHAN-OUTBOUND| #B# (order #-d##bcf-b#a#-# gone)
  - WARN|[OrderSelectionTaskDriver] 'Employee_Edward Finch': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.

## Bugs found (4 distinct, 4 incidents)

| Incidents | Bug |
|---|---|
| 1 | REPEATING — x# and counting: [OpsMetrics] save failed: Win# IO returned #. Path: C:\Users\MURILLO\Documents\GitHub\### REDO\Metrics\bot_metrics.json |
| 1 | ORPHAN-OUTBOUND —  #B# (order #-d##bcf-b#a#-# gone) |
| 1 | WARN — Token refresh timed out after # seconds. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Edward Finch': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |

## Present when the block started (4, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._

- REPEATING: x25 and counting: Attempting to render to a depth only surface with no dummy color attachment
- WARN: [AiNavigation] Employee_Laura Peterson cannot reach equipment at (60.24, 1.11, 61.56) (path invalid) — seeking next available
- WARN: [AiNavigation] Employee_James Peterson cannot reach equipment at (60.24, 1.11, 61.56) (path invalid) — seeking next available
- WARN: [AiNavigation] Employee_Elizabeth Jackson cannot reach equipment at (41.69, 1.11, 46.99) (path invalid) — seeking next available

## First sightings (with stack traces)

- **REPEATING** (day 1): x25 and counting: [OpsMetrics] save failed: Win32 IO returned 1224. Path: C:\Users\MURILLO\Documents\GitHub\03-29-26 REDO\Metrics\bot_metrics.json
- **ORPHAN-OUTBOUND** (day 2): ORPHAN-OUTBOUND 2B-3 (order cd2110de-d887-4bcf-b8a8-b9643b9bfdaa gone)
- **WARN** (day 3): Token refresh timed out after 30 seconds.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Edward Finch': could not reach the mouth of lane 1A (try 1/4) - waiting, then trying again.

## Bot actions (first 400)
- d1 gave 50 item(s) a pick face
- d1 PO IG1953 Blue Ridge Provisions: 6 plt $7,470
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 18 door 1
- d1 PO IG1954 Golden Grove Gourmet: 10 plt $18,930
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 19 door 2
- d1 PO IG1955 Coastal Cargo Exchange: 6 plt $6,732
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 20 door 3
- d1 PO IG1956 Bulk Basin Foods: 14 plt $6,617
- d1 signed bulk BULK_Grizzly Ridge Jerky_D1_0
- d1 placed parked Inbound Bulk Basin Foods day 1 block 21 door 1
- d1 PO IG1957 Fairweather Trading Co.: 18 plt $13,812
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 23 door 2
- d1 PO IG1958 Bulk Basin Foods: 11 plt $7,380
- d1 placed parked Inbound Bulk Basin Foods day 1 block 23 door 3
- d1 PO IG1959 Homestead Market Co.: 6 plt $6,628
- d1 placed parked Inbound Homestead Market Co. day 1 block 26 door 1
- d1 PO IG1960 Anchor Point Foods: 4 plt $2,560
- d1 placed parked Inbound Anchor Point Foods day 1 block 27 door 3
- d1 PO IG1961 Backdoor Bill's Overstock: 3 plt $912
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 29 door 1
- d1 PO IG1962 Ambrose Fine Foods: 5 plt $11,028
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 29 door 2
- d1 PO IG1963 Golden Grove Gourmet: 5 plt $9,840
- d1 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 29 door 3
- d1 PO IG1964 Fairweather Trading Co.: 8 plt $5,896
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 31 door 1
- d1 booked Grizzly Ridge Jerky day 2 block 2 door 2 (case-pick, 1 picklist(s) / 4 selector(s), 14 pallet pick(s) / 4 reach truck(s): stock ready hour 20 + 4.0h of work)
- d1 PO IG1965 Backdoor Bill's Overstock: 2 plt $2,480
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 32 door 2
- d1 booked Sneaky Pete's Seafood day 2 block 2 door 3 (case-pick, 2 picklist(s) / 4 selector(s), 9 pallet pick(s) / 4 reach truck(s): stock ready hour 20 + 4.7h of work)
- d1 released 1 order(s): OG3339 (trailer 6.5 h away; 4.7 h work + 2 h)
- d1 released 1 order(s): OG2426 (trailer 6.0 h away; 7.0 h work + 2 h)
- d2 signed recurring Contract_HighVolume
- d2 PO IG2966 Anchor Point Foods: 2 plt $1,292
- d2 placed parked Inbound Anchor Point Foods day 2 block 5 door 1
- d2 PO IG2967 Ambrose Fine Foods: 7 plt $16,872
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 6 door 3
- d2 PO IG2968 Homestead Market Co.: 5 plt $4,174
- d2 placed parked Inbound Homestead Market Co. day 2 block 7 door 1
- d2 PO IG2969 Golden Grove Gourmet: 6 plt $11,240
- d2 topped Golden Grove Gourmet up to its 240-case minimum (255 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 8 door 2
- d2 PO IG2970 Anchor Point Foods: 3 plt $1,875
- d2 placed parked Inbound Anchor Point Foods day 2 block 9 door 3
- d2 PO IG2971 Coastal Cargo Exchange: 7 plt $4,788
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 10 door 1
- d2 PO IG2972 Bulk Basin Foods: 7 plt $3,867
- d2 placed parked Inbound Bulk Basin Foods day 2 block 11 door 2
- d2 PO IG2973 Fairweather Trading Co.: 8 plt $11,111
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 12 door 3
- d2 PO IG2974 Fairweather Trading Co.: 5 plt $5,260
- d2 topped Fairweather Trading Co. up to its 240-case minimum (244 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 13 door 1
- d2 PO IG2975 Blue Ridge Provisions: 3 plt $3,375
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 14 door 2
- d2 released 1 order(s): OG2335 (trailer 7.5 h away; 5.8 h work + 2 h)
- d2 released 2 order(s): OG2334 (trailer 6.5 h away; 7.6 h work + 2 h); OG2336 (trailer 8.0 h away; 7.5 h work + 2 h)
- d2 signed bulk BULK_Happy Cow Creamery_D2_1
- d2 PO IG2976 Golden Grove Gourmet: 5 plt $8,400
- d2 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 34 door 2
- d2 booked Happy Cow Creamery day 3 block 2 door 2 (case-pick, 1 picklist(s) / 4 selector(s), 5 pallet pick(s) / 4 reach truck(s): stock ready hour 46 + 2.5h of work)
- d2 PO IG2977 Golden Grove Gourmet: 7 plt $10,840
- d2 topped Golden Grove Gourmet up to its 240-case minimum (250 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 36 door 3
- d2 PO IG2978 Backdoor Bill's Overstock: 4 plt $2,988
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 37 door 2
- d2 PO IG2979 Fairweather Trading Co.: 14 plt $7,913
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 39 door 2
- d2 PO IG2980 Bulk Basin Foods: 11 plt $4,618
- d2 placed parked Inbound Bulk Basin Foods day 2 block 39 door 3
- d2 PO IG2981 Coastal Cargo Exchange: 4 plt $6,400
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (280 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 43 door 3
- d2 PO IG2982 Anchor Point Foods: 3 plt $1,984
- d2 placed parked Inbound Anchor Point Foods day 2 block 44 door 1
- d2 PO IG2983 Homestead Market Co.: 4 plt $4,396
- d2 placed parked Inbound Homestead Market Co. day 2 block 44 door 2
- d2 released 1 order(s): OG5433 (trailer 4.0 h away; 2.5 h work + 2 h)
- d2 PO IG2984 Ambrose Fine Foods: 6 plt $11,340
- d2 topped Ambrose Fine Foods up to its 240-case minimum (252 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 45 door 3
- d3 signed bulk Contract_WholesaleTrailer
- d3 PO IG3985 Homestead Market Co.: 1 plt $960
- d3 placed parked Inbound Homestead Market Co. day 3 block 4 door 1
- d3 booked Grizzly Ridge Jerky day 3 block 16 door 3 (pallet-only, 1 pallet pick(s) / 4 reach truck(s): stock ready hour 54 + 1.5h of work)
- d3 released 1 order(s): OG6438 (trailer 3.5 h away; 1.5 h work + 2 h)
- d3 released 1 order(s): OG3428 (trailer 6.5 h away; 4.9 h work + 2 h)
- d3 released 4 order(s): OG3337 (trailer 7.0 h away; 8.9 h work + 2 h); OG3338 (trailer 11.0 h away; 10.9 h work + 2 h); OG3427 (trailer 6.0 h away; 7.4 h work + 2 h); OG3429 (trailer 6.0 h away; 7.3 h work + 2 h)
- d3 signed bulk BULK_Rooted Robotics_D3_0
- d3 PO IG3986 Bulk Basin Foods: 5 plt $800
- d3 placed parked Inbound Bulk Basin Foods day 3 block 24 door 1
- d3 PO IG3987 Backdoor Bill's Overstock: 1 plt $1,300
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 25 door 2
- d3 booked Rooted Robotics day 4 block 0 door 1 (pallet-only, 6 pallet pick(s) / 4 reach truck(s): stock ready hour 60 + 11.0h of work)
- d3 released 1 order(s): OG4439 (trailer 11.5 h away; 11.0 h work + 2 h)
- d3 PO IG3988 Bulk Basin Foods: 12 plt $5,679
- d3 placed parked Inbound Bulk Basin Foods day 3 block 34 door 2
- d3 PO IG3989 Fairweather Trading Co.: 13 plt $10,117
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 36 door 3
- d3 PO IG3990 Golden Grove Gourmet: 5 plt $7,578
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 38 door 2
- d3 PO IG3991 Homestead Market Co.: 7 plt $7,110
- d3 placed parked Inbound Homestead Market Co. day 3 block 41 door 2
- d3 PO IG3992 Blue Ridge Provisions: 3 plt $3,285
- d3 topped Blue Ridge Provisions up to its 120-case minimum (165 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 41 door 3
- d3 PO IG3993 Backdoor Bill's Overstock: 8 plt $6,732
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 43 door 3
- d3 PO IG3994 Anchor Point Foods: 5 plt $3,136
- d3 placed parked Inbound Anchor Point Foods day 3 block 44 door 2
- d3 PO IG3995 Bulk Basin Foods: 12 plt $4,975
- d3 placed parked Inbound Bulk Basin Foods day 4 block 0 door 2
- d3 PO IG3996 Fairweather Trading Co.: 12 plt $7,449
- d3 placed parked Inbound Fairweather Trading Co. day 4 block 0 door 3
- d3 PO IG3997 Ambrose Fine Foods: 3 plt $7,308
- d3 topped Ambrose Fine Foods up to its 240-case minimum (252 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 46 door 3
- d3 booked Barnacle Bill's Bait & Bite day 4 block 3 door 1 (ship-short: stock ready hour 70 + 1.5h of work)
- d3 PO IG3998 Coastal Cargo Exchange: 4 plt $4,560
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 4 block 3 door 1
- d3 booked Barnacle Bill's Bait & Bite day 4 block 24 door 3 (case-pick, 1 picklist(s) / 4 selector(s), 0 pallet pick(s) / 4 reach truck(s): stock ready hour 77 + 6.1h of work)
- d3 booked Barnacle Bill's Bait & Bite day 4 block 4 door 2 (ship-short: stock ready hour 71 + 1.5h of work)
- d4 booked Sneaky Pete's Seafood day 4 block 4 door 3 (pallet-only: stock ready hour 0 + 1.5h of work)
