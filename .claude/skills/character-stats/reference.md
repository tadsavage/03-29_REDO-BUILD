# Warehouse sim: worked example

Concrete choices made for the Unity warehouse sim (project `03-29-26 REDO`). Use as a starting point, not as rules for other games.

- **Stats:** fatigue, safety, morale, skill (+ `skillLevel`), 0–100. Morale baseline 50, max step 2 per game hour.
- **Shifts:** Day 06–14, Evening 14–22, Night 22–06. Evening morale penalty = 0.5 × Night. Day-of-week from game day: `(day - 1) % 7`, 0 = Monday.
- **Placeholder rates:** work 15/8 fatigue per hour, overtime 25/8, off-shift recovery 20/24, night fatigue ×1.25, +5% per consecutive day (cap 7), night morale -4, overtime -3, understaffed stress -3, short notice -5 for 24 hours (threshold 12 hours), understaffed penalty $500 per shift per day.
- **Accident preview defaults:** base chance 0.002 per employee-hour, rate multiplier 1.0, fatigue weight 1.0, morale weight 0.5. Starter catalog: collision (severe, both sent home), rack strike (rack damaged, locations emptied), dropped pallet, reach truck tipped, slip, back strain, clipped column, dock door hit.
- **XP:** low-morale multiplier from 0.25 at morale 0 to 1.0 at 50 and above.
- **Phases:** 1 clock, shifts, ledger, hourly tick, understaffing, accident preview. 2 break room and food. 3 friendship, leadership, charisma, promotion, injuries, Betty Page perk. 4 buyer room and buying. Later: parking, fights, levels and perks, rats.
- **Files:** see the spec, plan and map linked in `SKILL.md`.
