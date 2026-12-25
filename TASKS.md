# Tasks

`[ ]` pending, `[-]` in progress or partly done, `[x]` implemented, `[!]` blocked, `[CI]` waiting for GitHub Actions, `[PASS]` compiled and tested by GitHub Actions

PASS means that it compiles and its automatic tests pass. It does not mean that somebody played it on a phone.
Phases 1 to 9 passed with version 0.2 (commit `bfff651`, 24 December 2026). Phase 10 is version 0.3.

## PHASE 1 - PROJECT AND ARCHITECTURE

- `[x]` Inspect existing Unity project
- `[x]` Identify existing implemented features
- `[x]` Inspect multiplayer architecture
- `[x]` Inspect existing progression and saves
- `[x]` Inspect assets and animations
- `[x]` Inspect GitHub Actions
- `[PASS]` Establish shared gameplay architecture
- `[PASS]` Prepare database architecture

## PHASE 2 - GRAPHICS

- `[PASS]` Improve environment
- `[PASS]` Improve character presentation
- `[PASS]` Improve lighting
- `[PASS]` Improve shadows
- `[PASS]` Improve materials
- `[PASS]` Improve weapons
- `[PASS]` Improve spell effects
- `[PASS]` Improve monster effects
- `[PASS]` Improve boss effects
- `[-]` Improve animations - upper body, windups, recoil and lean are done; there are still only twelve clips
- `[PASS]` Improve camera
- `[PASS]` Add visual quality settings

## PHASE 3 - CHARACTER AND COMBAT

- `[PASS]` Permanent vocation selection
- `[PASS]` Character progression
- `[-]` Character customization - outfits, wings, auras, titles, weapons; armour pieces do not change the model yet
- `[PASS]` Movement improvements
- `[PASS]` Manual spell aiming
- `[PASS]` Dodge system
- `[PASS]` Skill loadouts
- `[PASS]` Ultimate abilities
- `[PASS]` Passive abilities
- `[PASS]` Status effects
- `[PASS]` Character mastery
- `[-]` Combat balancing - first numbers, checked with bots only

## PHASE 4 - WORLD AND STORY

- `[PASS]` Main storyline
- `[PASS]` World map
- `[PASS]` Campaign chapters
- `[PASS]` Mission progression
- `[PASS]` Mission objectives
- `[PASS]` Boss encounters
- `[PASS]` Seasonal invasion
- `[PASS]` Final world boss
- `[PASS]` Seasonal endings
- `[PASS]` Permanent achievements

## PHASE 5 - MONSTERS

- `[PASS]` Monster AI
- `[PASS]` Monster abilities
- `[PASS]` Elite monsters
- `[PASS]` Boss phases
- `[PASS]` Boss attack warnings
- `[PASS]` Boss special mechanics
- `[PASS]` Difficulty scaling
- `[PASS]` Boss Hunt progression

## PHASE 6 - UI AND UX

- `[PASS]` Main menu redesign
- `[PASS]` Character creation
- `[PASS]` Hero screen
- `[PASS]` Equipment screen
- `[PASS]` Skills screen
- `[PASS]` World map screen
- `[PASS]` Combat HUD
- `[PASS]` PvP matchmaking
- `[PASS]` Rankings screen
- `[PASS]` Shop screen
- `[PASS]` Settings screen
- `[PASS]` Results screens
- `[PASS]` Season screen
- `[PASS]` Reward animations

## PHASE 7 - ONLINE SERVICES

- `[PASS]` PostgreSQL database
- `[PASS]` Account registration
- `[!]` Google authentication - written; needs OAuth client ids
- `[PASS]` Guest accounts
- `[PASS]` Account linking
- `[PASS]` Cloud saves
- `[PASS]` Multiplayer server
- `[PASS]` Online matchmaking
- `[PASS]` Server-authoritative combat
- `[PASS]` Reconnection
- `[PASS]` Leaderboards
- `[PASS]` Seasonal reset
- `[PASS]` Purchase verification
- `[PASS]` Administrative dashboard

## PHASE 8 - ECONOMY

- `[PASS]` Gold economy
- `[PASS]` Premium currency
- `[PASS]` Equipment progression
- `[PASS]` Cosmetic assets
- `[PASS]` Real-money shop
- `[!]` Google Play Billing - written; needs Play Console products and a service account
- `[PASS]` Purchase history
- `[PASS]` Refund handling
- `[PASS]` Season pass
- `[PASS]` Daily rewards

## PHASE 9 - DELIVERY

- `[PASS]` Database migration files
- `[!]` Backend deployment - files are ready; needs a domain and access to the server image
- `[PASS]` GitHub Actions workflows
- `[PASS]` Automated gameplay tests
- `[PASS]` Backend tests
- `[PASS]` Android compilation
- `[PASS]` APK generation
- `[PASS]` Screenshot generation
- `[-]` GitHub Actions monitoring
- `[-]` Final implementation report

## PHASE 10 - GUNS AND BATTLES

- `[CI]` Eleven guns, two slots, ammo, reload, manual and automatic aim
- `[CI]` Rune trap from two sides
- `[CI]` Team maps with walls, low cover, water, tall grass, health
- `[CI]` Modes: 1v1, 3v3, 5v5, 10v10, Showdown, Boss Raid
- `[CI]` Team bots, always marked as bots
- `[CI]` Bot league per mode, separate from the online rating
- `[CI]` Wi-Fi rooms for up to 20 phones
- `[CI]` Online battles, one ladder per mode, private rooms, reconnection
- `[CI]` Arsenal: buying, forging, gun skins
- `[CI]` Missions rebalanced for guns
- `[CI]` Battle HUD, small map, scoreboard, results
- `[-]` Balancing - tuned with bots only
- `[ ]` Test on real phones: touch feel, frame rate in 10v10, heat

## Not started

See ROADMAP.md: mounts, breakable scenery, Play Games, invitations by link, watching duels, other players' profiles, walking city characters, shops that improve with saved lands.
