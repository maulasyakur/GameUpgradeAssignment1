using UnityEngine;

namespace Game4Upgrade
{
    /// <summary>Small easing helpers shared by the visual effects.</summary>
    public static class Easing
    {
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1.0f;
            t = Mathf.Clamp01(t) - 1.0f;
            return 1.0f + c3 * t * t * t + c1 * t * t;
        }

        public static float OutCubic(float t)
        {
            t = 1.0f - Mathf.Clamp01(t);
            return 1.0f - t * t * t;
        }

        public static float InOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? 4.0f * t * t * t : 1.0f - Mathf.Pow(-2.0f * t + 2.0f, 3.0f) * 0.5f;
        }
    }
}
