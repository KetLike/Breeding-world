using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BreedingWorld.NurseryUI;
using static BreedingWorld.EggUi;

namespace BreedingWorld
{
    [DisallowMultipleComponent]
    public sealed partial class FizzShopView : MonoBehaviour
    {
        private const int RowHeight = 69;
        private const int OfferHeight = 91;
        private const int LargeBedOfferY = 365;
        private const int HammockOfferY = 470;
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
        private SaleItem[] stock = Array.Empty<SaleItem>();
        private SaleItem inspected;
        private FizzNurseryState state;
        private StarterSpriteTemplate template;
        private NurseryUI ui;
        private Texture2D foodIcon, eggIcon, fizzSpeciesIcon;
        private RectTransform view, purchasePage, salePage, eggDetails, upgradeTooltip;
        private CreatureInspectionCard creatureDetails;
        private SmoothScrollRect scroll;
        private Button buy, buyCage, purchaseTab, saleTab, fizzTab, eggTab;
        private (RectTransform Row, Button Buy, Text Requirement) largeBedOffer, hammockOffer;
        private Text balance, packs, empty, eggName, eggTimer;
        private Text purchaseFeedback, cageCapacity, rackOccupancy, upgradeTooltipLabel;
        private System.Action<FizzEgg> showEggParents;
        private int observedRevision, observedHeldCount, observedEggCount;
        private int observedCoins, observedFoodPacks;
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
            view = CanvasView(reception, "Компьютер в приёмной", 20);
            shopPage = Place(view, "Зоомагазин", ViewBounds);
            var panel = Panel(ui, shopPage, "Зоомагазин", new Rect(195, 163, 1146, 712));
            ui.Label(panel, "Зоомагазин", new Rect(30, 14, 592, 60), 35, Wood, bold: true);
            balance = ui.Label(panel, "", new Rect(658, 17, 275, 53), 23, Wood, TextAnchor.MiddleRight, true);
            Action(ui, panel, "shop.close", new Rect(959, 21, 149, 48), "К компьютеру", OpenComputer, 19);
            purchaseTab = Action(ui, panel, "shop.tab.buy", new Rect(30, 86, 177, 45), "Покупка", () => ShowShopPage(false));
            saleTab = Action(ui, panel, "shop.tab.sell", new Rect(218, 86, 177, 45), "Продажа", () => ShowShopPage(true));
            shopControls = panel.gameObject.AddComponent<CanvasGroup>();
            purchasePage = Place(panel, "Покупка", new Rect(0, 0, 1138, 704));
            salePage = Place(panel, "Продажа", new Rect(0, 0, 1138, 704));
            BuildPurchasePage();
            BuildStockList(salePage);
            BuildInspection(salePage);
            BuildSaleActions(salePage);
            BuildConfirmation();
            BuildComputer();
            BuildVet();
            BuildTechnicalShop();
            BuildListings();
            BuildBaitShop();
            BuildFrontDoor();
            BuildHuntSetup();
            BuildHuntEncounter();
            BuildHuntResult();
            BuildExhibitions();
            BuildAwardStand();
            ShowComputerPage(ComputerPage.Hub);
            view.gameObject.SetActive(false);
            view.gameObject.AddComponent<RoomOverlay>();
        }

        private void BuildPurchasePage()
        {
            cageCapacity = ui.Label(purchasePage, "", new Rect(636, 86, 472, 45), 21, Sage, TextAnchor.MiddleRight);
            var offer = ui.Block(purchasePage, "Покупка корма", new Rect(30, 155, 1078, OfferHeight), Linen).rectTransform;
            ui.Picture(offer, "Пачка корма", new Rect(21, 9, 73, 73), foodIcon);
            ui.Label(offer, "Корм для Физзов", new Rect(118, 0, 415, OfferHeight), 28, Wood, bold: true);
            packs = ui.Label(offer, "", new Rect(548, 0, 230, OfferHeight), 22, Sage, TextAnchor.MiddleRight);
            buy = Action(ui, offer, "shop.buy.food", new Rect(806, 19, 249, 52),
                $"Купить · {CoinAmount(FizzNurseryState.FoodPrice)}", BuyFood);

            var cageOffer = ui.Block(purchasePage, "Покупка клетки", new Rect(30, 260, 1078, OfferHeight), Linen).rectTransform;
            ui.Label(cageOffer, "Клетка для Физзов", new Rect(24, 0, 493, OfferHeight), 28, Wood, bold: true);
            rackOccupancy = ui.Label(cageOffer, "", new Rect(520, 0, 258, OfferHeight), 21, Sage, TextAnchor.MiddleRight);
            buyCage = Action(ui, cageOffer, "shop.buy.cage", new Rect(806, 19, 249, 52),
                $"Купить · {CoinAmount(FizzNurseryState.CagePrice)}", BuyCage);

            largeBedOffer = BuildCageOffer(FizzCageLevel.LargeBed, "shop.buy.large-bed", "Большая лежанка", LargeBedOfferY,
                "Увеличивает вместимость каждой клетки Физзов с 2 до 4 яиц.");
            hammockOffer = BuildCageOffer(FizzCageLevel.Hammock, "shop.buy.hammock", "Подвесной гамак", HammockOfferY,
                "Добавляет гамак над большой лежанкой. Все клетки Физзов будут вмещать до 6 яиц.");
            purchaseFeedback = ui.Label(purchasePage, "", new Rect(30, 643, 1078, 45), 22, Sage, bold: true);
            upgradeTooltip = ui.Block(purchasePage, "Подсказка улучшения", new Rect(30, 0, 690, 68), Sage).rectTransform;
            upgradeTooltipLabel = ui.Label(upgradeTooltip, "", new Rect(17, 4, 656, 60), 20, Paper);
            upgradeTooltip.gameObject.SetActive(false);
        }

        private (RectTransform Row, Button Buy, Text Requirement) BuildCageOffer(FizzCageLevel level, string id,
            string title, float y, string description)
        {
            var background = ui.Block(purchasePage, title, new Rect(30, y, 1078, OfferHeight), Linen);
            background.raycastTarget = true;
            var row = background.rectTransform;
            ui.Label(row, title, new Rect(24, 0, 493, OfferHeight), 28, Wood, bold: true);
            var requirement = ui.Label(row, "", new Rect(520, 0, 258, OfferHeight), 20, Sage, TextAnchor.MiddleRight);
            var button = Action(ui, row, id, new Rect(806, 19, 249, 52),
                $"Купить · {CoinAmount(FizzNurseryState.CageUpgradePrice(level))}", () => BuyCageUpgrade(level, title));
            row.gameObject.AddComponent<ArchiveCardHover>().Configure(() =>
            {
                upgradeTooltipLabel.text = description;
                upgradeTooltip.anchoredPosition = row.anchoredPosition + new Vector2(0, -row.rect.height - 8);
                upgradeTooltip.gameObject.SetActive(true);
            }, HideUpgradeTooltip);
            return (row, button, requirement);
        }

        private void HideUpgradeTooltip()
        {
            if (upgradeTooltip != null)
                upgradeTooltip.gameObject.SetActive(false);
        }

        private void ShowShopPage(bool sale)
        {
            HideUpgradeTooltip();
            EventSystem.current?.SetSelectedGameObject(null);
            purchasePage.gameObject.SetActive(!sale);
            salePage.gameObject.SetActive(sale);
            purchaseTab.image.color = sale ? Wood : Sage;
            saleTab.image.color = sale ? Sage : Wood;
        }

        private void BuildStockList(Transform panel)
        {
            fizzTab = Action(ui, panel, "shop.tab.fizz", new Rect(30, 143, 164, 41), "Существа", () => SwitchTab(false));
            eggTab = Action(ui, panel, "shop.tab.eggs", new Rect(205, 143, 151, 41), "Яйца", () => SwitchTab(true));
            scroll = BuildScroll(ui, panel, "Список для продажи", "shop.stock.scrollbar",
                new Rect(30, 193, 302, 437), RowHeight);
            unitPrice = ui.Label(panel, "", new Rect(30, 639, 330, 43), 19, Sage);
        }

        private void BuildInspection(Transform panel)
        {
            var card = ui.Block(panel, "Генотип", new Rect(381, 193, CreatureInspectionCard.Width,
                CreatureInspectionCard.Height), Linen).rectTransform;
            empty = ui.Label(card, "Выберите Физза, чтобы посмотреть генотип.", new Rect(30, 132, 667, 86), 24, Wood,
                TextAnchor.MiddleCenter);
            creatureDetails = new CreatureInspectionCard(ui, card, Vector2.zero, GetPortrait);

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
            purchaseFeedback.text = "";
            ShowComputerPage(ComputerPage.Shop);
            inventory.SetAvailable(false);
            view.gameObject.SetActive(true);
            ShowShopPage(false);
            RefreshRows();
            RefreshBalance();
            scroll.ScrollToTop();
        }

        private void Update()
        {
            if (!view.gameObject.activeSelf)
                return;

            if (computerPage == ComputerPage.HuntEncounter && GameMenu.AllowsGameplayInput)
                UpdateHuntEncounter();

            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + .25f;
                state.Synchronize();
                if (computerPage == ComputerPage.Shop &&
                    (observedRevision != state.HabitatRevision || observedHeldCount != state.HeldFizz.Count ||
                        observedEggCount != state.StoredEggs.Count))
                    RefreshRows();
                else if (computerPage == ComputerPage.Vet &&
                    (observedRevision != state.HabitatRevision || observedHeldCount != state.HeldFizz.Count))
                    RefreshVetList();

                if (computerPage == ComputerPage.Shop && (observedCoins != state.Coins || observedFoodPacks != state.FoodPacks))
                    RefreshBalance();
                else if (computerPage == ComputerPage.Technical)
                    RefreshTechnicalShop();
                else if (computerPage == ComputerPage.Listings)
                    RefreshListingsLive();
                else if (computerPage == ComputerPage.BaitShop)
                    RefreshBaitShop();
                else if (computerPage == ComputerPage.HuntSetup && observedHuntRevision != state.HabitatRevision)
                    RefreshHuntCompanions();
                else if (computerPage is ComputerPage.FrontDoor or ComputerPage.HuntSetup)
                    RefreshHuntCooldown();
                else if (computerPage == ComputerPage.HuntResult)
                    RefreshHuntResult();

                if (computerPage == ComputerPage.FrontDoor)
                    RefreshExhibitionDoor();
                else if (computerPage == ComputerPage.ExhibitionSetup)
                {
                    if (exhibitionRosterRevision != state.HabitatRevision)
                        RefreshExhibitionRoster();
                    else
                        RefreshExhibitionAvailability();
                }
            }

            if (!GameMenu.UseGameplayEscape())
                return;

            if (computerPage == ComputerPage.Shop && pendingSale != null)
                CancelSale();
            else if (computerPage == ComputerPage.Vet && pendingVetOrder.HasValue)
                CancelVetOrder();
            else if (computerPage == ComputerPage.Listings && pendingListingSale.HasValue)
                CancelListingSale();
            else if (computerPage == ComputerPage.HuntEncounter)
                OpenHuntSetup();
            else if (computerPage == ComputerPage.HuntResult)
                LeaveHuntResult();
            else if (computerPage == ComputerPage.HuntSetup)
                OpenFrontDoor();
            else if (computerPage is ComputerPage.ExhibitionSetup or ComputerPage.ExhibitionResult)
                LeaveExhibitions();
            else if (computerPage == ComputerPage.AwardStand)
                CloseAwardStand();
            else if (computerPage == ComputerPage.FrontDoor)
                Close();
            else if (computerPage != ComputerPage.Hub)
                OpenComputer();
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

            purchaseFeedback.text = "Пачка корма добавлена в инвентарь";
            RefreshBalance();
        }

        private void BuyCageUpgrade(FizzCageLevel level, string title)
        {
            if (!state.TryBuyCageUpgrade(level))
                return;

            purchaseFeedback.text = $"«{title}» установлено во всех клетках Физзов";
            RefreshBalance();
        }

        private void BuyCage()
        {
            if (!state.TryBuyCage())
                return;

            purchaseFeedback.text = $"Клетка {state.CageCount} установлена на стеллаже в питомнике";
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
            observedCoins = state.Coins;
            observedFoodPacks = state.FoodPacks;
            balance.text = $"Баланс · {CoinAmount(state.Coins)}";
            packs.text = $"Пачек в запасе · {state.FoodPacks}";
            buy.interactable = state.Coins >= FizzNurseryState.FoodPrice;
            bool rackFull = state.CageCount >= FizzNurseryState.MaxCageCount;
            rackOccupancy.text = rackFull ? "Стеллаж заполнен" : $"На стеллаже · {state.CageCount} / {FizzNurseryState.MaxCageCount}";
            buyCage.interactable = !rackFull && state.Coins >= FizzNurseryState.CagePrice;
            cageCapacity.text = $"Мест для яиц в клетке · {state.NestCapacity}";
            RefreshCageOffer(largeBedOffer, FizzCageLevel.LargeBed);
            RefreshCageOffer(hammockOffer, FizzCageLevel.Hammock);
            hammockOffer.Row.anchoredPosition = new Vector2(30,
                largeBedOffer.Row.gameObject.activeSelf ? -HammockOfferY : -LargeBedOfferY);
        }

        private void RefreshCageOffer((RectTransform Row, Button Buy, Text Requirement) offer, FizzCageLevel level)
        {
            bool available = state.IsNextCageUpgrade(level);
            offer.Row.gameObject.SetActive((int)state.CageLevel < (int)level);
            offer.Buy.interactable = available && state.Coins >= FizzNurseryState.CageUpgradePrice(level);
            offer.Requirement.text = available ? "" : "Сначала большая лежанка";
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

            Vector2 viewport = scroll.viewport.rect.size;
            scroll.content.sizeDelta = new Vector2(viewport.x, Mathf.Max(viewport.y, 5 + stock.Length * RowHeight));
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
            creatureDetails.Show(inspected.Fizz);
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
            }
        }

        private string Location(CreatureArchiveEntry pet) => state.SaleLocation(pet) switch
        {
            < 0 => "Без клетки",
            FizzNurseryState.MaxCageCount => "Клетка инкубатора",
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
            Destroy(standardBaitIcon);
            Destroy(strongBaitIcon);
            ReleaseHuntTextures();
            ReleaseAwardStand();
            ui?.Release();
        }
    }
}
