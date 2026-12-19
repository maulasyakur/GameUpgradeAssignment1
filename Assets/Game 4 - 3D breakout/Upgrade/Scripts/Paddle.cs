using System.Collections;
using UnityEngine;

namespace Game4Upgrade
{
    public class Paddle : MonoBehaviour
    {
        public float moveSpeed = 15.0f;

        [SerializeField] private Collider leftWall;
        [SerializeField] private Collider rightWall;

        [Header("Size animation")]
        [SerializeField] private float growDuration = 0.35f;
        [SerializeField] private float shrinkDuration = 0.3f;
        [SerializeField] private float flashDuration = 0.3f;
        [SerializeField] private float flashStrength = 0.6f;

        private Camera gameCamera;
        private Collider paddleCollider;
        private WhiteFlash flash;
        private Coroutine scaleRoutine;
        private float targetScaleX;

        /// <summary>The width the paddle is animating towards (equals the current width when idle).</summary>
        public float TargetScaleX
        {
            get { return targetScaleX; }
        }

        /// <summary>When set, the paddle goes to this X instead of following the mouse or keys (used by debug auto-play).</summary>
        public float? OverrideTargetX { get; set; }

        private void Awake()
        {
            targetScaleX = transform.localScale.x;
            flash = WhiteFlash.GetOrAdd(gameObject);
        }

        private void Start()
        {
            gameCamera = Camera.main;
            paddleCollider = GetComponent<Collider>();

            if (leftWall == null || rightWall == null || paddleCollider == null)
            {
                Debug.LogError("Paddle requires its collider and references to both side-wall colliders.");
            }
        }

        private void Update()
        {
            float targetX = transform.position.x;
            Plane playPlane = new Plane(Vector3.up, new Vector3(0.0f, transform.position.y, 0.0f));
            bool mousePositionSet = false;

            if (gameCamera != null)
            {
                Ray mouseRay = gameCamera.ScreenPointToRay(Input.mousePosition);
                if (playPlane.Raycast(mouseRay, out float distance))
                {
                    targetX = mouseRay.GetPoint(distance).x;
                    mousePositionSet = true;
                }
            }

            if (!mousePositionSet)
            {
                targetX += Input.GetAxis("Horizontal") * moveSpeed * Time.deltaTime;
            }

            if (OverrideTargetX.HasValue)
            {
                targetX = OverrideTargetX.Value;
            }

            if (leftWall != null && rightWall != null && paddleCollider != null)
            {
                float minimumX = leftWall.bounds.max.x + paddleCollider.bounds.extents.x;
                float maximumX = rightWall.bounds.min.x - paddleCollider.bounds.extents.x;
                targetX = Mathf.Clamp(targetX, minimumX, maximumX);
            }

            transform.position = new Vector3(targetX, transform.position.y, transform.position.z);
        }

        private void OnCollisionEnter(Collision collision)
        {
            Ball ball = collision.gameObject.GetComponent<Ball>();
            if (ball == null || BreakoutGame.Instance == null || !BreakoutGame.Instance.IsPlaying)
            {
                return;
            }

            ball.BounceOffPaddle(this);
            BreakoutGame.Instance.PaddleBounced();
        }

        /// <summary>Grows the paddle to a new width with a little overshoot and a white flash.</summary>
        public void ExtendTo(float newScaleX)
        {
            targetScaleX = newScaleX;
            StartScaleAnimation(newScaleX, growDuration, true);
            flash.Flash(flashDuration, flashStrength);
        }

        /// <summary>A coloured glow on the paddle, e.g. green when a life is gained.</summary>
        public void GlowColor(Color tint)
        {
            flash.Flash(flashDuration * 1.5f, 0.8f, tint);
        }

        /// <summary>Returns the paddle to its normal width, either at once or with a smooth shrink.</summary>
        public void ResetPaddle(float baseScaleX, bool immediate = true)
        {
            targetScaleX = baseScaleX;

            if (immediate)
            {
                if (scaleRoutine != null)
                {
                    StopCoroutine(scaleRoutine);
                    scaleRoutine = null;
                }
                SetScaleX(baseScaleX);
                flash.Clear();
            }
            else
            {
                StartScaleAnimation(baseScaleX, shrinkDuration, false);
            }
        }

        private void StartScaleAnimation(float toScaleX, float duration, bool overshoot)
        {
            if (scaleRoutine != null)
            {
                StopCoroutine(scaleRoutine);
            }
            scaleRoutine = StartCoroutine(ScaleRoutine(toScaleX, duration, overshoot));
        }

        private IEnumerator ScaleRoutine(float toScaleX, float duration, bool overshoot)
        {
            float fromScaleX = transform.localScale.x;
            float elapsed = 0.0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = overshoot ? Easing.OutBack(t) : Easing.InOutCubic(t);
                SetScaleX(Mathf.LerpUnclamped(fromScaleX, toScaleX, eased));
                yield return null;
            }

            SetScaleX(toScaleX);
            scaleRoutine = null;
        }

        private void SetScaleX(float scaleX)
        {
            Vector3 scale = transform.localScale;
            scale.x = scaleX;
            transform.localScale = scale;
        }
    }
}
