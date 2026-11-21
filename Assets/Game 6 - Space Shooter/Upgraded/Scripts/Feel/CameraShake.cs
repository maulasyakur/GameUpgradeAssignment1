using UnityEngine;

namespace SpaceShooter
{
    /// <summary>Trauma-based screen shake: shake = trauma², decays over time. Pauses with the game.</summary>
    public class CameraShake : MonoBehaviour
    {
        private const float MaxOffset = 0.45f;
        private const float MaxRoll = 2.5f;
        private const float Decay = 1.8f;

        public static CameraShake Instance { get; private set; }

        private Vector3 origin;
        private float trauma;

        private void Awake()
        {
            Instance = this;
            origin = transform.localPosition;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Add(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        private void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return;
            trauma = Mathf.Max(0f, trauma - Decay * Time.deltaTime);
            float shake = trauma * trauma;
            float t = Time.time * 30f;
            transform.localPosition = origin + new Vector3(
                (Mathf.PerlinNoise(t, 0f) * 2f - 1f) * MaxOffset * shake,
                (Mathf.PerlinNoise(0f, t) * 2f - 1f) * MaxOffset * shake, 0f);
            transform.localRotation = Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(t, t) * 2f - 1f) * MaxRoll * shake);
        }
    }
}
