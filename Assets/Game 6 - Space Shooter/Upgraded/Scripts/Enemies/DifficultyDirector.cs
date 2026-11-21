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
            if (Hitbox.All(Team.Enemy).Count >= settings.maxEnemiesAlive) return;
            if (Random.value < settings.asteroidChance)
            {
                factory.SpawnAsteroid(RandomTopPosition(), HpMultiplier(d));
                return;
            }
            SpawnSquad(d);
        }

        // ---------------------------------------------------------------- squads

        private enum Formation { Line, Vee, Column, Cluster }

        /// <summary>
        /// A group sharing one design (so it reads as a unit), entering in a formation. Squads grow with threat,
        /// which is what fills the screen late in a run.
        /// </summary>
        private void SpawnSquad(float d)
        {
            int size = SquadSize(d);
            EnemyBlueprint bp = factory.Design(Budget(d), TierWeights(d), HpMultiplier(d), false);
            List<Vector2> offsets = FormationOffsets((Formation)Random.Range(0, 4), size, settings.formationSpacing);

            float halfSpan = 0f;
            foreach (Vector2 o in offsets) halfSpan = Mathf.Max(halfSpan, Mathf.Abs(o.x));
            float limit = Mathf.Max(0f, ScreenBounds.HalfWidth - 0.8f - halfSpan);
            float centerX = Random.Range(-limit, limit);
            float top = ScreenBounds.HalfHeight + 1f;

            foreach (Vector2 o in offsets) factory.Spawn(bp, new Vector2(centerX + o.x, top + o.y));
        }

        private int SquadSize(float d)
        {
            int max = Mathf.Clamp(1 + Mathf.FloorToInt((d - 1f) * settings.squadSizePerThreat), 1, settings.maxSquadSize);
            return Random.Range(Mathf.Max(1, max / 2), max + 1);
        }

        /// <summary>Offsets relative to the squad's entry point. Y is always >= 0 so members enter from above in order.</summary>
        private static List<Vector2> FormationOffsets(Formation formation, int count, float spacing)
        {
            var offsets = new List<Vector2>(count);
            for (int i = 0; i < count; i++)
            {
                switch (formation)
                {
                    case Formation.Line:
                        offsets.Add(new Vector2((i - (count - 1) / 2f) * spacing, 0f));
                        break;
                    case Formation.Vee:
                        int rank = (i + 1) / 2;
                        float side = i % 2 == 1 ? -1f : 1f;
                        offsets.Add(new Vector2(rank * spacing * side, rank * spacing * 0.8f));
                        break;
                    case Formation.Column:
                        bool twoWide = count > 4;
                        float x = twoWide ? (i % 2 == 0 ? -0.5f : 0.5f) * spacing : 0f;
                        offsets.Add(new Vector2(x, (twoWide ? i / 2 : i) * spacing));
                        break;
                    default:
                        float radius = spacing * Mathf.Sqrt(count) * 0.6f;
                        Vector2 p = Random.insideUnitCircle * radius;
                        offsets.Add(new Vector2(p.x, p.y + radius));
                        break;
                }
            }
            return offsets;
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
