# Project status

Version 0.3 (guns and battles), 25 December 2026.

**Checked**
- 94 rule tests and 18 server tests pass, among them whole battles in every mode, an online 5v5 with four players and six bots, and the upgrade of a database with old matches.
- The Unity code compiles against the real Unity 6000.3.8f1 libraries.
- The real client code played against the real server: guest account, search, battle, result, ranking, season trial. The same for a Wi-Fi room.
- All screens and battle modes were looked at in a small stand-in renderer, in English, German and Spanish, on 16:9, 20:9 and 4:3. That is not Unity: the real pictures come from the GitHub build.

**Not checked**
- Nobody has played this version on a phone yet: touch feel, frame rate in 10v10 and heat are open.
- Balance was tuned with bots only.
- The server is not running anywhere. Until `RUNETRAP_API_URL` is set, the app offers bots, Wi-Fi rooms and missions.
- Google sign-in and purchases need values from the Google consoles.

The last finished build of version 0.2 on `main` was green (app, screens, rules, server).
