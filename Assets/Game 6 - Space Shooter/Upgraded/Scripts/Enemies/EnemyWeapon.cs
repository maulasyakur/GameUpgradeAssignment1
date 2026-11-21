using UnityEngine;

namespace SpaceShooter
{
    /// <summary>Fires an enemy's <see cref="WeaponPart"/> pattern. Elites fire faster and wider.</summary>
    public class EnemyWeapon
    {
        private const float PlayerHitDamage = 1f;

        private readonly WeaponPart part;
        private readonly Transform owner;
        private readonly bool elite;
        private readonly Sprite sprite;
        private readonly float muzzleOffset;
        private float cooldown;
        private int burstLeft;
        private float burstTimer;

        public EnemyWeapon(WeaponPart part, Transform owner, bool elite, Sprite sprite, float muzzleOffset)
        {
            this.part = part;
            this.owner = owner;
            this.elite = elite;
            this.sprite = sprite;
            this.muzzleOffset = muzzleOffset;
            cooldown = Random.Range(0.4f, part.fireInterval);
        }

        private float Interval => part.fireInterval * (elite ? 0.6f : 1f);
        private Vector2 Muzzle => (Vector2)owner.position + Vector2.down * muzzleOffset;

        public void Tick(float dt)
        {
            if (part == null || part.pattern == WeaponPattern.None) return;
            if (!ScreenBounds.IsVisible(owner.position, 0.4f)) return;

            if (burstLeft > 0)
            {
                burstTimer -= dt;
                if (burstTimer <= 0f)
                {
                    Shoot(AimDirection());
                    burstLeft--;
                    burstTimer = part.burstGap;
                }
                return;
            }

            cooldown -= dt;
            if (cooldown > 0f) return;
            cooldown = Interval;
            Fire();
        }

        private void Fire()
        {
            switch (part.pattern)
            {
                case WeaponPattern.Straight:
                    Shoot(Vector2.down);
                    if (elite) { Shoot(Rotate(Vector2.down, 12f)); Shoot(Rotate(Vector2.down, -12f)); }
                    break;
                case WeaponPattern.Aimed:
                    Shoot(AimDirection());
                    break;
                case WeaponPattern.Spread:
                    int count = part.bulletCount + (elite ? 2 : 0);
                    float total = part.spreadAngle + (elite ? 20f : 0f);
                    for (int i = 0; i < count; i++)
                    {
                        float t = count == 1 ? 0.5f : i / (float)(count - 1);
                        Shoot(Rotate(Vector2.down, Mathf.Lerp(-total / 2f, total / 2f, t)));
                    }
                    break;
                case WeaponPattern.Burst:
                    burstLeft = part.bulletCount + (elite ? 2 : 0);
                    burstTimer = 0f;
                    break;
            }
            AudioManager.Instance?.PlayEnemyShot();
        }

        private void Shoot(Vector2 dir)
        {
            ProjectileSystem.Instance?.Fire(new ProjectileSpec
            {
                Owner = Team.Enemy,
                Position = Muzzle,
                Direction = dir,
                Speed = part.bulletSpeed,
                Sprite = sprite,
                Tint = Color.white,
                Scale = elite ? 1.35f : 1.1f,
                Radius = 0.16f,
                Damage = new DamageInfo(PlayerHitDamage, Muzzle),
                Lifetime = 8f,
            });
        }

        private Vector2 AimDirection()
        {
            if (PlayerShip.Instance == null) return Vector2.down;
            Vector2 d = (Vector2)PlayerShip.Instance.transform.position - Muzzle;
            return d.sqrMagnitude > 0.01f ? d.normalized : Vector2.down;
        }

        private static Vector2 Rotate(Vector2 v, float degrees) => Quaternion.Euler(0, 0, degrees) * v;
    }
}
