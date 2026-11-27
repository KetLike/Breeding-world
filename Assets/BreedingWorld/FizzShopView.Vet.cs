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
    public sealed partial class FizzShopView
    {
        private enum VetService { DnaAnalysis, Sterilization }

        private readonly List<(Button Button, RawImage Portrait, Text Name, Text Location)> vetRows = new();
        private CreatureArchiveEntry[] vetStock = Array.Empty<CreatureArchiveEntry>();
        private CreatureArchiveEntry vetTarget;
        private (CreatureArchiveEntry Target, VetService Service)? pendingVetOrder;
        private SmoothScrollRect vetScroll;
        private RectTransform vetDetails, vetConfirmation;
        private CanvasGroup vetControls;
        private RawImage vetPortrait;
        private TraitGrid vetGrades;
        private Button buyAnalysis, sterilize, vetConfirmButton, vetCancelButton;
        private Text vetBalance, vetName, vetStatus, vetAnalysis, vetEmpty, vetFeedback;
        private Text buyAnalysisLabel, sterilizeLabel, vetConfirmationTitle, vetConfirmationPrompt;

        private void BuildVet()
        {
            vetPage = Place(view, "Ветеринарная станция", ViewBounds);
            var panel = Panel(ui, vetPage, "Ветеринарная станция", new Rect(195, 163, 1146, 712));
            vetControls = panel.gameObject.AddComponent<CanvasGroup>();
            ui.Label(panel, "Ветеринарная станция", new Rect(30, 14, 617, 60), 35, Wood, bold: true);
            vetBalance = ui.Label(panel, "", new Rect(658, 17, 275, 53), 23, Wood, TextAnchor.MiddleRight, true);
            Action(ui, panel, "vet.back", new Rect(959, 21, 149, 48), "К компьютеру", OpenComputer, 19);
            ui.Label(panel, "Физзы", new Rect(30, 76, 355, 40), 24, Wood, bold: true);
            vetScroll = BuildScroll(ui, panel, "Список Физзов", "vet.scrollbar", new Rect(30, 121, 350, 535), RowHeight);

            var card = ui.Block(panel, "Услуги", new Rect(413, 121, 695, 535), Linen).rectTransform;
            vetEmpty = ui.Label(card, "", new Rect(20, 130, 655, 135), 24, Wood, TextAnchor.MiddleCenter);
            vetDetails = Place(card, "Карточка Физза", new Rect(0, 0, 695, 535));
            var frame = ui.Block(vetDetails, "Портрет", new Rect(21, 21, 154, 154), Paper).rectTransform;
            vetPortrait = Portrait(ui, frame, new Rect(10, 10, 134, 134));
            vetName = ui.Label(vetDetails, "", new Rect(195, 22, 225, 44), 30, Wood, bold: true);
            vetName.resizeTextForBestFit = true;
            vetName.resizeTextMinSize = 18;
            vetName.resizeTextMaxSize = 30;
            vetStatus = ui.Label(vetDetails, "", new Rect(197, 69, 224, 50), 20, Sage);
            vetAnalysis = ui.Label(vetDetails, "", new Rect(197, 119, 224, 41), 20, Sage);
            vetGrades = new TraitGrid(ui, vetDetails, vetPage, new Rect(438, 21, 73, 74), "vet.grade", cellColor: Paper);

            buyAnalysis = BuildVetOffer(195, "vet.dna", "Анализ ДНК", "Добавляет генотип Физза в архив геноскопа.",
                FizzNurseryState.DnaAnalysisPrice, () => BeginVetOrder(VetService.DnaAnalysis));
            buyAnalysisLabel = buyAnalysis.GetComponentInChildren<Text>();
            sterilize = BuildVetOffer(328, "vet.sterilize", "Стерилизация", "После процедуры Физз не сможет размножаться в клетке.",
                FizzNurseryState.SterilizationPrice, () => BeginVetOrder(VetService.Sterilization));
            sterilizeLabel = sterilize.GetComponentInChildren<Text>();
            vetFeedback = ui.Label(vetDetails, "", new Rect(22, 465, 651, 52), 21, Sage, bold: true);

            vetConfirmation = Place(vetPage, "Подтверждение заказа", ViewBounds);
            var dialog = Panel(ui, vetConfirmation, "Заказ услуги", new Rect(468, 346, 600, 332));
            vetConfirmationTitle = ui.Label(dialog, "", new Rect(30, 23, 532, 53), 29, Wood, bold: true);
            vetConfirmationPrompt = ui.Label(dialog, "", new Rect(30, 84, 532, 125), 22, Wood);
            vetCancelButton = Action(ui, dialog, "vet.cancel", new Rect(244, 244, 145, 48), "Отмена", CancelVetOrder);
            vetConfirmButton = Action(ui, dialog, "vet.confirm", new Rect(400, 244, 164, 48), "Подтвердить", ConfirmVetOrder, 18);
            vetConfirmation.gameObject.SetActive(false);
        }

        private Button BuildVetOffer(float y, string id, string title, string description, int price,
            UnityEngine.Events.UnityAction order)
        {
            var offer = ui.Block(vetDetails, title, new Rect(21, y, 653, 119), Paper).rectTransform;
            ui.Label(offer, title, new Rect(14, 12, 380, 37), 25, Wood, bold: true);
            ui.Label(offer, description, new Rect(14, 49, 385, 57), 18, Sage);
            return Action(ui, offer, id, new Rect(408, 35, 229, 50), VetOrderLabel(price), order, 19);
        }

        private static string VetOrderLabel(int price) => $"Заказать · {CoinAmount(price)}";

        private void OpenVet()
        {
            state.Synchronize();
            vetTarget = null;
            vetFeedback.text = "";
            CancelVetOrder();
            ShowComputerPage(ComputerPage.Vet);
            RefreshVetList();
            vetScroll.ScrollToTop();
        }

        private void RefreshVetList()
        {
            observedRevision = state.HabitatRevision;
            observedHeldCount = state.HeldFizz.Count;
            vetStock = state.OwnedFizz.OrderBy(state.SaleLocation).ToArray();
            if (!vetStock.Contains(vetTarget))
                vetTarget = null;

            while (vetRows.Count < vetStock.Length)
            {
                int index = vetRows.Count;
                var button = ui.Button(vetScroll.content, "", new Rect(5, 5 + index * RowHeight, 340, 64), Paper,
                    () => SelectVetTarget(index));
                var portrait = Portrait(ui, button.transform, new Rect(9, 4, 56, 56));
                var name = ui.Label(button.transform, "", new Rect(76, 3, 250, 32), 20, Wood, bold: true);
                var location = ui.Label(button.transform, "", new Rect(76, 34, 250, 25), 17, Sage);
                vetRows.Add((button, portrait, name, location));
            }

            for (int i = 0; i < vetRows.Count; i++)
            {
                var row = vetRows[i];
                row.Button.gameObject.SetActive(i < vetStock.Length);
                if (i >= vetStock.Length)
                    continue;

                var pet = vetStock[i];
                row.Button.name = $"vet.fizz.{pet.Id}";
                row.Name.text = pet.Name;
                row.Location.text = Location(pet);
                SetPicture(row.Portrait, GetPortrait(pet));
            }

            Vector2 viewport = vetScroll.viewport.rect.size;
            vetScroll.content.sizeDelta = new Vector2(viewport.x, Mathf.Max(viewport.y, 5 + vetStock.Length * RowHeight));
            RefreshVetDetails();
        }

        private void SelectVetTarget(int index)
        {
            if (pendingVetOrder.HasValue || index >= vetStock.Length)
                return;

            vetTarget = vetStock[index];
            vetGrades.HideTooltip();
            vetFeedback.text = "";
            RefreshVetDetails();
        }

        private void RefreshVetDetails()
        {
            for (int i = 0; i < vetStock.Length; i++)
                vetRows[i].Button.image.color = vetStock[i] == vetTarget ? Chosen : Paper;

            vetBalance.text = $"Баланс · {CoinAmount(state.Coins)}";
            vetDetails.gameObject.SetActive(vetTarget != null);
            vetGrades.Show(vetTarget?.Genotype);
            vetEmpty.enabled = vetTarget == null;
            vetEmpty.text = vetStock.Length == 0 ? "В питомнике пока нет Физзов." : "Выберите Физза, чтобы заказать услугу.";
            if (vetTarget == null)
                return;

            SetPicture(vetPortrait, GetPortrait(vetTarget));
            vetName.text = vetTarget.Name;
            vetStatus.text = vetTarget.IsSterilized ? $"{Location(vetTarget)} · Стерилизован" : Location(vetTarget);
            vetAnalysis.text = vetTarget.Analysis == null ? "Анализа ДНК пока нет" : $"Анализ ДНК · {vetTarget.Analysis.Code}";
            buyAnalysisLabel.text = vetTarget.Analysis == null ? VetOrderLabel(FizzNurseryState.DnaAnalysisPrice) : "Анализ проведен";
            buyAnalysis.interactable = state.CanBuyDnaAnalysis(vetTarget);
            sterilizeLabel.text = vetTarget.IsSterilized ? "Стерилизовано" : VetOrderLabel(FizzNurseryState.SterilizationPrice);
            sterilize.interactable = state.CanSterilize(vetTarget);
        }

        private void BeginVetOrder(VetService service)
        {
            bool isAnalysis = service == VetService.DnaAnalysis;
            if (pendingVetOrder.HasValue || !(isAnalysis ? state.CanBuyDnaAnalysis(vetTarget) : state.CanSterilize(vetTarget)))
                return;

            pendingVetOrder = (vetTarget, service);
            vetGrades.HideTooltip();
            int price = isAnalysis ? FizzNurseryState.DnaAnalysisPrice : FizzNurseryState.SterilizationPrice;
            vetConfirmationTitle.text = isAnalysis ? "Подтвердить анализ ДНК" : "Подтвердить стерилизацию";
            string effect = isAnalysis ? "Результат появится в архиве геноскопа."
                : "После процедуры Физз больше не сможет размножаться в питомнике.";
            vetConfirmationPrompt.text = $"{vetTarget.Name} · {CoinAmount(price)}\n{effect}";
            string id = isAnalysis ? "vet.dna" : "vet.sterilize";
            vetCancelButton.name = $"{id}.cancel";
            vetConfirmButton.name = $"{id}.confirm";
            EventSystem.current?.SetSelectedGameObject(null);
            vetControls.interactable = vetControls.blocksRaycasts = false;
            vetConfirmation.gameObject.SetActive(true);
        }

        private void CancelVetOrder()
        {
            pendingVetOrder = null;
            vetConfirmation.gameObject.SetActive(false);
            vetControls.interactable = vetControls.blocksRaycasts = true;
            EventSystem.current?.SetSelectedGameObject(null);
        }

        private void ConfirmVetOrder()
        {
            if (!pendingVetOrder.HasValue)
                return;

            var (target, service) = pendingVetOrder.Value;
            bool isAnalysis = service == VetService.DnaAnalysis;
            bool completed = isAnalysis ? state.TryBuyDnaAnalysis(target) : state.TrySterilize(target);
            CancelVetOrder();
            vetFeedback.text = !completed ? "Услуга недоступна" : isAnalysis
                ? $"Анализ {target.Analysis.Code} добавлен в геноскоп" : "Стерилизация завершена";
            RefreshVetList();
        }
    }
}
