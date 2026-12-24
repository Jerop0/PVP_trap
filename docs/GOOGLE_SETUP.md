# Google sign-in and purchases

Both are finished in code and switched off until the values below exist. Nothing here belongs in the repository.

## 1. Before anything else
1. Choose the final app id in `Assets/Editor/ProjectSetup.cs` (now `com.mystudio.runetrap`). It can never change after the first upload.
2. Create the upload key (see README) and add the `ANDROID_...` secrets.
3. Upload a first `.aab` to a closed test in Play Console.

## 2. Google sign-in
1. In Google Cloud, create a project and fill in the OAuth consent screen. The app asks for no extra scopes.
2. Create an **Android** OAuth client for every certificate: app id plus SHA-1. You need the upload key (`keytool -list -v -keystore upload.keystore`) and the app signing key (Play Console > App integrity).
3. Create a **Web application** OAuth client. Its client id is the one the game and the server use.
4. GitHub > Settings > Variables: `GOOGLE_WEB_CLIENT_ID` = that id.
5. On the server, in `deploy/.env`: `GOOGLE_WEB_CLIENT_ID` = the same id.

The server checks signature, audience and expiry of the token and stores only Google's anonymous number, not the email.

## 3. Purchases
1. In Play Console, create these one-time products and set prices. The game shows Google's local prices.

   | Product id | Contents |
   |---|---|
   | `runes_100` | 100 runes |
   | `runes_550` | 550 runes |
   | `runes_1200` | 1,200 runes |
   | `runes_2600` | 2,600 runes |
   | `runes_5500` | 5,500 runes |

2. Turn on the Google Play Android Developer API in the Cloud project.
3. Create a service account and a JSON key. In Play Console > Users and permissions, invite it with *View financial data* and *Manage orders and subscriptions* for this app only.
4. On the server, save the key as `deploy/secrets/play.json` (`chmod 640`, readable by the container user), set `GOOGLE_PLAY_PACKAGE` to the app id and restart.
5. Add license testers in Play Console and try: buy, cancel, a slow test card, airplane mode after paying, restart in the middle, refund.

How a purchase works: the phone sends the purchase token to the server, the server asks Google, books the runes once, then marks the purchase as used. Every ten minutes the server finishes interrupted purchases and takes back refunded ones.

## 4. Google Play Games
Not included. Its sign-in would be a second identity next to the one above, and achievements already live in the game. See ROADMAP.md.

## Values at a glance

| Where | Name |
|---|---|
| GitHub secrets | `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`, `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASS`, `ANDROID_KEYALIAS_NAME`, `ANDROID_KEYALIAS_PASS` |
| GitHub variables | `RUNETRAP_API_URL`, `GOOGLE_WEB_CLIENT_ID` |
| Server `.env` | `VERSION`, `DB_PASSWORD`, `ADMIN_USER`, `ADMIN_PASSWORD`, `GOOGLE_WEB_CLIENT_ID`, `GOOGLE_PLAY_PACKAGE` |
| Server file | `deploy/secrets/play.json` |
