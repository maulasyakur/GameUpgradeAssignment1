using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SpaceShooter
{
    public enum Rarity { Common, Rare, Epic }

    public enum UpgradeEffect { None, HomingMissiles }

    /// <summary>
    /// An in-run upgrade card. Lost when the run ends. Once maxed, a card with overflow values keeps appearing as a
    /// smaller repeatable bonus, so player power never stops growing in an endless run.
    /// </summary>
    [CreateAssetMenu(menuName = "Space Shooter/Run Upgrade")]
    public class RunUpgrade : ScriptableObject
    {
        public string displayName = "Upgrade";
        [TextArea] public string description = "";
        public Sprite icon;
        public Rarity rarity = Rarity.Common;
        [Min(1)] public int maxStacks = 5;
        public List<StatModifier> modifiers = new List<StatModifier>();
        [Tooltip("HP restored when picked.")]
        public float heal;
        public UpgradeEffect effect = UpgradeEffect.None;

        [Header("Overflow (repeatable after max stacks)")]
        public List<StatModifier> overflowModifiers = new List<StatModifier>();
        public float overflowHeal;
        [Tooltip("Apply the card's effect again on each overflow pick (e.g. Homing Missiles fire faster).")]
        public bool overflowRepeatsEffect;

        public bool HasOverflow => overflowModifiers.Count > 0 || overflowHeal > 0f || overflowRepeatsEffect;

        /// <summary>Card text for the overflow version, built from its values.</summary>
        public string OverflowDescription
        {
            get
            {
                var parts = overflowModifiers.Select(m => m.Describe()).ToList();
                if (overflowHeal > 0f) parts.Add($"Repair {overflowHeal:0.#} HP");
                if (overflowRepeatsEffect && effect == UpgradeEffect.HomingMissiles) parts.Add("Missiles fire faster");
                return string.Join(". ", parts) + ". Repeatable.";
            }
        }

        public static readonly Color OverflowColor = new Color(1f, 0.78f, 0.25f);

        public static Color RarityColor(Rarity r)
        {
            switch (r)
            {
                case Rarity.Rare: return new Color(0.35f, 0.65f, 1f);
                case Rarity.Epic: return new Color(0.8f, 0.45f, 1f);
                default: return new Color(0.75f, 0.8f, 0.85f);
            }
        }
    }
}
