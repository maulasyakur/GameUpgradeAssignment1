using UnityEngine;

namespace SpaceShooter
{
    /// <summary>Shield charges from the ShieldCharges stat. Each absorbs a hit and regenerates over time.</summary>
    public class ShieldGenerator : ShipAddon, IDamageInterceptor
    {
        private const float RegenSeconds = 12f;
        private SpriteRenderer bubble;
        private int charges;
        private float regen;
        private int lastMax;

        public override void Init(PlayerShip ship)
        {
            base.Init(ship);
            bubble = SpriteUtil.AddChildSprite(transform, "Shield", Config.shieldBubble, 18, Vector3.zero, 1.05f);
            lastMax = Max;
            charges = lastMax;
            ship.AddInterceptor(this);
            Refresh();
        }

        private int Max => Ship.Stats.GetInt(Stat.ShieldCharges);
        public int Charges => charges;

        private void Update()
        {
            int max = Max;
            if (max > lastMax) charges += max - lastMax; // newly gained charges are ready immediately
            lastMax = max;
            charges = Mathf.Min(charges, max);

            if (CanAct && charges < max)
            {
                regen += Time.deltaTime;
                if (regen >= RegenSeconds)
                {
                    regen = 0f;
                    charges++;
                    AudioManager.Instance?.Play(Config.sfxShieldUp, 0.5f);
                }
            }
            Refresh();
        }

        public bool TryAbsorb()
        {
            if (charges <= 0) return false;
            charges--;
            regen = 0f;
            Refresh();
            return true;
        }

        private void Refresh()
        {
            bubble.enabled = charges > 0;
            bubble.color = new Color(0.5f, 0.85f, 1f, 0.35f + 0.15f * Mathf.Min(charges, 3));
        }
    }
}
