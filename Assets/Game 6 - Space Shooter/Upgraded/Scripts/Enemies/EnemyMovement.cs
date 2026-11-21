using UnityEngine;

namespace SpaceShooter
{
    /// <summary>Strategy for how an enemy flies. One small class per <see cref="MovementPattern"/>.</summary>
    public interface IEnemyMovement
    {
        void Tick(Transform t, float dt);
    }

    public static class EnemyMovementFactory
    {
        public static IEnemyMovement Create(MovementPart part, float speed, bool elite = false)
        {
            MovementPattern pattern = part != null ? part.pattern : MovementPattern.Straight;
            float amplitude = part != null ? part.amplitude : 1f;
            float frequency = part != null ? part.frequency : 1f;
            switch (pattern)
            {
                case MovementPattern.ZigZag: return new ZigZagMovement(speed, amplitude);
                case MovementPattern.Sine: return new SineMovement(speed, amplitude, frequency);
                case MovementPattern.Dive: return new DiveMovement(speed);
                case MovementPattern.HoverStrafe: return new HoverStrafeMovement(speed, amplitude, elite ? 2.5f : 1f);
                default: return new StraightMovement(speed);
            }
        }
    }

    public class StraightMovement : IEnemyMovement
    {
        private readonly float speed;
        public StraightMovement(float speed) { this.speed = speed; }
        public void Tick(Transform t, float dt) => t.position += Vector3.down * speed * dt;
    }

    public class ZigZagMovement : IEnemyMovement
    {
        private readonly float speed;
        private readonly float sideSpeed;
        private float direction = Random.value < 0.5f ? -1f : 1f;
        private float switchTimer = Random.Range(0.6f, 1.2f);

        public ZigZagMovement(float speed, float amplitude)
        {
            this.speed = speed;
            sideSpeed = speed * Mathf.Max(0.5f, amplitude * 0.5f);
        }

        public void Tick(Transform t, float dt)
        {
            switchTimer -= dt;
            Vector3 p = t.position;
            if (switchTimer <= 0f || Mathf.Abs(p.x) > ScreenBounds.HalfWidth - 0.6f)
            {
                direction = Mathf.Abs(p.x) > ScreenBounds.HalfWidth - 0.6f ? -Mathf.Sign(p.x) : -direction;
                switchTimer = Random.Range(0.7f, 1.3f);
            }
            t.position = p + new Vector3(direction * sideSpeed, -speed, 0f) * dt;
        }
    }

    public class SineMovement : IEnemyMovement
    {
        private readonly float speed;
        private readonly float amplitude;
        private readonly float frequency;
        private float time = Random.value * 6f;
        private float centerX = float.NaN;

        public SineMovement(float speed, float amplitude, float frequency)
        {
            this.speed = speed;
            this.amplitude = amplitude;
            this.frequency = frequency;
        }

        public void Tick(Transform t, float dt)
        {
            if (float.IsNaN(centerX))
                centerX = Mathf.Clamp(t.position.x, -ScreenBounds.HalfWidth + amplitude, ScreenBounds.HalfWidth - amplitude);
            time += dt;
            float x = centerX + Mathf.Sin(time * frequency) * amplitude;
            t.position = new Vector3(x, t.position.y - speed * dt, 0f);
        }
    }

    /// <summary>Drops into the top of the screen, pauses to aim, then dashes at where the player was.</summary>
    public class DiveMovement : IEnemyMovement
    {
        private enum Phase { Enter, Aim, Dash }

        private readonly float speed;
        private readonly float stopY = Random.Range(0.25f, 0.55f);
        private Phase phase = Phase.Enter;
        private float aimTimer = 0.6f;
        private Vector3 dashDir = Vector3.down;

        public DiveMovement(float speed) { this.speed = speed; }

        public void Tick(Transform t, float dt)
        {
            switch (phase)
            {
                case Phase.Enter:
                    t.position += Vector3.down * speed * 1.2f * dt;
                    if (t.position.y <= ScreenBounds.HalfHeight * stopY) phase = Phase.Aim;
                    break;
                case Phase.Aim:
                    aimTimer -= dt;
                    t.position += new Vector3(Mathf.Sin(Time.time * 40f) * 0.02f, 0f, 0f);
                    if (aimTimer <= 0f)
                    {
                        Vector3 target = PlayerShip.Instance != null ? PlayerShip.Instance.transform.position : t.position + Vector3.down;
                        dashDir = (target - t.position).normalized;
                        if (dashDir.y > -0.2f) dashDir = new Vector3(dashDir.x, -0.2f, 0f).normalized;
                        phase = Phase.Dash;
                    }
                    break;
                case Phase.Dash:
                    t.position += dashDir * speed * 3.2f * dt;
                    break;
            }
        }
    }

    /// <summary>Descends to a hover line, strafes side to side for a while, then leaves.</summary>
    public class HoverStrafeMovement : IEnemyMovement
    {
        private readonly float speed;
        private readonly float sideSpeed;
        private readonly float hoverY = Random.Range(0.3f, 0.65f);
        private float stayTime = Random.Range(9f, 14f);
        private float direction = Random.value < 0.5f ? -1f : 1f;

        public HoverStrafeMovement(float speed, float amplitude, float stayMultiplier = 1f)
        {
            this.speed = speed;
            sideSpeed = speed * Mathf.Max(0.6f, amplitude * 0.4f);
            stayTime *= stayMultiplier;
        }

        public void Tick(Transform t, float dt)
        {
            Vector3 p = t.position;
            float targetY = ScreenBounds.HalfHeight * hoverY;
            if (stayTime > 0f && p.y > targetY)
            {
                p.y -= speed * 1.3f * dt;
            }
            else if (stayTime > 0f)
            {
                stayTime -= dt;
                p.x += direction * sideSpeed * dt;
                if (Mathf.Abs(p.x) > ScreenBounds.HalfWidth - 0.8f) direction = -Mathf.Sign(p.x);
            }
            else
            {
                p.y -= speed * 1.5f * dt;
            }
            t.position = p;
        }
    }
}
