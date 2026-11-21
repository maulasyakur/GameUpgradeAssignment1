using UnityEngine;

namespace SpaceShooter
{
    /// <summary>Which side an object fights for. Projectiles only hit the opposite team.</summary>
    public enum Team { Player, Enemy }

    /// <summary>Everything a hit carries. Armor is resolved by <see cref="Health"/>.</summary>
    public struct DamageInfo
    {
        public float Amount;
        public float ArmorPenetration;
        public bool IsCrit;
        public Vector2 Point;

        public DamageInfo(float amount, Vector2 point, float armorPenetration = 0f, bool isCrit = false)
        {
            Amount = amount;
            Point = point;
            ArmorPenetration = armorPenetration;
            IsCrit = isCrit;
        }
    }

    /// <summary>Anything a projectile or collision can damage.</summary>
    public interface IDamageable
    {
        void TakeDamage(DamageInfo info);
    }

    public static class TeamExtensions
    {
        public static Team Opposite(this Team team) => team == Team.Player ? Team.Enemy : Team.Player;
    }
}
