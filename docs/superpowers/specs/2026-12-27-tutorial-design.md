# Tutorial: Uncle Tug texts you through your first day (design, 2026-12-27)

Status: DRAFT, ON HOLD (reputation comes first, 2026-12-27), waits for Mr Savage's OK. Nothing here is built. His decisions so far: `2026-12-27-tutorial-notes.md`, `docs/Campaign/index.html`.

## What it is for
After the first day the player has done the whole job once: a truck came in, freight went into the racks, an order went out, money came in. And they want to see tomorrow.

- Goal: 20 to 25 real minutes. That is a guess, to be measured in the first play.
- It starts from the button that exists: Tutorial > Enter Tug's Warehouse.
- Everything is real: real truck, real order, real money. No fake practice mode.

## The story that makes the lessons make sense
Tug retires today. Most of his crew left with him. Two old hands stayed: **a receiver and a dock stocker driver**. Nobody is left to drive the reach truck, so the first pallet is yours. That is why the boss has to go down to the floor and drive. (Agent's idea)

## Day one, in ten steps
Each step ends when it has really happened in the game, not when the player clicks "Next". Doing it early counts.

| # | The player | Tug texts | Shown by |
|---|---|---|---|
| 1 | Looks around: move, turn, zoom | "It's all yours, kid. Sorry about the roof. The dog's name is Furgy. He's in charge." | Camera has moved, turned and zoomed |
| 2 | Presses play and watches Tug's last delivery come in: 4 full pallets | "Truck's coming. I ordered that one, you're welcome. Hit play and stay out of the way." | Pallets stand in the lane, counted by the receiver |
| 3 | Goes down to the floor (V) | "See that freight on the floor? Nobody's left to put it away. Get down there." | The boss is on foot |
| 4 | Gets on the reach truck and puts ONE pallet in the rack | "Now pull back on the control arm. That's the S key." ... "Well look at you. Now do it 400 more times." | The pallet is in the rack |
| 5 | Hires a reach truck driver and gives them a day shift | "Or pay somebody who's good at it. Staff, then Hiring. Don't take the cheapest one. I did. Twice." | Hired, and the shift is set |
| 6 | Accepts the first order: 2 full pallets of what just came in | "Phone's ringing. That's the only customer I've got left. Be nice." | Order accepted |
| 7 | Books a truck at the door and releases the order | "No truck, no money. Put him on the Scheduler. Then release it, or nobody will touch it." | Booked and released |
| 8 | Speeds up time and watches it get picked, loaded and driven off | "Hit the fast button. I did 40 years of this at normal speed and look at me." | The truck has left; the payday sign shows |
| 9 | Buys stock for tomorrow and books its delivery | "He wants more tomorrow, and you're out. Buy it, then give the truck a time." | Bought and booked for tomorrow |
| 10 | Ends the day | "First truck out, and nobody died. Go home. Tomorrow's bigger." | The day-end window |

**The hook at the end.** The day-end window gets one new part, "Tomorrow": the truck at 8 a.m., the order it is for, and what is still missing: "He wants loose cases. You don't have a picker." (Today that window only looks back.)

**Day two** has one lesson, picking loose cases: hire a picker and give each item its pick slot. After that Tug only texts when something goes wrong. The campaign takes over there.

## The phone
- A phone at the right edge, above the bottom bar. It buzzes, the new text slides in, old ones stay to scroll back to.
- It never stops the game and never covers a window. The game waits by itself only while a step needs a decision (5, 6, 7, 9), so nobody loses money while reading.
- Two buttons: **Show me** (the camera flies there, or the right menu button glows) and **I know this** (skips the step; the game does it if the next step needs it).
- Stuck for a minute? Tug sends a hint. Stuck longer? The button glows by itself.
- All lines are written beforehand. No AI, no internet.

## What stays away on day one
- **Menus:** the bottom bar starts with Staff only. Sales, Dock, Purchasing and Work appear when Tug needs them. Hidden, not greyed out. (The list of 18 things to build waits for the campaign.)
- **Trouble:** no accidents, theft, clogged toilets, breakdowns, fires, rats or people quitting. No late fine on the first order. No supervisors.
- **Goods:** dry grocery only, no code dates, no cooling.

## Driving, the first version
One machine, one lesson.
- W / S drive, A / D steer, two keys for forks up and down, F to get on and off. The controls stay the same as on foot where they can.
- The forks help: close to a pallet or an empty rack space they line up by themselves.
- Hit something = stop, thud, a line from the crew ("I'm going on break"). No damage, no physics. A machine never passes through anything.
- You put away one pallet. The other three wait for the driver you hire, or you do them for fun.

## In three parts, he plays after each one
1. **The day without driving.** Phone, all steps except 4, "Tomorrow" in the day-end window. In this part a reach truck driver stayed too, so step 5 hires nobody yet and only teaches shifts. This proves whether the day teaches the job.
2. **Driving.** Step 4, then step 5 as written above. The biggest and riskiest part, so it gets its own short plan.
3. **Voice and polish.** His recordings, menus that fill up one by one, day two.

Why driving comes second: if the day itself is dull or confusing, we find out before the most expensive piece is built.

## Recordings
Do not record yet; the steps can still move. From the ten drafts in the notes, day one needs seven: 1 welcome, 2 first delivery, 3 boss on the floor, 4 boss is driving, 5 hit something, 6 first pallet in the rack, 9 first truck out. 7, 8 and 10 can follow.

## Found in the game while writing this
1. **The mortgage.** Tug's starting save carries the normal new-company loan: $500,000, with $12,500 due on day 8. One small customer can hardly pay that. My pick: no mortgage in Tug's building, he owned it. To be settled in the balance test.
2. **The first customer is too much for day one.** The starter contract sends 4 to 6 orders a day with 3 to 5 items each, all loose cases. So the tutorial brings its own two orders, and that contract comes later.
3. **Loose cases need a pick slot for every item, set by hand.** Without it the pickers find nothing. That is why day one ships full pallets only.
4. **A pickup cannot be booked for the next 4 hours.** That is 12 real minutes at normal speed and about 2.5 at 5x. It is the reason for step 8. If it still feels long, the first order gets an earlier truck.
5. **The player is called "Tug Dudley" unless they type a name.** The player cannot be their own uncle. The default needs another name.

## How we know it works
- Somebody who has never seen the game finishes day one without asking a question.
- We write down where they stop, how long each step takes, and whether they can say what they are waiting for tomorrow.
- Before that: every step tested by doing it early, skipping it, saving and loading in the middle of it, and doing nothing.

## Not in it
The drive to the customer, the guide book, texts from buyers and supervisors, cleaning by hand, falling tiles for new things, the second door.
