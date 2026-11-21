using System;
using UnityEngine;

namespace SpaceShooter
{
    /// <summary>
    /// Hit points plus flat armor. Damage taken = max(amount * MinDamageFraction, amount - effectiveArmor),
    /// so armor rewards heavy hits without ever making a target unkillable.
    /// </summary>
    public class Health : MonoBehaviour
    {
        public const float MinDamageFraction = 0.25f;

        public float Max { get; private set; }
        public float Current { get; private set; }
        public float Armor { get; set; }
        public bool IsDead => Current <= 0f;
        public float Fraction => Max > 0f ? Current / Max : 0f;

        /// <summary>Raised with the hit and the damage actually dealt after armor.</summary>
        public event Action<DamageInfo, float> Damaged;
        public event Action Died;
        public event Action Changed;

        public void Init(float max, float armor = 0f)
        {
            Max = Mathf.Max(0.01f, max);
            Current = Max;
            Armor = armor;
            Changed?.Invoke();
        }

        public void SetMax(float max, bool keepMissing = true)
        {
            float missing = Max - Current;
            Max = Mathf.Max(0.01f, max);
            Current = keepMissing ? Mathf.Clamp(Max - missing, 0.01f, Max) : Mathf.Min(Current, Max);
            Changed?.Invoke();
        }

        public void Heal(float amount)
        {
            if (IsDead) return;
            Current = Mathf.Min(Max, Current + amount);
            Changed?.Invoke();
        }

        public static float ResolveDamage(float amount, float armor, float armorBreak)
        {
            float effectiveArmor = Mathf.Max(0f, armor - armorBreak);
            return Mathf.Max(amount * MinDamageFraction, amount - effectiveArmor);
        }

        public float Apply(DamageInfo info)
        {
            if (IsDead) return 0f;
            float dealt = ResolveDamage(info.Amount, Armor, info.ArmorBreak);
            Current = Mathf.Max(0f, Current - dealt);
            Damaged?.Invoke(info, dealt);
            Changed?.Invoke();
            if (IsDead) Died?.Invoke();
            return dealt;
        }
    }
}
