using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpaceShooter
{
    public enum ButtonStyle { Blue, Green, Red, Yellow }

    /// <summary>Builds uGUI elements in code, styled with the Kenney font, buttons and a generated panel sprite.</summary>
    public class UIFactory
    {
        public static readonly Color PanelColor = new Color(0.05f, 0.07f, 0.16f, 0.88f);
        public static readonly Color TextColor = new Color(0.92f, 0.95f, 1f);
        public static readonly Color DimText = new Color(0.65f, 0.72f, 0.85f);
        public static readonly Color Gold = new Color(1f, 0.82f, 0.3f);

        private readonly GameConfig config;

        public UIFactory(GameConfig config) { this.config = config; }

        public Font Font => config.font != null ? config.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        public Font ThinFont => config.fontThin != null ? config.fontThin : Font;

        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
        }

        public Canvas CreateCanvas(string name, int sortOrder)
        {
            EnsureEventSystem();
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Anchors a rect to a point of its parent with a size and offset.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 size, Vector2 offset, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.sizeDelta = size;
            rt.anchoredPosition = offset;
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public Image Panel(Transform parent, string name, Color? color = null)
        {
            RectTransform rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = config.panel;
            img.type = Image.Type.Sliced;
            img.color = color ?? PanelColor;
            return img;
        }

        /// <summary>
        /// A panel whose contents scroll vertically (mouse wheel, drag or scrollbar).
        /// Add children to the returned content; they stack top to bottom and the content grows to fit them.
        /// </summary>
        public RectTransform ScrollList(Transform parent, string name, float spacing, int padding, out ScrollRect scroll)
        {
            const float scrollbarWidth = 10f;

            Image panel = Panel(parent, name);
            scroll = panel.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            // Viewport clips the rows; a clear image lets it catch wheel and drag input.
            RectTransform viewport = Stretch(CreateRect("Viewport", panel.transform), 4f);
            viewport.offsetMax = new Vector2(-(scrollbarWidth + 10f), -4f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;

            RectTransform content = CreateRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            VerticalLayout(content.gameObject, spacing, padding);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            RectTransform bar = CreateRect("Scrollbar", panel.transform);
            bar.anchorMin = new Vector2(1f, 0f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(1f, 0.5f);
            bar.sizeDelta = new Vector2(scrollbarWidth, -20f);
            bar.anchoredPosition = new Vector2(-6f, 0f);
            Image track = bar.gameObject.AddComponent<Image>();
            track.sprite = SpriteUtil.White;
            track.color = new Color(0f, 0f, 0f, 0.35f);
            RectTransform handle = Stretch(CreateRect("Handle", Stretch(CreateRect("SlidingArea", bar))));
            Image handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.sprite = SpriteUtil.White;
            handleImage.color = new Color(0.5f, 0.75f, 1f, 0.8f);
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;

            scroll.viewport = viewport;
            scroll.content = content;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return content;
        }

        public Image Overlay(Transform parent, float alpha = 0.6f)
        {
            RectTransform rt = Stretch(CreateRect("Overlay", parent));
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0.02f, alpha);
            return img;
        }

        public Image Icon(Transform parent, Sprite sprite, Vector2 size)
        {
            RectTransform rt = CreateRect("Icon", parent);
            rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.enabled = sprite != null;
            return img;
        }

        public Text Label(Transform parent, string content, int size, TextAnchor align = TextAnchor.MiddleLeft,
            Color? color = null, bool thin = false)
        {
            RectTransform rt = CreateRect("Text", parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = thin ? ThinFont : Font;
            t.fontSize = size;
            t.alignment = align;
            t.color = color ?? TextColor;
            t.text = content;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = rt.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        public Button MakeButton(Transform parent, string label, ButtonStyle style, Action onClick, int fontSize = 20)
        {
            RectTransform rt = CreateRect("Button_" + label, parent);
            rt.sizeDelta = new Vector2(220, 46);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = SpriteFor(style);
            img.type = Image.Type.Sliced;
            var button = rt.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.8f);
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(() => onClick());

            Text text = Label(rt, label, fontSize, TextAnchor.MiddleCenter, new Color(0.1f, 0.1f, 0.15f));
            text.GetComponent<Shadow>().effectColor = new Color(1f, 1f, 1f, 0.25f);
            Stretch(text.rectTransform, 4f);
            return button;
        }

        public static void SetButtonLabel(Button b, string label) => b.GetComponentInChildren<Text>().text = label;

        public void SetButtonStyle(Button b, ButtonStyle style) => b.GetComponent<Image>().sprite = SpriteFor(style);

        private Sprite SpriteFor(ButtonStyle style)
        {
            switch (style)
            {
                case ButtonStyle.Green: return config.buttonGreen;
                case ButtonStyle.Red: return config.buttonRed;
                case ButtonStyle.Yellow: return config.buttonYellow;
                default: return config.buttonBlue;
            }
        }

        /// <summary>A horizontal fill bar. Returns the fill image (set fillAmount 0..1).</summary>
        public Image Bar(Transform parent, Vector2 size, Color fill)
        {
            RectTransform bg = CreateRect("Bar", parent);
            bg.sizeDelta = size;
            var bgImg = bg.gameObject.AddComponent<Image>();
            bgImg.sprite = config.panel;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0f, 0f, 0f, 0.6f);

            RectTransform fr = Stretch(CreateRect("Fill", bg), 3f);
            var img = fr.gameObject.AddComponent<Image>();
            img.color = fill;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillAmount = 0f;
            img.sprite = SpriteUtil.White;
            return img;
        }

        public static VerticalLayoutGroup VerticalLayout(GameObject go, float spacing, int padding, TextAnchor align = TextAnchor.UpperCenter)
        {
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.childAlignment = align;
            v.childControlWidth = true;
            v.childControlHeight = false;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup HorizontalLayout(GameObject go, float spacing, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = align;
            h.childControlWidth = false;
            h.childControlHeight = false;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            return h;
        }

        public static string FormatTime(float seconds)
        {
            int s = Mathf.FloorToInt(seconds);
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
