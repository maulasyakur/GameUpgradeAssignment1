using System;
using UnityEngine;

namespace SpaceShooter
{
    /// <summary>
    /// Hit points plus armor, using the standard RPG/MOBA formula:
    /// damage taken = amount * ArmorScale / (ArmorScale + effectiveArmor).
    /// Every armor point adds the same +1% effective HP, reduction has diminishing returns and never reaches 100%,
    /// and it scales weak and strong hits alike. Penetration ignores a fraction of armor (capped).
    /// </summary>
    public class Health : MonoBehaviour
    {
        /// <summary>Armor at which damage is halved.</summary>
        public const float ArmorScale = 100f;
        /// <summary>Penetration can never strip more than this fraction of armor.</summary>
        public const float MaxPenetration = 0.6f;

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

        public static float ResolveDamage(float amount, float armor, float penetration)
        {
            float effectiveArmor = Mathf.Max(0f, armor) * (1f - Mathf.Clamp(penetration, 0f, MaxPenetration));
            return amount * ArmorScale / (ArmorScale + effectiveArmor);
        }

        public float Apply(DamageInfo info)
        {
            if (IsDead) return 0f;
            float dealt = ResolveDamage(info.Amount, Armor, info.ArmorPenetration);
            Current = Mathf.Max(0f, Current - dealt);
            Damaged?.Invoke(info, dealt);
            Changed?.Invoke();
            if (IsDead) Died?.Invoke();
            return dealt;
        }
    }
}
