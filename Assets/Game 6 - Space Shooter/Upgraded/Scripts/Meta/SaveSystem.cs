using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SpaceShooter
{
    [Serializable]
    public class ShopLevel
    {
        public string id;
        public int level;
    }

    /// <summary>Everything that survives between runs.</summary>
    [Serializable]
    public class SaveData
    {
        public int money;
        public int highScore;
        public float bestTime;
        public int totalRuns;
        public List<ShopLevel> shopLevels = new List<ShopLevel>();
        public List<string> ownedModules = new List<string>();
        public List<string> equippedModules = new List<string>();
    }

    /// <summary>Loads and saves <see cref="SaveData"/> as JSON in the persistent data folder.</summary>
    public static class SaveSystem
    {
        private const string FileName = "spaceshooter_save.json";
        private static SaveData data;

        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        public static SaveData Data
        {
            get
            {
                if (data == null) Load();
                return data;
            }
        }

        public static void Load()
        {
            try
            {
                data = File.Exists(FilePath) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath)) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Space Shooter save could not be read, starting fresh. {e.Message}");
                data = null;
            }
            if (data == null) data = new SaveData();
        }

        public static void Save()
        {
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(Data, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Space Shooter save failed: {e.Message}");
            }
        }

        public static void ResetProgress()
        {
            data = new SaveData();
            Save();
        }
    }
}
