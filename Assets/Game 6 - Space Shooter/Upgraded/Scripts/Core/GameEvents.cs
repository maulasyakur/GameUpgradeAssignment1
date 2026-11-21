using System;

namespace SpaceShooter
{
    /// <summary>
    /// Run-wide events so systems (score, XP, audio, camera shake, UI) stay decoupled.
    /// Cleared on every scene start so destroyed listeners can't leak between runs.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<Enemy> EnemyKilled;
        public static event Action PlayerHit;
        public static event Action PlayerDied;
        public static event Action<int> LevelUp;
        public static event Action EliteWarning;
        public static event Action EliteWaveCleared;

        public static void RaiseEnemyKilled(Enemy e) => EnemyKilled?.Invoke(e);
        public static void RaisePlayerHit() => PlayerHit?.Invoke();
        public static void RaisePlayerDied() => PlayerDied?.Invoke();
        public static void RaiseLevelUp(int level) => LevelUp?.Invoke(level);
        public static void RaiseEliteWarning() => EliteWarning?.Invoke();
        public static void RaiseEliteWaveCleared() => EliteWaveCleared?.Invoke();

        public static void Clear()
        {
            EnemyKilled = null;
            PlayerHit = null;
            PlayerDied = null;
            LevelUp = null;
            EliteWarning = null;
            EliteWaveCleared = null;
        }
    }
}
