using UnityEngine;

namespace SpaceShooter
{
    public enum MovementPattern { Straight, ZigZag, Sine, Dive, HoverStrafe }

    [CreateAssetMenu(menuName = "Space Shooter/Enemy Parts/Movement")]
    public class MovementPart : EnemyPart
    {
        public MovementPattern pattern = MovementPattern.Straight;
        public float speed = 2.5f;
        [Tooltip("Sideways distance (Sine) or sideways speed factor (ZigZag / Strafe).")]
        public float amplitude = 2f;
        public float frequency = 1.5f;
    }
}
