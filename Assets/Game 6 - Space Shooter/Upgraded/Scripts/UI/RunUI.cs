using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceShooter
{
    /// <summary>All in-run screens: HUD, elite banner, level-up cards, pause menu and game over summary.</summary>
    public class RunUI : MonoBehaviour
    {
        [SerializeField] private GameConfig config;
        [SerializeField] private RunController run;
        private UIFactory ui;

        // HUD
        private Text scoreText;
        private Text timeText;
        private Text threatText;
        private Text shieldText;
        private Text levelText;
        private Image xpFill;
        private readonly List<Image> lifeIcons = new List<Image>();
        private Transform lifeRow;
        private Text banner;
        private float bannerTimer;
        private Image damageFlash;

        // Screens
        private GameObject pickerRoot;
        private Transform cardRow;
        private Text pickerTitle;
        private Button rerollButton;
        private GameObject pauseRoot;
        private GameObject gameOverRoot;
        private Transform gameOverContent;

        private void Start()
        {
            ui = new UIFactory(config);
            Canvas canvas = ui.CreateCanvas("RunCanvas", 10);
            canvas.transform.SetParent(transform, false);
            Transform root = canvas.transform;

            BuildHud(root);
            BuildPicker(root);
            BuildPause(root);
            gameOverRoot = UIFactory.CreateRect("GameOver", root).gameObject;
            UIFactory.Stretch((RectTransform)gameOverRoot.transform);
            gameOverRoot.SetActive(false);

            GameEvents.EliteWarning += () => ShowBanner("HEAVY REINFORCEMENT\nINCOMING", new Color(1f, 0.4f, 0.4f), 3f);
            GameEvents.EliteWaveCleared += () => ShowBanner("WAVE CLEARED", new Color(0.5f, 1f, 0.6f), 2.5f);
        }

        // ---------------------------------------------------------------- HUD

        private void BuildHud(Transform root)
        {
            Image panel = ui.Panel(root, "HudPanel");
            UIFactory.Place(panel.rectTransform, new Vector2(0f, 1f), new Vector2(250, 150), new Vector2(16, -16));
            scoreText = ui.Label(panel.transform, "0", 30, TextAnchor.UpperLeft, UIFactory.Gold);
            UIFactory.Place(scoreText.rectTransform, new Vector2(0f, 1f), new Vector2(230, 40), new Vector2(14, -10));
            timeText = ui.Label(panel.transform, "0:00", 18, TextAnchor.UpperLeft);
            UIFactory.Place(timeText.rectTransform, new Vector2(0f, 1f), new Vector2(110, 26), new Vector2(14, -48));
            threatText = ui.Label(panel.transform, "THREAT 1.0", 16, TextAnchor.UpperRight, new Color(1f, 0.55f, 0.45f));
            UIFactory.Place(threatText.rectTransform, new Vector2(1f, 1f), new Vector2(130, 26), new Vector2(-14, -50));

            lifeRow = UIFactory.CreateRect("Lives", panel.transform);
            UIFactory.Place((RectTransform)lifeRow, new Vector2(0f, 1f), new Vector2(230, 34), new Vector2(14, -80));
            UIFactory.HorizontalLayout(lifeRow.gameObject, 4f, TextAnchor.MiddleLeft);
            shieldText = ui.Label(panel.transform, "", 16, TextAnchor.UpperLeft, new Color(0.5f, 0.85f, 1f));
            UIFactory.Place(shieldText.rectTransform, new Vector2(0f, 1f), new Vector2(230, 24), new Vector2(14, -118));

            xpFill = ui.Bar(root, new Vector2(620, 20), new Color(0.4f, 1f, 0.85f));
            UIFactory.Place((RectTransform)xpFill.transform.parent, new Vector2(0.5f, 0f), new Vector2(620, 20), new Vector2(0, 18));
            levelText = ui.Label(root, "LV 1", 20, TextAnchor.MiddleRight, new Color(0.4f, 1f, 0.85f));
            UIFactory.Place(levelText.rectTransform, new Vector2(0.5f, 0f), new Vector2(100, 30), new Vector2(-370, 13));

            Text hint = ui.Label(root, "MOVE: WASD / ARROWS   PAUSE: ESC   FIRING IS AUTOMATIC", 13, TextAnchor.LowerLeft, UIFactory.DimText, true);
            UIFactory.Place(hint.rectTransform, Vector2.zero, new Vector2(560, 24), new Vector2(16, 12));

            banner = ui.Label(root, "", 34, TextAnchor.MiddleCenter);
            UIFactory.Place(banner.rectTransform, new Vector2(0.5f, 1f), new Vector2(900, 90), new Vector2(0, -100));
            banner.enabled = false;

            damageFlash = ui.Overlay(root, 0f);
            damageFlash.color = new Color(1f, 0f, 0f, 0f);
            damageFlash.raycastTarget = false;
        }

        private void Update()
        {
            if (run == null || run.Player == null) return;
            scoreText.text = run.Score.ToString("N0");
            timeText.text = UIFactory.FormatTime(run.Elapsed);
            threatText.text = $"THREAT {run.Threat:0.0}";
            levelText.text = $"LV {run.Level}";
            xpFill.fillAmount = run.XpToNext > 0 ? run.Xp / (float)run.XpToNext : 0f;
            RefreshLives();

            ShieldGenerator shield = run.Player.GetComponent<ShieldGenerator>();
            int max = run.Player.Stats.GetInt(Stat.ShieldCharges);
            shieldText.text = max > 0 && shield != null ? $"SHIELD {shield.Charges}/{max}" : "";

            if (bannerTimer > 0f)
            {
                bannerTimer -= Time.unscaledDeltaTime;
                banner.enabled = bannerTimer > 0f && Mathf.Repeat(bannerTimer, 0.5f) > 0.12f;
            }

            Color c = damageFlash.color;
            if (c.a > 0f) damageFlash.color = new Color(c.r, c.g, c.b, Mathf.Max(0f, c.a - Time.unscaledDeltaTime * 1.5f));
        }

        private void RefreshLives()
        {
            Health hp = run.Player.Health;
            int max = Mathf.CeilToInt(hp.Max);
            while (lifeIcons.Count < max)
            {
                Image icon = ui.Icon(lifeRow, config.lifeIcon, new Vector2(30, 24));
                lifeIcons.Add(icon);
            }
            for (int i = 0; i < lifeIcons.Count; i++)
            {
                lifeIcons[i].gameObject.SetActive(i < max);
                lifeIcons[i].color = i < Mathf.CeilToInt(hp.Current) ? Color.white : new Color(0.2f, 0.2f, 0.25f, 0.6f);
            }
        }

        public void ShowBanner(string text, Color color, float seconds)
        {
            banner.text = text;
            banner.color = color;
            bannerTimer = seconds;
        }

        public void FlashDamage() => damageFlash.color = new Color(1f, 0f, 0f, 0.35f);

        // ---------------------------------------------------------------- level-up picker

        private void BuildPicker(Transform root)
        {
            pickerRoot = UIFactory.Stretch(UIFactory.CreateRect("Picker", root)).gameObject;
            ui.Overlay(pickerRoot.transform, 0.7f);
            pickerTitle = ui.Label(pickerRoot.transform, "LEVEL UP!", 48, TextAnchor.MiddleCenter, UIFactory.Gold);
            UIFactory.Place(pickerTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(800, 70), new Vector2(0, -60));
            Text sub = ui.Label(pickerRoot.transform, "CHOOSE AN UPGRADE  (CLICK OR PRESS 1 / 2 / 3)", 18, TextAnchor.MiddleCenter, UIFactory.DimText, true);
            UIFactory.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(800, 30), new Vector2(0, -120));

            cardRow = UIFactory.CreateRect("Cards", pickerRoot.transform);
            UIFactory.Place((RectTransform)cardRow, new Vector2(0.5f, 0.5f), new Vector2(1000, 380), new Vector2(0, -10));
            UIFactory.HorizontalLayout(cardRow.gameObject, 30f);

            rerollButton = ui.MakeButton(pickerRoot.transform, "REROLL", ButtonStyle.Yellow, () => run.Reroll());
            UIFactory.Place((RectTransform)rerollButton.transform, new Vector2(0.5f, 0f), new Vector2(240, 46), new Vector2(0, 60));
            pickerRoot.SetActive(false);
        }

        public void ShowPicker(List<RunUpgrade> offers, UpgradeOfferService service, int rerolls, int level)
        {
            pickerRoot.SetActive(true);
            pickerTitle.text = $"LEVEL {level}!";
            for (int i = cardRow.childCount - 1; i >= 0; i--) Destroy(cardRow.GetChild(i).gameObject);
            for (int i = 0; i < offers.Count; i++) BuildCard(offers[i], service, i);
            rerollButton.gameObject.SetActive(rerolls > 0);
            UIFactory.SetButtonLabel(rerollButton, $"REROLL ({rerolls})");
        }

        private void BuildCard(RunUpgrade u, UpgradeOfferService service, int index)
        {
            // Maxed cards come back as gold "overflow" versions with their repeatable bonus.
            bool overflow = service.IsOverflow(u);
            int stacks = service.StacksOf(u);
            Color rarity = overflow ? RunUpgrade.OverflowColor : RunUpgrade.RarityColor(u.rarity);
            Image card = ui.Panel(cardRow, "Card");
            card.rectTransform.sizeDelta = new Vector2(300, 380);
            var outline = card.gameObject.AddComponent<Outline>();
            outline.effectColor = rarity;
            outline.effectDistance = new Vector2(3, -3);
            var button = card.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() => run.ChooseUpgrade(u));
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.4f);
            button.colors = colors;

            Text key = ui.Label(card.transform, $"[{index + 1}]", 16, TextAnchor.UpperLeft, UIFactory.DimText);
            UIFactory.Place(key.rectTransform, new Vector2(0f, 1f), new Vector2(60, 24), new Vector2(14, -12));
            string tag = overflow ? "OVERFLOW" : u.rarity.ToString().ToUpper();
            Text rarityText = ui.Label(card.transform, tag, 15, TextAnchor.UpperRight, rarity);
            UIFactory.Place(rarityText.rectTransform, new Vector2(1f, 1f), new Vector2(120, 24), new Vector2(-14, -12));

            Image icon = ui.Icon(card.transform, u.icon, new Vector2(84, 84));
            UIFactory.Place(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(84, 84), new Vector2(0, -48));
            string name = overflow ? $"{u.displayName.ToUpper()} +" : u.displayName.ToUpper();
            Text title = ui.Label(card.transform, name, 24, TextAnchor.MiddleCenter, rarity);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(270, 60), new Vector2(0, -150));
            Text desc = ui.Label(card.transform, overflow ? u.OverflowDescription : u.description, 17, TextAnchor.UpperCenter, UIFactory.TextColor, true);
            UIFactory.Place(desc.rectTransform, new Vector2(0.5f, 1f), new Vector2(260, 110), new Vector2(0, -215));
            string ownedText = overflow ? $"MAXED  +{service.OverflowCount(u)} OVERFLOW" : $"OWNED {stacks}/{u.maxStacks}";
            Text owned = ui.Label(card.transform, ownedText, 14, TextAnchor.LowerCenter, UIFactory.DimText);
            UIFactory.Place(owned.rectTransform, new Vector2(0.5f, 0f), new Vector2(260, 24), new Vector2(0, 14));
        }

        public void HidePicker() => pickerRoot.SetActive(false);

        private void LateUpdate()
        {
            if (run == null || run.State != RunState.PickingUpgrade) return;
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) run.ChooseOffer(0);
            else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) run.ChooseOffer(1);
            else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) run.ChooseOffer(2);
        }

        // ---------------------------------------------------------------- pause

        private void BuildPause(Transform root)
        {
            pauseRoot = UIFactory.Stretch(UIFactory.CreateRect("Pause", root)).gameObject;
            ui.Overlay(pauseRoot.transform, 0.65f);
            Image panel = ui.Panel(pauseRoot.transform, "PausePanel");
            UIFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(360, 330), Vector2.zero);
            UIFactory.VerticalLayout(panel.gameObject, 14f, 24);

            Text title = ui.Label(panel.transform, "PAUSED", 40, TextAnchor.MiddleCenter, UIFactory.Gold);
            title.rectTransform.sizeDelta = new Vector2(0, 60);
            AddListButton(panel.transform, "RESUME", ButtonStyle.Green, () => run.Resume());
            AddListButton(panel.transform, "RESTART", ButtonStyle.Blue, () => run.Restart());
            AddListButton(panel.transform, "HANGAR", ButtonStyle.Red, () => run.GoToHangar());
            Text note = ui.Label(panel.transform, "Leaving still pays out your credits.", 13, TextAnchor.MiddleCenter, UIFactory.DimText, true);
            note.rectTransform.sizeDelta = new Vector2(0, 24);
            pauseRoot.SetActive(false);
        }

        private void AddListButton(Transform parent, string label, ButtonStyle style, System.Action onClick)
        {
            Button b = ui.MakeButton(parent, label, style, onClick, 22);
            ((RectTransform)b.transform).sizeDelta = new Vector2(0, 50);
        }

        public void ShowPause(bool show) => pauseRoot.SetActive(show);

        // ---------------------------------------------------------------- game over

        public void ShowGameOver(RunSummary s)
        {
            gameOverRoot.SetActive(true);
            Transform root = gameOverRoot.transform;
            ui.Overlay(root, 0.75f);
            Image panel = ui.Panel(root, "GameOverPanel");
            UIFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(480, 560), Vector2.zero);
            UIFactory.VerticalLayout(panel.gameObject, 8f, 26);
            gameOverContent = panel.transform;

            Line("SHIP DESTROYED", 38, new Color(1f, 0.45f, 0.4f), 56);
            Line(s.Score.ToString("N0"), 54, UIFactory.Gold, 70);
            Line(s.NewHighScore ? "NEW HIGH SCORE!" : $"BEST {SaveSystem.Data.highScore:N0}", 20,
                s.NewHighScore ? new Color(0.5f, 1f, 0.6f) : UIFactory.DimText, 30);
            Line($"SURVIVED  {UIFactory.FormatTime(s.Time)}", 20, UIFactory.TextColor, 30);
            Line($"KILLS  {s.Kills}      LEVEL  {s.Level}", 20, UIFactory.TextColor, 30);
            Line($"THREAT REACHED  {s.Threat:0.0}", 20, UIFactory.TextColor, 30);
            Line($"+{s.MoneyEarned} CREDITS", 30, UIFactory.Gold, 50);
            Line($"TOTAL {SaveSystem.Data.money} CREDITS", 16, UIFactory.DimText, 26);
            AddListButton(gameOverContent, "RETRY", ButtonStyle.Green, () => run.Restart());
            AddListButton(gameOverContent, "HANGAR", ButtonStyle.Blue, () => run.GoToHangar());
        }

        private void Line(string text, int size, Color color, float height)
        {
            Text t = ui.Label(gameOverContent, text, size, TextAnchor.MiddleCenter, color);
            t.rectTransform.sizeDelta = new Vector2(0, height);
        }
    }
}
