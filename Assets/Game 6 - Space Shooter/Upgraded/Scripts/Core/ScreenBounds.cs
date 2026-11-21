using UnityEngine;

namespace SpaceShooter
{
    /// <summary>
    /// The playfield in world units. Width is capped so very wide monitors still feel like a vertical shooter.
    /// (Generalizes the orthographicSize * aspect math from the original Space Shooter scripts.)
    /// </summary>
    public static class ScreenBounds
    {
        public const float MaxHalfWidth = 8.5f;

        public static float HalfWidth { get; private set; } = 8f;
        public static float HalfHeight { get; private set; } = 8f;
        public static float CameraHalfWidth { get; private set; } = 8f;

        public static void Refresh(Camera cam)
        {
            if (cam == null) return;
            HalfHeight = cam.orthographicSize;
            CameraHalfWidth = cam.orthographicSize * cam.aspect;
            HalfWidth = Mathf.Min(CameraHalfWidth, MaxHalfWidth);
        }

        public static bool IsFarOutside(Vector2 p, float margin = 2f)
        {
            return p.y < -HalfHeight - margin || p.y > HalfHeight + margin + 2f ||
                   p.x < -CameraHalfWidth - margin || p.x > CameraHalfWidth + margin;
        }

        public static bool IsVisible(Vector2 p, float margin = 0f)
        {
            return p.y < HalfHeight - margin && p.y > -HalfHeight + margin &&
                   Mathf.Abs(p.x) < CameraHalfWidth - margin;
        }
    }
}
