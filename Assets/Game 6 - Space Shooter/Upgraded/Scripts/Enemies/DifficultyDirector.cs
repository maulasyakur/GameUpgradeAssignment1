using System.Collections.Generic;
using UnityEngine;

namespace SpaceShooter
{
    /// <summary>
    /// Endless pacing. Computes threat D from time and kills, then spawns enemies whose budget, tier mix,
    /// HP and spawn rate all scale with D. Every few minutes an elite wave arrives, followed by a breather.
    /// </summary>
    public class DifficultyDirector : MonoBehaviour
    {
        private const int MaxElitesPerWave = 3;

        [SerializeField] private GameConfig config;
        [SerializeField] private EnemyFactory factory;
        [SerializeField] private RunController run;
        private DifficultySettings settings;
        private readonly List<Enemy> elites = new List<Enemy>();
        private readonly float[] tierWeights = new float[3];

        private float spawnTimer = 1.2f;
        private float eliteTimer;
        private float breatherTimer;
        private bool warned;
        private bool eliteWaveActive;
        private int eliteWaves;

        /// <summary>Extra threat added from the dev panel.</summary>
        public float ThreatBonus { get; set; }
        public float Threat => 1f + run.Elapsed / settings.secondsPerThreat + run.Kills * settings.threatPerKill + ThreatBonus;
        public bool InBreather => breatherTimer > 0f;
        public float SecondsToElite => Mathf.Max(0f, settings.eliteInterval - eliteTimer);

        private void Awake() => settings = config.difficulty;

        private void Update()
        {
            if (run == null || !run.IsPlaying) return;
            float dt = Time.deltaTime;

            TickElites(dt);

            if (breatherTimer > 0f)
            {
                breatherTimer -= dt;
                return;
            }

            spawnTimer -= dt / (eliteWaveActive ? settings.eliteSpawnSlowdown : 1f);
            if (spawnTimer > 0f) return;

            float d = Threat;
            spawnTimer = Mathf.Max(settings.spawnIntervalMin, settings.spawnIntervalBase / (1f + settings.spawnIntervalFactor * d));
            SpawnNormal(d);
        }

        private void TickElites(float dt)
        {
            eliteTimer += dt;
            if (!warned && eliteTimer >= settings.eliteInterval - settings.eliteWarningTime)
            {
                warned = true;
                GameEvents.RaiseEliteWarning();
            }
            if (eliteTimer >= settings.eliteInterval)
            {
                eliteTimer = 0f;
                warned = false;
                SpawnEliteWave(Threat);
            }

            if (!eliteWaveActive) return;
            elites.RemoveAll(e => e == null || e.IsDead);
            if (elites.Count == 0)
            {
                eliteWaveActive = false;
                breatherTimer = settings.breatherDuration;
                GameEvents.RaiseEliteWaveCleared();
            }
        }

        private void SpawnNormal(float d)
        {
            Vector2 pos = RandomTopPosition();
            if (Random.value < settings.asteroidChance)
            {
                factory.SpawnAsteroid(pos, HpMultiplier(d));
                return;
            }
            EnemyBlueprint bp = factory.Design(Budget(d), TierWeights(d), HpMultiplier(d), false);
            factory.Spawn(bp, pos);
        }


        private void SpawnEliteWave(float d)
        {
            int count = Mathf.Min(MaxElitesPerWave, 1 + eliteWaves / 2);
            eliteWaves++;
            for (int i = 0; i < count; i++)
            {
                float x = count == 1 ? 0f : Mathf.Lerp(-ScreenBounds.HalfWidth * 0.6f, ScreenBounds.HalfWidth * 0.6f, i / (float)(count - 1));
                EnemyBlueprint bp = factory.Design(Budget(d) * settings.eliteBudgetMultiplier, TierWeights(d), HpMultiplier(d), true);
                elites.Add(factory.Spawn(bp, new Vector2(x, ScreenBounds.HalfHeight + 1.5f)));
            }
            eliteWaveActive = true;
        }

        // ---------------------------------------------------------------- dev panel hooks

        public void DevSpawnEnemy() => SpawnNormalEnemy(Threat);
        public void DevSpawnAsteroid() => factory.SpawnAsteroid(RandomTopPosition(), HpMultiplier(Threat));
        public void DevSpawnEliteWave()
        {
            eliteTimer = 0f;
            warned = false;
            GameEvents.RaiseEliteWarning();
            SpawnEliteWave(Threat);
        }

        private void SpawnNormalEnemy(float d)
        {
            EnemyBlueprint bp = factory.Design(Budget(d), TierWeights(d), HpMultiplier(d), false);
            factory.Spawn(bp, RandomTopPosition());
        }

        private float Budget(float d) => settings.budgetBase + settings.budgetPerThreat * d;
        private float HpMultiplier(float d) => 1f + settings.hpPerThreat * d;

        private float[] TierWeights(float d)
        {
            tierWeights[0] = Mathf.Max(0f, settings.tier1Weight.Evaluate(d));
            tierWeights[1] = Mathf.Max(0f, settings.tier2Weight.Evaluate(d));
            tierWeights[2] = Mathf.Max(0f, settings.tier3Weight.Evaluate(d));
            return tierWeights;
        }

        private static Vector2 RandomTopPosition()
        {
            float x = Random.Range(-ScreenBounds.HalfWidth + 0.8f, ScreenBounds.HalfWidth - 0.8f);
            return new Vector2(x, ScreenBounds.HalfHeight + 1f);
        }
    }
}
