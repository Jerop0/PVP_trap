using System;
using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // Starts by itself in any scene and connects everything: saves, screens, fights and the server.
    public partial class GameMain : MonoBehaviour
    {
        enum State { Pages, Fight, Result }

        public static GameMain Instance { get; private set; }
        public readonly Profile Profile = new Profile();
        public Online Online { get; private set; }
        public Store Store { get; private set; }
        public Sounds Sounds { get; private set; }
        public Screens Screens { get; private set; }
        public ServerMatch Server { get; private set; }
        public string PlayerName { get { return PlayerPrefs.GetString("name", "Soldier"); } }

        Controls input; Effects fx; MapView map; CameraRig rig; Ui ui; Hud hud;
        FightView view; Training training; Guest guest;
        SoldierView showcase; PlayerInfo showing;
        State state; float tickTime, over; string dance;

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
            rig = new CameraRig(cam); input = new Controls(); map = new MapView(); fx = new Effects(); Sounds = new Sounds(gameObject);
            gameObject.AddComponent<MainThread>();

            Load();
            Online = gameObject.AddComponent<Online>(); Online.Profile = Profile; Online.SaveLocal = SaveLocal;
            Store = new Store(Online);
            ui = new Ui { Click = () => Sounds.Play(Sounds.Click, 0.5f) };
            Screens = new Screens(this, ui);
            Online.Changed += () => { if (state == State.Pages) Screens.Refresh(); };
            Online.Rewarded = t => Screens.Toast(Words.T("Received") + ": " + t);
            Store.Changed = () => { if (state == State.Pages && Screens.Now == Page.Shop) Screens.Refresh(); };
            ToPages(Page.Lobby);
            Online.Connect();
        }

        // ---------------- saving ----------------

        public static int Today { get { return (int)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalDays; } }
        void Load() { Profile.Load(PlayerPrefs.GetInt); Profile.NewDay(Today); SaveLocal(); }
        void SaveLocal() { Profile.Save(PlayerPrefs.SetInt); PlayerPrefs.Save(); }
        public void Save() { SaveLocal(); Online.SaveSoon(); }
        public PlayerInfo Mine { get { return Profile.Info(PlayerName); } }

        // ---------------- pages ----------------

        public void ToPages(Page p)
        {
            EndFight();
            state = State.Pages;
            Profile.NewDay(Today);
            map.Build(Maps.Get(3));
            Show(Mine);
            Screens.Open(p);
        }

        // For the automatic pictures.
        public Ui Interface { get { return ui; } }
        public Camera Cam { get { return rig.Cam; } }

        void EndFight()
        {
            if (hud != null) { hud.Destroy(); hud = null; }
            if (view != null) { view.Destroy(); view = null; }
            fx.Clear(); input.Reset(); training = null; guest = null; scene = null; tickTime = over = 0;
            Cursor.lockState = CursorLockMode.None;
            Screens.ClosePopup();
        }

        // The soldier in the lobby, also with things that are only being looked at.
        public void Show(PlayerInfo p, string withDance = null)
        {
            if (state != State.Pages) return;
            dance = withDance;
            if (showcase != null && p.Equals(showing)) return;
            if (showcase != null) showcase.Destroy();
            showing = p; showcase = new SoldierView(p); showHeld = 0;
        }
        public void ShowSlot(int slot) { showHeld = slot; }
        int showHeld; float turn, turnGoal;
        public void Turn(float degrees) { turnGoal += degrees; }

        static readonly Vector3 stagePos = new Vector3(0, 0, -3);
        void DrawPages(float dt)
        {
            Page p = Screens.Now; Vector3 at = Stage;
            float side = Screens.Side; bool near = p == Page.Weapons || p == Page.Soldiers;
            turn = Mathf.Lerp(turn, turnGoal, 1 - Mathf.Exp(-8 * dt));
            if (showcase != null)
            {
                bool on = Screens.ShowSoldier; if (showcase.Root.gameObject.activeSelf != on) showcase.Root.gameObject.SetActive(on);
                if (on) { showcase.Root.position = at; showcase.Root.rotation = Quaternion.Euler(0, StageYaw + 180 + turn + Mathf.Sin(Time.time * 0.5f) * 5, 0); showcase.Pose(showHeld, dt, dance); }
            }
            Vector3 back = Quaternion.Euler(0, StageYaw, 0) * Vector3.back, right = Quaternion.Euler(0, StageYaw, 0) * Vector3.right; float d = near ? 3.1f : 3.7f;
            Vector3 eye = at + back * d + Vector3.up * 1.42f, look = at + Vector3.up * (near ? 1.05f : 1.0f) + right * side * d * 0.34f;
            rig.Look(eye + right * side * d * 0.34f, look, 42);
            map.Draw(eye);
        }
        static readonly Vector3 Stage = new Vector3(4.2f, 0, -13.5f); const float StageYaw = 40;

        // ---------------- fights ----------------

        // keep: the search for players goes on meanwhile
        public void StartTraining(int drill, bool keep = false)
        {
            if (!keep) StopNet(); EndFight();
            training = new Training(Mine);
            Begin(new FightView(training.Fight, null, 0, TrainingPeople(training), null, training, fx, Sounds, input, rig, map));
            Drill(drill);
        }

        static List<PlayerInfo> TrainingPeople(Training t)
        {
            var l = new List<PlayerInfo>();
            foreach (Soldier s in t.Fight.Soldiers) { PlayerInfo p = PlayerInfo.Plain(s.Name, s.Man.Id); for (int i = 0; i < 4; i++) p.Arms[i] = s.Arms[i]; if (s.Index > 0) p.Outfit = 106; l.Add(p); }
            l[0] = Instance.Mine;
            return l;
        }

        public void Drill(int n)
        {
            if (training == null) return;
            if (n < 0) training.Reset(); else training.Start(n);
            fx.Clear(); input.Face(0, 0);
            bool first = n < 0 && Profile.Stats[(int)Stat.Matches] + Profile.Stats[(int)Stat.Drills] == 0;
            string help = Application.isMobilePlatform ? "Left thumb walks, right thumb looks around. Hold the red button to shoot." : "WASD walks, the mouse looks and shoots. C kneels, X lies down, space jumps.";
            hud.Announce(n < 0 ? "Training ground" : Training.Drills[n].Name, first ? help : n < 0 ? "Try every weapon, skill and boost. Targets never shoot back." : Training.Drills[n].Text, n < 0 ? "target" : Training.Drills[n].Icon, Ui.Gold, first ? 8 : 3.5f);
        }

        void BeginGuest(Guest g)
        {
            bool returning = view != null && view.Guest != null && state == State.Fight;
            EndFight(); guest = g;
            Begin(new FightView(g.Fight, g.Info, g.Me, g.Roster, g, null, fx, Sounds, input, rig, map));
            if (!returning) Sounds.Play(Sounds.Horn);
        }

        void Begin(FightView v)
        {
            state = State.Fight; view = v;
            if (showcase != null) { showcase.Destroy(); showcase = null; }
            Screens.Open(Page.None);
            map.Build(v.Fight.Map);
            hud = new Hud(ui, v, input) { Pause = PauseMenu, Board = OpenBoard, Drill = Drill };
            v.Hud = hud;
            input.Face(v.Self.Yaw * Mathf.Rad2Deg, 0);
        }

        public void StartServer(string kind, string argument)
        {
            if (!Online.SignedIn) { Screens.NoServer(); return; }
            if (Online.NeedsName) { Screens.AskName(() => StartServer(kind, argument)); return; }
            StopNet();
            Server = new ServerMatch(Online, kind, argument, Mine);
            Screens.Open(Page.Waiting);
        }
        public void CancelSearch() { StopNet(); }
        void StopNet() { if (Server != null) Server.Close(); Server = null; }

        void PollNet()
        {
            if (Server == null) return;
            ServerMatch s = Server; s.Poll();
            if (Server != s) return;
            if (s.NewFight) { s.NewFight = false; BeginGuest(s.Guest); }
            if (s.State == ServerMatch.Stage.Done && state == State.Fight && guest != null) { over += Time.unscaledDeltaTime; if (over > 2.5f || s.Result["left"].Bool) FinishServer(s); }       // a moment to see the end
            else if (s.State == ServerMatch.Stage.Failed) { string why = s.Error; bool here = Screens.Now == Page.Waiting || state == State.Fight && guest != null; StopNet(); if (here) { ToPages(Page.Play); Screens.Tell("Connection", why); } else Screens.Toast(why); }
        }

        void FinishServer(ServerMatch s)
        {
            Js r = s.Result; ModeDef mode = guest.Info.Mode; Soldier me = view.Self; bool left = r["left"].Bool;
            var t = new Tally { Kills = r["kills"].Int, Deaths = r["deaths"].Int, Assists = r["assists"].Int, Headshots = r["headshots"].Int, Knife = r["knife"].Int, Nade = r["nade"].Int, Sniper = r["sniper"].Int, Pistol = r["pistol"].Int, Damage = r["damage"].Int, Captures = r["captures"].Int, Bombs = r["bombs"].Int, Streak = r["streak"].Int, Points = r["points"].Int, Seconds = (float)r["seconds"].Num };
            Reward gain = Profile.Finish(mode, (float)r["score"].Num, t, left, Today); Save();
            List<BoardRow> rows = BoardRow.Of(guest.Fight, guest.Info, guest.Roster, guest.Me); int own = view.Team;
            StopNet(); EndFight(); state = State.Result;
            map.Build(Maps.Get(3)); rig.Look(Stage + new Vector3(-6, 3, -6), Stage + Vector3.up, 50);
            Online.Refresh(); if (left) Online.RefreshSoon(4);         // the server books a match that was left a moment later
            Screens.ShowResult(mode, r, t, gain, rows, own);
        }

        public class BoardRow
        {
            public string Name; public int Team, Kills, Deaths, Assists, Points, Man; public bool Me, Gone;
            public static List<BoardRow> Of(Fight f, MatchInfo info, List<PlayerInfo> people, int me)
            {
                var l = new List<BoardRow>();
                foreach (Soldier s in f.Soldiers) l.Add(new BoardRow { Name = s.Name, Team = info.Mode.TwoSides ? s.Team : 0, Kills = s.Kills, Deaths = s.Deaths, Assists = s.Assists, Points = s.Points, Me = s.Index == me, Gone = s.Gone, Man = people[s.Index].Man });
                l.Sort((a, b) => b.Points != a.Points ? b.Points.CompareTo(a.Points) : b.Kills.CompareTo(a.Kills));
                return l;
            }
        }

        void PauseMenu() { if (state != State.Fight || Screens.HasPopup) return; input.Reset(); Cursor.lockState = CursorLockMode.None; Screens.Pause(training != null ? "The targets wait." : "The match goes on. Leaving counts as a defeat.", Leave); }
        void OpenBoard() { if (state != State.Fight || guest == null || Screens.HasPopup) return; input.Reset(); Cursor.lockState = CursorLockMode.None; Screens.Board(guest.Info, BoardRow.Of(guest.Fight, guest.Info, guest.Roster, guest.Me), view.Team); }
        void Leave() { if (Server != null && guest != null) { Server.Surrender(); return; } ToPages(Server != null ? Page.Waiting : Page.Training); }

        void OnApplicationPause(bool paused) { if (input != null) input.Reset(); if (paused) SaveLocal(); }
        void OnApplicationFocus(bool focus) { if (!focus && input != null) input.Reset(); }
        void OnDestroy() { StopNet(); if (Instance == this) Instance = null; }

        // ---------------- every frame ----------------

        void Update()
        {
            float dt = Mathf.Min(0.1f, Time.deltaTime);
            ui.Fit();
            Settings.Watch(Time.unscaledDeltaTime);
            if (View.Fixed.x == 0 && Input.GetKeyDown(KeyCode.Escape)) Back();     // also the Android back button
            PollNet();
            Screens.Tick();
            if (state == State.Fight) DrawFight(dt); else if (state == State.Pages) DrawPages(dt);
            fx.Draw(dt);
        }

        void Back()
        {
            if (state == State.Result) { ToPages(Page.Play); return; }
            if (state == State.Fight) { if (Screens.HasPopup) Screens.ClosePopup(); else PauseMenu(); return; }
            if (!Screens.GoBack()) Screens.Ask("Leave Rune Trap?", "Your progress is saved.", "Leave", Application.Quit);
        }

        void DrawFight(float dt)
        {
            bool popup = Screens.HasPopup, still = popup && training != null; Soldier me = view.Self;
            if (!popup && View.Fixed.x == 0) { if (!Application.isMobilePlatform && Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0) && !ui.Over) Cursor.lockState = CursorLockMode.Locked; input.Read(view.Fight, me, view.Target >= 0, dt); }
            else { input.Layout(); if (popup) input.Reset(); }
            if (!still) tickTime += dt;
            for (int n = 0; tickTime >= Fight.Tick && n < 4; n++) { tickTime -= Fight.Tick; if (SceneTick()) continue; Tick(Scripted ?? input.Get(me, view.Target >= 0)); if (view == null) return; }
            if (tickTime > Fight.Tick) tickTime = 0;
            view.Draw(Mathf.Clamp01(tickTime / Fight.Tick), still ? 0 : dt);
            hud.Draw(dt, rig, view.Target >= 0, Server != null ? Server.Ping : -1, Server != null ? Server.Offline : 0);
        }
        public Command? Scripted;               // the automatic pictures play by themselves

        void Tick(Command c)
        {
            view.Before();
            if (training != null)
            {
                training.Step(c);
                view.After();
                if (training.Finished) FinishDrill();
            }
            else if (Server != null && Server.Guest == guest) { Server.Tick(c); view.After(); }
            else if (guest != null) { guest.Tick(c); view.After(); }
        }

        void FinishDrill()
        {
            int n = training.Drill, points = training.Points, before = Profile.Best[n];
            Reward r = Profile.FinishDrill(n, points); Save();
            training.Reset(); input.Face(0, 0); input.Reset();
            Screens.DrillDone(n, points, before, r, () => Drill(n));
            Sounds.Play(points > before ? Sounds.Win : Sounds.Capture);
        }
    }
}
