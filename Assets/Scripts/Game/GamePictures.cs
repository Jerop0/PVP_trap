using System;
using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // Only for the automatic pictures in the tests: puts soldiers on a map and lets them act by script. Nothing in the app opens this.
    public partial class GameMain
    {
        Match scene; Action<Fight, int> act; int sceneTick;

        // fight:<mode>:<map>:<shot>, or the name of a page
        public void Pose(string what)
        {
            string[] p = what.Split(':'); scene = null; act = null; Scripted = null;
            if (p[0] == "fight") { Scene(Modes.Get(p[1]), int.Parse(p[2]), p.Length > 3 ? p[3] : ""); return; }
            if (p[0] == "training") { StartTraining(p.Length > 1 ? int.Parse(p[1]) : -1); Scripted = new Command(); return; }
            Page page; if (Enum.TryParse(p[0] == "drills" ? "training" : p[0], true, out page)) { ToPages(page); if (p.Length > 1) Screens.PoseTab(p[1]); }
        }

        void Scene(ModeDef mode, int map, string shot)
        {
            StopNet(); EndFight(); sceneTick = 0;
            var m = new Match(mode, map, 7); scene = m;
            string[] names = { PlayerName, "Falcon", "Karim_7", "NightOwl", "Sahra", "Viper", "Leon", "Bravo-6", "Tariq", "Ghost", "Mara", "Atlas", "Rook", "Yusuf", "Echo", "Nova", "Hawk", "Zaid", "Onyx", "Kilo" };
            int[] men = { 0, 1, 3, 8, 9, 7, 5, 6, 2, 10, 4, 0, 1, 2, 3, 5, 6, 7, 8, 9 }, guns = { 0, 1, 6, 12, 8, 0, 3, 9, 14, 4, 1, 0, 13, 7, 10, 2, 15, 0, 1, 6 };
            bool gold = shot.Contains("gold"); foreach (string w in shot.Split('-')) { int a; if (w.StartsWith("man") && int.TryParse(w.Substring(3), out a)) men[0] = a; if (w.StartsWith("gun") && int.TryParse(w.Substring(3), out a)) guns[0] = a; }
            for (int i = 0; i < Mathf.Min(mode.Seats, 20); i++)
            {
                PlayerInfo q = PlayerInfo.Plain(names[i], men[i]); q.Arms = new[] { guns[i], new[] { 18, 16, 19, 17, 20 }[i % 5], 21 + i % 4, 25 + i % 4 }; q.Outfit = i % 5 == 3 ? 104 : i % 7 == 4 ? 102 : 100; q.Skins = new[] { i == 0 ? gold ? 124 : 120 : 120 + (i * 5) % 11, 120, 120 };
                m.Join(q, i % 2);
            }
            m.Info.State = MatchInfo.Stage.Play; m.Info.Wait = 0; m.Fight.Frozen = false;
            foreach (Soldier s in m.Fight.Soldiers) s.Safe = 0;
            Begin(new FightView(m.Fight, m.Info, 0, m.Roster, null, null, fx, Sounds, input, rig, this.map));
            Script(shot, m);
            foreach (Soldier s in m.Fight.Soldiers) s.LastShot = -9;
            input.Face(m.Fight.Soldiers[0].Yaw * Mathf.Rad2Deg, m.Fight.Soldiers[0].Pitch * Mathf.Rad2Deg); view.After(); view.Before();
        }

        static void Put(Soldier s, float x, float z, float yaw, float pitch = 0, int low = 0) { s.Pos = new V3(x, 0, z); s.Yaw = yaw * Mathf.Deg2Rad; s.Pitch = pitch * Mathf.Deg2Rad; s.Low = s.Stance = low; s.Vel = new V3(0, 0, 0); s.Input = new Command { Yaw = s.Yaw, Pitch = s.Pitch, Stance = (byte)low }; }

        void Script(string shot, Match m)
        {
            List<Soldier> s = m.Fight.Soldiers; for (int i = 0; i < s.Count; i++) s[i].Hp = Mathf.Max(1, s[i].Hp);
            s[0].Armour = 60; m.Info.Clock = 284; if (m.Mode.TwoSides) { m.Info.Score[0] = Mathf.Min(m.Mode.Goal - 1, 17); m.Info.Score[1] = Mathf.Min(m.Mode.Goal - 2, 14); }
            Scripts.Make(shot, m, Put, a => act = a);
        }

        // One tick of the scene. True when there is one.
        bool SceneTick()
        {
            if (scene == null) return false;
            view.Before(); sceneTick++;
            if (act != null) act(scene.Fight, sceneTick);
            scene.Fight.Soldiers[0].Input = Scripted ?? scene.Fight.Soldiers[0].Input;
            Command c = scene.Fight.Soldiers[0].Input; input.Yaw = c.Yaw * Mathf.Rad2Deg; input.Pitch = c.Pitch * Mathf.Rad2Deg; input.Stance = c.Stance; input.Aiming = c.Aim;
            scene.Step(); view.After();
            return true;
        }
    }

    // Who stands where in the pictures.
    static class Scripts
    {
        public delegate void Place(Soldier s, float x, float z, float yaw, float pitch = 0, int low = 0);

        static float To(Soldier a, Soldier b, out float pitch, float high = 1.2f)
        {
            // the direction from the shoulder point, so that the crosshair lies on the target
            float yaw = Mathf.Atan2(b.Pos.X - a.Pos.X, b.Pos.Z - a.Pos.Z); pitch = 0;
            for (int i = 0; i < 4; i++) { float x = a.Pos.X + Mathf.Cos(yaw) * 0.42f, z = a.Pos.Z - Mathf.Sin(yaw) * 0.42f, dx = b.Pos.X - x, dz = b.Pos.Z - z; yaw = Mathf.Atan2(dx, dz); pitch = Mathf.Atan2(b.Pos.Y + high - (a.Pos.Y + Core.Body.Eye(a.Low) + 0.02f), Mathf.Sqrt(dx * dx + dz * dz)); }
            return yaw;
        }

        public static void Make(string shot, Match m, Place put, Action<Action<Fight, int>> act)
        {
            List<Soldier> s = m.Fight.Soldiers;
            float[] ax = { 1.5f, 4.2f, -3.4f, 7, -6.5f, 9, -9, 3, -1, 11 }, bx = { 2.6f, -3.8f, 7.5f, -8, 0.4f, 10, -11, 5, -6, 13 };
            float z0 = -9, x0 = 0; foreach (string w in shot.Split('-')) { int n; if (w.StartsWith("z") && int.TryParse(w.Substring(1), out n)) z0 = n - 40; if (w.StartsWith("x") && int.TryParse(w.Substring(1), out n)) x0 = n - 40; }
            for (int i = 0; i < s.Count; i++)
            {
                bool us = i % 2 == 0; int n = i / 2 % 10;
                put(s[i], x0 + (us ? ax[n] : bx[n]), us ? z0 - (n == 0 ? 0 : 1.5f + n % 3 * 2.2f) + (n == 1 ? 5.5f : 0) : z0 + 13 + n % 4 * 3.2f, us ? 0 : 180, 0, n % 4 == 2 ? 1 : 0);
                V3 p = s[i].Pos; m.Map.World.PushOut(ref p.X, ref p.Z, 0.3f, 1.7f, 0.4f); p.Y = m.Map.World.FloorAt(p.X, p.Z, 0.5f); s[i].Pos = p;
            }
            bool aim = shot.Contains("aim"), quiet = shot.Contains("quiet"); byte low = (byte)(shot.Contains("prone") ? 2 : shot.Contains("kneel") ? 1 : 0), slot = (byte)(shot.Contains("knife") ? 3 : shot.Contains("pistol") ? 2 : 1);
            int thrown = shot.Contains("boom") ? 25 : shot.Contains("smoke") ? 27 : shot.Contains("fire") ? 28 : -1; s[0].Low = s[0].Stance = low;
            act((f, t) =>
            {
                float pitch, yaw = To(f.Soldiers[0], f.Soldiers[1], out pitch, 1.25f);
                f.Soldiers[0].Input = new Command { Yaw = yaw, Pitch = pitch, Fire = !quiet && t % 30 > 6, Aim = aim, Z = shot.Contains("run") ? 1 : 0, Sprint = shot.Contains("run"), Stance = low, Slot = slot, Jump = shot.Contains("jump") && t == 12 };
                if (thrown >= 0 && t == 2) { V3 p = f.Soldiers[1].Pos + new V3(1.6f, 0.4f, -1); f.Flying.Add(new Flying { Id = 900, Kind = thrown, Owner = 0, Team = 0, Pos = p, Vel = new V3(0, -1, 0), Fuse = 0.55f }); }
                for (int i = 1; i < f.Soldiers.Count; i++)
                {
                    Soldier a = f.Soldiers[i], b = f.Soldiers[i % 2 == 0 ? 1 + i / 2 % Mathf.Max(1, f.Soldiers.Count / 2) * 2 : i == 1 ? 0 : (i - 1) / 2 % Mathf.Max(1, f.Soldiers.Count / 2) * 2]; if (!a.Alive) continue;
                    float p2, y2 = To(a, b, out p2, 1.5f); y2 += (i % 4 < 2 ? 1 : -1) * 0.07f;
                    a.Hp = Mathf.Max(a.Hp, i == 1 ? 40 : 70); a.Input = new Command { Yaw = y2, Pitch = p2, Fire = !quiet && (t + i * 7) % 40 > 27, X = i % 3 == 0 ? Mathf.Sin(t * 0.05f + i) : 0, Stance = (byte)a.Stance };
                }
                f.Soldiers[0].Hp = Mathf.Max(f.Soldiers[0].Hp, 72);
            });
        }
    }
}
