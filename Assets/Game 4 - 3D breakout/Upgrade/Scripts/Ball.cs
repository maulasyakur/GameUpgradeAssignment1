using UnityEngine;

namespace Game4Upgrade
{
    public class Ball : MonoBehaviour
    {
        public float maxVelocity = 20.0f;
        public float minVelocity = 15.0f;

        private Rigidbody body;
        private Paddle attachedPaddle;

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

            if (!HasReportedLost && transform.position.z <= -3.0f)
            {
                HasReportedLost = true;
                BreakoutGame.Instance.LostBall();
                Destroy(gameObject);
            }
        }

        public void AttachToPaddle(Paddle paddle)
        {
            attachedPaddle = paddle;
            HasReportedLost = false;
            body.linearVelocity = Vector3.zero;
            body.isKinematic = true;
            transform.position = paddle.transform.position + Vector3.forward * 1.25f;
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
