#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

namespace Game4Upgrade
{
    /// <summary>
    /// Debug-only half of BreakoutGame: the commands the DebugTools panel calls.
    /// Compiled only in the editor and development builds, so release builds contain none of it.
    /// </summary>
    public partial class BreakoutGame
    {
        // Read-only state for the panel's info readout.
        public BreakoutGameState DebugState
        {
            get { return gameState; }
        }

        public int DebugLevel
        {
            get { return currentLevel; }
        }

        public int DebugLives
        {
            get { return lives; }
        }

        public int DebugBlocksHit
        {
            get { return blocksHit; }
        }

        public int DebugTotalBlocks
        {
            get { return totalBlocks; }
        }

        public float DebugPaddleWidth
        {
            get { return paddle != null ? paddle.transform.localScale.x : 0.0f; }
        }

        public int DebugMaxLevels
        {
            get { return maxLevels; }
        }

        public bool DebugAutoPlay { get; set; }

        /// <summary>The CRT screen, so the panel can toggle the TV frame, the screen effect and the working knobs and power button.</summary>
        public CrtScreen DebugCrt
        {
            get { return crtScreen; }
        }

        partial void OnAwakeDebug()
        {
            if (GetComponent<DebugTools>() == null)
            {
                gameObject.AddComponent<DebugTools>();
            }
        }

        partial void DebugUiBlocksLaunch(ref bool blocked)
        {
            DebugTools tools = GetComponent<DebugTools>();
            if (tools != null && tools.IsPointerOverPanel)
            {
                blocked = true;
            }
        }

        private bool DebugCanAct()
        {
            return paddle != null &&
                   (gameState == BreakoutGameState.Ready || gameState == BreakoutGameState.Playing);
        }

        /// <summary>Applies an upgrade immediately, exactly as if the paddle had caught it.</summary>
        public void DebugApplyUpgrade(BreakoutUpgrade upgrade)
        {
            if (DebugCanAct())
            {
                CollectUpgrade(upgrade, null);
            }
        }

        /// <summary>Drops a real falling pickup of the chosen type from above the paddle.</summary>
        public void DebugDropUpgrade(BreakoutUpgrade upgrade)
        {
            if (DebugCanAct())
            {
                SpawnPowerUp(new Vector3(paddle.transform.position.x, 1.0f, 8.0f), upgrade);
            }
        }

        /// <summary>Breaks every remaining brick with the normal effects and wins the level.</summary>
        public void DebugClearLevel()
        {
            if (!DebugCanAct())
            {
                return;
            }

            Block[] blocks = FindObjectsByType<Block>(FindObjectsSortMode.None);
            for (int i = 0; i < blocks.Length; i++)
            {
                blocks[i].BreakImmediately();
            }

            blocksHit = totalBlocks;
            if (cameraShake != null)
            {
                cameraShake.AddTrauma(0.6f);
            }
            WinLevel();
        }

        public void DebugRestartLevel()
        {
            if (gameState != BreakoutGameState.Selecting)
            {
                BeginLevel(currentLevel);
            }
        }

        public void DebugReturnToLevelSelect()
        {
            if (gameState != BreakoutGameState.Selecting)
            {
                ReturnToLevelSelect();
            }
        }

        /// <summary>
        /// Jumps straight to a level. Unlocks all levels for this session only; saved progress is untouched
        /// (winning with every level unlocked never writes progress).
        /// </summary>
        public void DebugJumpToLevel(int level)
        {
            unlockedLevel = maxLevels;
            BeginLevel(level);
        }

        /// <summary>Forgets saved level progress, so only level 1 is unlocked again.</summary>
        public void DebugResetProgress()
        {
            PlayerPrefs.DeleteKey(unlockedLevelKey);
            PlayerPrefs.Save();
            unlockedLevel = 1;
            ReturnToLevelSelect();
        }

        /// <summary>Adds or removes lives (never below 1; use DebugLoseLife to actually lose one).</summary>
        public void DebugAddLives(int amount)
        {
            if (!DebugCanAct())
            {
                return;
            }

            lives = Mathf.Max(1, lives + amount);
            if (amount > 0)
            {
                PlayLifeGainedEffects();
            }
        }

        /// <summary>Makes every ball in play fall off the bottom, so the normal life-lost flow runs.</summary>
        public void DebugLoseLife()
        {
            if (!IsPlaying)
            {
                return;
            }

            Ball[] balls = FindObjectsByType<Ball>(FindObjectsSortMode.None);
            for (int i = 0; i < balls.Length; i++)
            {
                if (!balls[i].IsAttached)
                {
                    balls[i].Lose();
                }
            }
        }

        public void DebugShake(float trauma)
        {
            if (cameraShake != null)
            {
                cameraShake.AddTrauma(trauma);
            }
        }

        public void DebugLifeLostFlash()
        {
            lifeLostFlashEndTime = Time.unscaledTime + lifeLostFlashDuration;
        }

        public void DebugHealGlow()
        {
            if (paddle != null)
            {
                paddle.GlowColor(healGlowColor);
            }
        }

        /// <summary>
        /// Called every frame by DebugTools. While auto-play is on the paddle chases the lowest ball
        /// (with a slow sway, so the ball doesn't always go straight up) and balls launch by themselves.
        /// </summary>
        public void DebugAutoPlayTick()
        {
            if (paddle == null)
            {
                return;
            }

            if (!DebugAutoPlay)
            {
                paddle.OverrideTargetX = null;
                return;
            }

            if (gameState == BreakoutGameState.Ready && Time.unscaledTime >= introEndTime)
            {
                LaunchAttachedBalls();
            }

            Ball lowest = null;
            Ball[] balls = FindObjectsByType<Ball>(FindObjectsSortMode.None);
            for (int i = 0; i < balls.Length; i++)
            {
                if (balls[i].IsAttached || balls[i].HasReportedLost)
                {
                    continue;
                }

                if (lowest == null || balls[i].transform.position.z < lowest.transform.position.z)
                {
                    lowest = balls[i];
                }
            }

            if (lowest == null)
            {
                paddle.OverrideTargetX = null;
                return;
            }

            float sway = Mathf.Sin(Time.unscaledTime * 1.7f) * paddle.transform.localScale.x * 0.35f;
            paddle.OverrideTargetX = lowest.transform.position.x + sway;
        }
    }
}
#endif
