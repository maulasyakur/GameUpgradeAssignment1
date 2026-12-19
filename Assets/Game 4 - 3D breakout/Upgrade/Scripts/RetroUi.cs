using System.Text.RegularExpressions;
using UnityEngine;

namespace Game4Upgrade
{
    /// <summary>
    /// Small IMGUI helpers for the retro look: pixel font text with a drop shadow and arcade-style buttons.
    /// The font is Press Start 2P, loaded from Resources/Game4UpgradeFonts/PressStart2P-Regular.ttf.
    /// Until that file is added the default GUI font is used, so nothing breaks.
    /// </summary>
    public static class RetroUi
    {
        private const string fontPath = "Game4UpgradeFonts/PressStart2P-Regular";
        private const float fontRetrySeconds = 2.0f;

        public static readonly Color White = new Color(0.95f, 0.95f, 0.95f, 1.0f);
        public static readonly Color Yellow = new Color(1.0f, 0.88f, 0.25f, 1.0f);
        public static readonly Color Red = new Color(1.0f, 0.3f, 0.3f, 1.0f);
        public static readonly Color Green = new Color(0.35f, 1.0f, 0.45f, 1.0f);
        public static readonly Color Grey = new Color(0.6f, 0.6f, 0.65f, 1.0f);

        private static readonly Regex richTextTags = new Regex("<.*?>");

        private static Font font;
        private static float nextFontCheck;
        private static GUIStyle labelStyle;

        /// <summary>The pixel font, or null if it hasn't been added to the project yet.</summary>
        public static Font PixelFont
        {
            get
            {
                if (font == null && Time.realtimeSinceStartup >= nextFontCheck)
                {
                    font = Resources.Load<Font>(fontPath);
                    nextFontCheck = Time.realtimeSinceStartup + fontRetrySeconds;
                }
                return font;
            }
        }

        /// <summary>
        /// Body text size for an area, a multiple of 8 so the pixel font stays sharp
        /// (16 on a ~950 px tall screen, 8 on a very small one).
        /// </summary>
        public static int BaseSize(Rect area)
        {
            return Mathf.Max(8, Mathf.RoundToInt(area.height * 0.02f / 8.0f) * 8);
        }

        public static void Fill(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        public static void Frame(Rect rect, float thickness, Color color)
        {
            Fill(new Rect(rect.x, rect.y, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.y + thickness, thickness, rect.height - 2.0f * thickness), color);
            Fill(new Rect(rect.xMax - thickness, rect.y + thickness, thickness, rect.height - 2.0f * thickness), color);
        }

        public static Vector2 Measure(string text, int size)
        {
            GUIStyle style = LabelStyle(size, TextAnchor.UpperLeft, Color.white);
            return style.CalcSize(new GUIContent(text));
        }

        /// <summary>Draws text, with a one-pixel-grid drop shadow unless <paramref name="shadow"/> is false. Rich text colour tags work.</summary>
        public static void Text(Rect rect, string text, int size, Color color, TextAnchor anchor, bool shadow = true)
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            if (shadow)
            {
                float offset = Mathf.Max(1.0f, Mathf.Round(size / 8.0f));
                GUIStyle shadowStyle = LabelStyle(size, anchor, new Color(0.0f, 0.0f, 0.0f, 0.85f * color.a));
                GUI.Label(new Rect(rect.x + offset, rect.y + offset, rect.width, rect.height), richTextTags.Replace(text, string.Empty), shadowStyle);
            }

            GUI.Label(rect, text, LabelStyle(size, anchor, color));
        }

        /// <summary>Arcade-style button: black with a white frame that turns yellow under the mouse. Returns true when clicked.</summary>
        public static bool Button(Rect rect, string text, int size, bool enabled = true)
        {
            bool hover = enabled && rect.Contains(Event.current.mousePosition);

            if (Event.current.type == EventType.Repaint)
            {
                float border = Mathf.Max(2.0f, Mathf.Round(size / 8.0f));
                Color accent = !enabled ? new Color(0.35f, 0.35f, 0.4f, 1.0f) : (hover ? Yellow : White);
                Fill(rect, new Color(0.0f, 0.0f, 0.0f, 0.85f));
                Frame(rect, border, accent);
                Text(rect, text, size, enabled ? accent : new Color(0.45f, 0.45f, 0.5f, 1.0f), TextAnchor.MiddleCenter);
            }

            return GUI.Button(rect, GUIContent.none, GUIStyle.none) && enabled;
        }

        private static GUIStyle LabelStyle(int size, TextAnchor anchor, Color color)
        {
            if (labelStyle == null)
            {
                labelStyle = new GUIStyle();
                labelStyle.richText = true;
                labelStyle.wordWrap = false;
                labelStyle.clipping = TextClipping.Overflow;
            }

            labelStyle.font = PixelFont;
            labelStyle.fontSize = size;
            labelStyle.alignment = anchor;
            labelStyle.normal.textColor = color;
            return labelStyle;
        }
    }
}
