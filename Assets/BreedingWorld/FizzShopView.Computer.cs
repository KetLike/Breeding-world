using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;
using static BreedingWorld.NurseryUI;
using static BreedingWorld.EggUi;

namespace BreedingWorld
{
    public sealed partial class FizzShopView
    {
        private enum ComputerPage
        {
            Hub, Shop, Vet, Technical, Listings, BaitShop, FrontDoor, HuntSetup, HuntEncounter, HuntResult,
            ExhibitionSetup, ExhibitionResult, AwardStand
        }

        [SerializeField] private Texture2D shopCardArt, vetCardArt, listingsCardArt, technicalShopCardArt;

        private ComputerPage computerPage;
        private RectTransform computerHub, shopPage, vetPage, technicalPage, listingsPage;

        private void BuildComputer()
        {
            computerHub = Place(view, "Компьютер", ViewBounds);
            var panel = Panel(ui, computerHub, "Компьютер", new Rect(195, 163, 1146, 712));
            ui.Label(panel, "Компьютер", new Rect(30, 14, 592, 60), 35, Wood, bold: true);
            Action(ui, panel, "computer.close", new Rect(959, 21, 149, 48), "Готово", Close);
            BuildReceptionCard(panel, 0, "computer.shop", "Зоомагазин", shopCardArt, Open);
            BuildReceptionCard(panel, 1, "computer.vet", "Ветеринарная станция", vetCardArt, OpenVet);
            BuildReceptionCard(panel, 2, "computer.listings", "Площадка объявлений", listingsCardArt, OpenListings);
            BuildReceptionCard(panel, 3, "computer.technical-shop", "Техническая лавка", technicalShopCardArt, OpenTechnicalShop);
            BuildReceptionCard(panel, 4, "computer.baits", BaitShopName, baitShopCardArt, OpenBaitShop);
        }

        private Button BuildReceptionCard(Transform panel, int index, string id, string title, Texture2D art,
            UnityAction open)
        {
            const int columns = 3;
            var bounds = new Rect(30 + index % columns * 367, 108 + index / columns * 277, 344, 258);
            var button = ui.Button(panel, id, bounds, Sage, open ?? (() => { }));
            AddReceptionArt(button.transform, new Rect(5, 5, 334, 198), art);
            ui.Label(button.transform, title, new Rect(6, 205, 332, 47), 24, Paper, TextAnchor.MiddleCenter, true);
            button.interactable = open != null;
            return button;
        }

        private RawImage AddReceptionArt(Transform parent, Rect bounds, Texture2D art)
        {
            var picture = ui.Picture(parent, "Фон", bounds, art);
            if (art != null)
            {
                float height = art.width * bounds.height / (bounds.width * art.height);
                picture.uvRect = height <= 1 ? new Rect(0, (1 - height) * .5f, 1, height)
                    : new Rect((1 - 1 / height) * .5f, 0, 1 / height, 1);
            }
            return picture;
        }

        public void OpenComputer()
        {
            ShowComputerPage(ComputerPage.Hub);
            inventory.SetAvailable(false);
            view.gameObject.SetActive(true);
        }

        private void ShowComputerPage(ComputerPage page)
        {
            computerPage = page;
            EventSystem.current?.SetSelectedGameObject(null);
            computerHub.gameObject.SetActive(page == ComputerPage.Hub);
            shopPage.gameObject.SetActive(page == ComputerPage.Shop);
            vetPage.gameObject.SetActive(page == ComputerPage.Vet);
            technicalPage.gameObject.SetActive(page == ComputerPage.Technical);
            listingsPage.gameObject.SetActive(page == ComputerPage.Listings);
            baitShopPage.gameObject.SetActive(page == ComputerPage.BaitShop);
            frontDoorPage.gameObject.SetActive(page == ComputerPage.FrontDoor);
            huntSetupPage.gameObject.SetActive(page == ComputerPage.HuntSetup);
            huntEncounterPage.gameObject.SetActive(page == ComputerPage.HuntEncounter);
            huntResultPage.gameObject.SetActive(page == ComputerPage.HuntResult);
            exhibitionSetupPage.gameObject.SetActive(page == ComputerPage.ExhibitionSetup);
            exhibitionResultPage.gameObject.SetActive(page == ComputerPage.ExhibitionResult);
            awardStandPage.gameObject.SetActive(page == ComputerPage.AwardStand);
        }
    }
}
