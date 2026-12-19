using System.Collections;
using UnityEngine;

namespace Game4Upgrade
{
    /// <summary>
    /// Flashes every mesh renderer on this object white. The brick materials use legacy shaders without
    /// emission, so the flash pushes _Color to an over-bright white through a MaterialPropertyBlock
    /// (no material copies, nothing to clean up).
    /// </summary>
    public class WhiteFlash : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [SerializeField] private float flashBrightness = 2.0f;

        private MeshRenderer[] renderers;
        private Color[] baseColors;
        private bool[] hasColor;
        private MaterialPropertyBlock block;
        private Coroutine routine;
        private Color activeFlashColor;

        public static WhiteFlash GetOrAdd(GameObject target)
        {
            WhiteFlash flash = target.GetComponent<WhiteFlash>();
            if (flash == null)
            {
                flash = target.AddComponent<WhiteFlash>();
            }
            return flash;
        }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            activeFlashColor = DefaultFlashColor();
            renderers = GetComponentsInChildren<MeshRenderer>();
            baseColors = new Color[renderers.Length];
            hasColor = new bool[renderers.Length];

            for (int i = 0; i < renderers.Length; i++)
            {
                Material material = renderers[i].sharedMaterial;
                hasColor[i] = material != null && material.HasProperty(ColorId);
                if (hasColor[i])
                {
                    baseColors[i] = material.GetColor(ColorId);
                }
            }
        }

        /// <summary>
        /// Starts a flash that begins at the given strength (0-1) and fades out. White by default; pass an
        /// over-bright tint (components above 1 saturate, e.g. new Color(0.4f, 2f, 0.6f)) for a coloured flash.
        /// </summary>
        public void Flash(float duration, float strength = 1.0f, Color? tint = null)
        {
            activeFlashColor = tint.HasValue ? tint.Value : DefaultFlashColor();
            if (routine != null)
            {
                StopCoroutine(routine);
            }
            routine = StartCoroutine(FlashRoutine(Mathf.Max(duration, 0.01f), Mathf.Clamp01(strength)));
        }

        /// <summary>Sets the flash amount directly: 0 = normal colour, 1 = full white.</summary>
        public void SetAmount(float amount)
        {
            amount = Mathf.Clamp01(amount);
            Color flashColor = activeFlashColor;

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null || !hasColor[i])
                {
                    continue;
                }

                if (amount <= 0.0f)
                {
                    renderers[i].SetPropertyBlock(null);
                    continue;
                }

                renderers[i].GetPropertyBlock(block);
                block.SetColor(ColorId, Color.Lerp(baseColors[i], flashColor, amount));
                renderers[i].SetPropertyBlock(block);
            }
        }

        private Color DefaultFlashColor()
        {
            Color color = Color.white * flashBrightness;
            color.a = 1.0f;
            return color;
        }

        public void Clear()
        {
            if (routine != null)
            {
                StopCoroutine(routine);
                routine = null;
            }
            SetAmount(0.0f);
        }

        private IEnumerator FlashRoutine(float duration, float strength)
        {
            float elapsed = 0.0f;
            while (elapsed < duration)
            {
                SetAmount(strength * (1.0f - elapsed / duration));
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }

            SetAmount(0.0f);
            routine = null;
        }
    }
}
