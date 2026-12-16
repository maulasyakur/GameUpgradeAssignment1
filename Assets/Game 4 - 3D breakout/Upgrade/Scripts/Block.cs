using UnityEngine;

namespace Game4Upgrade
{
    public class Block : MonoBehaviour
    {
        private bool destroyed;

        private void OnCollisionEnter(Collision collision)
        {
            if (destroyed || collision.gameObject.GetComponent<Ball>() == null)
            {
                return;
            }

            destroyed = true;
            if (BreakoutGame.Instance != null)
            {
                BreakoutGame.Instance.HitBlock(transform.position);
            }
            Destroy(gameObject);
        }
    }
}
