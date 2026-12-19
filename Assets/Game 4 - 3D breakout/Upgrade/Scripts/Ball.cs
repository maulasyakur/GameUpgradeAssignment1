using UnityEngine;

namespace Game4Upgrade
{
    public class Ball : MonoBehaviour
    {
        public float maxVelocity = 20.0f;
        public float minVelocity = 15.0f;

        [Header("Trail")]
        [SerializeField] private float trailTime = 0.25f;
        [SerializeField] private float trailWidth = 0.7f;
        [SerializeField] private float trailAlpha = 0.6f;

        private static Material trailMaterial;

        private Rigidbody body;
        private Paddle attachedPaddle;
        private TrailRenderer trail;

        public bool IsAttached
        {
            get { return attachedPaddle != null; }
        }

        public bool HasReportedLost { get; private set; }

        public Vector3 Velocity
        {
            get { return body.linearVelocity; }
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.linearVelocity = Vector3.zero;
            body.isKinematic = true;
            body.constraints |= RigidbodyConstraints.FreezePositionY;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            CreateTrail();
        }

        private void CreateTrail()
        {
            if (trailMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null)
                {
                    return;
                }
                trailMaterial = new Material(shader);
            }

            trail = gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = trailMaterial;
            trail.time = trailTime;
            trail.startWidth = trailWidth;
            trail.endWidth = 0.0f;
            trail.minVertexDistance = 0.05f;
            trail.alignment = LineAlignment.View;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;

            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0.0f), new GradientColorKey(new Color(0.75f, 0.9f, 1.0f), 1.0f) },
                new[] { new GradientAlphaKey(trailAlpha, 0.0f), new GradientAlphaKey(0.0f, 1.0f) });
            trail.colorGradient = gradient;
            trail.emitting = false;
        }

        private void SetTrailEmitting(bool emitting)
        {
            if (trail == null)
            {
                return;
            }

            // Always start from a clean ribbon so it never smears from the paddle to the launch point.
            trail.Clear();
            trail.emitting = emitting;
        }

        private void Update()
        {
            if (attachedPaddle != null)
            {
                transform.position = attachedPaddle.transform.position + Vector3.forward * 1.25f;
                return;
            }

            float speed = body.linearVelocity.magnitude;
            if (speed > maxVelocity)
            {
                body.linearVelocity = body.linearVelocity.normalized * maxVelocity;
            }
            else if (speed > 0.0f && speed < minVelocity)
            {
                body.linearVelocity = body.linearVelocity.normalized * minVelocity;
            }

            if (transform.position.z <= -3.0f)
            {
                Lose();
            }
        }

        /// <summary>Reports this ball as lost to the game and removes it (what happens when it falls off the bottom).</summary>
        public void Lose()
        {
            if (HasReportedLost)
            {
                return;
            }

            HasReportedLost = true;
            BreakoutGame.Instance.LostBall();
            Destroy(gameObject);
        }

        public void AttachToPaddle(Paddle paddle)
        {
            attachedPaddle = paddle;
            HasReportedLost = false;
            body.linearVelocity = Vector3.zero;
            body.isKinematic = true;
            transform.position = paddle.transform.position + Vector3.forward * 1.25f;
            SetTrailEmitting(false);
        }

        public void Launch(Vector3 direction)
        {
            attachedPaddle = null;
            body.isKinematic = false;
            direction = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (direction.sqrMagnitude < 0.001f)
            {
                direction = Vector3.forward;
            }
            body.linearVelocity = direction.normalized * maxVelocity;
            SetTrailEmitting(true);
        }

        public void BounceOffPaddle(Paddle paddle)
        {
            attachedPaddle = null;
            body.isKinematic = false;

            float halfWidth = Mathf.Max(paddle.transform.localScale.x * 0.5f, 0.1f);
            float hitOffset = Mathf.Clamp((transform.position.x - paddle.transform.position.x) / halfWidth, -1.0f, 1.0f);
            float horizontal = hitOffset * 0.85f;
            Vector3 direction = new Vector3(horizontal, 0.0f, Mathf.Sqrt(1.0f - horizontal * horizontal));
            float speed = Mathf.Clamp(body.linearVelocity.magnitude, minVelocity, maxVelocity);
            body.linearVelocity = direction * speed;
        }
    }
}
