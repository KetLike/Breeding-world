using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static BreedingWorld.NurseryUI;
using static BreedingWorld.EggUi;

namespace BreedingWorld
{
    public sealed partial class FizzShopView
    {
        private (Button Button, Text Price, Text Requirement) incubatorOffer, slotsOffer, previewOffer, genoscopeOffer;
        private Text technicalBalance, technicalFeedback;
        private RectTransform equipmentPage, robotShopPage;
        private Button equipmentTab, robotShopTab;

        private void BuildTechnicalShop()
        {
            technicalPage = Place(view, "Техническая лавка", ViewBounds);
            var panel = Panel(ui, technicalPage, "Техническая лавка", new Rect(195, 163, 1146, 712));
            ui.Label(panel, "Техническая лавка", new Rect(30, 14, 617, 60), 35, Wood, bold: true);
            technicalBalance = ui.Label(panel, "", new Rect(658, 17, 275, 53), 23, Wood, TextAnchor.MiddleRight, true);
            Action(ui, panel, "tech.back", new Rect(959, 21, 149, 48), "К компьютеру", OpenComputer, 19);
            equipmentTab = Action(ui, panel, "tech.tab.equipment", new Rect(30, 83, 205, 45), "Оборудование",
                () => SelectTechnicalTab(false));
            robotShopTab = Action(ui, panel, "tech.tab.robots", new Rect(246, 83, 245, 45), "Роботы-помощники",
                () => SelectTechnicalTab(true));
            equipmentPage = Place(panel, "Оборудование", new Rect(0, 0, 1138, 704));
            robotShopPage = Place(panel, "Роботы-помощники", new Rect(0, 0, 1138, 704));

            incubatorOffer = BuildEquipmentOffer(equipmentPage, 143, "tech.buy.incubator", "Инкубатор",
                "Две ячейки для яиц. Скорость инкубации ×2.",
                () => BuyIncubatorLevel(IncubatorLevel.Basic, "Инкубатор установлен в лаборатории"));
            slotsOffer = BuildEquipmentOffer(equipmentPage, 258, "tech.buy.incubator.slots", "Дополнительные ячейки",
                "Добавляет две ячейки. Всего можно инкубировать четыре яйца.",
                () => BuyIncubatorLevel(IncubatorLevel.Expanded, "В инкубаторе открыты ещё две ячейки"));
            previewOffer = BuildEquipmentOffer(equipmentPage, 373, "tech.buy.incubator.preview", "Предпросмотр детёнышей",
                "Показывает портрет и генокод детёныша в занятой ячейке.",
                () => BuyIncubatorLevel(IncubatorLevel.Preview, "Открыт предпросмотр детёнышей и генокодов"));
            genoscopeOffer = BuildEquipmentOffer(equipmentPage, 488, "tech.buy.genoscope", "Геноскоп",
                "Симулирует скрещивание по анализам из архива.", BuyGenoscope);
            technicalFeedback = ui.Label(equipmentPage, "", new Rect(30, 633, 1078, 45), 22, Sage, bold: true);
            BuildRobotShop();
        }

        private (Button Button, Text Price, Text Requirement) BuildEquipmentOffer(Transform panel, float y,
            string id, string title, string description, UnityAction purchase)
        {
            var row = ui.Block(panel, title, new Rect(30, y, 1078, 101), Linen).rectTransform;
            ui.Label(row, title, new Rect(23, 8, 720, 38), 27, Wood, bold: true);
            ui.Label(row, description, new Rect(23, 48, 720, 39), 20, Sage);
            var button = Action(ui, row, id, new Rect(801, 15, 253, 48), "", purchase, 21);
            var requirement = ui.Label(row, "", new Rect(751, 64, 303, 28), 18, Sage, TextAnchor.MiddleRight);
            return (button, button.GetComponentInChildren<Text>(), requirement);
        }

        private void OpenTechnicalShop()
        {
            technicalFeedback.text = "";
            robotShopFeedback.text = "";
            ShowComputerPage(ComputerPage.Technical);
            SelectTechnicalTab(false);
            RefreshTechnicalShop();
        }

        private void SelectTechnicalTab(bool robots)
        {
            equipmentPage.gameObject.SetActive(!robots);
            robotShopPage.gameObject.SetActive(robots);
            equipmentTab.image.color = robots ? Wood : Sage;
            robotShopTab.image.color = robots ? Sage : Wood;
        }

        private void RefreshTechnicalShop()
        {
            technicalBalance.text = $"Баланс · {CoinAmount(state.Coins)}";
            IncubatorLevel level = state.CurrentIncubatorLevel;
            RefreshEquipmentOffer(incubatorOffer, FizzNurseryState.IncubatorPrice(IncubatorLevel.Basic), state.HasIncubator,
                state.CanBuyIncubatorLevel(IncubatorLevel.Basic));
            RefreshEquipmentOffer(slotsOffer, FizzNurseryState.IncubatorPrice(IncubatorLevel.Expanded),
                (int)level >= (int)IncubatorLevel.Expanded, state.CanBuyIncubatorLevel(IncubatorLevel.Expanded),
                state.HasIncubator ? "" : "Сначала купите инкубатор");
            RefreshEquipmentOffer(previewOffer, FizzNurseryState.IncubatorPrice(IncubatorLevel.Preview),
                state.HasIncubatorPreview, state.CanBuyIncubatorLevel(IncubatorLevel.Preview),
                (int)level < (int)IncubatorLevel.Expanded ? "Сначала добавьте две ячейки" : "");
            RefreshEquipmentOffer(genoscopeOffer, FizzNurseryState.GenoscopePrice, state.HasGenoscope, state.CanBuyGenoscope,
                state.HasIncubator ? "" : "Сначала купите инкубатор");
            RefreshRobotOffers();
        }

        private void RefreshEquipmentOffer((Button Button, Text Price, Text Requirement) offer,
            int price, bool purchased, bool available, string requirement = "")
        {
            offer.Button.interactable = available;
            offer.Price.text = purchased ? "Куплено" : $"Купить · {CoinAmount(price)}";
            offer.Requirement.text = purchased || available ? "" : requirement.Length > 0 ? requirement : "Не хватает монет";
        }

        private void BuyIncubatorLevel(IncubatorLevel level, string feedback)
        {
            if (!state.TryBuyIncubatorLevel(level))
                return;

            technicalFeedback.text = feedback;
            RefreshTechnicalShop();
        }

        private void BuyGenoscope()
        {
            if (!state.TryBuyGenoscope())
                return;

            technicalFeedback.text = "Геноскоп установлен в лаборатории";
            RefreshTechnicalShop();
        }
    }
}
