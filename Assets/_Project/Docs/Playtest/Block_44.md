# Playtest block 44 — days 1–4

## Score: **100.0 (+1.1)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 51 plt, 8 shipped, 2 fined | in 100%, 34 of 34 POs at a door on time) | 10% | 100.0 (+11.2) |
| Fill rate | 10% | 100.0 (0.0) |
| Throughput (58 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($193,504) | not scored | 100.0 (0.0) |
| Net Profit (+116,127) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 100.0 (0.0) |
| Reputation (0 to 251) | 10% | 100.0 (0.0) |

Orders shipped **8**, late/fined **2**, pallets shipped **58**. Cash $451,220 → $415,324 (-35,896). Stock at cost $0 → $152,023 (offsets stock bought in Net Profit).
Bot did: 3 contracts signed, 40 dock bookings, 10 orders released, 37 POs, 0 rush POs.

## Where the money went

Income **$193,504**. Expenses **$229,400** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 187,176 |
| Handling | 6,328 |

| Expense | $ |
|---|---|
| Inventory | 212,402 |
| Wages | 6,394 |
| Maintenance | 4,311 |
| Groundskeeping | 2,112 |
| Fines | 2,101 |
| Lease / Mortgage | 1,980 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |
| Sanitation | 6 |

## Late orders - state when it came due
- 1 x still being picked
- 1 x staged but no trailer loaded it

- day 3: OG3483 (Barnacle Bill's Bait & Bite) was still being picked (0/43 cs). Fined $144. Lines 6, 43 cs, released=True.
- day 3: OG3474 (Sneaky Pete's Seafood) was staged but no trailer loaded it (door 1). Fined $1,957. Lines 50, 463 cs, released=True.

## Change since last block
- Fixed / no longer seen: **0**
- New this block: **0**

## Bugs found (0 distinct, 0 incidents)

| Incidents | Bug |
|---|---|

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

_none_

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 50 item(s) a pick face
- d1 PO IG1915 Anchor Point Foods: 11 plt $6,733
- d1 placed parked Inbound Anchor Point Foods day 1 block 18 door 1
- d1 PO IG1916 Coastal Cargo Exchange: 7 plt $8,216
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 19 door 2
- d1 PO IG1917 Fairweather Trading Co.: 13 plt $8,971
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 20 door 3
- d1 PO IG1918 Ambrose Fine Foods: 6 plt $12,228
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 21 door 4
- d1 PO IG1919 Backdoor Bill's Overstock: 4 plt $3,724
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 23 door 5
- d1 PO IG1920 Bulk Basin Foods: 11 plt $5,303
- d1 placed parked Inbound Bulk Basin Foods day 1 block 24 door 2
- d1 PO IG1921 Homestead Market Co.: 6 plt $7,000
- d1 placed parked Inbound Homestead Market Co. day 1 block 25 door 1
- d1 PO IG1922 Golden Grove Gourmet: 6 plt $11,490
- d1 topped Golden Grove Gourmet up to its 240-case minimum (255 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 27 door 4
- d1 PO IG1923 Fairweather Trading Co.: 6 plt $7,582
- d1 topped Fairweather Trading Co. up to its 240-case minimum (294 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 28 door 5
- d1 PO IG1924 Blue Ridge Provisions: 3 plt $3,825
- d1 topped Blue Ridge Provisions up to its 120-case minimum (165 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 29 door 1
- d2 released 2 order(s): OG2472 (trailer 5.5 h away; 3.6 h work + 2 h); OG2473 (trailer 5.5 h away; 3.9 h work + 2 h)
- d2 released 1 order(s): OG2471 (trailer 5.0 h away; 7.3 h work + 2 h)
- d2 PO IG2925 Fairweather Trading Co.: 7 plt $5,064
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 36 door 2
- d2 PO IG2926 Anchor Point Foods: 7 plt $4,573
- d2 placed parked Inbound Anchor Point Foods day 2 block 37 door 3
- d2 PO IG2927 Bulk Basin Foods: 7 plt $3,894
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Bulk Basin Foods day 2 block 38 door 4
- d2 PO IG2928 Ambrose Fine Foods: 7 plt $14,124
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 39 door 5
- d2 PO IG2929 Fairweather Trading Co.: 12 plt $6,490
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 0 door 1
- d2 PO IG2930 Anchor Point Foods: 9 plt $4,760
- d2 placed parked Inbound Anchor Point Foods day 2 block 42 door 1
- d2 PO IG2931 Homestead Market Co.: 3 plt $2,097
- d2 placed parked Inbound Homestead Market Co. day 2 block 43 door 2
- d2 PO IG2932 Blue Ridge Provisions: 3 plt $3,825
- d2 topped Blue Ridge Provisions up to its 120-case minimum (165 cs)
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 45 door 2
- d2 PO IG2933 Coastal Cargo Exchange: 5 plt $5,148
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 3 block 0 door 2
- d2 PO IG2934 Bulk Basin Foods: 5 plt $1,980
- d2 placed parked Inbound Bulk Basin Foods day 3 block 0 door 3
- d2 PO IG2935 Golden Grove Gourmet: 6 plt $12,690
- d2 topped Golden Grove Gourmet up to its 240-case minimum (255 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 1 door 4
- d3 PO IG3936 Backdoor Bill's Overstock: 1 plt $304
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 3 door 5
- d3 PO IG3937 Blue Ridge Provisions: 2 plt $2,800
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 4 door 2
- d3 released 1 order(s): OG3481 (trailer 6.5 h away; 4.6 h work + 2 h)
- d3 released 5 order(s): OG3474 (trailer 7.0 h away; 8.9 h work + 2 h); OG3475 (trailer 7.0 h away; 7.3 h work + 2 h); OG3476 (trailer 7.0 h away; 6.9 h work + 2 h); OG3482 (trailer 6.0 h away; 8.1 h work + 2 h); OG3483 (trailer 6.0 h away; 7.0 h work + 2 h)
- d3 signed bulk BULK_Crunch-Time Cereals_D3_0
- d3 PO IG3938 Anchor Point Foods: 6 plt $2,640
- d3 placed parked Inbound Anchor Point Foods day 3 block 24 door 1
- d3 booked Crunch-Time Cereals day 4 block 8 door 2 (case-pick, 1 picklist(s) / 5 selector(s), 5 pallet pick(s) / 4 reach truck(s): stock ready hour 65 + 10.4h of work)
- d3 PO IG3939 Anchor Point Foods: 10 plt $5,264
- d3 placed parked Inbound Anchor Point Foods day 3 block 35 door 2
- d3 PO IG3940 Fairweather Trading Co.: 10 plt $7,520
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 40 door 1
- d3 PO IG3941 Golden Grove Gourmet: 5 plt $7,305
- d3 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 40 door 4
- d3 PO IG3942 Bulk Basin Foods: 9 plt $4,420
- d3 placed parked Inbound Bulk Basin Foods day 3 block 40 door 5
- d3 booked Barnacle Bill's Bait & Bite day 3 block 41 door 3 (ship-short: stock ready hour 66 + 1.5h of work)
- d3 PO IG3943 Ambrose Fine Foods: 5 plt $11,400
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 42 door 2
- d3 PO IG3944 Homestead Market Co.: 9 plt $6,860
- d3 placed parked Inbound Homestead Market Co. day 3 block 42 door 3
- d3 PO IG3945 Homestead Market Co.: 1 plt $1,520
- d3 placed parked Inbound Homestead Market Co. day 3 block 44 door 4
- d3 PO IG3946 Coastal Cargo Exchange: 5 plt $5,004
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 4 block 0 door 1
- d3 PO IG3947 Backdoor Bill's Overstock: 4 plt $2,376
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 45 door 4
- d3 PO IG3948 Fairweather Trading Co.: 9 plt $5,909
- d3 placed parked Inbound Fairweather Trading Co. day 4 block 0 door 2
- d3 PO IG3949 Coastal Cargo Exchange: 3 plt $5,040
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 4 block 0 door 3
- d3 PO IG3950 Anchor Point Foods: 7 plt $3,728
- d3 placed parked Inbound Anchor Point Foods day 4 block 0 door 4
- d3 released 1 order(s): OG6487 (trailer 4.5 h away; 2.6 h work + 2 h)
- d3 PO IG3951 Bulk Basin Foods: 1 plt $595
- d4 placed parked Inbound Bulk Basin Foods day 4 block 1 door 5
- d4 booked Sneaky Pete's Seafood day 4 block 2 door 3 (pallet-only: stock ready hour 0 + 1.5h of work)
