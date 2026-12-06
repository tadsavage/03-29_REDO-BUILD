# Playtest block 45 — days 1–4

## Score: **86.2 (-13.8)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 82% over 95 plt, 11 shipped, 7 fined | in 98%, 43 of 44 POs at a door on time) | 10% | 89.7 (-10.3) |
| Fill rate | 10% | 97.0 (-3.0) |
| Throughput (87 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($257,646) | not scored | 100.0 (0.0) |
| Net Profit (+134,317) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 75.0 (-25.0) |
| Reputation (0 to 234) | 10% | 100.0 (0.0) |

Orders shipped **11**, late/fined **7**, pallets shipped **87**. Cash $451,220 → $434,805 (-16,415). Stock at cost $0 → $150,732 (offsets stock bought in Net Profit).
Bot did: 6 contracts signed, 47 dock bookings, 12 orders released, 44 POs, 0 rush POs.

## Where the money went

Income **$257,646**. Expenses **$274,061** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 251,568 |
| Handling | 6,078 |

| Expense | $ |
|---|---|
| Inventory | 244,945 |
| Fines | 14,219 |
| Wages | 6,394 |
| Maintenance | 4,311 |
| Groundskeeping | 2,112 |
| Lease / Mortgage | 1,980 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |
| Sanitation | 6 |

## Late orders - state when it came due
- 5 x loaded but the truck had not left
- 2 x still loading
- 1 x inbound PO got a door late

- day 3: OG3498 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $2,605. Lines 22, 525 cs, released=True.
- day 3: OG3500 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $322. Lines 14, 83 cs, released=True.
- day 3: OG3499 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $363. Lines 14, 83 cs, released=True.
- day 3: IG3987: inbound PO got a door late (20 min past its due time).
- day 3: OG3502 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $1,962. Lines 50, 458 cs, released=True.
- day 3: OG3503 (Barnacle Bill's Bait & Bite) was still loading when it came due. Fined $2,744. Lines 30, 535 cs, released=True.
- day 3: OG3504 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $2,037. Lines 50, 474 cs, released=True.
- day 3: OG6513 (Grizzly Ridge Jerky) was still loading when it came due. Fined $4,186. Lines 2, 400 cs, released=True.

## Change since last block
- Fixed / no longer seen: **0**
- New this block: **4**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kimberly Taylor': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - WARN|[InventoryService] Lane #B claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked.
  - WARN|[OrderService] Order OG# closed with a LOADING pallet (# cs) that never made the trailer - not billed, returning it to stock.

## Bugs found (4 distinct, 4 incidents)

| Incidents | Bug |
|---|---|
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | WARN — [InventoryService] Lane #B claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked. |
| 1 | WARN — [OrderService] Order OG# closed with a LOADING pallet (# cs) that never made the trailer - not billed, returning it to stock. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG3500 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor': could not reach the mouth of lane 3A (try 1/4) - waiting, then trying again.
- **WARN** (day 3): [InventoryService] Lane 2B claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- **WARN** (day 3): [OrderService] Order OG6513 closed with a LOADING pallet (8 cs) that never made the trailer - not billed, returning it to stock.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 50 item(s) a pick face
- d1 PO IG1952 Anchor Point Foods: 11 plt $7,069
- d1 placed parked Inbound Anchor Point Foods day 1 block 18 door 1
- d1 PO IG1953 Bulk Basin Foods: 8 plt $4,179
- d1 placed parked Inbound Bulk Basin Foods day 1 block 19 door 2
- d1 PO IG1954 Blue Ridge Provisions: 5 plt $6,471
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 20 door 3
- d1 PO IG1955 Ambrose Fine Foods: 6 plt $12,228
- d1 signed bulk BULK_The Big Cheese Inc._D1_0
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 21 door 4
- d1 PO IG1956 Fairweather Trading Co.: 19 plt $13,505
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 23 door 5
- d1 PO IG1957 Coastal Cargo Exchange: 4 plt $6,104
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 24 door 3
- d1 PO IG1958 Blue Ridge Provisions: 2 plt $2,460
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 25 door 1
- d1 PO IG1959 Golden Grove Gourmet: 6 plt $12,290
- d1 topped Golden Grove Gourmet up to its 240-case minimum (265 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 27 door 1
- d1 PO IG1960 Coastal Cargo Exchange: 5 plt $5,768
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (244 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 28 door 2
- d1 PO IG1961 Homestead Market Co.: 5 plt $5,464
- d1 placed parked Inbound Homestead Market Co. day 1 block 29 door 3
- d1 PO IG1962 Backdoor Bill's Overstock: 1 plt $304
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 31 door 1
- d1 PO IG1963 Fairweather Trading Co.: 15 plt $4,080
- d1 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 32 door 1
- d1 PO IG1964 Bulk Basin Foods: 6 plt $4,410
- d1 placed parked Inbound Bulk Basin Foods day 1 block 33 door 2
- d1 PO IG1965 Anchor Point Foods: 5 plt $2,400
- d1 placed parked Inbound Anchor Point Foods day 1 block 35 door 3
- d1 booked The Big Cheese Inc. day 2 block 4 door 4 (case-pick, 1 picklist(s) / 5 selector(s), 17 pallet pick(s) / 4 reach truck(s): stock ready hour 23 + 2.4h of work)
- d1 released 1 order(s): OG3501 (trailer 4.0 h away; 2.4 h work + 2 h)
- d2 signed recurring Contract_HighVolume
- d2 PO IG2966 Ambrose Fine Foods: 6 plt $12,996
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 7 door 1
- d2 PO IG2967 Bulk Basin Foods: 6 plt $2,288
- d2 placed parked Inbound Bulk Basin Foods day 2 block 8 door 2
- d2 PO IG2968 Fairweather Trading Co.: 16 plt $11,654
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 9 door 3
- d2 PO IG2969 Homestead Market Co.: 8 plt $7,040
- d2 placed parked Inbound Homestead Market Co. day 2 block 11 door 1
- d2 PO IG2970 Fairweather Trading Co.: 5 plt $6,934
- d2 topped Fairweather Trading Co. up to its 240-case minimum (254 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 12 door 2
- d2 PO IG2971 Golden Grove Gourmet: 6 plt $9,780
- d2 topped Golden Grove Gourmet up to its 240-case minimum (280 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 13 door 5
- d2 PO IG2972 Blue Ridge Provisions: 3 plt $3,810
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 16 door 2
- d2 PO IG2973 Anchor Point Foods: 6 plt $3,204
- d2 placed parked Inbound Anchor Point Foods day 2 block 16 door 4
- d2 PO IG2974 Coastal Cargo Exchange: 7 plt $4,536
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 17 door 1
- d2 released 1 order(s): OG2496 (trailer 7.5 h away; 5.5 h work + 2 h)
- d2 released 2 order(s): OG2495 (trailer 7.0 h away; 8.2 h work + 2 h); OG2497 (trailer 7.0 h away; 7.9 h work + 2 h)
- d2 signed bulk BULK_Crunch-Time Cereals_D2_0
- d2 PO IG2975 Blue Ridge Provisions: 7 plt $7,980
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 34 door 4
- d2 PO IG2976 Bulk Basin Foods: 5 plt $600
- d2 placed parked Inbound Bulk Basin Foods day 2 block 35 door 1
- d2 PO IG2977 Bulk Basin Foods: 8 plt $3,779
- d2 placed parked Inbound Bulk Basin Foods day 2 block 36 door 3
- d2 PO IG2978 Anchor Point Foods: 5 plt $3,144
- d2 placed parked Inbound Anchor Point Foods day 2 block 37 door 5
- d2 PO IG2979 Golden Grove Gourmet: 6 plt $12,240
- d2 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 39 door 1
- d2 PO IG2980 Backdoor Bill's Overstock: 1 plt $272
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 40 door 2
- d2 PO IG2981 Blue Ridge Provisions: 3 plt $3,680
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 41 door 2
- d2 PO IG2982 Fairweather Trading Co.: 7 plt $6,106
- d2 topped Fairweather Trading Co. up to its 240-case minimum (282 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 43 door 1
- d2 PO IG2983 Blue Ridge Provisions: 5 plt $4,505
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 44 door 2
- d2 PO IG2984 Coastal Cargo Exchange: 3 plt $5,520
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 45 door 3
- d2 booked Crunch-Time Cereals day 3 block 14 door 1 (case-pick, 1 picklist(s) / 5 selector(s), 15 pallet pick(s) / 4 reach truck(s): stock ready hour 51 + 3.1h of work)
- d3 released 1 order(s): OG5508 (trailer 5.0 h away; 3.1 h work + 2 h)
- d3 signed bulk Contract_WholesaleTrailer
- d3 PO IG3985 Fairweather Trading Co.: 7 plt $6,300
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 17 door 2
- d3 PO IG3986 Blue Ridge Provisions: 4 plt $1,920
- d3 topped Blue Ridge Provisions up to its 120-case minimum (128 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 18 door 3
- d3 booked Grizzly Ridge Jerky day 3 block 38 door 3 (case-pick, 1 picklist(s) / 5 selector(s), 9 pallet pick(s) / 4 reach truck(s): stock ready hour 62 + 1.9h of work)
- d3 released 1 order(s): OG3502 (trailer 7.0 h away; 5.3 h work + 2 h)
- d3 released 5 order(s): OG3498 (trailer 7.5 h away; 8.0 h work + 2 h); OG3499 (trailer 7.5 h away; 9.7 h work + 2 h); OG3500 (trailer 7.5 h away; 7.7 h work + 2 h); OG3503 (trailer 6.5 h away; 9.1 h work + 2 h); OG3504 (trailer 8.5 h away; 9.6 h work + 2 h)
- d3 released 1 order(s): OG6513 (trailer 9.0 h away; 14.5 h work + 2 h)
- d3 PO IG3987 Bulk Basin Foods: 2 plt $936
- d3 placed parked Inbound Bulk Basin Foods day 3 block 36 door 3
- d3 PO IG3988 Fairweather Trading Co.: 7 plt $5,703
- d3 topped Fairweather Trading Co. up to its 240-case minimum (284 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 38 door 4
- d3 PO IG3989 Ambrose Fine Foods: 4 plt $12,720
- d3 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 39 door 5
- d3 PO IG3990 Golden Grove Gourmet: 8 plt $11,520
- d3 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 42 door 1
- d3 PO IG3991 Homestead Market Co.: 1 plt $540
- d3 placed parked Inbound Homestead Market Co. day 3 block 42 door 2
- d3 PO IG3992 Bulk Basin Foods: 5 plt $2,218
- d3 placed parked Inbound Bulk Basin Foods day 3 block 42 door 5
- d3 PO IG3993 Coastal Cargo Exchange: 4 plt $4,320
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 43 door 2
- d3 PO IG3994 Blue Ridge Provisions: 2 plt $1,680
- d3 topped Blue Ridge Provisions up to its 120-case minimum (120 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 43 door 4
- d3 PO IG3995 Backdoor Bill's Overstock: 1 plt $288
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 45 door 3
- d3 signed bulk BULK_Neon Nectar Juice Co._D3_0
