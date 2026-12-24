using UnityEngine;

namespace RuneTrap
{
    // All sounds are generated in code, so there are no audio files to license.
    public class Sounds
    {
        readonly AudioSource source;
        public readonly AudioClip Hit, Swing, Shoot, Cast, Blast, Heal, Win, Lose, Click, Ice, Zap, Horn, Step;

        public Sounds(GameObject host)
        {
            source = host.AddComponent<AudioSource>();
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
        }

        static AudioClip Make(string name, float seconds, float from, float to, float noise)
        {
            const int rate = 22050;
            var data = new float[(int)(seconds * rate)];
            var rng = new System.Random(name.GetHashCode());
            float phase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / data.Length;
                phase += Mathf.Lerp(from, to, t) / rate * Mathf.PI * 2;
                float n = (float)rng.NextDouble() * 2 - 1;
                data[i] = Mathf.Lerp(Mathf.Sin(phase), n, noise) * (1 - t) * (1 - t) * 0.5f;
            }
            AudioClip c = AudioClip.Create(name, data.Length, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }

        public void Play(AudioClip c, float volume = 0.7f) { source.PlayOneShot(c, volume * Settings.Sound); }
    }
}
