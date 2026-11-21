using UnityEngine;

namespace SpaceShooter
{
    /// <summary>Tiled Kenney background scrolling downward plus two parallax star layers.</summary>
    public class ScrollingBackground : MonoBehaviour
    {
        private const float BackgroundSpeed = 0.6f;
        private const int StarsPerLayer = 40;

        private Transform[] tiles;
        private float tileHeight;
        private Transform[] stars;
        private float[] starSpeeds;

        [SerializeField] private GameConfig config;

        private void Start()
        {
            Sprite background = SpriteUtil.Pick(config.backgrounds);
            float w = ScreenBounds.CameraHalfWidth * 2f + 2f;
            tileHeight = ScreenBounds.HalfHeight * 2f + 2f;
            tiles = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                SpriteRenderer sr = SpriteUtil.AddChildSprite(transform, "Bg" + i, background, -100);
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = new Vector2(w, tileHeight);
                tiles[i] = sr.transform;
                tiles[i].localPosition = new Vector3(0f, i * tileHeight, 0f);
            }

            // Darken the gutters outside the playfield on wide screens.
            if (ScreenBounds.CameraHalfWidth > ScreenBounds.HalfWidth + 0.1f)
            {
                float gutter = ScreenBounds.CameraHalfWidth - ScreenBounds.HalfWidth;
                for (int side = -1; side <= 1; side += 2)
                {
                    SpriteRenderer g = SpriteUtil.AddChildSprite(transform, "Gutter", SpriteUtil.White, 50,
                        new Vector3(side * (ScreenBounds.HalfWidth + gutter / 2f), 0f, 0f));
                    g.transform.localScale = new Vector3(gutter, tileHeight, 1f);
                    g.color = new Color(0f, 0f, 0.05f, 0.55f);
                    SpriteRenderer edge = SpriteUtil.AddChildSprite(transform, "Edge", SpriteUtil.White, 51,
                        new Vector3(side * ScreenBounds.HalfWidth, 0f, 0f));
                    edge.transform.localScale = new Vector3(0.04f, tileHeight, 1f);
                    edge.color = new Color(0.4f, 0.7f, 1f, 0.35f);
                }
            }

            stars = new Transform[StarsPerLayer * 2];
            starSpeeds = new float[stars.Length];
            for (int i = 0; i < stars.Length; i++)
            {
                bool near = i >= StarsPerLayer;
                SpriteRenderer sr = SpriteUtil.AddChildSprite(transform, "Star", config.star, -90,
                    new Vector3(Random.Range(-w / 2f, w / 2f), Random.Range(-tileHeight / 2f, tileHeight / 2f), 0f),
                    near ? Random.Range(0.25f, 0.4f) : Random.Range(0.1f, 0.2f));
                sr.color = new Color(1f, 1f, 1f, near ? 0.8f : 0.4f);
                stars[i] = sr.transform;
                starSpeeds[i] = near ? Random.Range(4f, 6f) : Random.Range(1.5f, 2.5f);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (tiles == null || dt <= 0f) return;

            foreach (Transform t in tiles)
            {
                t.localPosition += Vector3.down * BackgroundSpeed * dt;
                if (t.localPosition.y <= -tileHeight) t.localPosition += Vector3.up * tileHeight * 2f;
            }

            float half = tileHeight / 2f;
            for (int i = 0; i < stars.Length; i++)
            {
                Transform s = stars[i];
                s.localPosition += Vector3.down * starSpeeds[i] * dt;
                if (s.localPosition.y < -half) s.localPosition = new Vector3(s.localPosition.x, half, 0f);
            }
        }
    }
}
