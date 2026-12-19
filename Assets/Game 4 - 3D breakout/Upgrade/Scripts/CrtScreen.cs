using UnityEngine;

namespace Game4Upgrade
{
    /// <summary>
    /// Makes the game look like it is playing on an old CRT TV.
    ///
    /// - The TV is a photo (Resources/Game4UpgradeCrt/crt_tv_texture.png) drawn over the whole window, scaled to fit.
    ///   The screen in the photo is transparent (SourceArt/CutScreen.ps1 cuts it out), and the game camera is shrunk to
    ///   the rectangle of that opening, so the game shows through it. The mouse still works, because the paddle aims
    ///   with Camera.ScreenPointToRay, which respects the camera rectangle.
    /// - A post-process on the camera adds scanlines, curvature, glow, vignette and grain.
    /// - The first two knobs on the photo's bottom panel are working SFX and MUSIC volume controls (drag up/down or use
    ///   the mouse wheel), and the power button switches the TV off, which quits the game.
    ///   BreakoutGame calls DrawFrame() at the end of its OnGUI.
    ///
    /// Added to Camera.main at runtime, like CameraShake, so the scene file is untouched.
    /// </summary>
    public class CrtScreen : MonoBehaviour
    {
        public static CrtScreen Instance { get; private set; }

        [Header("TV")]
        // Working knobs and power button on the bottom panel. Off leaves just the photo (and the power LED).
        [SerializeField] private bool showControlPanel = true;
        [SerializeField] private string brandName = "BRIKTRON";
        // Keeps the HUD away from the glass border, which is rounded and bulges. As a fraction of the glass height.
        [SerializeField] private float safeInsetFraction = 0.03f;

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
        private const string photoResource = "Game4UpgradeCrt/crt_tv_texture";

        // Everything below is measured on the TV photo, in photo pixels (y counts down from the top).
        private const float photoWidth = 2688.0f;
        private const float photoHeight = 1512.0f;
        // The transparent opening the picture shows through (printed by SourceArt/CutScreen.ps1).
        private static readonly Rect photoGlass = new Rect(563.0f, 135.0f, 1561.0f, 1179.0f);
        // Bottom panel: the red power LED, the power rocker (its whole housing, its face and the engraved symbol),
        // the SFX and MUSIC knobs (the third knob to their right is only decoration) and the blank plate for the brand name.
        private static readonly Vector2 photoLed = new Vector2(835.8f, 1444.0f);
        private static readonly Rect photoPowerButton = new Rect(720.0f, 1423.0f, 89.0f, 45.0f);
        private static readonly Rect photoPowerFace = new Rect(724.0f, 1427.0f, 84.0f, 36.0f);
        private static readonly Vector2 photoPowerSymbol = new Vector2(764.7f, 1446.3f);
        private static readonly Vector2[] photoKnobs = { new Vector2(938.5f, 1444.0f), new Vector2(1049.25f, 1444.0f) };
        private const float photoKnobRadius = 30.5f;
        private static readonly Rect photoLabelPlate = new Rect(1262.0f, 1426.0f, 163.0f, 39.0f);
        // Free space under the knobs (below their tick marks, above the edge of the panel), where their labels go.
        private const float photoKnobLabelTop = 1480.0f;
        private const float photoKnobLabelHeight = 18.0f;

        // The photo's tick marks run from the lower left round the top to the lower right.
        private const float knobMinAngle = -142.5f;
        private const float knobMaxAngle = 142.5f;
        private const float osdSeconds = 1.6f;
        private const float powerOffSeconds = 0.6f;

        private static readonly Color labelColor = new Color(0.55f, 0.55f, 0.6f, 1.0f);
        private static readonly Color barColor = new Color(0.01f, 0.01f, 0.012f, 1.0f);

        private Camera targetCamera;
        private Material material;
        private Texture2D photoTexture;
        private bool photoWarned;
        private bool active = true;
        private Rect glassRect;
        private Rect photoRect;
        private float photoScale = 1.0f;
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

        private Texture2D glareTexture;
        private Texture2D ledTexture;
        private Texture2D knobTexture;
        private Texture2D powerIconTexture;
        private Texture2D roundedTexture;

        /// <summary>True while the CRT look (TV photo + camera rectangle + effect) is on.</summary>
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

        /// <summary>Whether the knobs and the power button on the bottom panel work.</summary>
        public bool ShowControlPanel
        {
            get { return showControlPanel; }
            set { showControlPanel = value; }
        }

        /// <summary>The visible picture area in IMGUI coordinates (y counts down from the top). The whole window when the CRT look is off.</summary>
        public Rect GlassRect
        {
            get { return active ? glassRect : new Rect(0.0f, 0.0f, Screen.width, Screen.height); }
        }

        /// <summary>The glass rectangle pulled in from its rounded border, for text and menus that must not be cut off.</summary>
        public Rect SafeRect
        {
            get
            {
                if (!active)
                {
                    return new Rect(0.0f, 0.0f, Screen.width, Screen.height);
                }

                float inset = Mathf.Round(glassRect.height * safeInsetFraction);
                return new Rect(glassRect.x + inset, glassRect.y + inset, glassRect.width - 2.0f * inset, glassRect.height - 2.0f * inset);
            }
        }

        /// <summary>True from the moment the power button is pressed until the game quits.</summary>
        public bool PoweringOff
        {
            get { return powerOffStart >= 0.0f; }
        }

        /// <summary>False while the mouse is over the TV's casing (so clicks on the knobs don't launch the ball), and while powering off.</summary>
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
                Debug.LogWarning("CRT shader '" + shaderName + "' was not found or is not supported. Showing the TV without the screen effect.");
            }

            photoTexture = Resources.Load<Texture2D>(photoResource);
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
            Destroy(glareTexture);
            Destroy(ledTexture);
            Destroy(knobTexture);
            Destroy(powerIconTexture);
            Destroy(roundedTexture);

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

        // Fits the whole photo into the window (black bars if the window isn't 16:9) and puts the camera in its opening.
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

            float scale = Mathf.Min(width / photoWidth, height / photoHeight);
            float drawnWidth = Mathf.Round(photoWidth * scale);
            float drawnHeight = Mathf.Round(photoHeight * scale);
            photoRect = new Rect(Mathf.Round((width - drawnWidth) * 0.5f), Mathf.Round((height - drawnHeight) * 0.5f), drawnWidth, drawnHeight);
            photoScale = drawnWidth / photoWidth;

            // Whole pixels, so the picture meets the edge of the opening cleanly.
            Rect glass = PhotoToWindow(photoGlass);
            float left = Mathf.Round(glass.xMin);
            float top = Mathf.Round(glass.yMin);
            float right = Mathf.Round(glass.xMax);
            float bottom = Mathf.Round(glass.yMax);

            glassRect = Rect.MinMaxRect(left, top, right, bottom);
            targetCamera.rect = new Rect(left / width, (height - bottom) / height, (right - left) / width, (bottom - top) / height);
        }

        private Vector2 PhotoToWindow(Vector2 point)
        {
            return new Vector2(photoRect.x + point.x * photoScale, photoRect.y + point.y * photoScale);
        }

        private Rect PhotoToWindow(Rect rect)
        {
            return new Rect(photoRect.x + rect.x * photoScale, photoRect.y + rect.y * photoScale, rect.width * photoScale, rect.height * photoScale);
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
                        // About four knob-heights of dragging covers the whole range.
                        SetVolume(knob, dragStartValue + (dragStartY - current.mousePosition.y) / (knobSize * 4.0f));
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
        // Drawing the TV (called from BreakoutGame.OnGUI, after the HUD)
        // ------------------------------------------------------------------------------------------

        public void DrawFrame()
        {
            if (!active)
            {
                return;
            }

            EnsureTextures();

            if (showControlPanel)
            {
                float knobSize = photoKnobRadius * 2.0f * photoScale;
                HandleKnob(0, PhotoToWindow(photoKnobs[0]), knobSize);
                HandleKnob(1, PhotoToWindow(photoKnobs[1]), knobSize);
                HandlePowerButton();
            }

            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            // These go on the glass, under the photo, which trims them to the screen's rounded shape.
            DrawGlare(glassRect);
            DrawVolumeReadout(SafeRect);
            DrawPowerOff(glassRect);

            DrawPhoto();
            DrawPanelDetails();
        }

        private void DrawPhoto()
        {
            float width = Screen.width;
            float height = Screen.height;

            // Black bars when the window isn't 16:9.
            RetroUi.Fill(new Rect(0.0f, 0.0f, width, photoRect.yMin), barColor);
            RetroUi.Fill(new Rect(0.0f, photoRect.yMax, width, height - photoRect.yMax), barColor);
            RetroUi.Fill(new Rect(0.0f, photoRect.yMin, photoRect.xMin, photoRect.height), barColor);
            RetroUi.Fill(new Rect(photoRect.xMax, photoRect.yMin, width - photoRect.xMax, photoRect.height), barColor);

            if (photoTexture != null)
            {
                GUI.DrawTexture(photoRect, photoTexture, ScaleMode.StretchToFill, true);
                return;
            }

            // The photo is missing: plain black around the picture instead.
            if (!photoWarned)
            {
                photoWarned = true;
                Debug.LogWarning("TV photo '" + photoResource + "' was not found in a Resources folder. Showing a plain black frame.");
            }
            RetroUi.Fill(new Rect(photoRect.xMin, photoRect.yMin, photoRect.width, glassRect.yMin - photoRect.yMin), barColor);
            RetroUi.Fill(new Rect(photoRect.xMin, glassRect.yMax, photoRect.width, photoRect.yMax - glassRect.yMax), barColor);
            RetroUi.Fill(new Rect(photoRect.xMin, glassRect.yMin, glassRect.xMin - photoRect.xMin, glassRect.height), barColor);
            RetroUi.Fill(new Rect(glassRect.xMax, glassRect.yMin, photoRect.xMax - glassRect.xMax, glassRect.height), barColor);
        }

        private void DrawGlare(Rect glass)
        {
            // A faint window reflection in the upper left of the glass.
            Rect glare = new Rect(glass.x + glass.width * 0.03f, glass.y + glass.height * 0.02f, glass.width * 0.55f, glass.height * 0.42f);
            GUI.DrawTexture(glare, glareTexture);
        }

        // Green on-screen readout (like an old TV's volume display) shown for a moment after a knob changes.
        private void DrawVolumeReadout(Rect area)
        {
            float remaining = osdUntil - Time.unscaledTime;
            if (remaining <= 0.0f)
            {
                return;
            }

            float alpha = Mathf.Clamp01(remaining / 0.3f);
            int size = RetroUi.BaseSize(area);
            float x = area.x + size * 1.5f;
            float y = area.y + size * 4.6f;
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

        // Brand name, power LED, and (when the control panel is on) the knobs and power button, all on top of the photo.
        private void DrawPanelDetails()
        {
            // Brand name on the blank plate: the largest pixel-font size that fits it.
            Rect plate = PhotoToWindow(photoLabelPlate);
            float fit = Mathf.Min(plate.width * 0.8f / Mathf.Max(1, brandName.Length), plate.height * 0.6f);
            RetroUi.Text(plate, brandName, Mathf.Max(8, Mathf.FloorToInt(fit / 8.0f) * 8), labelColor, TextAnchor.MiddleCenter, false);

            // Power LED: a bright core and soft glow over the photo's dull red one.
            Vector2 led = PhotoToWindow(photoLed);
            float glowSize = 44.0f * photoScale;
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 2.0f);
            Color previousColor = GUI.color;
            GUI.color = new Color(1.0f, 0.25f, 0.12f, pulse);
            GUI.DrawTexture(new Rect(led.x - glowSize * 0.5f, led.y - glowSize * 0.5f, glowSize, glowSize), ledTexture);
            GUI.color = previousColor;

            if (!showControlPanel)
            {
                return;
            }

            DrawKnob(PhotoToWindow(photoKnobs[0]), AudioLevels.Sfx, "SFX");
            DrawKnob(PhotoToWindow(photoKnobs[1]), AudioLevels.Music, "MUSIC");
            DrawPowerButton();
        }

        // A knob turned to the current value, covering the photo's own knob, with its label below.
        private void DrawKnob(Vector2 centre, float value, string label)
        {
            float size = photoKnobRadius * 2.0f * photoScale;

            Matrix4x4 previousMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Lerp(knobMinAngle, knobMaxAngle, value), centre);
            GUI.DrawTexture(new Rect(centre.x - size * 0.5f, centre.y - size * 0.5f, size, size), knobTexture);
            GUI.matrix = previousMatrix;

            float labelTop = photoRect.y + photoKnobLabelTop * photoScale;
            int labelSize = Mathf.Max(8, Mathf.FloorToInt(photoKnobLabelHeight * photoScale / 8.0f) * 8);
            RetroUi.Text(new Rect(centre.x - size, labelTop, size * 2.0f, labelSize), label, labelSize, labelColor, TextAnchor.UpperCenter, false);
        }

        // ------------------------------------------------------------------------------------------
        // Power button: switches the TV off (short animation, sound fades out) and then quits
        // ------------------------------------------------------------------------------------------

        private Rect PowerHitRect()
        {
            Rect rect = PhotoToWindow(photoPowerButton);
            float grow = 3.0f * photoScale;
            return new Rect(rect.x - grow, rect.y - grow, rect.width + 2.0f * grow, rect.height + 2.0f * grow);
        }

        // Click to switch off. Pressing and then dragging away before letting go cancels, like any button.
        private void HandlePowerButton()
        {
            powerControlId = GUIUtility.GetControlID(FocusType.Passive);
            if (PoweringOff)
            {
                return;
            }

            Rect hit = PowerHitRect();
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

        // The photo already has the button; this adds the feedback: a warm tint and a glowing symbol under the mouse,
        // a dark tint while pressed, and the symbol stays lit while the TV switches off.
        private void DrawPowerButton()
        {
            bool hover = !PoweringOff && PowerHitRect().Contains(Event.current.mousePosition);
            bool pressed = hover && GUIUtility.hotControl == powerControlId;
            if (!hover && !PoweringOff)
            {
                return;
            }

            Color previousColor = GUI.color;
            Rect face = PhotoToWindow(photoPowerFace);
            if (pressed)
            {
                GUI.color = new Color(0.0f, 0.0f, 0.0f, 0.35f);
                GUI.DrawTexture(face, roundedTexture);
            }
            else if (hover)
            {
                GUI.color = new Color(1.0f, 0.45f, 0.3f, 0.14f);
                GUI.DrawTexture(face, roundedTexture);
            }

            // The symbol texture is drawn so its ring lands exactly on the engraved one.
            Vector2 symbol = PhotoToWindow(photoPowerSymbol);
            float iconSize = 46.5f * photoScale;
            GUI.color = pressed ? new Color(1.0f, 0.7f, 0.55f, 1.0f) : new Color(1.0f, 0.4f, 0.25f, 0.95f);
            GUI.DrawTexture(new Rect(symbol.x - iconSize * 0.5f, symbol.y - iconSize * 0.5f, iconSize, iconSize), powerIconTexture);
            GUI.color = previousColor;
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

        // ------------------------------------------------------------------------------------------
        // Small textures, generated once on first draw
        // ------------------------------------------------------------------------------------------

        private void EnsureTextures()
        {
            if (knobTexture != null)
            {
                return;
            }

            glareTexture = CreateGlareTexture();
            ledTexture = CreateLedTexture();
            knobTexture = CreateKnobTexture();
            powerIconTexture = CreatePowerIconTexture();
            roundedTexture = CreateRoundedRectTexture();
        }

        private static Texture2D NewTexture(int width, int height, TextureWrapMode wrap, FilterMode filter)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.wrapMode = wrap;
            texture.filterMode = filter;
            texture.hideFlags = HideFlags.HideAndDontSave;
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
                    float halo = Mathf.Pow(Mathf.Clamp01(1.0f - distance), 2.0f) * 0.5f;
                    float core = 1.0f - Mathf.Clamp01((distance - 0.28f) / 0.05f);
                    pixels[y * size + x] = new Color(1.0f, 1.0f, 1.0f, Mathf.Max(halo, core));
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        // White rounded rectangle (twice as wide as tall); tinted with GUI.color when drawn over the power button's face.
        private static Texture2D CreateRoundedRectTexture()
        {
            const int width = 128;
            const int height = 64;
            const float radius = 16.0f;
            Texture2D texture = NewTexture(width, height, TextureWrapMode.Clamp, FilterMode.Bilinear);
            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    // Signed distance to the rounded rectangle, in texels: negative inside.
                    float qx = Mathf.Abs(x + 0.5f - width * 0.5f) - (width * 0.5f - radius);
                    float qy = Mathf.Abs(y + 0.5f - height * 0.5f) - (height * 0.5f - radius);
                    float outside = new Vector2(Mathf.Max(qx, 0.0f), Mathf.Max(qy, 0.0f)).magnitude;
                    float distance = outside + Mathf.Min(Mathf.Max(qx, qy), 0.0f) - radius;
                    pixels[y * width + x] = new Color(1.0f, 1.0f, 1.0f, Mathf.Clamp01(0.5f - distance));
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

        // A black rotary knob like the ones in the photo: a dome lit from the upper left, a ridged rim, a black outer
        // ring and a light pointer line that points up.
        private static Texture2D CreateKnobTexture()
        {
            const int size = 128;
            Texture2D texture = NewTexture(size, size, TextureWrapMode.Clamp, FilterMode.Bilinear);
            float texel = 2.0f / size;
            Vector3 light = new Vector3(-0.5f, 0.6f, 0.62f).normalized;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2.0f - 1.0f;
                    float ny = (y + 0.5f) / size * 2.0f - 1.0f;
                    float distance = Mathf.Sqrt(nx * nx + ny * ny);
                    float alpha = Mathf.Clamp01((1.0f - distance) / texel + 0.5f);

                    float level;
                    if (distance > 0.93f)
                    {
                        level = 0.015f;
                    }
                    else
                    {
                        Vector3 normal = new Vector3(nx * 0.7f, ny * 0.7f, Mathf.Sqrt(Mathf.Max(0.0f, 1.0f - distance * distance * 0.5f))).normalized;
                        level = 0.06f + 0.16f * Mathf.Clamp01(Vector3.Dot(normal, light));
                        if (distance > 0.74f)
                        {
                            level *= 1.0f + 0.35f * Mathf.Sin(Mathf.Atan2(ny, nx) * 40.0f);
                        }
                        else if (distance > 0.70f)
                        {
                            level = Mathf.Max(level, 0.17f);
                        }
                    }

                    if (Mathf.Abs(nx) < 0.05f && ny > 0.22f && ny < 0.82f)
                    {
                        level = 0.8f;
                    }
                    else if (Mathf.Abs(nx) < 0.1f && ny > 0.2f && ny < 0.84f)
                    {
                        level *= 0.5f;
                    }

                    pixels[y * size + x] = new Color(level, level, level * 1.05f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
