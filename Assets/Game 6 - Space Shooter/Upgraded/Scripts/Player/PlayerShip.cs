using System.Collections.Generic;
using UnityEngine;

namespace SpaceShooter
{
    /// <summary>Something that can cancel an incoming hit (shield charges, the Deflector module).</summary>
    public interface IDamageInterceptor
    {
        bool TryAbsorb();
    }

    /// <summary>
    /// The player: builds its stats (base + hangar upgrades + equipped modules), then handles movement,
    /// health with invincibility frames, damage overlays and hit interception.
    /// </summary>
    public class PlayerShip : MonoBehaviour, IDamageable
    {
        private const float InvulnerableAfterHit = 1.2f;
        private const float InvulnerableAfterBlock = 0.4f;
        private const float HitRadius = 0.32f;
        // Multiples of move speed per second: full speed in ~0.14 s, full stop in ~0.17 s.
        private const float AccelerationFactor = 7f;
        private const float DecelerationFactor = 6f;

        public static PlayerShip Instance { get; private set; }

        public PlayerStats Stats { get; private set; }
        public Health Health { get; private set; }
        public Hitbox Hitbox { get; private set; }
        public GameConfig Config => config;
        public bool IsDead => Health == null || Health.IsDead;
        /// <summary>True when the Head Start shop upgrade is owned: the run opens with a free pick.</summary>
        public bool HeadStart { get; private set; }

        [SerializeField] private GameConfig config;

        private readonly List<IDamageInterceptor> interceptors = new List<IDamageInterceptor>();
        private SpriteRenderer body;
        private SpriteRenderer damageOverlay;
        private float invulnerable;
        private Vector2 velocity;

        /// <summary>Dev panel toggle: ignore all damage.</summary>
        public bool GodMode { get; set; }

        private void Awake()
        {
            Instance = this;
            Stats = new PlayerStats(config.playerBaseStats);
            MetaProgression.Loadout loadout = MetaProgression.ApplyTo(Stats, config);
            HeadStart = loadout.HeadStart;

            body = SpriteUtil.AddChildSprite(transform, "Body", config.playerShip, 15);
            damageOverlay = SpriteUtil.AddChildSprite(transform, "Damage", null, 16);
            transform.localScale = Vector3.one * 0.85f;
            transform.position = new Vector3(0f, -ScreenBounds.HalfHeight * 0.6f, 0f);

            Health = gameObject.AddComponent<Health>();
            Health.Init(Stats.Get(Stat.MaxHealth));
            Health.Changed += RefreshDamageOverlay;

            Hitbox = gameObject.AddComponent<Hitbox>();
            Hitbox.Init(Team.Player, HitRadius, this);

            Stats.Changed += OnStatsChanged;
            foreach (ModuleDefinition module in loadout.Modules) AttachModule(module.behaviour);
        }

        /// <summary>Equipped hangar modules become components on the ship for this run.</summary>
        private void AttachModule(ModuleBehaviour behaviour)
        {
            ShipAddon addon = null;
            switch (behaviour)
            {
                case ModuleBehaviour.WingmanDrone: addon = gameObject.AddComponent<WingmanDrone>(); break;
                case ModuleBehaviour.SideCannons: addon = gameObject.AddComponent<SideCannons>(); break;
                case ModuleBehaviour.Deflector: addon = gameObject.AddComponent<Deflector>(); break;
                case ModuleBehaviour.Overcharger: addon = gameObject.AddComponent<OverchargerVisual>(); break;
            }
            addon?.Init(this);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (Stats != null) Stats.Changed -= OnStatsChanged;
        }

        public void AddInterceptor(IDamageInterceptor interceptor) => interceptors.Add(interceptor);

        private void OnStatsChanged()
        {
            float max = Mathf.Max(1f, Stats.Get(Stat.MaxHealth));
            if (!Mathf.Approximately(max, Health.Max)) Health.SetMax(max);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || IsDead) return;
            Move(dt);

            if (invulnerable > 0f)
            {
                invulnerable -= dt;
                body.enabled = invulnerable <= 0f || Mathf.Repeat(invulnerable, 0.16f) > 0.08f;
            }
            else if (!body.enabled)
            {
                body.enabled = true;
            }
        }

        /// <summary>Accelerates toward the desired velocity instead of snapping, for a smoother, weightier feel.</summary>
        private void Move(float dt)
        {
            float speed = Stats.Get(Stat.MoveSpeed);
            var keys = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            Vector2 desired = Vector2.ClampMagnitude(keys, 1f) * speed;
            float rate = speed * (desired.sqrMagnitude > 0.01f ? AccelerationFactor : DecelerationFactor);
            velocity = Vector2.MoveTowards(velocity, desired, rate * dt);

            Vector3 p = transform.position + (Vector3)(velocity * dt);
            float minX = -ScreenBounds.HalfWidth + 0.5f, maxX = ScreenBounds.HalfWidth - 0.5f;
            float minY = -ScreenBounds.HalfHeight + 0.6f, maxY = ScreenBounds.HalfHeight - 1.2f;
            if (p.x < minX || p.x > maxX) velocity.x = 0f;
            if (p.y < minY || p.y > maxY) velocity.y = 0f;
            p.x = Mathf.Clamp(p.x, minX, maxX);
            p.y = Mathf.Clamp(p.y, minY, maxY);
            transform.position = p;

            // Bank into turns for feel.
            body.transform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Clamp(velocity.x / speed, -1f, 1f) * 12f);
        }

        public void TakeDamage(DamageInfo info)
        {
            if (IsDead || invulnerable > 0f || GodMode) return;

            foreach (IDamageInterceptor interceptor in interceptors)
            {
                if (!interceptor.TryAbsorb()) continue;
                invulnerable = InvulnerableAfterBlock;
                AudioManager.Instance?.Play(Config.sfxShieldDown);
                return;
            }

            ApplyHit(info.Point);
        }

        /// <summary>Dev panel: a hit that ignores shields, invincibility frames and god mode.</summary>
        public void TakeDamageUnblockable()
        {
            if (IsDead) return;
            ApplyHit(transform.position);
        }

        private void ApplyHit(Vector2 point)
        {
            Health.Apply(new DamageInfo(1f, point));
            invulnerable = InvulnerableAfterHit;
            GameEvents.RaisePlayerHit();

            if (Health.IsDead)
            {
                body.enabled = false;
                damageOverlay.enabled = false;
                Effects.Instance?.Explosion(transform.position, 2f, new Color(0.5f, 0.8f, 1f));
                GameEvents.RaisePlayerDied();
                gameObject.SetActive(false);
            }
        }

        /// <summary>Rolls crit and packs this ship's damage stats into a hit.</summary>
        public DamageInfo RollDamage(float multiplier, Vector2 point, float extraArmorPenetration = 0f)
        {
            bool crit = Random.value < Stats.Get(Stat.CritChance);
            float amount = Stats.Get(Stat.Damage) * multiplier * (crit ? 2f : 1f);
            return new DamageInfo(amount, point, Stats.Get(Stat.ArmorPenetration) + extraArmorPenetration, crit);
        }

        private void RefreshDamageOverlay()
        {
            Sprite[] overlays = Config.playerDamage;
            if (overlays == null || overlays.Length == 0) return;
            float missing = 1f - Health.Fraction;
            int index = Mathf.Clamp(Mathf.CeilToInt(missing * overlays.Length) - 1, -1, overlays.Length - 1);
            damageOverlay.sprite = index >= 0 ? overlays[index] : null;
        }
    }
}
