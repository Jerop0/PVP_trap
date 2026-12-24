using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using RuneTrap.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace RuneTrap
{
    // Everything that talks to the server. Without an address (Resources/Config/online.txt) the game stays a complete offline game.
    public class Online : MonoBehaviour
    {
        public string Url { get; private set; }
        public string GoogleClient { get; private set; }
        public bool Configured { get { return Url != ""; } }
        public bool SignedIn { get { return token != "" && !Account.Empty; } }
        public Js Account { get; private set; }         // /v1/me
        public Js SeasonInfo { get; private set; }      // /v1/season
        public Js Shop { get; private set; }            // /v1/shop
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
            Account = SeasonInfo = Shop = Js.Read("null");
            var file = Resources.Load<TextAsset>("Config/online");
            string[] lines = file == null ? new string[0] : file.text.Split('\n');
            Url = lines.Length > 0 ? lines[0].Trim().TrimEnd('/') : "";
            GoogleClient = lines.Length > 1 ? lines[1].Trim() : "";
            // Passwords and progress never travel over an open connection.
            if (Url != "" && !Url.StartsWith("https://") && !Url.StartsWith("http://localhost") && !Url.StartsWith("http://127.0.0.1")) Url = "";
            token = PlayerPrefs.GetString("net.token", "");
            revision = long.Parse(PlayerPrefs.GetString("net.rev", "0"));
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
            Account = SeasonInfo = Shop = Js.Read("null");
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
                if (me["hero"].Empty) MakeHero(); else Meet(me["hero"]["vocation"].Int);
                Refresh();
            }, e => { if (Code(e) == "signed_out") { Busy = false; Guest(); } else Fail(e); });
        }

        public void MakeHero()
        {
            if (Profile.Vocation < 0 || !SignedIn) return;
            string name = PlayerPrefs.GetString("name", "Hero");
            Post("/v1/hero", Js.Write("name", name, "vocation", Profile.Vocation), h => { revision = 0; Refresh(); SaveSoon(); }, e =>
            {
                // The name is taken: keep it on this phone, use a numbered one online.
                if (Code(e) == "name_taken" && name.Length < 13) { PlayerPrefs.SetString("name", name + UnityEngine.Random.Range(100, 999)); MakeHero(); }
                else { Problem = Words(e); Changed(); }
            });
        }

        // The account already has a hero. A fresh phone takes the cloud save; an older cloud save never replaces newer play without asking.
        void Meet(int vocation)
        {
            if (Profile.Vocation >= 0 && Profile.Vocation != vocation) { Problem = "This account belongs to a " + (ClassId)vocation + ". Sign in with another account to save this hero."; Changed(); return; }
            Get("/v1/save", s =>
            {
                long cloud = (long)s["revision"].Num;
                bool fresh = Profile.Vocation < 0;
                if (!fresh && cloud == revision) { SaveSoon(); return; }
                if (cloud == 0) { revision = 0; SaveSoon(); return; }
                if (!fresh && s["data"]["st.0"].Int + s["data"]["st.1"].Int < Profile.Stats[0] + Profile.Stats[1]) { revision = cloud; SaveSoon(); return; }     // this phone has more
                TakeCloud(s);
            }, null);
        }

        void TakeCloud(Js s)
        {
            Js data = s["data"];
            Profile.Load((k, d) => data[k].Empty ? d : data[k].Int);
            PlayerPrefs.SetString("name", Account["hero"]["name"].Str);
            revision = (long)s["revision"].Num;
            PlayerPrefs.SetString("net.rev", revision.ToString());
            SaveLocal();
            Changed();
        }

        public void SaveSoon() { saveWaiting = true; if (nextSave < UnityEngine.Time.unscaledTime + 3) nextSave = UnityEngine.Time.unscaledTime + 3; }

        void Update()
        {
            if (!saveWaiting || saving || !SignedIn || Profile.Vocation < 0 || UnityEngine.Time.unscaledTime < nextSave) return;
            if (Account["hero"].Empty || Account["hero"]["vocation"].Int != Profile.Vocation) { saveWaiting = false; return; }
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
            }, e => { saving = false; nextSave = UnityEngine.Time.unscaledTime + 60; if (Code(e) == "save_conflict") Meet(Profile.Vocation); else saveWaiting = Code(e) == "offline"; });
        }

        // Loads season, shop and waiting rewards.
        public void Refresh()
        {
            if (token == "") return;
            Get("/v1/me", me => { Account = me; Changed(); });
            Get("/v1/season", s => { SeasonInfo = s; Changed(); });
            Get("/v1/shop", s =>
            {
                Shop = s;
                foreach (Js id in s["owned"].List) Profile.Owned.Add(id.Int);
                Changed();
            });
            Get("/v1/rewards", Collect);
        }

        // Rewards wait on the server until this phone has saved them.
        public Action<string> Rewarded = delegate { };
        void Collect(Js list)
        {
            var ids = new List<long>();
            var text = new StringBuilder();
            string done = PlayerPrefs.GetString("net.paid", "");
            foreach (Js r in list.List)
            {
                long id = (long)r["id"].Num;
                ids.Add(id);
                if (done.Contains("," + id + ",")) continue;       // saved before, but the server did not hear it
                foreach (Js x in r["rewards"].List)
                {
                    PassKind kind;
                    if (!Enum.TryParse(x["kind"].Str, out kind)) continue;
                    int n = x["amount"].Int;
                    if (kind == PassKind.Gold) Profile.Gold += n;
                    else if (kind == PassKind.Dust) Profile.Dust += n;
                    else if (kind == PassKind.Iron) Profile.Iron += n;
                    else if (kind == PassKind.Threads) Profile.Threads += n;
                    else if (kind == PassKind.Cosmetic) Profile.Owned.Add(n);
                    text.Append(text.Length > 0 ? ", " : "").Append(new PassReward(kind, n).Text);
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

    // A fight that runs on the server. It shows snapshots, sends buttons and comes back by itself after a lost connection.
    public class ServerMatch
    {
        public enum Stage { Connecting, Queue, Found, Fight, Done, Failed }
        public Stage State = Stage.Connecting;
        public readonly string Mode;
        public Duel Duel;
        public Mission Mission;             // null for duels
        public PlayerInfo Foe;
        public Js Offer = Js.Read("null"), Result = Js.Read("null");
        public string Room = "", Error = "";
        public readonly FieldInfo Field = new FieldInfo();
        public int Ping = -1, Kills;
        public bool Accepted, Flip, Ranked, NewFight;
        public float Offline;               // seconds without connection during a fight
        readonly Online online;
        readonly string argument;
        readonly PlayerInfo mine;
        WsLink link;
        bool sentInfo, closed;
        float ping, quiet;

        public ServerMatch(Online online, string mode, string argument, PlayerInfo mine)
        {
            this.online = online; Mode = mode; this.argument = argument; this.mine = mine;
            link = online.Play(mode, argument);
        }

        public bool Reconnecting { get { return State == Stage.Fight && Offline > 0.5f; } }

        public void Poll(Action onTick)
        {
            if (closed) return;
            float dt = UnityEngine.Time.unscaledDeltaTime;
            if (link.Open && !sentInfo) { sentInfo = true; link.Send(Msg.Info, mine.Write()); }
            if (link.Open && (ping -= dt) <= 0) { ping = 2; link.Send(Msg.Ping, BitConverter.GetBytes(Environment.TickCount)); }
            byte[] m;
            while (link.Read(out m))
            {
                quiet = 0;
                try { Take(m, onTick); }
                catch (Exception e) { Debug.LogWarning("Bad message from the server: " + e.Message); }
            }
            quiet += dt;
            if (State == Stage.Fight && !Duel.Over && (link.Closed || quiet > 4)) Again(dt);
            else if (State == Stage.Fight) Offline = 0;
            else if (link.Closed && State != Stage.Done && State != Stage.Failed) { State = Stage.Failed; if (Error == "") Error = "The connection was lost. Try again."; }
        }

        // The server keeps the place for 20 seconds.
        void Again(float dt)
        {
            Offline += dt;
            if (Offline > 24) { State = Stage.Failed; Error = "The connection was lost for too long."; return; }
            if (!link.Closed && quiet < 4) return;
            link.Close();
            link = online.Play(Mode, argument);
            sentInfo = false;
            quiet = 0;
        }

        void Take(byte[] m, Action onTick)
        {
            var type = (Msg)m[0];
            var r = new System.IO.BinaryReader(new System.IO.MemoryStream(m, 1, m.Length - 1));
            switch (type)
            {
                case Msg.Pong: Ping = Mathf.Clamp(Environment.TickCount - BitConverter.ToInt32(m, 1), 0, 9999); break;
                case Msg.Queue: State = Stage.Queue; Room = Json(m)["room"].Str; break;
                case Msg.Found: State = Stage.Found; Offer = Json(m); break;
                case Msg.Notice: Error = Json(m)["text"].Str; State = Stage.Failed; break;
                case Msg.Result: Result = Json(m); State = Stage.Done; break;
                case Msg.Start: Begin(r); break;
                case Msg.Snapshot:
                    if (Duel == null) break;
                    Offline = 0;
                    Codec.Read(Duel, r, Flip, Field);
                    onTick();
                    break;
            }
        }

        static Js Json(byte[] m) { return Js.Read(Encoding.UTF8.GetString(m, 1, m.Length - 1)); }

        void Begin(System.IO.BinaryReader r)
        {
            int kind = r.ReadByte();
            Flip = r.ReadByte() == 1;
            int index = r.ReadByte();
            Kills = r.ReadByte();
            bool resumed = r.ReadBoolean();
            Build me = Build.Fair(mine.Class, mine.Loadout);
            if (kind == 0)
            {
                Ranked = index == 1;
                Foe = PlayerInfo.Read(r);
                Duel = new Duel(me, Build.Fair(Foe.Class, Foe.Loadout), Arenas.Court, 0);
            }
            else
            {
                Mission = kind == 1 ? Season.Trials[index] : kind == 2 ? Season.Defense : Missions.Hunt(Kills, NetConfig.DuelLevel, index);
                Duel = new Duel(me, null, Mission.Arena, RuneTrap.Core.Duel.NoRing);
            }
            State = Stage.Fight;
            Offline = 0;
            NewFight = !resumed || Duel.Time == 0;
        }

        public void Accept() { Accepted = true; link.Send(Msg.Accept, new byte[0]); }
        public void Surrender() { link.Send(Msg.Surrender, new byte[0]); }
        public void Send(Command c) { link.Send(Msg.Command, CommandCodec.Write(c), c.Cast == 0); }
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
