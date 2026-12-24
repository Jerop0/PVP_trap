# Rune Trap

A 3D fantasy action game for Android: four vocations, a 30-mission story, five bosses, boss hunts and 1v1 duels.
"Rune Trap" is a working title. Check that a name is free before you publish.

- **What works and what does not yet:** [PROJECT_STATUS.md](PROJECT_STATUS.md) and [TASKS.md](TASKS.md)
- **Running the online server:** [deploy/README.md](deploy/README.md)
- **Google sign-in and purchases:** [docs/GOOGLE_SETUP.md](docs/GOOGLE_SETUP.md)

## Playing

- **World:** 30 missions in five lands, with twelve kinds of goals and three stars each. Beating a boss saves its land.
- **Arena:** ranked and casual duels (need the server), duels on the same Wi-Fi, boss hunt and training. Duels are always at level 10 without gear.
- **Hero:** six skills and an ultimate, of which you carry three plus the ultimate; one passive, talents, seven equipment slots, looks.
- **Season:** 28 days, twelve trials, a shared invasion meter and a reward track (need the server).

A hero keeps its vocation for good. The rule is checked by the game, the server and the database.
Paid items are looks only. All strength is earned by playing.

## Where to change things

| What | File |
|---|---|
| Classes, spells, talents | `Assets/Scripts/Core/ClassData.cs` |
| Monsters and boss patterns | `Assets/Scripts/Core/Monsters.cs` |
| Missions, goals, rewards | `Assets/Scripts/Core/Missions.cs` |
| Battlefields | `Assets/Scripts/Core/Arenas.cs` |
| Equipment, looks, prices | `Assets/Scripts/Core/Items.cs` |
| Season, trials, ranking formulas, pass | `Assets/Scripts/Core/Season.cs` |
| Story | `Assets/Scripts/Core/Story.cs` |

`Assets/Scripts/Core` does not use Unity. The phone, the tests and the server all compile the same files, so a change counts everywhere.
Raise `NetConfig.Version` in `Net.cs` when you change rules, so old and new apps do not meet in a duel.

## How it is built

- `Assets/Scripts/Game`: what you see and touch. Scenery, effects, icons and sounds are made by code.
- `server/Api`: the online server (ASP.NET Core, PostgreSQL), with a dashboard at `/admin`.
- `server/relay.js`: an optional small relay for casual pairing. Ranked duels never use it.
- `.github/workflows/backend.yml`: tests the rules and the server, checks the migrations, builds the server image.
- `.github/workflows/build.yml`: builds the app, then opens every screen in the real game and takes screenshots.

## Option A: Unity on your computer

1. Install Unity Hub and sign in with a free Personal licence.
2. Unzip this project. In Unity Hub choose **Add > Add project from disk** and pick the folder.
3. Let Unity Hub install version **6000.3.8f1** with **Android Build Support** (tick its SDK, NDK and OpenJDK boxes).
4. Open the project, wait for the import, open `Assets/Main` and press **Play**.
5. For a phone build, use the menu **Rune Trap > Build Android APK**. Switch the platform to Android first in **File > Build Profiles**.

Keys in the editor: WASD to walk, 1 2 3 for spells, 4 for the ultimate, space to dodge. Hold a key and move the mouse to aim.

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
8. Open the **Actions** tab. When the build is green, open it and download **RuneTrap-Android**. Unzip it and install the APK on your phone.

Never put the licence file, passwords or a keystore in the repository itself. Use secrets only.

## Before Google Play

1. In `Assets/Editor/ProjectSetup.cs`, change `com.mystudio.runetrap` and `My Studio` to your own. The app id can never change after the first upload.
2. Create a keystore (your signing key) and back it up:
   `keytool -genkeypair -v -keystore upload.keystore -alias upload -keyalg RSA -keysize 2048 -validity 10000`
3. Add these secrets: `ANDROID_KEYSTORE_BASE64` (the keystore file as base64 text), `ANDROID_KEYSTORE_PASS`, `ANDROID_KEYALIAS_NAME`, `ANDROID_KEYALIAS_PASS`.
4. In **Actions > Build Android > Run workflow**, choose **aab**. Upload that file in Play Console.
5. You also need an app icon, screenshots and a privacy policy page. With the server switched on, the app stores a random account number, hero name, progress and results. It has no ads.

## Duels on the same Wi-Fi

One player opens **Arena > Same Wi-Fi > Open a room** and reads the number out loud. The other types it.
Both phones need the same app version. Some public or guest Wi-Fi networks block phones from seeing each other.
One of the two phones runs the fight, so this mode is for fun only and never changes a rating.

## Changing the art

Models are in `Assets/Resources/Models`. Each class loads `<ClassName>.fbx` and `<ClassName>_tex.png`. Monsters use the `Skeleton_` files.
If a model is missing, the game shows a simple capsule, so it still runs. Props and scenery are in `Assets/Scripts/Game/MeshBuilder.cs`, icons and textures in `Art.cs`.

Credits are in `CREDITS.md`.
