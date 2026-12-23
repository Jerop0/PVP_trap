# Rune Trap

A small 3D arena game. Free walking, four classes, three spells each, 1v1 PvP, missions, bosses and a shop.
"Rune Trap" is a working title. Check that a name is free before you publish.

## Game modes

- **PvP 1v1**: a real opponent, on the same Wi-Fi or online. Everybody fights at level 10 without gear power.
- **Missions**: 12 missions in 4 chapters. Every third one is a boss. The first win pays full gold, a replay pays half.
- **Boss hunt**: a random boss appears. Beat it and another, stronger one respawns. You get half your health back between bosses.
- **Train with bot**: an equal duel with gear switched off. You can also train while waiting for a PvP player.
- **Hero & skills**: level, stats, skill training and what each spell does.
- **Shop**: weapons and armour give power in missions and boss hunt. Outfits only change the look.
- **Boss trophies**: the first win over each boss gives +3% damage and health in missions, for every class.

Where to change things:
- Monsters, bosses, missions and rewards: `Assets/Scripts/Core/Missions.cs`
- Shop items and prices: `Assets/Scripts/Core/Profile.cs`

Gold is only earned by playing. There are no real-money purchases in the code yet.
Gold is saved on the phone, so a cheater can change it. Before you sell anything or add rankings, keep gold and items on a server.

## The classes

| Class | Style | Spells | Usually strong against |
|---|---|---|---|
| Guardian | Tough melee | Charge, Whirl, Shield Up | Flamecaller |
| Hunter | Fast ranged | Triple Shot, Roll, Snare | Guardian |
| Flamecaller | Fragile, big damage | Fireball, Meteor, Rune Wall | Shaman, unless it is played well |
| Shaman | Heals and controls | Heal, Frost Bolt, Gust | Guardian, when played well |

- You walk freely. Your weapon attacks by itself when the enemy is in range and in sight.
- Shots fly in a straight line, so you can dodge them or hide behind pillars.
- Each class gains different health and mana per level.
- Weapon and magic skill rise by using them.

All these numbers are in `Assets/Scripts/Core/ClassData.cs`.

## Option A: Unity on your computer

1. Install Unity Hub and sign in with a free Personal licence.
2. Unzip this project. In Unity Hub choose **Add > Add project from disk** and pick the folder.
3. Let Unity Hub install version **6000.3.8f1** with **Android Build Support** (tick its SDK, NDK and OpenJDK boxes).
4. Open the project, wait for the import, open `Assets/Main` and press **Play**.
5. For a phone build, use the menu **Rune Trap > Build Android APK**. Switch the platform to Android first in **File > Build Profiles**.

Keys in the editor: WASD to walk, 1 2 3 for spells.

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
5. You also need an app icon, screenshots and a privacy policy page. This version collects no data and has no ads.

## PvP

**Same Wi-Fi (works right away):** one player taps **PVP 1v1 > Host on Wi-Fi** and reads the code out loud. The other taps **Join on Wi-Fi** and types it.
Both phones need the same app version. Some public or guest Wi-Fi networks block phones from seeing each other.

**Online (needs a small server):** any cheap VPS with Node.js works. The server only pairs players and passes messages on.
1. Copy `server/relay.js` to the VPS and start it with `node relay.js`. Use pm2 or systemd so it keeps running.
2. Open TCP port 7777 in the firewall.
3. In `Assets/Scripts/Core/Net.cs`, set `Server` to the VPS address and build again. **PLAY ONLINE** turns on by itself.

How it works: one of the two phones runs the fight and the other sends its buttons. That is quick and cheap, but a player with a hacked app could cheat.
Before you add rankings or real-money prizes of any kind, run the fight on the server instead. The rules in `Assets/Scripts/Core` do not use Unity, so they can move there.
Messages are not encrypted. They hold only moves, class and looks, no personal data.

## Changing the art

Models are in `Assets/Resources/Models`. Each class loads `<ClassName>.fbx` and `<ClassName>_tex.png`. Monsters use the `Skeleton_` files.
If a model is missing, the game shows a simple capsule, so it still runs.

Credits are in `CREDITS.md`.
