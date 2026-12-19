using UnityEngine;

namespace Game4Upgrade
{
    /// <summary>
    /// The two volume knobs on the TV: SFX (impacts, explosions and the gameplay jingles for pickups and
    /// lives) and Music (the level-start, level-complete and game-over fanfares). Each is 0-1, 1 = the
    /// original loudness, and is remembered between sessions.
    /// </summary>
    public static class AudioLevels
    {
        private const string sfxKey = "BreakoutUpgradeSfxVolume";
        private const string musicKey = "BreakoutUpgradeMusicVolume";

        private static bool loaded;
        private static float sfx = 1.0f;
        private static float music = 1.0f;

        public static float Sfx
        {
            get
            {
                Load();
                return sfx;
            }
            set
            {
                Load();
                sfx = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(sfxKey, sfx);
            }
        }

        public static float Music
        {
            get
            {
                Load();
                return music;
            }
            set
            {
                Load();
                music = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(musicKey, music);
            }
        }

        private static void Load()
        {
            if (loaded)
            {
                return;
            }

            sfx = Mathf.Clamp01(PlayerPrefs.GetFloat(sfxKey, 1.0f));
            music = Mathf.Clamp01(PlayerPrefs.GetFloat(musicKey, 1.0f));
            loaded = true;
        }
    }
}
