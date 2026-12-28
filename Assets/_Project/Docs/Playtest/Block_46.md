# Playtest block 46 — days 1–4

## Score: **89.6 (+3.4)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 92% over 82 plt, 11 shipped, 4 fined | in 100%, 38 of 38 POs at a door on time) | 10% | 96.1 (+6.4) |
| Fill rate | 10% | 100.0 (+3.0) |
| Throughput (101 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($270,651) | not scored | 100.0 (0.0) |
| Net Profit (+109,110) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 80.0 (+5.0) |
| Reputation (0 to 285) | 10% | 100.0 (0.0) |

Orders shipped **11**, late/fined **4**, pallets shipped **101**. Cash $493,605 → $457,538 (-36,067). Stock at cost $0 → $145,177 (offsets stock bought in Net Profit).
Bot did: 6 contracts signed, 49 dock bookings, 13 orders released, 41 POs, 0 rush POs.

## Where the money went

Income **$270,651**. Expenses **$306,718** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 264,718 |
| Handling | 5,933 |

| Expense | $ |
|---|---|
| Inventory | 275,074 |
| Wages | 10,373 |
| Fines | 7,357 |
| Maintenance | 5,591 |
| Groundskeeping | 2,764 |
| Lease / Mortgage | 2,703 |
| Loss Prevention | 1,703 |
| Sanitation | 716 |
| Contract Labor | 437 |

## Late orders - state when it came due
- 2 x staged but no trailer loaded it
- 1 x still being picked
- 1 x loaded but the truck had not left

- day 3: OG3348 (Barnacle Bill's Bait & Bite) was still being picked (0/45 cs). Fined $229. Lines 7, 45 cs, released=True.
- day 3: OG3346 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $2,172. Lines 21, 485 cs, released=True.
- day 3: OG3337 (Sneaky Pete's Seafood) was staged but no trailer loaded it (door 1). Fined $2,714. Lines 31, 610 cs, released=True.
- day 4: OG3338 (Sneaky Pete's Seafood) was staged but no trailer loaded it (door 1). Fined $2,242. Lines 50, 506 cs, released=True.

## Change since last block
- Fixed / no longer seen: **4**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kimberly Taylor': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - WARN|[InventoryService] Lane #B claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked.
  - WARN|[OrderService] Order OG# closed with a LOADING pallet (# cs) that never made the trailer - not billed, returning it to stock.
- New this block: **2**
  - TRUCK-OVERLAP| Truck→PO_IG# & Truck→Outbound_Door# at (#, #, #)
  - WARN|Token refresh timed out after # seconds.

## Bugs found (2 distinct, 2 incidents)

| Incidents | Bug |
|---|---|
| 1 | TRUCK-OVERLAP —  Truck→PO_IG# & Truck→Outbound_Door# at (#, #, #) |
| 1 | WARN — Token refresh timed out after # seconds. |

## Present when the block started (1, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._

- REPEATING: x25 and counting: Attempting to render to a depth only surface with no dummy color attachment

## First sightings (with stack traces)

- **WARN** (day 3): Token refresh timed out after 30 seconds.
- **TRUCK-OVERLAP** (day 3): TRUCK-OVERLAP Truck→PO_IG3799 & Truck→Outbound_Door2 at (53.8, 0.0, 17.2)

## Bot actions (first 400)
- d1 gave 50 item(s) a pick face
- d1 PO IG1762 Blue Ridge Provisions: 6 plt $7,470
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 18 door 1
- d1 PO IG1763 Golden Grove Gourmet: 10 plt $18,930
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 19 door 2
- d1 PO IG1764 Coastal Cargo Exchange: 6 plt $6,732
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 20 door 3
- d1 PO IG1765 Bulk Basin Foods: 14 plt $6,617
- d1 signed bulk BULK_Puff & Stuff Pastries_D1_0
- d1 placed parked Inbound Bulk Basin Foods day 1 block 22 door 1
- d1 PO IG1766 Fairweather Trading Co.: 19 plt $16,817
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 24 door 3
- d1 booked Puff & Stuff Pastries day 2 block 0 door 2 (pallet-only, 6 pallet pick(s) / 4 reach truck(s): stock ready hour 22 + 1.6h of work)
- d1 PO IG1767 Bulk Basin Foods: 8 plt $5,364
- d1 placed parked Inbound Bulk Basin Foods day 1 block 26 door 2
- d1 PO IG1768 Homestead Market Co.: 6 plt $6,628
- d1 placed parked Inbound Homestead Market Co. day 1 block 31 door 1
- d1 PO IG1769 Anchor Point Foods: 4 plt $2,560
- d1 placed parked Inbound Anchor Point Foods day 1 block 32 door 2
- d1 PO IG1770 Backdoor Bill's Overstock: 3 plt $912
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 35 door 1
- d1 PO IG1771 Ambrose Fine Foods: 5 plt $11,028
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 35 door 2
- d1 PO IG1772 Golden Grove Gourmet: 5 plt $9,840
- d1 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 37 door 1
- d1 PO IG1773 Backdoor Bill's Overstock: 2 plt $2,480
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 37 door 3
- d1 booked Sneaky Pete's Seafood day 2 block 12 door 3 (case-pick, 2 picklist(s) / 4 selector(s), 9 pallet pick(s) / 4 reach truck(s): stock ready hour 24 + 5.2h of work)
- d1 released 1 order(s): OG2344 (trailer 3.5 h away; 1.6 h work + 2 h)
- d1 released 1 order(s): OG3339 (trailer 7.0 h away; 5.2 h work + 2 h)
- d1 signed bulk BULK_Caffeine Fiend Coffee_D1_1
- d1 PO IG1774 Homestead Market Co.: 5 plt $5,000
- d2 placed parked Inbound Homestead Market Co. day 2 block 1 door 1
- d2 PO IG2775 Golden Grove Gourmet: 6 plt $12,420
- d2 topped Golden Grove Gourmet up to its 240-case minimum (270 cs)
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 2 door 3
- d2 PO IG2776 Homestead Market Co.: 16 plt $24,180
- d2 placed parked Inbound Homestead Market Co. day 2 block 4 door 2
- d2 PO IG2777 Bulk Basin Foods: 13 plt $6,230
- d2 placed parked Inbound Bulk Basin Foods day 2 block 5 door 1
- d2 PO IG2778 Homestead Market Co.: 4 plt $2,048
- d2 placed parked Inbound Homestead Market Co. day 2 block 6 door 3
- d2 PO IG2779 Fairweather Trading Co.: 15 plt $10,801
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 14 door 1
- d2 PO IG2780 Backdoor Bill's Overstock: 4 plt $3,028
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 9 door 3
- d2 PO IG2781 Coastal Cargo Exchange: 6 plt $5,832
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (288 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 15 door 2
- d2 PO IG2782 Golden Grove Gourmet: 6 plt $8,700
- d2 topped Golden Grove Gourmet up to its 240-case minimum (280 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 19 door 2
- d2 PO IG2783 Blue Ridge Provisions: 3 plt $3,510
- d2 topped Blue Ridge Provisions up to its 120-case minimum (135 cs)
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 19 door 3
- d2 PO IG2784 Anchor Point Foods: 2 plt $1,216
- d2 placed parked Inbound Anchor Point Foods day 2 block 21 door 3
- d2 booked Caffeine Fiend Coffee day 2 block 23 door 2 (pallet-only, 19 pallet pick(s) / 4 reach truck(s): stock ready hour 31 + 2.4h of work)
- d2 released 1 order(s): OG2345 (trailer 4.0 h away; 2.4 h work + 2 h)
- d2 PO IG2785 Ambrose Fine Foods: 6 plt $11,592
- d2 topped Ambrose Fine Foods up to its 240-case minimum (252 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 23 door 3
- d2 released 1 order(s): OG2335 (trailer 9.5 h away; 8.0 h work + 2 h)
- d2 released 2 order(s): OG2334 (trailer 8.5 h away; 9.8 h work + 2 h); OG2336 (trailer 10.0 h away; 9.6 h work + 2 h)
- d2 signed bulk BULK_Fizz-Pop Soda Works_D2_1
- d2 PO IG2786 Golden Grove Gourmet: 7 plt $12,915
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 34 door 3
- d2 booked Fizz-Pop Soda Works day 3 block 2 door 2 (pallet-only, 7 pallet pick(s) / 4 reach truck(s): stock ready hour 47 + 1.5h of work)
- d2 PO IG2787 Bulk Basin Foods: 8 plt $3,890
- d2 placed parked Inbound Bulk Basin Foods day 2 block 36 door 2
- d2 PO IG2788 Fairweather Trading Co.: 6 plt $5,028
- d2 topped Fairweather Trading Co. up to its 240-case minimum (261 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 39 door 3
- d2 PO IG2789 Backdoor Bill's Overstock: 1 plt $304
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 42 door 2
- d2 PO IG2790 Homestead Market Co.: 2 plt $3,200
- d2 placed parked Inbound Homestead Market Co. day 2 block 43 door 2
- d2 PO IG2791 Anchor Point Foods: 2 plt $1,140
- d2 placed parked Inbound Anchor Point Foods day 2 block 43 door 3
- d2 released 1 order(s): OG3352 (trailer 3.5 h away; 1.5 h work + 2 h)
- d3 signed bulk Contract_WholesaleTrailer
- d3 PO IG3792 Homestead Market Co.: 6 plt $2,916
- d3 placed parked Inbound Homestead Market Co. day 3 block 3 door 1
- d3 booked Grizzly Ridge Jerky day 3 block 20 door 3 (case-pick, 1 picklist(s) / 4 selector(s), 6 pallet pick(s) / 4 reach truck(s): stock ready hour 55 + 2.0h of work)
- d3 released 1 order(s): OG6357 (trailer 4.0 h away; 2.0 h work + 2 h)
- d3 released 1 order(s): OG3347 (trailer 7.5 h away; 5.9 h work + 2 h)
- d3 released 4 order(s): OG3337 (trailer 8.0 h away; 10.6 h work + 2 h); OG3338 (trailer 12.0 h away; 12.8 h work + 2 h); OG3346 (trailer 7.0 h away; 9.8 h work + 2 h); OG3348 (trailer 7.0 h away; 8.8 h work + 2 h)
- d3 signed bulk BULK_Caffeine Fiend Coffee_D3_0
- d3 PO IG3793 Coastal Cargo Exchange: 5 plt $5,700
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 24 door 1
- d3 booked Caffeine Fiend Coffee day 4 block 16 door 2 (case-pick, 1 picklist(s) / 4 selector(s), 5 pallet pick(s) / 4 reach truck(s): stock ready hour 65 + 14.2h of work)
- d3 PO IG3794 Bulk Basin Foods: 12 plt $6,550
- d3 placed parked Inbound Bulk Basin Foods day 3 block 39 door 2
- d3 PO IG3795 Fairweather Trading Co.: 7 plt $5,583
- d3 topped Fairweather Trading Co. up to its 240-case minimum (248 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 40 door 3
- d3 PO IG3796 Homestead Market Co.: 8 plt $8,078
- d3 placed parked Inbound Homestead Market Co. day 4 block 0 door 1
- d3 PO IG3797 Backdoor Bill's Overstock: 2 plt $2,800
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 45 door 3
- d3 PO IG3798 Anchor Point Foods: 6 plt $3,944
- d3 placed parked Inbound Anchor Point Foods day 4 block 0 door 2
- d3 PO IG3799 Blue Ridge Provisions: 3 plt $3,060
- d3 placed parked Inbound Blue Ridge Provisions day 4 block 0 door 3
- d3 booked Barnacle Bill's Bait & Bite day 3 block 47 door 2 (ship-short: stock ready hour 69 + 1.5h of work)
- d3 PO IG3800 Golden Grove Gourmet: 6 plt $9,465
- d3 placed parked Inbound Golden Grove Gourmet day 4 block 2 door 3
- d3 PO IG3801 Fairweather Trading Co.: 10 plt $7,367
- d3 placed parked Inbound Fairweather Trading Co. day 4 block 4 door 2
- d3 PO IG3802 Bulk Basin Foods: 7 plt $3,199
- d4 placed parked Inbound Bulk Basin Foods day 4 block 6 door 1
- d4 booked Sneaky Pete's Seafood day 4 block 6 door 3 (pallet-only: stock ready hour 0 + 1.5h of work)
