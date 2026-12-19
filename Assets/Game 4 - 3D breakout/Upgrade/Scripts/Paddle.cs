using UnityEngine;

namespace Game4Upgrade
{
    public class Paddle : MonoBehaviour
    {
        public float moveSpeed = 15.0f;

        [SerializeField] private Collider leftWall;
        [SerializeField] private Collider rightWall;

        private Camera gameCamera;
        private Collider paddleCollider;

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

        public void ResetPaddle(float baseScaleX)
        {
            Vector3 scale = transform.localScale;
            scale.x = baseScaleX;
            transform.localScale = scale;
        }
    }
}
