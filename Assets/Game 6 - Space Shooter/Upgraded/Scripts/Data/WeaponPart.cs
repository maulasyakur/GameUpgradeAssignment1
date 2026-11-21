using UnityEngine;

namespace SpaceShooter
{
    public enum WeaponPattern { None, Straight, Aimed, Spread, Burst }

    [CreateAssetMenu(menuName = "Space Shooter/Enemy Parts/Weapon")]
    public class WeaponPart : EnemyPart
    {
        public WeaponPattern pattern = WeaponPattern.Straight;
        public float fireInterval = 2f;
        public float bulletSpeed = 6f;
        [Tooltip("Spread: bullets per volley. Burst: shots per burst.")]
        public int bulletCount = 1;
        public float spreadAngle = 40f;
        public float burstGap = 0.12f;
        [Tooltip("Index into GameConfig.guns for the turret sprite. -1 = no turret drawn.")]
        public int gunSprite = 0;
    }
}
