using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceShooter
{
    public enum Stat
    {
        MaxHealth,
        Damage,
        FireRate,
        MoveSpeed,
        ProjectileCount,
        Pierce,
        ArmorPenetration, // fraction of enemy armor ignored (0.1 = 10%)
        CritChance,
        PickupRadius,
        ShieldCharges,
        MoneyMultiplier,
        Rerolls,
    }

    /// <summary>One change to one stat. Final = (base + sum of Flat) * (1 + sum of Percent).</summary>
    [Serializable]
    public struct StatModifier
    {
        public Stat stat;
        public float flat;
        [Tooltip("0.1 = +10%")] public float percent;

        public StatModifier(Stat stat, float flat, float percent = 0f)
        {
            this.stat = stat;
            this.flat = flat;
            this.percent = percent;
        }

        public string Describe()
        {
            string label = StatInfo.Label(stat);
            if (Mathf.Abs(percent) > 0.0001f)
                return $"{(percent > 0 ? "+" : "")}{Mathf.RoundToInt(percent * 100)}% {label}";
            return $"{(flat > 0 ? "+" : "")}{StatInfo.Format(stat, flat)} {label}";
        }
    }

    public static class StatInfo
    {
        public static string Label(Stat s)
        {
            switch (s)
            {
                case Stat.MaxHealth: return "Max HP";
                case Stat.Damage: return "Damage";
                case Stat.FireRate: return "Fire Rate";
                case Stat.MoveSpeed: return "Speed";
                case Stat.ProjectileCount: return "Lasers per shot";
                case Stat.Pierce: return "Pierce";
                case Stat.ArmorPenetration: return "Armor Penetration";
                case Stat.CritChance: return "Crit Chance";
                case Stat.PickupRadius: return "Pickup Radius";
                case Stat.ShieldCharges: return "Shield";
                case Stat.MoneyMultiplier: return "Money";
                case Stat.Rerolls: return "Reroll";
                default: return s.ToString();
            }
        }

        public static string Format(Stat s, float value)
        {
            if (s == Stat.CritChance || s == Stat.ArmorPenetration) return $"{Mathf.RoundToInt(value * 100)}%";
            return Mathf.Approximately(value, Mathf.Round(value)) ? Mathf.RoundToInt(value).ToString() : value.ToString("0.#");
        }
    }

    /// <summary>
    /// The single source of truth for the player's numbers:
    /// base values + permanent shop upgrades + equipped modules + in-run upgrades.
    /// </summary>
    public class PlayerStats
    {
        private readonly Dictionary<Stat, float> baseValues = new Dictionary<Stat, float>();
        private readonly List<StatModifier> modifiers = new List<StatModifier>();

        public event Action Changed;

        public PlayerStats(IEnumerable<StatModifier> baseLine)
        {
            foreach (Stat s in Enum.GetValues(typeof(Stat))) baseValues[s] = 0f;
            foreach (StatModifier m in baseLine) baseValues[m.stat] = m.flat;
        }

        public void Add(StatModifier modifier)
        {
            modifiers.Add(modifier);
            Changed?.Invoke();
        }

        public void AddRange(IEnumerable<StatModifier> mods)
        {
            modifiers.AddRange(mods);
            Changed?.Invoke();
        }

        public float Get(Stat stat)
        {
            float flat = baseValues[stat];
            float percent = 0f;
            for (int i = 0; i < modifiers.Count; i++)
            {
                if (modifiers[i].stat != stat) continue;
                flat += modifiers[i].flat;
                percent += modifiers[i].percent;
            }
            return flat * (1f + percent);
        }

        public int GetInt(Stat stat) => Mathf.Max(0, Mathf.RoundToInt(Get(stat)));
    }
}
