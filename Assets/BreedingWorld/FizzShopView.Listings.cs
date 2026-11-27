using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BreedingWorld.EggUi;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    public sealed partial class FizzShopView
    {
        private const float RatingBarWidth = 139;
        private const float ListingViewportHeight = 473;
        private const float OfferRowHeight = 110;
        private const string NoListingPrompt = "Выберите объявление";
        private readonly (Button Button, Text Buyer, Text Price, Text Count, Text Pin)[] listingRows =
            new (Button, Text, Text, Text, Text)[FizzNurseryState.MaxBuyerListingCount];
        private readonly (GameObject Row, Text Requirement, Text Match)[] listingRequirements =
            new (GameObject, Text, Text)[BuyerListing.MaxExtraRequirements + 1];
        private readonly List<(Button Button, RawImage Portrait, Text Name, Text Location, Text Price)> listingCandidates = new();
        private CreatureArchiveEntry[] candidatePets = Array.Empty<CreatureArchiveEntry>();
        private CreatureArchiveEntry listingPet;
        private BuyerListing selectedListing;
        private IReadOnlyList<BuyerListing> visibleListings;

        private SmoothScrollRect listingScroll, offerScroll;
        private CanvasGroup listingControls;
        private RectTransform listingConfirmation;
        private RectTransform listingRatingFill, listingRequirementDetails;
        private (BuyerListing Listing, CreatureArchiveEntry Pet, int Price)? pendingListingSale;
        private Button listingSell, listingPin;
        private Text listingRating, listingRatingProgress, listingBalance, listingEmpty, listingMatch, listingSellLabel,
            listingFeedback, listingPrompt;
        private Text offerTimer, offerCount, offerEmpty, listingPinCount, listingPinLabel, listingRequirementsEmpty;

        private void BuildListings()
        {
            listingsPage = Place(view, "Площадка объявлений", ViewBounds);
            var panel = Panel(ui, listingsPage, "Площадка объявлений", new Rect(195, 163, 1146, 712));
            listingControls = panel.gameObject.AddComponent<CanvasGroup>();
            ui.Label(panel, "Площадка объявлений", new Rect(30, 14, 440, 60), 35, Wood, bold: true);
            listingRating = ui.Label(panel, "", new Rect(484, 13, 247, 30), 21, Sage, bold: true);
            var ratingTrack = ui.Block(panel, "Шкала рейтинга", new Rect(484, 51, RatingBarWidth, 10), Linen, false);
            listingRatingFill = ui.Block(ratingTrack.transform, "Прогресс", new Rect(0, 0, 0, 10), Sage, false).rectTransform;
            listingRatingProgress = ui.Label(panel, "", new Rect(630, 42, 101, 27), 18, Sage, TextAnchor.MiddleRight);
            listingBalance = ui.Label(panel, "", new Rect(746, 17, 188, 53), 21, Wood, TextAnchor.MiddleRight, true);
            Action(ui, panel, "listings.back", new Rect(959, 21, 149, 48), "К компьютеру", OpenComputer, 19);

            ui.Label(panel, "Покупатели", new Rect(30, 88, 145, 38), 23, Wood, bold: true);
            offerTimer = ui.Label(panel, "", new Rect(155, 88, 120, 38), 18, Sage, TextAnchor.MiddleRight, true);
            offerScroll = BuildScroll(ui, panel, "Объявления покупателей", "listings.offers.scrollbar",
                new Rect(30, 132, 229, ListingViewportHeight), OfferRowHeight);
            offerEmpty = ui.Label(panel, "Новые объявления появятся после обновления.",
                new Rect(42, 290, 201, 112), 21, Sage, TextAnchor.MiddleCenter);
            offerCount = ui.Label(panel, "", new Rect(30, 606, 255, 30), 18, Sage);
            for (int i = 0; i < listingRows.Length; i++)
            {
                int slot = i;
                var button = ui.Button(offerScroll.content, $"listings.offer.{i + 1}",
                    new Rect(5, 5 + i * OfferRowHeight, 219, 100), Paper, () => SelectListing(slot));
                var buyer = ui.Label(button.transform, "", new Rect(11, 6, 159, 33), 25, Wood, bold: true);
                var price = ui.Label(button.transform, "", new Rect(11, 42, 200, 25), 19, Sage, bold: true);
                var count = ui.Label(button.transform, "", new Rect(11, 70, 200, 24), 18, Sage);
                var pin = ui.Label(button.transform, "◆", new Rect(177, 6, 31, 33), 19, Sage, TextAnchor.MiddleCenter);
                listingRows[i] = (button, buyer, price, count, pin);
            }

            ui.Label(panel, "Требования", new Rect(303, 88, 356, 38), 23, Wood, bold: true);
            var requirementsPanel = ui.Block(panel, "Требования покупателя", new Rect(303, 132, 356, 473), Linen).rectTransform;
            listingRequirementsEmpty = ui.Label(requirementsPanel, NoListingPrompt,
                new Rect(13, 169, 330, 90), 23, Sage, TextAnchor.MiddleCenter);
            listingRequirementDetails = Place(requirementsPanel, "Условия выбранного объявления", new Rect(0, 0, 356, 473));
            var requirements = listingRequirementDetails;
            for (int i = 0; i < listingRequirements.Length; i++)
            {
                var row = ui.Block(requirements, "Условие", new Rect(9, 9 + i * 43, 338, 37), Paper);
                var label = ui.Label(row.transform, "", new Rect(11, 0, 283, 37), 19, Wood);
                var match = ui.Label(row.transform, "", new Rect(298, 0, 30, 37), 25, Sage, TextAnchor.MiddleCenter, true);
                listingRequirements[i] = (row.gameObject, label, match);
            }
            ui.Label(requirements, "Вид обязателен. Совпадения повышают выплату.",
                new Rect(13, 357, 330, 55), 19, Sage);
            listingPin = Action(ui, requirements, "listings.pin", new Rect(10, 420, 155, 43), "Закрепить", ToggleListingPin, 19);
            listingPinLabel = listingPin.GetComponentInChildren<Text>();
            listingPinCount = ui.Label(requirements, "", new Rect(174, 420, 172, 43), 18, Sage, TextAnchor.MiddleRight);

            ui.Label(panel, "Выберите существо", new Rect(680, 88, 428, 38), 23, Wood, bold: true);
            listingScroll = BuildScroll(ui, panel, "Существа для объявления", "listings.scrollbar",
                new Rect(680, 132, 404, 473), RowHeight);
            listingEmpty = ui.Label(panel, "Существ нужного вида пока нет.",
                new Rect(693, 301, 375, 90), 23, Sage, TextAnchor.MiddleCenter);
            listingMatch = ui.Label(panel, "", new Rect(680, 628, 202, 55), 19, Sage);
            listingSell = Action(ui, panel, "listings.sell", new Rect(889, 632, 219, 48), "Продать", BeginListingSale, 20);
            listingSellLabel = listingSell.GetComponentInChildren<Text>();
            listingFeedback = ui.Label(panel, "", new Rect(30, 635, 623, 61), 19, Sage, bold: true);

            listingConfirmation = Place(listingsPage, "Подтверждение заказа", ViewBounds);
            var confirm = Panel(ui, listingConfirmation, "Продажа по объявлению", new Rect(456, 337, 624, 350));
            ui.Label(confirm, "Продажа по объявлению", new Rect(28, 21, 557, 48), 30, Wood, bold: true);
            listingPrompt = ui.Label(confirm, "", new Rect(28, 80, 557, 145), 23, Wood);
            Action(ui, confirm, "listings.sell.cancel", new Rect(240, 253, 152, 53), "Отмена", CancelListingSale);
            Action(ui, confirm, "listings.sell.confirm", new Rect(407, 253, 180, 53), "Подтвердить", ConfirmListingSale, 19);
            listingConfirmation.gameObject.SetActive(false);
        }

        private void OpenListings()
        {
            state.Synchronize();
            CancelListingSale();
            selectedListing = null;
            listingPet = null;
            listingFeedback.text = "";
            ShowComputerPage(ComputerPage.Listings);
            RefreshListingRows();
            RefreshListingCandidates();
            offerScroll.ScrollToTop();
            listingScroll.ScrollToTop();
        }

        private void SelectListing(int slot)
        {
            if (pendingListingSale.HasValue || slot >= visibleListings.Count || selectedListing == visibleListings[slot])
                return;

            selectedListing = visibleListings[slot];
            listingPet = null;
            listingFeedback.text = "";
            RefreshListingRows();
            RefreshListingCandidates();
            listingScroll.ScrollToTop();
        }

        private void RefreshListingRows()
        {
            visibleListings = state.BuyerListings;
            if (!visibleListings.Contains(selectedListing))
            {
                selectedListing = visibleListings.FirstOrDefault();
                listingPet = null;
                listingScroll.ScrollToTop();
            }
            for (int i = 0; i < listingRows.Length; i++)
            {
                var row = listingRows[i];
                row.Button.gameObject.SetActive(i < visibleListings.Count);
                if (i >= visibleListings.Count)
                    continue;

                var listing = visibleListings[i];
                row.Button.image.color = listing == selectedListing ? Chosen : Paper;
                row.Buyer.text = listing.BuyerName;
                row.Price.text = $"Максимум · {CoinAmount(listing.FullPrice)}";
                row.Count.text = $"Требований · {listing.RequirementCount}";
                row.Pin.enabled = listing.IsPinned;
            }
            offerScroll.content.sizeDelta = new Vector2(229,
                Mathf.Max(ListingViewportHeight, 5 + visibleListings.Count * OfferRowHeight));
            offerEmpty.gameObject.SetActive(visibleListings.Count == 0);
        }

        private void ToggleListingPin()
        {
            if (selectedListing == null || pendingListingSale.HasValue)
                return;

            if (state.TrySetBuyerListingPin(selectedListing, !selectedListing.IsPinned) &&
                ReferenceEquals(visibleListings, state.BuyerListings))
                RefreshListingRows();
            RefreshListingsLive();
        }

        private void RefreshListingCandidates()
        {
            observedRevision = state.HabitatRevision;
            BuyerListing listing = selectedListing;
            candidatePets = listing == null ? Array.Empty<CreatureArchiveEntry>()
                : state.OwnedFizz.Where(pet => pet.Species.Id == listing.Species.Id)
                    .OrderByDescending(pet => state.BuyerMatchCount(listing, pet)).ThenBy(state.SaleLocation).ToArray();
            if (!candidatePets.Contains(listingPet))
                listingPet = null;

            while (listingCandidates.Count < candidatePets.Length)
            {
                int index = listingCandidates.Count;
                var button = ui.Button(listingScroll.content, "", new Rect(5, 5 + index * RowHeight, 394, 64), Paper,
                    () => SelectListingPet(index));
                var portrait = Portrait(ui, button.transform, new Rect(8, 4, 56, 56));
                var name = ui.Label(button.transform, "", new Rect(73, 4, 306, 29), 21, Wood, bold: true);
                var location = ui.Label(button.transform, "", new Rect(73, 34, 191, 25), 17, Sage);
                var price = ui.Label(button.transform, "", new Rect(263, 33, 116, 26), 18, Sage, TextAnchor.MiddleRight, true);
                listingCandidates.Add((button, portrait, name, location, price));
            }

            for (int i = 0; i < listingCandidates.Count; i++)
            {
                var row = listingCandidates[i];
                row.Button.gameObject.SetActive(i < candidatePets.Length);
                if (i >= candidatePets.Length)
                    continue;

                var pet = candidatePets[i];
                row.Button.name = $"listings.pet.{pet.Id}";
                row.Name.text = pet.Name;
                row.Location.text = Location(pet);
                SetPicture(row.Portrait, GetPortrait(pet));
            }
            listingScroll.content.sizeDelta = new Vector2(404, Mathf.Max(473, 5 + candidatePets.Length * RowHeight));
            listingEmpty.gameObject.SetActive(candidatePets.Length == 0);
            listingEmpty.text = listing == null ? NoListingPrompt : "Существ нужного вида пока нет.";
            RefreshListingQuote();
        }

        private void RefreshListingsLive()
        {
            if (!ReferenceEquals(visibleListings, state.BuyerListings))
            {
                if (pendingListingSale.HasValue && !state.BuyerListings.Contains(pendingListingSale.Value.Listing))
                {
                    CancelListingSale();
                    listingFeedback.text = "Объявление обновилось. Выберите заказ.";
                }
                RefreshListingRows();
                RefreshListingCandidates();
                offerScroll.ScrollToTop();
            }
            else if (observedRevision != state.HabitatRevision)
                RefreshListingCandidates();
            else
                RefreshListingQuote();
        }

        private void SelectListingPet(int index)
        {
            if (pendingListingSale.HasValue || index >= candidatePets.Length)
                return;

            listingPet = candidatePets[index];
            listingFeedback.text = "";
            RefreshListingQuote();
        }

        private void RefreshListingQuote()
        {
            BuyerListing listing = selectedListing;
            listingRequirementDetails.gameObject.SetActive(listing != null);
            listingRequirementsEmpty.gameObject.SetActive(listing == null);
            int matched = state.BuyerMatchCount(listing, listingPet);
            for (int i = 0; i < candidatePets.Length; i++)
            {
                var row = listingCandidates[i];
                var pet = candidatePets[i];
                row.Button.image.color = pet == listingPet ? Chosen : Paper;
                int price = listing.Price(state.BuyerMatchCount(listing, pet));
                row.Price.text = CoinAmount(price);
            }

            for (int i = 0; i < listingRequirements.Length; i++)
            {
                var row = listingRequirements[i];
                bool visible = listing != null && i < listing.RequirementCount;
                row.Row.SetActive(visible);
                if (!visible)
                    continue;

                row.Requirement.text = i == 0 ? $"Вид · {listing.Species.Name}" : listing.Requirements[i - 1].Description;
                bool meets = listingPet != null && (i == 0 || state.MeetsBuyerRequirement(listing.Requirements[i - 1], listingPet));
                row.Match.text = listingPet == null ? "" : meets ? "✓" : "×";
                row.Match.color = meets ? Sage : Hex(0x914934);
            }

            listingRating.text = $"Рейтинг · Уровень {state.NurseryRatingLevel}";
            var progress = state.RatingProgress;
            listingRatingProgress.text = progress.HasValue ? $"{progress.Value.Earned} / {progress.Value.Target} оч." : "Максимум";
            float fill = progress.HasValue ? (float)progress.Value.Earned / progress.Value.Target : 1;
            listingRatingFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, fill * RatingBarWidth);
            listingBalance.text = $"Баланс · {CoinAmount(state.Coins)}";
            offerTimer.text = $"Через {Timer(state.BuyerRefreshRemaining)}";
            offerCount.text = $"Объявлений · {visibleListings.Count} / {state.BuyerListingLimit}";
            int pinned = state.PinnedBuyerListingCount;
            listingPinCount.text = $"Закреплено · {pinned} / {state.BuyerPinLimit}";
            listingPin.interactable = listing != null && (listing.IsPinned || pinned < state.BuyerPinLimit);
            listingPinLabel.text = listing?.IsPinned == true ? "Открепить" : "Закрепить";
            listingMatch.text = matched == 0 ? "" : $"Совпало · {matched} / {listing.RequirementCount}";
            listingSell.interactable = matched > 0;
            listingSellLabel.text = matched == 0 ? "Продать" : $"Продать · {CoinAmount(listing.Price(matched))}";
        }

        private void BeginListingSale()
        {
            if (listingPet == null || selectedListing == null || pendingListingSale.HasValue)
                return;

            state.Synchronize();
            BuyerListing listing = selectedListing;
            if (!state.BuyerListings.Contains(listing))
            {
                RefreshListingsLive();
                return;
            }
            int matched = state.BuyerMatchCount(listing, listingPet);
            int price = listing.Price(matched);
            pendingListingSale = (listing, listingPet, price);
            listingPrompt.text = $"{listingPet.Name} → {listing.BuyerName}\n" +
                $"Требований выполнено · {matched} / {listing.RequirementCount}\n" +
                $"К зачислению · {CoinAmount(price)}\nРейтинг · +{matched} оч.";
            listingScroll.StopWheel();
            listingScroll.StopMovement();
            offerScroll.StopWheel();
            offerScroll.StopMovement();
            EventSystem.current?.SetSelectedGameObject(null);
            listingControls.interactable = listingControls.blocksRaycasts = false;
            listingConfirmation.gameObject.SetActive(true);
        }

        private void CancelListingSale()
        {
            pendingListingSale = null;
            listingConfirmation.gameObject.SetActive(false);
            listingControls.interactable = listingControls.blocksRaycasts = true;
            EventSystem.current?.SetSelectedGameObject(null);
        }

        private void ConfirmListingSale()
        {
            if (!pendingListingSale.HasValue)
                return;

            var (listing, pet, price) = pendingListingSale.Value;
            int previousPoints = state.NurseryRatingPoints;
            int previousLevel = state.NurseryRatingLevel;
            bool sold = state.TrySellToBuyer(listing, pet, price);
            CancelListingSale();
            if (sold)
            {
                listingPet = null;
                int earned = state.NurseryRatingPoints - previousPoints;
                string promotion = state.NurseryRatingLevel > previousLevel ? $"\nОткрыт уровень рейтинга {state.NurseryRatingLevel}" : "";
                listingFeedback.text = $"Продано · {pet.Name} · +{CoinAmount(price)} · Рейтинг +{earned} оч.{promotion}";
            }
            else
            {
                listingFeedback.text = "Условия продажи изменились. Проверьте цену ещё раз.";
            }
            RefreshListingRows();
            RefreshListingCandidates();
            if (sold)
                offerScroll.ScrollToTop();
        }
    }
}
