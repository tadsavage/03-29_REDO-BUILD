# Ammonia cooling (2026-12-24, approved by Mr Savage 2026-12-24: "Build part 1")

**Why:** give the player a costly, risky machine worth owning. Cold rooms make stock last longer (the answer to the rot added on
2026-12-23). The price is power, upkeep, and a small chance of a catastrophe when upkeep is skipped.

**From Mr Savage:** units on the roof, low poly like his two pictures; seen only when the roof around them is; a thermometer widget with room
temperature, setpoint, kWh and hours to maintenance; expensive power on the utilities line; at zero hours a chance of a costly breakdown or a
replacement of about $75,000; a small chance of a release with an explosion and a deadly cloud, and ambulances, police, firefighters and news.
Cold = stock lasts longer. **Everything else here is Claude's proposal**, and every number is one constant, easy to change.

## Part 1: the cooling system

**The unit.** Build > Equipment, $75,000. Grey box, two fans that spin while it runs, louvres, electric box with the warning sign, yellow
AMMONIA and blue WATER pipes. It goes on the roof only, over a closed room. It takes no floor space, so racks can stand under it.
Selling follows the normal sell-back rate. If the roof under it goes, the unit is sold at that same rate, with a log line.

**Seen with the roof.** Hidden when the roof is hidden, see-through when the roof goes see-through. While one is on the mouse the roof is shown.

**A room** = roofed squares joined together, closed in by walls. A U-shaped building with an open side cannot be cooled ("Close the last wall
first"). An office inside the warehouse is its own room.

**Temperature.**
- Outside is always 75 F. No unit = 75 F inside.
- One unit fully cools 400 squares. Too few units = the room stops part of the way down.
- Setpoint 30 to 60 F, new rooms start at 36 F. The room moves about 6 F an hour at most.

**What cold does.** At 36 F or colder, stock keeps twice as long. At 60 F or warmer there is no gain; in between it is gradual. It counts by the
hour, so a pallet that spent half its life in the cold gains half as much. Rotten stock stays rotten.

**Power.** 100 kW at full effort, $0.42 a kWh = about $1,000 a day per unit. A warmer setpoint uses less. Charged every hour, on the
**Utilities** line (today's unused Electricity line, renamed).

**Maintenance.** 240 running hours. The mechanic costs $3,000, takes 2 hours with the unit off, and sets the clock back to 240. Past zero:
10% chance a day of a breakdown.

**Breakdown.** The unit stops and the room warms up. 7 in 10 can be repaired ($20,000, 6 hours). 3 in 10 are finished: replace ($75,000,
12 hours) or remove. Alert card with a camera jump; nothing pauses.

**The widget** (left strip, tab "Cooling", the tab shows the temperature):

```
+--------------------------------------+
| COOLING            Main warehouse  > |   arrow = next room
|   _                                  |
|  | |-60    41 F       set  [-] 36 [+]|
|  |#|-50    cooling down              |
|  |#|-40                              |
|  |#|-30    Power now      87 kW      |
|  (###)     Today   1,240 kWh   $521  |
|            Stock lasts 1.8x longer   |
|  Unit 1   maintenance in 212 h       |
|  Unit 2   OVERDUE 14 h   [Service]   |
+--------------------------------------+
```

**Alerts:** maintenance due within 24 hours (amber), overdue (red), broken down (red).

## Part 2: the release

Built after part 1 has been played.

- **Chance:** 1 in 20 breakdowns, so only ever after skipped maintenance.
- **Scene:** siren and warning on the intercom, the unit explodes, a yellow-green cloud pours into the room and drifts out of the doors.
- **People:** everyone drops their work and runs for the nearest door. Too long in the cloud = hurt, then dead. At most 3 deaths in one release,
  through the existing accident system ($150,000 each, money line Medical).
- **Who comes:** ambulances for the hurt, two police cars that close the gate, a fire truck whose crew sprays the cloud down, then a news van with
  a reporter and a camera.
- **Closed:** no trucks and no work until the cloud is gone, about 6 hours. Then the crew returns, shaken: morale and Safe drop.
- **Afterwards:** the unit is destroyed and must be bought again. Reputation drops because of the news.
- **To make:** firefighters, police car, fire truck, news van. We have police and reporter people and the ambulance.

## Rules
- Off in HAL blocks: no power bill, no breakdowns, no release, nothing kept cold.
- Saved: units, setpoints, temperatures, hours left, repairs under way, cold time per pallet. Old saves load with no units.
- A release under way at a save is over after a load; its dead and hurt stay so.

## Approaches
- **Placing the unit:** (a) a normal grid object, (b) its own small placing mode like the drag-out offices. **b**: the grid has one floor, so a
  normal object would block the racks and people under it.
- **Cold and code dates:** (a) change how long a pallet lives when it arrives, (b) push its date back while it stands in the cold. **b**: moving a
  pallet or losing power then has a real effect.
- **Order of work:** (a) all at once, (b) cooling first, release second. **b**: the release needs new vehicles and touches every worker, and must not
  hold up the useful part.

## Not in this build
Frozen or chilled goods, outdoor weather, doors letting cold out, a maintenance employee, stock ruined by ammonia, fines from an inspector.

## Left to the builder
How the model is made (code or Blender), file layout, save format, the look of the fans and the cloud.
