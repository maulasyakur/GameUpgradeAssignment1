using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceShooter
{
    public enum RunState { Playing, PickingUpgrade, Paused, GameOver }

    public static class SceneNames
    {
        public const string Hangar = "SS_Hangar";
        public const string Game = "SS_Game";
    }

    public struct RunSummary
    {
        public int Score;
        public float Time;
        public int Kills;
        public int Level;
        public float Threat;
        public int MoneyEarned;
        public bool NewHighScore;
    }

    /// <summary>
    /// The run's state machine and bookkeeping: score, time, kills, XP/levels, pausing, upgrade picks and game over.
    /// Gameplay systems report in through <see cref="GameEvents"/>; the UI only displays what this exposes.
    /// Runs first in the scene so global state (time scale, events, screen bounds) is reset before anything else wakes.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class RunController : MonoBehaviour
    {
        private const int CardsPerOffer = 3;

        public static RunController Instance { get; private set; }

        public RunState State { get; private set; } = RunState.Playing;
        public bool IsPlaying => State == RunState.Playing;
        public float Elapsed { get; private set; }
        public int Kills { get; private set; }
        public int Score { get; private set; }
        public int Level { get; private set; } = 1;
        public int Xp { get; private set; }
        public int XpToNext { get; private set; }
        public int RerollsLeft { get; private set; }
        public float Threat => director != null ? director.Threat : 1f;
        public DifficultyDirector Director => director;
        public PlayerShip Player => player;
        public UpgradeOfferService Offers { get; private set; }

        [SerializeField] private GameConfig config;
        [SerializeField] private PlayerShip player;
        [SerializeField] private DifficultyDirector director;
        [SerializeField] private RunUI ui;

        private EconomySettings economy;
        private List<RunUpgrade> currentOffer;
        private float survivalPoints;
        private int pendingPicks;
        private Coroutine hitStop;

        private void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            GameEvents.Clear();
            Hitbox.ClearAll();
            ScreenBounds.Refresh(Camera.main);
            economy = config.economy;
            Offers = new UpgradeOfferService(config);
        }

        private void Start()
        {
            XpToNext = economy.XpForLevel(1);
            RerollsLeft = player.Stats.GetInt(Stat.Rerolls);
            if (player.HeadStart) pendingPicks = 1;

            GameEvents.EnemyKilled += OnEnemyKilled;
            GameEvents.PlayerHit += OnPlayerHit;
            GameEvents.PlayerDied += OnPlayerDied;
            SetPlaying();
        }

        private void OnDestroy()
        {
            GameEvents.EnemyKilled -= OnEnemyKilled;
            GameEvents.PlayerHit -= OnPlayerHit;
            GameEvents.PlayerDied -= OnPlayerDied;
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P))
            {
                if (State == RunState.Playing) Pause();
                else if (State == RunState.Paused) Resume();
            }

            if (!IsPlaying) return;

            float dt = Time.deltaTime;
            Elapsed += dt;
            survivalPoints += dt * economy.survivalPointsPerSecond;
            int whole = Mathf.FloorToInt(survivalPoints);
            Score += whole;
            survivalPoints -= whole;

            if (pendingPicks > 0) OpenPicker();
        }

        // ---------------------------------------------------------------- combat events

        private void OnEnemyKilled(Enemy e)
        {
            EnemyBlueprint bp = e.Blueprint;
            Kills++;
            Score += bp.ScoreValue;
            Vector2 pos = e.transform.position;
            XpOrbSystem.Instance?.Drop(pos, bp.XpValue);

            float size = bp.IsElite ? 3f : bp.IsMini ? 0.6f : Mathf.Max(0.8f, bp.Scale);
            Effects.Instance?.Explosion(pos, size, TierColor(bp));
            AudioManager.Instance?.PlayExplosion(bp.IsElite);
            CameraShake.Instance?.Add(bp.IsElite ? 0.8f : 0.12f);
            if (bp.IsElite) DoHitStop(0.12f);
        }

        private static Color TierColor(EnemyBlueprint bp)
        {
            if (bp.IsAsteroid) return new Color(0.7f, 0.6f, 0.5f);
            if (bp.IsElite) return new Color(0.8f, 0.4f, 1f);
            switch (bp.Tier)
            {
                case 1: return new Color(0.4f, 1f, 0.4f);
                case 2: return new Color(0.4f, 0.7f, 1f);
                default: return new Color(1f, 0.4f, 0.3f);
            }
        }

        private void OnPlayerHit()
        {
            CameraShake.Instance?.Add(0.55f);
            AudioManager.Instance?.Play(config.sfxHurt, 0.8f);
            ui.FlashDamage();
        }

        private void OnPlayerDied()
        {
            if (State == RunState.GameOver) return;
            State = RunState.GameOver;
            StartCoroutine(GameOverRoutine());
        }

        private IEnumerator GameOverRoutine()
        {
            AudioManager.Instance?.Play(config.sfxLose, 1f, 0f);
            CameraShake.Instance?.Add(1f);
            Time.timeScale = 0.3f;
            yield return new WaitForSecondsRealtime(1.6f);
            Time.timeScale = 0f;

            int earned = MetaProgression.CompleteRun(Score, Elapsed, Player.Stats.Get(Stat.MoneyMultiplier), economy, out bool newHigh);
            ui.ShowGameOver(new RunSummary
            {
                Score = Score,
                Time = Elapsed,
                Kills = Kills,
                Level = Level,
                Threat = Threat,
                MoneyEarned = earned,
                NewHighScore = newHigh,
            });
        }

        private void DoHitStop(float seconds)
        {
            if (hitStop != null) StopCoroutine(hitStop);
            hitStop = StartCoroutine(HitStopRoutine(seconds));
        }

        private IEnumerator HitStopRoutine(float seconds)
        {
            Time.timeScale = 0.05f;
            yield return new WaitForSecondsRealtime(seconds);
            if (IsPlaying) Time.timeScale = 1f;
            hitStop = null;
        }

        // ---------------------------------------------------------------- XP & upgrades

        public void AddXp(int amount)
        {
            if (State == RunState.GameOver) return;
            Xp += amount;
            while (Xp >= XpToNext)
            {
                Xp -= XpToNext;
                Level++;
                XpToNext = economy.XpForLevel(Level);
                pendingPicks++;
                GameEvents.RaiseLevelUp(Level);
            }
        }

        private void OpenPicker()
        {
            currentOffer = Offers.Roll(CardsPerOffer);
            if (currentOffer.Count == 0)
            {
                pendingPicks = 0; // everything maxed out
                return;
            }
            State = RunState.PickingUpgrade;
            Time.timeScale = 0f;
            AudioManager.Instance?.Play(config.sfxLevelUp, 0.8f, 0f);
            ui.ShowPicker(currentOffer, Offers, RerollsLeft, Level);
        }

        public void ChooseUpgrade(RunUpgrade upgrade)
        {
            if (State != RunState.PickingUpgrade || upgrade == null) return;
            Offers.Apply(upgrade, Player);
            pendingPicks = Mathf.Max(0, pendingPicks - 1);
            ui.HidePicker();
            if (pendingPicks > 0) OpenPicker();
            else SetPlaying();
        }

        public void ChooseOffer(int index)
        {
            if (currentOffer != null && index >= 0 && index < currentOffer.Count) ChooseUpgrade(currentOffer[index]);
        }

        public void Reroll()
        {
            if (State != RunState.PickingUpgrade || RerollsLeft <= 0) return;
            RerollsLeft--;
            currentOffer = Offers.Roll(CardsPerOffer);
            ui.ShowPicker(currentOffer, Offers, RerollsLeft, Level);
        }

        // ---------------------------------------------------------------- dev panel hooks

        public void DevLevelUp() => AddXp(Mathf.Max(1, XpToNext - Xp));

        /// <summary>Applies an upgrade directly, without the card screen.</summary>
        public void DevGiveUpgrade(RunUpgrade upgrade)
        {
            if (upgrade == null || State == RunState.GameOver) return;
            if (Offers.StacksOf(upgrade) >= upgrade.maxStacks) return;
            Offers.Apply(upgrade, Player);
        }

        public void DevAddRerolls(int amount) => RerollsLeft += amount;

        // ---------------------------------------------------------------- flow

        public void Pause()
        {
            if (State != RunState.Playing) return;
            State = RunState.Paused;
            Time.timeScale = 0f;
            ui.ShowPause(true);
        }

        public void Resume()
        {
            if (State != RunState.Paused) return;
            ui.ShowPause(false);
            SetPlaying();
        }

        private void SetPlaying()
        {
            State = RunState.Playing;
            Time.timeScale = 1f;
        }

        public void Restart()
        {
            BankIfAbandoned();
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneNames.Game);
        }

        public void GoToHangar()
        {
            BankIfAbandoned();
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneNames.Hangar);
        }

        /// <summary>Quitting from the pause menu still pays out, so leaving never feels like lost progress.</summary>
        private void BankIfAbandoned()
        {
            if (State == RunState.GameOver) return;
            State = RunState.GameOver;
            MetaProgression.CompleteRun(Score, Elapsed, Player.Stats.Get(Stat.MoneyMultiplier), economy, out _);
        }
    }
}
