using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // All sounds are generated in code, so there are no audio files to license.
    public class Sounds
    {
        readonly AudioSource source;
        readonly AudioSource[] voices = new AudioSource[10];       // for sounds that come from a place
        readonly Dictionary<AudioClip, float> last = new Dictionary<AudioClip, float>();
        readonly AudioClip[] guns;
        int next;
        public readonly AudioClip Hit, Swing, Shoot, Cast, Blast, Heal, Win, Lose, Click, Ice, Zap, Horn, Step, Reload, Ready, Swap, Trap, Capture, Down, Beep, Confirm, Pickup;

        public Sounds(GameObject host)
        {
            source = host.AddComponent<AudioSource>();
            for (int i = 0; i < voices.Length; i++) voices[i] = host.AddComponent<AudioSource>();
            Hit = Make("hit", 0.12f, 220, 90, 0.6f);
            Swing = Make("swing", 0.12f, 500, 200, 0.9f);
            Shoot = Make("shoot", 0.10f, 900, 400, 0.35f);
            Cast = Make("cast", 0.25f, 300, 800, 0.1f);
            Blast = Make("blast", 0.45f, 120, 40, 0.8f);
            Heal = Make("heal", 0.4f, 500, 1000, 0f);
            Win = Make("win", 0.7f, 440, 1320, 0f);
            Lose = Make("lose", 0.8f, 330, 90, 0.05f);
            Click = Make("click", 0.05f, 700, 700, 0f);
            Ice = Make("ice", 0.3f, 1500, 700, 0.35f);
            Zap = Make("zap", 0.18f, 1800, 200, 0.7f);
            Horn = Make("horn", 1.1f, 110, 82, 0.08f);
            Step = Make("step", 0.2f, 260, 120, 0.7f);
            Reload = Clicks("reload", 0.5f, 0, 0.22f, 0.4f);
            Ready = Clicks("ready", 0.16f, 0, 0.07f);
            Swap = Clicks("swap", 0.2f, 0, 0.09f);
            Trap = Make("trap", 0.42f, 1400, 160, 0.3f);
            Capture = Make("capture", 0.6f, 392, 784, 0f);
            Down = Make("down", 0.32f, 620, 1240, 0.04f);
            Beep = Make("beep", 0.12f, 660, 660, 0f);
            Confirm = Make("confirm", 0.05f, 1500, 1100, 0.2f);
            Pickup = Make("pickup", 0.22f, 700, 1400, 0f);
            // length, body tone, tone at the end, share of noise, how dull the noise is
            guns = new[]
            {
                Bang("warden", 0.14f, 210, 80, 0.75f, 0.45f), Bang("wasp", 0.085f, 330, 160, 0.72f, 0.62f), Bang("thunderjaw", 0.34f, 120, 42, 0.88f, 0.26f), Bang("trine", 0.1f, 280, 120, 0.7f, 0.55f),
                Bang("longwatch", 0.5f, 170, 40, 0.8f, 0.34f), Crackle("stormcoil", 0.1f), Bang("bellbreaker", 0.12f, 150, 60, 0.8f, 0.36f), Bang("cinderlob", 0.26f, 130, 60, 0.4f, 0.2f),
                Bang("sidewinder", 0.12f, 300, 110, 0.7f, 0.55f), Bang("judge", 0.3f, 160, 50, 0.84f, 0.4f), Swing
            };
        }

        const int Rate = 22050;

        static AudioClip Make(string name, float seconds, float from, float to, float noise)
        {
            var data = new float[(int)(seconds * Rate)];
            var rng = new System.Random(name.Length * 7919 + name[0]);
            float phase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / data.Length;
                phase += Mathf.Lerp(from, to, t) / Rate * Mathf.PI * 2;
                float n = (float)rng.NextDouble() * 2 - 1;
                data[i] = Mathf.Lerp(Mathf.Sin(phase), n, noise) * (1 - t) * (1 - t) * 0.5f;
            }
            return Clip(name, data);
        }

        // A shot: a hard crack, a body that drops in tone, and a short tail.
        static AudioClip Bang(string name, float seconds, float from, float to, float noise, float bright)
        {
            var data = new float[(int)((seconds + 0.05f) * Rate)];
            var rng = new System.Random(name.Length * 104729 + name[1]);
            float phase = 0, low = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float s = (float)i / Rate, t = Mathf.Clamp01(s / seconds), fall = Mathf.Exp(-5.5f * t);
                phase += Mathf.Lerp(from, to, Mathf.Sqrt(t)) / Rate * Mathf.PI * 2;
                float n = (float)rng.NextDouble() * 2 - 1;
                low += (n - low) * bright * Mathf.Lerp(1, 0.35f, t);
                float crack = s < 0.006f ? n * (1 - s / 0.006f) : 0, end = Mathf.Clamp01((data.Length - i) / (0.03f * Rate));
                float v = (Mathf.Sin(phase) * (1 - noise) * 1.3f + low * noise * 1.5f) * fall + crack * 0.7f;
                data[i] = v / (1 + Mathf.Abs(v)) * 0.95f * end;
            }
            return Clip(name, data);
        }

        static AudioClip Crackle(string name, float seconds)
        {
            var data = new float[(int)(seconds * Rate)];
            var rng = new System.Random(5);
            float hold = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / data.Length;
                if (i % 9 == 0) hold = (float)rng.NextDouble() * 2 - 1;
                data[i] = (hold * 0.5f + Mathf.Sin(i * 0.31f) * 0.3f) * (1 - t) * 0.7f;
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
                for (int i = 0; i < 900 && first + i < data.Length; i++) data[first + i] += (Mathf.Sin(i * 0.5f) * 0.4f + (float)rng.NextDouble() - 0.5f) * Mathf.Exp(-i / 130f) * 0.8f;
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

        // off: from the hero to the place. Far away is quieter, left and right are heard. The same sound does not pile up.
        public void At(AudioClip c, Vector3 off, float volume)
        {
            float far = off.magnitude, loud = volume * Mathf.Clamp01(1.15f - far / 24) * Mathf.Clamp01(1.3f - far / 14 * 0.5f), time;
            if (loud < 0.03f || last.TryGetValue(c, out time) && Time.unscaledTime - time < (far < 1 ? 0.02f : 0.045f)) return;
            last[c] = Time.unscaledTime;
            AudioSource s = voices[next = (next + 1) % voices.Length];
            s.panStereo = Mathf.Clamp(off.x / 14, -0.7f, 0.7f);
            s.pitch = Random.Range(0.95f, 1.06f);
            s.PlayOneShot(c, loud * Settings.Sound);
        }

        public void Gun(GunDef g, Vector3 off, bool own) { At(guns[g.Id], off, own ? 0.62f : 0.42f); }
    }
}
