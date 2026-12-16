using UnityEngine;

namespace Game4Upgrade
{
    public class Paddle : MonoBehaviour
    {
        public float moveSpeed = 15.0f;

        private const float minimumX = -14.0f;
        private const float maximumX = 14.0f;
        private Camera gameCamera;

        private void Start()
        {
            gameCamera = Camera.main;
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

            targetX = Mathf.Clamp(targetX, minimumX, maximumX);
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
