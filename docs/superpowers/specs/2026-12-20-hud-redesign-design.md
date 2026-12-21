# HUD redesign: department dock (option A)

Approved by Mr Savage on 2026-12-20. Visual proposal with a clickable mock-up: `docs/HUD_Redesign/index.html`
(also the private page "HUD redesign proposal").

## Why

The HUD grew one feature at a time. Main windows sit behind the auto-hiding "Tool Bars" rail, groups follow the
code rather than the job, two buttons are misnamed ("Outbound Orders" opens Contracts, "Inbound Orders" opens
Purchasing), hotkeys are scattered (Staff = 2/3/4/6, Orders = 5/7/8/9/0), the top bar spends three of seven boxes on
expense counters, and dev readouts sit in the player's view. Goal: a first-day player can guess where a thing is.
Warehouse management first, simulator second, with springy, fun interactions.

## Goals

- Every department is always on screen, named, in core-loop order, with a badge when something inside needs the player.
- Any window is at most one click past its department button.
- Hotkeys 1-7 follow the same order; B = build; ` = dev overlay.
- The top bar shows what a manager watches: money + today's profit, reputation, clock + shift, pause and 3 speeds.
- Build is a clearly different mode.

## Non-goals

- Restyling the windows themselves (Purchasing, Hiring Board, ...). They open unchanged. Separate project later.
- New gameplay or new data. Badges and boards only read what services already track.

## Anti-goals (a failure even if it works)

- Anything the player uses every hour hidden behind hover or auto-hide.
- A wall of tiny icons on day one.
- Dev or test controls visible to a player.

## Approaches considered

- **A. Department dock (chosen):** 7 big labelled buttons + BUILD along the bottom, a card tray above the active one.
  Clean world view, room to grow; windows are one click deeper than B.
- **B. Full command strip:** every window (~20) as its own button. Nothing hidden, but crowded and tiny.
- **C. Side ledger:** a permanent left column listing everything. Easy to scan, costs a fifth of the screen.

**Keeping B and C cheap (Mr Savage asked):** what the HUD contains is data, separate from how it is drawn.
`HudCatalog` lists departments, their actions (label, subtitle, icon, open call, badge count, is-open check) and
hotkeys. The dock is one presenter (`DepartmentDockLayout`) reading that catalog. B or C is a new presenter over the
same catalog: roughly one plan step each, with no change to the catalog, the hotkeys or the windows.

## Layout (phase 1 + later phases)

- **Top left:** money plate (capital, today's profit = `RevenueToday - ExpensesToday`, star meter from reputation).
  Clicking it opens the existing finance breakdown panels. The old Hour Expenses / Today boxes go.
  Today's goals card (DailyObjectivesHud) sits under it (phase 2 restyle).
- **Top centre:** clock (day, time, sun/moon), shift bar, Pause / 1x / 2x / 3x. 1/4, 1/2, 5x, 8x show only with the dev
  overlay on. `SetSpeed` still accepts any value (HAL uses 3/5/8 in code).
- **Top right:** alert bell (phase 2) and menu button (Esc unchanged).
- **Right:** door board grown from the mini dock timeline (phase 2). Phase 1 moves the timeline card to the right tray zone.
- **Bottom left:** floor feed = Systems Log, filtered (phase 2).
- **Bottom centre:** the department dock, replacing the rail.

Departments and their actions (existing windows):

| Key | Department | Actions (first = opened by the key) |
|---|---|---|
| 1 | Sales | Customer offers (Contracts) |
| 2 | Purchasing | Buy stock (Purchasing) |
| 3 | Dock | Appointments (Scheduler) |
| 4 | Inventory | Item listing, New item & slots, Capacity, Pallet builder |
| 5 | Work | Work queue |
| 6 | Staff | On the floor (Roster), Hiring, Staff files, Shifts, Wardrobe (AOD) |
| 7 | Reports | Money, Operations |
| B | Build | existing build bar (category row + tools) in phase 1; new catalogue in phase 3 |
| ` | Dev overlay | Dev Console, Dev Settings, HAL 9000, Balance, Item Creator, extra speeds, Cell / FPS card |

Objectives and Warehouse Material (old UI CONTROL tab) move to: objectives card fold button, Menu > Settings (phase 2).
Until then the dev overlay holds them so nothing is unreachable.

## Rulings made while writing this (the builder's calls, check them)

- **A department key opens its first window and shows its tray** (6 = roster + Staff tray). Pressing it again closes
  both. Reason: an expert keeps one-key access to the main window; a newcomer sees the siblings.
- **Old per-panel hotkeys are retired.** The old `GameAction` entries (HiringBoard, EmployeeRoster, ...) default to no key,
  and a one-time migration clears saved digit rebinds for them (PlayerPrefs flag `Keys.HudV2`), so no digit fires two things.
- **The rail code stays, hidden, until the dock is verified in Play**, then is deleted in the same phase.
- Phase 1 leaves the tray widgets (log, timeline, open orders, FPS card) working; only their zones change.

## Phases (each a separate plan, each playable on its own)

1. Skeleton: catalog, dock, hotkeys, top bar, rail removed.
2. Door board, alert stack + bell, floor feed, objectives card, settings home for Warehouse Material.
3. Build mode: tint, catalogue tray, tool row.
4. Motion and sound pass.
5. Dev overlay polish.

## Left to the builder

USS values, exact spring curves, badge polling rate (cheap reads only, no per-frame scene searches), element names.
