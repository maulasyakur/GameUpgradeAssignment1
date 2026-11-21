using System.Collections.Generic;
using UnityEngine;

namespace SpaceShooter
{
    /// <summary>
    /// Rolls level-up cards (weighted by rarity, respecting max stacks) and applies the chosen one.
    /// Maxed cards with overflow values stay in the pool as repeatable bonuses, so the picker never runs dry.
    /// </summary>
    public class UpgradeOfferService
    {
        private readonly GameConfig config;
        private readonly Dictionary<RunUpgrade, int> stacks = new Dictionary<RunUpgrade, int>();

        public UpgradeOfferService(GameConfig config) { this.config = config; }

        /// <summary>Overflow picks are rolled less often so fresh upgrades still show up first.</summary>
        private const float OverflowWeightFactor = 0.6f;

        public int StacksOf(RunUpgrade u) => stacks.TryGetValue(u, out int n) ? n : 0;
        public bool IsOverflow(RunUpgrade u) => StacksOf(u) >= u.maxStacks;
        public int OverflowCount(RunUpgrade u) => Mathf.Max(0, StacksOf(u) - u.maxStacks);
        public bool CanOffer(RunUpgrade u) => u != null && (!IsOverflow(u) || u.HasOverflow);

        public List<RunUpgrade> Roll(int count)
        {
            var pool = new List<RunUpgrade>();
            foreach (RunUpgrade u in config.runUpgrades)
                if (CanOffer(u)) pool.Add(u);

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
            float weight;
            switch (u.rarity)
            {
                case Rarity.Rare: weight = e.rareWeight; break;
                case Rarity.Epic: weight = e.epicWeight; break;
                default: weight = e.commonWeight; break;
            }
            return IsOverflow(u) ? weight * OverflowWeightFactor : weight;
        }

        public void Apply(RunUpgrade u, PlayerShip ship)
        {
            bool overflow = IsOverflow(u);
            stacks[u] = StacksOf(u) + 1;

            if (overflow)
            {
                ship.Stats.AddRange(u.overflowModifiers);
                if (u.overflowHeal > 0f) ship.Health.Heal(u.overflowHeal);
                if (u.overflowRepeatsEffect) ApplyEffect(u, ship);
                return;
            }

            ship.Stats.AddRange(u.modifiers);
            if (u.heal > 0f) ship.Health.Heal(u.heal);
            ApplyEffect(u, ship);
        }

        private static void ApplyEffect(RunUpgrade u, PlayerShip ship)
        {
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
