using UnityEngine;

namespace Game4Upgrade
{
    /// <summary>
    /// Makes the game look like it is playing on a black plastic CRT TV.
    ///
    /// - Shrinks the camera to a 4:3 "glass" rectangle in the middle of the window (the mouse still works,
    ///   because the paddle aims with Camera.ScreenPointToRay, which respects the camera rectangle).
    /// - Runs a post-process on the camera (scanlines, curvature, glow, vignette, grain).
    /// - Draws the casing around the glass with IMGUI, from small textures generated in code, so no
    ///   art assets are needed: grained plastic, a lit bevel, speaker grills on both sides, and a bottom
    ///   panel with working SFX and MUSIC volume knobs (drag up/down or use the mouse wheel).
    ///   BreakoutGame calls DrawFrame() at the end of its OnGUI.
    ///
    /// Added to Camera.main at runtime, like CameraShake, so the scene file is untouched.
    /// </summary>
    public class CrtScreen : MonoBehaviour
    {
        public static CrtScreen Instance { get; private set; }

        [Header("Layout")]
        [SerializeField] private float aspect = 4.0f / 3.0f;
        // Casing thickness around the glass, as a fraction of the window height.
        [SerializeField] private float marginFraction = 0.055f;
        // Taller bottom strip holding the volume knobs, brand label and power LED.
        [SerializeField] private bool showControlPanel = true;
        [SerializeField] private float controlPanelFraction = 0.09f;
        [SerializeField] private string brandName = "BRIKTRON";

        [Header("Screen effect")]
        [SerializeField] private bool effectsEnabled = true;
        [SerializeField] private float curvature = 0.035f;
        [SerializeField] private float scanlineStrength = 0.28f;
        [SerializeField] private float aberration = 0.0015f;
        [SerializeField] private float glow = 0.35f;
        [SerializeField] private float vignette = 0.45f;
        [SerializeField] private float noise = 0.02f;
        [SerializeField] private float roll = 0.015f;

        private const string shaderName = "Hidden/Game4Upgrade/Crt";
        private const float cornerFraction = 0.055f;   // glass corner radius, as a fraction of the glass height
        private const float lipRatio = 0.45f;          // width of the bevel around the glass, relative to the corner radius
        private const int cornerTextureSize = 128;

        // How brightly each side of the bevel catches the light (light comes from above).
        private const float bevelPeak = 0.30f;
        private const float topLight = 0.5f;
        private const float sideLight = 0.8f;
        private const float bottomLight = 1.0f;

        private const float knobMinAngle = -135.0f;
        private const float knobMaxAngle = 135.0f;
        private const float osdSeconds = 1.6f;
        private const float powerOffSeconds = 0.6f;

        private static readonly Color casingColor = new Color(0.125f, 0.125f, 0.135f, 1.0f);
        private static readonly Color labelColor = new Color(0.55f, 0.55f, 0.6f, 1.0f);

        private Camera targetCamera;
        private Material material;
        private bool active = true;
        private Rect glassRect;
        private int layoutWidth;
        private int layoutHeight;

        // Knob dragging and the on-screen volume readout.
        private float dragStartY;
        private float dragStartValue;
        private string osdName = string.Empty;
        private float osdValue;
        private float osdUntil;

        // Power button: its IMGUI control id, and when the "TV switching off" animation started (-1 = not started).
        private int powerControlId;
        private float powerOffStart = -1.0f;
        private bool quitIssued;

        private Texture2D casingTexture;
        private Texture2D sheenTexture;
        private Texture2D shadeTexture;
        private Texture2D stripTop;
        private Texture2D stripBottom;
        private Texture2D stripSide;
        private Texture2D cornerTop;
        private Texture2D cornerBottom;
        private Texture2D glareTexture;
        private Texture2D ledTexture;
        private Texture2D knobTexture;
        private Texture2D powerBodyTexture;
        private Texture2D powerIconTexture;

        private struct BottomLayout
        {
            public float areaHeight;
            public float centreY;
            public float radius;
            public float labelSize;
            public float smallLabelSize;
            public float knobSize;
            public Vector2 sfxCentre;
            public Vector2 musicCentre;
            public Vector2 powerCentre;
            public float powerSize;
            public Vector2 ledCentre;
        }

        /// <summary>True while the CRT look (bezel + camera rectangle + effect) is on.</summary>
        public bool Active
        {
            get { return active; }
            set
            {
                if (active != value)
                {
                    active = value;
                    Layout();
                }
            }
        }

        public bool EffectsEnabled
        {
            get { return effectsEnabled; }
            set { effectsEnabled = value; }
        }

        public bool ShowControlPanel
        {
            get { return showControlPanel; }
            set
            {
                if (showControlPanel != value)
                {
                    showControlPanel = value;
                    Layout();
                }
            }
        }

        /// <summary>The visible picture area in IMGUI coordinates (y counts down from the top). The whole window when the CRT look is off.</summary>
        public Rect GlassRect
        {
            get { return active ? glassRect : new Rect(0.0f, 0.0f, Screen.width, Screen.height); }
        }

        /// <summary>True from the moment the power button is pressed until the game quits.</summary>
        public bool PoweringOff
        {
            get { return powerOffStart >= 0.0f; }
        }

        /// <summary>False while the mouse is over the casing (so clicks on the knobs don't launch the ball), and while powering off.</summary>
        public bool IsPointerInGlass()
        {
            if (!active)
            {
                return true;
            }

            if (PoweringOff)
            {
                return false;
            }

            Vector2 mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            return glassRect.Contains(mouse);
        }

        public static CrtScreen GetOrAdd(Camera camera)
        {
            if (camera == null)
            {
                return null;
            }

            CrtScreen screen = camera.GetComponent<CrtScreen>();
            if (screen == null)
            {
                screen = camera.gameObject.AddComponent<CrtScreen>();
            }
            return screen;
        }

        private void Awake()
        {
            Instance = this;
            targetCamera = GetComponent<Camera>();

            Shader shader = Shader.Find(shaderName);
            if (shader != null && shader.isSupported)
            {
                material = new Material(shader);
                material.hideFlags = HideFlags.HideAndDontSave;
            }
            else
            {
                Debug.LogWarning("CRT shader '" + shaderName + "' was not found or is not supported. Showing the bezel without the screen effect.");
            }

            Layout();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (targetCamera != null)
            {
                targetCamera.rect = new Rect(0.0f, 0.0f, 1.0f, 1.0f);
            }

            Destroy(material);
            Destroy(casingTexture);
            Destroy(sheenTexture);
            Destroy(shadeTexture);
            Destroy(stripTop);
            Destroy(stripBottom);
            Destroy(stripSide);
            Destroy(cornerTop);
            Destroy(cornerBottom);
            Destroy(glareTexture);
            Destroy(ledTexture);
            Destroy(knobTexture);
            Destroy(powerBodyTexture);
            Destroy(powerIconTexture);

            // The switch-off animation fades the sound out; put it back for the next time.
            if (PoweringOff)
            {
                AudioListener.volume = 1.0f;
            }
        }

        private void LateUpdate()
        {
            UpdatePowerOff();

            if (Screen.width != layoutWidth || Screen.height != layoutHeight)
            {
                Layout();
            }
        }

        private void Layout()
        {
            if (targetCamera == null)
            {
                return;
            }

            float width = Screen.width;
            float height = Screen.height;
            layoutWidth = Screen.width;
            layoutHeight = Screen.height;

            // Tiny or invalid windows (minimised, etc.): just fill the window.
            if (!active || width < 64.0f || height < 64.0f)
            {
                targetCamera.rect = new Rect(0.0f, 0.0f, 1.0f, 1.0f);
                return;
            }

            float margin = Mathf.Round(height * marginFraction);
            float panelExtra = showControlPanel ? Mathf.Round(height * controlPanelFraction) : 0.0f;
            float availableHeight = height - 2.0f * margin - panelExtra;
            float availableWidth = width - 2.0f * margin;

            // Largest 4:3 rectangle that fits; in a window narrower than 4:3 the width decides instead.
            float glassHeight = availableHeight;
            float glassWidth = glassHeight * aspect;
            if (glassWidth > availableWidth)
            {
                glassWidth = availableWidth;
                glassHeight = glassWidth / aspect;
            }

            glassWidth = Mathf.Round(glassWidth * 0.5f) * 2.0f;
            glassHeight = Mathf.Round(glassHeight * 0.5f) * 2.0f;
            float x = Mathf.Round((width - glassWidth) * 0.5f);
            float y = Mathf.Round(margin + (availableHeight - glassHeight) * 0.5f);

            glassRect = new Rect(x, y, glassWidth, glassHeight);
            targetCamera.rect = new Rect(x / width, (height - y - glassHeight) / height, glassWidth / width, glassHeight / height);
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (!active || !effectsEnabled || material == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            // Scanlines are a whole number of pixels tall, so they don't shimmer.
            float lineHeight = Mathf.Max(3.0f, Mathf.Round(source.height / 240.0f));

            material.SetFloat("_Curvature", curvature);
            material.SetFloat("_ScanlineStrength", scanlineStrength);
            material.SetFloat("_ScanlineCount", source.height / lineHeight);
            material.SetFloat("_Aberration", aberration);
            material.SetFloat("_Glow", glow);
            material.SetFloat("_Vignette", vignette);
            material.SetFloat("_Noise", noise);
            material.SetFloat("_Roll", roll);
            material.SetColor("_BackColor", new Color(0.01f, 0.01f, 0.012f, 1.0f));
            Graphics.Blit(source, destination, material);
        }

        // ------------------------------------------------------------------------------------------
        // Volume knobs
        // ------------------------------------------------------------------------------------------

        private static float GetVolume(int knob)
        {
            return knob == 0 ? AudioLevels.Sfx : AudioLevels.Music;
        }

        private void SetVolume(int knob, float value)
        {
            value = Mathf.Clamp01(value);
            if (knob == 0)
            {
                AudioLevels.Sfx = value;
            }
            else
            {
                AudioLevels.Music = value;
            }

            osdName = knob == 0 ? "SFX" : "MUSIC";
            osdValue = value;
            osdUntil = Time.unscaledTime + osdSeconds;
        }

        // Drag a knob up/down or use the mouse wheel over it. Runs for every IMGUI event, not just repaints.
        private void HandleKnob(int knob, Vector2 centre, float knobSize)
        {
            int id = GUIUtility.GetControlID(FocusType.Passive);
            Rect hit = new Rect(centre.x - knobSize * 0.75f, centre.y - knobSize * 0.75f, knobSize * 1.5f, knobSize * 1.5f);
            Event current = Event.current;

            switch (current.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (current.button == 0 && hit.Contains(current.mousePosition))
                    {
                        GUIUtility.hotControl = id;
                        dragStartY = current.mousePosition.y;
                        dragStartValue = GetVolume(knob);
                        SetVolume(knob, dragStartValue);
                        current.Use();
                    }
                    break;

                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        // About three knob-heights of dragging covers the whole range.
                        SetVolume(knob, dragStartValue + (dragStartY - current.mousePosition.y) / (knobSize * 3.0f));
                        current.Use();
                    }
                    break;

                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id)
                    {
                        GUIUtility.hotControl = 0;
                        PlayerPrefs.Save();
                        if (BreakoutGame.Instance != null)
                        {
                            BreakoutGame.Instance.PreviewVolume(knob == 1);
                        }
                        current.Use();
                    }
                    break;

                case EventType.ScrollWheel:
                    if (hit.Contains(current.mousePosition))
                    {
                        SetVolume(knob, GetVolume(knob) - current.delta.y * 0.03f);
                        current.Use();
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------------------------------
        // Drawing the casing (called from BreakoutGame.OnGUI, after the HUD)
        // ------------------------------------------------------------------------------------------

        public void DrawFrame()
        {
            if (!active)
            {
                return;
            }

            EnsureTextures();

            float width = Screen.width;
            float height = Screen.height;
            Rect glass = glassRect;

            BottomLayout bottom;
            bool hasBottom = TryGetBottomLayout(glass, out bottom);
            if (hasBottom && showControlPanel)
            {
                HandleKnob(0, bottom.sfxCentre, bottom.knobSize);
                HandleKnob(1, bottom.musicCentre, bottom.knobSize);
                HandlePowerButton(bottom);
            }

            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            DrawGlare(glass);
            DrawVolumeReadout(glass);
            DrawPowerOff(glass);

            DrawCasing(new Rect(0.0f, 0.0f, width, glass.yMin), width, height);
            DrawCasing(new Rect(0.0f, glass.yMax, width, height - glass.yMax), width, height);
            DrawCasing(new Rect(0.0f, glass.yMin, glass.xMin, glass.height), width, height);
            DrawCasing(new Rect(glass.xMax, glass.yMin, width - glass.xMax, glass.height), width, height);

            DrawSpeakerGrills(glass, width);
            DrawBevel(glass);

            if (hasBottom)
            {
                DrawBottomDetails(glass, bottom);
            }
        }

        private void DrawCasing(Rect area, float windowWidth, float windowHeight)
        {
            if (area.width <= 0.0f || area.height <= 0.0f)
            {
                return;
            }

            // Plastic grain, tiled one texel per pixel.
            GUI.DrawTextureWithTexCoords(area, casingTexture,
                new Rect(0.0f, 0.0f, area.width / casingTexture.width, area.height / casingTexture.height));

            // Window-wide lighting, continuous across the four pieces: a soft glossy highlight from the top left,
            // then shading that darkens towards the window corners.
            Rect windowUv = new Rect(area.x / windowWidth, 1.0f - area.yMax / windowHeight, area.width / windowWidth, area.height / windowHeight);
            GUI.DrawTextureWithTexCoords(area, sheenTexture, windowUv);
            GUI.DrawTextureWithTexCoords(area, shadeTexture, windowUv);
        }

        private void DrawGlare(Rect glass)
        {
            // A faint window reflection in the upper left of the glass.
            Rect glare = new Rect(glass.x + glass.width * 0.03f, glass.y + glass.height * 0.02f, glass.width * 0.55f, glass.height * 0.42f);
            GUI.DrawTexture(glare, glareTexture);
        }

        // Green on-screen readout (like an old TV's volume display) shown for a moment after a knob changes.
        private void DrawVolumeReadout(Rect glass)
        {
            float remaining = osdUntil - Time.unscaledTime;
            if (remaining <= 0.0f)
            {
                return;
            }

            float alpha = Mathf.Clamp01(remaining / 0.3f);
            int size = RetroUi.BaseSize(glass);
            float x = glass.x + size * 1.5f;
            float y = glass.y + size * 4.6f;
            Color green = new Color(RetroUi.Green.r, RetroUi.Green.g, RetroUi.Green.b, alpha);

            RetroUi.Text(new Rect(x, y, size * 8.0f, size * 1.6f), osdName, size, green, TextAnchor.MiddleLeft);

            float block = size * 0.9f;
            float gap = Mathf.Max(2.0f, Mathf.Round(size * 0.2f));
            int lit = Mathf.RoundToInt(osdValue * 10.0f);
            float barX = x + size * 6.5f;
            for (int i = 0; i < 10; i++)
            {
                Color color = i < lit ? green : new Color(0.1f, 0.35f, 0.15f, alpha * 0.6f);
                RetroUi.Fill(new Rect(barX + i * (block + gap), y + size * 0.3f, block, size * 1.0f), color);
            }
        }

        // Speaker grills in the wide side panels. Skipped when the window is too narrow to have any.
        private void DrawSpeakerGrills(Rect glass, float windowWidth)
        {
            float lip = Mathf.Round(Mathf.Round(glass.height * cornerFraction) * lipRatio);
            float leftSpace = glass.xMin - lip;
            float rightSpace = windowWidth - (glass.xMax + lip);
            float space = Mathf.Min(leftSpace, rightSpace);
            if (space < 120.0f)
            {
                return;
            }

            float grillWidth = Mathf.Round(Mathf.Min(space * 0.5f, glass.height * 0.2f));
            float grillHeight = Mathf.Round(glass.height * 0.55f);
            float top = Mathf.Round(glass.center.y - grillHeight * 0.5f);

            DrawGrill(new Rect(Mathf.Round(leftSpace * 0.5f - grillWidth * 0.5f), top, grillWidth, grillHeight));
            DrawGrill(new Rect(Mathf.Round(windowWidth - rightSpace * 0.5f - grillWidth * 0.5f), top, grillWidth, grillHeight));
        }

        // A recessed plate with horizontal slats: each slat is a dark slot with a light lower edge catching the light.
        private static void DrawGrill(Rect area)
        {
            float pitch = Mathf.Max(6.0f, Mathf.Round(area.height / 24.0f));
            float slotHeight = Mathf.Max(3.0f, Mathf.Round(pitch * 0.5f));
            float edge = Mathf.Max(1.0f, Mathf.Round(pitch * 0.12f));
            float pad = Mathf.Round(pitch * 1.1f);

            Rect plate = new Rect(area.x - pad, area.y - pad, area.width + 2.0f * pad, area.height + 2.0f * pad);
            RetroUi.Fill(plate, new Color(0.035f, 0.035f, 0.04f, 1.0f));
            RetroUi.Frame(plate, edge, new Color(0.22f, 0.22f, 0.25f, 1.0f));

            int count = Mathf.Max(1, Mathf.FloorToInt(area.height / pitch));
            float startY = area.y + (area.height - count * pitch) * 0.5f + (pitch - slotHeight) * 0.5f;
            Color slot = new Color(0.004f, 0.004f, 0.006f, 1.0f);
            Color highlight = new Color(0.27f, 0.27f, 0.3f, 1.0f);
            for (int i = 0; i < count; i++)
            {
                float y = Mathf.Round(startY + i * pitch);
                RetroUi.Fill(new Rect(area.x, y, area.width, slotHeight), slot);
                RetroUi.Fill(new Rect(area.x, y + slotHeight, area.width, edge), highlight);
            }
        }

        // The sloped lip around the glass: four straight strips plus four corner tiles that also hide the picture's square corners.
        private void DrawBevel(Rect glass)
        {
            float radius = Mathf.Round(glass.height * cornerFraction);
            float lip = Mathf.Round(radius * lipRatio);
            float tile = radius + lip;
            float straightWidth = glass.width - 2.0f * radius;
            float straightHeight = glass.height - 2.0f * radius;

            GUI.DrawTextureWithTexCoords(new Rect(glass.xMin + radius, glass.yMin - lip, straightWidth, lip), stripTop, new Rect(0.0f, 0.0f, 1.0f, 1.0f));
            GUI.DrawTextureWithTexCoords(new Rect(glass.xMin + radius, glass.yMax, straightWidth, lip), stripBottom, new Rect(0.0f, 1.0f, 1.0f, -1.0f));
            GUI.DrawTextureWithTexCoords(new Rect(glass.xMin - lip, glass.yMin + radius, lip, straightHeight), stripSide, new Rect(1.0f, 0.0f, -1.0f, 1.0f));
            GUI.DrawTextureWithTexCoords(new Rect(glass.xMax, glass.yMin + radius, lip, straightHeight), stripSide, new Rect(0.0f, 0.0f, 1.0f, 1.0f));

            GUI.DrawTextureWithTexCoords(new Rect(glass.xMin - lip, glass.yMin - lip, tile, tile), cornerTop, new Rect(0.0f, 0.0f, 1.0f, 1.0f));
            GUI.DrawTextureWithTexCoords(new Rect(glass.xMax - radius, glass.yMin - lip, tile, tile), cornerTop, new Rect(1.0f, 0.0f, -1.0f, 1.0f));
            GUI.DrawTextureWithTexCoords(new Rect(glass.xMin - lip, glass.yMax - radius, tile, tile), cornerBottom, new Rect(0.0f, 1.0f, 1.0f, -1.0f));
            GUI.DrawTextureWithTexCoords(new Rect(glass.xMax - radius, glass.yMax - radius, tile, tile), cornerBottom, new Rect(1.0f, 1.0f, -1.0f, -1.0f));
        }

        // Where everything under the glass goes. Also used for the knobs' mouse input.
        private bool TryGetBottomLayout(Rect glass, out BottomLayout layout)
        {
            layout = new BottomLayout();

            float radius = Mathf.Round(glass.height * cornerFraction);
            float lip = Mathf.Round(radius * lipRatio);
            float top = glass.yMax + lip;
            float areaHeight = Screen.height - top;
            if (areaHeight < 12.0f)
            {
                return false;
            }

            layout.areaHeight = areaHeight;
            layout.radius = radius;
            layout.centreY = top + areaHeight * 0.5f;
            layout.labelSize = Mathf.Max(8.0f, Mathf.Round(areaHeight * (showControlPanel ? 0.16f : 0.3f) / 8.0f) * 8.0f);
            layout.smallLabelSize = Mathf.Max(8.0f, Mathf.Round(areaHeight * 0.09f / 8.0f) * 8.0f);
            layout.knobSize = Mathf.Round(areaHeight * 0.5f);

            float knobY = top + areaHeight * 0.42f;
            layout.sfxCentre = new Vector2(glass.x + radius + layout.knobSize * 0.9f, knobY);
            layout.musicCentre = new Vector2(layout.sfxCentre.x + layout.knobSize * 2.1f, knobY);

            // Power button at the right end, with its LED just to the left. Without the control panel, only the LED.
            layout.powerSize = Mathf.Round(areaHeight * 0.34f);
            layout.powerCentre = new Vector2(glass.xMax - radius - layout.powerSize * 0.5f, knobY);
            layout.ledCentre = showControlPanel
                ? new Vector2(layout.powerCentre.x - layout.powerSize * 1.1f, knobY)
                : new Vector2(glass.xMax - radius, layout.centreY);
            return true;
        }

        // Brand label and power LED, plus the two volume knobs when the control panel is shown.
        private void DrawBottomDetails(Rect glass, BottomLayout layout)
        {
            RetroUi.Text(new Rect(glass.x, layout.centreY - layout.labelSize, glass.width, layout.labelSize * 2.0f), brandName,
                Mathf.RoundToInt(layout.labelSize), labelColor, TextAnchor.MiddleCenter, false);

            // Power LED with a soft glow.
            float ledSize = Mathf.Max(8.0f, Mathf.Round(layout.areaHeight * 0.22f));
            Vector2 ledCentre = layout.ledCentre;
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 2.0f);
            Color previousColor = GUI.color;
            GUI.color = new Color(1.0f, 0.25f, 0.12f, pulse);
            GUI.DrawTexture(new Rect(ledCentre.x - ledSize * 1.5f, ledCentre.y - ledSize * 1.5f, ledSize * 3.0f, ledSize * 3.0f), ledTexture);
            GUI.color = previousColor;

            if (!showControlPanel)
            {
                return;
            }

            DrawKnob(layout.sfxCentre, layout.knobSize, AudioLevels.Sfx, "SFX", Mathf.RoundToInt(layout.smallLabelSize));
            DrawKnob(layout.musicCentre, layout.knobSize, AudioLevels.Music, "MUSIC", Mathf.RoundToInt(layout.smallLabelSize));
            DrawPowerButton(layout);
        }

        // ------------------------------------------------------------------------------------------
        // Power button: switches the TV off (short animation, sound fades out) and then quits
        // ------------------------------------------------------------------------------------------

        private static Rect PowerHitRect(BottomLayout layout)
        {
            float size = layout.powerSize * 1.2f;
            return new Rect(layout.powerCentre.x - size * 0.5f, layout.powerCentre.y - size * 0.5f, size, size);
        }

        // Click to switch off. Pressing and then dragging away before letting go cancels, like any button.
        private void HandlePowerButton(BottomLayout layout)
        {
            powerControlId = GUIUtility.GetControlID(FocusType.Passive);
            if (PoweringOff)
            {
                return;
            }

            Rect hit = PowerHitRect(layout);
            Event current = Event.current;
            switch (current.GetTypeForControl(powerControlId))
            {
                case EventType.MouseDown:
                    if (current.button == 0 && hit.Contains(current.mousePosition))
                    {
                        GUIUtility.hotControl = powerControlId;
                        current.Use();
                    }
                    break;

                case EventType.MouseUp:
                    if (GUIUtility.hotControl == powerControlId)
                    {
                        GUIUtility.hotControl = 0;
                        if (hit.Contains(current.mousePosition))
                        {
                            powerOffStart = Time.unscaledTime;
                        }
                        current.Use();
                    }
                    break;
            }
        }

        private void DrawPowerButton(BottomLayout layout)
        {
            bool hover = !PoweringOff && PowerHitRect(layout).Contains(Event.current.mousePosition);
            bool pressed = hover && GUIUtility.hotControl == powerControlId;

            float size = layout.powerSize;
            float drop = pressed ? Mathf.Max(1.0f, Mathf.Round(size * 0.05f)) : 0.0f;
            Rect body = new Rect(layout.powerCentre.x - size * 0.5f, layout.powerCentre.y - size * 0.5f + drop, size, size);

            Color previousColor = GUI.color;
            GUI.color = pressed ? new Color(0.7f, 0.7f, 0.7f, 1.0f) : Color.white;
            GUI.DrawTexture(body, powerBodyTexture);

            // The symbol glows red-orange under the mouse.
            GUI.color = hover ? new Color(1.0f, 0.4f, 0.25f, 1.0f) : new Color(0.62f, 0.62f, 0.66f, 1.0f);
            GUI.DrawTexture(new Rect(body.x + size * 0.14f, body.y + size * 0.14f, size * 0.72f, size * 0.72f), powerIconTexture);
            GUI.color = previousColor;

            int labelSize = Mathf.RoundToInt(layout.smallLabelSize);
            RetroUi.Text(new Rect(layout.powerCentre.x - size, layout.powerCentre.y + size * 0.78f, size * 2.0f, labelSize * 1.6f), "POWER",
                labelSize, labelColor, TextAnchor.UpperCenter, false);
        }

        private void UpdatePowerOff()
        {
            if (!PoweringOff)
            {
                return;
            }

            float progress = Mathf.Clamp01((Time.unscaledTime - powerOffStart) / powerOffSeconds);
            AudioListener.volume = 1.0f - progress;

            if (progress >= 1.0f && !quitIssued)
            {
                quitIssued = true;
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        // Like an old TV switching off: the picture collapses to a bright line, the line shrinks to a dot, the dot fades.
        private void DrawPowerOff(Rect glass)
        {
            if (!PoweringOff)
            {
                return;
            }

            const float lineEnd = 0.5f;
            const float dotEnd = 0.85f;
            float t = Mathf.Clamp01((Time.unscaledTime - powerOffStart) / powerOffSeconds);

            float halfHeight = 2.0f;
            float halfWidth = glass.width * 0.5f;
            float whiteness = 1.0f;
            float alpha = 1.0f;

            if (t < lineEnd)
            {
                float p = t / lineEnd;
                halfHeight = Mathf.Lerp(glass.height * 0.5f, 2.0f, p * p);
                whiteness = Mathf.Clamp01((p - 0.5f) * 2.0f);
            }
            else if (t < dotEnd)
            {
                float p = (t - lineEnd) / (dotEnd - lineEnd);
                halfWidth = Mathf.Lerp(glass.width * 0.5f, 3.0f, p * p);
            }
            else
            {
                halfWidth = 3.0f;
                alpha = 1.0f - (t - dotEnd) / (1.0f - dotEnd);
            }

            float cx = glass.center.x;
            float cy = glass.center.y;
            float top = cy - halfHeight;
            float bottom = cy + halfHeight;
            float left = cx - halfWidth;
            float right = cx + halfWidth;
            Color black = new Color(0.004f, 0.004f, 0.006f, 1.0f);

            // Black everywhere except the shrinking band.
            RetroUi.Fill(new Rect(glass.x, glass.y, glass.width, top - glass.y), black);
            RetroUi.Fill(new Rect(glass.x, bottom, glass.width, glass.yMax - bottom), black);
            RetroUi.Fill(new Rect(glass.x, top, left - glass.x, bottom - top), black);
            RetroUi.Fill(new Rect(right, top, glass.xMax - right, bottom - top), black);

            Rect band = new Rect(left, top, right - left, bottom - top);
            if (t >= lineEnd)
            {
                RetroUi.Fill(band, black);
            }
            RetroUi.Fill(band, new Color(1.0f, 1.0f, 1.0f, whiteness * alpha));
        }

        // Knob body turned to the current value, with a ring of tick marks that light up to that value.
        private void DrawKnob(Vector2 centre, float size, float value, string label, int labelSize)
        {
            float tickRadius = size * 0.64f;
            float tick = Mathf.Max(2.0f, Mathf.Round(size * 0.05f));
            Color lit = new Color(1.0f, 0.82f, 0.25f, 1.0f);
            Color dim = new Color(0.3f, 0.3f, 0.33f, 1.0f);
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10.0f;
                float angle = Mathf.Lerp(knobMinAngle, knobMaxAngle, t) * Mathf.Deg2Rad;
                Vector2 point = centre + new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * tickRadius;
                RetroUi.Fill(new Rect(Mathf.Round(point.x - tick * 0.5f), Mathf.Round(point.y - tick * 0.5f), tick, tick),
                    t <= value + 0.001f ? lit : dim);
            }

            Matrix4x4 previousMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Lerp(knobMinAngle, knobMaxAngle, value), centre);
            GUI.DrawTexture(new Rect(centre.x - size * 0.5f, centre.y - size * 0.5f, size, size), knobTexture);
            GUI.matrix = previousMatrix;

            RetroUi.Text(new Rect(centre.x - size, centre.y + size * 0.78f, size * 2.0f, labelSize * 1.6f), label,
                labelSize, labelColor, TextAnchor.UpperCenter, false);
        }

        // ------------------------------------------------------------------------------------------
        // Textures, generated once on first draw
        // ------------------------------------------------------------------------------------------

        private void EnsureTextures()
        {
            if (casingTexture != null)
            {
                return;
            }

            casingTexture = CreateCasingTexture();
            sheenTexture = CreateSheenTexture();
            shadeTexture = CreateShadeTexture();
            stripTop = CreateStripTexture(true, topLight);
            stripBottom = CreateStripTexture(true, bottomLight);
            stripSide = CreateStripTexture(false, sideLight);
            cornerTop = CreateCornerTexture(topLight);
            cornerBottom = CreateCornerTexture(bottomLight);
            glareTexture = CreateGlareTexture();
            ledTexture = CreateLedTexture();
            knobTexture = CreateKnobTexture();
            powerBodyTexture = CreatePowerBodyTexture();
            powerIconTexture = CreatePowerIconTexture();
        }

        private static Texture2D NewTexture(int width, int height, TextureWrapMode wrap, FilterMode filter)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.wrapMode = wrap;
            texture.filterMode = filter;
            texture.hideFlags = HideFlags.HideAndDontSave;
            return texture;
        }

        private static Texture2D CreateCasingTexture()
        {
            const int size = 128;
            Texture2D texture = NewTexture(size, size, TextureWrapMode.Repeat, FilterMode.Point);
            System.Random random = new System.Random(7);
            Color[] pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                float grain = ((float)random.NextDouble() - 0.5f) * 0.03f;
                pixels[i] = new Color(casingColor.r + grain, casingColor.g + grain, casingColor.b + grain, 1.0f);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        // Soft white highlight from the upper left, so the plastic looks glossy instead of flat.
        private static Texture2D CreateSheenTexture()
        {
            const int size = 64;
            Texture2D texture = NewTexture(size, size, TextureWrapMode.Clamp, FilterMode.Bilinear);
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.28f;
                    float dy = ((y + 0.5f) / size - 0.9f) * 1.3f;
                    float falloff = Mathf.Clamp01(1.0f - Mathf.Sqrt(dx * dx + dy * dy) / 0.8f);
                    pixels[y * size + x] = new Color(1.0f, 1.0f, 1.0f, 0.1f * falloff * falloff);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        // Black overlay that is clear in the middle of the window and darker towards its corners.
        private static Texture2D CreateShadeTexture()
        {
            const int size = 64;
            Texture2D texture = NewTexture(size, size, TextureWrapMode.Clamp, FilterMode.Bilinear);
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2.0f - 1.0f;
                    float ny = (y + 0.5f) / size * 2.0f - 1.0f;
                    float distance = Mathf.Sqrt(nx * nx + ny * ny) / 1.41421356f;
                    pixels[y * size + x] = new Color(0.0f, 0.0f, 0.0f, 0.45f * Mathf.SmoothStep(0.0f, 1.0f, Mathf.Clamp01((distance - 0.35f) / 0.65f)));
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        // Brightness of the bevel from t = 0 (touching the glass) to t = 1 (where it meets the flat casing): a dark
        // inner lip, a slope that catches the light (more or less depending on the side), then back to the casing colour.
        private static float BevelLevel(float t, float light)
        {
            float peak = bevelPeak * light;
            if (t < 0.25f)
            {
                return Mathf.Lerp(0.003f, 0.02f, t / 0.25f);
            }
            if (t < 0.80f)
            {
                return Mathf.Lerp(0.02f, peak, Mathf.SmoothStep(0.0f, 1.0f, (t - 0.25f) / 0.55f));
            }
            return Mathf.Lerp(peak, casingColor.r, (t - 0.80f) / 0.20f);
        }

        private static Color BevelColor(float t, float light)
        {
            float level = BevelLevel(t, light);
            return new Color(level, level, level * 1.08f, 1.0f);
        }

        // Straight piece of the bevel. Horizontal: t runs up from the bottom row; vertical: t runs right from the left column.
        private static Texture2D CreateStripTexture(bool horizontal, float light)
        {
            const int length = 64;
            const int thickness = 4;
            Texture2D texture = horizontal
                ? NewTexture(thickness, length, TextureWrapMode.Clamp, FilterMode.Bilinear)
                : NewTexture(length, thickness, TextureWrapMode.Clamp, FilterMode.Bilinear);

            Color[] pixels = new Color[length * thickness];
            for (int i = 0; i < length; i++)
            {
                Color color = BevelColor((i + 0.5f) / length, light);
                for (int j = 0; j < thickness; j++)
                {
                    int index = horizontal ? i * thickness + j : j * length + i;
                    pixels[index] = color;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        // Top-left corner of the bevel; the arc is centred in the bottom-right of the tile. Inside the arc it is clear
        // (the glass), then comes the bevel, and beyond the bevel it is solid casing colour, which hides the square corner
        // of the camera picture. The light fades from the side value (left edge) to edgeLight (top edge) along the arc.
        private static Texture2D CreateCornerTexture(float edgeLight)
        {
            int size = cornerTextureSize;
            Texture2D texture = NewTexture(size, size, TextureWrapMode.Clamp, FilterMode.Bilinear);
            float innerRadius = size / (1.0f + lipRatio);
            float outerRadius = size;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = size - (x + 0.5f);
                    float dy = y + 0.5f;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float t = (distance - innerRadius) / (outerRadius - innerRadius);
                    float angle = Mathf.Atan2(dy, dx) / (Mathf.PI * 0.5f);
                    float light = Mathf.Lerp(sideLight, edgeLight, Mathf.Clamp01(angle));

                    Color color = t >= 1.0f ? casingColor : BevelColor(Mathf.Max(0.0f, t), light);
                    color.a = Mathf.Clamp01(distance - innerRadius + 0.5f);
                    pixels[y * size + x] = color;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private static Texture2D CreateGlareTexture()
        {
            const int width = 128;
            const int height = 64;
            Texture2D texture = NewTexture(width, height, TextureWrapMode.Clamp, FilterMode.Bilinear);
            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x + 0.5f) / width * 2.0f - 1.0f;
                    float ny = (y + 0.5f) / height * 2.0f - 1.0f;
                    float falloff = Mathf.Clamp01(1.0f - Mathf.Sqrt(nx * nx + ny * ny));
                    pixels[y * width + x] = new Color(1.0f, 1.0f, 1.0f, 0.11f * falloff * falloff);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        // White glow with a solid core; tinted with GUI.color when drawn.
        private static Texture2D CreateLedTexture()
        {
            const int size = 64;
            Texture2D texture = NewTexture(size, size, TextureWrapMode.Clamp, FilterMode.Bilinear);
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2.0f - 1.0f;
                    float ny = (y + 0.5f) / size * 2.0f - 1.0f;
                    float distance = Mathf.Sqrt(nx * nx + ny * ny);
                    float halo = Mathf.Pow(Mathf.Clamp01(1.0f - distance), 2.0f) * 0.45f;
                    float core = 1.0f - Mathf.Clamp01((distance - 0.17f) / 0.04f);
                    pixels[y * size + x] = new Color(1.0f, 1.0f, 1.0f, Mathf.Max(halo, core));
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        // Rounded square button body with a dark rim, lit from the upper left.
        private static Texture2D CreatePowerBodyTexture()
        {
            const int size = 64;
            const float half = 0.88f;
            const float cornerRadius = 0.3f;
            Texture2D texture = NewTexture(size, size, TextureWrapMode.Clamp, FilterMode.Bilinear);
            float texel = 2.0f / size;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2.0f - 1.0f;
                    float ny = (y + 0.5f) / size * 2.0f - 1.0f;

                    // Signed distance to the rounded square: negative inside, positive outside.
                    float qx = Mathf.Abs(nx) - (half - cornerRadius);
                    float qy = Mathf.Abs(ny) - (half - cornerRadius);
                    float outside = new Vector2(Mathf.Max(qx, 0.0f), Mathf.Max(qy, 0.0f)).magnitude;
                    float distance = outside + Mathf.Min(Mathf.Max(qx, qy), 0.0f) - cornerRadius;

                    float alpha = Mathf.Clamp01(0.5f - distance / texel);
                    float lit = 0.5f + 0.5f * (-nx * 0.5f + ny * 0.5f);
                    float level = distance > -0.1f ? 0.03f : Mathf.Lerp(0.14f, 0.30f, lit);
                    pixels[y * size + x] = new Color(level, level, level * 1.1f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        // The power symbol: a ring open at the top with a short bar through the gap. White; tinted when drawn.
        private static Texture2D CreatePowerIconTexture()
        {
            const int size = 64;
            const float ringRadius = 0.42f;
            const float halfThickness = 0.06f;
            const float gapAngle = 0.62f;
            Texture2D texture = NewTexture(size, size, TextureWrapMode.Clamp, FilterMode.Bilinear);
            float texel = 2.0f / size;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2.0f - 1.0f;
                    float ny = (y + 0.5f) / size * 2.0f - 1.0f;

                    float ringDistance = Mathf.Abs(new Vector2(nx, ny).magnitude - ringRadius) - halfThickness;
                    float fromTop = Mathf.Abs(Mathf.Atan2(nx, ny));
                    if (fromTop < gapAngle)
                    {
                        ringDistance = 1.0f;
                    }

                    float barY = Mathf.Clamp(ny, 0.06f, 0.52f);
                    float barDistance = new Vector2(nx, ny - barY).magnitude - halfThickness;

                    float alpha = Mathf.Clamp01(0.5f - Mathf.Min(ringDistance, barDistance) / texel);
                    pixels[y * size + x] = new Color(1.0f, 1.0f, 1.0f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        // Dome-shaped knob lit from the upper left, with a light notch pointing up.
        private static Texture2D CreateKnobTexture()
        {
            const int size = 64;
            Texture2D texture = NewTexture(size, size, TextureWrapMode.Clamp, FilterMode.Bilinear);
            Vector3 light = new Vector3(-0.5f, 0.6f, 0.62f).normalized;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2.0f - 1.0f;
                    float ny = (y + 0.5f) / size * 2.0f - 1.0f;
                    float distance = Mathf.Sqrt(nx * nx + ny * ny);

                    float alpha = 1.0f - Mathf.Clamp01((distance - 0.93f) / 0.05f);
                    float level;
                    if (distance > 0.84f)
                    {
                        level = 0.02f;
                    }
                    else
                    {
                        Vector3 normal = new Vector3(nx, ny, Mathf.Sqrt(Mathf.Max(0.0f, 1.0f - distance * distance)));
                        level = 0.10f + 0.38f * Mathf.Clamp01(Vector3.Dot(normal, light));
                    }

                    if (Mathf.Abs(nx) < 0.07f && ny > 0.25f && ny < 0.78f)
                    {
                        level = 0.85f;
                    }

                    pixels[y * size + x] = new Color(level, level, level * 1.1f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
