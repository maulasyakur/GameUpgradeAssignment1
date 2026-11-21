using UnityEngine;

namespace SpaceShooter
{
    /// <summary>
    /// Tuning for the endless difficulty ramp. One value, D (threat), drives everything:
    /// D = 1 + seconds / secondsPerThreat + kills * threatPerKill.
    /// </summary>
    [CreateAssetMenu(menuName = "Space Shooter/Difficulty Settings")]
    public class DifficultySettings : ScriptableObject
    {
        [Header("Threat")]
        public float secondsPerThreat = 40f;
        [Tooltip("Keep at or near 0: threat from kills punishes strong builds by speeding up their own difficulty.")]
        public float threatPerKill = 0f;

        [Header("Enemy budget = budgetBase + budgetPerThreat * D")]
        public float budgetBase = 2f;
        public float budgetPerThreat = 1.5f;

        [Header("Spawn interval = max(min, base / (1 + factor * D))")]
        public float spawnIntervalBase = 1.6f;
        public float spawnIntervalFactor = 0.15f;
        public float spawnIntervalMin = 0.3f;
        [Range(0, 1)] public float asteroidChance = 0.12f;

        [Header("Enemies outscale the player: HP x (1 + hpPerThreat * D)")]
        public float hpPerThreat = 0.06f;

        [Header("Tier weights by threat (x axis = D)")]
        public AnimationCurve tier1Weight = new AnimationCurve(new Keyframe(1, 1), new Keyframe(6, 0));
        public AnimationCurve tier2Weight = new AnimationCurve(new Keyframe(2, 0), new Keyframe(5, 1), new Keyframe(12, 0.5f));
        public AnimationCurve tier3Weight = new AnimationCurve(new Keyframe(4, 0), new Keyframe(9, 1), new Keyframe(20, 1.5f));

        [Header("Elite waves")]
        public float eliteInterval = 90f;
        public float eliteWarningTime = 3f;
        public float eliteBudgetMultiplier = 3f;
        public float eliteScale = 1.6f;
        [Tooltip("Normal spawns are slowed by this factor while elites are alive.")]
        public float eliteSpawnSlowdown = 2f;
        public float breatherDuration = 5f;
    }
}
