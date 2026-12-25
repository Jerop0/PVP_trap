using System;
using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RuneTrap
{
    // Starts by itself in any scene and connects everything: saves, screens, fights and the network.
    public class GameMain : MonoBehaviour
    {
        enum State { Pages, Countdown, Fight, Between, Ending, Result }
        // Battle: on this phone, with bots and perhaps with friends in the room. Lan: in the room of a friend.
        enum Mode { Practice, Range, Mission, Hunt, Battle, Lan, Server }

        // Everything a fight needs to begin.
        class Setup { public Duel Duel; public Encounter Mission; public Bot Bot; public BattleHost Host; public Guest Guest; public BattleInfo Info; public PlayerInfo[] Roster; public bool[] Bots; public string Title, Text; }

        public static GameMain Instance { get; private set; }
        public readonly Profile Profile = new Profile();
        public Online Online { get; private set; }
        public Store Store { get; private set; }
        public Sounds Sounds { get; private set; }
        public Screens Screens { get; private set; }
        public ServerMatch Server { get; private set; }
        public LanRoom Room { get; private set; }           // the own Wi-Fi room
        public WifiGuest Wifi { get; private set; }         // the Wi-Fi room of a friend
        public string WifiCode { get; private set; } = "";
        public string HeroName { get { return PlayerPrefs.GetString("name", "Hero"); } }

        readonly Dictionary<int, FighterView> views = new Dictionary<int, FighterView>();
        readonly List<int> gone = new List<int>();
        readonly FieldInfo field = new FieldInfo();
        Controls input;
        Effects fx;
        AimView aim;
        ArenaView arena;
        CameraRig rig;
        Ui ui;
        BattleHud hud;
        FighterView showcase;
        GameObject pedestal;
        ClassId shown;

        State state;
        Mode mode;
        Duel duel;
        Encounter mission;
        Bot bot;
        BattleHost host;
        Guest guest;
        BattleInfo info;
        PlayerInfo[] roster;
        bool[] bots;
        int missionIndex, kills, huntGold, lastBoss = -1, counted, round;
        float clock, tickTime, slow, outSince;
        string note = "";
        bool heavy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var g = new GameObject("RuneTrap");
            DontDestroyOnLoad(g);
            g.AddComponent<GameMain>();
        }

        void Awake()
        {
            Instance = this;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Settings.Apply();
            Camera cam = Camera.main;
            if (cam == null) cam = new GameObject("Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            DontDestroyOnLoad(cam.gameObject);
            cam.clearFlags = CameraClearFlags.SolidColor;
            rig = new CameraRig(cam);
            input = new Controls();
            arena = new ArenaView();
            fx = new Effects();
            aim = new AimView();
            Sounds = new Sounds(gameObject);
            gameObject.AddComponent<MainThread>();

            Load();
            Online = gameObject.AddComponent<Online>();
            Online.Profile = Profile;
            Online.SaveLocal = SaveLocal;
            Store = new Store(Online);
            ui = new Ui { Click = () => Sounds.Play(Sounds.Click, 0.5f) };
            Screens = new Screens(this, ui);
            Online.Changed += () =>
            {
                if (state != State.Pages) return;
                // A sign-in on a new phone may just have brought the hero.
                if (Profile.Vocation >= 0 && Screens.Now == Page.Create) { ShowHero(Profile.Class); Screens.Open(Page.Lobby); }
                else Screens.Refresh();
            };
            Online.Rewarded = t => Screens.Toast("Received: " + t);
            Store.Changed = () => { if (state == State.Pages && Screens.Now == Page.Shop) Screens.Refresh(); };

            pedestal = Look.Mesh("Pedestal", Shapes.Get("pedestal"), Look.Lit(Color.white));
            ToPages(Profile.Vocation < 0 ? Page.Create : Page.Lobby);
            Online.Connect();
        }

        // ---------------- saving ----------------

        void Load()
        {
            // Keep one untouched copy of an older save before anything is converted.
            if (PlayerPrefs.GetInt("rt.v", 0) < Profile.Version && PlayerPrefs.GetInt("backup.done", 0) == 0 && PlayerPrefs.HasKey("gold"))
            {
                foreach (string k in new[] { "gold", "missions", "trophies", "hunt", "pvpw", "pvpl", "class", "rt.hero" }) if (PlayerPrefs.HasKey(k)) PlayerPrefs.SetInt("backup." + k, PlayerPrefs.GetInt(k));
                for (int c = 0; c < 4; c++) foreach (string k in new[] { "level", "xp", "ws", "ms", "own0", "own1", "own2", "worn0", "worn1", "worn2" }) if (PlayerPrefs.HasKey("c" + c + "." + k)) PlayerPrefs.SetInt("backup.c" + c + "." + k, PlayerPrefs.GetInt("c" + c + "." + k));
                PlayerPrefs.SetInt("backup.done", 1);
            }
            Profile.Load(PlayerPrefs.GetInt);
            Profile.NewDay(Today);
            if (Profile.Vocation >= 0) SaveLocal();
        }

        static int Today { get { return (int)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalDays; } }

        void SaveLocal() { Profile.Save(PlayerPrefs.SetInt); PlayerPrefs.Save(); }
        public void Save() { SaveLocal(); Online.SaveSoon(); }

        public void ChooseHero(ClassId id)
        {
            if (!Profile.ChooseFromOldSave(id, PlayerPrefs.GetInt)) return;
            Save();
            Online.MakeHero();
            Sounds.Play(Sounds.Win);
            Screens.Open(Page.None);
            Screens.Talk(Story.Opening, () => { Profile.IntroSeen |= 1; Save(); StartMission(0); });
        }

        // ---------------- pages ----------------

        void ToPages(Page p)
        {
            EndFight();
            state = State.Pages;
            pedestal.SetActive(true);
            arena.Build(Arenas.Court, false);
            Profile.NewDay(Today);
            ShowHero(Profile.Vocation >= 0 ? Profile.Class : shown);
            Screens.Open(p);
        }

        void LateUpdate()
        {
            foreach (FighterView v in views.Values) v.Late();
            if (showcase != null) showcase.Late();
        }

        void EndFight()
        {
            foreach (FighterView v in views.Values) v.Destroy();
            views.Clear();
            if (hud != null) { hud.Destroy(); hud = null; }
            if (showcase != null) { showcase.Destroy(); showcase = null; }
            fx.Clear();
            aim.Hide();
            input.Reset();
            arena.ShowMarkers(null, fx.Dust);
            Time.timeScale = 1;
            duel = null;
            mission = null;
            bot = null;
            host = null;
            guest = null;
            info = null;
            roster = null;
            Screens.ClosePopup();
        }

        PlayerInfo Mine { get { return Profile.Info(HeroName); } }

        public void ShowHero(ClassId id)
        {
            if (state != State.Pages) return;
            if (showcase != null) showcase.Destroy();
            shown = id;
            HeroLook look = Profile.Vocation >= 0 ? HeroLook.Of(Mine) : new HeroLook { Outfit = 0, Wings = 20, Aura = 30, Weapon = 2, Gun = Guns.Warden, Side = Guns.Sidewinder, Skin = 80 };
            showcase = new FighterView(Classes.Get(id), true, look);
            showcase.Root.position = new Vector3(0, 0.32f, 0);
            showcase.Root.rotation = Quaternion.Euler(0, 180, 0);
        }

        // The hero shows these guns on the pedestal.
        public void ShowGuns(int gun, int side)
        {
            if (state != State.Pages || Profile.Vocation < 0) return;
            if (showcase != null) showcase.Destroy();
            HeroLook look = HeroLook.Of(Mine);
            look.Gun = gun; look.Side = side;
            showcase = new FighterView(Classes.Get(shown = Profile.Class), true, look);
            showcase.Root.position = new Vector3(0, 0.32f, 0);
            showcase.Root.rotation = Quaternion.Euler(0, 180, 0);
        }

        // The hero shows a spell on the pedestal.
        public void Demonstrate(Ability a)
        {
            if (showcase == null) return;
            showcase.Cast(a.Effect, false);
            var f = new Fighter { Class = Classes.Get(shown) };
            Vector3 p = showcase.Root.position;
            fx.Windup(p, a.Effect, a.Unlock >= 10);
            fx.Cast(f, p, Vector3.back, a.Effect, true);
            if (a.Radius > 1 && a.Hurts) fx.Blast(new DuelEvent { Effect = a.Effect, Amount = 1.3f, Pos = new V2(0.9f, 1.6f) }, true);
            if (a.Heals) fx.Healing(p);
            SoundOf(a.Effect);
        }

        public void Rebuild() { Region r = Region.Court; arena.Build(Arenas.Of(Region.Crypt, 0), false); arena.Build(Arenas.Of(r, 0), false); }

        void DrawPages()
        {
            Page p = Screens.Now;
            float side = p == Page.Create ? -0.35f : p == Page.Hero || p == Page.Shop ? -1f : p == Page.Lobby ? -0.35f : 0;
            rig.Showcase(side, p == Page.Lobby ? 0.55f : p == Page.Create ? 0.6f : 0.75f);
            if (showcase == null) return;
            showcase.Root.rotation = Quaternion.Euler(0, 180 + Mathf.Sin(Time.time * 0.6f) * (p == Page.Shop || p == Page.Hero ? 55 : 22), 0);
            showcase.Idle(fx.Dust);
        }

        // ---------------- starting fights ----------------

        public void StartPractice(ClassId id)
        {
            var b = new Build { Class = Classes.Get(id), Progress = Progress.Typical(10) };
            mode = Mode.Practice;
            Begin(Dummies(b), "Practice", "Walk with the left thumb, aim and fire with the right one. Hold a skill to aim it.");
        }

        // The shooting range: the arena kit, targets, and nobody loses.
        public void StartRange()
        {
            StopNet();
            mode = Mode.Range;
            Begin(Dummies(Profile.FairBuild()), "Shooting range", "Hit from two sides to close the rune trap.");
        }

        static Setup Dummies(Build b)
        {
            var d = new Duel(b, null, Arenas.Court, Duel.NoRing) { AutoEnd = false };
            d.AddUnit(Monsters.Bonewalker, 4, new Power(2.6f, 0.4f), 1, new V2(0, 5));
            d.AddUnit(Monsters.Bonewalker, 4, new Power(2.6f, 0.4f), 1, new V2(-5, 6.5f));
            return new Setup { Duel = d, Bot = new Bot(0.3f, 7) };
        }

        // A battle against bots. They are as strong as the player's place in the bot league.
        public void StartBattle(ModeDef m)
        {
            StopNet();
            mode = Mode.Battle;
            float skill = m.Ladder ? Profile.BotSkill(Profile.League[m.Id]) : 0.5f;
            int seed = Random.Range(1, 0xFFFFFF);
            BeginHost(new BattleHost(m, Random.Range(0, m.Maps.Length), BattleHost.Fill(m, new List<PlayerInfo> { Mine }, skill, seed), (uint)seed));
        }

        void BeginHost(BattleHost h)
        {
            var r = new PlayerInfo[h.Battle.Roster.Count];
            var b = new bool[r.Length];
            for (int i = 0; i < r.Length; i++) { r[i] = h.Battle.Roster[i].Info; b[i] = h.Battle.Roster[i].Bot; }
            Begin(new Setup { Duel = h.Battle.Duel, Host = h, Info = h.Battle.Info, Roster = r, Bots = b }, h.Battle.Mode.Name, h.Battle.Mode.Text);
        }

        void BeginGuest(Guest g, Mission m)
        {
            Sounds.Play(Sounds.Horn);
            if (m != null) Begin(new Setup { Duel = g.Duel, Guest = g, Roster = new[] { Mine }, Bots = g.Bots }, m.Name, m.Task);
            else Begin(new Setup { Duel = g.Duel, Guest = g, Info = g.Battle, Roster = g.Roster, Bots = g.Bots }, g.Battle.Mode.Name, g.Battle.Mode.Text);
        }

        static uint Seed { get { return (uint)Random.Range(1, int.MaxValue); } }

        public void StartMission(int index)
        {
            StopNet();
            if (!Profile.Open(index)) return;
            int chapter = index / 6;
            // The chapter's story comes first, once.
            if (index % 6 == 0 && (Profile.IntroSeen & (2 << chapter)) == 0)
            {
                Profile.IntroSeen |= 2 << chapter;
                Save();
                Screens.Talk(Story.ChapterIntro[chapter], () => StartMission(index));
                return;
            }
            mode = Mode.Mission;
            missionIndex = index;
            BeginMission(Missions.All[index], 0);
        }

        public void StartHunt()
        {
            StopNet();
            mode = Mode.Hunt;
            kills = huntGold = 0;
            NextBoss(0);
        }

        void NextBoss(float health)
        {
            int boss = Random.Range(0, 4);
            if (boss == lastBoss) boss = (boss + 1 + Random.Range(0, 3)) % 4;      // never the same twice in a row
            lastBoss = boss;
            BeginMission(Missions.Hunt(kills, Profile.Hero.Level, boss), health);
        }

        void BeginMission(Mission m, float health)
        {
            var e = new Encounter(m, Profile.MissionBuild(), Seed, health);
            Begin(new Setup { Duel = e.Duel, Mission = e }, m.Name, m.Task);
        }

        void Begin(Setup f, string title, string text)
        {
            EndFight();
            duel = f.Duel;
            mission = f.Mission;
            bot = f.Bot;
            host = f.Host;
            guest = f.Guest;
            info = f.Info;
            roster = f.Roster;
            bots = f.Bots;
            note = text;
            pedestal.SetActive(false);
            Screens.Open(Page.None);
            bool safe = mode == Mode.Mission && Profile.Restored(missionIndex / 6);
            arena.Build(duel.Arena, safe);
            Cosmetic mine = Cosmetics.Get(Mine.Spells);
            fx.MyTint = mine != null && mine.Style > 0 ? Color.Lerp(Color.white, Look.Rgb(mine.Tint), 0.75f) : Color.white;
            fx.FoeTint = Color.white;
            MakeHud();
            foreach (Fighter q in duel.Fighters) Show(q);
            arena.SetRing(duel.Radius);
            input.Reset();
            input.Cam = rig.Cam;
            rig.Jump(Pos(duel.Fighters[0]), Lean(), Far());
            clock = 3;
            tickTime = slow = outSince = 0;
            counted = 9;
            round = 1;
            // Battles and server fights count down by themselves; everybody starts at the same moment.
            state = info != null || guest != null ? State.Fight : State.Countdown;
            hud.Banner(title, text, Ui.Gold, 3);
            lesson = mode == Mode.Mission && missionIndex == 0 && Profile.Stars[0] == 0 || mode == Mode.Practice ? 0 : Lessons.Length;
            fx.Sync(duel);
        }

        void MakeHud()
        {
            if (hud != null) hud.Destroy();
            hud = new BattleHud(ui, duel, mode == Mode.Practice ? duel.Fighters[0].Class.Name : HeroName, PauseMenu, info);
            if (hud.Match != null) { hud.Match.OpenBoard = OpenBoard; if (!Hosting) hud.Match.Leave = Leave; }
        }

        // Back after a lost connection: the same fight, but in a new copy with its own score, clock and places.
        void Return(Guest g)
        {
            guest = g;
            duel = g.Duel;
            if (g.Battle != null) { info = g.Battle; roster = g.Roster; bots = g.Bots; round = info.Round; }
            MakeHud();
            fx.Sync(duel);
        }

        FighterView Show(Fighter f)
        {
            FighterView v;
            if (views.TryGetValue(f.Index, out v)) return v;
            HeroLook look = new HeroLook();
            if (!f.Class.Monster)
            {
                look = roster != null && f.Index < roster.Length ? HeroLook.Of(roster[f.Index]) : mode == Mode.Practice ? new HeroLook { Weapon = 2, Wings = 20, Aura = 30, Skin = 80 } : HeroLook.Of(Mine);
                look.Gun = f.Arms[0]; look.Side = f.Arms[1];
            }
            v = new FighterView(f.Class, f.Team == 0, look);
            v.Snap(f);
            views[f.Index] = v;
            return v;
        }

        static Vector3 Pos(Fighter f) { return FighterView.Pos(f.Pos); }
        Vector3 Hero { get { return Pos(duel.Fighters[0]); } }

        // ---------------- camera ----------------

        Fighter Nearest(float reach)
        {
            Fighter best = null;
            foreach (Fighter f in duel.Fighters)
            {
                if (f.Team == 0 || !f.Alive || f.Hidden || f.Class.Fixed && !f.Class.Boss) continue;
                float gap = (f.Pos - duel.Fighters[0].Pos).Len - (f.Class.Boss ? 6 : 0);
                if (gap < reach) { reach = gap; best = f; }
            }
            return best;
        }

        // The view leans to where the gun or the spell points, otherwise to the nearest enemy, otherwise ahead.
        Vector3 Lean()
        {
            Fighter me = duel.Fighters[0];
            if (input.Aiming >= 0 && input.Dragging) return Vector3.ClampMagnitude(FighterView.Pos(input.AimPoint) * 0.35f, 3.4f);
            if (input.FireDrag && me.Armed) return FighterView.Pos(input.GunLook.Norm) * Mathf.Min(me.Gun.Range * 0.32f, 5.4f);
            if (!Application.isMobilePlatform && input.GunLook.Len > 1 && View.Fixed.x == 0) return Vector3.ClampMagnitude(FighterView.Pos(input.GunLook) * 0.28f, 4.2f);
            Fighter e = Nearest(info != null ? 13 : 16);
            if (e != null) return Vector3.ClampMagnitude((Pos(e) - Pos(me)) * 0.36f, 3.6f);
            return me.Moving ? FighterView.Pos(me.Facing) * 1.6f : Vector3.zero;
        }

        float Far()
        {
            Fighter me = duel.Fighters[0], e = Nearest(16);
            if (info != null) return 16.5f + (me.Armed && me.Gun.Range > 15 && input.FireDrag ? 2 : 0) + (heavy ? 2 : 0);
            return Mathf.Lerp(14, 19, Mathf.InverseLerp(4, 14, e != null ? (e.Pos - me.Pos).Len : 4)) + (heavy ? 1.2f : 0);
        }

        // ---------------- network fights ----------------

        public void HostWifi()
        {
            string mine = Link.MyAddress();
            if (mine == "") { Screens.Toast("Turn on Wi-Fi first."); return; }
            StopNet();
            Room = new LanRoom(Mine, NetConfig.WifiPort);
            if (Room.Problem != "") { Screens.Toast(Room.Problem); Room = null; return; }
            WifiCode = mine.Substring(mine.LastIndexOf('.') + 1);
            Screens.Open(Page.Waiting);
        }

        public void StartRoom()
        {
            if (Room == null) { if (Server != null) Server.StartRoom(); return; }
            mode = Mode.Battle;
            BeginHost(Room.Start(0.45f, Seed));
        }

        public void ChangeRoom(ModeDef m)
        {
            if (Room != null) { if (m.Seats >= Room.People) { Room.Mode = m; Screens.Open(Page.Waiting); } else Screens.Toast("Too many friends for this mode."); }
            else if (Server != null) Server.ChangeRoom(m.Id);
        }

        public void JoinWifi(string code)
        {
            string address = Link.AddressFromCode(code, Link.MyAddress());
            if (address == null) { Screens.Toast("That number is not right. Try again."); return; }
            StopNet();
            Wifi = new WifiGuest(Link.WifiJoin(address, NetConfig.WifiPort), Mine);
            Screens.Open(Page.Waiting);
        }

        // kind: the key of a battle mode, or host, join, trial, defense, hunt
        public void StartServer(string kind, string argument)
        {
            if (!Online.SignedIn) { Screens.Toast("You are not connected."); return; }
            StopNet();
            Server = new ServerMatch(Online, kind, argument, Mine);
            Screens.Open(Page.Waiting);
        }

        public void CancelSearch() { StopNet(); }

        void StopNet()
        {
            if (Room != null) Room.Close();
            if (Wifi != null) Wifi.Link.Close();
            if (Server != null) Server.Close();
            Room = null;
            Wifi = null;
            Server = null;
            WifiCode = "";
        }

        bool InFight { get { return state == State.Countdown || state == State.Fight; } }

        void PollNet()
        {
            if (Room != null) Room.Poll();
            if (Wifi != null)
            {
                WifiGuest w = Wifi;
                w.Poll();
                if (w.NewFight) { w.NewFight = false; mode = Mode.Lan; BeginGuest(w.Guest, null); }
                else if (w.Link.Closed && state != State.Ending && state != State.Result)
                {
                    bool fighting = mode == Mode.Lan && InFight;
                    StopNet();
                    if (fighting || Screens.Now == Page.Waiting) Lost(w.WrongVersion ? "The other phone has a different version of the game." : fighting ? "The host left or the connection was lost." : "Could not connect. Check the number and the Wi-Fi.");
                }
            }
            if (Server == null) return;
            ServerMatch s = Server;
            s.Poll();
            if (Server != s) return;
            if (s.NewFight) { s.NewFight = false; mode = Mode.Server; BeginGuest(s.Guest, s.Mission); }
            else if (s.State == ServerMatch.Stage.Fight && s.Guest != guest && mode == Mode.Server && state != State.Pages) Return(s.Guest);
            if (s.State == ServerMatch.Stage.Done && mode == Mode.Server && (state == State.Ending || InFight)) FinishServer(s);
            else if (s.State == ServerMatch.Stage.Failed) { string why = s.Error; bool here = Screens.Now == Page.Waiting || mode == Mode.Server && state != State.Pages; StopNet(); if (here) Lost(why); else Screens.Toast(why); }
        }

        void Lost(string text)
        {
            ToPages(Page.Arena);
            Screens.Tell("Connection", text);
        }

        void OnApplicationPause(bool paused)
        {
            input.Reset();
            if (paused) { SaveLocal(); if (state == State.Fight && !Networked) PauseMenu(); }
            else if (Wifi != null || Room != null) { bool fighting = InFight && Networked; StopNet(); if (fighting || Screens.Now == Page.Waiting) Lost("The app was in the background, so the Wi-Fi room was closed."); }
        }
        void OnApplicationFocus(bool focus) { if (!focus && input != null) input.Reset(); }
        void OnDestroy() { StopNet(); if (Instance == this) Instance = null; }

        // Friends fight on this phone.
        bool Hosting { get { return mode == Mode.Battle && Networked; } }

        // Somebody else takes part, so nothing can be paused.
        bool Networked { get { return mode == Mode.Lan || mode == Mode.Server || mode == Mode.Battle && host != null && host.Seats.Count > 0; } }

        void PauseMenu()
        {
            if (!InFight || Screens.HasPopup) return;
            input.Reset();
            Mission m = mission != null ? mission.Mission : Server != null ? Server.Mission : null;
            bool counts = (mode == Mode.Battle && !Networked && info.Mode.Ladder || mode == Mode.Server && info != null) && !Out;
            Screens.Pause(m != null ? m.Task : counts ? "Leaving now counts as a defeat." : Hosting ? "This is your room. If you leave, the battle ends for everybody." : note, mode == Mode.Hunt ? null : m, Networked, Leave);
        }

        void OpenBoard() { if (InFight && !Screens.HasPopup) { input.Reset(); Screens.ShowBoard(info, duel, bots, guest); } }

        // The own hero has fallen for good in a showdown or a raid.
        bool Out { get { return info != null && info.State == BattleInfo.Stage.Play && !duel.Fighters[0].Alive && info.BackIn <= 0 && (info.Mode.Rule == Rule.Showdown || info.Mode.Rule == Rule.Raid && info.Lives <= 0); } }

        void Leave()
        {
            if (mode == Mode.Server && Server != null) { Server.Surrender(); return; }        // the server answers with the result
            if (mode == Mode.Battle && !Networked && Out) { state = State.Ending; clock = slow = 0; return; }       // fell for good: the place is certain, so this is the normal end
            if (mode == Mode.Battle && !Networked && info.Mode.Ladder)
            {
                Reward r = Profile.LeaveBattle(info.Mode);
                Save();
                ToPages(Page.Arena);
                Screens.Toast("Bot league: " + r.Change);
                return;
            }
            Page p = mode == Mode.Mission ? Page.World : mode == Mode.Practice ? Page.Create : Page.Arena;
            if (Networked) StopNet();
            if (mode == Mode.Hunt && kills > 0) Save();
            ToPages(p);
        }

        // ---------------- every frame ----------------

        void Update()
        {
            ui.Fit();
            Settings.Watch(Time.unscaledDeltaTime);
            if (View.Fixed.x == 0 && Input.GetKeyDown(KeyCode.Escape)) Back();     // also the Android back button
            PollNet();
            Screens.Tick();
            if (state == State.Pages) DrawPages(); else DrawFight();
            fx.Draw(state == State.Fight && !Frozen, rig.Cam.transform.forward);
            arena.Draw(fx.Dust, state == State.Pages ? Vector3.zero : Hero);
        }

        void Back()
        {
            if (state == State.Result) return;
            if (state != State.Pages) { if (Screens.HasPopup) Screens.ClosePopup(); else PauseMenu(); return; }
            if (!Screens.GoBack()) Screens.Ask("Leave Rune Trap?", "Your progress is saved.", "Leave", Application.Quit);
        }

        bool Frozen { get { return !Networked && Screens.HasPopup && InFight; } }

        void DrawFight()
        {
            bool frozen = Frozen;
            if (!frozen) clock -= Time.deltaTime;
            if (!Screens.HasPopup && InFight && View.Fixed.x == 0) input.Read(duel); else { input.Layout(); if (Screens.HasPopup) input.Reset(); }
            if (state == State.Countdown && clock <= 0) state = State.Fight;
            if (state == State.Fight && !frozen) Advance();
            if (duel == null) return;
            Count();
            if (state == State.Fight) Teach();
            if (state == State.Ending)
            {
                slow -= Time.unscaledDeltaTime;
                Time.timeScale = Settings.Calm || slow <= 0 ? 1 : 0.35f;
                if (clock <= 0 && mode != Mode.Server) { Time.timeScale = 1; Finish(); if (duel == null || state == State.Pages) return; }
                else if (mode == Mode.Server && clock < -8) { StopNet(); Lost("The result did not arrive. Your rating is safe on the server."); return; }
            }
            if (state == State.Between && clock <= 0) { Fighter me = duel.Fighters[0]; NextBoss(me.Hp + me.MaxHp * 0.5f); return; }
            // Out of a showdown against bots: nobody has to watch the rest.
            if (state == State.Fight && mode == Mode.Battle && !Networked && Out && info.Mode.Rule == Rule.Showdown && (outSince += Time.deltaTime) > 2.2f) { state = State.Ending; clock = 0.2f; slow = 0; }

            float alpha = state != State.Fight ? 1 : Mathf.Clamp01(tickTime / Duel.Tick);
            heavy = false;
            foreach (Fighter f in duel.Fighters)
            {
                Show(f).Draw(f, alpha, fx.Dust);
                if (f.Class.Boss && f.Alive) heavy = true;
            }
            gone.Clear();
            foreach (KeyValuePair<int, FighterView> v in views) if (duel.Find(v.Key) == null) gone.Add(v.Key);
            foreach (int i in gone) { views[i].Destroy(); views.Remove(i); }

            Vector3 hero = views[0].Root.position;
            rig.Follow(hero, Lean(), Far(), fx.Shake);
            fx.Shake = 0;
            FieldInfo marks = mission != null ? field : guest != null && info == null ? guest.Field : null;
            if (mission != null) field.From(mission);
            arena.ShowMarkers(marks, fx.Dust);
            if (info != null) arena.ShowBattle(info, fx.Dust);
            if (InFight && !Screens.HasPopup) aim.Show(input, duel, hero); else aim.Hide();
            string line = mode == Mode.Server && Server != null && Server.Reconnecting ? "Connection lost. Coming back..." : mode == Mode.Hunt ? "Bosses beaten: " + kills + "   Best: " + Profile.HuntBest : info != null ? "" : note;
            hud.Draw(duel, input, rig.Cam, views, fx, mode == Mode.Hunt || line.StartsWith("Connection") ? null : marks, mission != null ? mission.Clock : marks != null ? marks.Clock : duel.Time, line, mode == Mode.Server && Server != null ? Server.Ping : -1);
        }

        // The first steps: how to walk, shoot, swap and trap.
        static readonly string[] Lessons = { "Walk with the left thumb.", "Drag the right stick to aim and fire. Just hold it, and the gun aims by itself.", "Tap the picture of the gun to swap. That is faster than a reload.", "Hit an enemy from two different sides to close the rune trap." };
        int lesson;
        void Teach()
        {
            if (lesson >= Lessons.Length || duel.Time < 0.5f + lesson * 5) return;
            hud.Banner("", Words.T(Lessons[lesson++]), Ui.Gold, 4.6f);
        }

        // 3, 2, 1, and the start of every round.
        void Count()
        {
            float wait = info != null ? (info.State == BattleInfo.Stage.Ready ? info.Wait : 0) : guest != null ? guest.Hold : state == State.Countdown ? clock : 0;
            int n = Mathf.CeilToInt(wait);
            if (n == counted) return;
            if (n > 0 && n <= 3) { hud.Count(n.ToString()); Sounds.Play(Sounds.Beep, 0.35f); }
            else if (n <= 0 && counted > 0 && counted <= 3 && InFight) { hud.Count("Fight!"); Sounds.Play(Sounds.Horn, 0.5f); }
            counted = n;
        }

        void Advance()
        {
            tickTime += Mathf.Min(Time.deltaTime, 0.1f);
            while (tickTime >= Duel.Tick && state == State.Fight && duel != null)
            {
                tickTime -= Duel.Tick;
                Command mine = input.Get(duel);
                if (mode == Mode.Server) { if (Server == null) break; Server.Tick(mine); }
                else if (mode == Mode.Lan) { if (Wifi == null) break; Wifi.Tick(mine); }
                else if (host != null) host.Step(mine);
                else if (mission != null) mission.Step(mine);
                else
                {
                    for (int i = 1; i < duel.Fighters.Count; i++) duel.Fighters[i].Input = bot.Think(duel, duel.Fighters[i]);
                    duel.Fighters[0].Input = mine;
                    duel.Step();
                    KeepPracticing();
                }
                AfterTick();
            }
        }

        // Nobody loses in practice, and the ultimate is always close.
        void KeepPracticing()
        {
            Fighter me = duel.Fighters[0];
            if (me.Hp < me.MaxHp * 0.3f) me.Hp = me.MaxHp;
            me.Mana = me.MaxMana;
            me.Cooldowns[Fighter.UltimateSlot] = Mathf.Min(me.Cooldowns[Fighter.UltimateSlot], 6);
            if (!me.Alive) me.Hp = me.MaxHp;
            if (duel.Fighters.Count < 3) duel.AddUnit(Random.value < 0.6f ? Monsters.Bonewalker : Monsters.BoneMage, 4, new Power(2.6f, 0.4f), 1, new V2(Random.Range(-5f, 5f), Random.Range(3f, 7f)));
        }

        // Shows one new moment of the fight, whether it was calculated here or came over the network.
        void AfterTick()
        {
            if (duel == null || hud == null) return;
            foreach (Fighter f in duel.Fighters) Show(f).AfterTick(f);
            foreach (DuelEvent e in duel.Events) Show(e);
            fx.Sync(duel);
            arena.SetRing(duel.Radius);
            if (info != null && info.Round != round)
            {
                round = info.Round;
                foreach (Fighter f in duel.Fighters) Show(f).Snap(f);
                rig.Jump(Hero, Vector3.zero, Far());
                hud.Banner(Words.T("Round") + " " + round, info.Score[0] + " : " + info.Score[1], Ui.Gold, 2);
            }
            if (!duel.Over || state == State.Ending) return;
            state = State.Ending;
            clock = 1.6f;
            slow = 0.9f;
            bool won = duel.Winner == 0;
            if (won) views[0].Cheer();
            else if (duel.Winner == 1) foreach (Fighter f in duel.Fighters) if (f.Team == 1 && f.Alive) views[f.Index].Cheer();
        }

        void SoundOf(Effect e)
        {
            Color c = Effects.ColorOf(e);
            if (c == Effects.Ice) Sounds.Play(Sounds.Ice, 0.5f);
            else if (c == Effects.Storm || c == Effects.Void) Sounds.Play(Sounds.Zap, 0.45f);
            else if (e == Effect.Dodge || e == Effect.Roll || e == Effect.Charge) Sounds.Play(Sounds.Step, 0.5f);
            else if (e == Effect.TripleShot || e == Effect.PiercingArrow || e == Effect.ArrowVolley) Sounds.Play(Sounds.Shoot, 0.6f);
            else Sounds.Play(Sounds.Cast, 0.5f);
        }

        void Show(DuelEvent e)
        {
            Fighter f = duel.Find(e.Fighter);
            FighterView v;
            views.TryGetValue(e.Fighter, out v);
            Vector3 pos = FighterView.Pos(e.Pos);
            Vector3 off = pos - Hero;
            bool hero = e.Fighter == 0, mine = f != null && f.Team == 0;
            if (f != null && f.Hidden && !mine && e.Type != Core.EventType.Death) return;         // nothing gives away who hides
            switch (e.Type)
            {
                case Core.EventType.Swing: if (v != null) { v.Swing(false, f.Moving); if (f.Armed) fx.Cast(f, pos, FighterView.Pos(f.Look), Effect.ShieldBash, mine); } Sounds.At(Sounds.Swing, off, 0.5f); break;
                case Core.EventType.Shoot:
                    if (v == null) break;
                    if (!f.Armed) { v.Swing(true, f.Moving); Sounds.At(Sounds.Shoot, off, 0.35f); break; }
                    GunDef g = Guns.Get((int)e.Amount);
                    v.Recoil(g);
                    fx.Gunshot(g, v.Muzzle, FighterView.Pos(f.Look), hero, mine);
                    Sounds.Gun(g, off, hero);
                    break;
                case Core.EventType.Arc:
                    if (v == null) break;
                    fx.Zap(f.Armed && e.By != 0 || hero ? v.Muzzle : pos + Vector3.up, pos + Vector3.up, mine ? new Color(0.5f, 0.95f, 1f) : new Color(1f, 0.5f, 0.4f));
                    break;
                case Core.EventType.Reload: if (hero) Sounds.Play(Sounds.Reload, 0.5f); else Sounds.At(Sounds.Reload, off, 0.25f); break;
                case Core.EventType.Swap: if (hero) Sounds.Play(Sounds.Swap, 0.5f); break;
                case Core.EventType.Trap:
                    fx.Snap(pos, !mine);
                    Sounds.At(Sounds.Trap, off, 0.7f);
                    if (e.By == 0 || hero) fx.Say(pos + Vector3.up * 0.4f, hero ? "Trapped!" : "Rune trap!", hero ? new Color(1f, 0.45f, 0.4f) : Ui.Gold, 1.25f);
                    break;
                case Core.EventType.Respawn:
                    if (v == null) break;
                    v.Revive(f);
                    fx.Return(pos, ArenaView.OwnerColor(f.Team == 0 ? 0 : 1));
                    if (hero) { rig.Jump(pos, Vector3.zero, Far()); Sounds.Play(Sounds.Heal, 0.4f); }
                    break;
                case Core.EventType.Capture:
                    bool ours = e.Fighter == 0;
                    fx.Captured(pos, ArenaView.OwnerColor(e.Fighter));
                    string place = info == null || info.Posts.Count < 2 ? "The rune" : "Bell " + (char)('A' + Mathf.Clamp(e.By, 0, 5));
                    hud.Banner(place + (ours ? " is ours" : " is lost"), "", ours ? MatchHud.Blue : MatchHud.Red, 1.6f);
                    Sounds.Play(ours ? Sounds.Capture : Sounds.Lose, ours ? 0.5f : 0.3f);
                    break;
                case Core.EventType.Pickup: fx.Healing(pos); if (hero) Sounds.Play(Sounds.Pickup, 0.5f); break;
                case Core.EventType.Windup:
                    if (v != null) v.Windup(e.Effect, e.Amount);
                    fx.Windup(pos, e.Effect, f != null && f.Class.Boss);
                    break;
                case Core.EventType.Cast:
                    if (v == null) break;
                    v.Cast(e.Effect, f.Moving);
                    fx.Cast(f, pos, FighterView.Pos(f.Facing).sqrMagnitude > 0.01f ? FighterView.Pos(f.Facing) : Vector3.forward, e.Effect, mine);
                    SoundOf(e.Effect);
                    break;
                case Core.EventType.Hit:
                    if (f == null) break;
                    float share = e.Amount / f.MaxHp;
                    Fighter by = e.By >= 0 ? duel.Find(e.By) : null;
                    Vector3 from = by != null && !(by.Hidden && by.Team != 0) ? Pos(by) - pos : Vector3.zero;
                    if (v != null) v.Hurt(-from.normalized, share);
                    // In a crowd only the own numbers are shown: what the hero gives and what the hero takes.
                    bool own = hero || e.By == 0;
                    if (e.Amount >= 0.5f && (own || info == null)) fx.Damage(e.Fighter, pos, e.Amount, hero ? new Color(1f, 0.45f, 0.4f) : mine ? new Color(1f, 0.7f, 0.6f) : new Color(1f, 0.93f, 0.6f), 0.75f + Mathf.Min(0.7f, share * 4));
                    fx.Hit(pos, share, hero, f.Shield > 0 || f.Has(Status.Fortress));
                    if (hero) { Sounds.Play(Sounds.Hit, 0.3f + Mathf.Min(0.4f, share * 3)); hud.HeroHurt(share, from); }
                    else if (e.By == 0) Sounds.At(Sounds.Confirm, Vector3.zero, 0.4f);
                    else Sounds.At(Sounds.Hit, off, 0.25f + Mathf.Min(0.3f, share * 3));
                    break;
                case Core.EventType.Heal:
                    fx.Say(pos, "+" + Mathf.CeilToInt(e.Amount), Effects.Life, 0.9f);
                    if (e.Effect == Effect.Heal || e.Effect == Effect.MendAlly) { fx.Healing(pos); Sounds.Play(Sounds.Heal); }
                    break;
                case Core.EventType.Blast: fx.Blast(e, mine); if (e.Effect == Effect.StormThread || e.Effect == Effect.AncestralStorm) Sounds.Play(Sounds.Zap, 0.3f); else if (Effects.ColorOf(e.Effect) == Effects.Ice) Sounds.Play(Sounds.Ice, 0.4f); else Sounds.Play(Sounds.Blast, 0.6f); break;
                case Core.EventType.Snared: fx.Say(pos, "Snared!", Effects.Leaf); Sounds.Play(Sounds.Step); break;
                case Core.EventType.WallUp: fx.WallUp(pos); Sounds.Play(Sounds.Blast, 0.4f); break;
                case Core.EventType.WallCrash: fx.Crash(pos); if (f != null && f.Class.Monster) fx.Say(pos, "Armour cracked!", Ui.Gold); Sounds.Play(Sounds.Blast, 0.8f); break;
                case Core.EventType.Interrupt: fx.Say(pos, "Interrupted!", Ui.Gold, 1.1f); Sounds.Play(Sounds.Step, 0.7f); break;
                case Core.EventType.Immune: if (!hero && Random.value < 0.4f) fx.Say(pos, "Immune", Ui.Dim, 0.8f); break;
                case Core.EventType.Reflect: fx.Say(pos, "Countered!", Ui.Gold, 1.2f); Sounds.Play(Sounds.Zap, 0.6f); break;
                case Core.EventType.Spawn:
                    if (f == null) break;
                    fx.Appear(pos, f.Class.Boss);
                    if (f.Class.Boss) hud.Banner(f.Class.Name, BossLine(f.Class), Ui.Bad, 3);
                    break;
                case Core.EventType.Phase:
                    if (f == null) break;
                    fx.PhaseChange(pos, f.Class.Tint == 0xFFFFFF ? Effects.Fire : Look.Rgb(f.Class.Tint));
                    hud.Banner(f.Class.Name + (e.Amount >= 3 ? " is furious" : " changes"), "Phase " + (int)e.Amount + " of 3", Ui.Bad, 1.8f);
                    Sounds.Play(Sounds.Horn);
                    break;
                case Core.EventType.Death:
                    if (v != null) v.Die();
                    if (f != null) fx.Death(pos, f.Class.Boss, f.Class.Boss ? Effects.Gold : Effects.Void);
                    if (f != null && f.Class.Boss) Sounds.Play(Sounds.Horn);
                    if (f != null && hud.Match != null && (!f.Class.Monster || f.Class.Boss))
                    {
                        hud.Match.Fell(duel, e.By, e.Fighter);
                        if (e.By == 0 && !hero) { fx.Say(pos + Vector3.up * 0.5f, "Takedown", Ui.Gold, 1.2f); Sounds.Play(Sounds.Down, 0.5f); }
                    }
                    break;
            }
        }

        static string BossLine(ClassInfo c) { int i = Array.IndexOf(Monsters.Bosses, c); return i >= 0 ? "\"" + Story.BossIntro[i] + "\"" : ""; }

        // ---------------- results ----------------

        void Finish()
        {
            if (mode == Mode.Practice) { ToPages(Page.Create); return; }
            if (mode == Mode.Range) { ToPages(Page.Arena); return; }
            if (info != null) { FinishBattle(null); return; }
            Fighter me = duel.Fighters[0];
            bool won = duel.Winner == 0;
            Progress p = Profile.Hero;
            int level = p.Level, weapon = p.WeaponSkill, magic = p.MagicSkill;
            var o = new Screens.Outcome { Good = won, Title = won ? "Victory" : duel.Winner == 1 ? "Defeat" : "Draw", LevelBefore = level, XpFrom = Share(p) };
            var r = new Reward();
            int beaten = mission != null ? mission.Kills : won ? 1 : 0;

            if (mode == Mode.Mission)
            {
                r = Profile.FinishMission(missionIndex, mission.Stars(), mission.LootGold);
                o.Stars = won ? Profile.Stars[missionIndex] : -1;
                if (won && r.Trophy) o.Text += "Boss trophy: +3% health and damage in missions\n";
                if (won && r.FirstClear && missionIndex % 6 == 5) o.Text += Missions.Chapters[missionIndex / 6] + " is saved!\n";
                if (!won) o.Text += Hint() + "\n";
            }
            else if (mode == Mode.Hunt)
            {
                Mission m = mission.Mission;
                r.Xp = won ? m.Xp : 12;
                if (won)
                {
                    r.Gold = m.Gold; r.Iron = m.Iron; r.Dust = m.Dust;
                    kills++;
                    Profile.Trophies |= 1 << lastBoss;
                    Profile.Stats[(int)Stat.Bosses]++;
                    if (kills == 1) Profile.Stats[(int)Stat.Hunts]++;
                }
                Profile.Pay(r);
                huntGold += r.Gold;
                Profile.HuntBest = Mathf.Max(Profile.HuntBest, kills);
            }
            Profile.Count(me, beaten);
            int first = won ? Profile.FirstWin() : 0;
            if (first > 0) o.Text += "First win of the day: +" + first + " gold\n";
            Save();

            if (mode == Mode.Hunt && won)
            {
                state = State.Between;
                clock = 2.6f;
                hud.Banner("Boss beaten", "+" + r.Gold + " gold, +" + r.Xp + " XP. The next one is coming...", Ui.Gold, 2.6f);
                Sounds.Play(Sounds.Win);
                Celebrate();
                return;
            }
            if (mode == Mode.Hunt) { o.Title = "Hunt over"; o.Text += "Bosses beaten: " + kills + "\nGold from this hunt: " + huntGold + "\n"; o.Good = kills > 0; }
            o.Gold = r.Gold; o.Xp = r.Xp; o.Iron = r.Iron; o.Dust = r.Dust; o.Threads = r.Threads; o.Item = r.Item;
            o.Level = p.Level; o.XpTo = Share(p);
            if (p.Level > level) { o.Text += "Level " + p.Level + "!  " + NewAt(level, p.Level) + "\n"; }
            if (p.WeaponSkill > weapon) o.Text += "Weapon mastery rose to " + p.WeaponSkill + "\n";
            if (p.MagicSkill > magic) o.Text += "Magic mastery rose to " + p.MagicSkill + "\n";

            int done = missionIndex;
            bool chapterEnd = mode == Mode.Mission && won && r.FirstClear && done % 6 == 5;
            Action lobby = () => ToPages(mode == Mode.Mission ? Page.World : Page.Lobby);
            if (mode == Mode.Mission)
            {
                int next = Profile.Next;
                Screens.Select(next);
                o.Again = won ? "Next mission" : "Try again";
                o.Next = () => { if (!won) StartMission(done); else ToPages(Page.World); };
            }
            else { o.Again = "Hunt again"; o.Next = StartHunt; }
            o.Lobby = lobby;
            if (chapterEnd) { Action n = o.Next, l = o.Lobby; Line[] talk = Story.ChapterEnd[done / 6]; o.Next = () => { ToPages(Page.World); Screens.Talk(talk, null); }; o.Lobby = o.Next; }
            else if (mode == Mode.Mission && won && r.FirstClear) o.Text += "\n" + Story.AfterMission(done).Who + ": " + Story.AfterMission(done).Text;
            End(o);
        }

        void End(Screens.Outcome o)
        {
            state = State.Result;
            Time.timeScale = 1;
            Sounds.Play(o.Good ? Sounds.Win : Sounds.Lose);
            if (o.Good) Celebrate();
            Screens.Result(o);
        }

        // The bought victory show.
        void Celebrate()
        {
            Cosmetic c = Cosmetics.Get(Profile.Wears[(int)CosmeticKind.Victory]);
            if (c == null || c.Style == 0 || views.Count == 0 || !views.ContainsKey(0)) return;
            Vector3 p = views[0].Root.position;
            if (c.Style == 1) for (int i = 0; i < 7; i++) fx.Dust.Burst(Particles.Kind.Spark, p + new Vector3(Random.Range(-4f, 4f), Random.Range(3f, 6f), Random.Range(-1f, 3f)), 26, Color.HSVToRGB(Random.value, 0.6f, 1), 5, 0.35f, 1.1f, 0);
            else { fx.PhaseChange(p, Effects.Gold); Sounds.Play(Sounds.Horn); }
        }

        // The end of a battle: against bots, in a Wi-Fi room, or online (with the answer of the server).
        void FinishBattle(ServerMatch online)
        {
            Fighter me = duel.Fighters[0];
            ModeDef m = info.Mode;
            Js j = online != null ? online.Result : null;
            bool left = j != null && j["left"].Bool;
            var points = new int[roster.Length];
            for (int i = 0; i < points.Length; i++) { Fighter f = duel.Find(i); points[i] = guest != null && i < guest.Points.Length ? guest.Points[i] : f != null ? Battle.Points(f) : 0; }
            int rank = 0, place = host != null ? host.Battle.Place[0] : j != null ? j["place"].Int : me.Alive ? 1 : info.Left + 1;
            for (int i = 1; i < points.Length; i++) { Fighter f = duel.Find(i); if (f != null && f.Team == 0 && points[i] > points[0]) rank++; }
            double score = j != null ? (left ? 0 : j["won"].Bool ? 1 : j["draw"].Bool ? 0.5 : 0) : m.Rule == Rule.Showdown ? (place == 1 ? 1 : 0) : duel.Winner == 0 ? 1 : duel.Winner < 0 && m.TwoSides ? 0.5 : 0;
            bool won = score == 1, league = mode == Mode.Battle && !Networked, people = false;
            for (int i = 1; i < bots.Length; i++) { Fighter f = duel.Find(i); if (!bots[i] && f != null && f.Team != 0) people = true; }

            Progress p = Profile.Hero;
            var o = new Screens.BattleOutcome { Good = won || m.Rule == Rule.Showdown && place <= 3, Info = info, Duel = duel, Bots = bots, Points = points, LevelBefore = p.Level, XpFrom = Share(p) };
            o.Title = left ? "You left" : m.Rule == Rule.Showdown ? (place == 1 ? "Last one standing" : Words.T("Place") + " " + place) : won ? "Victory" : score > 0 ? "Draw" : "Defeat";
            Reward r = left ? new Reward() : Profile.FinishBattle(m, score, place, rank, me, duel.Time, league);
            if (!left) Profile.Count(me, 0);
            if (people) { if (won) Profile.PvpWins++; else if (score == 0) Profile.PvpLosses++; }
            int first = won ? Profile.FirstWin() : 0;
            if (first > 0) o.Text = "First win of the day: +" + first + " gold";
            if (p.Level > o.LevelBefore) o.Text = "Level " + p.Level + "!  " + NewAt(o.LevelBefore, p.Level);
            o.Reward = r;
            o.Level = p.Level; o.XpTo = Share(p);
            if (league && m.Ladder) { o.Ladder = "Bot league"; o.Rating = r.Rating; o.Change = r.Change; }
            else if (j != null && j["rated"].Bool && !left && !j["waiting"].Bool) { o.Ladder = "Online rating"; o.Rating = j["rating"].Int; o.Change = j["change"].Int; }
            else o.Note = left ? "Leaving a battle counts as a defeat." : j != null && j["waiting"].Bool ? "Your rating changes when the battle ends." : m.Rule == Rule.Raid ? "" : online != null ? (j["friends"].Bool ? "Private room: no rating" : "Not rated: the teams had different numbers of real players") : Networked ? "Wi-Fi room: no rating" : "";
            Save();

            string key = m.Key;
            bool lan = mode == Mode.Lan, hosted = mode == Mode.Battle && Networked, friends = online != null && (online.Mode == "host" || online.Mode == "join");
            if (online != null) { StopNet(); Online.Refresh(); }
            if (hosted) Room.Again();
            o.Again = lan || hosted ? "Back to the room" : friends ? "Close" : "Play again";
            o.Next = () => { ToPages(lan || hosted ? Page.Waiting : Page.Arena); if (lan || hosted || friends) return; if (online != null) StartServer(key, ""); else StartBattle(Modes.Get(key)); };
            o.Lobby = () => { StopNet(); ToPages(Page.Lobby); };
            state = State.Result;
            Time.timeScale = 1;
            Sounds.Play(o.Good ? Sounds.Win : Sounds.Lose);
            if (won) Celebrate();
            Screens.BattleResult(o);
        }

        void FinishServer(ServerMatch s)
        {
            if (s.Mission == null) { FinishBattle(s); return; }
            Js j = s.Result;
            bool won = j["won"].Bool;
            var o = new Screens.Outcome { Good = won, Title = won ? "Victory" : "Defeat", Again = "Try again" };
            string kind = s.Mode, argument = kind == "trial" ? Array.IndexOf(Season.Trials, s.Mission).ToString() : "";
            if (kind == "hunt") { o.Title = "Hunt over"; o.Text = "Bosses beaten: " + j["kills"].Int + "\nYour best hunt of the week counts for the ranking."; }
            else { o.Stars = won ? j["stars"].Int : -1; o.Text = kind == "trial" ? (won ? "Score " + j["score"].Int + " / 1000" : Hint()) : won ? "One street is safe. The world defence grows." : Hint(); }
            // The hero still learns from every fight; gold and gear from the server come as season rewards.
            Progress p = Profile.Hero;
            o.LevelBefore = p.Level; o.XpFrom = Share(p);
            var r = new Reward { Xp = won ? 60 : 20, Gold = won ? 40 : 10 };
            Profile.Pay(r);
            Profile.Count(duel.Fighters[0], won ? 1 : 0);
            if (won) Profile.FirstWin();
            o.Gold = r.Gold; o.Xp = r.Xp; o.Level = p.Level; o.XpTo = Share(p);
            Save();
            StopNet();
            Online.Refresh();
            o.Next = () => { ToPages(Page.Season); if (kind != "defense") StartServer(kind, argument); };
            o.Lobby = () => ToPages(Page.Season);
            End(o);
        }

        static float Share(Progress p) { return p.Level >= Progress.MaxLevel ? 1 : p.Xp / (float)p.XpForNext; }

        string NewAt(int from, int to)
        {
            ClassInfo c = Classes.Get(Profile.Class);
            foreach (GunDef g in Guns.All) if (g.Level > from && g.Level <= to) return "New gun in the shop: " + g.Name;
            foreach (Ability a in c.Abilities) if (a.Unlock > from && a.Unlock <= to) return "New skill: " + a.Name;
            if (c.Ultimate.Unlock > from && c.Ultimate.Unlock <= to) return "Your ultimate is ready: " + c.Ultimate.Name;
            if (Classes.PassiveLevel > from && Classes.PassiveLevel <= to) return "Choose a passive skill";
            foreach (int t in new[] { Classes.TalentLevel, Classes.Talent2Level, Classes.FocusLevel }) if (t > from && t <= to) return "A new talent choice is open";
            foreach (int t in new[] { 5, 10, 20, 35, 50 }) if (t > from && t <= to) return "Better equipment is open in the shop";
            return "More health, mana and damage";
        }

        string Hint()
        {
            string[] all = { "Two hits from different sides close the rune trap: more damage, and the enemy cannot move.", "Swapping guns is faster than any reload.", "Shots fly over low cover, feet do not.", "Dodge passes through shockwaves.", "Red shapes fill up before they strike. Leave them in time.", "Lure charging enemies into stone to crack their armour.", "Hold a skill to aim it yourself.", "Train skills with dust and upgrade gear with iron.", "Stay out of sight behind cover while your skills recover." };
            return "Tip: " + all[Random.Range(0, all.Length)];
        }

        // ---------------- automatic screenshots ----------------

        public Camera Cam { get { return rig.Cam; } }
        public Ui Interface { get { return ui; } }

        // Used by the screenshot test only: puts the game into a known moment.
        public void Pose(string name)
        {
            StopNet();
            if (Profile.Vocation < 0 && name != "create")
            {
                PlayerPrefs.SetString("name", "Aila");
                Profile.Choose(ClassId.Flamecaller);
                Profile.Hero.Level = 24; Profile.Hero.WeaponSkill = 18; Profile.Hero.MagicSkill = 22;
                for (int i = 0; i < 14; i++) if (i != 8) Profile.FinishMission(i, 1 | (i % 3 == 0 ? 6 : i % 3 == 1 ? 2 : 0));
                Profile.Gold = 3150; Profile.Iron = 64; Profile.Dust = 22;
                foreach (ItemSlot s in new[] { ItemSlot.Weapon, ItemSlot.Helmet, ItemSlot.Armor, ItemSlot.Ring, ItemSlot.Amulet }) if (Profile.Buy(Items.IdOf(s, 2, Profile.Class), false)) Profile.Wear(Profile.Bag.Count - 1);
                Profile.Gold = 3150;
                Profile.ChoosePassive(0);
                Profile.IntroSeen = 255;
            }
            switch (name)
            {
                case "create": ToPages(Page.Create); break;
                case "guns": Screens.HeroTab(1); ToPages(Page.Hero); break;
                case "waiting": ToPages(Page.Lobby); Room = new LanRoom(Mine, 0); WifiCode = "42"; Screens.Open(Page.Waiting); break;
                case "lobby": ToPages(Page.Lobby); break;
                case "world": Screens.Select(Profile.Next); ToPages(Page.World); break;
                case "skills": Screens.HeroTab(0); ToPages(Page.Hero); break;
                case "equipment": Screens.HeroTab(2); ToPages(Page.Hero); break;
                case "looks": Screens.HeroTab(4); ToPages(Page.Hero); break;
                case "shop": ToPages(Page.Shop); break;
                case "rankings": ToPages(Page.Rankings); break;
                case "arena": ToPages(Page.Arena); break;
                case "season": ToPages(Page.Season); break;
                case "tasks": ToPages(Page.Quests); break;
                case "settings": ToPages(Page.Settings); break;
                case "victory":
                    PoseFight(0);
                    End(new Screens.Outcome { Good = true, Title = "Victory", Stars = 7, Gold = 120, Iron = 6, Dust = 3, Threads = 2, Xp = 87, Level = 24, LevelBefore = 24, XpFrom = 0.2f, XpTo = 0.55f, Again = "Next mission", Next = delegate { }, Lobby = delegate { }, Text = "First win of the day: +75 gold" });
                    break;
                case "battle-result": PoseBattle("team", 500); host.Battle.End(0); AfterTick(); FinishBattle(null); break;
                case "scoreboard": PoseBattle("war", 60); OpenBoard(); break;
                default:
                    if (name.StartsWith("battle-")) { string[] part = name.Split('-'); PoseBattle(part[1], int.Parse(part[2])); break; }
                    PoseFight(int.Parse(name.Substring(name.LastIndexOf('-') + 1)));
                    break;
            }
        }

        // Bots play a battle for this many seconds, also for the own hero.
        void PoseBattle(string key, int seconds)
        {
            Random.InitState(key.Length * 100 + 7);
            StartBattle(Modes.Get(key));
            host.Battle.Hand(0, true);
            for (int i = 0; i < seconds * 30 && duel != null && !duel.Over; i++) { host.Step(null); AfterTick(); }
            // A picture with a living hero says more.
            for (int i = 0; i < 300 && duel != null && !duel.Over && (!duel.Fighters[0].Alive || Nearest(11) == null); i++) { host.Step(null); AfterTick(); }
            // The effects of a minute that passed in no time are gone again.
            fx.Clear();
            fx.Sync(duel);
            counted = 0;
            hud.Banner("", "", Ui.Gold, 0);
            rig.Jump(Hero, Lean(), Far());
        }

        void PoseFight(int index)
        {
            mode = Mode.Mission;
            missionIndex = index;
            BeginMission(Missions.All[index], 0);
            clock = 0;
            state = State.Fight;
        }

        // Plays with a bot on the hero's side, so the picture shows a real fight.
        public bool PlayUntil(Effect wanted, int most)
        {
            var hand = new Bot(0.9f, 11);
            for (int i = 0; i < most && duel != null && !duel.Over; i++)
            {
                duel.Fighters[0].Hp = duel.Fighters[0].MaxHp * 0.8f;
                duel.Fighters[0].Mana = duel.Fighters[0].MaxMana;
                // The picture hero is far above the level of these bosses. Keep a boss standing in its last phase, so all its attacks can be seen.
                foreach (Fighter f in duel.Fighters) if (f.Class.Boss && f.Alive) f.Hp = Mathf.Max(f.Hp, f.MaxHp * 0.34f);
                mission.Step(hand.Think(duel, 0));
                bool seen = false;
                foreach (DuelEvent e in duel.Events) if (wanted != Effect.None && e.Effect == wanted && (e.Type == Core.EventType.Cast || e.Type == Core.EventType.Blast)) seen = true;
                AfterTick();
                if (seen || wanted == Effect.None && i > 150) { if (wanted == Effect.None) { fx.Clear(); fx.Sync(duel); hud.Banner("", "", Ui.Gold, 0); } return true; }
            }
            return false;
        }
    }
}
