# Playtest block 47 — days 1–4

## Score: **56.7 (-32.9)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 18% over 36 plt, 0 shipped, 7 fined | in 16%, 10 of 62 POs at a door on time) | 10% | 17.0 (-79.1) |
| Fill rate | 10% | 0.0 (-100.0) |
| Throughput (0 plt vs target 36) | 10% | 0.0 (-100.0) |
| Revenue ($0) | not scored | 0.0 (-100.0) |
| Net Profit (-365,962) | 10% | 0.0 (-100.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 100.0 (+20.0) |
| Reputation (0 to 0) | 10% | 50.0 (-50.0) |

Orders shipped **0**, late/fined **7**, pallets shipped **0**. Cash $493,605 → $58,530 (-435,075). Stock at cost $0 → $69,113 (offsets stock bought in Net Profit).
Bot did: 1 contracts signed, 93 dock bookings, 10 orders released, 66 POs, 0 rush POs.

## Where the money went

Income **$0**. Expenses **$435,075** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|

| Expense | $ |
|---|---|
| Inventory | 396,420 |
| Fines | 14,368 |
| Wages | 10,373 |
| Maintenance | 5,591 |
| Groundskeeping | 2,764 |
| Lease / Mortgage | 2,703 |
| Loss Prevention | 1,703 |
| Sanitation | 716 |
| Contract Labor | 437 |

## Late orders - state when it came due
- 15 x inbound PO got a door late
- 6 x still being picked
- 1 x never released

- day 1: IG1807: inbound PO got a door late (105 min past its due time).
- day 1: IG1809: inbound PO got a door late (135 min past its due time).
- day 1: IG1808: inbound PO got a door late (75 min past its due time).
- day 1: IG1811: inbound PO got a door late (165 min past its due time).
- day 1: IG1815: inbound PO got a door late (15 min past its due time).
- day 1: IG1817: inbound PO got a door late (62 min past its due time).
- day 2: IG1819: inbound PO got a door late (254 min past its due time).
- day 2: IG1820: inbound PO got a door late (314 min past its due time).
- day 2: OG2372 (Sneaky Pete's Seafood) was still being picked (0/718 cs). Fined $4,667. Lines 2, 718 cs, released=True.
- day 2: IG1821: inbound PO got a door late (15 min past its due time).
- day 2: IG2826: inbound PO got a door late (285 min past its due time).
- day 2: IG2830: inbound PO got a door late (204 min past its due time).
- day 2: OG2334 (Sneaky Pete's Seafood) was still being picked (0/49 cs). Fined $247. Lines 7, 49 cs, released=True.
- day 2: OG2335 (Sneaky Pete's Seafood) was still being picked (0/71 cs). Fined $256. Lines 15, 71 cs, released=True.
- day 2: OG2336 (Sneaky Pete's Seafood) was still being picked (0/393 cs). Fined $1,714. Lines 18, 393 cs, released=True.
- day 3: IG2833: inbound PO got a door late (344 min past its due time).
- day 3: IG2834: inbound PO got a door late (374 min past its due time).
- day 3: IG3842: inbound PO got a door late (114 min past its due time).
- day 3: IG3843: inbound PO got a door late (421 min past its due time).
- day 3: OG3337 (Sneaky Pete's Seafood) was still being picked (0/610 cs). Fined $2,714. Lines 31, 610 cs, released=True.
- day 4: OG3338 (Sneaky Pete's Seafood) was still being picked (0/506 cs). Fined $2,242. Lines 50, 506 cs, released=True.
- day 4: OG3339 (Sneaky Pete's Seafood) was never released to the floor. Fined $2,528. Lines 21, 458 cs, released=False.

## Change since last block
- Fixed / no longer seen: **2**
  - TRUCK-OVERLAP| Truck→PO_IG# & Truck→Outbound_Door# at (#, #, #)
  - WARN|Token refresh timed out after # seconds.
- New this block: **0**

## Bugs found (0 distinct, 0 incidents)

| Incidents | Bug |
|---|---|

## Present when the block started (1, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._

- REPEATING: x25 and counting: Attempting to render to a depth only surface with no dummy color attachment

## First sightings (with stack traces)

_none_

## Bot actions (first 400)
- d1 gave 50 item(s) a pick face
- d1 PO IG1804 Blue Ridge Provisions: 6 plt $7,470
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 18 door 1
- d1 PO IG1805 Golden Grove Gourmet: 10 plt $18,930
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 19 door 2
- d1 PO IG1806 Coastal Cargo Exchange: 6 plt $6,732
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 20 door 3
- d1 PO IG1807 Bulk Basin Foods: 14 plt $6,617
- d1 signed bulk BULK_Sneaky Pete's Seafood_D1_0
- d1 placed parked Inbound Bulk Basin Foods day 1 block 22 door 1
- d1 PO IG1808 Fairweather Trading Co.: 15 plt $12,007
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 24 door 3
- d1 PO IG1809 Bulk Basin Foods: 8 plt $5,364
- d1 placed parked Inbound Bulk Basin Foods day 1 block 26 door 2
- d1 PO IG1810 Homestead Market Co.: 14 plt $21,828
- d1 placed parked Inbound Homestead Market Co. day 1 block 31 door 1
- d1 booked Sneaky Pete's Seafood day 2 block 2 door 2 (pallet-only, 10 pallet pick(s) / 4 reach truck(s): stock ready hour 23 + 1.8h of work)
- d1 PO IG1811 Anchor Point Foods: 4 plt $2,560
- d1 placed parked Inbound Anchor Point Foods day 1 block 32 door 2
- d1 PO IG1812 Backdoor Bill's Overstock: 3 plt $912
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 34 door 3
- d1 PO IG1813 Ambrose Fine Foods: 7 plt $15,156
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 35 door 2
- d1 PO IG1814 Blue Ridge Provisions: 2 plt $2,480
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 36 door 3
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 34 door 3
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 35 door 2
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 36 door 3
- d1 PO IG1815 Fairweather Trading Co.: 6 plt $7,438
- d1 topped Fairweather Trading Co. up to its 240-case minimum (294 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 38 door 3
- d1 PO IG1816 Last Call Liquidators: 3 plt $3,660
- d1 placed parked Inbound Last Call Liquidators day 1 block 40 door 1
- d1 PO IG1817 Dockside Closeouts: 2 plt $1,788
- d1 placed parked Inbound Dockside Closeouts day 1 block 40 door 2
- d1 PO IG1818 Cornerstone Staples: 11 plt $4,505
- d1 placed parked Inbound Cornerstone Staples day 2 block 0 door 1
- d1 PO IG1819 Golden Grove Gourmet: 6 plt $14,160
- d1 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 42 door 1
- d1 PO IG1820 Golden Grove Gourmet: 7 plt $11,790
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 43 door 2
- d1 released 1 order(s): OG2372 (trailer 3.5 h away; 1.8 h work + 2 h)
- d1 PO IG1821 Halloran Household: 18 plt $15,031
- d1 placed parked Inbound Halloran Household day 2 block 0 door 3
- d1 PO IG1822 Dockside Closeouts: 1 plt $1,920
- d1 placed parked Inbound Dockside Closeouts day 1 block 47 door 1
- d1 PO IG1823 Cornerstone Staples: 11 plt $7,476
- d1 placed parked Inbound Cornerstone Staples day 2 block 7 door 1
- d1 PO IG1824 Millbrook Family Foods: 14 plt $21,236
- d2 placed parked Inbound Millbrook Family Foods day 2 block 9 door 2
- d2 PO IG2825 Salvage Row Traders: 1 plt $1,040
- d2 placed parked Inbound Salvage Row Traders day 2 block 12 door 3
- d2 placed parked Inbound Cornerstone Staples day 2 block 7 door 1
- d2 PO IG2826 Backdoor Bill's Overstock: 3 plt $960
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 13 door 3
- d2 placed parked Inbound Millbrook Family Foods day 2 block 9 door 2
- d2 PO IG2827 Ambrose Fine Foods: 7 plt $14,784
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 14 door 1
- d2 PO IG2828 Halloran Household: 3 plt $3,775
- d2 placed parked Inbound Halloran Household day 2 block 15 door 3
- d2 PO IG2829 Steady Supply Grocers: 2 plt $1,908
- d2 placed parked Inbound Steady Supply Grocers day 2 block 17 door 3
- d2 placed parked Inbound Steady Supply Grocers day 2 block 17 door 3
- d2 PO IG2830 Meridian Provisions: 2 plt $2,640
- d2 placed parked Inbound Meridian Provisions day 2 block 18 door 2
- d2 released 1 order(s): OG2335 (trailer 8.5 h away; 6.9 h work + 2 h)
- d2 released 2 order(s): OG2334 (trailer 7.5 h away; 9.4 h work + 2 h); OG2336 (trailer 9.0 h away; 9.3 h work + 2 h)
- d2 PO IG2831 Millbrook Family Foods: 8 plt $13,984
- d2 placed parked Inbound Millbrook Family Foods day 2 block 26 door 1
- d2 PO IG2832 Riverside Housewares: 2 plt $1,216
- d2 placed parked Inbound Riverside Housewares day 2 block 36 door 2
- d2 PO IG2833 Pantry Row Distributors: 6 plt $6,510
- d2 placed parked Inbound Pantry Row Distributors day 2 block 37 door 3
- d2 PO IG2834 Vessel & Vine Imports: 6 plt $18,144
- d2 topped Vessel & Vine Imports up to its 480-case minimum (504 cs)
- d2 placed parked Inbound Vessel & Vine Imports day 2 block 38 door 2
- d2 PO IG2835 Blue Ridge Provisions: 4 plt $5,333
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 41 door 3
- d2 PO IG2836 Riverside Housewares: 1 plt $520
- d2 placed parked Inbound Riverside Housewares day 2 block 42 door 2
- d2 PO IG2837 Millbrook Family Foods: 2 plt $932
- d2 placed parked Inbound Millbrook Family Foods day 2 block 42 door 3
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 43 door 2
- d2 PO IG2838 Iron Gate Staples: 2 plt $1,292
- d2 placed parked Inbound Iron Gate Staples day 2 block 44 door 1
- d2 placed parked Inbound Riverside Housewares day 2 block 44 door 3
- d2 placed parked Inbound Millbrook Family Foods day 2 block 45 door 3
- d2 PO IG2839 Millbrook Family Foods: 8 plt $14,592
- d2 placed parked Inbound Millbrook Family Foods day 3 block 0 door 1
- d2 PO IG2840 Cornerstone Staples: 1 plt $672
- d2 placed parked Inbound Cornerstone Staples day 2 block 46 door 1
- d2 PO IG2841 Iron Gate Staples: 3 plt $888
- d2 placed parked Inbound Iron Gate Staples day 3 block 0 door 2
- d2 placed parked Inbound Cornerstone Staples day 2 block 47 door 1
- d2 placed parked Inbound Millbrook Family Foods day 3 block 0 door 1
- d3 placed parked Inbound Iron Gate Staples day 3 block 2 door 2
- d3 PO IG3842 Anchor Point Foods: 1 plt $864
- d3 placed parked Inbound Anchor Point Foods day 3 block 7 door 1
- d3 PO IG3843 Cornerstone Staples: 1 plt $400
- d3 placed parked Inbound Cornerstone Staples day 3 block 8 door 1
- d3 PO IG3844 Fairweather Trading Co.: 6 plt $7,104
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 9 door 1
- d3 PO IG3845 Ambrose Fine Foods: 3 plt $9,828
- d3 topped Ambrose Fine Foods up to its 240-case minimum (252 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 11 door 2
- d3 released 1 order(s): OG3337 (trailer 12.0 h away; 10.4 h work + 2 h)
- d3 PO IG3846 Blue Ridge Provisions: 4 plt $5,361
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 12 door 3
- d3 released 1 order(s): OG3338 (trailer 15.5 h away; 13.7 h work + 2 h)
- d3 PO IG3847 Steady Supply Grocers: 1 plt $520
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 14 door 1
- d3 placed parked Inbound Steady Supply Grocers day 3 block 14 door 2
- d3 PO IG3848 Millbrook Family Foods: 2 plt $960
- d3 placed parked Inbound Millbrook Family Foods day 3 block 15 door 2
- d3 PO IG3849 Cornerstone Staples: 3 plt $2,012
- d3 placed parked Inbound Cornerstone Staples day 3 block 16 door 3
- d3 PO IG3850 Millbrook Family Foods: 8 plt $14,592
- d3 placed parked Inbound Cornerstone Staples day 3 block 18 door 1
- d3 placed parked Inbound Millbrook Family Foods day 3 block 18 door 2
- d3 PO IG3851 Steady Supply Grocers: 3 plt $928
- d3 placed parked Inbound Millbrook Family Foods day 3 block 20 door 1
- d3 placed parked Inbound Steady Supply Grocers day 3 block 20 door 2
- d3 placed parked Inbound Steady Supply Grocers day 3 block 22 door 2
- d3 PO IG3852 Last Call Liquidators: 1 plt $864
- d3 placed parked Inbound Last Call Liquidators day 3 block 27 door 1
- d3 PO IG3853 Riverside Housewares: 1 plt $440
- d3 placed parked Inbound Riverside Housewares day 3 block 28 door 1
- d3 PO IG3854 Halloran Household: 6 plt $7,104
- d3 placed parked Inbound Halloran Household day 3 block 29 door 1
- d3 PO IG3855 Vessel & Vine Imports: 6 plt $19,656
- d3 topped Vessel & Vine Imports up to its 480-case minimum (504 cs)
- d3 placed parked Inbound Vessel & Vine Imports day 3 block 31 door 2
- d3 PO IG3856 Blue Ridge Provisions: 4 plt $5,361
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 32 door 3
- d3 PO IG3857 Riverside Housewares: 1 plt $560
- d3 placed parked Inbound Riverside Housewares day 3 block 33 door 1
- d3 placed parked Inbound Vessel & Vine Imports day 3 block 34 door 2
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 34 door 3
- d3 PO IG3858 Millbrook Family Foods: 2 plt $960
- d3 placed parked Inbound Millbrook Family Foods day 3 block 37 door 3
- d3 PO IG3859 Iron Gate Staples: 2 plt $1,440
- d3 placed parked Inbound Iron Gate Staples day 3 block 38 door 2
- d3 PO IG3860 Bulk Basin Foods: 1 plt $768
- d3 placed parked Inbound Bulk Basin Foods day 3 block 39 door 3
- d3 placed parked Inbound Millbrook Family Foods day 3 block 38 door 2
- d3 placed parked Inbound Iron Gate Staples day 3 block 40 door 2
- d3 PO IG3861 Millbrook Family Foods: 10 plt $15,904
- d3 placed parked Inbound Millbrook Family Foods day 3 block 40 door 3
- d3 PO IG3862 Iron Gate Staples: 3 plt $968
- d3 placed parked Inbound Iron Gate Staples day 3 block 42 door 2
- d3 placed parked Inbound Bulk Basin Foods day 3 block 44 door 2
- d3 released 1 order(s): OG4375 (trailer 21.5 h away; 19.7 h work + 2 h)
- d3 PO IG3863 Halloran Household: 3 plt $2,416
- d3 placed parked Inbound Halloran Household day 3 block 45 door 2
- d3 released 3 order(s): OG4373 (trailer 21.0 h away; 23.2 h work + 2 h); OG4374 (trailer 21.0 h away; 22.6 h work + 2 h); OG4376 (trailer 21.5 h away; 23.2 h work + 2 h)
- d3 placed parked Inbound Millbrook Family Foods day 4 block 0 door 1
- d3 placed parked Inbound Iron Gate Staples day 3 block 42 door 2
- d3 PO IG3864 Blue Ridge Provisions: 2 plt $3,000
- d3 topped Blue Ridge Provisions up to its 120-case minimum (200 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 43 door 3
- d3 PO IG3865 Homestead Market Co.: 1 plt $608
- d3 placed parked Inbound Homestead Market Co. day 3 block 45 door 2
- d3 placed parked Inbound Halloran Household day 3 block 45 door 3
- d3 PO IG3866 Dockside Closeouts: 1 plt $832
- d3 placed parked Inbound Dockside Closeouts day 3 block 46 door 2
- d3 placed parked Inbound Blue Ridge Provisions day 4 block 0 door 2
- d3 placed parked Inbound Homestead Market Co. day 3 block 47 door 2
- d3 PO IG3867 Anchor Point Foods: 3 plt $2,072
- d3 placed parked Inbound Anchor Point Foods day 4 block 0 door 3
- d3 PO IG3868 Coastal Cargo Exchange: 6 plt $5,544
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (264 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 4 block 2 door 2
- d3 PO IG3869 Meridian Provisions: 6 plt $7,104
- d4 placed parked Inbound Meridian Provisions day 4 block 2 door 3
