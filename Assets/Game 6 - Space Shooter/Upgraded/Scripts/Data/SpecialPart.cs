using UnityEngine;

namespace SpaceShooter
{
    public enum SpecialType { Splitter, Carrier }

    [CreateAssetMenu(menuName = "Space Shooter/Enemy Parts/Special")]
    public class SpecialPart : EnemyPart
    {
        public SpecialType type = SpecialType.Splitter;
        [Tooltip("Splitter: minis spawned on death. Carrier: minis spawned per launch.")]
        public int count = 2;
        [Tooltip("Carrier only: seconds between launches.")]
        public float interval = 4f;
    }
}
