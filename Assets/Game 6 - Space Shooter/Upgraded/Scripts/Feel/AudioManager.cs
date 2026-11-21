using UnityEngine;

namespace SpaceShooter
{
    /// <summary>
    /// Pooled one-shot audio. Uses the Kenney clips, plus explosion and pickup sounds synthesized in code
    /// (the pack ships no explosion sound).
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        private const int Voices = 12;
        private const int SampleRate = 22050;

        public static AudioManager Instance { get; private set; }

        [SerializeField] private GameConfig config;
        private AudioSource[] sources;
        private int next;
        private AudioClip explosionSmall;
        private AudioClip explosionBig;
        private AudioClip pickup;
        private float lastPlayerShot;
        private float lastEnemyShot;
        private float lastPickup;

        private void Awake()
        {
            Instance = this;
            sources = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                sources[i] = gameObject.AddComponent<AudioSource>();
                sources[i].playOnAwake = false;
            }
            explosionSmall = SynthExplosion("ExplosionSmall", 0.35f, 900f);
            explosionBig = SynthExplosion("ExplosionBig", 0.9f, 500f);
            pickup = SynthBlip("Pickup", 0.07f, 1200f, 1800f);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Play(AudioClip clip, float volume = 1f, float pitchVariance = 0.05f)
        {
            if (clip == null || sources == null) return;
            AudioSource s = sources[next];
            next = (next + 1) % sources.Length;
            s.pitch = 1f + Random.Range(-pitchVariance, pitchVariance);
            s.volume = volume;
            s.clip = clip;
            s.Play();
        }

        public void PlayPlayerShot()
        {
            if (Time.time - lastPlayerShot < 0.07f) return;
            lastPlayerShot = Time.time;
            Play(config.sfxPlayerLaser, 0.35f, 0.08f);
        }

        public void PlayEnemyShot()
        {
            if (Time.time - lastEnemyShot < 0.1f) return;
            lastEnemyShot = Time.time;
            Play(config.sfxEnemyLaser, 0.25f, 0.1f);
        }

        public void PlayPickup()
        {
            if (Time.time - lastPickup < 0.04f) return;
            lastPickup = Time.time;
            Play(pickup, 0.3f, 0.15f);
        }

        public void PlayExplosion(bool big) => Play(big ? explosionBig : explosionSmall, big ? 0.9f : 0.5f, 0.15f);

        // ---------------------------------------------------------------- synthesis

        private static AudioClip SynthExplosion(string name, float seconds, float cutoff)
        {
            int n = Mathf.RoundToInt(SampleRate * seconds);
            var data = new float[n];
            float low = 0f;
            float alpha = cutoff / (cutoff + SampleRate / (2f * Mathf.PI));
            var rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                low += alpha * (noise - low); // one-pole low-pass for a rumbly boom
                float envelope = Mathf.Pow(1f - t, 2.5f);
                float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(90f, 30f, t) * i / SampleRate) * Mathf.Pow(1f - t, 6f);
                data[i] = Mathf.Clamp((low * 2.2f + thump * 0.6f) * envelope, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthBlip(string name, float seconds, float fromHz, float toHz)
        {
            int n = Mathf.RoundToInt(SampleRate * seconds);
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                phase += 2f * Mathf.PI * Mathf.Lerp(fromHz, toHz, t) / SampleRate;
                data[i] = Mathf.Sin(phase) * (1f - t) * 0.6f;
            }
            AudioClip clip = AudioClip.Create(name, n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
