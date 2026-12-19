using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Game4Upgrade
{
    public enum BreakoutGameState { Selecting, Ready, Playing, Won, Lost }
    public enum BreakoutUpgrade { ExtendPaddle, SlowTime, ExtraBalls, ExtraLife }

    public class BreakoutGame : MonoBehaviour
    {
        public static BreakoutGame Instance { get; private set; }

        public Transform ballPrefab;
        public Transform blockPrefab;
        [SerializeField] private Sprite paddleUpgradeIcon;
        [SerializeField] private Sprite slowTimeUpgradeIcon;
        [SerializeField] private Sprite extraBallsUpgradeIcon;
        [SerializeField] private Sprite extraLifeUpgradeIcon;
        [SerializeField] private AudioClip brickBreakSound;
        [SerializeField] private AudioClip paddleBounceSound;
        [SerializeField] private AudioClip wallBounceSound;
        [SerializeField] private AudioClip upgradeSpawnSound;
        [SerializeField] private AudioClip upgradeCollectSound;

        private const int maxLevels = 5;
        private const int startingLives = 3;
        private const string unlockedLevelKey = "BreakoutUpgradeUnlockedLevel";

        private BreakoutGameState gameState;
        private Paddle paddle;
        private int currentLevel;
        private int unlockedLevel;
        private int lives;
        private int totalBlocks;
        private int blocksHit;
        private int consecutiveBlocks;
        private float basePaddleScaleX;
        private float normalFixedDeltaTime;
        private bool lifeLossHandled;
        private Coroutine slowTimeRoutine;
        private Coroutine paddleExtensionRoutine;
        private AudioSource audioSource;
        private readonly List<GameObject> powerUps = new List<GameObject>();

        public bool IsPlaying
        {
            get { return gameState == BreakoutGameState.Playing; }
        }

        private void Awake()
        {
            Instance = this;
            Time.timeScale = 1.0f;
            normalFixedDeltaTime = Time.fixedDeltaTime;
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0.0f;
            paddle = FindObjectOfType<Paddle>();

            if (paddle == null)
            {
                Debug.LogError("BreakoutGame requires a Paddle in the scene.");
                gameState = BreakoutGameState.Lost;
                return;
            }

            basePaddleScaleX = paddle.transform.localScale.x;
            unlockedLevel = Mathf.Clamp(PlayerPrefs.GetInt(unlockedLevelKey, 1), 1, maxLevels);
            gameState = BreakoutGameState.Selecting;
            ClearTaggedBlocks();
        }

        private void Update()
        {
            if (gameState == BreakoutGameState.Ready &&
                (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space)))
            {
                LaunchAttachedBalls();
            }
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(16, 16, 300, 450), "3D Breakout", GUI.skin.window);

            if (gameState == BreakoutGameState.Selecting)
            {
                GUILayout.Label("Choose an unlocked level:");
                for (int level = 1; level <= maxLevels; level++)
                {
                    if (level <= unlockedLevel)
                    {
                        if (GUILayout.Button("Level " + level))
                        {
                            BeginLevel(level);
                        }
                    }
                    else
                    {
                        GUILayout.Label("Level " + level + " - Locked");
                    }
                }
            }
            else
            {
                GUILayout.Label("Level: " + currentLevel + "    Lives: " + lives);
                GUILayout.Label("Bricks: " + blocksHit + "/" + totalBlocks);
                GUILayout.Label("Power-ups: cyan paddle, blue slow, yellow balls, green life.");

                if (gameState == BreakoutGameState.Ready)
                {
                    GUILayout.Label("Move the paddle, then click or press Space to launch.");
                }
                else if (gameState == BreakoutGameState.Won)
                {
                    GUILayout.Label("Level complete!");
                    if (currentLevel < maxLevels && GUILayout.Button("Play next level"))
                    {
                        BeginLevel(currentLevel + 1);
                    }
                    if (GUILayout.Button("Level select"))
                    {
                        ReturnToLevelSelect();
                    }
                }
                else if (gameState == BreakoutGameState.Lost)
                {
                    GUILayout.Label("No lives left.");
                    if (GUILayout.Button("Try again"))
                    {
                        BeginLevel(currentLevel);
                    }
                    if (GUILayout.Button("Level select"))
                    {
                        ReturnToLevelSelect();
                    }
                }
            }

            GUILayout.EndArea();
        }

        private void BeginLevel(int level)
        {
            if (paddle == null || ballPrefab == null || blockPrefab == null)
            {
                Debug.LogError("BreakoutGame requires paddle, ball, and block references.");
                return;
            }

            currentLevel = Mathf.Clamp(level, 1, unlockedLevel);
            lives = startingLives;
            totalBlocks = 0;
            blocksHit = 0;
            consecutiveBlocks = 0;
            lifeLossHandled = false;
            Time.timeScale = 1.0f;
            ResetTemporaryEffects();
            ClearBalls();
            ClearTaggedBlocks();
            ClearPowerUps();

            CreateLevel();
            if (totalBlocks == 0)
            {
                Debug.LogError("The selected level did not create any blocks.");
                gameState = BreakoutGameState.Lost;
                return;
            }

            gameState = BreakoutGameState.Ready;
            SpawnBall();
        }

        private void CreateLevel()
        {
            int rows = currentLevel + 2;
            const int columns = 8;
            const float spacing = 2.0f;
            const float firstRowZ = 12.5f;

            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    if (!ShouldCreateBlock(row, column, columns))
                    {
                        continue;
                    }

                    float x = (column - (columns - 1) * 0.5f) * spacing;
                    float z = firstRowZ + row * spacing;
                    Transform block = Instantiate(blockPrefab, new Vector3(x, 1.0f, z), blockPrefab.rotation);
                    block.name = "Level " + currentLevel + " Block";
                    totalBlocks++;
                }
            }
        }

        private bool ShouldCreateBlock(int row, int column, int columns)
        {
            switch (currentLevel)
            {
                case 1:
                    return true;
                case 2:
                    return (row + column) % 2 == 0;
                case 3:
                    return column >= row && column < columns - row;
                case 4:
                    return (row + column) % 3 != 0;
                default:
                    return row == 0 || row == currentLevel + 1 || (row + column) % 2 == 0;
            }
        }

        private void SpawnBall()
        {
            Vector3 ballPosition = paddle.transform.position + Vector3.forward * 1.25f;
            Ball ball = Instantiate(ballPrefab, ballPosition, Quaternion.identity).GetComponent<Ball>();
            if (ball == null)
            {
                Debug.LogError("The assigned ball prefab requires a Ball component.");
                return;
            }

            lifeLossHandled = false;
            ball.AttachToPaddle(paddle);
        }

        private void LaunchAttachedBalls()
        {
            Ball[] balls = FindObjectsByType<Ball>(FindObjectsSortMode.None);
            for (int i = 0; i < balls.Length; i++)
            {
                if (balls[i].IsAttached)
                {
                    float horizontal = Random.Range(-0.65f, 0.65f);
                    balls[i].Launch(new Vector3(horizontal, 0.0f, 1.0f));
                }
            }

            gameState = BreakoutGameState.Playing;
        }

        private void ClearTaggedBlocks()
        {
            GameObject[] blocks = GameObject.FindGameObjectsWithTag("Pickup");
            for (int i = 0; i < blocks.Length; i++)
            {
                Destroy(blocks[i]);
            }
        }

        private void ClearBalls()
        {
            Ball[] balls = FindObjectsByType<Ball>(FindObjectsSortMode.None);
            for (int i = 0; i < balls.Length; i++)
            {
                Destroy(balls[i].gameObject);
            }
        }

        private void ClearPowerUps()
        {
            for (int i = 0; i < powerUps.Count; i++)
            {
                if (powerUps[i] != null)
                {
                    Destroy(powerUps[i]);
                }
            }
            powerUps.Clear();
        }

        public void HitBlock(Vector3 blockPosition)
        {
            if (!IsPlaying)
            {
                return;
            }

            PlaySound(brickBreakSound);
            blocksHit++;
            consecutiveBlocks++;

            float dropChance = Mathf.Min(0.65f, 0.12f + (consecutiveBlocks - 1) * 0.06f);
            if (Random.value < dropChance)
            {
                SpawnPowerUp(blockPosition);
            }

            if (blocksHit >= totalBlocks)
            {
                WinLevel();
            }
        }

        public void PaddleBounced()
        {
            consecutiveBlocks = 0;
            PlaySound(paddleBounceSound);
        }

        public void WallBounced()
        {
            PlaySound(wallBounceSound);
        }

        private void PlaySound(AudioClip clip)
        {
            if (clip != null)
            {
                audioSource.PlayOneShot(clip);
            }
        }

        private void SpawnPowerUp(Vector3 position)
        {
            int upgradeCount = lives >= startingLives ? 3 : 4;
            BreakoutUpgrade upgrade = (BreakoutUpgrade)Random.Range(0, upgradeCount);
            Sprite icon = GetUpgradeIcon(upgrade);
            if (icon == null)
            {
                Debug.LogError("An upgrade icon is missing for " + upgrade + ".");
                return;
            }

            GameObject pickup = new GameObject(upgrade + " Upgrade");
            pickup.transform.position = position;
            pickup.transform.rotation = Quaternion.Euler(-90.0f, 180.0f, 0.0f);
            pickup.transform.localScale = Vector3.one * 7.0f;

            SpriteRenderer pickupRenderer = pickup.AddComponent<SpriteRenderer>();
            pickupRenderer.sprite = icon;

            BoxCollider pickupCollider = pickup.AddComponent<BoxCollider>();
            pickupCollider.isTrigger = true;
            pickupCollider.size = new Vector3(0.8f, 0.8f, 0.2f) / 5.0f;

            Rigidbody body = pickup.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            PowerUp powerUp = pickup.AddComponent<PowerUp>();
            powerUp.Initialize(upgrade);
            powerUps.Add(pickup);
            PlaySound(upgradeSpawnSound);
        }

        private Sprite GetUpgradeIcon(BreakoutUpgrade upgrade)
        {
            switch (upgrade)
            {
                case BreakoutUpgrade.ExtendPaddle:
                    return paddleUpgradeIcon;
                case BreakoutUpgrade.SlowTime:
                    return slowTimeUpgradeIcon;
                case BreakoutUpgrade.ExtraBalls:
                    return extraBallsUpgradeIcon;
                case BreakoutUpgrade.ExtraLife:
                    return extraLifeUpgradeIcon;
                default:
                    return null;
            }
        }

        public void CollectUpgrade(BreakoutUpgrade upgrade, GameObject pickup)
        {
            powerUps.Remove(pickup);
            PlaySound(upgradeCollectSound);

            switch (upgrade)
            {
                case BreakoutUpgrade.ExtendPaddle:
                    Vector3 scale = paddle.transform.localScale;
                    scale.x = Mathf.Min(scale.x * 1.4f, basePaddleScaleX * 2.0f);
                    paddle.transform.localScale = scale;
                    if (paddleExtensionRoutine != null)
                    {
                        StopCoroutine(paddleExtensionRoutine);
                    }
                    paddleExtensionRoutine = StartCoroutine(PaddleExtensionDuration());
                    break;
                case BreakoutUpgrade.SlowTime:
                    if (slowTimeRoutine != null)
                    {
                        StopCoroutine(slowTimeRoutine);
                    }
                    slowTimeRoutine = StartCoroutine(SlowTime());
                    break;
                case BreakoutUpgrade.ExtraBalls:
                    SpawnExtraBalls();
                    break;
                case BreakoutUpgrade.ExtraLife:
                    lives = Mathf.Min(lives + 1, startingLives);
                    break;
            }

            Destroy(pickup);
        }

        private IEnumerator SlowTime()
        {
            Time.timeScale = 0.7f;
            Time.fixedDeltaTime = normalFixedDeltaTime * Time.timeScale;
            yield return new WaitForSecondsRealtime(8.0f);
            Time.timeScale = 1.0f;
            Time.fixedDeltaTime = normalFixedDeltaTime;
            slowTimeRoutine = null;
        }

        private IEnumerator PaddleExtensionDuration()
        {
            yield return new WaitForSecondsRealtime(8.0f);
            paddle.ResetPaddle(basePaddleScaleX);
            paddleExtensionRoutine = null;
        }

        private void SpawnExtraBalls()
        {
            Ball[] existingBalls = FindObjectsByType<Ball>(FindObjectsSortMode.None);
            for (int i = 0; i < existingBalls.Length; i++)
            {
                if (existingBalls[i].IsAttached || existingBalls[i].HasReportedLost)
                {
                    continue;
                }

                Vector3 planarVelocity = Vector3.ProjectOnPlane(existingBalls[i].Velocity, Vector3.up);
                if (planarVelocity.sqrMagnitude < 0.001f)
                {
                    planarVelocity = Vector3.forward;
                }

                for (int angle = -25; angle <= 25; angle += 50)
                {
                    Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * planarVelocity.normalized;
                    Ball extraBall = Instantiate(ballPrefab, existingBalls[i].transform.position, Quaternion.identity)
                        .GetComponent<Ball>();
                    if (extraBall == null)
                    {
                        Debug.LogError("The assigned ball prefab requires a Ball component.");
                        return;
                    }

                    extraBall.Launch(direction);
                }
                return;
            }
        }

        public void LostBall()
        {
            if (!IsPlaying || lifeLossHandled)
            {
                return;
            }

            Ball[] balls = FindObjectsByType<Ball>(FindObjectsSortMode.None);
            for (int i = 0; i < balls.Length; i++)
            {
                if (!balls[i].HasReportedLost && !balls[i].IsAttached)
                {
                    return;
                }
            }

            lifeLossHandled = true;
            lives--;
            if (lives > 0)
            {
                gameState = BreakoutGameState.Ready;
                SpawnBall();
            }
            else
            {
                gameState = BreakoutGameState.Lost;
                ResetTemporaryEffects();
                ClearPowerUps();
            }
        }

        private void WinLevel()
        {
            gameState = BreakoutGameState.Won;
            if (currentLevel < maxLevels && currentLevel >= unlockedLevel)
            {
                unlockedLevel = currentLevel + 1;
                PlayerPrefs.SetInt(unlockedLevelKey, unlockedLevel);
                PlayerPrefs.Save();
            }

            ResetTemporaryEffects();
            ClearBalls();
            ClearPowerUps();
        }

        private void ReturnToLevelSelect()
        {
            gameState = BreakoutGameState.Selecting;
            ClearBalls();
            ClearTaggedBlocks();
            ClearPowerUps();
            ResetTemporaryEffects();
        }

        private void ResetTemporaryEffects()
        {
            if (slowTimeRoutine != null)
            {
                StopCoroutine(slowTimeRoutine);
                slowTimeRoutine = null;
            }
            if (paddleExtensionRoutine != null)
            {
                StopCoroutine(paddleExtensionRoutine);
                paddleExtensionRoutine = null;
            }

            Time.timeScale = 1.0f;
            Time.fixedDeltaTime = normalFixedDeltaTime;
            if (paddle != null)
            {
                paddle.ResetPaddle(basePaddleScaleX);
            }
        }
    }
}
