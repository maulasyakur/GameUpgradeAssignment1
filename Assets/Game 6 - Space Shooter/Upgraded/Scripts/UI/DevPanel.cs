using System.Collections.Generic;
using UnityEngine;

namespace SpaceShooter
{
    /// <summary>
    /// Developer/testing panel (F1 or ` to toggle, or the small DEV button). Built with IMGUI on purpose:
    /// it is a tool, not part of the game's styled UI. Works in both the run and the hangar.
    /// </summary>
    public class DevPanel : MonoBehaviour
    {
        private const float ReferenceHeight = 720f;
        private const float PanelWidth = 300f;

        [SerializeField] private GameConfig config;
        private bool open;
        private Vector2 scroll;
        private string toast = "";
        private float toastTimer;
        private GUIStyle header;

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1) || Input.GetKeyDown(KeyCode.BackQuote)) open = !open;
            if (toastTimer > 0f) toastTimer -= Time.unscaledDeltaTime;
        }

        private void OnGUI()
        {
            float scale = Screen.height / ReferenceHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = ReferenceHeight;
            header ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 14 };

            if (GUI.Button(new Rect(width - 54, height - 34, 46, 26), open ? "X" : "DEV")) open = !open;
            if (toastTimer > 0f) GUI.Label(new Rect(width - PanelWidth - 70, height - 34, PanelWidth, 26), toast);
            if (!open) return;

            var area = new Rect(width - PanelWidth - 10, 10, PanelWidth, height - 52);
            GUI.Box(area, "DEV PANEL  (F1)");
            GUILayout.BeginArea(new Rect(area.x + 8, area.y + 24, area.width - 16, area.height - 32));
            scroll = GUILayout.BeginScrollView(scroll);

            if (RunController.Instance != null) DrawRunTools(RunController.Instance);
            else DrawHangarTools();
            DrawProgressTools();

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawRunTools(RunController run)
        {
            DifficultyDirector director = run.Director;
            PlayerShip player = run.Player;

            GUILayout.Label("SPAWN", header);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Enemy")) director.DevSpawnEnemy();
            if (GUILayout.Button("x5")) for (int i = 0; i < 5; i++) director.DevSpawnEnemy();
            if (GUILayout.Button("Asteroid")) director.DevSpawnAsteroid();
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Elite wave now")) director.DevSpawnEliteWave();
            if (GUILayout.Button("Kill all enemies")) KillAllEnemies();

            GUILayout.Label($"THREAT  {run.Threat:0.0}  (bonus {director.ThreatBonus:+0;-0;0})", header);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("-1")) director.ThreatBonus -= 1f;
            if (GUILayout.Button("+1")) director.ThreatBonus += 1f;
            if (GUILayout.Button("+5")) director.ThreatBonus += 5f;
            GUILayout.EndHorizontal();

            GUILayout.Label($"PLAYER  LV {run.Level}", header);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Level up")) run.DevLevelUp();
            if (GUILayout.Button("+1 reroll")) run.DevAddRerolls(1);
            GUILayout.EndHorizontal();
            if (player != null && !player.IsDead)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Full heal")) player.Health.Heal(player.Health.Max);
                player.GodMode = GUILayout.Toggle(player.GodMode, " God mode");
                GUILayout.EndHorizontal();
                if (GUILayout.Button("Self-destruct")) KillPlayer(player);
            }

            GUILayout.Label("GIVE UPGRADE", header);
            foreach (RunUpgrade u in config.runUpgrades)
            {
                if (u == null) continue;
                int stacks = run.Offers.StacksOf(u);
                int overflow = run.Offers.OverflowCount(u);
                string count = overflow > 0 ? $"{u.maxStacks}/{u.maxStacks} +{overflow}" : $"{stacks}/{u.maxStacks}";
                GUI.enabled = run.Offers.CanOffer(u);
                if (GUILayout.Button($"{u.displayName}  ({count})")) run.DevGiveUpgrade(u);
                GUI.enabled = true;
            }

            GUILayout.Label("STATS", header);
            if (player != null)
            {
                foreach (Stat s in System.Enum.GetValues(typeof(Stat)))
                    GUILayout.Label($"{StatInfo.Label(s)}: {StatInfo.Format(s, player.Stats.Get(s))}");
            }
        }

        private void DrawHangarTools()
        {
            GUILayout.Label("HANGAR", header);
            if (GUILayout.Button("Unlock all modules"))
            {
                foreach (ModuleDefinition m in config.modules)
                    if (m != null && !SaveSystem.Data.ownedModules.Contains(m.id)) SaveSystem.Data.ownedModules.Add(m.id);
                SaveAndReload("All modules unlocked");
            }
            if (GUILayout.Button("Max all upgrades"))
            {
                foreach (ShopItem item in config.shopItems)
                {
                    if (item == null) continue;
                    ShopLevel entry = SaveSystem.Data.shopLevels.Find(s => s.id == item.id);
                    if (entry == null) SaveSystem.Data.shopLevels.Add(entry = new ShopLevel { id = item.id });
                    entry.level = item.maxLevel;
                }
                SaveAndReload("All upgrades maxed");
            }
        }

        private void DrawProgressTools()
        {
            GUILayout.Label($"CREDITS  {SaveSystem.Data.money}", header);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+100")) AddMoney(100);
            if (GUILayout.Button("+1000")) AddMoney(1000);
            if (GUILayout.Button("+10k")) AddMoney(10000);
            GUILayout.EndHorizontal();
        }

        private void AddMoney(int amount)
        {
            SaveSystem.Data.money += amount;
            SaveAndReload($"+{amount} credits");
        }

        private void SaveAndReload(string message)
        {
            SaveSystem.Save();
            ShowToast(message);
            // The hangar rebuilds its UI from the save; nudge it so new numbers show immediately.
            FindAnyObjectByType<HangarUI>()?.Refresh();
        }

        private void ShowToast(string message)
        {
            toast = message;
            toastTimer = 2f;
        }

        private static void KillAllEnemies()
        {
            var targets = new List<Hitbox>(Hitbox.All(Team.Enemy));
            foreach (Hitbox h in targets)
                if (h != null) h.Target?.TakeDamage(new DamageInfo(1_000_000f, h.Position, 1000f));
        }

        private static void KillPlayer(PlayerShip player)
        {
            player.GodMode = false;
            while (!player.IsDead) player.TakeDamageUnblockable();
        }
    }
}
