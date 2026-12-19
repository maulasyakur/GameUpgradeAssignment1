using UnityEngine;

namespace Game4Upgrade
{
    public class PowerUp : MonoBehaviour
    {
        public float fallSpeed = 4.0f;

        private BreakoutUpgrade upgrade;

        public void Initialize(BreakoutUpgrade type)
        {
            upgrade = type;
        }

        private void Update()
        {
            if (BreakoutGame.Instance == null || !BreakoutGame.Instance.IsPlaying)
            {
                return;
            }

            transform.position += Vector3.back * fallSpeed * Time.deltaTime;
            if (transform.position.z < -4.0f)
            {
                Destroy(gameObject);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<Paddle>() != null &&
                BreakoutGame.Instance != null &&
                BreakoutGame.Instance.IsPlaying)
            {
                BreakoutGame.Instance.CollectUpgrade(upgrade, gameObject);
            }
        }
    }
}
