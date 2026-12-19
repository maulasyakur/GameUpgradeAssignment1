using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Game4Upgrade
{
    public enum BreakoutGameState { Selecting, Ready, Playing, Won, Lost }
    public enum BreakoutUpgrade { ExtendPaddle, SlowTime, ExtraBalls, ExtraLife }

    // Partial so the debug tools (BreakoutGame.Debug.cs) can live in their own file.
    public partial class BreakoutGame : MonoBehaviour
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

        [Header("Visual effects")]
        [SerializeField] private float brickShakeTrauma = 0.3f;
        [SerializeField] private float brickShakeTraumaCap = 0.5f;
        [SerializeField] private float lifeLostShakeTrauma = 0.8f;
        [SerializeField] private float lifeLostFlashDuration = 0.5f;
        [SerializeField] private float lifeLostFlashAlpha = 0.35f;
        [SerializeField] private float introRowDelay = 0.08f;

        [Header("Slow time effect")]
        [SerializeField] private float slowTimeDuration = 8.0f;
        [SerializeField] private float slowTimeScale = 0.7f;
        [SerializeField] private float slowAudioPitch = 0.65f;
        [SerializeField] private float slowVignetteAlpha = 0.65f;
        [SerializeField] private float slowRampIn = 0.3f;
        [SerializeField] private float slowRampOut = 0.5f;

        [Header("Upgrade sounds (loaded from Resources/Game4UpgradeSfx if left empty)")]
        [SerializeField] private float jingleVolume = 0.45f;
        [SerializeField] private AudioClip slowTimeStartSound;
        [SerializeField] private AudioClip slowTimeEndSound;
        [SerializeField] private AudioClip paddleGrowSound;
        [SerializeField] private AudioClip paddleShrinkSound;
        [SerializeField] private AudioClip lifeGainedSound;
        [SerializeField] private AudioClip lifeLostSound;
        [SerializeField] private AudioClip gameOverSound;
        [SerializeField] private AudioClip levelBeginSound;
        [SerializeField] private AudioClip levelCompleteSound;
        // Optional: a generated explosion plays if this is left empty.
        [SerializeField] private AudioClip extraBallSplitSound;

        [Header("Background music (loaded from Resources/Game4UpgradeMusic if left empty)")]
        [SerializeField] private AudioClip gameplayMusic;
        [SerializeField] private AudioClip menuMusic;
        // The tracks are about 10 dB louder than the sound effects, so they play well under them.
        [SerializeField] private float musicBaseVolume = 0.3f;

        [Header("Extra balls effect")]
        [SerializeField] private float extraBallShakeTrauma = 0.55f;

        private const int maxLevels = 5;
        private const int brickAudioSourceCount = 4;
        // Semitone offsets (major scale, one octave) used to raise the brick sound as the combo grows.
        private static readonly int[] comboSemitones = { 0, 2, 4, 5, 7, 9, 11, 12 };
        private const int startingLives = 3;
        private const string sfxFolder = "Game4UpgradeSfx/";
        private const string musicFolder = "Game4UpgradeMusic/";
        private const float lifeGainedPulseDuration = 0.8f;
        // Over-bright green (components above 1 saturate), so the paddle visibly glows green.
        private static readonly Color healGlowColor = new Color(0.4f, 2.0f, 0.6f, 1.0f);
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
        private AudioSource[] brickAudioSources;
        private int nextBrickAudioSource;
        private int soundCombo;
        private CameraShake cameraShake;
        private CrtScreen crtScreen;
        private MusicPlayer musicPlayer;
        private Texture2D vignetteTexture;
        private float[] brickBasePitch;
        private float slowAmount;
        private float globalPitch = 1.0f;
        private AudioClip generatedSplit;
        private float lifeLostFlashEndTime;
        private float lifeGainedEndTime;
        private float introEndTime;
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
            CreateBrickAudioSources();
            LoadDefaultSounds();
            musicPlayer = gameObject.AddComponent<MusicPlayer>();
            musicPlayer.Setup(audioSource.outputAudioMixerGroup, musicBaseVolume);
            OnAwakeDebug();
            cameraShake = CameraShake.GetOrAdd(Camera.main);
            crtScreen = CrtScreen.GetOrAdd(Camera.main);
            vignetteTexture = CreateVignetteTexture();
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
            UpdateMusic();

            // Clicks on the debug panel, or on the TV casing (volume knobs), must not launch the ball.
            bool pointerBlocked = false;
            DebugUiBlocksLaunch(ref pointerBlocked);
            if (crtScreen != null && !crtScreen.IsPointerInGlass())
            {
                pointerBlocked = true;
            }

            // Wait for the brick intro to finish so the ball can't hit bricks that are still dropping in.
            if (gameState == BreakoutGameState.Ready &&
                Time.unscaledTime >= introEndTime &&
                ((Input.GetMouseButtonDown(0) && !pointerBlocked) || Input.GetKeyDown(KeyCode.Space)))
            {
                LaunchAttachedBalls();
            }
        }

        private void OnDestroy()
        {
            if (vignetteTexture != null)
            {
                Destroy(vignetteTexture);
            }
        }

        private void OnGUI()
        {
            DrawSlowVignette();
            DrawLifeLostFlash();
            DrawHud();

            // The TV casing goes on last, so it also covers the square corners of the HUD and the full-picture effects.
            if (crtScreen != null)
            {
                crtScreen.DrawFrame();
            }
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
            soundCombo = 0;
            introEndTime = 0.0f;
            lifeLostFlashEndTime = 0.0f;
            lifeGainedEndTime = 0.0f;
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
            PlayMusicJingle(levelBeginSound);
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

                    Block blockScript = block.GetComponent<Block>();
                    if (blockScript != null)
                    {
                        float introTime = blockScript.PlayIntro(row * introRowDelay + Random.Range(0.0f, 0.06f));
                        introEndTime = Mathf.Max(introEndTime, Time.unscaledTime + introTime + 0.05f);
                    }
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

            blocksHit++;
            consecutiveBlocks++;
            soundCombo++;
            PlayBrickSound();
            if (cameraShake != null)
            {
                cameraShake.AddTrauma(brickShakeTrauma, brickShakeTraumaCap);
            }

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
            soundCombo = 0;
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
                audioSource.PlayOneShot(clip, AudioLevels.Sfx);
            }
        }

        // "Out of Time" while a level is being played; "Puzzle Pieces" on the level select and the win / game over screens.
        // The player ignores repeats, so this only crossfades when the wanted track actually changes.
        private void UpdateMusic()
        {
            if (musicPlayer == null)
            {
                return;
            }

            bool inLevel = gameState == BreakoutGameState.Ready || gameState == BreakoutGameState.Playing;
            musicPlayer.Play(inLevel ? gameplayMusic : menuMusic);
        }

        // Fanfares (level start, level complete, game over) sit on the Music knob; every other sound is on the SFX knob.
        private void PlayMusicJingle(AudioClip clip)
        {
            if (clip != null)
            {
                audioSource.PlayOneShot(clip, jingleVolume * AudioLevels.Music);
            }
        }

        /// <summary>Plays a short sample when a volume knob is released, so the new level can be heard.</summary>
        public void PreviewVolume(bool music)
        {
            // With a track playing, the new music level is already audible; a fanfare on top would only be noise.
            if (music && musicPlayer != null && musicPlayer.HasTrack)
            {
                return;
            }

            if (music)
            {
                PlayMusicJingle(levelBeginSound);
            }
            else
            {
                PlaySound(brickBreakSound);
            }
        }

        // The upgrade jingles are much louder than the impact sounds, so they play at a reduced volume.
        private void PlayJingle(AudioClip clip)
        {
            if (clip != null)
            {
                audioSource.PlayOneShot(clip, jingleVolume * AudioLevels.Sfx);
            }
        }

        private void LoadDefaultSounds()
        {
            ResolveClip(ref slowTimeStartSound, "jingles_NES15");
            ResolveClip(ref slowTimeEndSound, "jingles_NES14");
            ResolveClip(ref paddleGrowSound, "jingles_NES14");
            ResolveClip(ref paddleShrinkSound, "jingles_NES15");
            ResolveClip(ref lifeGainedSound, "jingles_NES12");
            ResolveClip(ref lifeLostSound, "jingles_NES11");
            ResolveClip(ref gameOverSound, "jingles_NES00");
            ResolveClip(ref levelBeginSound, "jingles_STEEL02");
            ResolveClip(ref levelCompleteSound, "jingles_STEEL02");
            ResolveClip(ref gameplayMusic, "Three Red Hearts - Out of Time", musicFolder);
            ResolveClip(ref menuMusic, "Three Red Hearts - Puzzle Pieces", musicFolder);
        }

        private static void ResolveClip(ref AudioClip clip, string resourceName, string folder = sfxFolder)
        {
            if (clip != null)
            {
                return;
            }

            clip = Resources.Load<AudioClip>(folder + resourceName);
            if (clip == null)
            {
                Debug.LogWarning("Missing sound: Resources/" + folder + resourceName);
            }
        }

        private void CreateBrickAudioSources()
        {
            // A small pool, so each brick sound can have its own pitch without bending other sounds.
            brickAudioSources = new AudioSource[brickAudioSourceCount];
            brickBasePitch = new float[brickAudioSourceCount];
            for (int i = 0; i < brickAudioSources.Length; i++)
            {
                brickBasePitch[i] = 1.0f;
                GameObject child = new GameObject("Brick Audio " + i);
                child.transform.SetParent(transform, false);
                AudioSource source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0.0f;
                source.volume = audioSource.volume;
                source.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;
                brickAudioSources[i] = source;
            }
        }

        private void PlayBrickSound()
        {
            if (brickBreakSound == null || brickAudioSources == null)
            {
                return;
            }

            int step = Mathf.Clamp(soundCombo - 1, 0, comboSemitones.Length - 1);
            int index = nextBrickAudioSource;
            AudioSource source = brickAudioSources[index];
            nextBrickAudioSource = (nextBrickAudioSource + 1) % brickAudioSources.Length;
            brickBasePitch[index] = Mathf.Pow(2.0f, comboSemitones[step] / 12.0f);
            source.pitch = brickBasePitch[index] * globalPitch;
            source.volume = audioSource.volume * AudioLevels.Sfx;
            source.clip = brickBreakSound;
            source.Play();
        }

        // Dark edges around the screen while time is slowed; fades in and out with the slowdown itself.
        private void DrawSlowVignette()
        {
            if (Event.current.type != EventType.Repaint || vignetteTexture == null || slowAmount <= 0.001f)
            {
                return;
            }

            Color previousColor = GUI.color;
            GUI.color = new Color(1.0f, 1.0f, 1.0f, slowAmount * slowVignetteAlpha);
            GUI.DrawTexture(ScreenArea(), vignetteTexture);
            GUI.color = previousColor;
        }

        // Black texture that is clear in the middle and gets darker towards the edges and corners.
        private static Texture2D CreateVignetteTexture()
        {
            const int size = 128;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2.0f - 1.0f;
                    float ny = (y + 0.5f) / size * 2.0f - 1.0f;
                    float distance = Mathf.Sqrt(nx * nx + ny * ny) / 1.41421356f;
                    float alpha = Mathf.SmoothStep(0.0f, 1.0f, Mathf.Clamp01((distance - 0.35f) / 0.65f));
                    pixels[y * size + x] = new Color(0.0f, 0.0f, 0.0f, alpha);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private void DrawLifeLostFlash()
        {
            if (Event.current.type != EventType.Repaint || lifeLostFlashDuration <= 0.0f)
            {
                return;
            }

            float remaining = (lifeLostFlashEndTime - Time.unscaledTime) / lifeLostFlashDuration;
            if (remaining <= 0.0f)
            {
                return;
            }

            Color previousColor = GUI.color;
            GUI.color = new Color(0.9f, 0.05f, 0.05f, lifeLostFlashAlpha * remaining * remaining);
            GUI.DrawTexture(ScreenArea(), Texture2D.whiteTexture);
            GUI.color = previousColor;
        }

        private void SpawnPowerUp(Vector3 position)
        {
            int upgradeCount = lives >= startingLives ? 3 : 4;
            SpawnPowerUp(position, (BreakoutUpgrade)Random.Range(0, upgradeCount));
        }

        private void SpawnPowerUp(Vector3 position, BreakoutUpgrade upgrade)
        {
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
            PlayJingle(upgradeSpawnSound);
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
            if (pickup != null)
            {
                powerUps.Remove(pickup);
            }

            // Each upgrade has its own pickup sound, so they are told apart by ear.
            switch (upgrade)
            {
                case BreakoutUpgrade.ExtendPaddle:
                    PlayJingle(paddleGrowSound);
                    FloatingIcon.Spawn(paddleUpgradeIcon, paddle.transform.position);
                    // Grow from the paddle's target width so a second pickup mid-animation still stacks correctly.
                    paddle.ExtendTo(Mathf.Min(paddle.TargetScaleX * 1.4f, basePaddleScaleX * 2.0f));
                    if (paddleExtensionRoutine != null)
                    {
                        StopCoroutine(paddleExtensionRoutine);
                    }
                    paddleExtensionRoutine = StartCoroutine(PaddleExtensionDuration());
                    break;
                case BreakoutUpgrade.SlowTime:
                    FloatingIcon.Spawn(slowTimeUpgradeIcon, paddle.transform.position);
                    if (slowTimeRoutine != null)
                    {
                        StopCoroutine(slowTimeRoutine);
                    }
                    slowTimeRoutine = StartCoroutine(SlowTime());
                    break;
                case BreakoutUpgrade.ExtraBalls:
                    PlayJingle(upgradeCollectSound);
                    SpawnExtraBalls();
                    break;
                case BreakoutUpgrade.ExtraLife:
                    lives = Mathf.Min(lives + 1, startingLives);
                    PlayLifeGainedEffects();
                    break;
            }

            if (pickup != null)
            {
                Destroy(pickup);
            }
        }

        // Green paddle glow, floating heart, jingle and a green flash on the HUD lives line.
        private void PlayLifeGainedEffects()
        {
            PlayJingle(lifeGainedSound);
            paddle.GlowColor(healGlowColor);
            FloatingIcon.Spawn(extraLifeUpgradeIcon, paddle.transform.position);
            lifeGainedEndTime = Time.unscaledTime + lifeGainedPulseDuration;
        }

        // Implemented in BreakoutGame.Debug.cs, which only exists in the editor and development builds.
        partial void OnAwakeDebug();
        partial void DebugUiBlocksLaunch(ref bool blocked);

        private IEnumerator SlowTime()
        {
            // Only play the "power down" sound when time isn't already slowed (e.g. a second pickup).
            if (slowAmount < 0.5f)
            {
                PlayJingle(slowTimeStartSound);
            }
            yield return RampSlowAmount(1.0f, slowRampIn);
            yield return new WaitForSecondsRealtime(Mathf.Max(slowTimeDuration - slowRampIn, 0.0f));

            PlayJingle(slowTimeEndSound);

            yield return RampSlowAmount(0.0f, slowRampOut);
            slowTimeRoutine = null;
        }

        private IEnumerator RampSlowAmount(float target, float duration)
        {
            float start = slowAmount;
            float elapsed = 0.0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                ApplySlowAmount(Mathf.Lerp(start, target, Easing.InOutCubic(elapsed / duration)));
                yield return null;
            }
            ApplySlowAmount(target);
        }

        // One dial (0 = normal, 1 = fully slowed) drives game speed and the pitch of every sound together.
        private void ApplySlowAmount(float amount)
        {
            slowAmount = Mathf.Clamp01(amount);
            Time.timeScale = Mathf.Lerp(1.0f, slowTimeScale, slowAmount);
            Time.fixedDeltaTime = normalFixedDeltaTime * Time.timeScale;
            globalPitch = Mathf.Lerp(1.0f, slowAudioPitch, slowAmount);

            audioSource.pitch = globalPitch;
            if (musicPlayer != null)
            {
                musicPlayer.Pitch = globalPitch;
            }
            for (int i = 0; i < brickAudioSources.Length; i++)
            {
                brickAudioSources[i].pitch = brickBasePitch[i] * globalPitch;
            }
        }

        private AudioClip GetSplitClip()
        {
            if (extraBallSplitSound != null)
            {
                return extraBallSplitSound;
            }
            if (generatedSplit == null)
            {
                generatedSplit = ProceduralSfx.Explosion("Ball Split", 0.55f, 0.9f);
            }
            return generatedSplit;
        }

        private IEnumerator PaddleExtensionDuration()
        {
            yield return new WaitForSecondsRealtime(8.0f);
            PlayJingle(paddleShrinkSound);
            paddle.ResetPaddle(basePaddleScaleX, false);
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
                    WhiteFlash.GetOrAdd(extraBall.gameObject).Flash(0.3f);
                }

                PlaySplitEffects(existingBalls[i]);
                return;
            }
        }

        // Explosion burst, white flash, sound and a camera kick where the ball splits into three.
        private void PlaySplitEffects(Ball source)
        {
            BurstEffect.Split(source.transform.position);
            FloatingIcon.Spawn(extraBallsUpgradeIcon, source.transform.position);
            WhiteFlash.GetOrAdd(source.gameObject).Flash(0.3f);
            PlaySound(GetSplitClip());
            if (cameraShake != null)
            {
                cameraShake.AddTrauma(extraBallShakeTrauma, 0.8f);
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
            soundCombo = 0;
            lifeLostFlashEndTime = Time.unscaledTime + lifeLostFlashDuration;
            if (cameraShake != null)
            {
                cameraShake.AddTrauma(lifeLostShakeTrauma);
            }

            if (lives > 0)
            {
                PlayJingle(lifeLostSound);
                gameState = BreakoutGameState.Ready;
                SpawnBall();
            }
            else
            {
                gameState = BreakoutGameState.Lost;
                ResetTemporaryEffects();
                ClearPowerUps();
                PlayMusicJingle(gameOverSound);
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
            // After the reset, so a slow-time pitch drop doesn't bend the fanfare.
            PlayMusicJingle(levelCompleteSound);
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

            ApplySlowAmount(0.0f);
            if (paddle != null)
            {
                paddle.ResetPaddle(basePaddleScaleX);
            }
        }
    }
}
