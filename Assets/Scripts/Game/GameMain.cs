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
        enum Mode { Practice, Train, Mission, Hunt, Wifi, Server }

        static readonly float[] BotSkill = { 0.15f, 0.55f, 1f };

        public static GameMain Instance { get; private set; }
        public readonly Profile Profile = new Profile();
        public Online Online { get; private set; }
        public Store Store { get; private set; }
        public Sounds Sounds { get; private set; }
        public Screens Screens { get; private set; }
        public ServerMatch Server { get; private set; }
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
        NetMatch wifi;
        int difficulty, missionIndex, kills, huntGold, lastBoss = -1, foeLook;
        float clock, tickTime, lastNews, slow;
        string note = "";
        bool heavy;
        PlayerInfo foe;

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
            Screens.ClosePopup();
        }

        PlayerInfo Mine { get { return Profile.Info(HeroName); } }

        public void ShowHero(ClassId id)
        {
            if (state != State.Pages) return;
            if (showcase != null) showcase.Destroy();
            shown = id;
            HeroLook look = Profile.Vocation >= 0 ? HeroLook.Of(Mine) : new HeroLook { Outfit = 0, Wings = 20, Aura = 30, Weapon = 2 };
            showcase = new FighterView(Classes.Get(id), true, look);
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
            var d = new Duel(b, null, Arenas.Court, Duel.NoRing) { AutoEnd = false };
            d.AddUnit(Monsters.Bonewalker, 4, new Power(1.6f, 0.4f), 1, new V2(0, 5));
            Begin(d, null, new Bot(0.3f, 7), "Practice", "Walk with the left thumb. Hold a skill to aim it.");
        }

        public void StartTraining(int level)
        {
            difficulty = level;
            mode = Mode.Train;
            var foeClass = (ClassId)Random.Range(0, 4);
            Progress mine = Profile.Hero;
            var a = new Build { Class = Classes.Get(Profile.Class), Progress = mine, Loadout = Profile.MissionBuild().Loadout };
            var l = new Loadout { A = 0, B = 1, C = 2, Passive = -1 };
            if (mine.Level >= 7) { int first = Random.Range(0, 6); l = new Loadout { A = first, B = (first + 1 + Random.Range(0, 2)) % 6, C = (first + 3 + Random.Range(0, 3)) % 6, Passive = Random.Range(0, 3) }; if (!l.Legal(Classes.Get(foeClass), mine.Level)) l = Loadout.Starter; }
            foeLook = Mathf.Clamp(mine.Level / 8, 0, 4);
            foe = new PlayerInfo { Class = foeClass, Weapon = foeLook, Outfit = Random.Range(0, 4), Wings = 20, Aura = 30, Spells = 60, Title = 70, Level = mine.Level, Name = "Bot" };
            Begin(new Duel(a, new Build { Class = Classes.Get(foeClass), Progress = Progress.Typical(mine.Level), Loadout = l }, Arenas.Court, 0, Seed), null, new Bot(BotSkill[level], Random.Range(1, 1000000)), "Training", "Against " + Classes.Get(foeClass).Name);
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
            Begin(e.Duel, e, null, m.Name, m.Task);
        }

        void Begin(Duel d, Encounter e, Bot b, string title, string text)
        {
            EndFight();
            duel = d;
            mission = e;
            bot = b;
            note = text;
            pedestal.SetActive(false);
            Screens.Open(Page.None);
            bool safe = mode == Mode.Mission && Profile.Restored(missionIndex / 6);
            arena.Build(d.Arena, safe);
            Cosmetic mine = Cosmetics.Get(Mine.Spells), theirs = mode == Mode.Wifi || mode == Mode.Server ? Cosmetics.Get(foe.Spells) : null;
            fx.MyTint = mine != null && mine.Style > 0 ? Color.Lerp(Color.white, Look.Rgb(mine.Tint), 0.75f) : Color.white;
            fx.FoeTint = theirs != null && theirs.Style > 0 ? Color.Lerp(Color.white, Look.Rgb(theirs.Tint), 0.75f) : Color.white;
            hud = new BattleHud(ui, d, mode == Mode.Practice ? d.Fighters[0].Class.Name : HeroName, PauseMenu);
            foreach (Fighter f in d.Fighters) Show(f);
            arena.SetRing(d.Radius);
            input.Reset();
            rig.Jump(Pos(d.Fighters[0]), FoePos());
            clock = 3;
            tickTime = 0;
            slow = 0;
            state = State.Countdown;
            hud.Banner(title, text, Ui.Gold, 3);
            fx.Sync(d);
        }

        FighterView Show(Fighter f)
        {
            FighterView v;
            if (views.TryGetValue(f.Index, out v)) return v;
            HeroLook look = f.Class.Monster ? new HeroLook() : f.Index == 0 && mode != Mode.Practice ? HeroLook.Of(Mine) : f.Index == 0 ? new HeroLook { Weapon = 2, Wings = 20, Aura = 30 } : HeroLook.Of(foe);
            v = new FighterView(f.Class, f.Team == 0, look);
            v.Snap(f);
            views[f.Index] = v;
            return v;
        }

        static Vector3 Pos(Fighter f) { return FighterView.Pos(f.Pos); }
        Vector3 FoePos()
        {
            Fighter e = duel.Enemy(duel.Fighters[0]);
            Vector3 me = Pos(duel.Fighters[0]);
            return e != null && e.Alive ? Pos(e) : me + Vector3.forward * 4;
        }

        // ---------------- network fights ----------------

        public void HostWifi()
        {
            string mine = Link.MyAddress();
            if (mine == "") { Screens.Toast("Turn on Wi-Fi first."); return; }
            StopNet();
            WifiCode = mine.Substring(mine.LastIndexOf('.') + 1);
            wifi = new NetMatch(Link.WifiHost(NetConfig.WifiPort), Mine);
            Screens.Open(Page.Waiting);
        }

        public void JoinWifi(string code)
        {
            string address = Link.AddressFromCode(code, Link.MyAddress());
            if (address == null) { Screens.Toast("That number is not right. Try again."); return; }
            StopNet();
            wifi = new NetMatch(Link.WifiJoin(address, NetConfig.WifiPort), Mine);
            Screens.Open(Page.Waiting);
        }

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
            if (wifi != null) wifi.Link.Close();
            if (Server != null) Server.Close();
            wifi = null;
            Server = null;
            WifiCode = "";
        }

        bool InFight { get { return state == State.Countdown || state == State.Fight; } }

        void PollNet()
        {
            if (wifi != null)
            {
                bool fighting = mode == Mode.Wifi && InFight;
                wifi.Poll(() => { if (mode == Mode.Wifi && InFight) { state = State.Fight; AfterTick(); } });
                if (wifi != null && wifi.HasFoe && !fighting && state != State.Ending && state != State.Result)
                {
                    mode = Mode.Wifi;
                    foe = wifi.Foe;
                    Sounds.Play(Sounds.Horn);
                    Begin(wifi.Duel, null, null, foe.Name, "Wi-Fi duel");
                }
                else if (wifi != null && wifi.Link.State == Link.Status.Closed && state != State.Ending)
                {
                    bool old = wifi.WrongVersion;
                    StopNet();
                    if (fighting || Screens.Now == Page.Waiting) Lost(old ? "The other phone has a different version of the game." : fighting ? "The other player left or the connection was lost." : "Could not connect. Check the number and the Wi-Fi.");
                }
            }
            if (Server == null) return;
            ServerMatch s = Server;
            ServerMatch.Stage before = s.State;
            s.Poll(() => { if (mode == Mode.Server && duel == s.Duel && state != State.Pages) AfterTick(); });
            if (Server != s) return;
            if (s.NewFight)
            {
                s.NewFight = false;
                mode = Mode.Server;
                foe = s.Foe;
                Sounds.Play(Sounds.Horn);
                Begin(s.Duel, null, null, s.Mission != null ? s.Mission.Name : foe.Name, s.Mission != null ? s.Mission.Task : s.Ranked ? "Ranked duel" : "Casual duel");
            }
            else if (s.State == ServerMatch.Stage.Fight && s.Duel != duel && mode == Mode.Server) { duel = s.Duel; }      // came back: the same fight, a new copy
            if (before != ServerMatch.Stage.Found && s.State == ServerMatch.Stage.Found)
            {
                Sounds.Play(Sounds.Horn);
                if (Screens.Now != Page.Waiting) s.Accept();        // found while training: the player asked for this duel
            }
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
            else if (wifi != null) { StopNet(); if (mode == Mode.Wifi && InFight) Lost("The app was in the background, so the duel ended."); }
        }
        void OnApplicationFocus(bool focus) { if (!focus && input != null) input.Reset(); }
        void OnDestroy() { StopNet(); if (Instance == this) Instance = null; }

        bool Networked { get { return mode == Mode.Wifi || mode == Mode.Server; } }

        void PauseMenu()
        {
            if (!InFight || Screens.HasPopup) return;
            input.Reset();
            Mission m = mission != null ? mission.Mission : Server != null ? Server.Mission : null;
            Screens.Pause(m != null ? m.Task : note, mode == Mode.Hunt ? null : m, Networked, Leave);
        }

        void Leave()
        {
            if (mode == Mode.Server && Server != null) { Server.Surrender(); return; }        // the server ends the fight and sends the result
            Page p = mode == Mode.Mission ? Page.World : mode == Mode.Practice ? Page.Create : Page.Arena;
            if (mode == Mode.Wifi) StopNet();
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
            fx.Draw(state == State.Fight && !Frozen);
            arena.Draw(fx.Dust, state == State.Pages ? Vector3.zero : Pos(duel.Fighters[0]));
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
            if (!Screens.HasPopup && InFight && View.Fixed.x == 0) input.Read(duel); else if (Screens.HasPopup) input.Reset();
            if (state == State.Countdown && clock <= 0 && mode != Mode.Server) { state = State.Fight; Sounds.Play(Sounds.Horn, 0.5f); }
            if (mode == Mode.Server && InFight && duel.Time > 0) state = State.Fight;
            if (state == State.Fight && !frozen) Advance();
            if (duel == null) return;
            if (state == State.Ending) { slow -= Time.unscaledDeltaTime; Time.timeScale = Settings.Calm || slow <= 0 ? 1 : 0.35f; if (clock <= 0 && mode != Mode.Server) { Time.timeScale = 1; Finish(); if (duel == null || state == State.Pages) return; } else if (mode == Mode.Server && clock < -8) { StopNet(); Lost("The result did not arrive. Your rating is safe on the server."); return; } }
            if (state == State.Between && clock <= 0) { Fighter me = duel.Fighters[0]; NextBoss(me.Hp + me.MaxHp * 0.5f); return; }

            float alpha = state != State.Fight ? 1 : Guest ? Mathf.Clamp01((Time.time - lastNews) / Duel.Tick) : Mathf.Clamp01(tickTime / Duel.Tick);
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
            rig.Follow(hero, FoePos(), fx.Shake, heavy);
            fx.Shake = 0;
            FieldInfo info = mission != null ? field : mode == Mode.Server && Server != null && Server.Mission != null ? Server.Field : null;
            if (mission != null) field.From(mission);
            arena.ShowMarkers(info, fx.Dust);
            if (InFight && !Screens.HasPopup) aim.Show(input, duel, hero); else aim.Hide();
            string line = mode == Mode.Server && Server != null && Server.Reconnecting ? "Connection lost. Coming back..." : mode == Mode.Hunt ? "Bosses beaten: " + kills + "   Best: " + Profile.HuntBest : note;
            hud.Draw(duel, input, rig.Cam, views, fx, mode == Mode.Hunt || line.StartsWith("Connection") ? null : info, mission != null ? mission.Clock : info != null ? info.Clock : duel.Time, line, mode == Mode.Server && Server != null ? Server.Ping : -1);
        }

        bool Guest { get { return mode == Mode.Server || mode == Mode.Wifi && wifi != null && !wifi.Link.IsHost; } }

        void Advance()
        {
            tickTime += Mathf.Min(Time.deltaTime, 0.1f);
            while (tickTime >= Duel.Tick && state == State.Fight && duel != null)
            {
                tickTime -= Duel.Tick;
                if (mode == Mode.Wifi) { if (wifi == null) break; wifi.Tick(input.Get(duel), AfterTick); }
                else if (mode == Mode.Server) { if (Server == null || duel.Over) break; Server.Send(input.Get(duel)); }
                else if (mission != null) { mission.Step(input.Get(duel)); AfterTick(); }
                else
                {
                    Command mine = input.Get(duel);
                    for (int i = 1; i < duel.Fighters.Count; i++) duel.Fighters[i].Input = bot.Think(duel, duel.Fighters[i]);
                    duel.Fighters[0].Input = mine;
                    duel.Step();
                    if (mode == Mode.Practice) KeepPracticing();
                    AfterTick();
                }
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
            if (duel.Fighters.Count < 2) duel.AddUnit(Random.value < 0.5f ? Monsters.Bonewalker : Monsters.BoneMage, 4, new Power(1.6f, 0.4f), 1, new V2(Random.Range(-4f, 4f), 5));
        }

        // Shows one new moment of the fight, whether it was calculated here or came over the network.
        void AfterTick()
        {
            if (duel == null || hud == null) return;
            lastNews = Time.time;
            foreach (Fighter f in duel.Fighters) Show(f).AfterTick(f);
            foreach (DuelEvent e in duel.Events) Show(e);
            fx.Sync(duel);
            arena.SetRing(duel.Radius);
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
            bool hero = e.Fighter == 0, mine = f != null && f.Team == 0;
            switch (e.Type)
            {
                case Core.EventType.Swing: if (v != null) v.Swing(false, f.Moving); Sounds.Play(Sounds.Swing, 0.4f); break;
                case Core.EventType.Shoot: if (v != null) v.Swing(true, f.Moving); Sounds.Play(Sounds.Shoot, 0.35f); break;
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
                    Fighter by = duel.Enemy(f);
                    if (v != null) v.Hurt(by != null ? (pos - Pos(by)).normalized : Vector3.zero, share);
                    if (e.Amount >= 0.5f) fx.Say(pos, Mathf.CeilToInt(e.Amount).ToString(), hero ? new Color(1f, 0.45f, 0.4f) : mine ? new Color(1f, 0.7f, 0.6f) : new Color(1f, 0.93f, 0.6f), 0.75f + Mathf.Min(0.7f, share * 4));
                    fx.Hit(pos, share, hero, f.Shield > 0 || f.Has(Status.Fortress));
                    Sounds.Play(Sounds.Hit, 0.35f + Mathf.Min(0.4f, share * 3));
                    if (hero) hud.HeroHurt(share);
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
                    break;
            }
        }

        static string BossLine(ClassInfo c) { int i = Array.IndexOf(Monsters.Bosses, c); return i >= 0 ? "\"" + Story.BossIntro[i] + "\"" : ""; }

        // ---------------- results ----------------

        void Finish()
        {
            if (mode == Mode.Practice) { ToPages(Page.Create); return; }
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
            else
            {
                bool real = mode == Mode.Wifi;
                r.Xp = real ? (won ? 60 : 20) : won ? 30 + 15 * difficulty : 12;
                r.Gold = real ? (won ? 40 : 10) : won ? 10 + 5 * difficulty : 3;
                Profile.Pay(r);
                if (real) { if (won) { Profile.PvpWins++; Profile.Stats[(int)Stat.Duels]++; } else if (duel.Winner == 1) Profile.PvpLosses++; StopNet(); }
            }
            Profile.Count(me, beaten);
            int first = won && mode != Mode.Train ? Profile.FirstWin() : 0;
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
            else if (mode == Mode.Hunt) { o.Again = "Hunt again"; o.Next = StartHunt; }
            else if (mode == Mode.Wifi) { o.Again = "New opponent"; o.Next = () => ToPages(Page.Arena); }
            else { o.Again = "Fight again"; o.Next = () => StartTraining(difficulty); }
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

        void FinishServer(ServerMatch s)
        {
            Js j = s.Result;
            bool won = j["won"].Bool, draw = j["draw"].Bool;
            var o = new Screens.Outcome { Good = won, Title = won ? "Victory" : draw ? "Draw" : "Defeat", Again = s.Mission == null ? "New opponent" : "Try again" };
            string kind = s.Mode, argument = kind == "trial" ? Array.IndexOf(Season.Trials, s.Mission).ToString() : "";
            if (s.Mission == null)
            {
                int change = j["change"].Int;
                if (j["mode"].Str == "ranked") o.Text = "Rating " + j["rating"].Int + "  (" + (change >= 0 ? "+" : "") + change + ")\n" + Scoring.Divisions[Scoring.Division(j["rating"].Int)] + "\n";
                if (j["reason"].Str == "left") o.Text += won ? "The other player left." : "You were away too long.";
                else if (j["reason"].Str == "surrender" && won) o.Text += "The other player gave up.";
                if (won) { Profile.PvpWins++; Profile.Stats[(int)Stat.Duels]++; } else if (!draw) Profile.PvpLosses++;
            }
            else if (kind == "hunt") { o.Title = "Hunt over"; o.Text = "Bosses beaten: " + j["kills"].Int + "\nYour best hunt of the week counts for the ranking."; }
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
            Page back = s.Mission == null ? Page.Arena : Page.Season;
            o.Next = () => { ToPages(back); if (kind == "ranked" || kind == "casual" || kind == "trial" || kind == "hunt") StartServer(kind, argument); };
            o.Lobby = () => ToPages(back);
            End(o);
        }

        static float Share(Progress p) { return p.Level >= Progress.MaxLevel ? 1 : p.Xp / (float)p.XpForNext; }

        string NewAt(int from, int to)
        {
            ClassInfo c = Classes.Get(Profile.Class);
            foreach (Ability a in c.Abilities) if (a.Unlock > from && a.Unlock <= to) return "New skill: " + a.Name;
            if (c.Ultimate.Unlock > from && c.Ultimate.Unlock <= to) return "Your ultimate is ready: " + c.Ultimate.Name;
            if (Classes.PassiveLevel > from && Classes.PassiveLevel <= to) return "Choose a passive skill";
            foreach (int t in new[] { Classes.TalentLevel, Classes.Talent2Level, Classes.FocusLevel }) if (t > from && t <= to) return "A new talent choice is open";
            foreach (int t in new[] { 5, 10, 20, 35, 50 }) if (t > from && t <= to) return "Better equipment is open in the shop";
            return "More health, mana and damage";
        }

        string Hint()
        {
            string[] all = { "Dodge passes through shockwaves.", "Red shapes fill up before they strike. Leave them in time.", "Lure charging enemies into stone to crack their armour.", "Hold a skill to aim it yourself.", "Train skills with dust and upgrade gear with iron.", "Stay out of sight behind cover while your skills recover." };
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
                case "lobby": ToPages(Page.Lobby); break;
                case "world": Screens.Select(Profile.Next); ToPages(Page.World); break;
                case "skills": Screens.HeroTab(0); ToPages(Page.Hero); break;
                case "equipment": Screens.HeroTab(1); ToPages(Page.Hero); break;
                case "looks": Screens.HeroTab(3); ToPages(Page.Hero); break;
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
                default: PoseFight(int.Parse(name.Substring(name.LastIndexOf('-') + 1))); break;
            }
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
                if (seen || wanted == Effect.None && i > 150) return true;
            }
            return false;
        }
    }
}
