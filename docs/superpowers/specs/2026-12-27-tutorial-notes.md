# Tutorial by text: notes (2026-12-27)

Status: NOTES, not an approved design. Nothing is built. The tutorial needs its own short design and Mr Savage's OK first.

## Decided by Mr Savage
- Uncle Tug coaches the whole tutorial by text message on the phone.
- Matching loudspeaker announcements, recorded by Mr Savage, like the "not going to load itself" ones already in the game.
- No supervisors while the tutorial runs. The player goes down to the floor in V mode and learns to drive a reach truck.
- The crew laughs and asks whether the boss knows what they are doing. Tug texts step by step ("pull back on the control arm, that's the S key").
- Hit something and there is a reaction ("Be careful, you'll kill somebody").
- Only build what is needed right now.

## What exists / what is new
- Exists: V mode on foot, `Intercom.Say(clip)`, 7 recordings, HUD alerts, crew remarks in speech bubbles, `BossLookReactions` (crew comments on the boss).
- New: the phone, the lesson steps, and DRIVING a machine as the player. V mode has no driving today; it is the biggest piece. One machine (the reach truck), one lesson, first.
- Driving must keep the rule that machines never pass through anything. "Hit something" = stop, thud, line; no physics or damage in the first version.

## No AI in the finished game
- Every message is written beforehand and shipped as text. No internet, no cost, always the same quality.
- A message is picked in three steps: what is going on (facts from the game), who talks (their style), then a line that fits and was not used lately. Blanks are filled in: {door}, {minutes}, {name}, {item}.
- 16 line files already work this way, about 1,800 texts in all. A new line = one line in such a file.
- Chains: a line can wait for the next event ("On my way" / arrives / "Done"), so a chat follows what really happens.
- Recordings cannot fill in names or numbers: keep them general, let the text carry the details.

## Clips to record (draft; wait until the steps are settled)
1. Morning, welcome: "Attention everybody. The new boss is here. Be nice."
2. First delivery: "Truck at the gate. Somebody look busy."
3. Boss on the floor: "Heads up. The boss is coming down to the floor."
4. Boss gets on a reach truck: "Clear the aisles. The boss is driving."
5. Hits something: "Whoever just hit that... we all heard it."
6. Drops the first pallet in the rack: "Well, I'll be damned. It's in the rack."
7. Nothing happening for a while: "Those pallets aren't going to put themselves away, people."
8. First order picked late: "We have a truck and an empty trailer. Those two go together."
9. First truck leaves on time: "First truck's out. Nobody cried. Good job."
10. End of the first day: "That's a wrap, folks. Same mess tomorrow."

## New level: what you just unlocked (Mr Savage, 2026-12-27; idea approved, not built, after the demo)
- Moving up a level: the new people you can hire and the new things you can build come down from above as big tiles, slam into place and bounce.
- They stay long enough to read, then each one shrinks and flies to the toolbar button where it now lives (Staff, Build), so the player sees where to find it.
- Each tile has a link to its page in the guide book ("Uncle Tug's Guide to Not Screwing This Up" is the working title).
- Rachel's additions: at most 3 or 4 tiles at a time; they leave on a click, never on a timer alone; the button keeps a "New" mark until it has been opened.
- Reuse: the fall, bounce, thud and dust of `DropMotion` / `PlacementFx`, and the flying tiles of `OrderFlowWidget`.
- In the demo: only the second door could use it, at the very end.
