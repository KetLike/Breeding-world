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
        private SaleItem[] pendingSale;
        private RectTransform confirmation;
        private CanvasGroup shopControls;
        private SmoothScrollRect reviewScroll;
        private Button bulkButton, selectAll, sell;
        private Text bulkLabel, sellLabel, unitPrice, selectedCount, feedback, saleSummary, saleTotal;

        private void BuildSaleActions(RectTransform panel)
        {
            feedback = ui.Label(panel, "", new Rect(381, 145, 727, 36), 18, Sage, bold: true);
            bulkButton = Action(ui, panel, "shop.bulk", new Rect(381, 639, 228, 48), "Массовая продажа", ToggleBulk, 19);
            bulkLabel = bulkButton.GetComponentInChildren<Text>();
            selectAll = Action(ui, panel, "shop.select-all", new Rect(620, 639, 145, 48), "Выбрать все", SelectAll, 19);
            selectedCount = ui.Label(panel, "", new Rect(772, 639, 120, 48), 18, Sage, TextAnchor.MiddleCenter);
            sell = Action(ui, panel, "shop.sell", new Rect(900, 639, 208, 48), "Продать", BeginSale, 19);
            sellLabel = sell.GetComponentInChildren<Text>();
        }

        private void BuildConfirmation()
        {
            confirmation = Place(shopPage, "Подтверждение продажи", ViewBounds);
            var panel = Panel(ui, confirmation, "Проверка продажи", new Rect(392, 216, 752, 592));
            ui.Label(panel, "Подтверждение продажи", new Rect(28, 18, 688, 56), 31, Wood, bold: true);
            saleSummary = ui.Label(panel, "", new Rect(28, 77, 686, 42), 20, Sage);
            reviewScroll = BuildScroll(ui, panel, "Список подтверждения", "shop.confirm.scrollbar",
                new Rect(28, 126, 656, 325), RowHeight);
            saleTotal = ui.Label(panel, "", new Rect(28, 470, 688, 41), 24, Wood, bold: true);
            Action(ui, panel, "shop.sell.cancel", new Rect(367, 516, 151, 48), "Отмена", CancelSale);
            Action(ui, panel, "shop.sell.confirm", new Rect(532, 516, 184, 48), "Подтвердить", ConfirmSale, 19);
            confirmation.gameObject.SetActive(false);
        }

        private void ToggleBulk()
        {
            bulk = !bulk;
            marked.Clear();
            feedback.text = "";
            HighlightRows();
            RefreshSaleActions();
        }

        private void SelectAll()
        {
            foreach (SaleItem item in stock)
                marked.Add(item.Key);

            feedback.text = "";
            HighlightRows();
            RefreshSaleActions();
        }

        private SaleItem[] SelectedItems()
        {
            if (!bulk)
                return inspected.Key == null ? System.Array.Empty<SaleItem>() : new[] { inspected };

            return state.OwnedFizz.OrderBy(state.SaleLocation).Select(pet => new SaleItem(pet))
                .Concat(state.StoredEggs.Select((egg, index) => new SaleItem(egg, index + 1)))
                .Where(item => marked.Contains(item.Key)).ToArray();
        }

        private void RefreshSaleActions()
        {
            SaleItem[] selection = SelectedItems();
            bulkLabel.text = bulk ? "Массовая · включена" : "Массовая продажа";
            bulkButton.image.color = bulk ? Wood : Sage;
            selectAll.gameObject.SetActive(bulk);
            selectAll.interactable = bulk && stock.Any(item => !marked.Contains(item.Key));
            selectedCount.text = bulk ? $"Выбрано · {selection.Length}" : "";
            sell.interactable = selection.Length > 0;
            sellLabel.text = selection.Length == 0 ? "Продать" : $"Продать · {CoinAmount(selection.Sum(item => item.Price))}";
        }

        private void BeginSale()
        {
            if (pendingSale != null)
                return;

            SaleItem[] selection = SelectedItems();
            if (selection.Length == 0)
                return;

            pendingSale = selection;
            feedback.text = "";
            scroll.StopWheel();
            scroll.StopMovement();
            SetShopInput(false);
            confirmation.gameObject.SetActive(true);
            BuildReviewRows();
            reviewScroll.ScrollToTop();
        }

        private void BuildReviewRows()
        {
            foreach (Transform row in reviewScroll.content)
            {
                row.gameObject.SetActive(false);
                Destroy(row.gameObject);
            }

            for (int i = 0; i < pendingSale.Length; i++)
            {
                SaleItem item = pendingSale[i];
                var row = ui.Block(reviewScroll.content, $"Позиция {i + 1}", new Rect(5, 5 + i * RowHeight, 646, 64),
                    Paper).rectTransform;
                SetItemPicture(BuildSaleIcon(row, new Rect(10, 5, 54, 54)), item);
                ui.Label(row, item.Name, new Rect(77, 3, 422, 31), 21, Wood, bold: true);
                if (item.Egg != null)
                    BuildEggParents(ui, row, new Rect(77, 32, 418, 27), 17, Wood, Linen, GetPortrait)(item.Egg);
                else
                    ui.Label(row, Location(item.Fizz), new Rect(77, 34, 431, 24), 17, Sage);
                ui.Label(row, CoinAmount(item.Price), new Rect(503, 0, 127, 64), 19, Wood, TextAnchor.MiddleRight, true);
            }

            reviewScroll.content.sizeDelta = new Vector2(656, Mathf.Max(325, 5 + pendingSale.Length * RowHeight));
            saleSummary.text = $"Проверьте выбранное · {pendingSale.Length}";
            saleTotal.text = $"К зачислению · {CoinAmount(pendingSale.Sum(item => item.Price))}";
        }

        private void SetShopInput(bool enabled)
        {
            EventSystem.current?.SetSelectedGameObject(null);
            shopControls.interactable = shopControls.blocksRaycasts = enabled;
        }

        private void CancelSale()
        {
            pendingSale = null;
            confirmation.gameObject.SetActive(false);
            SetShopInput(true);
        }

        private void ConfirmSale()
        {
            SaleItem[] selection = pendingSale;
            if (selection == null)
                return;

            CreatureArchiveEntry[] pets = selection.Where(item => item.Fizz != null).Select(item => item.Fizz).ToArray();
            FizzEgg[] eggs = selection.Where(item => item.Egg != null).Select(item => item.Egg).ToArray();
            bool sold = state.TrySell(pets, eggs, out int payout);
            CancelSale();
            if (sold)
            {
                inspected = default;
                marked.Clear();
                feedback.text = $"Продано · {selection.Length} · +{CoinAmount(payout)}";
            }
            else
            {
                feedback.text = "Список изменился. Проверьте выбор ещё раз.";
            }
            RefreshRows();
            RefreshBalance();
        }
    }
}
