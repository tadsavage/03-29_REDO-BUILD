# General Manager avatar creator: design

Status: BUILT 2026-12-26. Approach stated in chat on 2026-12-26. Mr Savage chose "Yes, replace him" for the Jump In (V) boss and raised no
objection to the rest. Lines marked **(my call)** were Claude's proposals: change them freely.

## Why

Players should run the warehouse as themselves, not as a stock boss. They make their General Manager once, before the first
game, see them on a live ID badge, walk the floor as them in Jump In (V), and can restyle them later.

## Goals

- A full-screen creator that matches the reference mockup (dark slate panels, thin borders, hazard-trim pedestal, ID badge).
- One manager per player, shared by all saves. Restyling never touches game progress.
- No manager yet = the title menu only offers Create Manager Avatar, Settings and Quit.
- The manager replaces the suited man in Jump In (V), including the vest scene.
- New avatar parts submitted through the AOD show up in the creator with no second data entry.

## Not in this build

- Skirts and dresses (no models; later).
- A tutorial. The menu row exists and says "coming soon".
- A full achievement system. Only the unlock hook and one working example.

## What would make it a failure

- Items entered in two places.
- Existing employees changing their looks because of the manager's choices.
- A player with existing saves losing access to them (they only have to make a manager first).

## Approaches

1. **UI Toolkit screen on the existing AOD parts (chosen, my call).** Fits the project's menus; the wardrobe, tags and NSFW switch already
   exist. Cost: differs from the "Canvas" wording of the request.
2. Canvas screen with a new `AvatarItemData` library, as literally requested. Every item would be entered twice and
   the screen would be the odd one out among the menus.
3. Extend the AOD window itself. It is a developer tool; making it player-facing would complicate both.

## The parts

**Screen.** Own scene, UI Toolkit. Header with title, music slider (the existing `MusicVolume` setting), NSFW button, Back.
Left: name, employee ID, Man / Woman **(my call)**, body type (Regular / Skinny / Big-Boned), height 5'0" to 7'0", skin tone, head,
hair, hair colour, brow colour, glasses. Right: live ID badge with portrait, wardrobe by category with a visible horizontal
scrollbar, colour swatches, Randomize, Create Character. No age slider. Options without art stay hidden.

**Stage.** Octagonal concrete pedestal with hazard trim, title warehouse behind it, blur and haze on the background only.
Workers and a forklift cross left to right, wait 10 s off-screen, come back, forever.

**Camera.** Drag or A / D turns the avatar. Wheel and - / + zoom. F or the toggle moves between full body and face. Keys do
nothing while the name is being typed.

**Items.** The AOD parts are the catalogue. `AvatarItemData` is an optional add-on per part: display name, icon, and whether it is
unlocked by default. A part without one uses its own name, a rendered thumbnail, and is unlocked.

**Colours.** Parts share one texture, so skin, hair, brow and clothing colours recolour only the matching areas, never the
whole texture.

**NSFW.** The button is the existing Dirty Dev switch (it affects the crew too). Green = off, red = on. Editor and
development builds only.

**Unlocks.** `AvatarUnlockManager.UnlockAchievementItem("24_hour_vet_helmet")`, kept per player across saves, raises an event a
later mail / popup can use. Called when the first full in-game day has passed.

**Saving.** One profile file beside the saves. The name fills New Career and the company logo. Back leaves without saving.

**Confirm.** Create Character opens a window with the name (editable), Go Back and Continue. Continue saves and returns to the menu.

**Menu.** Without a profile: Continue, New Game, Load, Sandbox and Tutorial are disabled. With one: Continue and Load need a
save, as today.

**Mid-game.** "Edit Manager Appearance" opens the same screen from a running game and comes back to it unchanged.

**Jump In (V).** The boss is built from the profile. The vest scene is refitted so it works for every body and outfit. If the profile
is missing or cannot be built, the suited man is used.

**The crew notices a new look (Mr Savage, 2026-12-26).** After a look change in a game that already has employees, each employee
reacts once, the first time they see the boss afterwards. The line depends on what changed (hair, outfit, body or height,
man / woman) and on how well they know the boss: old hands comment, people who barely know the boss may ask who they are.
Tone: semi-humorous, dark, awkward, sometimes truly confused. His examples: "wow, that's a new look", "hey, like your haircut",
"did you just get a sex change", "who are you?".
- Only the change since that employee last saw the boss counts. Changing back before they see it = no reaction. **(my call)**
- People hired after the change never react. Who has seen which look is stored in the save, so a reload does not repeat lines.
- "Sees" = near the boss with a clear view in Jump In (V). Reactions are spread out, never a whole crew at once. **(my call)**
- The joke is on the awkward employee, not on any group of people. **(my call)**

## New art

- Skinny and Big-Boned: made by reshaping the current body and every garment together, so clothes keep fitting.
- Brows, wireframe / thick / safety glasses, hard hat with Viking horns: simple low-poly models.

## Order

1. Creator, stage, profile. 2. Menu, mid-game editing, Jump In. 3. New art.

## Left to the builder

Class names, layout numbers, the colour method, how body shapes are stored.
