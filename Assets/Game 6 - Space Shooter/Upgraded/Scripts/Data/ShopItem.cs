using System.Collections.Generic;
using UnityEngine;

namespace SpaceShooter
{
    public enum ShopEffect { None, HeadStart }

    /// <summary>A permanent, levelled hangar upgrade. Cost of next level = baseCost * costGrowth^level.</summary>
    [CreateAssetMenu(menuName = "Space Shooter/Shop Item")]
    public class ShopItem : ScriptableObject
    {
        public string id = "item";
        public string displayName = "Item";
        [TextArea] public string description = "";
        public Sprite icon;
        [Min(1)] public int maxLevel = 3;
        [Min(0)] public int baseCost = 50;
        [Min(1)] public float costGrowth = 1.7f;
        [Tooltip("Applied once per level owned.")]
        public List<StatModifier> perLevel = new List<StatModifier>();
        public ShopEffect effect = ShopEffect.None;

        public int CostForLevel(int currentLevel) => Mathf.RoundToInt(baseCost * Mathf.Pow(costGrowth, currentLevel));
    }
}
