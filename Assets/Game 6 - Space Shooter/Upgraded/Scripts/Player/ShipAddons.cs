using UnityEngine;

namespace SpaceShooter
{
    /// <summary>Base for anything bolted onto the player ship (modules and run-upgrade weapons).</summary>
    public abstract class ShipAddon : MonoBehaviour
    {
        protected PlayerShip Ship { get; private set; }
        protected GameConfig Config => Ship.Config;
        protected bool CanAct => Time.deltaTime > 0f && Ship != null && !Ship.IsDead &&
                                 (RunController.Instance == null || RunController.Instance.IsPlaying);

        public virtual void Init(PlayerShip ship) => Ship = ship;

        /// <summary>Addons placed on the ship in the scene (e.g. the shield) wire themselves up;
        /// addons added at runtime are initialized by whoever adds them.</summary>
        protected virtual void Start()
        {
            if (Ship == null) Init(GetComponent<PlayerShip>());
        }

        protected void FireShot(Vector2 pos, Vector2 dir, float damageMultiplier, float speed = 16f, bool homing = false,
            Sprite sprite = null, float scale = 0.95f, float extraArmorPenetration = 0f)
        {
            DamageInfo dmg = Ship.RollDamage(damageMultiplier, pos, extraArmorPenetration);
            ProjectileSystem.Instance.Fire(new ProjectileSpec
            {
                Owner = Team.Player,
                Position = pos,
                Direction = dir,
                Speed = speed,
                Sprite = sprite != null ? sprite : Config.playerLaser,
                Tint = dmg.IsCrit ? new Color(1f, 0.9f, 0.4f) : Color.white,
                Scale = scale,
                Radius = 0.22f,
                Damage = dmg,
                Pierce = homing ? 0 : Ship.Stats.GetInt(Stat.Pierce),
                Homing = homing,
            });
        }
    }

    /// <summary>Module: blocks one hit, then recharges.</summary>
    public class Deflector : ShipAddon, IDamageInterceptor
    {
        private const float RechargeSeconds = 20f;
        private SpriteRenderer ring;
        private float recharge;

        public override void Init(PlayerShip ship)
        {
            base.Init(ship);
            ring = SpriteUtil.AddChildSprite(transform, "Deflector", Config.deflectorBubble, 17, Vector3.zero, 1.25f);
            ship.AddInterceptor(this);
        }

        private bool Ready => recharge <= 0f;

        private void Update()
        {
            if (CanAct && recharge > 0f)
            {
                recharge -= Time.deltaTime;
                if (Ready) AudioManager.Instance?.Play(Config.sfxShieldUp, 0.6f);
            }
            ring.enabled = Ready;
            ring.color = new Color(1f, 0.8f, 0.3f, 0.35f + Mathf.Sin(Time.time * 4f) * 0.1f);
        }

        public bool TryAbsorb()
        {
            if (!Ready) return false;
            recharge = RechargeSeconds;
            return true;
        }
    }

    /// <summary>Module: a small drone that flies beside the ship and auto-fires.</summary>
    public class WingmanDrone : ShipAddon
    {
        private const float Interval = 0.45f;
        private Transform drone;
        private float cooldown;

        public override void Init(PlayerShip ship)
        {
            base.Init(ship);
            var go = new GameObject("WingmanDrone");
            go.transform.SetParent(ship.transform.parent, false);
            drone = go.transform;
            drone.position = ship.transform.position;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Config.drone;
            sr.sortingOrder = 14;
            drone.localScale = Vector3.one * 0.4f;
        }

        private void OnDisable() { if (drone) drone.gameObject.SetActive(false); }

        private void Update()
        {
            if (drone == null) return;
            Vector3 target = transform.position + new Vector3(-1.1f, -0.2f + Mathf.Sin(Time.time * 3f) * 0.15f, 0f);
            drone.position = Vector3.Lerp(drone.position, target, 1f - Mathf.Exp(-10f * Time.deltaTime));
            if (!CanAct) return;
            cooldown -= Time.deltaTime;
            if (cooldown > 0f) return;
            cooldown = Interval;
            FireShot((Vector2)drone.position + Vector2.up * 0.3f, Vector2.up, 0.5f, 16f, false, null, 0.85f);
        }
    }

    /// <summary>Module: diagonal cannons on the wings.</summary>
    public class SideCannons : ShipAddon
    {
        private const float Interval = 0.65f;
        private float cooldown;

        public override void Init(PlayerShip ship)
        {
            base.Init(ship);
            if (Config.guns != null && Config.guns.Length > 0)
            {
                Sprite gun = Config.guns[Mathf.Min(2, Config.guns.Length - 1)];
                SpriteUtil.AddChildSprite(transform, "SideGunL", gun, 14, new Vector3(-0.45f, 0.05f, 0f), 0.8f)
                    .transform.localRotation = Quaternion.Euler(0, 0, 25f);
                SpriteUtil.AddChildSprite(transform, "SideGunR", gun, 14, new Vector3(0.45f, 0.05f, 0f), 0.8f)
                    .transform.localRotation = Quaternion.Euler(0, 0, -25f);
            }
        }

        private void Update()
        {
            if (!CanAct) return;
            cooldown -= Time.deltaTime;
            if (cooldown > 0f) return;
            cooldown = Interval;
            Vector2 p = transform.position;
            FireShot(p + new Vector2(-0.45f, 0.2f), Quaternion.Euler(0, 0, 25f) * Vector2.up, 0.6f);
            FireShot(p + new Vector2(0.45f, 0.2f), Quaternion.Euler(0, 0, -25f) * Vector2.up, 0.6f);
        }
    }

    /// <summary>Module visual: engine flames. Its stat trade-off (fire rate up, max HP down) comes from its modifiers.</summary>
    public class OverchargerVisual : ShipAddon
    {
        private SpriteRenderer flame;

        public override void Init(PlayerShip ship)
        {
            base.Init(ship);
            flame = SpriteUtil.AddChildSprite(transform, "Overcharge", Config.engineFlame, 13, new Vector3(0f, -0.65f, 0f), 1f);
            flame.transform.localRotation = Quaternion.Euler(0, 0, 180f);
            flame.color = new Color(1f, 0.6f, 0.2f);
        }

        private void Update()
        {
            if (flame) flame.transform.localScale = Vector3.one * (0.9f + Mathf.PerlinNoise(Time.time * 12f, 0f) * 0.35f);
        }
    }

    /// <summary>Run upgrade: periodically launches homing missiles at the nearest enemy. Stacks fire faster.</summary>
    public class HomingLauncher : ShipAddon
    {
        public int Level { get; set; } = 1;
        private float cooldown = 1f;

        private void Update()
        {
            if (!CanAct) return;
            cooldown -= Time.deltaTime;
            if (cooldown > 0f) return;
            cooldown = 2.2f / (1f + 0.5f * (Level - 1));
            if (Hitbox.All(Team.Enemy).Count == 0) return;
            Vector2 p = transform.position;
            FireShot(p + new Vector2(-0.3f, 0f), new Vector2(-0.6f, 1f), 1.6f, 9f, true, Config.missile, 1.1f, 0.25f);
            FireShot(p + new Vector2(0.3f, 0f), new Vector2(0.6f, 1f), 1.6f, 9f, true, Config.missile, 1.1f, 0.25f);
        }
    }
}
