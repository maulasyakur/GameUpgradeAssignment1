using UnityEngine;

namespace SpaceShooter
{
    [CreateAssetMenu(menuName = "Space Shooter/Enemy Parts/Hull")]
    public class HullPart : EnemyPart
    {
        public float maxHealth = 4f;
        public float scale = 0.8f;
        [Tooltip("Collision radius in world units at scale 1.")]
        public float radius = 0.45f;
        [Tooltip("Which Kenney enemy shapes (1-5) this hull may use.")]
        public int[] spriteShapes = { 1, 2 };
        [Tooltip("Multiplier on movement speed (heavy hulls are slower).")]
        public float speedMultiplier = 1f;
    }
}
