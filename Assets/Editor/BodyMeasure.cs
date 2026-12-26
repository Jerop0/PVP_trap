using System.Text;
using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // Measures the drawn soldier and writes Assets/Scripts/Core/BodyTable.cs. Run it (menu "Rune Trap", while the game is playing) whenever
    // SoldierView or the movements change, otherwise bullets and picture no longer fit together. The tests compare both.
    public static class BodyMeasure
    {
        static readonly float[] pitches = { -75, -45, -20, 0, 20, 45, 75 };
        const int Phases = 12;

        public static string Make()
        {
            var view = new SoldierView(PlayerInfo.Plain("Measure")); var p = new Vector3[Core.Body.Count];
            var s = new StringBuilder("// Made by Assets/Editor/BodyMeasure.cs from the drawn soldier. Do not change it by hand.\nnamespace RuneTrap.Core\n{\n    // Points of the body in millimetres: right, up, forward, seen from the feet of somebody who looks ahead.\n    static class BodyTable\n    {\n");
            string[] names = { "walk", "run", "sprint" };
            s.Append("        public const int Phases = " + Phases + ";\n        public static readonly float[] Speeds = { "); foreach (string n in names) s.Append(F(ModelFile.OfMove(n).Speed)).Append("f, "); s.Append("}, Strides = { "); foreach (string n in names) s.Append(F(ModelFile.OfMove(n).Speed * ModelFile.OfMove(n).Length)).Append("f, "); s.Append("}, Pitches = { "); foreach (float f in pitches) s.Append(F(f)).Append(", "); s.Append("};\n\n");
            s.Append("        // standing, kneeling, lying; for each the seven angles of the view; for each all points\n        public static readonly short[] Still =\n        {\n");
            for (int low = 0; low < 3; low++) foreach (float pitch in pitches) { Stand(view, low, pitch, 0, 0, true); view.Points(p); Row(s, p, 0, Core.Body.Count); }
            s.Append("        };\n\n        // walking, running, sprinting, on the knees, crawling; for each twelve moments of two steps; for each the points from the hip down\n        public static readonly short[] Moving =\n        {\n");
            float[] speeds = { ModelFile.OfMove("walk").Speed, ModelFile.OfMove("run").Speed, ModelFile.OfMove("sprint").Speed, 2.5f, 1.05f };
            for (int set = 0; set < 5; set++) for (int i = 0; i < Phases; i++) { Stand(view, set < 3 ? 0 : set - 2, 0, speeds[set], i / (float)Phases, true); view.Points(p); Row(s, p, Core.Body.Hip, Core.Body.Lower); }
            s.Append("        };\n\n        // in the air\n        public static readonly short[] Air =\n        {\n"); Stand(view, 0, 0, 0, 0, false); view.Points(p); Row(s, p, Core.Body.Hip, Core.Body.Lower);
            s.Append("        };\n    }\n}\n");
            view.Destroy();
            return s.ToString();
        }

        // Lets the soldier come to rest in this pose.
        public static void Stand(SoldierView view, float low, float pitch, float speed, float phase, bool ground)
        {
            var s = new Soldier { Hp = 100, Low = low, Stance = (int)low, Pitch = pitch * Mathf.Deg2Rad, Vel = new V3(0, 0, speed), Aiming = 1, Ground = ground, Phase = phase };
            for (int i = 0; i < 60; i++) view.Show(s, Vector3.zero, 0, pitch, low, phase, 1 / 30f, 3, null);
        }

        // The largest distance between a drawn point and the point the rules use, in metres. It also looks between the measured poses.
        public static float Compare(out string where)
        {
            var view = new SoldierView(PlayerInfo.Plain("Compare")); var p = new Vector3[Core.Body.Count]; var q = new V3[Core.Body.Count]; float worst = 0; where = "";
            foreach (float low in new[] { 0, 1, 2 }) foreach (float pitch in new[] { -60, -30, 0, 10, 33, 60 }) foreach (float speed in new[] { 0, 2, 4.4f }) for (int i = 0; i < (speed > 0 ? 3 : 1); i++)
            {
                if (speed > 2.1f && low > 0) continue; float v = low > 1 ? Mathf.Min(speed, 1.05f) : speed, phase = 0.21f + i * 0.33f; Stand(view, low, pitch, v, phase, true); view.Points(p);
                var s = new Soldier { Hp = 100, Low = low, Pitch = pitch * Mathf.Deg2Rad, Vel = new V3(0, 0, v), Phase = phase }; Core.Body.Joints(s.Now(0), q);
                for (int n = 0; n < p.Length; n++) { float d = Vector3.Distance(p[n], new Vector3(q[n].X, q[n].Y, q[n].Z)); if (d > worst) { worst = d; where = "point " + n + " low " + low + " pitch " + pitch + " speed " + v + " phase " + phase; } }
            }
            view.Destroy();
            return worst;
        }

        static string F(float v) { return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }
        static void Row(StringBuilder s, Vector3[] p, int first, int count) { s.Append("            "); for (int i = first; i < first + count; i++) s.Append(Mathf.RoundToInt(p[i].x * 1000)).Append(',').Append(Mathf.RoundToInt(p[i].y * 1000)).Append(',').Append(Mathf.RoundToInt(p[i].z * 1000)).Append(", "); s.Append('\n'); }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Rune Trap/Measure the soldier")]
        static void Write()
        {
            if (!Application.isPlaying) { Debug.LogWarning("Start the game first, then measure."); return; }
            System.IO.File.WriteAllText("Assets/Scripts/Core/BodyTable.cs", Make());
            Debug.Log("BodyTable.cs is new. Stop the game so that Unity compiles it.");
        }
#endif
    }
}
