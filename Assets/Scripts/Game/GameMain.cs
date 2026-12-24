using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // Starts by itself in any scene: camera, light, arena, menu and matches are all created here.
    public class GameMain : MonoBehaviour
    {
        enum State { Choose, Menu, Train, Missions, Pvp, Hero, Shop, Countdown, Fight, Between, Result }
        enum Mode { Train, Mission, Hunt, Pvp }

        static readonly float[] BotSkill = { 0.15f, 0.55f, 1f };
        static readonly Color Blue = new Color(0.3f, 0.6f, 1f), Red = new Color(1f, 0.3f, 0.3f);

        readonly Profile profile = new Profile();
        readonly FighterView[] views = new FighterView[2];
        readonly Controls input = new Controls();
        readonly Effects fx = new Effects();
        readonly Hud hud = new Hud();
        ClassId pick;
        int difficulty, missionIndex, kills, huntGold, lastBoss = -1;
        Mode mode;
        State state;
        Duel duel;
        Bot bot;
        NetMatch net;               // not null while looking for a player or fighting one
        string wifiCode = "", pvpError = "";
        ArenaView arena;
        FighterView showcase;
        ClassId shown;
        Camera cam;
        Sounds sounds;
        float clock, tickTime, shake;
        string details = "", note = "", title = "", again = "", message = "";
        float messageTime;
        bool good;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var g = new GameObject("RuneTrap");
            DontDestroyOnLoad(g);
            g.AddComponent<GameMain>();
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            cam = Camera.main;
            if (cam == null) cam = new GameObject("Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.06f, 0.1f);
            cam.fieldOfView = 42;

            Light sun = FindAnyObjectByType<Light>();
            if (sun == null) sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(52, -35, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.52f, 0.56f, 0.68f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 17f;
            RenderSettings.fogEndDistance = 46f;
            RenderSettings.fogColor = new Color(0.21f,0.25f,0.39f);
            var rim = new GameObject("Twilight").AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = new Color(0.44f,0.68f,1f);
            rim.intensity = 0.68f;
            rim.transform.rotation = Quaternion.Euler(24,147,0);
            QualitySettings.shadowDistance = 45;

            sounds = new Sounds(gameObject);
            profile.Load(PlayerPrefs.GetInt);
            pick = (ClassId)(profile.Vocation >= 0 ? profile.Vocation : Mathf.Clamp(PlayerPrefs.GetInt("class", 0),0,3));
            arena = new ArenaView(new Duel(ClassId.Guardian, new Progress(), ClassId.Hunter, new Progress()));
            ToMenu();
        }

        // ---------------- flow ----------------

        void ToMenu()
        {
            if (mode == Mode.Pvp && state > State.Shop) StopNet();     // leaving a real match
            EndMatch();
            state = profile.Vocation < 0 ? State.Choose : State.Menu;
            arena.SetRing(Duel.StartRadius);
        }

        void EndMatch()
        {
            for (int i = 0; i < 2; i++) { if (views[i] != null) views[i].Destroy(); views[i] = null; }
            if (showcase != null) { showcase.Destroy(); showcase = null; }
            fx.Clear();
        }

        FighterView HeroView(ClassId c)
        {
            return new FighterView(Classes.Get(c), Blue,
                Shop.Weapons[(int)c][profile.Worn(c, ShopKind.Weapon)].Show,
                Shop.Outfits[profile.Worn(c, ShopKind.Outfit)].Tint);
        }

        // Fair duel against a bot of your level. Later this is also the waiting room for online players.
        void StartTraining()
        {
            mode = Mode.Train;
            var foe = (ClassId)Random.Range(0, 4);
            Progress mine = profile.Heroes[(int)pick];
            Begin(new Duel(pick, mine, foe, Progress.Typical(mine.Level)), new Bot(BotSkill[difficulty], Random.Range(1, 1000000)),
                new FighterView(Classes.Get(foe), Red, Shop.Weapons[(int)foe][2].Show, 0xFFFFFF), "Training: " + Classes.Get(foe).Name);
        }

        void StartMission(int index)
        {
            StopNet();
            if (!profile.Open(index)) return;
            mode = Mode.Mission;
            missionIndex = index;
            BeginMonster(Missions.All[index], -1);
        }

        void StartHunt()
        {
            StopNet();
            mode = Mode.Hunt;
            kills = huntGold = 0;
            NextBoss(-1);
        }

        void NextBoss(float health)
        {
            int boss = Random.Range(0, 4);
            if (boss == lastBoss) boss = (boss + 1 + Random.Range(0, 3)) % 4;      // never the same twice in a row
            lastBoss = boss;
            BeginMonster(Missions.Hunt(kills, profile.Heroes[(int)pick].Level, boss), health);
        }

        void BeginMonster(Mission m, float health)
        {
            var d = new Duel(Classes.Get(pick), profile.Heroes[(int)pick], profile.PowerOf(pick), m.Enemy, Progress.Typical(m.Level), m.Power, Missions.RingDelay);
            if (health > 0) d.Fighters[0].Hp = Mathf.Min(health, d.Fighters[0].MaxHp);
            Begin(d, new Bot(m.BotSkill, Random.Range(1, 1000000)), new FighterView(m.Enemy, Red, null, 0), (m.Boss >= 0 ? "BOSS: " : "") + m.Name);
        }

        void Begin(Duel d, Bot b, FighterView enemy, string name)
        {
            EndMatch();
            if (profile.Vocation != (int)pick) { ToMenu(); return; }
            duel = d;
            bot = b;
            title = name;
            note = mode == Mode.Hunt ? "Bosses beaten: " + kills + "   Best: " + profile.HuntBest : mode == Mode.Mission ? "Mission " + (missionIndex + 1) : mode == Mode.Pvp ? "PvP" : "Training";
            hud.EnemyTag = mode == Mode.Pvp ? "Rival " : "Bot ";
            views[0] = HeroView(pick);
            views[1] = enemy;
            for (int i = 0; i < 2; i++) views[i].Snap(duel.Fighters[i]);
            arena.SetRing(duel.Radius);
            input.Reset();
            clock = 3.6f;
            tickTime = 0;
            state = State.Countdown;
        }

        // ---------------- pvp ----------------

        void Search(Link link, string codeForFriend)
        {
            StopNet();
            pvpError = "";
            wifiCode = codeForFriend;
            net = new NetMatch(link, new PlayerInfo { Class = pick, Weapon = profile.Worn(pick, ShopKind.Weapon), Outfit = profile.Worn(pick, ShopKind.Outfit) });
        }

        void StopNet()
        {
            if (net != null) net.Link.Close();
            net = null;
        }

        void PollNet()
        {
            if (net == null) return;
            bool fighting = mode == Mode.Pvp && (state == State.Countdown || state == State.Fight);
            net.Poll(() =>
            {
                if (mode != Mode.Pvp || state > State.Fight || state < State.Countdown) return;
                state = State.Fight;
                AfterTick();
            });
            if (net == null) return;
            if (net.HasFoe && !fighting) { StartPvp(); return; }
            if (net.Link.State != Link.Status.Closed) return;
            net = null;
            if (fighting) Lost();
            else pvpError = "Could not connect. Check the code and the Wi-Fi, then try again.";
        }

        void Lost()
        {
            EndMatch();
            state = State.Pvp;
            pvpError = "The other player left or the connection was lost.";
        }

        void StartPvp()
        {
            pick = net.Mine.Class;
            mode = Mode.Pvp;
            Begin(net.Duel, null, new FighterView(Classes.Get(net.Foe.Class), Red,
                Shop.Weapons[(int)net.Foe.Class][net.Foe.Weapon].Show, Shop.Outfits[net.Foe.Outfit].Tint), "PLAYER FOUND: " + Classes.Get(net.Foe.Class).Name);
            sounds.Play(sounds.Win);
        }

        // Android closes connections of apps in the background, so leave cleanly.
        void OnApplicationPause(bool paused)
        {
            if (paused) input.Reset();
            if (!paused || net == null) return;
            StopNet();
            if (mode == Mode.Pvp && (state == State.Countdown || state == State.Fight)) Lost();
        }

        void OnDestroy() { StopNet(); }

        // ---------------- rewards ----------------

        void Finish()
        {
            Fighter me = duel.Fighters[0];
            bool won = duel.Winner == 0;
            int gold, xp, trophies = profile.TrophyCount;
            if (mode == Mode.Train)
            {
                xp = won ? 30 + 15 * difficulty : 12;
                gold = won ? 10 + 5 * difficulty : 3;
                profile.Gold += gold;
            }
            else if (mode == Mode.Pvp)
            {
                xp = won ? 60 : 20;
                gold = won ? 40 : 10;
                profile.Gold += gold;
                if (won) profile.PvpWins++; else if (duel.Winner == 1) profile.PvpLosses++;
                StopNet();      // sends the last message first
            }
            else if (mode == Mode.Mission)
            {
                xp = won ? Missions.All[missionIndex].Xp : 12 + 2 * missionIndex;
                gold = profile.FinishMission(missionIndex, won, (duel.Time <= 45 ? 2 : 0) | (me.Hp >= 0.5f * me.MaxHp ? 4 : 0));
            }
            else
            {
                Mission m = Missions.Hunt(kills, me.Progress.Level, lastBoss);
                xp = won ? m.Xp : 12;
                gold = won ? m.Gold : 0;
                profile.Gold += gold;
                huntGold += gold;
                if (won) { kills++; profile.Trophies |= 1 << lastBoss; }
                profile.HuntBest = Mathf.Max(profile.HuntBest, kills);
            }

            Progress p = profile.Heroes[(int)pick];
            int weapon = p.WeaponSkill, magic = p.MagicSkill;
            int levels = p.AddXp(xp);
            p.Train(me.WeaponHits, me.SpellCasts);
            Save();

            details = mode == Mode.Hunt && !won ? "Bosses beaten: " + kills + "\nTotal gold: " + huntGold : "+" + gold + " gold    +" + xp + " XP";
            if (mode == Mode.Mission && won) details += "\nMastery  " + Profile.Count(profile.Stars[missionIndex]) + " / 3";
            if (profile.TrophyCount > trophies) details += "\nBoss trophy! +3% damage and health in missions";
            if (levels > 0) details += "\nLevel up! You are now level " + p.Level;
            if (p.WeaponSkill > weapon) details += "\nWeapon skill rose to " + p.WeaponSkill;
            if (p.MagicSkill > magic) details += "\nMagic skill rose to " + p.MagicSkill;

            good = won;
            again = mode == Mode.Hunt ? "Hunt again" : mode == Mode.Mission && won && missionIndex < 23 ? "Next mission" : mode == Mode.Pvp ? "New opponent" : "Fight again";
            title = mode == Mode.Hunt ? "HUNT OVER" : won ? "VICTORY" : duel.Winner == 1 ? "DEFEAT" : "DRAW";
            sounds.Play(won ? sounds.Win : sounds.Lose);
            if (duel.Winner >= 0) views[duel.Winner].Cheer();
            state = mode == Mode.Hunt && won ? State.Between : State.Result;
            clock = state == State.Between ? 2.5f : 1.2f;
        }

        void Again()
        {
            if (mode == Mode.Train) StartTraining();
            else if (mode == Mode.Hunt) StartHunt();
            else if (mode == Mode.Pvp) { EndMatch(); hud.ResetPvp(); state = State.Pvp; }
            else StartMission(good && missionIndex < 23 ? profile.Next : missionIndex);
        }

        // ---------------- every frame ----------------

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))      // also the Android back button
            {
                if (state == State.Menu || state == State.Choose) Application.Quit(); else ToMenu();
                return;
            }
            PollNet();
            if (state <= State.Shop) { Showcase(); return; }

            clock -= Time.deltaTime;
            input.Read();
            if (state == State.Countdown && clock <= 0) state = State.Fight;
            if (state == State.Fight)
            {
                tickTime += Mathf.Min(Time.deltaTime, 0.1f);
                while (tickTime >= Duel.Tick && state == State.Fight)
                {
                    tickTime -= Duel.Tick;
                    if (mode == Mode.Pvp)
                    {
                        if (net == null) break;
                        net.Tick(input.Get(duel), AfterTick);
                    }
                    else
                    {
                        duel.Step(input.Get(duel), bot.Think(duel, 1));
                        AfterTick();
                    }
                }
            }
            if (state == State.Between && clock <= 0)
            {
                Fighter me = duel.Fighters[0];
                NextBoss(me.Hp + me.MaxHp * 0.5f);      // half your health back between bosses
                return;
            }
            float alpha = state != State.Fight ? 1 : guest ? Mathf.Clamp01((Time.time - lastNews) / Duel.Tick) : tickTime / Duel.Tick;
            for (int i = 0; i < 2; i++) views[i].Draw(duel.Fighters[i], alpha);
            if (state != State.Countdown) fx.Draw(state == State.Fight);
            MoveCamera();
        }

        bool guest { get { return mode == Mode.Pvp && net != null && !net.Link.IsHost; } }
        float lastNews;

        // Shows one new moment of the fight, whether it was calculated here or came from the other phone.
        void AfterTick()
        {
            lastNews = Time.time;
            for (int i = 0; i < 2; i++) views[i].AfterTick(duel.Fighters[i]);
            foreach (DuelEvent e in duel.Events) Show(e);
            fx.Sync(duel);
            arena.SetRing(duel.Radius);
            if (duel.Over) Finish();
        }

        void Showcase()
        {
            if (showcase == null || shown != pick)
            {
                if (showcase != null) showcase.Destroy();
                shown = pick;
                showcase = HeroView(pick);
            }
            showcase.Root.rotation = Quaternion.Euler(0, 180 + Mathf.Sin(Time.time * 0.7f) * 35, 0);
            bool shop = state == State.Menu || state == State.Choose || state == State.Shop || state == State.Hero;      // hero stands on the left
            cam.transform.position = shop ? new Vector3(1.9f, 1.3f, -5.4f) : new Vector3(0, 1.7f, -7.2f);
            cam.transform.rotation = Quaternion.Euler(shop ? 4 : 14, 0, 0);
        }

        void MoveCamera()
        {
            Vector3 a = views[0].Root.position, b = views[1].Root.position;
            float gap = (a - b).magnitude;
            Vector3 focus = Vector3.Lerp(a, b, 0.4f);
            float back = Mathf.Lerp(12.5f, 19f, Mathf.InverseLerp(4, 15, gap));
            Quaternion angle = Quaternion.Euler(56, 0, 0);
            Vector3 goal = focus - angle * Vector3.forward * back;
            shake = Mathf.Max(0, shake - Time.deltaTime * 1.5f);
            cam.transform.rotation = angle;
            cam.transform.position = Vector3.Lerp(cam.transform.position, goal, 1 - Mathf.Exp(-6 * Time.deltaTime)) + Random.insideUnitSphere * (shake * 0.25f);
        }

        void Show(DuelEvent e)
        {
            FighterView v = views[e.Fighter];
            Vector3 pos = FighterView.Pos(e.Pos);
            switch (e.Type)
            {
                case Core.EventType.Swing: v.Swing(false); sounds.Play(sounds.Swing, 0.4f); break;
                case Core.EventType.Shoot: v.Swing(true); sounds.Play(sounds.Shoot, 0.35f); break;
                case Core.EventType.Cast:
                    v.Cast(e.Effect);
                    sounds.Play(sounds.Cast, 0.5f);
                    if (e.Effect == Effect.Whirl) fx.Burst(pos + Vector3.up * 0.8f, 5.2f, Effects.ColorOf(e.Effect));
                    else if (e.Effect == Effect.Gust) fx.Burst(pos + Vector3.up * 0.8f, 4f, Effects.ColorOf(e.Effect));
                    break;
                case Core.EventType.Hit:
                    v.Hurt();
                    fx.Say(pos, Mathf.CeilToInt(e.Amount).ToString(), e.Fighter == 0 ? new Color(1f, 0.45f, 0.4f) : new Color(1f, 0.92f, 0.5f));
                    sounds.Play(sounds.Hit, 0.6f);
                    if (e.Amount > 25) shake = 0.6f;
                    break;
                case Core.EventType.Heal:
                    fx.Say(pos, "+" + Mathf.CeilToInt(e.Amount), Effects.ColorOf(Effect.Heal));
                    fx.Burst(pos + Vector3.up, 2.6f, Effects.ColorOf(Effect.Heal), 0.5f);
                    sounds.Play(sounds.Heal);
                    break;
                case Core.EventType.Blast:
                    fx.Burst(pos + Vector3.up * 0.4f, e.Amount * 2, Effects.ColorOf(e.Effect), 0.45f);
                    sounds.Play(sounds.Blast);
                    break;
                case Core.EventType.Snared: fx.Say(pos, "Snared!", Effects.ColorOf(Effect.Snare)); break;
                case Core.EventType.WallUp: sounds.Play(sounds.Blast, 0.4f); break;
                case Core.EventType.Death: v.Die(); shake = 1; break;
            }
        }

        void OnGUI()
        {
            hud.Begin();
            if (state <= State.Shop) { Pages(); return; }
            hud.Fight(duel, input, cam, views, fx, note);
            if (state == State.Countdown) hud.Countdown(clock, title);
            if (state == State.Between) hud.Boss(details);
            if (net != null && mode == Mode.Train) hud.Searching(false);
            if (state != State.Result) { if (hud.Quit()) ToMenu(); return; }
            if (clock > 0) return;
            int choice = hud.Result(title, good, details, again);
            if (choice == 1) Again();
            else if (choice == 2) ToMenu();
        }

        void Pages()
        {
            int n;
            switch (state)
            {
                case State.Choose:
                    if (hud.Choose(ref pick,profile) && profile.Choose(pick)) {
                        Save();
                        ToMenu();
                    }
                    break;
                case State.Menu:
                    switch (hud.Menu(pick, profile))
                    {
                        case Hud.Tap.Missions: hud.MapAt(profile.Next); Open(State.Missions); break;
                        case Hud.Tap.Train: Open(State.Train); break;
                        case Hud.Tap.Hero: Open(State.Hero); break;
                        case Hud.Tap.Pvp: hud.ResetPvp(); pvpError = ""; Open(State.Pvp); break;
                        case Hud.Tap.Shop: Open(State.Shop); break;
                        case Hud.Tap.Hunt: Open(State.Menu); StartHunt(); break;
                    }
                    if (net != null) hud.Searching(true);
                    break;
                case State.Hero:
                    if (hud.Hero(profile, pick)) Open(State.Menu);
                    break;
                case State.Pvp:
                    switch (hud.Pvp(profile, NetConfig.Server != "", net != null, wifiCode, pvpError))
                    {
                        case Hud.PvpTap.Back: Open(State.Menu); break;
                        case Hud.PvpTap.Online: Search(Link.Online(NetConfig.Server, NetConfig.ServerPort), ""); break;
                        case Hud.PvpTap.Host:
                            string mine = Link.MyAddress();
                            if (mine == "") pvpError = "Turn on Wi-Fi first.";
                            else Search(Link.WifiHost(NetConfig.WifiPort), mine.Substring(mine.LastIndexOf('.') + 1));
                            break;
                        case Hud.PvpTap.Join:
                            string address = Link.AddressFromCode(hud.Code, Link.MyAddress());
                            hud.ResetPvp();
                            if (address == null) pvpError = "That code is not right. Try again.";
                            else Search(Link.WifiJoin(address, NetConfig.WifiPort), "");
                            break;
                        case Hud.PvpTap.Train: Open(State.Train); break;
                        case Hud.PvpTap.Cancel: StopNet(); break;
                    }
                    break;
                case State.Train:
                    n = hud.Train();
                    if (n == -2) Open(State.Menu);
                    if (n >= 0) { difficulty = n; StartTraining(); }
                    break;
                case State.Missions:
                    n = hud.MissionList(profile);
                    if (n == -2) Open(State.Menu);
                    if (n >= 0) StartMission(n);
                    break;
                case State.Shop:
                    n = hud.ShopPage(profile, pick);
                    if (n == -2) Open(State.Menu);
                    if (n == 1)
                    {
                        sounds.Play(sounds.Heal, 0.4f);
                        Save();
                        if (showcase != null) { showcase.Destroy(); showcase = null; }      // redraw with the new item
                    }
                    if (n == 2) { message = "Not enough gold. Win missions to earn more."; messageTime = Time.time + 2; }
                    if (Time.time < messageTime) hud.Notice(message, Mathf.Clamp01(messageTime - Time.time));
                    break;
            }
        }

        void Open(State s) { sounds.Play(sounds.Click); state = s; }

        // Saved on the phone. When real money or online ranks are added, move this to a server.
        void Save()
        {
            profile.Save(PlayerPrefs.SetInt);
            PlayerPrefs.Save();
        }
    }
}
