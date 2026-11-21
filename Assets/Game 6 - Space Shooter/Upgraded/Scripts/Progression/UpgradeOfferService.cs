using System.Collections.Generic;
using UnityEngine;

namespace SpaceShooter
{
    /// <summary>Rolls level-up cards (weighted by rarity, respecting max stacks) and applies the chosen one.</summary>
    public class UpgradeOfferService
    {
        private readonly GameConfig config;
        private readonly Dictionary<RunUpgrade, int> stacks = new Dictionary<RunUpgrade, int>();

        public UpgradeOfferService(GameConfig config) { this.config = config; }

        public int StacksOf(RunUpgrade u) => stacks.TryGetValue(u, out int n) ? n : 0;

        public List<RunUpgrade> Roll(int count)
        {
            var pool = new List<RunUpgrade>();
            foreach (RunUpgrade u in config.runUpgrades)
                if (u != null && StacksOf(u) < u.maxStacks) pool.Add(u);

            var result = new List<RunUpgrade>();
            while (result.Count < count && pool.Count > 0)
            {
                float total = 0f;
                foreach (RunUpgrade u in pool) total += Weight(u);
                float roll = Random.value * total;
                RunUpgrade chosen = pool[pool.Count - 1];
                foreach (RunUpgrade u in pool)
                {
                    roll -= Weight(u);
                    if (roll <= 0f) { chosen = u; break; }
                }
                result.Add(chosen);
                pool.Remove(chosen);
            }
            return result;
        }

        private float Weight(RunUpgrade u)
        {
            EconomySettings e = config.economy;
            switch (u.rarity)
            {
                case Rarity.Rare: return e.rareWeight;
                case Rarity.Epic: return e.epicWeight;
                default: return e.commonWeight;
            }
        }

        public void Apply(RunUpgrade u, PlayerShip ship)
        {
            stacks[u] = StacksOf(u) + 1;
            ship.Stats.AddRange(u.modifiers);
            if (u.heal > 0f) ship.Health.Heal(u.heal);

            if (u.effect == UpgradeEffect.HomingMissiles)
            {
                HomingLauncher launcher = ship.GetComponent<HomingLauncher>();
                if (launcher == null)
                {
                    launcher = ship.gameObject.AddComponent<HomingLauncher>();
                    launcher.Init(ship);
                }
                else
                {
                    launcher.Level++;
                }
            }
        }
    }
}
