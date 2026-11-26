using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static BreedingWorld.NurseryUI;
using static BreedingWorld.EggUi;

namespace BreedingWorld
{
    [DisallowMultipleComponent]
    public sealed partial class FizzShopView : MonoBehaviour
    {
        private const int RowHeight = 69;
        private static readonly Color Chosen = Hex(0xc4d7ad);

        private readonly struct SaleItem
        {
            internal readonly CreatureArchiveEntry Fizz;
            internal readonly FizzEgg Egg;
            internal readonly int EggNumber;

            internal SaleItem(CreatureArchiveEntry fizz) => (Fizz, Egg, EggNumber) = (fizz, null, 0);
            internal SaleItem(FizzEgg egg, int number) => (Fizz, Egg, EggNumber) = (null, egg, number);
            internal object Key => (object)Fizz ?? Egg;
            internal string Name => Fizz?.Name ?? $"Яйцо Физза · {EggNumber}";
            internal int Price => Fizz != null ? FizzNurseryState.FizzPrice : FizzNurseryState.EggPrice;
        }

        [SerializeField] private EggInventoryView inventory;
        [SerializeField] private Canvas reception;

        private readonly List<(Button Button, (RawImage Picture, GameObject Badge) Icon, Text Name,
            Text Description, Text Mark)> rows = new();
        private readonly Dictionary<CreatureArchiveEntry, Texture2D> portraits = new();
        private readonly HashSet<object> marked = new();
        private readonly Text[] grades = new Text[InspectorTraits.Length];
        private SaleItem[] stock = Array.Empty<SaleItem>();
        private SaleItem inspected;
        private FizzNurseryState state;
        private StarterSpriteTemplate template;
        private NurseryUI ui;
        private Texture2D foodIcon, eggIcon, fizzSpeciesIcon;
        private RectTransform view, details, eggDetails;
        private SmoothScrollRect scroll;
        private Button buy, fizzTab, eggTab;
        private RawImage preview;
        private Text balance, packs, empty, nameLabel, genesLabel, analysisLabel, eggName, eggTimer;
        private System.Action<FizzEgg> showEggParents;
        private int observedRevision, observedHeldCount, observedEggCount;
        private bool showEggs, bulk;
        private float nextRefresh;

        private void Awake()
        {
            state = FizzNurseryState.Session;
            template = new StarterSpriteTemplate();
            ui = new NurseryUI();
            foodIcon = BuildFizzFoodIcon();
            eggIcon = Icon();
            fizzSpeciesIcon = BuildFizzSpeciesIcon();
            view = CanvasView(reception, "Зоомагазин", 20);
            var panel = Panel(ui, view, "Зоомагазин", new Rect(195, 163, 1146, 712));
            ui.Label(panel, "Зоомагазин", new Rect(30, 14, 592, 60), 35, Wood, bold: true);
            balance = ui.Label(panel, "", new Rect(658, 17, 275, 53), 23, Wood, TextAnchor.MiddleRight, true);
            Action(ui, panel, "shop.close", new Rect(959, 21, 149, 48), "Готово", Close);
            BuildFeedOffer(panel);
            BuildStockList(panel);
            BuildInspection(panel);
            BuildSaleActions(panel);
            BuildConfirmation();
            view.gameObject.SetActive(false);
        }

        private void BuildFeedOffer(Transform panel)
        {
            var offer = ui.Block(panel, "Покупка корма", new Rect(30, 87, 1078, 92), Linen).rectTransform;
            ui.Picture(offer, "Пачка корма", new Rect(14, 9, 74, 74), foodIcon);
            ui.Label(offer, "Корм для Физзов", new Rect(105, 17, 428, 53), 26, Wood, bold: true);
            packs = ui.Label(offer, "", new Rect(549, 18, 233, 52), 21, Sage, TextAnchor.MiddleRight);
            buy = Action(ui, offer, "shop.buy.food", new Rect(806, 21, 249, 50),
                $"Купить · {FizzNurseryState.FoodPrice} монет", BuyFood);
        }

        private void BuildStockList(Transform panel)
        {
            fizzTab = Action(ui, panel, "shop.tab.fizz", new Rect(30, 193, 164, 41), "Существа", () => SwitchTab(false));
            eggTab = Action(ui, panel, "shop.tab.eggs", new Rect(205, 193, 151, 41), "Яйца", () => SwitchTab(true));
            scroll = BuildScroll(ui, panel, "Список для продажи", "shop.stock.scrollbar",
                new Rect(30, 241, 302, 389), RowHeight);
            unitPrice = ui.Label(panel, "", new Rect(30, 639, 330, 43), 19, Sage);
        }

        private void BuildInspection(Transform panel)
        {
            var card = ui.Block(panel, "Генотип", new Rect(381, 207, 727, 423), Linen).rectTransform;
            empty = ui.Label(card, "Выберите Физза, чтобы посмотреть генотип.", new Rect(30, 132, 667, 86), 24, Wood,
                TextAnchor.MiddleCenter);
            details = Place(card, "Данные Физза", new Rect(0, 0, 727, 423));
            var frame = ui.Block(details, "Портрет Физза", new Rect(19, 18, 154, 154), Paper).rectTransform;
            preview = Portrait(ui, frame, new Rect(10, 10, 134, 134));
            nameLabel = ui.Label(details, "", new Rect(193, 13, 513, 43), 29, Wood, bold: true);
            genesLabel = ui.Label(details, "", new Rect(194, 58, 512, 119), 20, Wood);
            analysisLabel = ui.Label(details, "", new Rect(20, 177, 687, 36), 18, Sage);
            ui.Label(details, "Выставки", new Rect(20, 219, 685, 26), 19, Sage, bold: true);
            ui.Label(details, "Бои и захват", new Rect(20, 309, 685, 26), 19, Sage, bold: true);
            for (int i = 0; i < InspectorTraits.Length; i++)
            {
                int y = i < 3 ? 252 : 342;
                var tile = ui.Block(details, InspectorTraits[i].Label, new Rect(19 + i % 3 * 232, y, 222, 54), Paper)
                    .rectTransform;
                ui.Label(tile, InspectorTraits[i].Label, new Rect(9, 0, 160, 54), 18, Wood);
                grades[i] = ui.Label(tile, "", new Rect(169, 0, 45, 54), 23, Wood, TextAnchor.MiddleCenter, true);
            }

            eggDetails = Place(card, "Данные яйца", new Rect(0, 0, 727, 423));
            var eggFrame = ui.Block(eggDetails, "Яйцо Физза", new Rect(20, 20, 154, 154), Paper).rectTransform;
            ui.Picture(eggFrame, "Яйцо", new Rect(29, 17, 96, 106), eggIcon);
            BuildEggSpeciesBadge(ui, eggFrame, new Rect(112, 112, 37, 37), fizzSpeciesIcon);
            eggName = ui.Label(eggDetails, "", new Rect(194, 22, 505, 55), 29, Wood, bold: true);
            ui.Label(eggDetails, "Родители", new Rect(194, 96, 504, 41), 20, Sage, bold: true);
            showEggParents = BuildEggParents(ui, eggDetails, new Rect(194, 140, 505, 68), 23, Wood, Paper, GetPortrait);
            eggTimer = ui.Label(eggDetails, "", new Rect(194, 221, 505, 51), 20, Sage);
        }

        public void Open()
        {
            state.Synchronize();
            inspected = default;
            marked.Clear();
            bulk = showEggs = false;
            pendingSale = null;
            confirmation.gameObject.SetActive(false);
            SetShopInput(true);
            feedback.text = "";
            EventSystem.current?.SetSelectedGameObject(null);
            inventory.SetAvailable(false);
            view.gameObject.SetActive(true);
            RefreshRows();
            RefreshBalance();
            scroll.ScrollToTop();
        }

        private void Update()
        {
            if (!view.gameObject.activeSelf)
                return;

            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + .25f;
                state.Synchronize();
                if (observedRevision != state.HabitatRevision || observedHeldCount != state.HeldFizz.Count ||
                    observedEggCount != state.StoredEggs.Count)
                    RefreshRows();
            }

            if (Keyboard.current?.escapeKey.wasPressedThisFrame != true)
                return;

            if (pendingSale != null)
                CancelSale();
            else
                Close();
        }

        private void Close()
        {
            EventSystem.current?.SetSelectedGameObject(null);
            view.gameObject.SetActive(false);
            inventory.SetAvailable(true);
        }

        private void BuyFood()
        {
            if (!state.TryBuyFood())
                return;

            feedback.text = "Пачка корма добавлена в инвентарь";
            RefreshBalance();
        }

        private void SwitchTab(bool eggs)
        {
            if (showEggs == eggs)
                return;

            showEggs = eggs;
            inspected = default;
            feedback.text = "";
            RefreshRows();
            scroll.ScrollToTop();
        }

        private void SelectItem(int index)
        {
            if (pendingSale != null || index >= stock.Length)
                return;

            inspected = stock[index];
            feedback.text = "";
            if (bulk && !marked.Add(inspected.Key))
                marked.Remove(inspected.Key);
            HighlightRows();
            RefreshInspection();
        }

        private void RefreshBalance()
        {
            balance.text = $"Баланс · {CoinAmount(state.Coins)}";
            packs.text = $"Пачек в запасе · {state.FoodPacks}";
            buy.interactable = state.Coins >= FizzNurseryState.FoodPrice;
        }

        private void RefreshRows()
        {
            observedRevision = state.HabitatRevision;
            observedHeldCount = state.HeldFizz.Count;
            observedEggCount = state.StoredEggs.Count;
            stock = showEggs ? state.StoredEggs.Select((egg, index) => new SaleItem(egg, index + 1)).ToArray()
                : state.OwnedFizz.OrderBy(state.SaleLocation).Select(pet => new SaleItem(pet)).ToArray();
            if (inspected.Key != null)
                inspected = Array.Find(stock, item => item.Key == inspected.Key);

            fizzTab.image.color = showEggs ? Wood : Sage;
            eggTab.image.color = showEggs ? Sage : Wood;
            unitPrice.text = showEggs ? $"Выкуп · {FizzNurseryState.EggPrice} монеты за яйцо"
                : $"Выкуп · {FizzNurseryState.FizzPrice} монет за Физза";

            while (rows.Count < stock.Length)
            {
                int index = rows.Count;
                var button = ui.Button(scroll.content, "", new Rect(5, 5 + index * RowHeight, 292, 64), Paper,
                    () => SelectItem(index));
                var icon = BuildSaleIcon(button.transform, new Rect(9, 4, 56, 56));
                var label = ui.Label(button.transform, "", new Rect(76, 4, 184, 30), 20, Wood, bold: true);
                var description = ui.Label(button.transform, "", new Rect(76, 33, 184, 24), 17, Sage);
                var mark = ui.Label(button.transform, "", new Rect(261, 12, 24, 40), 21, Sage, TextAnchor.MiddleCenter);
                rows.Add((button, icon, label, description, mark));
            }

            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                row.Button.gameObject.SetActive(i < stock.Length);
                if (i >= stock.Length)
                    continue;

                SaleItem item = stock[i];
                row.Button.name = item.Fizz != null ? $"shop.fizz.{item.Fizz.Id}" : $"shop.egg.{item.EggNumber}";
                row.Name.text = item.Name;
                row.Description.text = item.Fizz != null ? Location(item.Fizz)
                    : $"Пауза · {Timer(item.Egg.StoredRemaining)}";
                SetItemPicture(row.Icon, item);
            }

            scroll.content.sizeDelta = new Vector2(302, Mathf.Max(389, 5 + stock.Length * RowHeight));
            HighlightRows();
            RefreshInspection();
        }

        private void HighlightRows()
        {
            for (int i = 0; i < stock.Length; i++)
            {
                bool inSale = marked.Contains(stock[i].Key);
                var row = rows[i];
                row.Button.image.color = inSale || stock[i].Key == inspected.Key ? Chosen : Paper;
                row.Mark.enabled = bulk;
                row.Mark.text = inSale ? "✓" : "□";
            }
        }

        private void RefreshInspection()
        {
            details.gameObject.SetActive(inspected.Fizz != null);
            eggDetails.gameObject.SetActive(inspected.Egg != null);
            empty.enabled = inspected.Key == null;
            empty.text = showEggs
                ? stock.Length == 0 ? "В инвентаре пока нет яиц." : "Выберите яйцо, чтобы посмотреть сведения."
                : stock.Length == 0 ? "В питомнике пока нет Физзов." : "Выберите Физза, чтобы посмотреть генотип.";
            RefreshSaleActions();
            if (inspected.Egg != null)
            {
                eggName.text = inspected.Name;
                showEggParents(inspected.Egg);
                eggTimer.text = $"Инкубация на паузе · {Timer(inspected.Egg.StoredRemaining)}";
                return;
            }
            if (inspected.Fizz == null)
                return;

            CreatureArchiveEntry pet = inspected.Fizz;
            CreatureGenotype genes = pet.Genotype;
            SetPicture(preview, GetPortrait(pet));
            nameLabel.text = pet.Name;
            string sex = genes.Sex switch
            {
                CreatureSex.Female => "Самка",
                CreatureSex.Male => "Самец",
                CreatureSex.Hermaphrodite => "Гермафродит",
                _ => "Бесполый"
            };
            genesLabel.text = $"Вид · {genes.Species}      Пол · {sex}\nРазмер · {genes.SizeLabel}\n" +
                $"Шерсть · {StarterPalette.DescribeColor(genes.Palette.Fur)}\n" +
                $"Радужка · {StarterPalette.DescribeColor(genes.Palette.Iris)}";
            analysisLabel.text = pet.Analysis == null ? "Сохранённого анализа ДНК пока нет"
                : $"Анализ ДНК · {pet.Analysis.Code}";
            for (int i = 0; i < InspectorTraits.Length; i++)
                ShowTraitGrade(grades[i], genes, InspectorTraits[i].Trait);
        }

        private string Location(CreatureArchiveEntry pet) => state.SaleLocation(pet) switch
        {
            < 0 => "Без клетки",
            FizzNurseryState.CageCount => "Клетка инкубатора",
            int cage => $"Клетка {cage + 1}"
        };

        private (RawImage Picture, GameObject Badge) BuildSaleIcon(Transform parent, Rect bounds)
        {
            var picture = Portrait(ui, parent, bounds);
            var badge = BuildEggSpeciesBadge(ui, picture.transform, new Rect(bounds.width - 21, bounds.height - 21, 24, 24),
                fizzSpeciesIcon);
            return (picture, badge);
        }

        private void SetItemPicture((RawImage Picture, GameObject Badge) icon, SaleItem item)
        {
            icon.Picture.uvRect = item.Fizz != null ? StarterSpriteTemplate.PortraitUv : new Rect(0, 0, 1, 1);
            SetPicture(icon.Picture, item.Fizz != null ? GetPortrait(item.Fizz) : eggIcon);
            icon.Badge.SetActive(item.Egg != null);
        }

        private Texture2D GetPortrait(CreatureArchiveEntry pet)
        {
            if (!portraits.TryGetValue(pet, out Texture2D portrait))
            {
                portrait = template.CreateTexture(pet.PortraitPalette, pet.Eye, pet.Mouth);
                portraits.Add(pet, portrait);
            }
            return portrait;
        }

        private void OnDestroy()
        {
            if (view != null)
                Destroy(view.parent.gameObject);
            foreach (Texture2D portrait in portraits.Values)
                Destroy(portrait);
            Destroy(foodIcon);
            Destroy(eggIcon);
            Destroy(fizzSpeciesIcon);
            ui?.Release();
        }
    }
}
