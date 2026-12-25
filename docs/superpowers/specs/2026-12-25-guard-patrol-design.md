# Security guard patrol - design, 2026-12-25 (approved by Mr Savage: "Build it")

**Why:** security should be worth hiring beyond the gate, and guards should be fun to watch.

**What:** Actions > "Patrol" on a Security guard becomes a real job: walk from stop to stop, do a comedy bit at each. "Work at Guard Shack" sends them
back to the gate (unchanged). Nobody at the shack = trucks drive in unchecked, as before. Off in HAL blocks (old wandering there).

**Personality**, one per guard for life, saved, on their cards. A guard mostly does their own three bits, now and then somebody else's:
- Try-Hard: speed trap (radar gun), bollard salute, overly serious notepad (with the magnifying glass)
- Slacker: sneaky smoke (stomped out when somebody comes), break room sniff, clumsy nightstick (twirl, launch, scramble)
- Paranoid: cartoon tip-toe, badge inspection, contraband (a soda, or a pretend cone, carried to the shack; never anything the player bought)

**Morale:** a hit is 2 points off Appreciated (4 at first, halved after measuring), or off Fun in the break room. One hit per worker per 4 game hours, at most 2 a day (saved).
Workers on foot stop for it (`CrewStage`). Drivers are never stopped: a halted machine blocks an aisle; they grumble and keep rolling.

**Props:** baton, radar gun, magnifying glass, notepad + pencil, cigarette, soda, cone. An icon over the head for every bit.

## Approaches
1. **Picked:** a component on the guard that walks with the normal `AiNavigation`, clips from the mood library, arms / legs posed in code, stops found in the building.
2. Hand-placed waypoints: no, every warehouse is player-built. `PatrolWaypoint` stays as an optional extra stop.
3. New Animator parameters / triggers: no, people here are animated with clips and code poses, so nothing would drive them.

All numbers sit in `Resources/GuardBehaviorData.asset`. Left to the builder: lines, exact poses, sounds.
