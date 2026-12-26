# Rune Trap

A third-person online shooter for Android: real soldiers, 29 weapons, matches from 1v1 to 10v10, rankings of the day, the week and the month.
"Rune Trap" is a working title. Check that a name is free before you publish.

- **What works and what does not yet:** [PROJECT_STATUS.md](PROJECT_STATUS.md) and [TASKS.md](TASKS.md)
- **Running the online server:** [deploy/README.md](deploy/README.md) (one command)
- **Google sign-in and purchases:** [docs/GOOGLE_SETUP.md](docs/GOOGLE_SETUP.md)

## Playing

| Mode | Players | Goal |
|---|---|---|
| Duel | 1v1 | Win five rounds |
| Control | 3v3 | Hold the place in the middle |
| Team Deathmatch | 5v5 | 40 kills |
| Domination | 10v10 | Hold more of the three places |
| Free for All | 8 alone | 20 kills |
| Bomb | 5v5 | Plant or defuse, one life per round |

- **Only real players.** There are no bots. A match starts with fewer people when the search takes long, and somebody who comes later takes a free place.
- **Private rooms** with a code for friends. They count for no ranking.
- **Training** works without a server: targets that show the damage, three drills with records, all skills and boosts.
- **Hits are exact.** A bullet hits what is under the crosshair, and only the drawn body counts: head, body, arms, legs. The server decides, looking back to the moment the player saw.
- **Rankings:** every match gives points for today, this week and this month, for all modes together and for each mode. The best players get gold and runes. A season of 28 days has its own rating per mode.
- **Events:** every day of the week doubles the points of one mode, the weekend doubles all.
- **Eleven soldiers**, each with one skill. Weapons and soldiers cost gold that is earned by playing. Paid things (runes) are looks only.

| | Phone | Computer | Controller |
|---|---|---|---|
| Walk, look | left thumb, right thumb | WASD or arrows, mouse | sticks |
| Shoot, aim | red button (dragging it also turns the view), scope button | mouse buttons | triggers |
| Jump, kneel, lie down | buttons | space, C, X | A, B |
| Reload, weapon | button, tap the weapon | R, 1 2 3 or wheel | X, Y |
| Grenade, knife, skill, medkit | buttons | G, V, F, H | -, right stick, LB, - |
| Sprint | push the stick all the way up | shift | left stick |
| Plant or defuse | button | hold E | hold X |

Twelve crosshairs, button size, left-handed layout and shooting by itself are in the settings.

## Where to change things

| What | File |
|---|---|
| Weapons, soldiers, skills | `Assets/Scripts/Core/Weapons.cs` |
| Modes, team sizes, goals | `Assets/Scripts/Core/Match.cs` |
| Maps | `Assets/Scripts/Core/Maps.cs` |
| Outfits, weapon skins, dances, titles | `Assets/Scripts/Core/Items.cs` |
| Ranking points, rewards, events, season | `Assets/Scripts/Core/Season.cs` |
| Tasks and what a match pays | `Assets/Scripts/Core/Profile.cs` |
| Training | `Assets/Scripts/Core/Training.cs` |

`Assets/Scripts/Core` does not use Unity. The phone, the tests and the server compile the same files, so a change counts everywhere.
Raise `NetConfig.Version` in `Net.cs` when you change rules, so old and new apps do not meet in a match.

## How it is built

- `Assets/Scripts/Game`: what you see and touch. Sounds and effects are made by code.
- `Assets/Resources`: soldiers, weapons, surfaces, icons, pictures. `tools/assets` holds the scripts that made them, `CREDITS.md` the sources.
- `server/Api`: the online server (ASP.NET Core, PostgreSQL), with a dashboard at `/admin`.
- `.github/workflows/build.yml`: builds the app, then opens every screen in the real game, takes and checks pictures, and plays an online duel against the real server.
- `.github/workflows/backend.yml`: tests the rules and the server, checks the migrations, builds the server image.

## Option A: Unity on your computer

1. Install Unity Hub and sign in with a free Personal licence.
2. Unzip this project. In Unity Hub choose **Add > Add project from disk** and pick the folder.
3. Let Unity Hub install version **6000.3.8f1** with **Android Build Support** (tick its SDK, NDK and OpenJDK boxes).
4. Open the project, wait for the import, open `Assets/Main` and press **Play**.
5. For a phone build, use the menu **Rune Trap > Build Android APK**. Switch the platform to Android first in **File > Build Profiles**.

## Option B: build on GitHub

You need a computer once, to create the free Unity licence file. After that you can edit and build from any browser.

1. Install Unity Hub and sign in. You do not need to install the Unity editor.
2. Go to **Preferences > Licenses > Add > Get a free personal license**. Click Add even if a licence is already shown.
3. Find the file `Unity_lic.ulf` (the folder may be hidden):
   - Windows: `C:\ProgramData\Unity\Unity_lic.ulf`
   - Mac: `/Library/Application Support/Unity/Unity_lic.ulf`
   - Linux: `~/.local/share/unity3d/Unity/Unity_lic.ulf`
4. Create a GitHub repository with a `main` branch.
5. In **Settings > Secrets and variables > Actions**, add three secrets:
   - `UNITY_LICENSE`: everything inside the `.ulf` file
   - `UNITY_EMAIL`: your Unity email
   - `UNITY_PASSWORD`: your Unity password
6. Sign out of Unity Hub, so the licence is free for GitHub to use.
7. Upload everything **inside** this folder, so `Assets` is at the top of the repository. Include the hidden `.github` folder (on a Mac, press Cmd+Shift+. to see it).
8. Open the **Actions** tab, **Build Android > Run workflow**. When it is green, download **RuneTrap-Android**, unzip it and install the APK on your phone.

Set the repository variable `RUNETRAP_API_URL` to the address of your server, and the app connects by itself. Without it, players can type the address under **Settings > Account > Server**.

Never put the licence file, passwords or a keystore in the repository itself. Use secrets only.

## Before Google Play

1. In `Assets/Editor/ProjectSetup.cs`, change `com.mystudio.runetrap` and `My Studio` to your own. The app id can never change after the first upload.
2. Create a keystore (your signing key) and back it up:
   `keytool -genkeypair -v -keystore upload.keystore -alias upload -keyalg RSA -keysize 2048 -validity 10000`
3. Add these secrets: `ANDROID_KEYSTORE_BASE64` (the keystore file as base64 text), `ANDROID_KEYSTORE_PASS`, `ANDROID_KEYALIAS_NAME`, `ANDROID_KEYALIAS_PASS`.
4. In **Actions > Build Android > Run workflow**, choose **aab**. Upload that file in Play Console.
5. You also need an app icon, screenshots, an age rating for shooting at people, and a privacy policy page. The app stores a random account number, the player name, progress and results. It has no ads.
