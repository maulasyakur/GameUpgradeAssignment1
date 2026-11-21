using UnityEngine;

namespace SpaceShooter
{
    /// <summary>The design of one procedurally generated enemy: which parts it got and what it is worth.</summary>
    public class EnemyBlueprint
    {
        public HullPart Hull;
        public ArmorPart Armor;
        public WeaponPart Weapon;
        public MovementPart Movement;
        public SpecialPart Special;

        public int Tier = 1;
        public bool IsElite;
        public bool IsMini;
        public bool IsAsteroid;

        public float MaxHealth;
        public float HpMultiplier = 1f;
        public float Scale = 1f;
        public float BudgetSpent;
        public Sprite BodySprite;

        public int ScoreValue;
        public int XpValue;

        /// <summary>Elites are tougher than their parts alone: bonus armor on top of any plating.</summary>
        public const float EliteBonusArmor = 30f;

        public float ArmorValue => (Armor != null ? Armor.armor : 0f) + (IsElite ? EliteBonusArmor : 0f);
        public float MoveSpeed => (Movement != null ? Movement.speed : 2f) * (Hull != null ? Hull.speedMultiplier : 1f);

        public override string ToString()
        {
            return $"T{Tier}{(IsElite ? " ELITE" : "")} {Hull?.displayName} | {Armor?.displayName ?? "No armor"} | " +
                   $"{Weapon?.displayName} | {Movement?.displayName} | {Special?.displayName ?? "-"} | HP {MaxHealth:0.#}";
        }
    }
}
