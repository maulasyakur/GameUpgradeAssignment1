using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SpaceShooter
{
    /// <summary>The between-runs menu: permanent shop, module loadout, records and launch.</summary>
    public class HangarUI : MonoBehaviour
    {
        private enum Tab { Shop, Modules }

        [SerializeField] private GameConfig config;
        private UIFactory ui;
        private Transform root;
        private Tab tab = Tab.Shop;
        private ScrollRect listScroll;
        private float listScrollPosition = 1f; // 1 = top
        private bool confirmReset;

        private void Awake()
        {
            Time.timeScale = 1f;
            GameEvents.Clear();
        }

        private void Start()
        {
            ui = new UIFactory(config);
            Canvas canvas = ui.CreateCanvas("HangarCanvas", 10);
            canvas.transform.SetParent(transform, false);
            root = canvas.transform;
            Rebuild();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Launch();
        }

        /// <summary>Rebuilds the screen from the save file (used by the dev panel).</summary>
        public void Refresh() => Rebuild();

        private void Rebuild()
        {
            // Remember where the list was scrolled so buying something doesn't jump back to the top.
            if (listScroll != null) listScrollPosition = listScroll.verticalNormalizedPosition;
            for (int i = root.childCount - 1; i >= 0; i--) Destroy(root.GetChild(i).gameObject);
            SaveData save = SaveSystem.Data;
            BuildBackdrop();

            Text title = ui.Label(root, "HANGAR", 46, TextAnchor.UpperLeft, UIFactory.Gold);
            UIFactory.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(400, 60), new Vector2(40, -24));
            Text subtitle = ui.Label(root, "SPACE SHOOTER: UPGRADED", 16, TextAnchor.UpperLeft, UIFactory.DimText, true);
            UIFactory.Place(subtitle.rectTransform, new Vector2(0f, 1f), new Vector2(400, 24), new Vector2(42, -80));
            Text credits = ui.Label(root, $"{save.money:N0} CREDITS", 30, TextAnchor.UpperRight, UIFactory.Gold);
            UIFactory.Place(credits.rectTransform, new Vector2(1f, 1f), new Vector2(500, 50), new Vector2(-40, -30));

            BuildShipPanel(save);
            BuildTabs();
            if (tab == Tab.Shop) BuildShop(save);
            else BuildModules();
            RestoreListScroll();
        }

        private void RestoreListScroll()
        {
            if (listScroll == null) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(listScroll.content);
            listScroll.verticalNormalizedPosition = listScrollPosition;
        }

        /// <summary>Opaque full-screen backdrop so the hangar reads as a menu, not as gameplay.</summary>
        private void BuildBackdrop()
        {
            RectTransform bg = UIFactory.Stretch(UIFactory.CreateRect("Backdrop", root));
            var tiles = bg.gameObject.AddComponent<Image>();
            tiles.sprite = config.backgrounds != null && config.backgrounds.Length > 0 ? config.backgrounds[0] : null;
            tiles.type = Image.Type.Tiled;
            tiles.color = new Color(0.55f, 0.55f, 0.7f);
            tiles.raycastTarget = false;

            RectTransform shade = UIFactory.Stretch(UIFactory.CreateRect("Shade", root));
            var shadeImg = shade.gameObject.AddComponent<Image>();
            shadeImg.color = new Color(0.02f, 0.02f, 0.07f, 0.72f);
            shadeImg.raycastTarget = false;

            Image ship = ui.Icon(root, config.playerShip, new Vector2(520, 400));
            UIFactory.Place(ship.rectTransform, new Vector2(1f, 0f), new Vector2(520, 400), new Vector2(60, -60));
            ship.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 25f);
            ship.color = new Color(1f, 1f, 1f, 0.06f); // faint silhouette for depth
        }

        // ---------------------------------------------------------------- left: ship, loadout, records, launch

        private void BuildShipPanel(SaveData save)
        {
            Image panel = ui.Panel(root, "ShipPanel");
            UIFactory.Place(panel.rectTransform, new Vector2(0f, 1f), new Vector2(400, 590), new Vector2(40, -110));
            Transform p = panel.transform;

            Image ship = ui.Icon(p, config.playerShip, new Vector2(110, 90));
            UIFactory.Place(ship.rectTransform, new Vector2(0.5f, 1f), new Vector2(110, 90), new Vector2(0, -24));

            Text loadoutLabel = ui.Label(p, $"LOADOUT ({save.equippedModules.Count}/{config.loadoutSlots})", 18, TextAnchor.MiddleCenter, UIFactory.DimText);
            UIFactory.Place(loadoutLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(360, 26), new Vector2(0, -124));

            for (int i = 0; i < config.loadoutSlots; i++)
            {
                ModuleDefinition m = i < save.equippedModules.Count ? config.FindModule(save.equippedModules[i]) : null;
                Image slot = ui.Panel(p, "Slot", new Color(0.12f, 0.16f, 0.3f, 0.9f));
                float x = (i - (config.loadoutSlots - 1) / 2f) * 175f;
                UIFactory.Place(slot.rectTransform, new Vector2(0.5f, 1f), new Vector2(165, 90), new Vector2(x, -158));
                Image icon = ui.Icon(slot.transform, m != null ? m.icon : null, new Vector2(40, 40));
                UIFactory.Place(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(40, 40), new Vector2(0, -10));
                Text name = ui.Label(slot.transform, m != null ? m.displayName.ToUpper() : "EMPTY SLOT", 14, TextAnchor.MiddleCenter,
                    m != null ? UIFactory.TextColor : UIFactory.DimText);
                UIFactory.Place(name.rectTransform, new Vector2(0.5f, 0f), new Vector2(155, 30), new Vector2(0, 8));
            }

            Text records = ui.Label(p,
                $"HIGH SCORE   {save.highScore:N0}\nBEST TIME      {UIFactory.FormatTime(save.bestTime)}\nRUNS              {save.totalRuns}",
                18, TextAnchor.UpperLeft, UIFactory.TextColor, true);
            UIFactory.Place(records.rectTransform, new Vector2(0.5f, 1f), new Vector2(320, 90), new Vector2(0, -270));

            Button launch = ui.MakeButton(p, "LAUNCH", ButtonStyle.Green, Launch, 28);
            UIFactory.Place((RectTransform)launch.transform, new Vector2(0.5f, 0f), new Vector2(330, 64), new Vector2(0, 150));

            Button menu = ui.MakeButton(p, "MAIN MENU", ButtonStyle.Blue, () => SceneManager.LoadScene(0), 18);
            UIFactory.Place((RectTransform)menu.transform, new Vector2(0.5f, 0f), new Vector2(330, 44), new Vector2(0, 92));

            Button reset = ui.MakeButton(p, confirmReset ? "CLICK AGAIN TO CONFIRM" : "RESET PROGRESS", ButtonStyle.Red, ResetProgress, 15);
            UIFactory.Place((RectTransform)reset.transform, new Vector2(0.5f, 0f), new Vector2(330, 40), new Vector2(0, 30));
        }

        private void Launch() => SceneManager.LoadScene(SceneNames.Game);

        private void ResetProgress()
        {
            if (!confirmReset)
            {
                confirmReset = true;
                Rebuild();
                return;
            }
            confirmReset = false;
            SaveSystem.ResetProgress();
            Rebuild();
        }

        // ---------------------------------------------------------------- right: tabs

        private void BuildTabs()
        {
            Button shop = ui.MakeButton(root, "UPGRADES", tab == Tab.Shop ? ButtonStyle.Yellow : ButtonStyle.Blue, () => SwitchTab(Tab.Shop), 20);
            UIFactory.Place((RectTransform)shop.transform, new Vector2(0f, 1f), new Vector2(200, 46), new Vector2(470, -110));
            Button modules = ui.MakeButton(root, "MODULES", tab == Tab.Modules ? ButtonStyle.Yellow : ButtonStyle.Blue, () => SwitchTab(Tab.Modules), 20);
            UIFactory.Place((RectTransform)modules.transform, new Vector2(0f, 1f), new Vector2(200, 46), new Vector2(680, -110));
        }

        private void SwitchTab(Tab t)
        {
            tab = t;
            confirmReset = false;
            listScroll = null;
            listScrollPosition = 1f; // new tab starts at the top
            Rebuild();
        }

        private Transform ListPanel(string hint)
        {
            RectTransform content = ui.ScrollList(root, "List", 8f, 14, out listScroll);
            RectTransform rt = (RectTransform)listScroll.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(470, 20);
            rt.offsetMax = new Vector2(-40, -166);
            Text h = ui.Label(content, hint, 15, TextAnchor.MiddleLeft, UIFactory.DimText, true);
            h.rectTransform.sizeDelta = new Vector2(0, 24);
            return content;
        }

        private void BuildShop(SaveData save)
        {
            Transform list = ListPanel("Permanent upgrades");
            foreach (ShopItem item in config.shopItems)
            {
                if (item == null) continue;
                int level = MetaProgression.LevelOf(item);
                bool maxed = MetaProgression.IsMaxed(item);
                int cost = MetaProgression.NextCost(item);
                bool affordable = save.money >= cost;
                string label = maxed ? "MAXED" : $"BUY  {cost}";
                Row(list, item.icon, item.displayName, item.description, $"LV {level}/{item.maxLevel}", label,
                    maxed ? ButtonStyle.Blue : ButtonStyle.Green, !maxed && affordable, () =>
                    {
                        if (MetaProgression.TryBuy(item)) AudioManager.Instance?.Play(config.sfxShieldUp, 0.7f);
                        Rebuild();
                    });
            }
        }

        private void BuildModules()
        {
            Transform list = ListPanel($"Detachable modules");
            int equippedCount = SaveSystem.Data.equippedModules.Count;
            foreach (ModuleDefinition m in config.modules)
            {
                if (m == null) continue;
                bool owned = MetaProgression.Owns(m);
                bool equipped = MetaProgression.IsEquipped(m);
                string label;
                ButtonStyle style;
                bool interactable;
                if (!owned)
                {
                    label = $"BUY  {m.cost}";
                    style = ButtonStyle.Green;
                    interactable = SaveSystem.Data.money >= m.cost;
                }
                else if (equipped)
                {
                    label = "UNEQUIP";
                    style = ButtonStyle.Red;
                    interactable = true;
                }
                else
                {
                    label = equippedCount >= config.loadoutSlots ? "SLOTS FULL" : "EQUIP";
                    style = ButtonStyle.Yellow;
                    interactable = equippedCount < config.loadoutSlots;
                }

                Row(list, m.icon, m.displayName, m.description, owned ? (equipped ? "EQUIPPED" : "OWNED") : "", label, style, interactable, () =>
                {
                    if (!MetaProgression.Owns(m))
                    {
                        if (MetaProgression.TryBuy(m)) AudioManager.Instance?.Play(config.sfxShieldUp, 0.7f);
                    }
                    else
                    {
                        MetaProgression.ToggleEquip(m, config.loadoutSlots);
                    }
                    Rebuild();
                });
            }
        }

        private void Row(Transform list, Sprite icon, string name, string description, string status, string buttonLabel,
            ButtonStyle style, bool interactable, System.Action onClick)
        {
            Image row = ui.Panel(list, "Row", new Color(0.1f, 0.14f, 0.28f, 0.9f));
            row.rectTransform.sizeDelta = new Vector2(0, 72);
            Image ic = ui.Icon(row.transform, icon, new Vector2(46, 46));
            UIFactory.Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(46, 46), new Vector2(16, 0));
            Text n = ui.Label(row.transform, name.ToUpper(), 20, TextAnchor.UpperLeft);
            UIFactory.Place(n.rectTransform, new Vector2(0f, 1f), new Vector2(360, 28), new Vector2(76, -8));
            Text d = ui.Label(row.transform, description, 14, TextAnchor.UpperLeft, UIFactory.DimText, true);
            UIFactory.Place(d.rectTransform, new Vector2(0f, 1f), new Vector2(420, 34), new Vector2(76, -36));
            Text s = ui.Label(row.transform, status, 16, TextAnchor.MiddleRight, UIFactory.Gold);
            UIFactory.Place(s.rectTransform, new Vector2(1f, 0.5f), new Vector2(110, 30), new Vector2(-196, 0));
            Button b = ui.MakeButton(row.transform, buttonLabel, style, onClick, 17);
            UIFactory.Place((RectTransform)b.transform, new Vector2(1f, 0.5f), new Vector2(170, 46), new Vector2(-14, 0));
            b.interactable = interactable;
        }
    }
}
