using UnityEngine;

namespace Game4Upgrade
{
    /// <summary>Runtime-built particle bursts that need no prefabs or assets.</summary>
    public static class BurstEffect
    {
        private static Texture2D glowTexture;
        private static Material glowMaterial;

        /// <summary>A bright flash plus a ring of spark streaks, used when an extra-ball upgrade splits a ball.</summary>
        public static void Split(Vector3 position)
        {
            Material material = GetGlowMaterial();
            if (material == null)
            {
                return;
            }

            // Lift it above the bricks so nothing can clip the effect.
            position += Vector3.up * 1.5f;
            SpawnCore(position, material);
            SpawnSparks(position, material);
        }

        private static void SpawnCore(Vector3 position, Material material)
        {
            GameObject core = new GameObject("Split Flash");
            core.transform.position = position;

            ParticleSystem system = core.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.duration = 0.3f;
            main.loop = false;
            main.playOnAwake = false;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.28f;
            main.startSpeed = 0.0f;
            main.startSize = 3.5f;
            main.startColor = new Color(1.0f, 0.92f, 0.55f, 0.95f);
            main.maxParticles = 1;
            main.stopAction = ParticleSystemStopAction.Destroy;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0.0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0.0f, (short)1) });

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;

            // Expands quickly and fades, like a shockwave flash.
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1.0f, AnimationCurve.EaseInOut(0.0f, 0.2f, 1.0f, 1.0f));

            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = FadeOutGradient();

            core.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            system.Play();
        }

        private static void SpawnSparks(Vector3 position, Material material)
        {
            GameObject sparks = new GameObject("Split Sparks");
            sparks.transform.position = position;
            // Lie flat so the circle shape sprays outward in the play plane (XZ).
            sparks.transform.rotation = Quaternion.Euler(90.0f, 0.0f, 0.0f);

            ParticleSystem system = sparks.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.duration = 0.6f;
            main.loop = false;
            main.playOnAwake = false;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6.0f, 14.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.95f, 0.5f, 1.0f), new Color(1.0f, 0.55f, 0.15f, 1.0f));
            main.maxParticles = 32;
            main.stopAction = ParticleSystemStopAction.Destroy;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0.0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0.0f, (short)28) });

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.2f;
            shape.radiusThickness = 0.0f;

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1.0f, AnimationCurve.Linear(0.0f, 1.0f, 1.0f, 0.0f));

            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = FadeOutGradient();

            ParticleSystemRenderer particleRenderer = sparks.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = material;
            particleRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            particleRenderer.velocityScale = 0.06f;
            particleRenderer.lengthScale = 1.5f;

            system.Play();
        }

        private static ParticleSystem.MinMaxGradient FadeOutGradient()
        {
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0.0f), new GradientColorKey(Color.white, 1.0f) },
                new[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(0.0f, 1.0f) });
            return new ParticleSystem.MinMaxGradient(gradient);
        }

        private static Material GetGlowMaterial()
        {
            if (glowMaterial != null)
            {
                return glowMaterial;
            }

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                return null;
            }

            if (glowTexture == null)
            {
                glowTexture = CreateGlowTexture(64);
            }

            glowMaterial = new Material(shader);
            glowMaterial.mainTexture = glowTexture;
            glowMaterial.hideFlags = HideFlags.HideAndDontSave;
            return glowMaterial;
        }

        // A white disc with a soft edge, so the particles are round and glowy instead of square.
        private static Texture2D CreateGlowTexture(int size)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.hideFlags = HideFlags.HideAndDontSave;

            Color[] pixels = new Color[size * size];
            float radius = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(radius, radius)) / radius;
                    float alpha = Mathf.Pow(Mathf.Clamp01(1.0f - distance), 1.4f);
                    pixels[y * size + x] = new Color(1.0f, 1.0f, 1.0f, alpha);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
