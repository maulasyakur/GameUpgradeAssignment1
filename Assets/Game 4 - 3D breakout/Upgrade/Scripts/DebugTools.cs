#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

namespace Game4Upgrade
{
    /// <summary>
    /// In-game debug panel (toggle with F1 or the backquote key). Only compiled in the editor and
    /// development builds, and added to the game automatically by BreakoutGame.
    ///
    /// Hotkeys work even while the panel is hidden:
    ///   1-4  apply an upgrade (paddle, slow time, extra balls, extra life)
    ///   F2   clear the level      F3  lose a life      F4  toggle auto-play
    ///   F5   CRT TV frame on/off  F6  working knobs + power   F7  CRT screen effect on/off
    /// </summary>
    public class DebugTools : MonoBehaviour
    {
        private const float PanelWidth = 276.0f;
        private const float ResetArmSeconds = 3.0f;

        private static readonly BreakoutUpgrade[] upgrades =
        {
            BreakoutUpgrade.ExtendPaddle, BreakoutUpgrade.SlowTime,
            BreakoutUpgrade.ExtraBalls, BreakoutUpgrade.ExtraLife
        };

        private static readonly string[] upgradeLabels =
        {
            "1  Paddle size", "2  Slow time", "3  Extra balls", "4  Extra life"
        };

        private BreakoutGame game;
        private bool visible;
        private Rect panelRect;
        private Vector2 scroll;
        private int ballCount;
        private float resetArmedUntil;

        /// <summary>True while the mouse is over the open panel, so clicks there don't launch the ball.</summary>
        public bool IsPointerOverPanel
        {
            get
            {
                if (!visible)
                {
                    return false;
                }

                Vector2 mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                return panelRect.Contains(mouse);
            }
        }

        private void Awake()
        {
            game = GetComponent<BreakoutGame>();
        }

        private void Update()
        {
            if (game == null)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.F1) || Input.GetKeyDown(KeyCode.BackQuote))
            {
                visible = !visible;
            }

            for (int i = 0; i < upgrades.Length; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    game.DebugApplyUpgrade(upgrades[i]);
                }
            }

            if (Input.GetKeyDown(KeyCode.F2))
            {
                game.DebugClearLevel();
            }
            if (Input.GetKeyDown(KeyCode.F3))
            {
                game.DebugLoseLife();
            }
            if (Input.GetKeyDown(KeyCode.F4))
            {
                game.DebugAutoPlay = !game.DebugAutoPlay;
            }

            CrtScreen crt = game.DebugCrt;
            if (crt != null)
            {
                if (Input.GetKeyDown(KeyCode.F5))
                {
                    crt.Active = !crt.Active;
                }
                if (Input.GetKeyDown(KeyCode.F6))
                {
                    crt.ShowControlPanel = !crt.ShowControlPanel;
                }
                if (Input.GetKeyDown(KeyCode.F7))
                {
                    crt.EffectsEnabled = !crt.EffectsEnabled;
                }
            }

            ballCount = FindObjectsByType<Ball>(FindObjectsSortMode.None).Length;
            game.DebugAutoPlayTick();
        }

        private void OnGUI()
        {
            if (game == null)
            {
                return;
            }

            // Lower depth is drawn on top: keep the panel above the game's HUD and the TV casing.
            GUI.depth = -10;

            if (!visible)
            {
                GUI.Label(new Rect(Screen.width - 190.0f, Screen.height - 26.0f, 180.0f, 20.0f),
                    game.DebugAutoPlay ? "F1: debug tools (auto-play ON)" : "F1: debug tools");
                return;
            }

            float height = Mathf.Min(Screen.height - 32.0f, 600.0f);
            panelRect = new Rect(Screen.width - PanelWidth - 16.0f, 16.0f, PanelWidth, height);

            GUILayout.BeginArea(panelRect, "Debug Tools  (F1 to hide)", GUI.skin.window);
            scroll = GUILayout.BeginScrollView(scroll);

            DrawInfo();
            DrawUpgrades();
            DrawLevel();
            DrawPlayer();
            DrawEffects();
            DrawCrt();

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawInfo()
        {
            Heading("Info");
            GUILayout.Label("State: " + game.DebugState + "    Level: " + game.DebugLevel);
            GUILayout.Label("Lives: " + game.DebugLives + "    Bricks: " + game.DebugBlocksHit + "/" + game.DebugTotalBlocks);
            GUILayout.Label("Balls: " + ballCount + "    Paddle: " + game.DebugPaddleWidth.ToString("0.0") +
                            "    Time: x" + Time.timeScale.ToString("0.00"));
        }

        private void DrawUpgrades()
        {
            Heading("Upgrades  (Apply = now, Drop = falling pickup)");
            for (int i = 0; i < upgrades.Length; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(upgradeLabels[i], GUILayout.Width(110.0f));
                if (GUILayout.Button("Apply"))
                {
                    game.DebugApplyUpgrade(upgrades[i]);
                }
                if (GUILayout.Button("Drop"))
                {
                    game.DebugDropUpgrade(upgrades[i]);
                }
                GUILayout.EndHorizontal();
            }

            if (GUILayout.Button("Apply all four"))
            {
                for (int i = 0; i < upgrades.Length; i++)
                {
                    game.DebugApplyUpgrade(upgrades[i]);
                }
            }
        }

        private void DrawLevel()
        {
            Heading("Level");
            if (GUILayout.Button("Clear level  (F2)"))
            {
                game.DebugClearLevel();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Restart level"))
            {
                game.DebugRestartLevel();
            }
            if (GUILayout.Button("Level select"))
            {
                game.DebugReturnToLevelSelect();
            }
            GUILayout.EndHorizontal();

            GUILayout.Label("Jump to level (unlocks all for this session):");
            GUILayout.BeginHorizontal();
            for (int level = 1; level <= game.DebugMaxLevels; level++)
            {
                if (GUILayout.Button(level.ToString()))
                {
                    game.DebugJumpToLevel(level);
                }
            }
            GUILayout.EndHorizontal();

            // Two clicks needed, so saved progress can't be wiped by accident.
            bool armed = Time.unscaledTime < resetArmedUntil;
            if (GUILayout.Button(armed ? "Click again to RESET saved progress" : "Reset saved progress..."))
            {
                if (armed)
                {
                    game.DebugResetProgress();
                    resetArmedUntil = 0.0f;
                }
                else
                {
                    resetArmedUntil = Time.unscaledTime + ResetArmSeconds;
                }
            }
        }

        private void DrawPlayer()
        {
            Heading("Player");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Lives -1"))
            {
                game.DebugAddLives(-1);
            }
            if (GUILayout.Button("Lives +1"))
            {
                game.DebugAddLives(1);
            }
            GUILayout.EndHorizontal();

            if (GUILayout.Button("Lose a life  (F3)"))
            {
                game.DebugLoseLife();
            }

            game.DebugAutoPlay = GUILayout.Toggle(game.DebugAutoPlay, "Auto-play: paddle chases the ball  (F4)");
        }

        private void DrawEffects()
        {
            Heading("Test effects");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Shake small"))
            {
                game.DebugShake(0.4f);
            }
            if (GUILayout.Button("Shake big"))
            {
                game.DebugShake(0.9f);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Red flash"))
            {
                game.DebugLifeLostFlash();
            }
            if (GUILayout.Button("Heal glow"))
            {
                game.DebugHealGlow();
            }
            GUILayout.EndHorizontal();
        }

        private void DrawCrt()
        {
            CrtScreen crt = game.DebugCrt;
            if (crt == null)
            {
                return;
            }

            Heading("CRT screen");
            crt.Active = GUILayout.Toggle(crt.Active, "TV frame + curved glass  (F5)");
            crt.ShowControlPanel = GUILayout.Toggle(crt.ShowControlPanel, "Working knobs + power button  (F6)");
            crt.EffectsEnabled = GUILayout.Toggle(crt.EffectsEnabled, "Scanlines / glow effect  (F7)");
        }

        private static void Heading(string text)
        {
            GUILayout.Space(6.0f);
            GUILayout.Label("<b>" + text + "</b>", HeadingStyle());
        }

        private static GUIStyle headingStyle;

        private static GUIStyle HeadingStyle()
        {
            if (headingStyle == null)
            {
                headingStyle = new GUIStyle(GUI.skin.label);
                headingStyle.richText = true;
            }
            return headingStyle;
        }
    }
}
#endif
