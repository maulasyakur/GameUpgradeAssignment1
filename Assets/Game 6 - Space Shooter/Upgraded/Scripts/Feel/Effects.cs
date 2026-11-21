using UnityEngine;

namespace SpaceShooter
{
    /// <summary>Pooled sprite particles for explosions and laser impacts (no ParticleSystem setup needed).</summary>
    public class Effects : MonoBehaviour
    {
        public static Effects Instance { get; private set; }

        [SerializeField] private GameConfig config;
        private GameObjectPool<Spark> pool;

        private void Awake()
        {
            Instance = this;
            pool = new GameObjectPool<Spark>(Create, 96);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private Spark Create()
        {
            var go = new GameObject("Spark");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 40;
            return go.AddComponent<Spark>();
        }

        public void Impact(Vector2 pos, bool playerShot)
        {
            Color c = playerShot ? new Color(0.6f, 0.85f, 1f) : new Color(1f, 0.5f, 0.4f);
            Emit(pos, config.impact, c, Vector2.zero, 0.5f, 0.12f, 0f);
        }

        /// <summary>Flash + debris burst. Size ~1 for a normal enemy, 2-3 for elites and the player.</summary>
        public void Explosion(Vector2 pos, float size, Color tint)
        {
            Emit(pos, config.impact, Color.white, Vector2.zero, 1.4f * size, 0.18f, 0f);
            int count = Mathf.RoundToInt(10 * size);
            for (int i = 0; i < count; i++)
            {
                Vector2 vel = Random.insideUnitCircle.normalized * Random.Range(2f, 7f) * Mathf.Sqrt(size);
                Color c = Color.Lerp(tint, new Color(1f, 0.75f, 0.3f), Random.value * 0.7f);
                Emit(pos, SpriteUtil.Pick(config.sparks), c, vel, Random.Range(0.3f, 0.7f) * Mathf.Sqrt(size),
                    Random.Range(0.35f, 0.7f), Random.Range(-360f, 360f));
            }
        }

        private void Emit(Vector2 pos, Sprite sprite, Color color, Vector2 velocity, float size, float life, float spin)
        {
            if (sprite == null) return;
            Spark s = pool.Get();
            s.Play(this, pos, sprite, color, velocity, size, life, spin);
        }

        public void Release(Spark s) => pool.Release(s);
    }

    public class Spark : MonoBehaviour
    {
        private Effects owner;
        private SpriteRenderer sr;
        private Vector2 velocity;
        private Color color;
        private float size;
        private float life;
        private float maxLife;
        private float spin;

        public void Play(Effects fx, Vector2 pos, Sprite sprite, Color c, Vector2 vel, float s, float lifetime, float spinSpeed)
        {
            owner = fx;
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            sr.sprite = sprite;
            color = c;
            velocity = vel;
            size = s;
            life = maxLife = lifetime;
            spin = spinSpeed;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
            Apply(0f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            life -= dt;
            if (life <= 0f)
            {
                owner.Release(this);
                return;
            }
            velocity *= 1f - 3f * dt;
            transform.position += (Vector3)(velocity * dt);
            transform.Rotate(0f, 0f, spin * dt);
            Apply(1f - life / maxLife);
        }

        private void Apply(float t)
        {
            transform.localScale = Vector3.one * size * Mathf.Lerp(1f, 0.2f, t * t);
            sr.color = new Color(color.r, color.g, color.b, 1f - t);
        }
    }
}
