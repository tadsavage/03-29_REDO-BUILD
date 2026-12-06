# Playtest block 43 — days 1–4

## Score: **98.9 (+14.3)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 78% over 101 plt, 11 shipped, 4 fined | in 100%, 44 of 44 POs at a door on time) | 10% | 88.8 (-4.2) |
| Fill rate | 10% | 100.0 (0.0) |
| Throughput (101 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($366,044) | not scored | 100.0 (0.0) |
| Net Profit (+204,140) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 100.0 (+29.4) |
| Reputation (0 to 298) | 10% | 100.0 (0.0) |

Orders shipped **11**, late/fined **4**, pallets shipped **101**. Cash $451,220 → $530,443 (+79,223). Stock at cost $0 → $124,917 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 50 dock bookings, 13 orders released, 45 POs, 0 rush POs.

## Where the money went

Income **$366,044**. Expenses **$286,821** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 356,022 |
| Handling | 10,022 |

| Expense | $ |
|---|---|
| Inventory | 264,911 |
| Fines | 7,013 |
| Wages | 6,394 |
| Maintenance | 4,311 |
| Groundskeeping | 2,112 |
| Lease / Mortgage | 1,980 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |
| Sanitation | 6 |

## Late orders - state when it came due
- 3 x loaded but the truck had not left
- 1 x still being picked

- day 3: OG3451 (Sneaky Pete's Seafood) was still being picked (37/99 cs). Fined $469. Lines 16, 99 cs, released=True.
- day 3: OG3450 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $1,965. Lines 50, 456 cs, released=True.
- day 3: OG3457 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $1,913. Lines 18, 478 cs, released=True.
- day 3: OG3452 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $2,666. Lines 28, 510 cs, released=True.

## Change since last block
- Fixed / no longer seen: **2**
  - OVERLAP| Pallet_#_Slot#_Tier# & Pallet_#_Slot#_Tier# @(#, #)
  - REPEATING|x# and counting: [MheTravel] PATH-WATCH 'RT_Full(Clone)' deliver: → location ##-A# anchor: PATH FLIP at (#, #, #): route # m -> # m after driving # m (+# m), heading REVERSED, straight to goal # m, steering (#, #, #). carving within # m: Rack-FullOrange# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x#. at (#, #, #) facing # deg, in aisle: True; machines within # m: [jack # m at (#, #, #), yaw #, busy True, travelling False, holding-up-someone False]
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
- d1 PO IG1870 Fairweather Trading Co.: 16 plt $10,979
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 18 door 1
- d1 PO IG1871 Anchor Point Foods: 14 plt $8,341
- d1 placed parked Inbound Anchor Point Foods day 1 block 19 door 2
- d1 PO IG1872 Golden Grove Gourmet: 10 plt $18,220
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 20 door 3
- d1 PO IG1873 Coastal Cargo Exchange: 5 plt $7,364
- d1 signed bulk BULK_Rooted Robotics_D1_1
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 21 door 4
- d1 PO IG1874 Bulk Basin Foods: 11 plt $5,775
- d1 placed parked Inbound Bulk Basin Foods day 1 block 23 door 5
- d1 PO IG1875 Coastal Cargo Exchange: 5 plt $5,768
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (244 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 25 door 4
- d1 PO IG1876 Blue Ridge Provisions: 5 plt $6,390
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 27 door 3
- d1 PO IG1877 Ambrose Fine Foods: 5 plt $13,596
- d1 topped Ambrose Fine Foods up to its 240-case minimum (288 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 28 door 2
- d1 PO IG1878 Blue Ridge Provisions: 7 plt $9,251
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 29 door 1
- d1 PO IG1879 Golden Grove Gourmet: 5 plt $10,080
- d1 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 29 door 4
- d1 PO IG1880 Homestead Market Co.: 15 plt $21,364
- d1 placed parked Inbound Homestead Market Co. day 1 block 31 door 3
- d1 PO IG1881 Backdoor Bill's Overstock: 1 plt $304
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 32 door 2
- d1 PO IG1882 Homestead Market Co.: 9 plt $5,472
- d1 signed recurring Contract_HighVolume
- d1 placed parked Inbound Homestead Market Co. day 1 block 33 door 2
- d1 PO IG1883 Homestead Market Co.: 3 plt $1,665
- d1 placed parked Inbound Homestead Market Co. day 1 block 35 door 1
- d1 PO IG1884 Bulk Basin Foods: 6 plt $3,079
- d1 placed parked Inbound Bulk Basin Foods day 1 block 36 door 4
- d1 PO IG1885 Anchor Point Foods: 6 plt $4,106
- d1 placed parked Inbound Anchor Point Foods day 1 block 37 door 1
- d1 PO IG1886 Coastal Cargo Exchange: 7 plt $4,536
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 39 door 2
- d1 booked Rooted Robotics day 2 block 0 door 1 (case-pick, 1 picklist(s) / 5 selector(s), 21 pallet pick(s) / 4 reach truck(s): stock ready hour 19 + 3.3h of work)
- d1 released 1 order(s): OG4453 (trailer 5.0 h away; 3.3 h work + 2 h)
- d1 PO IG1887 Fairweather Trading Co.: 8 plt $6,170
- d1 topped Fairweather Trading Co. up to its 240-case minimum (264 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 40 door 4
- d1 PO IG1888 Ambrose Fine Foods: 4 plt $8,520
- d1 topped Ambrose Fine Foods up to its 240-case minimum (276 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 41 door 1
- d1 PO IG1889 Golden Grove Gourmet: 7 plt $11,430
- d1 topped Golden Grove Gourmet up to its 240-case minimum (255 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 43 door 3
- d1 PO IG1890 Coastal Cargo Exchange: 3 plt $5,520
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 44 door 1
- d1 PO IG1891 Backdoor Bill's Overstock: 1 plt $304
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 45 door 2
- d2 released 1 order(s): OG2455 (trailer 6.0 h away; 4.4 h work + 2 h)
- d2 released 4 order(s): OG2448 (trailer 6.5 h away; 6.9 h work + 2 h); OG2449 (trailer 6.5 h away; 8.3 h work + 2 h); OG2454 (trailer 5.5 h away; 7.2 h work + 2 h); OG2456 (trailer 5.5 h away; 6.7 h work + 2 h)
- d2 signed bulk BULK_Sneaky Pete's Seafood_D2_0
- d2 PO IG2892 Anchor Point Foods: 9 plt $5,412
- d2 placed parked Inbound Anchor Point Foods day 2 block 34 door 3
- d2 PO IG2893 Bulk Basin Foods: 6 plt $3,022
- d2 placed parked Inbound Bulk Basin Foods day 2 block 35 door 5
- d2 booked Sneaky Pete's Seafood day 3 block 2 door 1 (pallet-only, 1 pallet pick(s) / 4 reach truck(s): stock ready hour 47 + 1.5h of work)
- d2 PO IG2894 Blue Ridge Provisions: 7 plt $5,862
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 39 door 4
- d2 PO IG2895 Homestead Market Co.: 8 plt $4,706
- d2 placed parked Inbound Homestead Market Co. day 2 block 39 door 5
- d2 PO IG2896 Golden Grove Gourmet: 6 plt $9,880
- d2 topped Golden Grove Gourmet up to its 240-case minimum (270 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 40 door 3
- d2 PO IG2897 Ambrose Fine Foods: 6 plt $11,412
- d2 topped Ambrose Fine Foods up to its 240-case minimum (252 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 42 door 1
- d2 PO IG2898 Backdoor Bill's Overstock: 1 plt $288
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 42 door 2
- d2 PO IG2899 Fairweather Trading Co.: 8 plt $7,022
- d2 topped Fairweather Trading Co. up to its 240-case minimum (278 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 0 door 2
- d2 PO IG2900 Bulk Basin Foods: 5 plt $2,019
- d2 placed parked Inbound Bulk Basin Foods day 2 block 44 door 2
- d2 released 1 order(s): OG4461 (trailer 3.5 h away; 1.5 h work + 2 h)
- d2 PO IG2901 Anchor Point Foods: 2 plt $1,215
- d2 placed parked Inbound Anchor Point Foods day 2 block 45 door 3
- d3 signed bulk Contract_WholesaleTrailer
- d3 PO IG3902 Coastal Cargo Exchange: 14 plt $19,200
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 2 door 1
- d3 PO IG3903 Blue Ridge Provisions: 8 plt $6,720
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 3 door 3
- d3 booked Grizzly Ridge Jerky day 4 block 0 door 1 (case-pick, 1 picklist(s) / 5 selector(s), 23 pallet pick(s) / 4 reach truck(s): stock ready hour 57 + 2.7h of work)
- d3 released 1 order(s): OG3458 (trailer 7.0 h away; 5.3 h work + 2 h)
- d3 released 4 order(s): OG3450 (trailer 7.5 h away; 9.6 h work + 2 h); OG3451 (trailer 7.5 h away; 8.1 h work + 2 h); OG3452 (trailer 7.5 h away; 9.0 h work + 2 h); OG3457 (trailer 6.5 h away; 7.6 h work + 2 h)
- d3 released 1 order(s): OG6465 (trailer 14.0 h away; 14.3 h work + 2 h)
- d3 PO IG3904 Bulk Basin Foods: 1 plt $544
- d3 placed parked Inbound Bulk Basin Foods day 3 block 36 door 2
- d3 PO IG3905 Backdoor Bill's Overstock: 1 plt $256
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 37 door 2
- d3 PO IG3906 Anchor Point Foods: 2 plt $1,032
- d3 placed parked Inbound Anchor Point Foods day 3 block 38 door 2
- d3 PO IG3907 Coastal Cargo Exchange: 4 plt $3,840
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 38 door 5
- d3 PO IG3908 Blue Ridge Provisions: 5 plt $3,780
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 39 door 4
- d3 booked Sneaky Pete's Seafood day 3 block 42 door 1 (ship-short: stock ready hour 67 + 1.5h of work)
- d3 PO IG3909 Homestead Market Co.: 6 plt $5,190
- d3 placed parked Inbound Homestead Market Co. day 3 block 40 door 2
- d3 PO IG3910 Bulk Basin Foods: 3 plt $1,133
- d3 placed parked Inbound Bulk Basin Foods day 3 block 41 door 3
- d3 PO IG3911 Bulk Basin Foods: 1 plt $360
- d3 placed parked Inbound Bulk Basin Foods day 3 block 43 door 3
- d3 PO IG3912 Blue Ridge Provisions: 2 plt $2,400
- d3 topped Blue Ridge Provisions up to its 120-case minimum (200 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 44 door 1
- d3 PO IG3913 Homestead Market Co.: 1 plt $528
- d3 placed parked Inbound Homestead Market Co. day 3 block 45 door 2
- d3 PO IG3914 Anchor Point Foods: 2 plt $856
- d3 placed parked Inbound Anchor Point Foods day 4 block 0 door 2
- d4 booked Sneaky Pete's Seafood day 4 block 1 door 3 (pallet-only: stock ready hour 0 + 1.5h of work)
