# Tasks

`[ ]` open, `[-]` partly done, `[x]` done and tested by automatic tests, `[!]` needs something from the owner

"Done" means that it compiles and its automatic tests pass. It does not mean that somebody played it on a phone.

## The shooter (version 0.4)

**Soldiers and weapons**
- `[x]` Eleven soldiers with real people, uniforms and motion capture
- `[x]` 29 weapons: rifles, SMGs, shotguns, snipers, machine guns, pistols, blades, grenades
- `[x]` 9 outfits, 11 weapon skins, dances, titles
- `[x]` Kneeling, lying, jumping, sprinting, aiming up and down, falling when hit

**Fight**
- `[x]` Exact hits on the drawn body, damage per body part, effect on the spot
- `[x]` Recoil, spread, reload, burst, scope, knives from behind, armour, medkits
- `[x]` Frag, flash, smoke and fire grenades; boosts on the map
- `[x]` One skill per soldier; `[ ]` levels and skills in depth (later)
- `[x]` Seven maps with real surfaces, houses, vehicles and a horizon; `[ ]` houses to walk through with stairs

**Screen and controls**
- `[x]` HUD: health, armour, weapons, small map, score, kills, damage direction, hit marks
- `[x]` 12 crosshairs, 6 colours, button size, left-handed layout, shooting by itself
- `[x]` Touch, keyboard and mouse, controller
- `[x]` Lobby, modes, training, weapons, soldiers, tasks, ranking, shop, settings, results
- `[x]` Every button can be moved and resized

**Online**
- `[x]` 1v1, 3v3, 5v5, 10v10, free for all, bomb, private rooms; only real players
- `[x]` Late players take free places, coming back after a lost connection
- `[x]` Rankings per day, week, month and season, per mode and together; rewards paid exactly once
- `[x]` Events for every day of the week, season rewards in thirty steps
- `[x]` Accounts, cloud save, dashboard
- `[!]` A running server: one command, see `deploy/README.md`
- `[!]` Google sign-in and purchases: written, need values from the Google consoles

**Delivery**
- `[x]` 78 rule tests, 17 server tests, picture tests in real Unity
- `[x]` APK from GitHub Actions
- `[ ]` Test on real phones: touch feel, frame rate in 10v10, heat
- `[x]` App icon; `[ ]` store page

## Before the shooter
Versions 0.1 to 0.3 were a fantasy game with heroes, missions and bosses. Accounts, cloud save, shop, purchases, seasons and the dashboard come from there. The rest was replaced; see `CHANGELOG.md`.
