using UnityEngine;

namespace SpaceShooter
{
    /// <summary>Main gun. Fires automatically: a fan of lasers sized by the ProjectileCount stat.</summary>
    public class PlayerWeapon : MonoBehaviour
    {
        private const float SpreadStepDegrees = 7f;
        private const float LaserSpeed = 18f;

        private PlayerShip ship;
        private float cooldown;

        private void Awake() => ship = GetComponent<PlayerShip>();

        private void Update()
        {
            if (Time.deltaTime <= 0f || ship == null || ship.IsDead) return;
            if (RunController.Instance != null && !RunController.Instance.IsPlaying) return;

            // Auto-fire: the player only steers and dodges.
            cooldown -= Time.deltaTime;
            if (cooldown > 0f) return;

            cooldown = 1f / Mathf.Max(0.5f, ship.Stats.Get(Stat.FireRate));
            Fire();
        }

        private void Fire()
        {
            int count = Mathf.Max(1, ship.Stats.GetInt(Stat.ProjectileCount));
            int pierce = ship.Stats.GetInt(Stat.Pierce);
            Vector2 origin = (Vector2)transform.position + Vector2.up * 0.55f;

            for (int i = 0; i < count; i++)
            {
                float angle = (i - (count - 1) / 2f) * SpreadStepDegrees;
                Vector2 dir = Quaternion.Euler(0f, 0f, angle) * Vector2.up;
                Vector2 pos = origin + new Vector2((i - (count - 1) / 2f) * 0.18f, 0f);
                DamageInfo dmg = ship.RollDamage(1f, pos);
                ProjectileSystem.Instance.Fire(new ProjectileSpec
                {
                    Owner = Team.Player,
                    Position = pos,
                    Direction = dir,
                    Speed = LaserSpeed,
                    Sprite = ship.Config.playerLaser,
                    Tint = dmg.IsCrit ? new Color(1f, 0.9f, 0.4f) : Color.white,
                    Scale = dmg.IsCrit ? 1.35f : 1.15f,
                    Radius = 0.24f,
                    Damage = dmg,
                    Pierce = pierce,
                });
            }
            AudioManager.Instance?.PlayPlayerShot();
        }
    }
}
