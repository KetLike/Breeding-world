using UnityEngine;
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
        private Text robotShopCount, robotShopFeedback;

        private void BuildRobotShop()
        {
            robotShopCount = ui.Label(robotShopPage, "", new Rect(618, 83, 490, 45), 22, Sage, TextAnchor.MiddleRight);
            for (int i = 0; i < robotOffers.Length; i++)
            {
                int level = i + 1;
                var row = ui.Block(robotShopPage, $"Робот уровня {level}", new Rect(30, 146 + i * 200, 1078, 178), Linen)
                    .rectTransform;
                var frame = ui.Block(row, "Робот", new Rect(16, 16, 146, 146), Paper);
                var art = Place(frame.transform, "Изображение", new Rect(4, 4, 138, 138)).gameObject.AddComponent<Image>();
                art.sprite = level == 1 ? techBasicRobotArt : techAdvancedRobotArt;
                art.preserveAspect = true;
                art.raycastTarget = false;
                ui.Label(row, $"Робот · Уровень {level}", new Rect(182, 19, 424, 43), 28, Wood, bold: true);
                ui.Label(row, level == 1 ? "Одна задача" : "Две задачи", new Rect(182, 69, 424, 33), 21, Sage);
                ui.Label(row, $"Поглаживание · +{level * 5}% счастья", new Rect(182, 106, 424, 33), 21, Sage);
                var rent = Action(ui, row, $"tech.robot.rent.{level}", new Rect(621, 65, 204, 49),
                    $"Аренда · {CoinAmount(FizzNurseryState.RobotPrice(level, true))}", () => AcquireRobot(level, true), 19);
                var buy = Action(ui, row, $"tech.robot.buy.{level}", new Rect(841, 65, 214, 49),
                    $"Купить · {CoinAmount(FizzNurseryState.RobotPrice(level, false))}", () => AcquireRobot(level, false), 19);
                robotOffers[i] = (rent, buy);
            }
            ui.Label(robotShopPage, "Аренда оплачивается сразу, затем каждые 20 игровых минут.",
                new Rect(30, 548, 1078, 44), 21, Sage);
            robotShopFeedback = ui.Label(robotShopPage, "", new Rect(30, 628, 1078, 50), 22, Sage, bold: true);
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
        }

        private void AcquireRobot(int level, bool rented)
        {
            if (state.TryAcquireRobot(level, rented))
                robotShopFeedback.text = $"Робот уровня {level} в питомнике. Нажмите на него, чтобы назначить задачи.";
            RefreshTechnicalShop();
        }
    }
}
