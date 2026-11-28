using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static BreedingWorld.EggUi;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    public sealed partial class FizzShopView
    {
        private const string BaitShopName = "Лавка следопыта";
        [SerializeField] private Texture2D baitShopCardArt;

        private readonly List<(Button Tab, RectTransform Page)> baitShopTabs = new();
        private readonly List<(HuntBait Bait, Button Buy, Text Stock, Text Requirement)> baitOffers = new();
        private readonly Dictionary<HuntBait, Button> huntBaitButtons = new();
        private readonly Dictionary<CreatureTrait, Button> huntBaitTraitButtons = new();
        private RectTransform baitShopPage, huntBaitSelection;
        private Text baitBalance, baitFeedback, huntBaitOdds, huntBaitNote, huntTraitHeading;
        private Button noBaitButton;
        private Texture2D standardBaitIcon, strongBaitIcon;
        private HuntBait huntBait;
        private CreatureTrait huntSoughtTrait;

        private void BuildBaitShop()
        {
            standardBaitIcon = BuildBaitIcon("Обычная приманка", Hex(0x74904f), Hex(0xaebe77));
            strongBaitIcon = BuildBaitIcon("Усиленная приманка", Hex(0xbb7741), Hex(0xe7ae63));
            baitShopPage = Place(view, BaitShopName, ViewBounds);
            var panel = Panel(ui, baitShopPage, BaitShopName, new Rect(195, 163, 1146, 712));
            ui.Label(panel, BaitShopName, new Rect(30, 14, 592, 60), 35, Wood, bold: true);
            baitBalance = ui.Label(panel, "", new Rect(659, 17, 274, 53), 23, Wood, TextAnchor.MiddleRight, true);
            Action(ui, panel, "bait.back", new Rect(959, 21, 149, 48), "К компьютеру", OpenComputer, 19);
            foreach (var offers in HuntBait.Catalogue.GroupBy(bait => bait.Species))
            {
                CreatureSpecies species = offers.Key;
                string tabLabel = species.Id == CreatureSpecies.Fizz.Id ? "Физзы" : species.Name;
                int tabIndex = baitShopTabs.Count;
                var tab = Action(ui, panel, $"bait.tab.{species.Id}", new Rect(30 + tabIndex * 176, 83, 164, 45), tabLabel,
                    () => SelectBaitShopTab(tabIndex));
                var page = Place(panel, tabLabel, new Rect(0, 0, 1138, 704));
                baitShopTabs.Add((tab, page));

                int y = 157;
                foreach (HuntBait bait in offers)
                {
                    BuildBaitOffer(page, y, bait);
                    y += 180;
                }
            }
            baitFeedback = ui.Label(panel, "", new Rect(30, 617, 1078, 54), 21, Sage, bold: true);
        }

        private static Texture2D BuildBaitIcon(string name, Color liquid, Color highlight) => MakePixelIcon(name, new[]
        {
            "............", "...dddddd...", "...dccccd...", "...dddddd...", "....dhhd....", "...dhhhhd...",
            "..dhhhhhhd..", "..dhlllqld..", "..dhppppld..", "..dhppppld..", "..dlllllld..", "..dlllllld..",
            "...dddddd...", "............"
        }, ".dchlqp", new[] { Color.clear, Hex(0x4f3a28), Hex(0x9e6942), Hex(0xece4bf),
            liquid, highlight, Paper });

        private void BuildBaitOffer(Transform page, int y, HuntBait bait)
        {
            var row = ui.Block(page, bait.ShortName, new Rect(30, y, 1078, 155), Linen).rectTransform;
            var well = ui.Block(row, "Флакон", new Rect(18, 16, 123, 123), Paper);
            ui.Picture(well.transform, "Приманка", new Rect(10, 10, 103, 103),
                bait.RequiredRating > 1 ? strongBaitIcon : standardBaitIcon);
            ui.Label(row, $"{bait.ShortName} приманка", new Rect(163, 15, 550, 40), 27, Wood, bold: true);
            ui.Label(row, $"Шансы выбранного параметра · {bait.Odds.Description}",
                new Rect(163, 60, 608, 36), 20, Sage);
            var stock = ui.Label(row, "", new Rect(163, 100, 550, 34), 20, Wood);
            var buy = Action(ui, row, $"bait.buy.{bait.Id}", new Rect(793, 31, 261, 52),
                $"Купить · {CoinAmount(bait.Price)}", () => BuyHuntBait(bait), 20);
            var requirement = ui.Label(row, "", new Rect(729, 90, 325, 39), 18, Sage, TextAnchor.MiddleRight);
            baitOffers.Add((bait, buy, stock, requirement));
        }

        private void OpenBaitShop()
        {
            state.Synchronize();
            ShowComputerPage(ComputerPage.BaitShop);
            SelectBaitShopTab(0);
            RefreshBaitShop();
        }

        private void SelectBaitShopTab(int selected)
        {
            for (int i = 0; i < baitShopTabs.Count; i++)
            {
                var (tab, page) = baitShopTabs[i];
                tab.image.color = i == selected ? Sage : Wood;
                page.gameObject.SetActive(i == selected);
            }
            baitFeedback.text = "";
        }

        private void RefreshBaitShop()
        {
            baitBalance.text = $"Баланс · {CoinAmount(state.Coins)}";
            foreach (var (bait, buy, stock, requirement) in baitOffers)
            {
                stock.text = $"В запасе · {state.HuntBaitCount(bait)}";
                buy.interactable = state.CanBuyHuntBait(bait);
                requirement.text = state.NurseryRatingLevel < bait.RequiredRating
                    ? $"Требуется рейтинг · уровень {bait.RequiredRating}"
                    : state.Coins < bait.Price ? "Не хватает монет" : "";
            }
        }

        private void BuyHuntBait(HuntBait bait)
        {
            if (!state.TryBuyHuntBait(bait))
                return;

            baitFeedback.text = $"В запас добавлена приманка · {bait.ShortName.ToLowerInvariant()}";
            RefreshBaitShop();
        }

        private void BuildHuntBaitSelection(Transform panel)
        {
            huntBaitSelection = Place(panel, "Приманка и параметр поиска", new Rect(30, 398, 344, 266));
            ui.Label(huntBaitSelection, "Приманка", new Rect(0, 0, 344, 31), 22, Wood, bold: true);
            noBaitButton = Action(ui, huntBaitSelection, "hunt.bait.none", new Rect(0, 36, 60, 39), "Без",
                () => SelectHuntBait(null), 17);
            foreach (var group in HuntBait.Catalogue.GroupBy(bait => bait.Species))
            {
                int x = 68;
                foreach (HuntBait bait in group)
                {
                    huntBaitButtons.Add(bait, Action(ui, huntBaitSelection, $"hunt.bait.{bait.Id}",
                        new Rect(x, 36, 134, 39), "", () => SelectHuntBait(bait), 17));
                    x += 142;
                }
            }
            huntTraitHeading = ui.Label(huntBaitSelection, "Параметр поиска", new Rect(0, 80, 344, 24), 18, Wood, bold: true);
            foreach (var (trait, label) in InspectorTraits)
            {
                huntBaitTraitButtons.Add(trait, Action(ui, huntBaitSelection, $"hunt.bait.trait.{trait}",
                    new Rect(0, 0, 168, 34), label, () =>
                    {
                        if (!NeedsHuntTrait || !HuntSearch.SupportsTrait(huntTarget, trait))
                            return;
                        huntSoughtTrait = trait;
                        RefreshHuntBaitSelection();
                        RefreshHuntCooldown();
                    }, 17));
            }
            huntBaitOdds = ui.Label(huntBaitSelection, "", new Rect(0, 167, 344, 32), 20, Wood, bold: true);
            huntBaitNote = ui.Label(huntBaitSelection, "", new Rect(0, 204, 344, 43), 17, Sage);
            huntBaitSelection.gameObject.SetActive(false);
        }

        private void SelectHuntBait(HuntBait bait)
        {
            if (bait != null && (bait.Species.Id != huntTarget?.Id || state.HuntBaitCount(bait) == 0))
                return;

            huntBait = bait;
            RefreshHuntBaitSelection();
            RefreshHuntCooldown();
        }

        private void RefreshHuntBaitSelection()
        {
            if (huntBait != null && (huntBait.Species.Id != huntTarget?.Id || state.HuntBaitCount(huntBait) == 0))
                huntBait = null;
            bool needsTrait = NeedsHuntTrait;
            if (!needsTrait || !HuntSearch.SupportsTrait(huntTarget, huntSoughtTrait))
                huntSoughtTrait = CreatureTrait.None;

            huntBaitSelection.gameObject.SetActive(huntTarget != null);
            if (huntTarget == null)
                return;

            noBaitButton.image.color = huntBait == null ? Sage : Wood;
            huntTraitHeading.gameObject.SetActive(needsTrait);
            foreach (var (bait, button) in huntBaitButtons)
            {
                button.gameObject.SetActive(bait.Species.Id == huntTarget.Id);
                int stock = state.HuntBaitCount(bait);
                button.interactable = stock > 0;
                button.image.color = huntBait == bait ? Sage : Wood;
                button.GetComponentInChildren<Text>().text = $"{bait.ShortName} · {stock}";
            }

            int index = 0;
            foreach (var (trait, _) in InspectorTraits)
            {
                Button button = huntBaitTraitButtons[trait];
                bool supported = needsTrait && HuntSearch.SupportsTrait(huntTarget, trait);
                button.gameObject.SetActive(supported);
                if (!supported)
                    continue;
                button.image.color = huntSoughtTrait == trait ? Sage : Wood;
                button.GetComponent<RectTransform>().anchoredPosition =
                    new Vector2(index % 2 * 176, -108 - index / 2 * 39);
                index++;
            }

            int oddsY = needsTrait ? 108 + (index + 1) / 2 * 39 : 89;
            huntBaitOdds.rectTransform.anchoredPosition = new Vector2(0, -oddsY);
            huntBaitOdds.text = CurrentHuntOdds.Description;
            huntBaitNote.rectTransform.anchoredPosition = new Vector2(0, -oddsY - 33);
            huntBaitNote.text = needsTrait && huntSoughtTrait == CreatureTrait.None ? "Выберите параметр поиска."
                : huntBait != null ? "Приманка расходуется при выходе."
                : needsTrait ? "" : "Приманки продаются в «Лавке следопыта».";
        }
    }
}
