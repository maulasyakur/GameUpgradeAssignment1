using UnityEngine;

namespace SpaceShooter
{
    /// <summary>Drops and recycles XP orbs. Orbs drift down and fly to the player inside the pickup radius.</summary>
    public class XpOrbSystem : MonoBehaviour
    {
        private const int BigOrbValue = 5;

        public static XpOrbSystem Instance { get; private set; }

        private GameObjectPool<XpOrb> pool;
        private Sprite smallSprite;
        private Sprite bigSprite;

        [SerializeField] private GameConfig config;

        private void Awake()
        {
            Instance = this;
            smallSprite = config.xpOrb;
            bigSprite = config.xpOrbBig != null ? config.xpOrbBig : config.xpOrb;
            pool = new GameObjectPool<XpOrb>(Create, 32);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private XpOrb Create()
        {
            var go = new GameObject("XpOrb");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 8;
            return go.AddComponent<XpOrb>();
        }

        public void Drop(Vector2 position, int totalXp)
        {
            while (totalXp > 0)
            {
                int value = totalXp >= BigOrbValue * 2 ? BigOrbValue : 1;
                totalXp -= value;
                XpOrb orb = pool.Get();
                orb.Launch(this, position, value, value > 1 ? bigSprite : smallSprite);
            }
        }

        public void Release(XpOrb orb) => pool.Release(orb);
    }

    public class XpOrb : MonoBehaviour
    {
        private const float CollectDistance = 0.45f;
        private const float DriftSpeed = 1.2f;

        private XpOrbSystem system;
        private SpriteRenderer sr;
        private Vector2 velocity;
        private int value;
        private bool attracted;
        private float baseScale = 1f;
        private float age;

        public void Launch(XpOrbSystem owner, Vector2 position, int xp, Sprite sprite)
        {
            system = owner;
            value = xp;
            attracted = false;
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            bool big = xp > 1;
            sr.sprite = sprite;
            sr.color = Color.white;
            baseScale = big ? 1.25f : 0.95f;
            age = Random.value;
            transform.position = position;
            velocity = Random.insideUnitCircle * 3f + Vector2.up * 1.5f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            age += dt;
            transform.localScale = Vector3.one * baseScale * (1f + Mathf.Sin(age * 8f) * 0.08f); // gentle pulse

            PlayerShip player = PlayerShip.Instance;
            if (player != null && !player.IsDead)
            {
                Vector2 toPlayer = (Vector2)player.transform.position - (Vector2)transform.position;
                float dist = toPlayer.magnitude;
                if (dist < CollectDistance)
                {
                    RunController.Instance?.AddXp(value);
                    AudioManager.Instance?.PlayPickup();
                    system.Release(this);
                    return;
                }
                if (attracted || dist < player.Stats.Get(Stat.PickupRadius))
                {
                    attracted = true;
                    velocity = Vector2.MoveTowards(velocity, toPlayer.normalized * 16f, 40f * dt);
                }
            }

            if (!attracted) velocity = Vector2.MoveTowards(velocity, Vector2.down * DriftSpeed, 4f * dt);
            transform.position += (Vector3)(velocity * dt);

            if (transform.position.y < -ScreenBounds.HalfHeight - 1f) system.Release(this);
        }
    }
}
