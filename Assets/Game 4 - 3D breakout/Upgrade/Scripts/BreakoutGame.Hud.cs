using UnityEngine;

namespace Game4Upgrade
{
    /// <summary>
    /// The retro HUD and menus: pixel-font text drawn on the CRT glass (or on the whole window when the
    /// CRT look is off). Everything is positioned from the glass rectangle, so it follows the window size.
    /// </summary>
    public partial class BreakoutGame
    {
        private const string legendText =
            "<color=#5CE6F0>CYAN</color> PADDLE   <color=#6A9CFF>BLUE</color> SLOW   " +
            "<color=#FFE040>YELLOW</color> BALLS   <color=#59FF73>GREEN</color> LIFE";

        // Where the picture is: the CRT glass, or the whole window if the CRT look is off.
        private Rect ScreenArea()
        {
            return crtScreen != null ? crtScreen.GlassRect : new Rect(0.0f, 0.0f, Screen.width, Screen.height);
        }

        // Where text and menus go: the picture area pulled in from the TV screen's rounded, bulging border.
        private Rect HudArea()
        {
            return crtScreen != null ? crtScreen.SafeRect : new Rect(0.0f, 0.0f, Screen.width, Screen.height);
        }

        private static int ScaledSize(int size, float factor)
        {
            return Mathf.Max(8, Mathf.RoundToInt(size * factor / 8.0f) * 8);
        }

        private void DrawHud()
        {
            Rect area = HudArea();
            int size = RetroUi.BaseSize(area);

            if (gameState == BreakoutGameState.Selecting)
            {
                DrawLevelSelect(area, size);
                return;
            }

            DrawStatusBar(area, size);

            switch (gameState)
            {
                case BreakoutGameState.Ready:
                    DrawReadyHint(area, size);
                    break;
                case BreakoutGameState.Won:
                case BreakoutGameState.Lost:
                    DrawEndMenu(area, size);
                    break;
            }
        }

        // Level on the left, bricks in the middle, lives (hearts) on the right.
        private void DrawStatusBar(Rect area, int size)
        {
            float pad = size * 1.5f;
            Rect bar = new Rect(area.x + pad, area.y + pad * 0.8f, area.width - 2.0f * pad, size * 2.0f);

            RetroUi.Text(bar, "LEVEL " + currentLevel, size, RetroUi.White, TextAnchor.MiddleLeft);
            RetroUi.Text(bar, "BRICKS " + blocksHit + "/" + totalBlocks, size, RetroUi.White, TextAnchor.MiddleCenter);
            DrawLives(bar, size);
        }

        private void DrawLives(Rect bar, int size)
        {
            // Label and newest heart pulse green for a moment after a life is gained.
            float gainedPulse = Mathf.Clamp01((lifeGainedEndTime - Time.unscaledTime) / lifeGainedPulseDuration);
            Color labelColor = Color.Lerp(RetroUi.White, RetroUi.Green, gainedPulse);

            Sprite heart = extraLifeUpgradeIcon;
            if (heart == null || heart.texture == null)
            {
                RetroUi.Text(bar, "LIVES " + lives, size, labelColor, TextAnchor.MiddleRight);
                return;
            }

            Texture2D texture = heart.texture;
            Rect pixels = heart.textureRect;
            Rect uv = new Rect(pixels.x / texture.width, pixels.y / texture.height, pixels.width / texture.width, pixels.height / texture.height);

            int slots = Mathf.Clamp(Mathf.Max(startingLives, lives), 1, 8);
            float heartHeight = size * 1.6f;
            float heartWidth = heartHeight * pixels.width / Mathf.Max(1.0f, pixels.height);
            float step = heartWidth * 1.2f;
            float startX = bar.xMax - (slots * step - (step - heartWidth));

            RetroUi.Text(new Rect(bar.x, bar.y, startX - size - bar.x, bar.height), "LIVES", size, labelColor, TextAnchor.MiddleRight);

            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            Color previousColor = GUI.color;
            for (int i = 0; i < slots; i++)
            {
                bool filled = i < lives;
                float scale = (filled && i == lives - 1) ? 1.0f + 0.5f * gainedPulse : 1.0f;
                float width = heartWidth * scale;
                float height = heartHeight * scale;
                float centreX = startX + i * step + heartWidth * 0.5f;
                Rect heartRect = new Rect(centreX - width * 0.5f, bar.center.y - height * 0.5f, width, height);

                GUI.color = filled ? Color.white : new Color(0.22f, 0.22f, 0.25f, 0.7f);
                GUI.DrawTextureWithTexCoords(heartRect, texture, uv);
            }
            GUI.color = previousColor;
        }

        private void DrawReadyHint(Rect area, int size)
        {
            float pad = size * 1.5f;
            bool introDone = Time.unscaledTime >= introEndTime;
            float lineHeight = size * 2.0f;
            float y = area.y + area.height * 0.6f;

            RetroUi.Text(new Rect(area.x, y, area.width, lineHeight), "MOVE THE PADDLE WITH THE MOUSE", size, RetroUi.White, TextAnchor.MiddleCenter);

            // The launch prompt blinks, but only once the bricks have finished dropping in.
            bool visible = !introDone || Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.8f;
            if (visible)
            {
                RetroUi.Text(new Rect(area.x, y + lineHeight * 1.3f, area.width, lineHeight),
                    introDone ? "CLICK OR PRESS SPACE TO LAUNCH" : "GET READY...", size, RetroUi.Yellow, TextAnchor.MiddleCenter);
            }

            // Under the prompt, well above the paddle at the bottom of the picture.
            DrawLegend(area, size, pad, y + lineHeight * 3.0f);
        }

        // Power-up colours as one centred line; shrinks to fit narrow windows.
        private void DrawLegend(Rect area, int size, float pad, float y)
        {
            int legendSize = size;
            float maxWidth = area.width - 2.0f * pad;
            while (legendSize > 8 && RetroUi.Measure(legendText, legendSize).x > maxWidth)
            {
                legendSize -= 8;
            }

            Rect rect = new Rect(area.x, y, area.width, legendSize * 2.0f);
            RetroUi.Text(rect, legendText, legendSize, RetroUi.White, TextAnchor.MiddleCenter);
        }

        private void DrawPanel(Rect panel, int size)
        {
            RetroUi.Fill(panel, new Color(0.0f, 0.0f, 0.0f, 0.72f));
            RetroUi.Frame(panel, Mathf.Max(2.0f, Mathf.Round(size / 8.0f)), new Color(0.75f, 0.75f, 0.8f, 1.0f));
        }

        private void DrawLevelSelect(Rect area, int size)
        {
            int titleSize = ScaledSize(size, 1.5f);
            float buttonWidth = size * 16.0f;
            float buttonHeight = size * 2.4f;
            float gap = size * 0.7f;
            float titleHeight = size * 3.2f;
            float subtitleHeight = size * 2.0f;

            float panelWidth = buttonWidth + size * 6.0f;
            float panelHeight = size * 2.0f + titleHeight + subtitleHeight + size * 0.4f + maxLevels * (buttonHeight + gap);
            Rect panel = new Rect(area.center.x - panelWidth * 0.5f, area.center.y - panelHeight * 0.5f, panelWidth, panelHeight);
            DrawPanel(panel, size);

            float y = panel.y + size;
            RetroUi.Text(new Rect(panel.x, y, panel.width, titleHeight), "3D BREAKOUT", titleSize, RetroUi.White, TextAnchor.MiddleCenter);
            y += titleHeight;
            RetroUi.Text(new Rect(panel.x, y, panel.width, subtitleHeight), "SELECT A LEVEL", size, RetroUi.Grey, TextAnchor.MiddleCenter);
            y += subtitleHeight + size * 0.4f;

            for (int level = 1; level <= maxLevels; level++)
            {
                Rect buttonRect = new Rect(panel.center.x - buttonWidth * 0.5f, y, buttonWidth, buttonHeight);
                if (level <= unlockedLevel)
                {
                    if (RetroUi.Button(buttonRect, "LEVEL " + level, size))
                    {
                        BeginLevel(level);
                        return;
                    }
                }
                else
                {
                    RetroUi.Button(buttonRect, "LEVEL " + level + " LOCKED", size, false);
                }
                y += buttonHeight + gap;
            }

            // Just under the menu: the paddle is visible at the bottom of the picture, so keep the text clear of it.
            RetroUi.Text(new Rect(area.x, panel.yMax + size * 1.0f, area.width, size * 2.0f),
                "MOUSE: MOVE   CLICK OR SPACE: LAUNCH", size, RetroUi.Grey, TextAnchor.MiddleCenter);
        }

        // "Level complete" and "game over" share one small menu.
        private void DrawEndMenu(Rect area, int size)
        {
            bool won = gameState == BreakoutGameState.Won;
            string title = won ? "LEVEL COMPLETE!" : "GAME OVER";
            Color titleColor = won ? RetroUi.Yellow : RetroUi.Red;
            bool hasPrimary = !won || currentLevel < maxLevels;
            string primaryLabel = won ? "NEXT LEVEL" : "TRY AGAIN";

            int titleSize = ScaledSize(size, 1.5f);
            float buttonWidth = size * 16.0f;
            float buttonHeight = size * 2.4f;
            float gap = size * 0.8f;
            float titleHeight = size * 3.2f;
            int buttonCount = hasPrimary ? 2 : 1;

            float panelWidth = Mathf.Max(buttonWidth + size * 6.0f, RetroUi.Measure(title, titleSize).x + size * 4.0f);
            float panelHeight = size * 2.0f + titleHeight + buttonCount * buttonHeight + (buttonCount - 1) * gap;
            Rect panel = new Rect(area.center.x - panelWidth * 0.5f, area.y + area.height * 0.45f - panelHeight * 0.5f, panelWidth, panelHeight);
            DrawPanel(panel, size);

            float y = panel.y + size;
            RetroUi.Text(new Rect(panel.x, y, panel.width, titleHeight), title, titleSize, titleColor, TextAnchor.MiddleCenter);
            y += titleHeight;

            if (hasPrimary)
            {
                Rect primaryRect = new Rect(panel.center.x - buttonWidth * 0.5f, y, buttonWidth, buttonHeight);
                if (RetroUi.Button(primaryRect, primaryLabel, size))
                {
                    BeginLevel(won ? currentLevel + 1 : currentLevel);
                    return;
                }
                y += buttonHeight + gap;
            }

            Rect selectRect = new Rect(panel.center.x - buttonWidth * 0.5f, y, buttonWidth, buttonHeight);
            if (RetroUi.Button(selectRect, "LEVEL SELECT", size))
            {
                ReturnToLevelSelect();
            }
        }
    }
}
