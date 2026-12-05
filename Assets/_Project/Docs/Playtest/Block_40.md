# Playtest block 40 — days 1–4

## Score: **81.6 (-11.3)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 46 plt, 8 shipped, 0 fined | in 100%, 38 of 38 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 100.0 (0.0) |
| Throughput (60 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($147,253) | not scored | 100.0 (0.0) |
| Net Profit (+74,539) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 63.2 (-22.6) |
| Reputation (0 to 262) | 10% | 100.0 (0.0) |

Orders shipped **8**, late/fined **0**, pallets shipped **60**. Cash $438,245 → $411,135 (-27,110). Stock at cost $0 → $101,649 (offsets stock bought in Net Profit).
Bot did: 8 contracts signed, 46 dock bookings, 8 orders released, 40 POs, 0 rush POs.

## Where the money went

Income **$147,253**. Expenses **$174,363** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 144,585 |
| Handling | 2,668 |

| Expense | $ |
|---|---|
| Inventory | 159,209 |
| Wages | 6,394 |
| Maintenance | 4,503 |
| Groundskeeping | 2,112 |
| Lease / Mortgage | 1,980 |
| Pallet Lease and Repair | 128 |
| Loss Prevention | 31 |
| Sanitation | 6 |

## Change since last block
- Fixed / no longer seen: **0**
- New this block: **4**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kimberly Taylor': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG# for # game minutes - handing the task back to the queue.

## Bugs found (6 distinct, 7 incidents)

| Incidents | Bug |
|---|---|
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | WARN — [InventoryService] Lane #A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG# for # game minutes - handing the task back to the queue. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor': could not reach the mouth of lane 3A (try 1/4) - waiting, then trying again.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG3412 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG3412 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG3412 for 10 game minutes - staging the 2 case(s) picked and freeing the rest.
- **WARN** (day 3): [InventoryService] Lane 2A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG3412 for 10 game minutes - handing the task back to the queue.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 27 item(s) a pick face
- d1 PO IG1773 Bulk Basin Foods: 5 plt $3,191
- d1 placed parked Inbound Bulk Basin Foods day 1 block 18 door 1
- d1 PO IG1774 Bulk Basin Foods: 3 plt $1,632
- d1 placed parked Inbound Bulk Basin Foods day 1 block 19 door 2
- d1 PO IG1775 Anchor Point Foods: 3 plt $2,112
- d1 placed parked Inbound Anchor Point Foods day 1 block 20 door 3
- d1 PO IG1776 Homestead Market Co.: 2 plt $2,000
- d1 signed bulk BULK_Salty Sailor Pretzel Co._D1_0
- d1 placed parked Inbound Homestead Market Co. day 1 block 21 door 2
- d1 gave 1 item(s) a pick face
- d1 PO IG1777 Fairweather Trading Co.: 7 plt $5,869
- d1 topped Fairweather Trading Co. up to its 240-case minimum (245 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 23 door 1
- d1 PO IG1778 Coastal Cargo Exchange: 4 plt $5,040
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 24 door 2
- d1 PO IG1779 Golden Grove Gourmet: 6 plt $10,960
- d1 topped Golden Grove Gourmet up to its 240-case minimum (245 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 25 door 3
- d1 PO IG1780 Ambrose Fine Foods: 5 plt $8,400
- d1 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 27 door 2
- d1 PO IG1781 Backdoor Bill's Overstock: 2 plt $2,460
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 28 door 1
- d1 PO IG1782 Blue Ridge Provisions: 3 plt $3,870
- d1 topped Blue Ridge Provisions up to its 120-case minimum (150 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 29 door 3
- d1 PO IG1783 Fairweather Trading Co.: 8 plt $5,120
- d1 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 31 door 1
- d1 PO IG1784 Blue Ridge Provisions: 5 plt $2,880
- d1 topped Blue Ridge Provisions up to its 120-case minimum (120 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 32 door 2
- d1 PO IG1785 Bulk Basin Foods: 5 plt $2,200
- d1 placed parked Inbound Bulk Basin Foods day 1 block 33 door 3
- d1 booked Salty Sailor Pretzel Co. day 2 block 0 door 2 (pallet-only, 5 pallet pick(s) / 4 reach truck(s): stock ready hour 22 + 1.5h of work)
- d1 released 1 order(s): OG3410 (trailer 3.5 h away; 1.5 h work + 2 h)
- d1 signed bulk BULK_Cluck & Cover Poultry_D1_1
- d1 PO IG1786 Golden Grove Gourmet: 6 plt $12,420
- d1 topped Golden Grove Gourmet up to its 240-case minimum (270 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 1 door 1
- d2 PO IG2787 Fairweather Trading Co.: 9 plt $4,896
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 2 door 3
- d2 PO IG2788 Bulk Basin Foods: 2 plt $880
- d2 placed parked Inbound Bulk Basin Foods day 2 block 3 door 4
- d2 booked Cluck & Cover Poultry day 2 block 20 door 3 (case-pick, 1 picklist(s) / 5 selector(s), 16 pallet pick(s) / 4 reach truck(s): stock ready hour 31 + 2.1h of work)
- d2 signed recurring Contract_HighVolume
- d2 gave 22 item(s) a pick face
- d2 PO IG2789 Fairweather Trading Co.: 7 plt $7,695
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 8 door 1
- d2 PO IG2790 Homestead Market Co.: 3 plt $2,808
- d2 placed parked Inbound Homestead Market Co. day 2 block 9 door 2
- d2 PO IG2791 Coastal Cargo Exchange: 5 plt $6,052
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (268 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 10 door 3
- d2 PO IG2792 Anchor Point Foods: 1 plt $448
- d2 placed parked Inbound Anchor Point Foods day 2 block 11 door 2
- d2 PO IG2793 Golden Grove Gourmet: 5 plt $9,840
- d2 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 13 door 1
- d2 released 1 order(s): OG4411 (trailer 4.0 h away; 2.1 h work + 2 h)
- d2 PO IG2794 Backdoor Bill's Overstock: 1 plt $304
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 14 door 2
- d2 PO IG2795 Bulk Basin Foods: 8 plt $3,644
- d2 placed parked Inbound Bulk Basin Foods day 2 block 15 door 2
- d2 PO IG2796 Ambrose Fine Foods: 4 plt $13,680
- d2 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 17 door 1
- d2 released 1 order(s): OG2408 (trailer 6.0 h away; 4.4 h work + 2 h)
- d2 signed bulk BULK_Crunch-Time Cereals_D2_0
- d2 PO IG2797 Backdoor Bill's Overstock: 2 plt $1,920
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 34 door 2
- d2 booked Crunch-Time Cereals day 3 block 0 door 3 (case-pick, 1 picklist(s) / 5 selector(s), 1 pallet pick(s) / 4 reach truck(s): stock ready hour 45 + 2.8h of work)
- d2 PO IG2798 Fairweather Trading Co.: 10 plt $4,768
- d2 topped Fairweather Trading Co. up to its 240-case minimum (248 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 36 door 2
- d2 PO IG2799 Homestead Market Co.: 1 plt $920
- d2 placed parked Inbound Homestead Market Co. day 2 block 37 door 3
- d2 PO IG2800 Backdoor Bill's Overstock: 2 plt $2,260
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 38 door 3
- d2 PO IG2801 Bulk Basin Foods: 2 plt $824
- d2 placed parked Inbound Bulk Basin Foods day 2 block 39 door 4
- d2 released 1 order(s): OG4414 (trailer 4.5 h away; 2.8 h work + 2 h)
- d2 signed bulk BULK_Rooted Robotics_D2_1
- d2 PO IG2802 Fairweather Trading Co.: 8 plt $8,736
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 1 door 1
- d3 booked Rooted Robotics day 3 block 18 door 4 (pallet-only, 8 pallet pick(s) / 4 reach truck(s): stock ready hour 55 + 1.5h of work)
- d3 released 1 order(s): OG4417 (trailer 3.5 h away; 1.5 h work + 2 h)
- d3 released 1 order(s): OG3412 (trailer 7.0 h away; 5.3 h work + 2 h)
- d3 released 1 order(s): OG3409 (trailer 7.5 h away; 7.6 h work + 2 h)
- d3 signed bulk BULK_Barnacle Bill's Bait & Bite_D3_0
- d3 PO IG3803 Backdoor Bill's Overstock: 1 plt $900
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 24 door 1
- d3 booked Barnacle Bill's Bait & Bite day 3 block 46 door 5 (case-pick, 1 picklist(s) / 5 selector(s), 2 pallet pick(s) / 4 reach truck(s): stock ready hour 64 + 6.0h of work)
- d3 PO IG3804 Homestead Market Co.: 1 plt $540
- d3 placed parked Inbound Homestead Market Co. day 3 block 34 door 3
- d3 PO IG3805 Bulk Basin Foods: 3 plt $1,528
- d3 placed parked Inbound Bulk Basin Foods day 3 block 35 door 1
- d3 PO IG3806 Anchor Point Foods: 2 plt $996
- d3 placed parked Inbound Anchor Point Foods day 3 block 36 door 3
- d3 PO IG3807 Golden Grove Gourmet: 6 plt $7,800
- d3 topped Golden Grove Gourmet up to its 240-case minimum (255 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 37 door 1
- d3 PO IG3808 Fairweather Trading Co.: 8 plt $5,708
- d3 topped Fairweather Trading Co. up to its 240-case minimum (284 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 39 door 2
- d3 released 1 order(s): OG6418 (trailer 4.0 h away; 2.5 h work + 2 h)
- d3 PO IG3809 Bulk Basin Foods: 1 plt $104
- d3 placed parked Inbound Bulk Basin Foods day 3 block 40 door 3
- d3 PO IG3810 Backdoor Bill's Overstock: 1 plt $900
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 41 door 1
- d3 signed bulk Contract_WholesaleTrailer
- d3 PO IG3811 Bulk Basin Foods: 4 plt $384
- d3 placed parked Inbound Bulk Basin Foods day 4 block 0 door 1
- d3 PO IG3812 Anchor Point Foods: 6 plt $2,520
- d3 placed parked Inbound Anchor Point Foods day 4 block 0 door 2
- d3 booked Grizzly Ridge Jerky day 4 block 14 door 4 (case-pick, 1 picklist(s) / 5 selector(s), 10 pallet pick(s) / 4 reach truck(s): stock ready hour 77 + 1.9h of work)
