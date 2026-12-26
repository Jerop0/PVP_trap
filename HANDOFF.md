# Handoff

For the next person or session. The state of the work is in `PROJECT_STATUS.md`, the list in `TASKS.md`.

**Wishes of the owner**
- A realistic third-person shooter in the style of CrossFire, Counter-Strike and PUBG: soldiers, outfits, guns, knives, skins.
- Simple. Jumping, kneeling, lying down, free look with the gun in all directions, good buttons and icons.
- Bullets hit the body itself, exactly under the crosshair, with an effect on that spot. No circles.
- Only online modes and training. No bots, no Wi-Fi rooms.
- Rankings per day, week and month, and events. Levels and skills in depth come later.
- Make decisions without asking. Publish or deploy only when asked.

**Where things are**
- Rules (`Assets/Scripts/Core`): `World` (boxes, rays), `Body` and `BodyTable` (the shape that can be hit), `Fight` (walking, shooting, grenades, skills), `Match` (modes), `MatchNet` (server and phone sides of a match), `Season` (rankings, events), `Profile`.
- Phone (`Assets/Scripts/Game`): `GameMain` (loop), `FightView` (turns rules into pictures and sound), `SoldierView` (animation, arms on the gun, falling), `CameraRig`, `Controls`, `Hud`, `Screens*`.
- Server (`server/Api`): `Play` (search, matches), `MatchBook` (results), `Seasons` (rankings, rewards), `Admin`.

**Things that belong together**
- `BodyTable.cs` is measured from the drawn soldier. After a change in `SoldierView` or the movements run **Rune Trap > Measure the soldier** while the game plays in the editor. A picture test compares both.
- The camera and the bullets start at the same point, `Fight.Shoulder`. That is why the crosshair is exact.
- `ModelFile.cs` reads what `tools/assets/*.py` write.

**Tests**
```
dotnet test server/Tests --filter "FullyQualifiedName!~ApiTests"
RUNETRAP_DATABASE="Host=localhost;Username=postgres;Password=...;Database=runetrap" dotnet test server/Tests --filter "FullyQualifiedName~ApiTests"
```
`server/Tests/Players.cs` has players that walk, aim and shoot. They exist only for the tests.

**Rules that must stay**
- Saved numbers and network numbers: only add at the end (weapons, soldiers, stats, looks, modes, tasks).
- Raise `NetConfig.Version` when rules or messages change.
- Never change a migration that was already used. Add a new one.
- Paid items are looks only. No invented players in the app.
