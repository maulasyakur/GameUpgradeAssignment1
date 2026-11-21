using System.Collections.Generic;
using UnityEngine;

namespace SpaceShooter
{
    /// <summary>
    /// Lightweight circle collider. Hitboxes register per team so projectiles only test the side they can hurt.
    /// We use this instead of Physics2D: no layer matrix, no rigidbody setup, fully deterministic.
    /// </summary>
    public class Hitbox : MonoBehaviour
    {
        private static readonly List<Hitbox> PlayerSide = new List<Hitbox>();
        private static readonly List<Hitbox> EnemySide = new List<Hitbox>();
        private static readonly List<Hitbox> QueryBuffer = new List<Hitbox>();

        public Team Team { get; private set; }
        public float Radius { get; set; }
        public IDamageable Target { get; private set; }
        public Vector2 Position => transform.position;

        private bool initialized;
        private bool registered;

        public void Init(Team team, float radius, IDamageable target)
        {
            Unregister();
            Team = team;
            Radius = radius;
            Target = target;
            initialized = true;
            if (isActiveAndEnabled) Register();
        }

        private void OnEnable() { if (initialized) Register(); }
        private void OnDisable() => Unregister();

        private void Register()
        {
            if (registered) return;
            ListFor(Team).Add(this);
            registered = true;
        }

        private void Unregister()
        {
            if (!registered) return;
            ListFor(Team).Remove(this);
            registered = false;
        }

        private static List<Hitbox> ListFor(Team team) => team == Team.Player ? PlayerSide : EnemySide;

        public static IReadOnlyList<Hitbox> All(Team team) => ListFor(team);

        /// <summary>Returns a shared buffer of hitboxes of <paramref name="team"/> overlapping the circle. Copy it if you keep it.</summary>
        public static List<Hitbox> Overlap(Team team, Vector2 point, float radius)
        {
            QueryBuffer.Clear();
            List<Hitbox> list = ListFor(team);
            for (int i = 0; i < list.Count; i++)
            {
                Hitbox h = list[i];
                float r = h.Radius + radius;
                if ((h.Position - point).sqrMagnitude <= r * r) QueryBuffer.Add(h);
            }
            return QueryBuffer;
        }

        public static Hitbox Nearest(Team team, Vector2 point, float maxDistance = float.MaxValue)
        {
            Hitbox best = null;
            float bestSqr = maxDistance * maxDistance;
            List<Hitbox> list = ListFor(team);
            for (int i = 0; i < list.Count; i++)
            {
                float d = (list[i].Position - point).sqrMagnitude;
                if (d < bestSqr) { bestSqr = d; best = list[i]; }
            }
            return best;
        }

        /// <summary>Called on scene start so stale entries from a previous run can never leak.</summary>
        public static void ClearAll()
        {
            PlayerSide.Clear();
            EnemySide.Clear();
        }
    }
}
