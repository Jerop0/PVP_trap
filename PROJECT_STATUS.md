# Project status

Version 0.4, the shooter, 26 December 2026. On the branch `claude/zen-noether-hcqlp5`; `main` still holds version 0.2.

**Checked**
- 78 rule tests and 17 server tests pass. Among them: every mode played to the end on each of its maps, the network with delay and lost messages, a team match over real connections with somebody who joins late, rankings and rewards that are paid exactly once, a season that ends.
- 78 of 78 shots at the picture of a running enemy hit with 80 ms delay, 77 of 78 with 150 ms.
- The points that can be hit and the drawn soldier were compared in all stances: the largest difference is 15 cm, at one elbow while walking and aiming at the floor.
- The Unity code compiles against the real Unity 6000.3.8f1 libraries, and GitHub Actions builds the APK.
- The real client code played against the real server: name, search, match, result, ranking.
- `deploy/install.sh` ran for real on a clean Docker: installation, HTTPS, two matches of the real client through it, update with backup, the restore from `deploy/README.md`, and the refusal when another website uses the ports. A real certificate for a public name could not be tried there.
- Several fingers at once (walk, look, shoot, sprint lock, left-handed) and broken connections (short, ten seconds, app in the background, too long) were tried with exact expectations.
- The server got 35,000 broken messages from 60 bad clients in 15 seconds: no error, and a normal match next to it ran on without corrections.
- A program tapped at random through all menus, training and online matches (about 13,000 taps). The one crash it found is fixed.
- Every build opens all screens and fights in real Unity, checks the pictures (nothing missing, no broken shader, light in order) and plays an online duel against the real server. The last one passed 41 of 41 tests.
- 10v10 in real Unity: 0.9 ms of game code, 120 draw calls and 84,000 triangles per frame, 48 small pieces of new memory.
- All screens were looked at in a small stand-in renderer. The colours of the pictures from real Unity are the same within a few percent; the pictures themselves are in the artifact **Game-Screenshots** of every build.

**Not checked**
- Nobody has played it on a phone yet: touch feel, frame rate in 10v10 and heat are open.
- Balance was only calculated and tried with test players.
- The server is not running anywhere. Until it does, the app offers training only.
- Google sign-in and purchases need values from the Google consoles. Buying runes is off.
