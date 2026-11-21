using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceShooter.EditorTools
{
    /// <summary>
    /// One-click setup for the upgraded Space Shooter: sprite import settings, generated UI sprite, default data
    /// assets, the GameConfig, both scenes and Build Settings. Safe to re-run: existing data assets are kept so
    /// Inspector tuning is never overwritten (use "Reset Data To Defaults" to regenerate them).
    /// </summary>
    public static class SpaceShooterSetup
    {
        private const string Root = "Assets/Game 6 - Space Shooter/Upgraded";
        private const string Kenney = "Assets/Game 6 - Space Shooter/Kenney Space Shooter Assets";
        private const string DataDir = Root + "/Data";
        private const string ScenesDir = Root + "/Scenes";
        private const string ArtDir = Root + "/Art";
        private const string ConfigPath = Root + "/Resources/" + GameConfig.ResourcePath + ".asset";
        private const string PanelPath = ArtDir + "/panel.png";

        [MenuItem("Tools/Space Shooter/Build Everything")]
        public static void BuildEverything()
        {
            try
            {
                EnsureFolders();
                ConfigureKenneyImports();
                CreatePanelSprite();
                GameConfig config = BuildConfig();
                AssetDatabase.SaveAssets();
                BuildScenes(false);
                RegisterScenes();
                AssetDatabase.SaveAssets();
                Debug.Log($"[SpaceShooter] Build Everything finished. Config: {ConfigPath}. Open {ScenesDir}/SS_Hangar.unity and press Play.");
                Selection.activeObject = config;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SpaceShooter] Setup failed: {e}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        [MenuItem("Tools/Space Shooter/Reset Data To Defaults")]
        public static void ResetData()
        {
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog("Reset Space Shooter data?",
                    "This deletes all enemy parts, upgrades, shop items and modules in Upgraded/Data and recreates the defaults.",
                    "Reset", "Cancel")) return;
            AssetDatabase.DeleteAsset(DataDir);
            BuildEverything();
        }

        [MenuItem("Tools/Space Shooter/Open Hangar Scene")]
        public static void OpenHangar() => EditorSceneManager.OpenScene(HangarScene);

        [MenuItem("Tools/Space Shooter/Delete Save File")]
        public static void DeleteSave()
        {
            if (File.Exists(SaveSystem.FilePath)) File.Delete(SaveSystem.FilePath);
            SaveSystem.Load();
            Debug.Log("[SpaceShooter] Save file deleted.");
        }

        // ---------------------------------------------------------------- folders & imports

        private static void EnsureFolders()
        {
            foreach (string dir in new[]
                     {
                         ArtDir, ScenesDir, Root + "/Resources", DataDir, DataDir + "/EnemyParts", DataDir + "/RunUpgrades",
                         DataDir + "/ShopItems", DataDir + "/Modules"
                     })
            {
                if (AssetDatabase.IsValidFolder(dir)) continue;
                string parent = Path.GetDirectoryName(dir).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, Path.GetFileName(dir));
            }
        }

        private static void ConfigureKenneyImports()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { Kenney });
            var changed = new List<TextureImporter>();
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                if (path.Contains("/Spritesheet/") || path.Contains("/Vector/")) continue;
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                bool isBackground = path.Contains("/Backgrounds/");
                bool isButton = Path.GetFileName(path).StartsWith("button");
                Vector4 border = isButton ? new Vector4(12, 12, 12, 12) : Vector4.zero;

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                bool needs = importer.textureType != TextureImporterType.Sprite ||
                             importer.spriteImportMode != SpriteImportMode.Single ||
                             importer.mipmapEnabled ||
                             importer.textureCompression != TextureImporterCompression.Uncompressed ||
                             importer.spriteBorder != border ||
                             (isBackground && (settings.spriteMeshType != SpriteMeshType.FullRect || importer.wrapMode != TextureWrapMode.Repeat));
                if (!needs) continue;

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.filterMode = FilterMode.Bilinear;
                importer.spritePixelsPerUnit = 100;
                importer.spriteBorder = border;
                if (isBackground)
                {
                    importer.ReadTextureSettings(settings);
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    importer.SetTextureSettings(settings);
                    importer.wrapMode = TextureWrapMode.Repeat;
                }
                changed.Add(importer);
            }

            if (changed.Count == 0) return;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (TextureImporter importer in changed) importer.SaveAndReimport();
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            Debug.Log($"[SpaceShooter] Re-imported {changed.Count} Kenney textures as sprites.");
        }

        /// <summary>Kenney's pack has no panel graphic, so we draw a rounded rectangle for 9-sliced UI panels.</summary>
        private static void CreatePanelSprite()
        {
            if (!File.Exists(PanelPath))
            {
                const int size = 48;
                const float radius = 12f;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
                    float dy = Mathf.Max(0f, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                    bool edge = dist > radius - 2.5f || x < 2 || y < 2 || x > size - 3 || y > size - 3;
                    float shade = edge ? 1f : 0.82f;
                    tex.SetPixel(x, y, new Color(shade, shade, shade, alpha));
                }
                File.WriteAllBytes(PanelPath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(PanelPath);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(PanelPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.spriteBorder = new Vector4(16, 16, 16, 16);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        // ---------------------------------------------------------------- asset helpers

        private static Sprite S(string relative)
        {
            string path = $"{Kenney}/{relative}";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) Debug.LogWarning($"[SpaceShooter] Sprite not found: {path}");
            return sprite;
        }

        private static Sprite[] Seq(string format, int from, int to)
        {
            var list = new List<Sprite>();
            for (int i = from; i <= to; i++) list.Add(S(string.Format(format, i)));
            return list.ToArray();
        }

        private static AudioClip A(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Kenney}/Bonus/{file}");

        /// <summary>Loads the asset if it already exists (keeping user tuning), otherwise creates it with defaults.</summary>
        private static T Asset<T>(string folder, string name, Action<T> fill) where T : ScriptableObject
        {
            string path = string.IsNullOrEmpty(folder) ? $"{DataDir}/{name}.asset" : $"{DataDir}/{folder}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            var asset = ScriptableObject.CreateInstance<T>();
            fill(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static StatModifier Flat(Stat s, float v) => new StatModifier(s, v);
        private static StatModifier Pct(Stat s, float v) => new StatModifier(s, 0f, v);

        // ---------------------------------------------------------------- data

        private static GameConfig BuildConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            bool isNew = config == null;
            if (isNew) config = ScriptableObject.CreateInstance<GameConfig>();

            config.difficulty = Asset<DifficultySettings>("", "DifficultySettings", d => { });
            config.economy = Asset<EconomySettings>("", "EconomySettings", e => { });
            if (isNew || config.playerBaseStats.Count == 0)
            {
                config.playerBaseStats = new List<StatModifier>
                {
                    Flat(Stat.MaxHealth, 3), Flat(Stat.Damage, 2), Flat(Stat.FireRate, 5), Flat(Stat.MoveSpeed, 9),
                    Flat(Stat.ProjectileCount, 1), Flat(Stat.Pierce, 0), Flat(Stat.ArmorPenetration, 0), Flat(Stat.CritChance, 0.05f),
                    Flat(Stat.PickupRadius, 2), Flat(Stat.ShieldCharges, 0), Flat(Stat.MoneyMultiplier, 1), Flat(Stat.Rerolls, 0),
                };
            }

            BuildEnemyParts(config);
            BuildRunUpgrades(config);
            BuildShop(config);
            BuildModules(config);
            AssignSprites(config);

            if (isNew) AssetDatabase.CreateAsset(config, ConfigPath);
            EditorUtility.SetDirty(config);
            return config;
        }

        private static void BuildEnemyParts(GameConfig c)
        {
            const string f = "EnemyParts";
            c.hulls = new List<HullPart>
            {
                Asset<HullPart>(f, "Hull_Scout", h => { h.displayName = "Scout"; h.tier = 1; h.cost = 1f; h.maxHealth = 4f; h.scale = 0.75f; h.radius = 0.42f; h.spriteShapes = new[] { 1, 2 }; h.speedMultiplier = 1.1f; }),
                Asset<HullPart>(f, "Hull_Fighter", h => { h.displayName = "Fighter"; h.tier = 2; h.cost = 2.5f; h.maxHealth = 9f; h.scale = 0.85f; h.radius = 0.45f; h.spriteShapes = new[] { 3, 4 }; h.speedMultiplier = 1f; }),
                Asset<HullPart>(f, "Hull_Heavy", h => { h.displayName = "Heavy"; h.tier = 3; h.cost = 4.5f; h.maxHealth = 20f; h.scale = 1f; h.radius = 0.5f; h.spriteShapes = new[] { 5 }; h.speedMultiplier = 0.75f; }),
            };
            c.armors = new List<ArmorPart>
            {
                Asset<ArmorPart>(f, "Armor_Light", a => { a.displayName = "Light Plating"; a.tier = 2; a.cost = 2f; a.armor = 50f; a.outlineColor = new Color(0.72f, 0.78f, 0.85f); a.outlineThickness = 0.1f; }),
                Asset<ArmorPart>(f, "Armor_Heavy", a => { a.displayName = "Heavy Plating"; a.tier = 3; a.cost = 4f; a.armor = 150f; a.outlineColor = new Color(1f, 0.75f, 0.3f); a.outlineThickness = 0.16f; }),
            };
            c.weapons = new List<WeaponPart>
            {
                Asset<WeaponPart>(f, "Weapon_Unarmed", w => { w.displayName = "Rammer (unarmed)"; w.tier = 1; w.cost = 0f; w.pattern = WeaponPattern.None; w.gunSprite = -1; }),
                Asset<WeaponPart>(f, "Weapon_Blaster", w => { w.displayName = "Blaster"; w.tier = 1; w.cost = 1f; w.pattern = WeaponPattern.Straight; w.fireInterval = 2.2f; w.bulletSpeed = 6f; w.gunSprite = 0; }),
                Asset<WeaponPart>(f, "Weapon_Tracker", w => { w.displayName = "Tracker"; w.tier = 2; w.cost = 2f; w.pattern = WeaponPattern.Aimed; w.fireInterval = 2f; w.bulletSpeed = 7f; w.gunSprite = 4; }),
                Asset<WeaponPart>(f, "Weapon_Scatter", w => { w.displayName = "Scatter"; w.tier = 2; w.cost = 2.5f; w.pattern = WeaponPattern.Spread; w.bulletCount = 3; w.spreadAngle = 40f; w.fireInterval = 2.6f; w.bulletSpeed = 5.5f; w.gunSprite = 6; }),
                Asset<WeaponPart>(f, "Weapon_Burst", w => { w.displayName = "Burst Cannon"; w.tier = 3; w.cost = 3.5f; w.pattern = WeaponPattern.Burst; w.bulletCount = 4; w.burstGap = 0.1f; w.fireInterval = 3f; w.bulletSpeed = 8f; w.gunSprite = 8; }),
            };
            c.movements = new List<MovementPart>
            {
                Asset<MovementPart>(f, "Move_Straight", m => { m.displayName = "Straight"; m.tier = 1; m.cost = 0f; m.pattern = MovementPattern.Straight; m.speed = 2.6f; }),
                Asset<MovementPart>(f, "Move_ZigZag", m => { m.displayName = "Zig-Zag"; m.tier = 1; m.cost = 0.5f; m.pattern = MovementPattern.ZigZag; m.speed = 2.2f; m.amplitude = 2.5f; }),
                Asset<MovementPart>(f, "Move_Sine", m => { m.displayName = "Sine Wave"; m.tier = 2; m.cost = 1f; m.pattern = MovementPattern.Sine; m.speed = 2f; m.amplitude = 2.2f; m.frequency = 1.6f; }),
                Asset<MovementPart>(f, "Move_Dive", m => { m.displayName = "Diver"; m.tier = 2; m.cost = 1.5f; m.pattern = MovementPattern.Dive; m.speed = 2.6f; }),
                Asset<MovementPart>(f, "Move_HoverStrafe", m => { m.displayName = "Hover & Strafe"; m.tier = 3; m.cost = 2f; m.pattern = MovementPattern.HoverStrafe; m.speed = 2.2f; m.amplitude = 3f; }),
            };
            c.specials = new List<SpecialPart>
            {
                Asset<SpecialPart>(f, "Special_Splitter", s => { s.displayName = "Splitter"; s.tier = 2; s.cost = 2f; s.type = SpecialType.Splitter; s.count = 2; }),
                Asset<SpecialPart>(f, "Special_Carrier", s => { s.displayName = "Carrier"; s.tier = 3; s.cost = 3.5f; s.type = SpecialType.Carrier; s.count = 2; s.interval = 4.5f; }),
            };
        }

        private static void BuildRunUpgrades(GameConfig c)
        {
            const string f = "RunUpgrades";
            RunUpgrade U(string name, string title, string desc, string icon, Rarity rarity, int max, params StatModifier[] mods) =>
                Asset<RunUpgrade>(f, name, u =>
                {
                    u.displayName = title; u.description = desc; u.icon = S(icon); u.rarity = rarity; u.maxStacks = max;
                    u.modifiers = mods.ToList();
                    DefaultOverflow(u, name);
                });

            c.runUpgrades = new List<RunUpgrade>
            {
                U("Up_Damage", "Overcharged Lasers", "+20% damage.", "PNG/Power-ups/powerupRed_bolt.png", Rarity.Common, 5, Pct(Stat.Damage, 0.2f)),
                U("Up_FireRate", "Rapid Fire", "+15% fire rate.", "PNG/Power-ups/powerupBlue_bolt.png", Rarity.Common, 5, Pct(Stat.FireRate, 0.15f)),
                U("Up_Speed", "Afterburners", "+12% move speed.", "PNG/Power-ups/powerupGreen_bolt.png", Rarity.Common, 3, Pct(Stat.MoveSpeed, 0.12f)),
                U("Up_Crit", "Targeting Optics", "+8% chance for double-damage crits.", "PNG/Power-ups/star_gold.png", Rarity.Common, 5, Flat(Stat.CritChance, 0.08f)),
                U("Up_Magnet", "Tractor Beam", "Pick up XP from much farther away.", "PNG/Power-ups/things_silver.png", Rarity.Common, 3, Flat(Stat.PickupRadius, 1.2f)),
                Asset<RunUpgrade>(f, "Up_Hull", u =>
                {
                    u.displayName = "Hull Repair"; u.description = "+1 max HP and repair 1 HP."; u.icon = S("PNG/Power-ups/pill_red.png");
                    u.rarity = Rarity.Common; u.maxStacks = 4; u.modifiers = new List<StatModifier> { Flat(Stat.MaxHealth, 1) }; u.heal = 1f;
                    DefaultOverflow(u, "Up_Hull");
                }),
                U("Up_Multishot", "Multishot", "+1 laser in a wider fan. Damage is shared across the lasers: best up close.", "PNG/Power-ups/things_gold.png", Rarity.Rare, 3, Flat(Stat.ProjectileCount, 1)),
                U("Up_Pierce", "Piercing Rounds", "Lasers fly through +1 more enemy.", "PNG/Power-ups/star_silver.png", Rarity.Rare, 3, Flat(Stat.Pierce, 1)),
                U("Up_ArmorBreak", "Armor Breaker", "Ignore 10% of enemy armor.", "PNG/Power-ups/bolt_bronze.png", Rarity.Rare, 3, Flat(Stat.ArmorPenetration, 0.1f)),
                U("Up_Shield", "Shield Cell", "+1 shield charge. Blocks a hit, recharges over time.", "PNG/Power-ups/powerupBlue_shield.png", Rarity.Rare, 3, Flat(Stat.ShieldCharges, 1)),
                Asset<RunUpgrade>(f, "Up_Homing", u =>
                {
                    u.displayName = "Homing Missiles"; u.description = "Launch seeking missiles that crack armor. Stacks fire faster.";
                    u.icon = S("PNG/Power-ups/powerupRed_star.png"); u.rarity = Rarity.Epic; u.maxStacks = 3; u.effect = UpgradeEffect.HomingMissiles;
                    DefaultOverflow(u, "Up_Homing");
                }),
                U("Up_GlassCannon", "Glass Cannon", "+45% damage, but -1 max HP.", "PNG/Power-ups/powerupYellow_star.png", Rarity.Epic, 1,
                    Pct(Stat.Damage, 0.45f), Flat(Stat.MaxHealth, -1)),
            };
        }

        /// <summary>
        /// Repeatable bonuses for maxed cards. Left off on purpose: Speed (controls break), Crit and Armor Breaker
        /// (hard caps), Multishot (fan would cover the screen), Shield (immortality) and Glass Cannon.
        /// </summary>
        private static void DefaultOverflow(RunUpgrade u, string name)
        {
            switch (name)
            {
                case "Up_Damage": u.overflowModifiers = new List<StatModifier> { Pct(Stat.Damage, 0.08f) }; break;
                case "Up_FireRate": u.overflowModifiers = new List<StatModifier> { Pct(Stat.FireRate, 0.06f) }; break;
                case "Up_Magnet": u.overflowModifiers = new List<StatModifier> { Flat(Stat.PickupRadius, 0.5f) }; break;
                case "Up_Pierce": u.overflowModifiers = new List<StatModifier> { Flat(Stat.Pierce, 1) }; break;
                case "Up_Hull": u.overflowHeal = 1f; break;
                case "Up_Homing": u.overflowRepeatsEffect = true; break;
            }
        }

        private static void BuildShop(GameConfig c)
        {
            const string f = "ShopItems";
            ShopItem I(string id, string title, string desc, string icon, int levels, int cost, ShopEffect effect, params StatModifier[] mods) =>
                Asset<ShopItem>(f, "Shop_" + id, s =>
                {
                    s.id = id; s.displayName = title; s.description = desc; s.icon = S(icon); s.maxLevel = levels; s.baseCost = cost;
                    s.costGrowth = 2f; s.effect = effect; s.perLevel = mods.ToList();
                });

            c.shopItems = new List<ShopItem>
            {
                I("hull_plating", "Hull Plating", "+1 max HP per level.", "PNG/Power-ups/shield_bronze.png", 3, 60, ShopEffect.None, Flat(Stat.MaxHealth, 1)),
                I("weapon_calibration", "Weapon Calibration", "+10% damage per level.", "PNG/Power-ups/bolt_gold.png", 5, 50, ShopEffect.None, Pct(Stat.Damage, 0.1f)),
                I("armor_piercing", "Armor Piercing", "Permanently ignore 10% of enemy armor per level.", "PNG/Power-ups/bold_silver.png", 3, 120, ShopEffect.None, Flat(Stat.ArmorPenetration, 0.1f)),
                I("thrusters", "Thrusters", "+8% move speed per level.", "PNG/Power-ups/powerupGreen_star.png", 3, 50, ShopEffect.None, Pct(Stat.MoveSpeed, 0.08f)),
                I("salvage", "Salvage Drones", "+15% credits from every run per level.", "PNG/Power-ups/things_bronze.png", 5, 80, ShopEffect.None, Pct(Stat.MoneyMultiplier, 0.15f)),
                I("reroll", "Tactical Reroll", "+1 upgrade-card reroll per run per level.", "PNG/Power-ups/star_bronze.png", 2, 150, ShopEffect.None, Flat(Stat.Rerolls, 1)),
                I("head_start", "Head Start", "Pick a free upgrade when the run begins.", "PNG/Power-ups/powerupYellow_bolt.png", 1, 400, ShopEffect.HeadStart),
            };
        }

        private static void BuildModules(GameConfig c)
        {
            const string f = "Modules";
            ModuleDefinition M(string id, string title, string desc, string icon, int cost, ModuleBehaviour behaviour, params StatModifier[] mods) =>
                Asset<ModuleDefinition>(f, "Module_" + id, m =>
                {
                    m.id = id; m.displayName = title; m.description = desc; m.icon = S(icon); m.cost = cost; m.behaviour = behaviour;
                    m.modifiers = mods.ToList();
                });

            c.modules = new List<ModuleDefinition>
            {
                M("magnet_core", "Magnet Core", "Huge XP pickup radius.", "PNG/Power-ups/things_gold.png", 500, ModuleBehaviour.None, Flat(Stat.PickupRadius, 2.5f)),
                M("wingman", "Wingman Drone", "A drone flies beside you and fires on its own.", "PNG/ufoBlue.png", 600, ModuleBehaviour.WingmanDrone),
                M("side_cannons", "Side Cannons", "Wing guns fire diagonal shots.", "PNG/Parts/gun02.png", 700, ModuleBehaviour.SideCannons),
                M("deflector", "Deflector", "Blocks one hit, recharges in 20 s.", "PNG/Power-ups/shield_gold.png", 900, ModuleBehaviour.Deflector),
                M("overcharger", "Overcharger", "+30% fire rate, but -1 max HP.", "PNG/Effects/fire03.png", 1000, ModuleBehaviour.Overcharger,
                    Pct(Stat.FireRate, 0.3f), Flat(Stat.MaxHealth, -1)),
            };
        }

        private static void AssignSprites(GameConfig c)
        {
            c.playerShip = S("PNG/playerShip1_blue.png");
            c.playerDamage = Seq("PNG/Damage/playerShip1_damage{0}.png", 1, 3);
            c.drone = S("PNG/ufoBlue.png");
            c.missile = S("PNG/Lasers/laserRed06.png");
            c.engineFlame = S("PNG/Effects/fire03.png");

            c.enemyGreen = Seq("PNG/Enemies/enemyGreen{0}.png", 1, 5);
            c.enemyBlue = Seq("PNG/Enemies/enemyBlue{0}.png", 1, 5);
            c.enemyRed = Seq("PNG/Enemies/enemyRed{0}.png", 1, 5);
            c.enemyBlack = Seq("PNG/Enemies/enemyBlack{0}.png", 1, 5);
            c.guns = Seq("PNG/Parts/gun{0:00}.png", 0, 10);
            c.meteors = new[]
            {
                S("PNG/Meteors/meteorBrown_big1.png"), S("PNG/Meteors/meteorBrown_big3.png"), S("PNG/Meteors/meteorBrown_med1.png"),
                S("PNG/Meteors/meteorGrey_big2.png"), S("PNG/Meteors/meteorGrey_big4.png"), S("PNG/Meteors/meteorGrey_med2.png"),
            };

            c.playerLaser = S("PNG/Lasers/laserBlue01.png");
            c.enemyLaser = S("PNG/Lasers/laserRed02.png");
            c.enemyLaserHeavy = S("PNG/Lasers/laserRed16.png");
            c.impact = S("PNG/Lasers/laserBlue08.png");
            c.sparks = Seq("PNG/Effects/star{0}.png", 1, 3);
            c.shieldBubble = S("PNG/Effects/shield1.png");
            c.deflectorBubble = S("PNG/Effects/shield3.png");
            c.xpOrb = S("PNG/Power-ups/star_bronze.png");
            c.xpOrbBig = S("PNG/Power-ups/star_gold.png");
            c.backgrounds = new[] { S("Backgrounds/darkPurple.png"), S("Backgrounds/purple.png"), S("Backgrounds/blue.png") };
            c.star = S("PNG/Effects/star1.png");

            c.font = AssetDatabase.LoadAssetAtPath<Font>($"{Kenney}/Bonus/kenvector_future.ttf");
            c.fontThin = AssetDatabase.LoadAssetAtPath<Font>($"{Kenney}/Bonus/kenvector_future_thin.ttf");
            c.buttonBlue = S("PNG/UI/buttonBlue.png");
            c.buttonGreen = S("PNG/UI/buttonGreen.png");
            c.buttonRed = S("PNG/UI/buttonRed.png");
            c.buttonYellow = S("PNG/UI/buttonYellow.png");
            c.panel = AssetDatabase.LoadAssetAtPath<Sprite>(PanelPath);
            c.lifeIcon = S("PNG/UI/playerLife1_blue.png");

            c.sfxPlayerLaser = A("sfx_laser1.ogg");
            c.sfxEnemyLaser = A("sfx_laser2.ogg");
            c.sfxLevelUp = A("sfx_twoTone.ogg");
            c.sfxShieldUp = A("sfx_shieldUp.ogg");
            c.sfxShieldDown = A("sfx_shieldDown.ogg");
            c.sfxLose = A("sfx_lose.ogg");
            c.sfxHurt = A("sfx_zap.ogg");
        }

        // ---------------------------------------------------------------- scenes

        private const string GameScene = ScenesDir + "/SS_Game.unity";
        private const string HangarScene = ScenesDir + "/SS_Hangar.unity";

        [MenuItem("Tools/Space Shooter/Rebuild Scenes")]
        public static void RebuildScenes()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            if (config == null)
            {
                BuildEverything();
                return;
            }
            BuildScenes(true);
        }

        /// <summary>
        /// Places every system as a real scene object with its references wired, so the whole setup is visible and
        /// editable in the Hierarchy/Inspector. Existing scenes are kept unless forced (or still in the old
        /// bootstrap format) so manual scene edits survive a re-run.
        /// </summary>
        private static void BuildScenes(bool force)
        {
            bool buildGame = force || NeedsRebuild(GameScene);
            bool buildHangar = force || NeedsRebuild(HangarScene);
            if (!buildGame && !buildHangar) return;

            // A scene can't be overwritten while it is open, so step out to an empty scene first.
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            if (buildGame) SaveNewScene(GameScene, PopulateGameScene);
            if (buildHangar) SaveNewScene(HangarScene, PopulateHangarScene);

            if (!Application.isBatchMode) EditorSceneManager.OpenScene(HangarScene);
        }

        /// <summary>Rebuild missing scenes, old bootstrap-format scenes, and scenes with an unwired config.</summary>
        private static bool NeedsRebuild(string path)
        {
            if (!File.Exists(path)) return true;
            string text = File.ReadAllText(path);
            return text.Contains("m_Name: Bootstrap") || text.Contains("config: {fileID: 0}");
        }

        private static void SaveNewScene(string path, Action<Scene, GameConfig> populate)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Opening a new scene unloads assets nothing in the scene uses yet, which invalidates any GameConfig
            // reference held from before. Load it fresh so the scene objects get a live reference to wire.
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            if (config == null) throw new InvalidOperationException($"GameConfig missing at {ConfigPath}.");
            populate(scene, config);
            EditorSceneManager.SaveScene(scene, path);
        }

        private static void PopulateGameScene(Scene scene, GameConfig config)
        {
            Camera cam = CreateCamera(scene);
            cam.gameObject.AddComponent<CameraShake>();
            CreateEventSystem(scene);

            Add<ScrollingBackground>(scene, "Background", config);
            Add<ProjectileSystem>(scene, "Projectiles", null);
            Add<Effects>(scene, "Effects", config);
            Add<AudioManager>(scene, "Audio", config);
            Add<XpOrbSystem>(scene, "XpOrbs", config);
            var factory = Add<EnemyFactory>(scene, "Enemies", config);

            var player = Add<PlayerShip>(scene, "Player", config);
            player.gameObject.AddComponent<PlayerWeapon>();
            player.gameObject.AddComponent<ShieldGenerator>();

            var run = Add<RunController>(scene, "Run", config);
            var director = Add<DifficultyDirector>(scene, "Director", config);
            var ui = Add<RunUI>(scene, "UI", config);
            Add<DevPanel>(scene, "DevPanel", config);

            Wire(run, "player", player);
            Wire(run, "director", director);
            Wire(run, "ui", ui);
            Wire(director, "factory", factory);
            Wire(director, "run", run);
            Wire(ui, "run", run);
        }

        private static void PopulateHangarScene(Scene scene, GameConfig config)
        {
            CreateCamera(scene);
            CreateEventSystem(scene);
            Add<AudioManager>(scene, "Audio", config);
            Add<HangarUI>(scene, "UI", config);
            Add<DevPanel>(scene, "DevPanel", config);
        }

        private static Camera CreateCamera(Scene scene)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            SceneManager.MoveGameObjectToScene(go, scene);
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 8f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.02f, 0.08f);
            go.transform.position = new Vector3(0f, 0f, -10f);
            go.AddComponent<AudioListener>();
            return cam;
        }

        private static void CreateEventSystem(Scene scene)
        {
            var go = new GameObject("EventSystem");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<UnityEngine.EventSystems.EventSystem>();
            go.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        /// <summary>Creates a scene object with the component and assigns its serialized "config" field.</summary>
        private static T Add<T>(Scene scene, string name, GameConfig config) where T : Component
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            T component = go.AddComponent<T>();
            if (config != null) Wire(component, "config", config);
            return component;
        }

        /// <summary>Sets a private [SerializeField] reference, exactly as dragging it in the Inspector would.</summary>
        private static void Wire(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty property = so.FindProperty(field);
            if (property == null) throw new InvalidOperationException($"{target.GetType().Name} has no serialized field '{field}'.");
            if (value == null) throw new InvalidOperationException($"Tried to wire {target.GetType().Name}.{field} to a missing object.");
            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (property.objectReferenceValue != value)
                throw new InvalidOperationException($"Wiring {target.GetType().Name}.{field} did not stick.");
        }

        private static void RegisterScenes()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            foreach (string name in new[] { "SS_Hangar", "SS_Game" })
            {
                string path = $"{ScenesDir}/{name}.unity";
                if (scenes.Any(s => s.path == path)) continue;
                scenes.Add(new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
