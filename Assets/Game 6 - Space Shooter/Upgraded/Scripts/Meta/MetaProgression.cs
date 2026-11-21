using System.Collections.Generic;
using UnityEngine;

namespace SpaceShooter
{
    /// <summary>Hangar rules: buying shop levels and modules, the loadout, and applying it all to a new run.</summary>
    public static class MetaProgression
    {
        private static SaveData Save => SaveSystem.Data;

        // ---------------------------------------------------------------- shop

        public static int LevelOf(ShopItem item)
        {
            ShopLevel entry = Save.shopLevels.Find(s => s.id == item.id);
            return entry != null ? entry.level : 0;
        }

        public static bool IsMaxed(ShopItem item) => LevelOf(item) >= item.maxLevel;
        public static int NextCost(ShopItem item) => item.CostForLevel(LevelOf(item));

        public static bool TryBuy(ShopItem item)
        {
            if (IsMaxed(item)) return false;
            int cost = NextCost(item);
            if (Save.money < cost) return false;
            Save.money -= cost;
            ShopLevel entry = Save.shopLevels.Find(s => s.id == item.id);
            if (entry == null) Save.shopLevels.Add(entry = new ShopLevel { id = item.id });
            entry.level++;
            SaveSystem.Save();
            return true;
        }

        // ---------------------------------------------------------------- modules

        public static bool Owns(ModuleDefinition m) => Save.ownedModules.Contains(m.id);
        public static bool IsEquipped(ModuleDefinition m) => Save.equippedModules.Contains(m.id);

        public static bool TryBuy(ModuleDefinition m)
        {
            if (Owns(m) || Save.money < m.cost) return false;
            Save.money -= m.cost;
            Save.ownedModules.Add(m.id);
            SaveSystem.Save();
            return true;
        }

        /// <summary>Equips into a free slot or unequips. Returns false if all slots are full.</summary>
        public static bool ToggleEquip(ModuleDefinition m, int slots)
        {
            if (!Owns(m)) return false;
            if (IsEquipped(m))
            {
                Save.equippedModules.Remove(m.id);
            }
            else
            {
                if (Save.equippedModules.Count >= slots) return false;
                Save.equippedModules.Add(m.id);
            }
            SaveSystem.Save();
            return true;
        }

        // ---------------------------------------------------------------- run setup

        public struct Loadout
        {
            public List<ModuleDefinition> Modules;
            public bool HeadStart;
        }

        /// <summary>Applies owned shop levels and equipped modules to a fresh stat block.</summary>
        public static Loadout ApplyTo(PlayerStats stats, GameConfig config)
        {
            var loadout = new Loadout { Modules = new List<ModuleDefinition>() };
            foreach (ShopItem item in config.shopItems)
            {
                if (item == null) continue;
                int level = LevelOf(item);
                for (int i = 0; i < level; i++) stats.AddRange(item.perLevel);
                if (level > 0 && item.effect == ShopEffect.HeadStart) loadout.HeadStart = true;
            }

            foreach (string id in Save.equippedModules)
            {
                ModuleDefinition m = config.FindModule(id);
                if (m == null) continue;
                stats.AddRange(m.modifiers);
                loadout.Modules.Add(m);
            }
            return loadout;
        }

        /// <summary>Banks a finished run. Returns the money earned.</summary>
        public static int CompleteRun(int score, float time, float moneyMultiplier, EconomySettings economy, out bool newHighScore)
        {
            int earned = Mathf.RoundToInt(score * economy.moneyPerScore * moneyMultiplier);
            newHighScore = score > Save.highScore;
            Save.money += earned;
            Save.totalRuns++;
            Save.highScore = Mathf.Max(Save.highScore, score);
            Save.bestTime = Mathf.Max(Save.bestTime, time);
            SaveSystem.Save();
            return earned;
        }
    }
}
