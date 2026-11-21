using System.Collections.Generic;
using UnityEngine;

namespace SpaceShooter
{
    /// <summary>Everything needed to fire one projectile.</summary>
    public struct ProjectileSpec
    {
        public Team Owner;
        public Vector2 Position;
        public Vector2 Direction;
        public float Speed;
        public Sprite Sprite;
        public Color Tint;
        public float Scale;
        public float Radius;
        public DamageInfo Damage;
        public int Pierce;
        public bool Homing;
        public float Lifetime;
    }

    /// <summary>Spawns and recycles projectiles for both teams.</summary>
    public class ProjectileSystem : MonoBehaviour
    {
        public static ProjectileSystem Instance { get; private set; }

        private GameObjectPool<Projectile> pool;

        private void Awake()
        {
            Instance = this;
            pool = new GameObjectPool<Projectile>(CreateProjectile, 64);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private Projectile CreateProjectile()
        {
            var go = new GameObject("Projectile");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 20;
            return go.AddComponent<Projectile>();
        }

        public Projectile Fire(ProjectileSpec spec)
        {
            if (spec.Scale <= 0f) spec.Scale = 1f;
            if (spec.Lifetime <= 0f) spec.Lifetime = 6f;
            if (spec.Tint.a <= 0f) spec.Tint = Color.white;
            Projectile p = pool.Get();
            p.Launch(this, spec);
            return p;
        }

        public void Release(Projectile p) => pool.Release(p);
    }

    public class Projectile : MonoBehaviour
    {
        private static readonly List<Hitbox> HitScratch = new List<Hitbox>();
        private const float HomingTurnRate = 360f;

        private readonly HashSet<Hitbox> alreadyHit = new HashSet<Hitbox>();
        private ProjectileSystem system;
        private SpriteRenderer sr;
        private ProjectileSpec spec;
        private Vector2 velocity;
        private int pierceLeft;
        private float life;

        public void Launch(ProjectileSystem owner, ProjectileSpec s)
        {
            system = owner;
            spec = s;
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            sr.sprite = s.Sprite;
            sr.color = s.Tint;
            transform.localScale = Vector3.one * s.Scale;
            transform.position = s.Position;
            velocity = s.Direction.normalized * s.Speed;
            pierceLeft = s.Pierce;
            life = s.Lifetime;
            alreadyHit.Clear();
            FaceVelocity();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (spec.Homing) Steer(dt);

            Vector2 pos = (Vector2)transform.position + velocity * dt;
            transform.position = pos;

            life -= dt;
            if (life <= 0f || ScreenBounds.IsFarOutside(pos, 1f))
            {
                system.Release(this);
                return;
            }

            HitScratch.Clear();
            HitScratch.AddRange(Hitbox.Overlap(spec.Owner.Opposite(), pos, spec.Radius));
            for (int i = 0; i < HitScratch.Count; i++)
            {
                Hitbox h = HitScratch[i];
                if (h == null || !alreadyHit.Add(h)) continue;
                DamageInfo info = spec.Damage;
                info.Point = pos;
                h.Target?.TakeDamage(info);
                Effects.Instance?.Impact(pos, spec.Owner == Team.Player);

                if (pierceLeft <= 0)
                {
                    system.Release(this);
                    return;
                }
                pierceLeft--;
            }
        }

        private void Steer(float dt)
        {
            Hitbox target = Hitbox.Nearest(spec.Owner.Opposite(), transform.position, 12f);
            if (target == null) return;
            Vector2 desired = (target.Position - (Vector2)transform.position).normalized * spec.Speed;
            velocity = Vector3.RotateTowards(velocity, desired, HomingTurnRate * Mathf.Deg2Rad * dt, 0f);
            FaceVelocity();
        }

        private void FaceVelocity()
        {
            if (velocity.sqrMagnitude < 0.0001f) return;
            float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg - 90f;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
