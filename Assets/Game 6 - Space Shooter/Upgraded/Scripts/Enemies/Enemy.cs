using UnityEngine;

namespace SpaceShooter
{
    /// <summary>
    /// Runtime enemy assembled by <see cref="EnemyFactory"/>. Composes Health, a movement strategy,
    /// an optional weapon and an optional special ability.
    /// </summary>
    public class Enemy : MonoBehaviour, IDamageable
    {
        private const float FlashTime = 0.08f;
        private const float EliteContactDamageFraction = 0.15f;

        public EnemyBlueprint Blueprint { get; private set; }
        public Health Health { get; private set; }
        public bool IsDead { get; private set; }

        private SpriteRenderer body;
        private Color bodyColor = Color.white;
        private IEnemyMovement movement;
        private EnemyWeapon weapon;
        private Hitbox hitbox;
        private Transform healthBarFill;
        private float flashTimer;
        private float carrierTimer;
        private float spinSpeed;
        private float contactCooldown;
        private Vector3 baseScale;

        public void Init(EnemyBlueprint blueprint, SpriteRenderer bodyRenderer, IEnemyMovement move, EnemyWeapon gun,
            float radius, Transform barFill)
        {
            Blueprint = blueprint;
            body = bodyRenderer;
            movement = move;
            weapon = gun;
            healthBarFill = barFill;
            baseScale = transform.localScale;
            spinSpeed = blueprint.IsAsteroid ? Random.Range(-90f, 90f) : 0f;
            carrierTimer = blueprint.Special != null ? blueprint.Special.interval : 0f;

            Health = gameObject.AddComponent<Health>();
            Health.Init(blueprint.MaxHealth, blueprint.ArmorValue);

            hitbox = gameObject.AddComponent<Hitbox>();
            hitbox.Init(Team.Enemy, radius, this);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || IsDead) return;

            movement?.Tick(transform, dt);
            weapon?.Tick(dt);
            if (spinSpeed != 0f && body != null) body.transform.Rotate(0f, 0f, spinSpeed * dt);

            TickCarrier(dt);
            TickFlash(dt);
            contactCooldown -= dt;
            CheckPlayerContact();

            if (transform.position.y < -ScreenBounds.HalfHeight - 2f || ScreenBounds.IsFarOutside(transform.position, 3f))
                Destroy(gameObject); // escaped: no reward
        }

        public void TakeDamage(DamageInfo info)
        {
            if (IsDead) return;
            Health.Apply(info);
            flashTimer = FlashTime;
            if (healthBarFill != null)
                healthBarFill.localScale = new Vector3(Health.Fraction, 1f, 1f);
            if (Health.IsDead) Die();
        }

        private void Die()
        {
            IsDead = true;
            GameEvents.RaiseEnemyKilled(this);
            if (Blueprint.Special != null && Blueprint.Special.type == SpecialType.Splitter)
                EnemyFactory.Instance?.SpawnMinis(this, Blueprint.Special.count, 0.8f);
            Destroy(gameObject);
        }

        private void TickCarrier(float dt)
        {
            if (Blueprint.Special == null || Blueprint.Special.type != SpecialType.Carrier) return;
            if (!ScreenBounds.IsVisible(transform.position, 0.5f)) return;
            carrierTimer -= dt;
            if (carrierTimer > 0f) return;
            carrierTimer = Blueprint.Special.interval;
            EnemyFactory.Instance?.SpawnMinis(this, Blueprint.Special.count, 0.5f);
        }

        private void TickFlash(float dt)
        {
            if (body == null) return;
            if (flashTimer > 0f)
            {
                flashTimer -= dt;
                body.color = new Color(1f, 0.55f, 0.55f);
                transform.localScale = baseScale * 1.08f;
            }
            else
            {
                body.color = bodyColor;
                transform.localScale = baseScale;
            }
        }

        private void CheckPlayerContact()
        {
            PlayerShip player = PlayerShip.Instance;
            if (player == null || player.IsDead || !player.Hitbox) return;
            float r = hitbox.Radius + player.Hitbox.Radius;
            if (((Vector2)player.transform.position - (Vector2)transform.position).sqrMagnitude > r * r) return;

            if (contactCooldown > 0f) return;
            contactCooldown = 1f;
            player.TakeDamage(new DamageInfo(1f, transform.position));
            float selfDamage = Blueprint.IsElite ? Health.Max * EliteContactDamageFraction : Health.Max * 10f;
            TakeDamage(new DamageInfo(selfDamage, transform.position, 999f));
        }
    }
}
