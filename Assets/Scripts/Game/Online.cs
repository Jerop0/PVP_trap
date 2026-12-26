using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using RuneTrap.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace RuneTrap
{
    // Everything that talks to the server. The address comes from Resources/Config/online.txt or, if that is missing, from the settings. Without it only training works.
    public class Online : MonoBehaviour
    {
        public string Url { get; private set; }
        public string GoogleClient { get; private set; }
        public bool Configured { get { return Url != ""; } }
        public bool SignedIn { get { return token != "" && !Account.Empty; } }
        public Js Account { get; private set; }         // /v1/me
        public Js SeasonInfo { get; private set; }      // /v1/season
        public Js Shop { get; private set; }            // /v1/shop
        public Js Today { get; private set; }           // the ranking of today, all modes
        public readonly Dictionary<string, Js> Tables = new Dictionary<string, Js>();       // rankings that were loaded, by "day.team"
        public string Announcement = "", Problem = "";
        public bool Busy { get; private set; }
        public event Action Changed = delegate { };
        public Profile Profile;
        public Action SaveLocal = delegate { };
        string token = "";
        long revision;
        bool saveWaiting, saving;
        float nextSave;

        void Awake()
        {
            Account = SeasonInfo = Shop = Today = Js.Read("null");
            var file = Resources.Load<TextAsset>("Config/online");
            string[] lines = file == null ? new string[0] : file.text.Split('\n');
            Url = lines.Length > 0 ? lines[0].Trim().TrimEnd('/') : "";
            GoogleClient = lines.Length > 1 ? lines[1].Trim() : "";
            if (Url == "") Url = PlayerPrefs.GetString("net.url", "");
            if (!Safe(Url)) Url = "";
            token = PlayerPrefs.GetString("net.token", "");
            revision = long.Parse(PlayerPrefs.GetString("net.rev", "0"));
        }

        // Passwords and progress never travel over an open connection.
        static bool Safe(string url) { return url.StartsWith("https://") || url.StartsWith("http://localhost") || url.StartsWith("http://127.0.0.1"); }

        // Another server, typed in the settings. Returns what is wrong with the address, or nothing.
        public string Use(string url)
        {
            url = url.Trim().TrimEnd('/');
            if (url != "" && !url.Contains("://")) url = "https://" + url;
            if (url != "" && !Safe(url)) return "The address must start with https://";
            if (url != Url) { Forget(true); Url = url; PlayerPrefs.SetString("net.url", url); PlayerPrefs.Save(); }
            Busy = false; Problem = "";
            Connect();
            return "";
        }

        // ---------------- requests ----------------

        public void Get(string path, Action<Js> done, Action<string> failed = null) { StartCoroutine(Call("GET", path, null, done, failed)); }
        public void Post(string path, string json, Action<Js> done, Action<string> failed = null) { StartCoroutine(Call("POST", path, json, done, failed)); }
        void Send(string method, string path, string json, Action<Js> done, Action<string> failed) { StartCoroutine(Call(method, path, json, done, failed)); }

        IEnumerator Call(string method, string path, string json, Action<Js> done, Action<string> failed)
        {
            using (var r = new UnityWebRequest(Url + path, method))
            {
                r.downloadHandler = new DownloadHandlerBuffer();
                if (json != null) { r.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)); r.SetRequestHeader("Content-Type", "application/json"); }
                if (token != "") r.SetRequestHeader("Authorization", "Bearer " + token);
                r.timeout = 15;
                yield return r.SendWebRequest();
                Js answer = Js.Read(r.downloadHandler.text);
                if (r.result == UnityWebRequest.Result.Success) { if (done != null) done(answer); yield break; }
                string code = answer["error"].Str;
                if (r.responseCode == 401 && code == "signed_out") { token = ""; PlayerPrefs.DeleteKey("net.token"); Account = Js.Read("null"); Changed(); }
                string text = answer["message"].Str;
                if (failed != null) failed(code != "" ? code + "|" + text : "offline|The server cannot be reached.");
            }
        }

        public static string Words(string error) { int i = error.IndexOf('|'); return i < 0 ? error : error.Substring(i + 1); }
        static string Code(string error) { int i = error.IndexOf('|'); return i < 0 ? error : error.Substring(0, i); }

        // ---------------- signing in ----------------

        // The guest account is made quietly on the first start and found again with the secret kept on this phone.
        public void Connect()
        {
            if (!Configured || Busy) return;
            Busy = true;
            Problem = "";
            Get("/v1/config", c =>
            {
                Announcement = c["announcement"].Str;
                if (c["rules"].Int != NetConfig.Version) { Fail("old|Please update the game to play online."); return; }
                var balance = new Dictionary<string, float>();
                foreach (KeyValuePair<string, Js> p in c["balance"].Map) balance[p.Key] = (float)p.Value.Num;
                Balance.Apply(balance);
                if (token != "") Welcome(); else Guest();
            }, Fail);
        }

        void Fail(string error) { Busy = false; Problem = Words(error); Changed(); }

        void Guest()
        {
            string id = PlayerPrefs.GetString("net.guest", ""), secret = PlayerPrefs.GetString("net.secret", "");
            Post("/v1/auth/guest", Js.Write("id", id, "secret", secret), j =>
            {
                PlayerPrefs.SetString("net.guest", j["guestId"].Str);
                PlayerPrefs.SetString("net.secret", j["guestSecret"].Str);
                Accept(j);
            }, Fail);
        }

        void Accept(Js session)
        {
            token = session["token"].Str;
            PlayerPrefs.SetString("net.token", token);
            PlayerPrefs.Save();
            Welcome();
        }

        public void Login(string user, string password, bool create, Action<string> answer) { Enter(create ? "/v1/auth/register" : "/v1/auth/login", Js.Write("user", user, "password", password), answer); }
        public void GoogleLogin(Action<string> answer) { GoogleSignIn.Ask(GoogleClient, t => Enter("/v1/auth/google", Js.Write("idToken", t), answer), e => answer(e)); }

        void Enter(string path, string body, Action<string> answer)
        {
            Post(path, body, j => { revision = 0; Accept(j); answer(""); }, e => answer(Words(e)));
        }

        public void Link(string user, string password, Action<string> answer) { Post("/v1/link/password", Js.Write("user", user, "password", password), j => { Refresh(); answer(""); }, e => answer(Words(e))); }
        public void LinkGoogle(Action<string> answer) { GoogleSignIn.Ask(GoogleClient, t => Post("/v1/link/google", Js.Write("idToken", t), j => { Refresh(); answer(""); }, e => answer(Words(e))), e => answer(e)); }

        public void Logout() { Post("/v1/logout", "{}", null); Forget(false); }
        public void DeleteAccount(Action<string> answer) { Send("DELETE", "/v1/account", null, j => { Forget(true); answer(""); }, e => answer(Words(e))); }

        void Forget(bool guestToo)
        {
            token = "";
            revision = 0;
            foreach (string k in new[] { "net.token", "net.rev" }) PlayerPrefs.DeleteKey(k);
            if (guestToo) { PlayerPrefs.DeleteKey("net.guest"); PlayerPrefs.DeleteKey("net.secret"); }
            PlayerPrefs.Save();
            Account = SeasonInfo = Shop = Today = Js.Read("null"); Tables.Clear();
            Changed();
        }

        // ---------------- after signing in ----------------

        void Welcome()
        {
            Get("/v1/me", me =>
            {
                Busy = false;
                Account = me;
                Changed();
                if (!me["player"].Empty) Meet(); else if (Profile.Started) MakePlayer();       // otherwise the player chooses a name first
                Refresh();
            }, e => { if (Code(e) == "signed_out") { Busy = false; Guest(); } else Fail(e); });
        }

        // The name other players see. A name that is taken gets a number.
        public void MakePlayer()
        {
            if (!SignedIn) return;
            string name = PlayerPrefs.GetString("name", "Soldier");
            Post("/v1/player", Js.Write("name", name), h => { revision = 0; Refresh(); SaveSoon(); }, e =>
            {
                if (Code(e) == "name_taken" && name.Length < 13) { PlayerPrefs.SetString("name", name + UnityEngine.Random.Range(100, 999)); MakePlayer(); }
                else { Problem = Words(e); Changed(); }
            });
        }

        public bool NeedsName { get { return SignedIn && Account["player"].Empty; } }
        public void Rename(string name, Action<string> answer)
        {
            if (!SignedIn) { PlayerPrefs.SetString("name", name); answer(""); return; }
            Post("/v1/player", Js.Write("name", name), h => { bool fresh = NeedsName; PlayerPrefs.SetString("name", name); if (fresh) revision = 0; Refresh(); if (fresh) SaveSoon(); answer(""); }, e => answer(Words(e)));
        }

        // The account already has a save. A fresh phone takes it; an older one never replaces newer play.
        void Meet()
        {
            Get("/v1/save", s =>
            {
                long cloud = (long)s["revision"].Num; bool fresh = !Profile.Started;
                if (!fresh && cloud == revision) { SaveSoon(); return; }
                if (cloud == 0) { revision = 0; SaveSoon(); return; }
                if (!fresh && s["data"]["ps.0"].Int < Profile.Stats[0]) { revision = cloud; SaveSoon(); return; }     // this phone has more
                TakeCloud(s);
            }, null);
        }

        void TakeCloud(Js s)
        {
            Js data = s["data"];
            Profile.Load((k, d) => data[k].Empty ? d : data[k].Int);
            if (!Account["player"].Empty) PlayerPrefs.SetString("name", Account["player"]["name"].Str);
            revision = (long)s["revision"].Num;
            PlayerPrefs.SetString("net.rev", revision.ToString());
            SaveLocal();
            Changed();
        }

        public void SaveSoon() { saveWaiting = true; if (nextSave < UnityEngine.Time.unscaledTime + 3) nextSave = UnityEngine.Time.unscaledTime + 3; }

        void Update()
        {
            if (again > 0 && UnityEngine.Time.unscaledTime > again) Refresh();
            if (!saveWaiting || saving || !SignedIn || Account["player"].Empty || UnityEngine.Time.unscaledTime < nextSave) return;
            saveWaiting = false;
            saving = true;
            var data = new Dictionary<string, int>();
            Profile.Save((k, v) => data[k] = v);
            Send("PUT", "/v1/save", Js.Write("revision", revision, "data", data), j =>
            {
                saving = false;
                revision = (long)j["revision"].Num;
                PlayerPrefs.SetString("net.rev", revision.ToString());
                nextSave = UnityEngine.Time.unscaledTime + 20;
            }, e => { saving = false; nextSave = UnityEngine.Time.unscaledTime + 60; if (Code(e) == "save_conflict") Meet(); else saveWaiting = Code(e) == "offline"; });
        }

        // Loads season, shop and waiting rewards.
        float again;
        public void RefreshSoon(float seconds) { again = UnityEngine.Time.unscaledTime + seconds; }
        public void Refresh()
        {
            again = 0; if (token == "") return;
            Get("/v1/me", me => { Account = me; Changed(); });
            Get("/v1/season", s => { SeasonInfo = s; Changed(); });
            Get("/v1/shop", s =>
            {
                Shop = s;
                foreach (Js id in s["owned"].List) Profile.Owned.Add(id.Int);
                Changed();
            });
            Get("/v1/rewards", Collect);
            Table("day", "all");
        }

        // period: day, week, month or season
        public void Table(string period, string mode)
        {
            Get("/v1/rankings/" + period + "/" + mode, t => { Tables[period + "." + mode] = t; if (period == "day" && mode == "all") Today = t; Changed(); });
        }

        // Rewards wait on the server until this phone has saved them.
        public Action<string> Rewarded = delegate { };
        void Collect(Js list)
        {
            var ids = new List<long>(); var text = new StringBuilder(); string done = PlayerPrefs.GetString("net.paid", "");
            foreach (Js r in list.List)
            {
                long id = (long)r["id"].Num; ids.Add(id);
                if (done.Contains("," + id + ",")) continue;       // saved before, but the server did not hear it
                foreach (Js x in r["rewards"].List)
                {
                    string kind = x["kind"].Str; int n = x["amount"].Int; string what;
                    if (kind == "Gold") { Profile.Gold += n; what = n + " " + RuneTrap.Words.T("gold"); }
                    else if (kind == "Runes") what = n + " " + RuneTrap.Words.T("runes");       // already in the account
                    else if (kind == "Xp") { Profile.XpBoost += n; what = n + "x " + RuneTrap.Words.T("double XP"); }
                    else if (kind == "Coins") { Profile.GoldBoost += n; what = n + "x " + RuneTrap.Words.T("double gold"); }
                    else if (kind == "Cosmetic" && Cosmetics.Get(n) != null) { Profile.Owned.Add(n); what = RuneTrap.Words.T(Cosmetics.Get(n).Name); }
                    else continue;
                    text.Append(text.Length > 0 ? ", " : "").Append(what);
                }
                done += (done == "" ? "," : "") + id + ",";
            }
            if (ids.Count == 0) return;
            PlayerPrefs.SetString("net.paid", done.Length > 2000 ? "," + done.Substring(done.Length - 1500).TrimStart(',') : done);
            SaveLocal();
            Post("/v1/rewards/confirm", Js.Write("ids", ids), null);
            if (text.Length > 0) Rewarded(text.ToString());
            Changed();
        }

        // ---------------- fights ----------------

        public WsLink Play(string mode, string argument)
        {
            string ws = Url.StartsWith("https") ? "wss" + Url.Substring(5) : "ws" + Url.Substring(4);
            return new WsLink(ws + "/v1/play?mode=" + mode + "&arg=" + UnityWebRequest.EscapeURL(argument), token);
        }

        public bool Billing { get { return SignedIn && Shop["billing"].Bool; } }
    }

    // A match on the server: the search, the private room, the fight, and coming back by itself after a lost connection.
    public class ServerMatch
    {
        public enum Stage { Connecting, Queue, Room, Fight, Done, Failed }
        public Stage State = Stage.Connecting;
        public readonly string Mode;            // the key of a mode, host or join
        public Guest Guest;
        public Js Search = Js.Read("null"), Lobby = Js.Read("null"), Result = Js.Read("null");
        public string Error = "";
        public int Ping = -1;
        public bool NewFight, Fresh;            // Fresh: the search or the room changed, draw it again
        public float Offline, Waited;           // seconds without connection during a fight, seconds of searching
        readonly Online online; readonly string argument; readonly PlayerInfo mine;
        WsLink link; bool sentInfo, closed; float ping, quiet, pause;

        public ServerMatch(Online online, string mode, string argument, PlayerInfo mine)
        {
            this.online = online; Mode = mode; this.argument = argument; this.mine = mine;
            link = online.Play(mode, argument);
        }

        public void Poll()
        {
            if (closed) return;
            float dt = UnityEngine.Time.unscaledDeltaTime;
            Waited += dt;
            if (link.Open && !sentInfo) { sentInfo = true; link.Send(Msg.Info, mine.Write()); }
            if (link.Open && (ping -= dt) <= 0) { ping = 2; link.Send(Msg.Ping, BitConverter.GetBytes(Environment.TickCount)); }
            // A long frame, such as loading a map, is no silence as long as messages were waiting.
            byte[] m; quiet += dt;
            while (link.Read(out m))
            {
                quiet = 0;
                try { Take(m); }
                catch (Exception e) { Debug.LogWarning("Bad message from the server: " + e.Message); }
            }
            bool over = State == Stage.Fight && Guest.Info.State == MatchInfo.Stage.Over;
            if (State == Stage.Fight && !over) { if (link.Closed || quiet > 4 || Offline > 0) Again(dt); }
            else if (over) { Offline = 0; if (link.Closed || quiet > 12) { State = Stage.Failed; Error = "The connection was lost at the end. The ranking has counted the match."; } }
            else if (link.Closed && State != Stage.Done && State != Stage.Failed) { State = Stage.Failed; if (Error == "") Error = "The connection was lost. Try again."; }
        }

        // The server keeps the place for 20 seconds. Offline counts on until the first message of the fight comes in again.
        void Again(float dt)
        {
            Offline += dt; pause -= dt;
            if (Offline > 24) { State = Stage.Failed; Error = "The connection was lost for too long."; return; }
            // One try at a time: five seconds for a new connection, and a short breath after one that failed.
            if (pause > 0 || !link.Closed && quiet < (link.Open ? 4 : 5)) return;
            link.Close();
            link = online.Play(Mode, argument); sentInfo = false; quiet = 0; pause = 0.5f;
        }

        void Take(byte[] m)
        {
            var type = (Msg)m[0]; var r = new System.IO.BinaryReader(new System.IO.MemoryStream(m, 1, m.Length - 1));
            switch (type)
            {
                case Msg.Pong: Ping = Mathf.Clamp(Environment.TickCount - BitConverter.ToInt32(m, 1), 0, 9999); break;
                case Msg.Queue: State = Stage.Queue; Search = Json(m); Fresh = true; break;
                case Msg.Lobby: State = Stage.Room; Lobby = Json(m); Fresh = true; break;
                case Msg.Notice: Error = Json(m)["text"].Str; State = Stage.Failed; break;
                case Msg.Result: Result = Json(m); State = Stage.Done; break;
                case Msg.Start: Guest = new Guest(r); State = Stage.Fight; Offline = pause = 0; NewFight = true; break;
                case Msg.Roster: if (Guest != null) Guest.People(r); break;
                case Msg.Snapshot: if (Guest != null) { Offline = 0; Guest.Snapshot(r); } break;
            }
        }
        static Js Json(byte[] m) { return Js.Read(Encoding.UTF8.GetString(m, 1, m.Length - 1)); }

        public void Tick(Command c) { link.Send(Msg.Command, Guest.Tick(c)); }
        public void StartRoom() { link.Send(Msg.Accept, new byte[0]); }
        public void ChangeRoom(int mode) { link.Send(Msg.Lobby, new[] { (byte)mode }); }
        public void Surrender() { link.Send(Msg.Surrender, new byte[0]); }
        public void Close() { if (closed) return; closed = true; link.Close(); }
    }

    // "Sign in with Google" through Android's Credential Manager. See Assets/Plugins/Android/GoogleLogin.java.
    public static class GoogleSignIn
    {
        public static bool Available(string client) { return client != "" && Application.platform == RuntimePlatform.Android; }

        class Answer : AndroidJavaProxy
        {
            readonly Action<string> token, error;
            public Answer(Action<string> token, Action<string> error) : base("com.runetrap.login.GoogleLogin$Answer") { this.token = token; this.error = error; }
            public void onToken(string t) { MainThread.Run(() => token(t)); }
            public void onError(string e) { MainThread.Run(() => error(e)); }
        }

        public static void Ask(string client, Action<string> token, Action<string> error)
        {
            if (!Available(client)) { error("Google sign-in is not available here."); return; }
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var login = new AndroidJavaClass("com.runetrap.login.GoogleLogin"))
                    login.CallStatic("ask", activity, client, new Answer(token, error));
            }
            catch (AndroidJavaException e) { error("Google sign-in failed: " + e.Message); }
        }
    }

    // Lets answers from other threads continue on Unity's own thread.
    public class MainThread : MonoBehaviour
    {
        static readonly System.Collections.Concurrent.ConcurrentQueue<Action> waiting = new System.Collections.Concurrent.ConcurrentQueue<Action>();
        public static void Run(Action a) { waiting.Enqueue(a); }
        void Update() { Action a; while (waiting.TryDequeue(out a)) a(); }
    }
}
