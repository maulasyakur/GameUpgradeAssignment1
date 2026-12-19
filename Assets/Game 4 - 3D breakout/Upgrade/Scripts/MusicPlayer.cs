using UnityEngine;
using UnityEngine.Audio;

namespace Game4Upgrade
{
    /// <summary>
    /// Looping background music with a crossfade when the track changes. Two audio sources take turns:
    /// the new track fades in while the old one fades out. Volume follows the TV's MUSIC knob
    /// (AudioLevels.Music) every frame, so turning the knob is heard straight away.
    /// Fades use unscaled time, so slow-time doesn't stretch them; the pitch is set from outside
    /// (BreakoutGame lowers it during slow-time along with every other sound).
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        private const float fadeSeconds = 1.2f;

        private readonly AudioSource[] sources = new AudioSource[2];
        private readonly float[] fades = new float[2];
        private AudioClip current;
        private int active;
        private float baseVolume = 0.3f;

        /// <summary>1 = normal speed; lowered during slow-time.</summary>
        public float Pitch { get; set; }

        /// <summary>True while a track is selected (even if the MUSIC knob is turned all the way down).</summary>
        public bool HasTrack
        {
            get { return current != null; }
        }

        public void Setup(AudioMixerGroup mixerGroup, float volume)
        {
            baseVolume = volume;
            Pitch = 1.0f;

            for (int i = 0; i < sources.Length; i++)
            {
                GameObject child = new GameObject("Music " + i);
                child.transform.SetParent(transform, false);
                AudioSource source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0.0f;
                source.volume = 0.0f;
                source.outputAudioMixerGroup = mixerGroup;
                sources[i] = source;
            }
        }

        /// <summary>Crossfades to <paramref name="clip"/>. Does nothing if it is already the current track; null fades the music out.</summary>
        public void Play(AudioClip clip)
        {
            if (clip == current)
            {
                return;
            }

            current = clip;
            if (clip == null)
            {
                return;
            }

            active = 1 - active;
            AudioSource next = sources[active];
            next.clip = clip;
            next.time = 0.0f;
            fades[active] = 0.0f;
            next.Play();
        }

        private void Update()
        {
            float step = Time.unscaledDeltaTime / fadeSeconds;
            float level = AudioLevels.Music * baseVolume;

            for (int i = 0; i < sources.Length; i++)
            {
                float target = (i == active && current != null) ? 1.0f : 0.0f;
                fades[i] = Mathf.MoveTowards(fades[i], target, step);

                AudioSource source = sources[i];
                source.volume = fades[i] * level;
                source.pitch = Pitch;

                if (fades[i] <= 0.0f && target <= 0.0f && source.isPlaying)
                {
                    source.Stop();
                }
            }
        }
    }
}
