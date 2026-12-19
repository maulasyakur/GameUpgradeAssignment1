using UnityEngine;

namespace Game4Upgrade
{
    /// <summary>
    /// Trauma-based camera shake. Add trauma (0-1); the shake strength is trauma squared, so small
    /// hits stay subtle and big hits feel heavy. Runs on unscaled time so slow-time doesn't stretch it.
    /// </summary>
    public class CameraShake : MonoBehaviour
    {
        [SerializeField] private float maxOffset = 0.6f;
        [SerializeField] private float maxAngle = 2.0f;
        [SerializeField] private float frequency = 28.0f;
        [SerializeField] private float decayPerSecond = 1.8f;

        private Vector3 restPosition;
        private Quaternion restRotation;
        private float trauma;
        private bool shaking;
        private float seed;

        public static CameraShake GetOrAdd(Camera targetCamera)
        {
            if (targetCamera == null)
            {
                return null;
            }

            CameraShake shake = targetCamera.GetComponent<CameraShake>();
            if (shake == null)
            {
                shake = targetCamera.gameObject.AddComponent<CameraShake>();
            }
            return shake;
        }

        private void Awake()
        {
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            seed = Random.value * 100.0f;
        }

        /// <summary>Adds trauma, but never pushes it above <paramref name="cap"/>.</summary>
        public void AddTrauma(float amount, float cap = 1.0f)
        {
            if (trauma >= cap)
            {
                return;
            }
            trauma = Mathf.Min(cap, trauma + amount);
        }

        private void LateUpdate()
        {
            if (trauma <= 0.0f)
            {
                if (shaking)
                {
                    transform.localPosition = restPosition;
                    transform.localRotation = restRotation;
                    shaking = false;
                }
                return;
            }

            shaking = true;
            float strength = trauma * trauma;
            float time = Time.unscaledTime * frequency;

            Vector3 offset = new Vector3(Noise(0.0f, time), Noise(10.0f, time), 0.0f) * (maxOffset * strength);
            Vector3 angles = new Vector3(Noise(20.0f, time), Noise(30.0f, time), Noise(40.0f, time)) * (maxAngle * strength);

            transform.localPosition = restPosition + restRotation * offset;
            transform.localRotation = restRotation * Quaternion.Euler(angles);

            trauma = Mathf.MoveTowards(trauma, 0.0f, decayPerSecond * Time.unscaledDeltaTime);
        }

        private float Noise(float channel, float time)
        {
            return Mathf.PerlinNoise(seed + channel, time) * 2.0f - 1.0f;
        }
    }
}
