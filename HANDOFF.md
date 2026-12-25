# Handoff

For the next person or session. The state of the work is in `PROJECT_STATUS.md`, the list in `TASKS.md`.

**Wishes of the owner**
- A gun game with skills: 1v1, 3v3, 5v5, 10v10, with rankings.
- Make decisions without asking. Do not publish or deploy anything unless asked.

**Where the new parts are**
- Rules: `Core/Guns.cs`, `Core/DuelGuns.cs` (shooting, rune trap, prediction), `Core/Maps.cs`, `Core/Battle.cs` (modes), `Core/Bot.cs` (`Gunner`, `Soldier`), `Core/BattleNet.cs` (messages, Wi-Fi rooms).
- Phone: `Game/GameMain.cs` (one path for all fights), `Game/FighterView.cs` (guns in both hands), `Game/MapView.cs`, `Game/MatchHud.cs`, `Game/ScreensPlay.cs`.
- Server: `server/Api/Play.cs` (search, rooms), `server/Api/MatchBook.cs` (results, ratings), `Migrations/002_battles.sql`.

**Tests**
```
dotnet test server/Tests --filter "FullyQualifiedName!~ApiTests"
RUNETRAP_DATABASE="Host=localhost;Username=postgres;Password=...;Database=runetrap" dotnet test server/Tests --filter "FullyQualifiedName~ApiTests"
```

**Rules that must stay**
- Saved numbers and network numbers: only add at the end (guns, effects, stats, achievements, modes, looks).
- Raise `NetConfig.Version` when rules or messages change.
- Never change a migration that was already used. Add a new one.
- Bots are always shown as bots. Paid items are looks only.
