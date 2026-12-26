using System;
using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;
using Event = RuneTrap.Core.Event;

namespace RuneTrap
{
    // Shows one fight: draws between the ticks of the rules, and turns everything that happens into something to see and hear.
    // It does not matter where the rules run: on the server (Guest) or, in training, on this phone.
    public class FightView
    {
        class Shown { public SoldierView View; public PlayerInfo Info; public Vector3 A, B; public float YawA, YawB, PitchA, PitchB, LowA, LowB, StepA, StepB, Walked; public bool Alive, Air; }

        public readonly Fight Fight; public readonly MatchInfo Info; public readonly Guest Guest; public readonly Training Training;
        public readonly int Me;
        public readonly List<PlayerInfo> Roster;
        public Soldier Self { get { return Fight.Soldiers[Me]; } }
        public int Team { get { return Info != null && Info.Mode.TwoSides ? Self.Team : 0; } }
        public int Target = -1;             // the enemy under the crosshair
        public float LastHurt = -9;
        public bool CanUse { get; private set; }
        readonly List<Shown> all = new List<Shown>();
        readonly Effects fx; readonly Sounds sounds; readonly Controls keys; readonly CameraRig rig; readonly MapView map;
        public Hud Hud;
        int streak, multi; float lastKill = -9, lastShot = -9, lead, beep; int burst; MatchInfo.Stage stage = (MatchInfo.Stage)99; int round;
        Vector3 ears; float earYaw;
        public Action<string> Say = delegate { };

        public FightView(Fight fight, MatchInfo info, int me, List<PlayerInfo> roster, Guest guest, Training training, Effects fx, Sounds sounds, Controls keys, CameraRig rig, MapView map)
        {
            Fight = fight; Info = info; Me = me; Roster = roster; Guest = guest; Training = training; this.fx = fx; this.sounds = sounds; this.keys = keys; this.rig = rig; this.map = map;
            People();
        }

        static Vector3 P(V3 v) { return new Vector3(v.X, v.Y, v.Z); }
        static float Deg(float r) { return r * Mathf.Rad2Deg; }

        void NewPeople() { if (Guest != null && Guest.NewRoster) { Guest.NewRoster = false; People(); } }
        // New players, also those who come later.
        void People()
        {
            for (int i = 0; i < Fight.Soldiers.Count; i++)
            {
                Soldier s = Fight.Soldiers[i];
                if (i < all.Count && Same(all[i].Info, Roster[i])) { all[i].View.Root.gameObject.SetActive(!s.Gone); continue; }
                var n = new Shown { Info = Roster[i], View = new SoldierView(Roster[i]), Alive = s.Alive };
                n.A = n.B = P(s.Pos); n.YawA = n.YawB = Deg(s.Yaw); n.LowA = n.LowB = s.Low; n.View.Root.gameObject.SetActive(!s.Gone);
                if (i < all.Count) { all[i].View.Destroy(); all[i] = n; } else all.Add(n);
            }
        }
        static bool Same(PlayerInfo a, PlayerInfo b)
        {
            if (a.Name != b.Name || a.Man != b.Man || a.Outfit != b.Outfit) return false;
            for (int i = 0; i < 4; i++) if (a.Arms[i] != b.Arms[i]) return false;
            for (int i = 0; i < 3; i++) if (a.Skins[i] != b.Skins[i]) return false;
            return true;
        }

        public Vector3 TopOf(int i) { return all[i].View.Top; }

        // ---------------- every tick ----------------

        public void Before()
        {
            foreach (Shown s in all) { s.A = s.B; s.YawA = s.YawB; s.PitchA = s.PitchB; s.LowA = s.LowB; s.StepA = s.StepB; }
        }

        public void After()
        {
            NewPeople();
            for (int i = 0; i < all.Count && i < Fight.Soldiers.Count; i++)
            {
                Soldier s = Fight.Soldiers[i]; Shown v = all[i];
                Vector3 now = P(s.Pos) + (i == Me && Guest != null ? P(Guest.Slip) : Vector3.zero);
                if ((now - v.B).sqrMagnitude > 9) { v.A = now; v.YawA = Deg(s.Yaw); }
                v.B = now; v.YawB = Deg(s.Yaw); v.PitchB = Deg(s.Pitch); v.LowB = s.Low; v.StepB = s.Phase;
                if (v.View.Root.gameObject.activeSelf == s.Gone) v.View.Root.gameObject.SetActive(!s.Gone);
                if (s.Alive && !v.Alive) { v.View.Live(); v.A = v.B = now; v.Walked = 0; if (i == Me) Born(s); }
                else if (!s.Alive && v.Alive && v.View.Doll == null) v.View.Die(Vector3.up, P(s.Pos));     // the message about it was lost
                v.Alive = s.Alive;
                Steps(s, v, i == Me);
            }
            foreach (Event e in Fight.Events) Happened(e);
            Stages();
        }

        void Born(Soldier s) { keys.Face(Deg(s.Yaw), 0); streak = 0; }

        void Steps(Soldier s, Shown v, bool own)
        {
            if (!s.Alive || !s.Ground) return;
            float l = s.Vel.Flat.Len; if (l < 1.2f) return;
            v.Walked += l * Fight.Tick;
            if (v.Walked < (l > 5.5f ? 2.1f : 1.55f)) return;
            v.Walked = 0;
            // Kneeling and lying soldiers are hardly heard.
            float loud = s.Low > 0.6f ? 0.05f : l > 5.5f ? 0.5f : 0.3f; Hear(sounds.Step, P(s.Pos), own ? loud * 0.45f : loud * (Fight.Foes(Self, s) ? 1.25f : 0.7f), 26);
        }

        void Hear(AudioClip c, Vector3 at, float loud, float reach = 40) { sounds.At(c, Quaternion.Euler(0, -earYaw, 0) * (at - ears), loud, reach); }

        // ---------------- what happened ----------------

        void Happened(Event e)
        {
            Soldier who = Fight.Find(e.Who); Shown v = e.Who >= 0 && e.Who < all.Count ? all[e.Who] : null; bool own = e.Who == Me; Vector3 at = P(e.Pos);
            switch (e.Type)
            {
                case What.Shoot: if (who != null) Shot(e, who, v, own); break;
                case What.Hit: Hurt(e, who, v, own); break;
                case What.Kill: Fell(e, who, v, own); break;
                case What.Reload: Hear(sounds.Reload, own ? ears : P(who.Pos), own ? 0.6f : 0.35f, 22); break;
                case What.Swap: if (v != null) v.View.Swap(); if (own) sounds.Play(sounds.Swap, 0.5f); break;
                case What.Slash: if (v != null) v.View.Slash(); Hear(sounds.Swing, own ? ears : P(who.Pos), 0.6f, 20); break;
                case What.Throw: if (v != null) v.View.Throw(); Hear(sounds.Throw, own ? ears : P(who.Pos), 0.5f, 20); break;
                case What.Blast: Boom(e, at); break;
                case What.Skill: Used(e, who, own); break;
                case What.Heal: if (own) { sounds.Play(sounds.Heal, 0.6f); Hud.Note("+" + Mathf.RoundToInt(e.Amount) + " " + Words.T("health"), Ui.Good); } break;
                case What.Pick: Hear(sounds.Pickup, at, own ? 0.8f : 0.4f, 25); if (own) Hud.Note(Words.T(PickText[Mathf.Clamp(e.Kind, 0, 4)]), Ui.Gold); break;
                case What.Jump: Hear(sounds.Step, at, own ? 0.3f : 0.4f, 24); break;
                case What.Land: if (e.Amount > 5) Hear(sounds.Land, at, own ? 0.35f : 0.5f, 26); if (own && e.Amount > 9) rig.Shake(0.15f); break;
                case What.Flash: if (own) { sounds.Play(sounds.Ring, 0.6f * Mathf.Clamp01(e.Amount)); if (Guest != null) Self.Blind = Mathf.Max(Self.Blind, e.Amount); } break;
                case What.Plant: sounds.Play(sounds.Horn, 0.7f); Hud.Announce("The bomb is planted", Info.Attackers == Team ? "Protect it" : "Find and defuse it", "bomb", Ui.Bad); break;
                case What.Defuse: sounds.Play(sounds.Capture, 0.8f); Hud.Announce("The bomb is defused", "", "bomb", Ui.Good); break;
                case What.Capture: { bool us = e.Who == Team; sounds.Play(us ? sounds.Capture : sounds.Horn, 0.7f); string n = Info.Posts.Count > 1 ? " " + (char)('A' + e.By) : ""; Hud.Announce(Words.T(us ? "Your team took place" : "The enemy took place") + n, "", "flag", MapView.Side(e.Who, Team), 1.8f); break; }
                case What.Clink: Hear(sounds.Clink, at, 0.5f, 24); break;
                case What.Break: Hear(sounds.Land, at, 0.9f, 34); fx.Dust.Burst(Particles.Kind.Shard, at + Vector3.up * 0.6f, 14, new Color(0.3f, 0.32f, 0.35f), 4, 0.12f, 0.7f, 0.2f, 0.4f); break;
                case What.Spawn: if (own && Info != null && !Info.Mode.Rounds && Info.State == MatchInfo.Stage.Play) sounds.Play(sounds.Zap, 0.4f); break;
            }
        }
        static readonly string[] PickText = { "Health", "Armour", "Ammunition and grenade", "More damage for 12 s", "Faster for 10 s" };

        void Shot(Event e, Soldier who, Shown v, bool own)
        {
            Weapon w = Weapons.Get(e.Kind); if (w == null) return;
            who.LastShot = Fight.Time; v.View.Fired(w);
            Vector3 muzzle = v.View.Muzzle, ahead = P(V3.Dir(e.A, e.B));
            if (own)
            {
                burst = Fight.Time - lastShot < 0.35f ? burst + 1 : 0; lastShot = Fight.Time; keys.Shot();
                keys.Recoil(w, burst, Mathf.Lerp(1, 0.78f, Self.Aiming) * (Self.Low > 1.5f ? 0.55f : Self.Low > 0.5f ? 0.75f : 1)); rig.Shake(w.Kind == Kind.Sniper || w.Kind == Kind.Shotgun ? 0.14f : 0.035f);
            }
            sounds.Gun(w, Quaternion.Euler(0, -earYaw, 0) * (own ? Vector3.zero : muzzle - ears), own);
            if (!own || !rig.Scoped) { fx.Fire(muzzle, ahead, w, own); if (w.Kind != Kind.Shotgun || own) fx.Case(muzzle - ahead * 0.55f, v.View.Root.right); }
            for (int p = 0; p < w.Pellets; p++)
            {
                V3 d = Fight.Bullet(e.Who, e.By, p, e.A, e.B, e.Amount); Struck k = Fight.Trace(who, e.Pos, d, 220, 0); Vector3 end = k.Any ? P(k.Pos) : P(e.Pos + d * 90), dir = P(d);
                if (p < 4) fx.Trace(own && rig.Scoped ? P(e.Pos) + dir * 2 : muzzle, end, own);
                fx.Impact(k, dir);
                // a bullet that flies past the ear
                if (!own && Fight.Foes(Self, who) && p == 0 && Self.Alive) { Vector3 o = P(e.Pos), to = ears - o; float t = Vector3.Dot(to, dir); if (t > 2 && t < (end - o).magnitude && (o + dir * t - ears).magnitude < 1.6f) sounds.Play(sounds.Swing, 0.25f); }
            }
        }

        void Hurt(Event e, Soldier who, Shown v, bool own)
        {
            Vector3 at = P(e.Pos), dir = P(V3.Dir(e.A, e.B)); bool head = e.Kind == (int)Part.Head;
            fx.Bleed(at, dir, e.Amount / 60);
            if (v != null) v.View.Hurt(Mathf.Clamp01(e.Amount / 60), Mathf.Sign(Vector3.Dot(v.View.Root.right, dir)));
            if (e.By == Me && !own) { Hud.Hit(e.Amount, head, false); sounds.Play(head ? sounds.Head : sounds.Hit, head ? 0.6f : 0.5f); }
            if (!own) return;
            LastHurt = Fight.Time; sounds.Play(sounds.Hurt, 0.6f); rig.Shake(0.12f);
            Soldier by = Fight.Find(e.By);
            if (by != null && by != who) { Vector3 to = P(by.Pos) - P(who.Pos); Hud.HurtFrom(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg); }
        }

        static readonly string[] many = { "", "", "Double kill", "Triple kill", "Multi kill", "Rampage" };
        void Fell(Event e, Soldier who, Shown v, bool own)
        {
            Soldier by = Fight.Find(e.By); bool head = e.Amount > 0.5f; Vector3 dir = P(V3.Dir(e.A, e.B)); Weapon w = Weapons.Get(e.Kind);
            float push = w == null || w.Kind == Kind.Throw ? 6 : w.Kind == Kind.Shotgun ? 4.5f : w.Kind == Kind.Sniper ? 4 : w.Kind == Kind.Knife ? 1.5f : 2.2f;
            if (v != null && v.View.Doll == null) v.View.Die(dir * push + Vector3.up * push * 0.25f, P(e.Pos));
            if (who != null) { who.Hp = 0; fx.Pool(new Vector3(who.Pos.X, Fight.World.FloorAt(who.Pos.X, who.Pos.Z, who.Pos.Y + 0.3f), who.Pos.Z)); }
            if (v != null) v.Alive = false;
            string victim = who != null ? who.Name : "", name = by != null && by != who ? by.Name : "";
            Hud.Killed(name, victim, e.Kind, head, by != null ? by.Team : -1, who != null ? who.Team : -1, own || e.By == Me);
            if (own) { Hud.Died(name, e.Kind, head); streak = 0; sounds.Play(sounds.Lose, 0.35f); return; }
            if (e.By != Me) return;
            Hud.Hit(0, false, true); sounds.Play(sounds.Kill, 0.7f);
            multi = Fight.Time - lastKill < 5 ? multi + 1 : 1; lastKill = Fight.Time; streak++;
            string more = streak == 5 ? "5 without dying" : streak == 10 ? "10 without dying" : streak == 15 ? "15 without dying" : "";
            if (Training != null) return;
            if (multi > 1) Hud.Announce(many[Mathf.Min(5, multi)], more != "" ? more : victim, head ? "headshot" : "skull", Ui.Gold);
            else Hud.Announce(head ? "Headshot" : w != null && w.Kind == Kind.Knife ? "Knife kill" : more != "" ? more : "Kill", victim, head ? "headshot" : w != null && w.Kind == Kind.Knife ? "knife" : "skull", head ? Ui.Gold : Color.white, 1.5f);
        }

        void Boom(Event e, Vector3 at)
        {
            Weapon w = Weapons.Get(e.Kind); string key = w != null ? w.Key : "frag"; float far = (at - ears).magnitude;
            fx.Blast(at, e.Amount, key);
            if (key == "smoke") Hear(sounds.Throw, at, 0.8f, 40); else if (key == "flash") Hear(sounds.Blast, at, 0.6f, 60); else if (key == "molotov") Hear(sounds.Blast, at, 0.5f, 45);
            else { Hear(sounds.Blast, at, 1, 120); rig.Shake(Mathf.Clamp01(1.2f - far / 22) * 0.6f); }
        }

        void Used(Event e, Soldier who, bool own)
        {
            SkillDef s = Men.Skills[Mathf.Clamp(e.Kind, 0, Men.Skills.Length - 1)]; Vector3 at = who != null ? P(who.Pos) : P(e.Pos);
            Hear(s.Id == Skill.Heal ? sounds.Heal : s.Id == Skill.Shield ? sounds.Land : sounds.Zap, at, own ? 0.7f : 0.45f, 30);
            if (own) Hud.Note(Words.T(s.Name), Ui.Gold);
            else if (s.Id == Skill.Scan && who != null && Fight.Foes(Self, who)) Hud.Note(Words.T("An enemy scan sees you"), Ui.Bad);
            else if (s.Id == Skill.Strike) Hud.Note(Words.T("Air strike!"), Ui.Bad);
            if (s.Id == Skill.Rush || s.Id == Skill.Plates) fx.Dust.Circle(Particles.Kind.Glow, at + Vector3.up * 0.2f, 0.6f, 14, s.Id == Skill.Rush ? new Color(1, 0.6f, 0.2f) : new Color(0.3f, 0.7f, 1), 2.4f, 0, 0.16f, 0.7f);
            if (s.Id == Skill.Scan) fx.Dust.One(Particles.Kind.Ring, at + Vector3.up * 0.1f, Vector3.zero, new Color(0.3f, 0.7f, 1, 0.8f), 30, 0.9f);
        }

        // Rounds and the end of the match.
        void Stages()
        {
            if (Info == null) return;
            if (Info.State == MatchInfo.Stage.Ready && Info.Wait < 3.05f && (int)Mathf.Ceil(Info.Wait) != (int)beep) { beep = Mathf.Ceil(Info.Wait); if (beep > 0) sounds.Play(sounds.Beep, 0.5f); }
            if (Info.Planted && Info.State == MatchInfo.Stage.Play) { lead -= Fight.Tick; if (lead <= 0) { lead = Mathf.Clamp(Info.Fuse / 24, 0.12f, 1.1f); Hear(sounds.Beep, P(Info.BombPos), 1, 42); } }
            if (stage == Info.State && round == Info.Round) return;
            MatchInfo.Stage was = stage; stage = Info.State; round = Info.Round;
            if (stage == MatchInfo.Stage.Ready) Hud.Announce(Info.Mode.Rounds ? Words.T("Round") + " " + Info.Round : Info.Mode.Name, Info.Mode.Rule == Rule.Bomb ? (Info.Attackers == Team ? "You attack: plant the bomb at A or B" : "You defend: protect A and B") : Info.Mode.Text, Info.Mode.Icon, Ui.Gold, 3.2f);
            else if (stage == MatchInfo.Stage.Play && was == MatchInfo.Stage.Ready) { sounds.Play(sounds.Horn, 0.6f); Hud.Announce("GO!", "", "", Color.white, 0.9f); }
            else if (stage == MatchInfo.Stage.Pause) { bool draw = Info.RoundWinner < 0, won = Info.RoundWinner == Team; sounds.Play(won ? sounds.Win : sounds.Lose, 0.5f); Hud.Announce(draw ? "Nobody won the round" : won ? "Round won" : "Round lost", "", won ? "trophy" : "flag", draw ? Color.white : won ? Ui.Good : Ui.Bad, 3.4f); }
            else if (stage == MatchInfo.Stage.Over) { bool draw = Info.Winner < 0, won = Info.Winner == (Info.Mode.TwoSides ? Team : Me); sounds.Play(won ? sounds.Win : sounds.Lose); Hud.Announce(draw ? "Draw" : won ? "VICTORY" : "DEFEAT", "", won ? "trophy" : "flag", draw ? Color.white : won ? Ui.Gold : Ui.Bad, 4); }
        }

        // ---------------- every frame ----------------

        // part: how far between the last tick and the next one, 0..1
        public void Draw(float part, float dt)
        {
            NewPeople();         // somebody may have joined since the last tick
            Soldier me = Self; Shown own = all[Me]; Vector3 eye = rig.Eye;
            Vector3 pos = Vector3.Lerp(own.A, own.B, part); float low = Mathf.Lerp(own.LowA, own.LowB, part);
            if (me.Alive) rig.Follow(Fight, pos, low, keys.Yaw, keys.Pitch, me.Gun, me.Aiming, dt); else rig.Fallen(own.View.Doll != null ? own.View.Middle : pos, dt, Fight.World);
            ears = me.Alive ? pos + Vector3.up * 1.5f : rig.Eye; earYaw = me.Alive ? keys.Yaw : rig.Cam.transform.eulerAngles.y; fx.Wind = pos;
            own.View.Hidden = rig.Scoped || me.Alive && (rig.Eye - (pos + Vector3.up * (1.45f - low * 0.4f))).magnitude < 0.62f;
            for (int i = 0; i < all.Count && i < Fight.Soldiers.Count; i++)
            {
                Shown v = all[i]; Soldier s = Fight.Soldiers[i]; if (s.Gone) continue;
                Vector3 p = i == Me ? pos : Vector3.Lerp(v.A, v.B, part);
                float yaw = i == Me && me.Alive ? keys.Yaw : Mathf.LerpAngle(v.YawA, v.YawB, part), pitch = i == Me && me.Alive ? keys.Pitch : Mathf.Lerp(v.PitchA, v.PitchB, part);
                v.View.Show(s, p, yaw, pitch, Mathf.Lerp(v.LowA, v.LowB, part), Num.LerpTurn(v.StepA, v.StepB, part), dt, i == Me ? 0 : (p - eye).magnitude, Fight.World);
            }
            // who is under the crosshair
            Target = -1;
            if (me.Alive) { V3 from = Fight.Shoulder(me, keys.Yaw * Mathf.Deg2Rad); Struck k = Fight.Trace(me, from, V3.Dir(keys.Yaw * Mathf.Deg2Rad, keys.Pitch * Mathf.Deg2Rad), me.Held == 2 ? 4 : Mathf.Min(120, me.Gun.Far * 1.3f), 0); Target = k.Who; }
            CanUse = Info != null && Info.Mode.Rule == Rule.Bomb && me.Alive && Info.State == MatchInfo.Stage.Play && (Info.Planted ? me.Team != Info.Attackers && (me.Pos - Info.BombPos).Len < 1.9f : me.Team == Info.Attackers && Site(me.Pos));
            fx.Sync(Fight, Me, dt);
            map.ShowPicks(Fight); if (Info != null) map.ShowMatch(Info, Team); map.Draw(rig.Eye);
        }
        bool Site(V3 p) { foreach (V3 s in Fight.Map.Sites) if ((s - p).Flat.Len < 3.4f && Mathf.Abs(s.Y - p.Y) < 1.5f) return true; return false; }

        public void Destroy() { foreach (Shown s in all) s.View.Destroy(); all.Clear(); }
    }
}
