# What people do when there is no work (2026-12-27)

**Status:** first version built 2026-12-27, compiled, tested, seen in Play, not committed. Details: CLAUDE.md. Second step (chess at the table, supervisors finding people in the bathroom) not built.

Status: wanted by Mr Savage, first version comes right after the dock booking times.

## Why
Today idle people wave with "!!" (`NoWaypointIndicator` + the wave in `AgentAnimation`): an old alarm for "no waypoints", and most warehouses have none.
It looks broken. A crew that visibly hangs around is also how the demo makes the player want door two.

## What he wants
They hide around in the break room, out in the parking lot, even in the bathrooms. They smoke a lot. Maybe they play chess.

## First version
- The alarm stays only for somebody who is really stuck on the way to something.
- Under about 3 game minutes without work: stand normally. After that pick a spot: break room, outside by the parked cars, bathroom, or chat with the nearest idle person.
- Smokers smoke most of the time, outside or in the break room. Reuse `BreakActivity` (chair, mug, cigarette) and the mood clips.
- No break room or parking lot: along a wall, never in lanes, aisles, doors or a machine's way.
- Work comes first: a new job is taken at once, the spot is given up. Claiming must not get slower than today.
- It is not a break: no rest, no risk or morale change, so the balance stays as it is.
- Off in HAL blocks at first apart from the waving, so scores stay comparable.

## Second step
- Chess: a board on the break room table, two people sit across from each other, a crowd of one or two, someone flips the board when a job comes in.
- Hiding: bathroom stall for far too long, supervisor finds them (fits the existing "get moving" talks).

## Check
A shift with too little work: nobody waves, nobody stands in a lane, jobs start as fast as before.

## Later, after the demo: the boss sits down with them (Mr Savage, 2026-12-27; needs its own design)
- In V mode, sit down at the table and play cards or chess with the crew. It bonds: morale up, people more loyal.
- "Cool boss" as a number for the leader. Word gets out: applicants mention it now and then, and more or better people apply.
- Supervisors who are around when the boss does this slowly learn it and start doing it themselves.
- Rachel's additions: once a day per person so it cannot be milked,
  letting them win counts as nice, and playing while a truck is waiting costs respect.
- Reuse: the feelings Fun and Appreciated, the notice / quitting rules, `HiringService` (the survey score already moves how many people apply and how
  good they are), applicants' pitch lines, supervisor traits and respect.
- **Real, playable games, like the ones inside some RPGs** (Mr Savage, stressed: "I'm not kidding when I say play"). Not an animation with a result.
  Each game is a small thing of its own at the table: real rules, the player makes every move, the crew member plays back.
  Order: CHESS FIRST (his choice; poker is what crews really play, but he does not know it), then blackjack, poker last. Chess needs a simple built-in opponent (no AI service; how well somebody plays depends on the person), then poker or dominoes.
  Personality shows: the hothead flips the board, the slacker plays slowly, the sneaky one cheats and you can catch them.
