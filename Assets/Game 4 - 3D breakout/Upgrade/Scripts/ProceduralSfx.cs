using UnityEngine;

namespace Game4Upgrade
{
    /// <summary>
    /// Tiny runtime sound generator, used as a fallback when no AudioClip is assigned in the Inspector.
    /// Lets effects have a sound without needing any audio asset.
    /// </summary>
    public static class ProceduralSfx
    {
        private const int SampleRate = 44100;

        /// <summary>A short low-passed noise burst with a falling thump underneath.</summary>
        public static AudioClip Explosion(string clipName, float duration, float amplitude)
        {
            int count = Mathf.CeilToInt(duration * SampleRate);
            float[] data = new float[count];
            System.Random random = new System.Random(7);
            float lowPass = 0.0f;
            double thumpPhase = 0.0;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float progress = t / duration;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);

                // The filter closes over time, so the rumble gets duller as it fades.
                float coefficient = Mathf.Lerp(0.6f, 0.03f, Mathf.Sqrt(progress));
                lowPass += (noise - lowPass) * coefficient;

                float thumpFrequency = Mathf.Lerp(110.0f, 35.0f, progress);
                thumpPhase += 2.0 * System.Math.PI * thumpFrequency / SampleRate;
                float thump = (float)System.Math.Sin(thumpPhase) * Mathf.Exp(-t * 9.0f);
                float crack = noise * Mathf.Exp(-t * 60.0f) * 0.5f;

                float sample = lowPass * 1.6f * Mathf.Exp(-t * 7.0f) + thump * 0.6f + crack;
                data[i] = Mathf.Clamp(sample * amplitude, -1.0f, 1.0f);
            }

            return CreateClip(clipName, data);
        }

        private static AudioClip CreateClip(string clipName, float[] data)
        {
            AudioClip clip = AudioClip.Create(clipName, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
