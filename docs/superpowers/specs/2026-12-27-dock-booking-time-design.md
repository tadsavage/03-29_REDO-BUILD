# Dock booking time: fixed first, then the buyer tightens it (2026-12-27)

Status: Mr Savage left the choice to Rachel on 2026-12-27. Part 1 waits for his go-ahead to build. Part 2 needs its own design before it is built.

## Why
The March demo ends when the player opens door two, so one door has to feel full because it IS full. Today the calendar is the limit: a slot is 19 min
per pallet, set 2026-11-01 when a pallet took about 15 game minutes. On 2026-11-10 the game clock was slowed to a third and the number stayed.
Recorded since 2026-11-28: load or offload 4.6 to 4.8 min per pallet (p90 5.4 to 8.5), gate to door 21 to 22 min (the code says 72).

## Part 1: fixed times (before the demo)
- Slot = 30 min to swap trucks + 7 min per pallet, rounded up to the next half hour. 7 pallets 1.5 h, 12 pallets 2 h, 22 pallets 3.5 h. No player setting.
- Drivers reach the gate about 45 min before the slot, not 90.
- Fines do not get stricter: the deadline keeps today's allowance (`AllowedMinutes`: 19 min a pallet, x1.25 outbound), separate from the slot length.
- Bookings already in a save keep their length (`DockAppointment.Span`).
- HAL books with the same rule, so its scores before and after cannot be compared.
- Code: `DockScheduleService` (`SpanForPallets`, `MinutesPerPalletLoad`, `AllowedMinutes`, `GateToDoorMinutes`), `OutboundTruckDispatchService`
  (`ArrivalLeadMinutes`). `GateToDoorMinutes` is also used by the deadline and by the score: keep those two as forgiving as they are.
- Empty holds keep their 4 h / 2 h default (`SpanFor`) until real numbers show they are in the way.
- Check: tests for the slot lengths and for "deadline not earlier than before"; then the door test again WITH deliveries, two runs with one door and two with two.
  Pass = trucks do not queue up over the day, no new fines, and one door is busy most of the shift.

## Part 2: the buyer tightens the times (after the demo)
- Comes with the buyer, at the Known rung.
- He looks at what trucks at THIS warehouse really needed, stuck machines and bad days included, and aims for a time that 9 of 10 trucks made.
- With at least 20 trucks measured and something to gain he asks: Yes / Try it for 3 days / Not now. He never changes it by himself.
- A rookie keeps a wide margin, a veteran a small one. Slots stay on half hours: finer steps would touch the whole Scheduler.
- If trucks start running over, he comes back and offers to loosen it.
- His file shows booked time against needed time.
- The message says "Buyer NAME", like supervisors do.

## Approaches looked at
1. Only fix the numbers. Simple, but the buyer gains nothing. 2. Times that follow the crew by themselves. The calendar would change without the player knowing why.
3. The player sets each slot. One more thing to learn on day one. **Picked: 1 now, 2 later but only through the buyer's question.**
