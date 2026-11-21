using UnityEngine;

namespace SpaceShooter
{
    [CreateAssetMenu(menuName = "Space Shooter/Enemy Parts/Armor")]
    public class ArmorPart : EnemyPart
    {
        [Tooltip("Damage taken = 100 / (100 + armor): 50 takes 67%, 100 takes 50%, 150 takes 40% (see Health.ResolveDamage).")]
        public float armor = 50f;
        [Tooltip("Color of the plating outline drawn behind the hull so armor is readable at a glance.")]
        public Color outlineColor = new Color(0.75f, 0.75f, 0.8f);
        public float outlineThickness = 0.12f;
    }
}
