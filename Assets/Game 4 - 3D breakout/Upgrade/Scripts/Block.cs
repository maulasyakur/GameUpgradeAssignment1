using System.Collections;
using UnityEngine;

namespace Game4Upgrade
{
    public class Block : MonoBehaviour
    {
        [Header("Break effect")]
        [SerializeField] private float breakDuration = 0.22f;
        [SerializeField] private float shakeDistance = 0.18f;
        [SerializeField] private float shakeAngle = 12.0f;

        [Header("Shatter particles")]
        [SerializeField] private int shatterCount = 12;

        [Header("Level intro")]
        [SerializeField] private float introDuration = 0.4f;
        [SerializeField] private float introDropHeight = 2.5f;

        private static Mesh cubeMesh;

        private bool destroyed;
        private Collider blockCollider;
        private Vector3 baseScale;

        private void Awake()
        {
            blockCollider = GetComponent<Collider>();
            baseScale = transform.localScale;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (destroyed || collision.gameObject.GetComponent<Ball>() == null)
            {
                return;
            }

            destroyed = true;
            if (blockCollider != null)
            {
                // The ball has already bounced; stop the dying brick from blocking or hitting anything else.
                blockCollider.enabled = false;
            }

            if (BreakoutGame.Instance != null)
            {
                BreakoutGame.Instance.HitBlock(transform.position);
            }

            StartCoroutine(BreakRoutine());
        }

        /// <summary>Breaks the brick with the normal effects, without reporting a hit to the game (no score, no drop).</summary>
        public void BreakImmediately()
        {
            if (destroyed)
            {
                return;
            }

            destroyed = true;
            StopAllCoroutines();
            if (blockCollider != null)
            {
                blockCollider.enabled = false;
            }

            StartCoroutine(BreakRoutine());
        }

        /// <summary>
        /// Scales the brick in from nothing after <paramref name="delay"/> seconds.
        /// Returns the total time until the brick has landed and is solid.
        /// </summary>
        public float PlayIntro(float delay)
        {
            if (blockCollider != null)
            {
                blockCollider.enabled = false;
            }

            transform.localScale = Vector3.zero;
            StartCoroutine(IntroRoutine(delay));
            return delay + introDuration;
        }

        private IEnumerator IntroRoutine(float delay)
        {
            Vector3 restPosition = transform.position;
            Vector3 startPosition = restPosition + Vector3.up * introDropHeight;

            float waited = 0.0f;
            while (waited < delay)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            float elapsed = 0.0f;
            while (elapsed < introDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / introDuration);
                transform.localScale = baseScale * Easing.OutBack(t);
                transform.position = Vector3.LerpUnclamped(startPosition, restPosition, Easing.OutCubic(t));
                yield return null;
            }

            transform.localScale = baseScale;
            transform.position = restPosition;
            if (blockCollider != null && !destroyed)
            {
                blockCollider.enabled = true;
            }
        }

        private IEnumerator BreakRoutine()
        {
            WhiteFlash flash = WhiteFlash.GetOrAdd(gameObject);
            flash.SetAmount(1.0f);
            SpawnShatter();

            Vector3 startPosition = transform.position;
            Quaternion startRotation = transform.rotation;

            float elapsed = 0.0f;
            while (elapsed < breakDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / breakDuration);
                float falloff = 1.0f - t;

                // Shake in the play plane, strongest at the start.
                Vector3 offset = new Vector3(Random.Range(-1.0f, 1.0f), 0.0f, Random.Range(-1.0f, 1.0f)) * (shakeDistance * falloff);
                transform.position = startPosition + offset;
                transform.rotation = Quaternion.AngleAxis(Random.Range(-1.0f, 1.0f) * shakeAngle * falloff, Vector3.up) * startRotation;

                // Stay white, then shrink away and fade the flash over the last part.
                float tail = Mathf.Clamp01((t - 0.6f) / 0.4f);
                transform.localScale = baseScale * (1.0f - Easing.InOutCubic(tail));
                flash.SetAmount(1.0f - tail);

                yield return null;
            }

            Destroy(gameObject);
        }

        private void SpawnShatter()
        {
            MeshRenderer ownRenderer = GetComponent<MeshRenderer>();
            Mesh mesh = GetCubeMesh();
            if (shatterCount <= 0 || ownRenderer == null || mesh == null)
            {
                return;
            }

            // Emitter lies flat so its circle shape sprays outward in the play plane (XZ).
            GameObject shatter = new GameObject("Brick Shatter");
            shatter.transform.position = transform.position;
            shatter.transform.rotation = Quaternion.Euler(90.0f, 0.0f, 0.0f);

            ParticleSystem system = shatter.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.duration = 1.0f;
            main.loop = false;
            main.playOnAwake = false;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.0f, 7.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0.0f, Mathf.PI * 2.0f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0.0f, Mathf.PI * 2.0f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0.0f, Mathf.PI * 2.0f);
            main.gravityModifier = 0.8f;
            main.maxParticles = Mathf.Max(shatterCount, 1);
            main.stopAction = ParticleSystemStopAction.Destroy;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0.0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0.0f, (short)shatterCount) });

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.3f;
            shape.radiusThickness = 1.0f;

            // A little upward kick so the pieces pop instead of sliding flat.
            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0.0f);
            velocity.y = new ParticleSystem.MinMaxCurve(3.0f);
            velocity.z = new ParticleSystem.MinMaxCurve(0.0f);

            ParticleSystem.RotationOverLifetimeModule rotation = system.rotationOverLifetime;
            rotation.enabled = true;
            rotation.separateAxes = true;
            rotation.x = new ParticleSystem.MinMaxCurve(-8.0f, 8.0f);
            rotation.y = new ParticleSystem.MinMaxCurve(-8.0f, 8.0f);
            rotation.z = new ParticleSystem.MinMaxCurve(-8.0f, 8.0f);

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1.0f, AnimationCurve.Linear(0.0f, 1.0f, 1.0f, 0.0f));

            ParticleSystemRenderer particleRenderer = shatter.GetComponent<ParticleSystemRenderer>();
            particleRenderer.renderMode = ParticleSystemRenderMode.Mesh;
            particleRenderer.mesh = mesh;
            particleRenderer.sharedMaterial = ownRenderer.sharedMaterial;
            particleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            particleRenderer.receiveShadows = false;

            system.Play();
        }

        private static Mesh GetCubeMesh()
        {
            if (cubeMesh == null)
            {
                cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            }

            if (cubeMesh == null)
            {
                GameObject temporary = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cubeMesh = temporary.GetComponent<MeshFilter>().sharedMesh;
                Destroy(temporary);
            }

            return cubeMesh;
        }
    }
}
