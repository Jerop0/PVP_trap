# Rune Trap handoff, 24 December 2026

## Status

**This session changed no game code and pushed nothing.** It read the project and set up tools. None of the spec was implemented here.

**Start from the latest `main`, commit `f61d47b`.** It was pushed at 15:04 on 24 December (GMT+2), while this session was reading the older `2073fdf`. Its GitHub build was still running when this file was written.

## Instructions from the owner

- `Rune-Trap-Claude-Code.md` is the master spec. Implement every phase. That file is not in the repository, so attach it again.
- Do not ask questions. Make the decisions and keep going.
- Do not push along the way. Finish everything first, then push the work branch once and get **one valid APK** from GitHub.
- Work branch: `claude/zen-noether-hcqlp5`. It does not exist on GitHub yet. The repository is public.

## Already in main (`f61d47b`)

- One permanent vocation: chooser with confirm and cancel, saved as `rt.hero` with -1 for "not chosen". The shop only sells to the chosen hero.
- 24 named missions with story lines, prerequisites and three stars each, saved as `rt.star.N`. Old mission progress is carried over.
- New lobby panel, campaign list, bevelled buttons, fog and a blue rim light. Touch input resets when the app is paused.

Still missing from those parts, judging by the code:
- All 24 missions are ordinary one-on-one fights with the same three goals: win, win within 45 seconds, finish with half health. There are no waves, wards, traps or changed scenery.
- The campaign screen is a list, not an illustrated map. Missions are saved by number, not by a stable ID.
- Old saves are not backed up first. A finished old chapter gives 4 stars for 3 wins; the spec asks for one star per original win.
- The chooser has no practice cast or spell demonstration.

## Done this session

1. Read all of the source at `2073fdf`, then the changes in `f61d47b`.
2. Checked the GitHub builds. The one for `2073fdf` succeeded on 23 December (artifact `RuneTrap-Android`, 24.5 MB), so the Unity secrets work.
3. Listed the meshes, bones and animation clips in every FBX model.
4. Set up tools in the cloud container. They do not move to the VPS, see "Tools to install again".

## Findings

**Bugs still in `main`, fix first**
- `Duel.cs:182`: Charge always uses the power of ability slot 0. Gravelord's Charge hits with Slam's 24 instead of its own 12, Rot King's with 15 instead of 10, and Grave Stalker's and Frost Stalker's with 10 instead of 9.
- `Duel.cs:385`: shield strength is always read from slot 2. It works today only because every shield happens to sit there.
- `Controls.cs:37-40`: spells fire on touch down, so aiming is not possible yet.

**Project facts**
- Unity 6000.3.8f1. The screens use IMGUI. There is no particle, uGUI or TextMeshPro package.
- There is no scene in the repository. `ProjectSetup.cs` creates `Main.unity` and the materials during the build.
- No `.meta` files are in git, so asset GUIDs are different on every machine.
- Network version is 1, with three cooldowns. The guest's view is flipped in `Codec`.
- The workflow starts on a push to `main` or by hand. For the final APK, start it by hand on the work branch. Starting it from a session has not been tried.
- This editor bundles Unity IAP `com.unity.purchasing` 4.14.2. Check Google's current Billing Library requirement before choosing a version.

**Models**
- Heroes and skeletons share one 41-bone rig. Clips: Idle, Running_A, Blocking, Cheer, Death_A, Dodge_Forward, Hit_A, Spellcast_Raise, Spellcast_Shoot, 1H_Melee_Attack_Slice_Horizontal, 2H_Melee_Attack_Spin, 2H_Ranged_Shoot. Skeletons also have Unarmed_Melee_Attack_Punch_A.
- `Hit_A` exists but the game never plays it. There is no strafe clip.
- The Hunter has crossbows but no bow. The skeletons have no weapons. Both must be made for the spec.
- Gear already in the files but not used by the shop: Badge_Shield, Round_Shield, 1H_Sword_Offhand, Knife, Throwable, Spellbook, Mug, 1H_Axe_Offhand.

## Approach chosen, not started

- Keep IMGUI, with one shared set of styled widgets for drawing and touch. Make particles from pooled meshes, so no new Unity module is needed.
- Keep the rules in `Assets/Scripts/Core` free of Unity. Build the ranking and shop server with ASP.NET Core and PostgreSQL on the same Core code.
- Make original art with Blender scripts and SVG icons, and keep the sources in the project.
- Check without Unity: rule tests in .NET, a compile against the real Unity 6000.3.8f1 libraries, and a small preview renderer for screen layout. Label those previews as not real Unity.
- Follow the order in section 12 of the spec. Finish the vocation and campaign parts listed above, then build the first full fight.

## Tools to install again

These worked in the container on Ubuntu 24.04. PostgreSQL 16 was already there.

```bash
sudo apt-get update && sudo apt-get install -y dotnet-sdk-8.0 postgresql-16 libegl1 libgles2 libgl1 libgl1-mesa-dri libosmesa6 libxi6 libxxf86vm1 libxfixes3 libxrender1 libxkbcommon0 libsm6
```

```bash
uv venv --python 3.13 blender && VIRTUAL_ENV=$PWD/blender uv pip install bpy==5.2.6 numpy pillow
```

- Unity libraries for the compile check: public Docker image `unityci/editor:ubuntu-6000.3.8f1-base-3.2.2`, a 5 GB download. Copy `Managed`, `NetStandard`, `UnityReferenceAssemblies` and `Resources/PackageManager` from `/opt/unity/Editor/Data`.
- The real APK still has to be built on GitHub, because the Unity licence is stored there as a secret.
- The VPS needs GitHub access that can push to this repository.
- The cloud container could not reach `download.unity3d.com`, `packages.unity.com`, `docs.unity3d.com`, `download.blender.org` or `dl.google.com`. The VPS probably can.

## Next steps

1. Clone the repository, then create the work branch from the latest `main`:

```bash
git clone https://github.com/Jerop0/PVP_trap.git && cd PVP_trap && git checkout -b claude/zen-noether-hcqlp5
```

2. Install the tools above.
3. Implement the rest of the spec in the order of section 12, testing each phase locally. Fetch `main` before the final push, in case it moved again.
4. Push once, start **Build Android** on the work branch, fix any build error and deliver the APK.
