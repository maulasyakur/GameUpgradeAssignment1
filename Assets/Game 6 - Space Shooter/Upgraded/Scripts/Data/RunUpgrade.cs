using System.Collections.Generic;
using UnityEngine;

namespace SpaceShooter
{
    public enum Rarity { Common, Rare, Epic }

    public enum UpgradeEffect { None, HomingMissiles }

    /// <summary>An in-run upgrade card. Lost when the run ends.</summary>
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
