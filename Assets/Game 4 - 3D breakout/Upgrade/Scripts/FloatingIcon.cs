using UnityEngine;

namespace Game4Upgrade
{
    /// <summary>
    /// An upgrade icon that pops in at a fixed point in the world, drifts up the screen and fades out.
    /// It does not follow anything: the point you spawn it at is its pivot. Lies flat like the falling
    /// power-up icons so it reads correctly from the top-down camera.
    /// </summary>
    public class FloatingIcon : MonoBehaviour
    {
        private const float HeightAbovePlayfield = 3.0f;

        private Vector3 origin;
        private SpriteRenderer spriteRenderer;
        private float baseScale;
        private float lifetime;
        private float riseDistance;
        private float elapsed;

        public static void Spawn(Sprite icon, Vector3 position, float worldWidth = 1.8f, float lifetime = 1.1f,
            float riseDistance = 2.5f)
        {
            if (icon == null)
            {
                return;
            }

            GameObject iconObject = new GameObject(icon.name + " Float");
            iconObject.AddComponent<FloatingIcon>().Begin(icon, position, worldWidth, lifetime, riseDistance);
        }

        private void Begin(Sprite icon, Vector3 position, float worldWidth, float duration, float rise)
        {
            origin = position + Vector3.up * HeightAbovePlayfield;
            lifetime = Mathf.Max(duration, 0.1f);
            riseDistance = rise;

            // Size the icon in world units, whatever the sprite's pixels-per-unit happens to be.
            baseScale = worldWidth / Mathf.Max(icon.bounds.size.x, 0.0001f);

            transform.rotation = Quaternion.Euler(-90.0f, 180.0f, 0.0f);
            transform.localScale = Vector3.zero;
            transform.position = origin;

            spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = icon;
            spriteRenderer.sortingOrder = 10;
        }

        private void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / lifetime);

            // Drifts towards the bricks (up the screen) from where it appeared.
            transform.position = origin + Vector3.forward * (riseDistance * Easing.OutCubic(t));

            // Quick overshoot pop in the first quarter, then hold.
            transform.localScale = Vector3.one * (baseScale * Easing.OutBack(t / 0.25f));

            // Fade out over the last 45%.
            Color color = spriteRenderer.color;
            color.a = 1.0f - Mathf.Clamp01((t - 0.55f) / 0.45f);
            spriteRenderer.color = color;

            if (t >= 1.0f)
            {
                Destroy(gameObject);
            }
        }
    }
}
