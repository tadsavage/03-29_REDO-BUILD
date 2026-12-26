// Icons: white shapes on a 48 x 48 tile. f = filled, everything else is a 3 px line.
const G = {
shoe:'<path class=f d="M7 14h11l5 9 15 5q4 2 4 7H7z"/><path d="M4 40h38M2 20h5M1 27h5"/>',
bolt:'<path class=f d="M28 4 10 27h12l-4 17 20-25H26z"/>',
coffee:'<path class=f d="M9 19h24v14q0 8-8 8h-8q-8 0-8-8z"/><path d="M33 22h4q5 0 5 5t-5 5h-4M16 13q-3-4 0-8M26 13q-3-4 0-8"/>',
next:'<path class=f d="M7 9l17 15L7 39zM25 9l17 15-17 15z"/>',
hat:'<path class=f d="M8 31q0-19 16-19t16 19z"/><path d="M4 35h40M24 8v13"/>',
broom:'<path d="M38 5 24 23"/><path class=f d="m18 19 12 9-8 15q-9 0-17-9 8-4 13-15z"/>',
plunger:'<path d="M24 4v22"/><path class=f d="M10 38q0-13 14-13t14 13z"/><path d="M7 42h34"/>',
heart:'<path class=f d="M24 42Q4 28 6 16q2-9 10-9 5 0 8 6 3-6 8-6 8 0 10 9 2 12-18 26z"/>',
horn:'<path class=f d="M6 19h9L34 8v32L15 29H6z"/><path d="M13 30l3 12h5M39 18q4 6 0 12"/>',
crown:'<path class=f d="M6 36 4 13l11 9 9-15 9 15 11-9-2 23z"/><path d="M7 42h34"/>',
box:'<path class=f d="M12 6h24v20H12z"/><path d="M5 27v10q0 5 6 5h26q6 0 6-5V27M24 7v8" />',
eye:'<path d="M4 24q20-28 40 0-20 28-40 0z"/><circle class=f cx=24 cy=24 r=7 />',
arm:'<path class=f d="M8 40V25l7-17 8 2-3 13q14-8 20 3 5 14-8 14z"/>',
wrap:'<rect class=f x=8 y=8 width=15 height=32 rx=3 /><path d="M23 12h19M23 20h19M23 28h19M23 36h19"/>',
flame:'<path class=f d="M25 4q2 10 9 16t5 14q-3 10-15 10T9 33q-1-8 6-14 0 6 4 7 0-12 6-22z"/>',
reach:'<path class=f d="M6 18h17v18H6z"/><path d="M8 18V7h13v11M28 4v35M28 36h16"/><circle class=f cx=11 cy=39 r=4 /><circle class=f cx=22 cy=39 r=4 />',
lift:'<path class=f d="M24 4 10 19h9v10h10V19h9z"/><path d="M8 36h32M8 43h32"/>',
slick:'<path d="M6 5v38M42 5v38M30 7q-16 7-6 17t-6 17"/><path class=f d="m12 34 6 11 9-8z"/>',
battery:'<path d="M5 14h33v21H5z"/><path class=f d="M39 20h5v9h-5zM10 19h7v11h-7zM19 19h7v11h-7z"/>',
snip:'<circle cx=13 cy=36 r=6 /><circle cx=35 cy=36 r=6 /><path d="M16 31 34 5M32 31 14 5"/>',
loop:'<path d="M9 27a15 15 0 0 1 26-13M39 21a15 15 0 0 1-26 13"/><path class=f d="m38 5 1 14-13-3zM10 43 9 29l13 3z"/>',
blocks:'<path class=f d="M5 29h11v11H5zM17 29h11v11H17zM17 17h11v11H17zM29 29h13v11H29zM31 5h11v11H31z"/><path d="M36 19v6"/>',
truck:'<path class=f d="M3 12h26v22H3zM31 19h8l6 8v7H31z"/><circle class=f cx=12 cy=38 r=5 /><circle class=f cx=36 cy=38 r=5 />',
clock:'<circle cx=24 cy=24 r=18 /><path d="M24 12v13l8 6"/>',
scan:'<path d="M8 10v28M15 10v28M21 10v28M29 10v28M34 10v28M41 10v28"/><path d="M3 24h42" stroke="#ff5b4d"/>',
stamp:'<path class=f d="M18 6h12v9l-3 11h13v9H8v-9h13l-3-11z"/><path d="M7 42h34"/>',
cal:'<path d="M6 10h36v32H6z"/><path class=f d="M6 10h36v9H6z"/><path d="M15 5v8M33 5v8M15 30l6 6 12-11"/>',
rat:'<path class=f d="M6 31q2-14 18-14 12 0 18 13-6 6-16 6H12q-6 0-6-5z"/><circle class=f cx=32 cy=15 r=5 /><path d="M7 32q-5 8 8 9"/>',
wrench:'<path class=f d="M42 12a11 11 0 0 1-15 12L13 42l-7-7 18-14A11 11 0 0 1 36 6l-6 7 5 5z"/>',
gear:'<circle cx=24 cy=24 r=9 /><path d="M24 4v8M24 36v8M4 24h8M36 24h8M10 10l5 5M33 33l5 5M38 10l-5 5M15 33l-5 5" stroke-width="5"/>',
coin:'<circle cx=24 cy=24 r=18 /><path d="M31 17q-3-4-8-3t-5 5q0 4 6 5t6 5-6 5-8-3M24 10v28"/>',
snow:'<path d="M24 4v40M7 14l34 20M41 14 7 34M18 7l6 6 6-6M18 41l6-6 6 6"/>',
bell:'<path class=f d="M8 35q5-5 5-15 1-11 11-11t11 11q0 10 5 15z"/><path d="M20 41q4 4 8 0M24 4v4"/>',
mop:'<path class=f d="M8 24h32l-4 19H12z"/><path d="M11 23q13-20 26 0M31 14 40 4"/>',
badge:'<path class=f d="m24 4 6 9 11-1-1 11 5 8-10 4-4 9-7-5-7 5-4-9-10-4 5-8-1-11 11 1z"/>',
shield:'<path class=f d="M24 4 41 10q1 24-17 34Q6 34 7 10z"/>',
talk:'<path class=f d="M5 8h38v24H22L11 42V32H5z"/>',
book:'<path class=f d="M24 12Q15 6 5 9v29q10-3 19 3 9-6 19-3V9q-10-3-19 3z"/><path d="M24 13v26" stroke="#0008"/>',
shake:'<path class=f d="m3 15 10-4 11 5 11-5 10 4-3 15-17 12L6 30z"/><path d="m17 24 7-8 12 13" stroke="#0008"/>',
magnet:'<path d="M12 6v18a12 12 0 0 0 24 0V6" stroke-width="9"/><path d="M7 13h10M31 13h10" stroke="#0008"/>',
phone:'<rect class=f x=13 y=4 width=22 height=40 rx=4 /><path d="M18 35h12M18 10h12" stroke="#0008"/>',
ball:'<circle class=f cx=24 cy=20 r=15 /><path class=f d="M12 36h24l4 8H8z"/><path d="M16 17q2-6 8-6" stroke="#0008"/>',
tag:'<path class=f d="M5 6h18l20 20-17 17L5 23z"/><circle cx=14 cy=15 r=2 stroke="#000a"/>',
moon:'<path class=f d="M30 5A20 20 0 1 0 43 32 17 17 0 0 1 30 5z"/>',
face:'<circle cx=24 cy=24 r=18 /><path d="M15 28q9 10 18 0M17 18v2M31 18v2"/>',
house:'<path class=f d="M24 5 4 23h6v19h28V23h6z"/>',
stink:'<path d="M14 42q-8-9 0-18t0-18M25 42q-8-9 0-18t0-18M36 42q-8-9 0-18t0-18"/>',
donut:'<circle cx=24 cy=24 r=13 stroke-width="11"/><path d="m15 14 3 3M33 15l-3 3M12 27h4M32 32l3 2M22 36v4" stroke="#0009"/>',
mic:'<rect class=f x=17 y=4 width=14 height=24 rx=7 /><path d="M10 21q0 14 14 14t14-14M24 35v9M16 44h16"/>',
bag:'<path class=f d="M18 13h12q14 12 11 24-2 6-9 6H16q-7 0-9-6-3-12 11-24z"/><path d="m16 5 3 7h10l3-7"/>',
fist:'<path class=f d="M10 12q4-4 8 0 3-6 8-1 5-4 8 2 5 0 5 6v7q0 7-6 9v9H17v-9q-7-3-7-10z"/><path d="M18 13v8M26 12v9M34 14v7" stroke="#0008"/>',
loo:'<path class=f d="M9 5h11v17H9zM9 24h31q0 11-13 12l2 8H15l-2-10q-4-4-4-10z"/>',
dice:'<path d="M7 7h34v34H7z"/><circle class=f cx=16 cy=16 r=3 /><circle class=f cx=32 cy=32 r=3 /><circle class=f cx=24 cy=24 r=3 /><circle class=f cx=32 cy=16 r=3 /><circle class=f cx=16 cy=32 r=3 />',
cup:'<path class=f d="M13 5h22v13q0 11-11 11T13 18z"/><path d="M13 9H5q0 12 10 12M35 9h8q0 12-10 12M24 29v9M14 42h20"/>',
bone:'<path class=f d="M10 5a6 6 0 0 1 8 7l18 18a6 6 0 1 1-1 8 6 6 0 1 1-6-6L13 17a6 6 0 1 1-6-6q-1-4 3-6z"/>',
card:'<path d="M5 10h38v28H5z"/><circle class=f cx=15 cy=21 r=5 /><path d="M25 19h12M25 27h12M9 32h12"/>'};

// Skill: icon, name, ranks, what it does ({n} = n for every point in it), a joke. A skill opens when the one above it in its column is full.
const T = {
basics:{n:'Warehouse Basics',c:'#5c9bc4',who:'Everybody',s:[
 ['shoe','Quick Feet',3,'Walks {5}% faster.','Walks like the coffee is free.'],['hat','Safety Nerd',3,'Accident risk fills {10}% slower.','Reads the handbook. For fun.'],['heart',"Everybody's Friend",3,'Likability +{8}.','Remembers your birthday. And your dog\'s.'],
 ['coffee','Coffee Powered',2,'Gets tired {10}% slower, and {1} more coffee a shift still helps.','Runs on black coffee and spite.'],['broom',"Janitor's Best Friend",2,'Cleans up {2} messes a shift on the way past.','Cannot walk past a puddle.'],['horn','Hype Man',2,'Every truck finished: coworkers within 10 m work {4}% faster for half an hour.','WOOOOO! PALLETS!'],
 ['next','Self-Starter',1,'With nothing to do in their job, helps out in another job they know.','Allergic to standing around.'],['plunger',"Plumber's Buddy",1,'Clears 6 out of 10 clogs without the plumber.','Knows how to jiggle the handle.'],['crown','Born Leader',1,'Coworkers within 10 m work 5% faster. May learn Supervisor.','People just follow. Even to the restroom.']]},
sel:{n:'Order Selector',c:'#f07e2d',who:'Pallet jack',s:[
 ['bolt','Pedal Down',3,'Pallet jack drives {5}% faster.','Has never seen the brake.'],['box','Fast Hands',3,'Picks cases {5}% faster.','You blink, the pallet is done.'],
 ['eye','Eagle Eye',3,'{20}% fewer mispicks.','Reads barcodes with the naked eye.'],['arm','Strong Back',2,'Picking tires them {10}% less.','Lifts with the legs. Mostly.'],
 ['wrap','Wrap Star',2,'Wraps pallets {25}% faster.','Two laps, one spin, no regrets.'],['flame','Hot Streak',1,'After 3 pallets without a mistake: 10% faster until the next break.','Do not talk to them right now.']]},
reach:{n:'Reach Truck Operator',c:'#4c96d6',who:'Reach truck',s:[
 ['bolt','Heavy Foot',3,'Reach truck drives {5}% faster.','Zero hesitation. Some screaming.'],['lift','High Rise',3,'Forks go up and down {8}% faster.','Top level? Already there.'],
 ['slick','Slick Willy',3,'Their truck takes {15}% less damage.','Parks it in a phone booth.'],['battery','Light on the Pedal',2,'Battery lasts {10}% longer.','Coasts on charm.'],
 ['snip','Snip Snip',2,'Cuts the plastic wrap {25}% faster.','Owns a knife with a name.'],['loop','Never Drives Empty',1,'Always takes the closest job next.','Hates the way back.']]},
dock:{n:'Dock Stocker Operator',c:'#966edc',who:'Dock stocker',s:[
 ['truck','Dock Whisperer',3,'Empties trailers {5}% faster.','Talks to the dock plate. It listens.'],['blocks','Pallet Tetris Master',3,'Loads trailers {5}% faster.','Waits all day for the long piece.'],
 ['slick','Easy on the Machine',3,'Their machine takes {15}% less damage.','Says sorry to the bumper.'],['clock','Hurry-Up Offense',2,'{8}% faster when a truck is due out within the hour.','Two-minute drill, every hour.'],
 ['battery','Light on the Pedal',2,'Battery lasts {10}% longer.','Coasts on charm.'],['shake','The Driver Likes Them',1,'Once a day a late truck they loaded gets 30 minutes extra before the fine.','Brings the driver a donut.']]},
recv:{n:'Receiver',c:'#46be73',who:'On foot, scanner',s:[
 ['scan','Fast Scanner',3,'Checks pallets in {5}% faster.','Beep. Beep. Beep. Beep.'],['eye','Damage Detective',3,'{2} in 100 pallets: finds damage the vendor pays for ($150).','CSI: Aisle 3.'],
 ['cal','Code-Date Hawk',3,'Dated stock they receive keeps {1} day longer: they send back the old stuff.','Smells Tuesday on a yogurt.'],['shoe','Clipboard Sprint',2,'{10}% less walking time between pallets.','Paperwork at a jog.'],
 ['rat','Nose for Rats',2,'{25}% less chance that rats move in.','"That box just moved."'],['stamp','Golden Stamp',1,'Vendors trust the count: purchase orders cost 1% less.','Nobody argues with the stamp.']]},
mech:{n:'Mechanic',c:'#8296aa',who:'Maintenance shop',s:[
 ['wrench','Wrench Speed',3,'Repairs and checkups {8}% faster.',''],['coin','Parts Guy',3,'Parts cost {8}% less.',''],['gear','Better Than New',3,'Machines wear {8}% slower for a week after a visit.',''],['truck','Road Service',2,'{20}% chance to fix it where it stands.',''],['battery','Battery Doctor',2,'Batteries charge {10}% faster.',''],['cup','Miracle Worker',1,'1 in 5 repairs needs no parts at all.','']]},
fridge:{n:'Refrigeration Tech',c:'#60c8f0',who:'Cooling units',s:[
 ['wrench','Roof Runner',3,'Roof jobs done {8}% faster.',''],['coin','Parts Guy',3,'Parts cost {8}% less.',''],['snow','Fine Tuning',3,'Units they service use {4}% less power.',''],['shoe','Ladder Legs',2,'Climbs {25}% faster.',''],['bell','Something Sounds Off',2,'Warns you {1} day before a unit breaks.',''],['cup','Ammonia Whisperer',1,'A unit cannot break for 5 days after a service.','']]},
sani:{n:'Sanitation',c:'#32b9b9',who:'Mop and plunger',s:[
 ['mop','Mop Speed',3,'Cleans {8}% faster.',''],['plunger',"Plumber's Apprentice",3,'Clears {15}% more clogs without the plumber.',''],['rat','Pied Piper',3,'Catches {1} rat a night.',''],['loo','Shine On',2,'Bathrooms stay clean {20}% longer.',''],['stink','Nose Blind',2,'Rotten food slows them {50}% less.',''],['cup','Spotless',1,'A day without a mess: +1 morale for everybody.','']]},
guard:{n:'Security',c:'#3454be',who:'Gate and patrol',s:[
 ['eye','Eyes Open',3,'Gate checks {8}% faster.',''],['face','The Stare',3,'Fired people yell {20}% shorter.',''],['bag','Human Lie Detector',3,'{20}% less theft and slacking while on duty.',''],['coffee','Light Sleeper',2,'Dozes off {40}% less.',''],['talk','Good Witness',2,'{25}% more write-ups hold up when they saw it.',''],['shield','Nobody Gets Past',1,'No theft at all during their shift.','']]},
sup:{n:'Supervisor',c:'#e0a040',who:'The floor',s:[
 ['talk','Good Talk',3,'Conversations go well {6}% more often.',''],['book','Teacher',3,'Lessons give {15}% more experience.',''],['shield','Peacemaker',3,'Stops {20}% more fights.',''],['eye','Long Reach',2,'Crew feels them from {4} m further away.',''],['heart','Earned It',2,'Respect grows {20}% faster.',''],['crown','Captain',1,'Everybody on their shift works 3% faster.','']]},
hr:{n:'HR',c:'#e268a6',who:'HR office',s:[
 ['talk','Smooth Talker',3,'People ask for {2}% less in a raise.',''],['card','Paper Trail',3,'Meetings {10}% shorter, and the paper holds up.',''],['heart','Open Door',3,'Somebody who leaves a meeting unhappy gets over it {15}% sooner.',''],['magnet','Headhunter',2,'{1} more applicant on the Hiring Board.',''],['shake','Marriage Counselor',2,'{25}% fewer breakups end in a scene.',''],['fist','Union? What Union?',1,'Union talk grows 25% slower.','']]},
buy:{n:'Buyer',c:'#d6b632',who:'Office desk',s:[
 ['tag','Haggler',3,'Prices {1}% lower.',''],['phone','Speed Dial',3,'Places orders {10}% faster.',''],['truck','Rush It',3,'{5}% of orders arrive a day early.',''],['ball','Crystal Ball',2,'Sees price changes {1} day ahead.',''],['shake','Golf Buddies',2,'Vendor reputation grows {15}% faster.',''],['coin','Bulk Deal',1,'Full truckloads cost 2% less.','']]}};

// Trait pairs: icon, good side, what it does, bad side, what it does. o = already in the game, r = rare (wheel only)
const P = [
['moon','Overtime Vampire','Happy to stay late: overtime lifts morale.','Hates Overtime','Overtime hurts twice as much. May refuse and go home.','o'],
['loop','Shift Anchor','Any hours, any day, no complaints.','Creature of Habit','Odd shifts and moving start times hurt twice as much.','o'],
['face','Upbeat','Good days count more, bad days less.','Grumpy','Bad days count more, good days less.','o'],
['battery','Tireless','Gets tired 25% slower.','Tires Easily','Gets tired 25% faster.','o'],
['shield','Thick Skinned','Morale knocks hurt 40% less.','Sensitive','Morale knocks hurt 40% more.','o'],
['house','Homebody','Glad to be sent home early.','Needs the Hours','Hates being sent home early: rent is due.','o'],
['book','Fast Learner','Gains 50% more experience.','Thick as a Pallet','Gains 25% less experience.',''],
['clock','Human Timeclock','Never late, never a no-show.','Always Late','Late three times as often. The bus, the dog, the moon.',''],
['hat','Safety First','Accident risk fills 25% slower.','Cuts Corners','Risk fills 25% faster, but works 4% faster.',''],
['eye','Detail Oriented','Half the mistakes.','Butterfingers','Twice the mistakes.',''],
['coin','Company Man','Praise counts double. Asks for raises half as often.','Always Broke','Asks for a raise twice as often.',''],
['snow','Human Thermometer','The freezer does not tire them.','Always Cold','Cold rooms tire them twice as fast. Wears two coats.',''],
['stink','Iron Stomach','Rot, floods, dead rats: keeps eating the sandwich.','Weak Stomach','Turns green twice as fast.',''],
['shake','Peacemaker','Fights near them fizzle out half the time.','Hothead','Twice as likely to swing first.',''],
['talk','Smooth Talker','Better luck in HR and in love.','No Filter','Says it out loud. Morale around them drops a little.',''],
['donut','Snack Smuggler','Brings donuts once a week: +2 morale for the shift.','Snack Thief','Somebody\'s lunch is gone. Again. -1 morale for one person a day.',''],
['mic','Breakroom Comedian','Breaks with them lift Fun. Terrible jokes.','Drama Queen','Breaks with them lower Appreciated. Heard something about you.',''],
['broom','Neat Freak','Never makes a mess.','Slob','Leaves twice the mess, everywhere.',''],
['bag','Honest','Never steals, and tells you who does.','Sticky Fingers','A case goes missing now and then.',''],
['fist','Loyal','Never joins a union.','Loves a Picket Line','Brings union talk to lunch: twice the pull.',''],
['rat','Rat Whisperer','Not scared, and catches one now and then.','Scared of Rats','Sees a rat, screams, gone for ten minutes.',''],
['loo','Iron Bladder','Half as many restroom trips.','Tiny Bladder','Twice as many restroom trips.',''],
['phone','Head Down','Slacks off half as often.','Phone Zombie','Slacks off twice as often. It was one video.',''],
['dice','Lucky','Accidents come out one size smaller.','Cursed','The vending machine always eats their money.',''],
['wrench','Forklift Whisperer','Machines take almost no damage under them.','Poltergeist','Things break when they walk by.','r'],
['cup','Local Legend','Everybody near them gains 20% more experience.','Main Character','Stops to tell the story. All of it.','r'],
['coffee','Golden Thermos','Coffee always works at full strength.','Decaf','Coffee does nothing. Nobody has told them.','r'],
['bone','Unbreakable','Cannot be badly hurt.','Walking OSHA Violation','Risk fills 50% faster. The hat is on backwards.','r']];

const TUG = ["Attention, everybody. Somebody down there just got better at their job. Let's all try that.","This is Tug. We have a level up in the building. No, there is no bonus. Clap.","Would the crew please stop what they are doing and look impressed.","Somebody leveled up. The rest of you, I know where you park.","Ladies and gentlemen, a skilled worker. I didn't think we could afford one.","Level up on the floor! Put it on the fridge. Not my fridge.","Good news from the floor. First time I've said that this week."];
