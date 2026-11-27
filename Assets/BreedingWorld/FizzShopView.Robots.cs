using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BreedingWorld.NurseryUI;
using static BreedingWorld.EggUi;

namespace BreedingWorld
{
    public sealed partial class FizzShopView
    {
        private static readonly Color MutedRobotOffer = Hex(0x7b826b);
        [SerializeField] private Sprite techBasicRobotArt, techAdvancedRobotArt;

        private readonly (Button Rent, Button Buy)[] robotOffers = new (Button, Button)[2];
        private readonly Button[] robotUpgradeOffers = new Button[FizzNurseryState.MaxRobotCount];
        private Text robotShopCount, robotShopFeedback, robotUpgradeEmpty, robotUpgradeCostHint;

        private void BuildRobotShop()
        {
            robotShopCount = ui.Label(robotShopPage, "", new Rect(618, 83, 490, 45), 22, Sage, TextAnchor.MiddleRight);
            for (int i = 0; i < robotOffers.Length; i++)
            {
                int level = i + 1;
                var row = ui.Block(robotShopPage, $"Робот уровня {level}", new Rect(30, 146 + i * 158, 1078, 142), Linen)
                    .rectTransform;
                var frame = ui.Block(row, "Робот", new Rect(16, 12, 118, 118), Paper);
                var art = Place(frame.transform, "Изображение", new Rect(4, 4, 110, 110)).gameObject.AddComponent<Image>();
                art.sprite = level == 1 ? techBasicRobotArt : techAdvancedRobotArt;
                art.preserveAspect = true;
                art.raycastTarget = false;
                ui.Label(row, $"Робот · Уровень {level}", new Rect(153, 11, 450, 43), 28, Wood, bold: true);
                ui.Label(row, level == 1 ? "Одна задача" : "Две задачи", new Rect(153, 57, 450, 31), 21, Sage);
                ui.Label(row, $"Поглаживание · +{level * 5}% счастья", new Rect(153, 91, 450, 31), 21, Sage);
                var rent = Action(ui, row, $"tech.robot.rent.{level}", new Rect(621, 47, 204, 49),
                    $"Аренда · {CoinAmount(FizzNurseryState.RobotPrice(level, true))}", () => AcquireRobot(level, true), 19);
                var buy = Action(ui, row, $"tech.robot.buy.{level}", new Rect(841, 47, 214, 49),
                    $"Купить · {CoinAmount(FizzNurseryState.RobotPrice(level, false))}", () => AcquireRobot(level, false), 19);
                robotOffers[i] = (rent, buy);
            }

            var upgrade = ui.Block(robotShopPage, "Улучшение робота", new Rect(30, 462, 1078, 142), Linen).rectTransform;
            ui.Label(upgrade, "Улучшение до 2-го уровня", new Rect(18, 8, 710, 38), 26, Wood, bold: true);
            ui.Label(upgrade, "Две задачи и +10% счастья за поглаживание.", new Rect(18, 47, 1000, 29), 21, Sage);
            robotUpgradeEmpty = ui.Label(upgrade, "Можно улучшить купленного робота 1-го уровня.",
                new Rect(18, 85, 1014, 42), 21, Sage);
            robotUpgradeCostHint = ui.Label(upgrade, "Не хватает монет", new Rect(745, 8, 309, 38),
                19, Sage, TextAnchor.MiddleRight);
            for (int i = 0; i < robotUpgradeOffers.Length; i++)
            {
                int slot = i;
                robotUpgradeOffers[i] = Action(ui, upgrade, $"tech.robot.upgrade.{i + 1}", new Rect(18, 85, 330, 43),
                    $"Улучшить робота {i + 1} · {CoinAmount(FizzNurseryState.RobotUpgradePrice)}",
                    () => UpgradeRobot(slot), 19);
            }
            ui.Label(robotShopPage, "Аренда оплачивается сразу, затем каждые 20 игровых минут.",
                new Rect(30, 613, 1078, 34), 21, Sage);
            robotShopFeedback = ui.Label(robotShopPage, "", new Rect(30, 652, 1078, 42), 22, Sage, bold: true);
        }

        private void RefreshRobotOffers()
        {
            robotShopCount.text = $"Роботов · {state.RobotCount} / {FizzNurseryState.MaxRobotCount}";
            for (int i = 0; i < robotOffers.Length; i++)
            {
                int level = i + 1;
                var (rent, buy) = robotOffers[i];
                rent.interactable = state.CanAcquireRobot(level, true);
                buy.interactable = state.CanAcquireRobot(level, false);
                rent.image.color = rent.interactable ? Sage : MutedRobotOffer;
                buy.image.color = buy.interactable ? Sage : MutedRobotOffer;
            }

            bool canAffordUpgrade = state.Coins >= FizzNurseryState.RobotUpgradePrice;
            int eligibleCount = 0;
            for (int i = 0; i < robotUpgradeOffers.Length; i++)
            {
                var offer = robotUpgradeOffers[i];
                bool eligible = state.RobotAt(i)?.CanUpgrade == true;
                offer.gameObject.SetActive(eligible);
                if (!eligible)
                    continue;

                offer.image.rectTransform.anchoredPosition = new Vector2(18 + eligibleCount * 348, -85);
                offer.interactable = canAffordUpgrade;
                offer.image.color = canAffordUpgrade ? Sage : MutedRobotOffer;
                eligibleCount++;
            }
            robotUpgradeEmpty.gameObject.SetActive(eligibleCount == 0);
            robotUpgradeCostHint.gameObject.SetActive(eligibleCount > 0 && !canAffordUpgrade);
        }

        private void AcquireRobot(int level, bool rented)
        {
            if (state.TryAcquireRobot(level, rented))
                robotShopFeedback.text = $"Робот уровня {level} в питомнике. Нажмите на него, чтобы назначить задачи.";
            RefreshTechnicalShop();
        }

        private void UpgradeRobot(int slot)
        {
            if (state.TryUpgradeRobot(slot))
            {
                EventSystem.current?.SetSelectedGameObject(null);
                robotShopFeedback.text = $"Робот {slot + 1} улучшен до 2-го уровня. Ему можно назначить вторую задачу.";
            }
            RefreshTechnicalShop();
        }
    }
}
