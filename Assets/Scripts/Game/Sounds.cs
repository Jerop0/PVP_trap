using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // All sounds are generated in code, so there are no audio files to license.
    public class Sounds
    {
        readonly AudioSource source;
        readonly AudioSource[] voices = new AudioSource[14];       // for sounds that come from a place
        readonly Dictionary<AudioClip, float> last = new Dictionary<AudioClip, float>();
        readonly AudioClip[] guns;
        int next;
        public readonly AudioClip Hit, Head, Kill, Hurt, Swing, Blast, Heal, Win, Lose, Click, Step, Land, Reload, Empty, Swap, Throw, Clink, Capture, Beep, Horn, Pickup, Ring, Zap;

        public Sounds(GameObject host)
        {
            source = host.AddComponent<AudioSource>();
            for (int i = 0; i < voices.Length; i++) voices[i] = host.AddComponent<AudioSource>();
            Hit = Tone("hit", 0.07f, 1500, 900, 0.35f, 0.5f);
            Head = Tone("head", 0.22f, 2600, 2300, 0.06f, 0.6f);
            Kill = Tone("kill", 0.26f, 900, 1500, 0.05f, 0.6f);
            Hurt = Tone("hurt", 0.16f, 210, 90, 0.55f, 0.7f);
            Swing = Tone("swing", 0.16f, 700, 260, 0.92f, 0.4f);
            Blast = Shot("blast", 1.5f, 95, 28, 1.2f, 0.16f, 0.9f);
            Heal = Tone("heal", 0.45f, 520, 1040, 0, 0.5f);
            Win = Tone("win", 0.8f, 440, 1320, 0, 0.5f);
            Lose = Tone("lose", 0.9f, 330, 90, 0.05f, 0.5f);
            Click = Tone("click", 0.045f, 1100, 800, 0.2f, 0.4f);
            Step = Tone("step", 0.11f, 150, 70, 0.8f, 0.5f);
            Land = Tone("land", 0.18f, 120, 50, 0.7f, 0.7f);
            Reload = Clicks("reload", 0.75f, 0.02f, 0.3f, 0.36f, 0.6f);
            Empty = Clicks("empty", 0.1f, 0);
            Swap = Clicks("swap", 0.26f, 0, 0.13f);
            Throw = Tone("throw", 0.2f, 420, 180, 0.9f, 0.4f);
            Clink = Tone("clink", 0.14f, 3100, 2700, 0.1f, 0.4f);
            Capture = Tone("capture", 0.6f, 392, 784, 0, 0.5f);
            Beep = Tone("beep", 0.1f, 1250, 1250, 0, 0.5f);
            Horn = Tone("horn", 0.9f, 196, 185, 0.05f, 0.5f);
            Pickup = Tone("pickup", 0.2f, 700, 1400, 0, 0.5f);
            Ring = Tone("ring", 2.2f, 3300, 3250, 0, 0.35f);
            Zap = Tone("zap", 0.3f, 300, 1500, 0.2f, 0.4f);

            // seconds, low tone at the start and at the end, how strong that tone is, how bright the crack is, echo
            guns = new AudioClip[Weapons.All.Length];
            guns[0] = Shot("ak47", 0.50f, 150, 45, 0.95f, 0.50f, 0.42f); guns[1] = Shot("m4a1", 0.42f, 175, 60, 0.70f, 0.66f, 0.36f); guns[2] = Shot("m16", 0.42f, 185, 62, 0.70f, 0.70f, 0.36f); guns[3] = Shot("scar", 0.52f, 135, 42, 1.0f, 0.46f, 0.42f);
            guns[4] = Shot("aug", 0.40f, 190, 66, 0.66f, 0.64f, 0.34f); guns[5] = Shot("famas", 0.38f, 200, 70, 0.62f, 0.72f, 0.34f); guns[6] = Shot("mp5", 0.28f, 215, 85, 0.6f, 0.55f, 0.24f); guns[7] = Shot("uzi", 0.26f, 240, 90, 0.55f, 0.62f, 0.22f); guns[8] = Shot("p90", 0.25f, 250, 95, 0.5f, 0.70f, 0.22f);
            guns[9] = Shot("m870", 0.72f, 110, 34, 1.25f, 0.34f, 0.5f); guns[10] = Shot("m1014", 0.62f, 118, 38, 1.15f, 0.38f, 0.46f); guns[11] = Shot("spas", 0.70f, 105, 34, 1.25f, 0.33f, 0.5f);
            guns[12] = Shot("awm", 1.15f, 120, 30, 1.25f, 0.42f, 0.75f); guns[13] = Shot("svd", 0.85f, 130, 36, 1.1f, 0.48f, 0.62f); guns[14] = Shot("m249", 0.44f, 145, 46, 0.95f, 0.48f, 0.4f); guns[15] = Shot("minigun", 0.26f, 160, 55, 0.85f, 0.5f, 0.3f);
            guns[16] = Shot("m9", 0.30f, 230, 85, 0.6f, 0.58f, 0.26f); guns[17] = Shot("p226", 0.32f, 215, 80, 0.65f, 0.55f, 0.27f); guns[18] = Shot("eagle", 0.58f, 140, 40, 1.1f, 0.44f, 0.46f); guns[19] = Shot("glock", 0.27f, 245, 92, 0.55f, 0.62f, 0.24f); guns[20] = Shot("revolver", 0.52f, 150, 46, 1.0f, 0.48f, 0.44f);
        }

        const int Rate = 24000;

        static AudioClip Tone(string name, float seconds, float from, float to, float noise, float loud)
        {
            var data = new float[(int)(seconds * Rate)];
            var rng = new System.Random(name.Length * 7919 + name[0]);
            float phase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / data.Length;
                phase += Mathf.Lerp(from, to, t) / Rate * Mathf.PI * 2;
                float n = (float)rng.NextDouble() * 2 - 1;
                data[i] = Mathf.Lerp(Mathf.Sin(phase), n, noise) * (1 - t) * (1 - t) * loud * Mathf.Clamp01(i / 40f);
            }
            return Clip(name, data);
        }

        // A shot: a hard crack, a deep push, a tail that gets duller, and an echo from the walls.
        static AudioClip Shot(string name, float seconds, float from, float to, float deep, float bright, float echo)
        {
            int n = (int)(seconds * Rate);
            var data = new float[n];
            var rng = new System.Random(name.Length * 104729 + name[1] * 31 + name[0]);
            float phase = 0, low = 0, low2 = 0;
            for (int i = 0; i < n; i++)
            {
                float s = (float)i / Rate, t = s / seconds, k = (float)rng.NextDouble() * 2 - 1;
                phase += Mathf.Lerp(to, from, Mathf.Exp(-s * 22)) / Rate * Mathf.PI * 2;
                float dull = bright * (0.25f + 0.75f * Mathf.Exp(-s * 14));
                low += (k - low) * dull; low2 += (low - low2) * Mathf.Min(1, dull * 1.6f);
                float crack = k * Mathf.Exp(-s * 420) * 1.1f, body = low2 * (Mathf.Exp(-s * 24) * 2.6f + Mathf.Exp(-s * 6 / seconds) * 0.55f), push = Mathf.Sin(phase) * Mathf.Exp(-s * 17) * deep * 1.4f;
                float v = (crack + body + push) * 1.5f;
                data[i] = v / (1 + Mathf.Abs(v)) * Mathf.Clamp01((1 - t) * 6);
            }
            for (int d = 0; d < 2; d++)
            {
                int back = (int)((d == 0 ? 0.083f : 0.151f) * Rate);
                for (int i = n - 1; i >= back; i--) data[i] = Mathf.Clamp(data[i] + data[i - back] * echo * (d == 0 ? 0.34f : 0.2f), -1, 1);
            }
            return Clip(name, data);
        }

        // Small mechanical clicks at these seconds.
        static AudioClip Clicks(string name, float seconds, params float[] at)
        {
            var data = new float[(int)(seconds * Rate)];
            var rng = new System.Random(name.Length);
            foreach (float a in at)
            {
                int first = (int)(a * Rate);
                for (int i = 0; i < 1300 && first + i < data.Length; i++) data[first + i] += (Mathf.Sin(i * 0.62f) * 0.35f + Mathf.Sin(i * 0.23f) * 0.25f + (float)rng.NextDouble() - 0.5f) * Mathf.Exp(-i / 160f) * 0.8f;
            }
            return Clip(name, data);
        }

        static AudioClip Clip(string name, float[] data)
        {
            AudioClip c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        public void Play(AudioClip c, float volume = 0.7f) { source.PlayOneShot(c, volume * Settings.Sound); }

        // off: from the own ears to the place, x to the right. Far away is quieter, left and right are heard. The same sound does not pile up.
        public void At(AudioClip c, Vector3 off, float volume, float reach = 30)
        {
            float far = off.magnitude, k = Mathf.Clamp01(1 - far / reach), loud = volume * k * k * 0.75f + volume * k * 0.25f, time;
            if (loud < 0.015f || last.TryGetValue(c, out time) && Time.unscaledTime - time < (far < 1 ? 0.015f : 0.04f)) return;
            last[c] = Time.unscaledTime;
            AudioSource s = voices[next = (next + 1) % voices.Length];
            s.panStereo = far < 0.5f ? 0 : Mathf.Clamp(off.x / far * 0.8f, -0.8f, 0.8f);
            s.pitch = Random.Range(0.96f, 1.05f);
            s.PlayOneShot(c, loud * Settings.Sound);
        }

        public void Gun(Weapon w, Vector3 off, bool own) { if (w.Id < guns.Length && guns[w.Id] != null) At(guns[w.Id], off, own ? 0.7f : 0.85f, w.Kind == Kind.Sniper ? 110 : w.Kind == Kind.Pistol || w.Kind == Kind.Smg ? 60 : 85); }
    }
}
