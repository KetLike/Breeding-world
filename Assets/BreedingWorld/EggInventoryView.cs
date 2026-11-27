using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BreedingWorld.NurseryUI;
using static BreedingWorld.EggUi;

namespace BreedingWorld
{
    [DisallowMultipleComponent]
    public sealed class EggInventoryView : MonoBehaviour
    {
        private const int Columns = 7;
        private const int RowHeight = 109;
        private const float TooltipWidth = 478;
        private const float TooltipHeight = 134;

        [SerializeField] private GameObject roomCanvas;

        private readonly List<(Button Button, RawImage Egg, GameObject Badge)> cells = new();
        private readonly Dictionary<CreatureArchiveEntry, Texture2D> portraits = new();
        private StarterSpriteTemplate template;
        private NurseryUI ui;
        private FizzNurseryState state;
        private Texture2D icon, fizzSpeciesIcon, foodIcon;
        private Button launcher, eggsTab, foodTab;
        private RectTransform view, modal, eggsSection, grid, tooltip, foodSection;
        private SmoothScrollRect scroll;
        private Text heading, balance, hint, foodCount, tooltipTimer;
        private Action<FizzEgg> showTooltipParents;
        private Func<FizzEgg, bool> placeEgg;
        private bool available = true;
        private bool IsOpen => modal != null && modal.gameObject.activeSelf;
        private int closedOnFrame = -1;
        private int shownCoins = -1, shownFoodPacks = -1;

        internal bool BlocksEscapeThisFrame => IsOpen || closedOnFrame == Time.frameCount;

        private void Awake()
        {
            state = FizzNurseryState.Session;
            template = new StarterSpriteTemplate();
            ui = new NurseryUI();
            icon = Icon();
            fizzSpeciesIcon = BuildFizzSpeciesIcon();
            foodIcon = BuildFizzFoodIcon();
            Canvas canvas = roomCanvas != null ? roomCanvas.GetComponent<Canvas>() : GetComponent<Canvas>();
            view = CanvasView(canvas, "Инвентарь", 30);
            launcher = Action(ui, view, "inventory.open", new Rect(38, 864, 133, 48), "Инвентарь",
                () => Open("Инвентарь"), 19);
            modal = Place(view, "Меню инвентаря", ViewBounds);
            var panel = Panel(ui, modal, "Инвентарь", new Rect(266, 202, 1004, 620));
            heading = ui.Label(panel, "", new Rect(29, 17, 530, 59), 33, Wood, bold: true);
            balance = ui.Label(panel, "", new Rect(569, 17, 230, 59), 22, Wood, TextAnchor.MiddleRight, true);
            Action(ui, panel, "inventory.close", new Rect(817, 22, 150, 48), "Готово", Close);
            eggsTab = Action(ui, panel, "inventory.tab.eggs", new Rect(30, 91, 245, 47), "Яйца существ",
                () => SelectTab(false));
            foodTab = Action(ui, panel, "inventory.tab.food", new Rect(288, 91, 132, 47), "Корм",
                () => SelectTab(true));
            hint = ui.Label(panel, "", new Rect(446, 84, 519, 59), 20, Wood, TextAnchor.MiddleRight);

            eggsSection = Place(panel, "Яйца существ", new Rect(29, 160, 946, 417));
            scroll = BuildScroll(ui, eggsSection, "Сетка", "inventory.eggs.scrollbar",
                new Rect(0, 0, 922, 417), RowHeight);
            grid = scroll.content;
            BuildFoodSection(panel);

            tooltip = ui.Block(modal, "Подсказка яйца", new Rect(0, 0, TooltipWidth, TooltipHeight), Sage).rectTransform;
            showTooltipParents = BuildEggParents(ui, tooltip, new Rect(15, 13, 448, 68), 20, Paper, Linen,
                GetParentPortrait);
            tooltipTimer = ui.Label(tooltip, "", new Rect(15, 91, 448, 33), 19, Paper);
            tooltip.gameObject.SetActive(false);
            modal.gameObject.SetActive(false);
            modal.gameObject.AddComponent<RoomOverlay>();
        }

        private void BuildFoodSection(Transform panel)
        {
            foodSection = ui.Block(panel, "Запас корма", new Rect(29, 160, 938, 417), Linen, false).rectTransform;
            var item = ui.Block(foodSection, "Корм для Физзов", new Rect(16, 16, 906, 131), Paper).rectTransform;
            ui.Picture(item, "Пачка корма", new Rect(21, 21, 89, 89), foodIcon);
            ui.Label(item, "Корм для Физзов", new Rect(129, 24, 460, 42), 25, Wood, bold: true);
            ui.Label(item, "Одна пачка на полную кормушку.", new Rect(129, 67, 500, 39), 20, Sage);
            foodCount = ui.Label(item, "", new Rect(639, 24, 241, 42), 23, Wood, TextAnchor.MiddleRight, true);
        }

        private void SelectTab(bool showFood)
        {
            HideTooltip();
            eggsSection.gameObject.SetActive(!showFood);
            foodSection.gameObject.SetActive(showFood);
            eggsTab.image.color = showFood ? Wood : Sage;
            foodTab.image.color = showFood ? Sage : Wood;
            if (showFood)
            {
                hint.text = "";
                return;
            }

            hint.text = state.StoredEggs.Count == 0 ? "Здесь пока нет яиц"
                : placeEgg == null ? "Инкубация на паузе" : "Щёлкните по яйцу";
            RefreshGrid();
        }

        private void Update()
        {
            RefreshLauncher();
            if (!IsOpen)
                return;

            RefreshTotals();
            if (GameMenu.UseGameplayEscape())
                Close();
        }

        private void RefreshTotals()
        {
            if (shownCoins != state.Coins)
            {
                shownCoins = state.Coins;
                balance.text = $"Баланс · {CoinAmount(shownCoins)}";
            }
            if (shownFoodPacks != state.FoodPacks)
            {
                shownFoodPacks = state.FoodPacks;
                foodCount.text = $"Пачек в запасе · {shownFoodPacks}";
            }
        }

        internal void SetAvailable(bool value)
        {
            available = value;
            RefreshLauncher();
        }

        private void RefreshLauncher() => launcher.gameObject.SetActive(available && !IsOpen &&
            (roomCanvas == null || roomCanvas.activeInHierarchy));

        internal void Open(string title, Func<FizzEgg, bool> selection = null)
        {
            state.Synchronize();
            placeEgg = selection;
            heading.text = title;
            RefreshTotals();
            foodTab.interactable = selection == null;
            EventSystem.current?.SetSelectedGameObject(null);
            modal.gameObject.SetActive(true);
            RefreshLauncher();
            SelectTab(false);
            scroll.ScrollToTop();
        }

        private void Close()
        {
            EventSystem.current?.SetSelectedGameObject(null);
            closedOnFrame = Time.frameCount;
            placeEgg = null;
            HideTooltip();
            modal.gameObject.SetActive(false);
            RefreshLauncher();
        }

        private void RefreshGrid()
        {
            int count = state.StoredEggs.Count;
            int rows = Mathf.Max(3, (count + Columns - 1) / Columns);
            while (cells.Count < rows * Columns)
            {
                int index = cells.Count;
                var button = ui.Button(grid, $"inventory.egg.{index + 1}",
                    new Rect(12 + index % Columns * 131, 10 + index / Columns * RowHeight, 119, 97), Paper, () =>
                    {
                        if (placeEgg == null || index >= state.StoredEggs.Count)
                            return;

                        if (placeEgg(state.StoredEggs[index]))
                            Close();
                        else
                            hint.text = "Свободного места больше нет";
                    });
                var colors = button.colors;
                colors.disabledColor = new Color(.83f, .81f, .76f);
                button.colors = colors;
                var image = ui.Picture(button.transform, "Яйцо", new Rect(30, 9, 59, 65), icon);
                var badge = BuildEggSpeciesBadge(ui, button.transform, new Rect(80, 58, 35, 35), fizzSpeciesIcon);
                button.gameObject.AddComponent<ArchiveCardHover>().Configure(
                    () => ShowTooltip(index, button.image.rectTransform), HideTooltip);
                cells.Add((button, image, badge));
            }
            Vector2 viewportSize = scroll.viewport.rect.size;
            grid.sizeDelta = new Vector2(viewportSize.x, Mathf.Max(viewportSize.y, rows * RowHeight + 10));
            for (int i = 0; i < cells.Count; i++)
            {
                var cell = cells[i];
                cell.Button.gameObject.SetActive(i < rows * Columns);
                cell.Button.interactable = i < count;
                cell.Egg.enabled = i < count;
                cell.Badge.SetActive(i < count);
            }
        }

        private Texture2D GetParentPortrait(CreatureArchiveEntry pet)
        {
            if (!portraits.TryGetValue(pet, out Texture2D portrait))
            {
                portrait = template.CreateTexture(pet.PortraitPalette, pet.Eye, pet.Mouth);
                portraits.Add(pet, portrait);
            }
            return portrait;
        }

        private void ShowTooltip(int index, RectTransform tile)
        {
            if (index >= state.StoredEggs.Count || !IsOpen)
                return;

            FizzEgg egg = state.StoredEggs[index];
            Vector3 local = modal.InverseTransformPoint(tile.position);
            float x = Mathf.Clamp(local.x + 118, 32, ViewBounds.width - TooltipWidth - 32);
            float y = -local.y + RowHeight;
            if (y + TooltipHeight > 936)
                y = -local.y - TooltipHeight - 7;
            tooltip.anchoredPosition = new Vector2(x, -y);
            showTooltipParents(egg);
            tooltipTimer.text = $"Инкубация на паузе · {Timer(egg.StoredRemaining)}";
            tooltip.gameObject.SetActive(true);
        }

        private void HideTooltip()
        {
            if (tooltip != null)
                tooltip.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (view != null)
                Destroy(view.parent.gameObject);
            foreach (Texture2D portrait in portraits.Values)
                Destroy(portrait);
            Destroy(icon);
            Destroy(fizzSpeciesIcon);
            Destroy(foodIcon);
            ui?.Release();
        }
    }
}
