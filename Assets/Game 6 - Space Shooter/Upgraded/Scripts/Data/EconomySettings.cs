using UnityEngine;

namespace SpaceShooter
{
    /// <summary>Score and money rules. Money at death = score * moneyPerScore * Money multiplier stat.</summary>
    [CreateAssetMenu(menuName = "Space Shooter/Economy Settings")]
    public class EconomySettings : ScriptableObject
    {
        [Header("Score")]
        public int pointsPerBudget = 10;
        public int eliteScoreMultiplier = 5;
        public int survivalPointsPerSecond = 10;

        [Header("Money")]
        public float moneyPerScore = 0.06f;

        [Header("XP")]
        public int firstLevelXp = 5;
        public float xpGrowth = 1.25f;
        public float xpPerBudget = 0.5f;
        public int eliteXpMultiplier = 5;

        [Header("Upgrade rarity weights")]
        public float commonWeight = 60f;
        public float rareWeight = 30f;
        public float epicWeight = 10f;

        public int XpForLevel(int level)
        {
            return Mathf.Max(1, Mathf.RoundToInt(firstLevelXp * Mathf.Pow(xpGrowth, level - 1)));
        }
    }
}
