using UnityEngine;

namespace SpaceShooter
{
    /// <summary>
    /// Base for every procedural enemy building block. The factory spends a difficulty budget on parts;
    /// <see cref="tier"/> gates which parts may appear at the current threat level.
    /// </summary>
    public abstract class EnemyPart : ScriptableObject
    {
        public string displayName = "Part";
        [Range(1, 3)] public int tier = 1;
        [Min(0)] public float cost = 1f;
    }
}
