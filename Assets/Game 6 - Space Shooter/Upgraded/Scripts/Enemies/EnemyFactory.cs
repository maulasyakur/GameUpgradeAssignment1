using System.Collections.Generic;
using UnityEngine;

namespace SpaceShooter
{
    /// <summary>
    /// Designs enemies by spending a budget on parts (hull, movement, weapon, then optional armor and special),
    /// then assembles the GameObject with visuals that communicate the design:
    /// color = tier, outline = armor, turret = weapon, icon = special.
    /// </summary>
    public class EnemyFactory : MonoBehaviour
    {
        private const int MaxEnemiesForMinis = 70;
        private const float LeftoverBudgetHpBonus = 0.1f;

        public static EnemyFactory Instance { get; private set; }

        [SerializeField] private GameConfig config;
        private EconomySettings economy;
        private DifficultySettings difficulty;
        private MovementPart asteroidDrift;

        private void Awake()
        {
            Instance = this;
            economy = config.economy;
            difficulty = config.difficulty;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ---------------------------------------------------------------- design

        public EnemyBlueprint Design(float budget, float[] tierWeights, float hpMultiplier, bool elite)
        {
            int tier = elite ? Mathf.Max(2, RollTier(tierWeights)) : RollTier(tierWeights);
            float remaining = budget;
            var bp = new EnemyBlueprint { Tier = tier, IsElite = elite, HpMultiplier = hpMultiplier };

            bp.Hull = PickPart(config.hulls, tier, ref remaining, true);
            bp.Movement = PickPart(config.movements, tier, ref remaining, true);
            bp.Weapon = PickPart(config.weapons, tier, ref remaining, true);
            if (elite)
            {
                // Elites stay on screen and fight instead of flying past.
                MovementPart hover = config.movements.Find(m => m != null && m.pattern == MovementPattern.HoverStrafe);
                if (hover != null) bp.Movement = hover;
                if (bp.Weapon == null || bp.Weapon.pattern == WeaponPattern.None)
                    bp.Weapon = config.weapons.Find(w => w != null && w.pattern == WeaponPattern.Spread) ?? bp.Weapon;
            }

            // Optional slots in random order so neither always gets first claim on the budget.
            bool armorFirst = Random.value < 0.5f;
            for (int i = 0; i < 2; i++)
            {
                if ((i == 0) == armorFirst)
                {
                    if (elite || Random.value < 0.5f) bp.Armor = PickPart(config.armors, tier, ref remaining, false);
                }
                else
                {
                    if (elite || Random.value < 0.35f) bp.Special = PickPart(config.specials, tier, ref remaining, false);
                }
            }

            bp.BudgetSpent = budget - remaining;
            float hullHp = bp.Hull != null ? bp.Hull.maxHealth : 4f;
            float leftoverBonus = 1f + Mathf.Max(0f, remaining) * LeftoverBudgetHpBonus;
            bp.MaxHealth = hullHp * hpMultiplier * leftoverBonus * (elite ? 4f : 1f);
            bp.Scale = (bp.Hull != null ? bp.Hull.scale : 0.8f) * (elite ? difficulty.eliteScale : 1f);

            Sprite[] palette = config.EnemySpritesForTier(tier, elite);
            int shape = bp.Hull != null && bp.Hull.spriteShapes.Length > 0 ? SpriteUtil.Pick(bp.Hull.spriteShapes) : 1;
            bp.BodySprite = palette != null && palette.Length > 0 ? palette[Mathf.Clamp(shape - 1, 0, palette.Length - 1)] : null;

            bp.ScoreValue = Mathf.RoundToInt(budget * economy.pointsPerBudget * (elite ? economy.eliteScoreMultiplier : 1));
            bp.XpValue = Mathf.Max(1, Mathf.RoundToInt(budget * economy.xpPerBudget)) * (elite ? economy.eliteXpMultiplier : 1);
            return bp;
        }

        private static int RollTier(float[] weights)
        {
            float total = 0f;
            for (int i = 0; i < weights.Length; i++) total += Mathf.Max(0f, weights[i]);
            if (total <= 0f) return 1;
            float roll = Random.value * total;
            for (int i = 0; i < weights.Length; i++)
            {
                roll -= Mathf.Max(0f, weights[i]);
                if (roll <= 0f) return i + 1;
            }
            return weights.Length;
        }

        /// <summary>Weighted pick among affordable parts at or below the tier, favoring parts of exactly that tier.</summary>
        private static T PickPart<T>(List<T> parts, int tier, ref float budget, bool required) where T : EnemyPart
        {
            float total = 0f;
            T cheapest = null;
            foreach (T p in parts)
            {
                if (p == null) continue;
                if (cheapest == null || p.cost < cheapest.cost) cheapest = p;
                if (p.tier <= tier && p.cost <= budget) total += p.tier == tier ? 3f : 1f;
            }

            if (total <= 0f)
            {
                if (!required || cheapest == null) return null;
                budget -= cheapest.cost;
                return cheapest;
            }

            float roll = Random.value * total;
            foreach (T p in parts)
            {
                if (p == null || p.tier > tier || p.cost > budget) continue;
                roll -= p.tier == tier ? 3f : 1f;
                if (roll <= 0f)
                {
                    budget -= p.cost;
                    return p;
                }
            }
            return null;
        }

        // ---------------------------------------------------------------- spawning

        public Enemy Spawn(EnemyBlueprint bp, Vector2 position)
        {
            var root = new GameObject(bp.IsElite ? "Elite" : bp.IsAsteroid ? "Asteroid" : "Enemy");
            root.transform.SetParent(transform, false);
            root.transform.position = position;
            root.transform.localScale = Vector3.one * bp.Scale;

            SpriteRenderer body = SpriteUtil.AddChildSprite(root.transform, "Body", bp.BodySprite, 10);

            if (bp.Armor != null)
            {
                SpriteRenderer outline = SpriteUtil.AddChildSprite(root.transform, "Armor", bp.BodySprite, 9,
                    Vector3.zero, 1f + bp.Armor.outlineThickness * 2f);
                outline.color = bp.Armor.outlineColor;
            }

            float muzzle = 0.45f;
            if (bp.Weapon != null && bp.Weapon.pattern != WeaponPattern.None && bp.Weapon.gunSprite >= 0 &&
                config.guns != null && config.guns.Length > 0)
            {
                Sprite gun = config.guns[Mathf.Clamp(bp.Weapon.gunSprite, 0, config.guns.Length - 1)];
                if (bp.Weapon.pattern == WeaponPattern.Spread)
                {
                    AddGun(root.transform, gun, new Vector3(-0.28f, -0.3f, 0f));
                    AddGun(root.transform, gun, new Vector3(0.28f, -0.3f, 0f));
                }
                else
                {
                    AddGun(root.transform, gun, new Vector3(0f, -0.38f, 0f));
                }
                muzzle = 0.55f * bp.Scale;
            }

            if (bp.Special != null)
            {
                Sprite icon = bp.Special.type == SpecialType.Splitter ? SpriteUtil.Pick(config.sparks) : config.drone;
                SpriteRenderer marker = SpriteUtil.AddChildSprite(root.transform, "Special", icon, 12, new Vector3(0f, 0.1f, 0f), 0.45f);
                marker.color = bp.Special.type == SpecialType.Splitter ? new Color(1f, 0.9f, 0.3f) : Color.white;
            }

            Transform barFill = bp.IsElite ? AddHealthBar(root.transform) : null;

            float radius = (bp.Hull != null ? bp.Hull.radius : 0.45f) * bp.Scale;
            IEnemyMovement move = EnemyMovementFactory.Create(bp.Movement, bp.MoveSpeed * (bp.IsElite ? 0.6f : 1f), bp.IsElite);
            EnemyWeapon gunLogic = null;
            if (bp.Weapon != null && bp.Weapon.pattern != WeaponPattern.None)
            {
                Sprite bullet = bp.Tier >= 3 || bp.IsElite ? config.enemyLaserHeavy : config.enemyLaser;
                gunLogic = new EnemyWeapon(bp.Weapon, root.transform, bp.IsElite, bullet, muzzle);
            }

            Enemy enemy = root.AddComponent<Enemy>();
            enemy.Init(bp, body, move, gunLogic, radius, barFill);
            return enemy;
        }

        private static void AddGun(Transform parent, Sprite sprite, Vector3 localPos)
        {
            SpriteRenderer gun = SpriteUtil.AddChildSprite(parent, "Gun", sprite, 11, localPos, 0.9f);
            gun.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
        }

        private static Transform AddHealthBar(Transform parent)
        {
            var bar = new GameObject("HealthBar").transform;
            bar.SetParent(parent, false);
            bar.localPosition = new Vector3(0f, 0.75f, 0f);
            SpriteRenderer bg = SpriteUtil.AddChildSprite(bar, "Bg", SpriteUtil.White, 30);
            bg.transform.localScale = new Vector3(1.1f, 0.1f, 1f);
            bg.color = new Color(0f, 0f, 0f, 0.7f);

            var fillPivot = new GameObject("FillPivot").transform;
            fillPivot.SetParent(bar, false);
            fillPivot.localPosition = new Vector3(-0.53f, 0f, 0f);
            SpriteRenderer fill = SpriteUtil.AddChildSprite(fillPivot, "Fill", SpriteUtil.White, 31, new Vector3(0.53f, 0f, 0f));
            fill.transform.localScale = new Vector3(1.06f, 0.07f, 1f);
            fill.color = new Color(1f, 0.3f, 0.3f);
            return fillPivot;
        }

        public Enemy SpawnAsteroid(Vector2 position, float hpMultiplier)
        {
            var bp = new EnemyBlueprint
            {
                IsAsteroid = true,
                Tier = 1,
                MaxHealth = 6f * hpMultiplier,
                HpMultiplier = hpMultiplier,
                Scale = Random.Range(0.7f, 1.1f),
                BodySprite = SpriteUtil.Pick(config.meteors),
                ScoreValue = economy.pointsPerBudget,
                XpValue = 1,
            };
            if (asteroidDrift == null)
            {
                asteroidDrift = ScriptableObject.CreateInstance<MovementPart>();
                asteroidDrift.pattern = MovementPattern.Straight;
                asteroidDrift.speed = 1.9f;
            }
            bp.Movement = asteroidDrift;
            return Spawn(bp, position);
        }

        /// <summary>Splitter death / carrier launch: small fast copies of the parent's look.</summary>
        public void SpawnMinis(Enemy parent, int count, float spread)
        {
            if (Hitbox.All(Team.Enemy).Count >= MaxEnemiesForMinis) return;
            EnemyBlueprint p = parent.Blueprint;
            for (int i = 0; i < count; i++)
            {
                var bp = new EnemyBlueprint
                {
                    IsMini = true,
                    Tier = p.Tier,
                    Hull = p.Hull,
                    Movement = config.movements.Find(m => m != null && m.pattern == MovementPattern.ZigZag) ?? p.Movement,
                    HpMultiplier = p.HpMultiplier,
                    MaxHealth = (p.Hull != null ? p.Hull.maxHealth : 4f) * p.HpMultiplier * 0.35f,
                    Scale = (p.Hull != null ? p.Hull.scale : 0.8f) * 0.55f,
                    BodySprite = p.BodySprite,
                    ScoreValue = Mathf.Max(1, economy.pointsPerBudget / 2),
                    XpValue = 1,
                };
                float offset = count == 1 ? 0f : Mathf.Lerp(-spread, spread, i / (float)(count - 1));
                Spawn(bp, (Vector2)parent.transform.position + new Vector2(offset, -0.3f));
            }
        }
    }
}
