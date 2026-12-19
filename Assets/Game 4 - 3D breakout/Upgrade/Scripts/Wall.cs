using UnityEngine;

namespace Game4Upgrade
{
    public class Wall : MonoBehaviour
    {
        private void OnCollisionEnter(Collision collision)
        {
            if (collision.gameObject.GetComponent<Ball>() != null &&
                BreakoutGame.Instance != null &&
                BreakoutGame.Instance.IsPlaying)
            {
                BreakoutGame.Instance.WallBounced();
            }
        }
    }
}
