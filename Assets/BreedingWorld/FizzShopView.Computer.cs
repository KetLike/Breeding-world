using UnityEngine;
using UnityEngine.EventSystems;
using static BreedingWorld.NurseryUI;
using static BreedingWorld.EggUi;

namespace BreedingWorld
{
    public sealed partial class FizzShopView
    {
        private enum ComputerPage { Hub, Shop, Vet, Technical, Listings }

        [SerializeField] private Texture2D shopCardArt, vetCardArt, listingsCardArt, technicalShopCardArt;

        private ComputerPage computerPage;
        private RectTransform computerHub, shopPage, vetPage, technicalPage, listingsPage;

        private void BuildComputer()
        {
            computerHub = Place(view, "Компьютер", ViewBounds);
            var panel = Panel(ui, computerHub, "Компьютер", new Rect(195, 163, 1146, 712));
            ui.Label(panel, "Компьютер", new Rect(30, 14, 592, 60), 35, Wood, bold: true);
            Action(ui, panel, "computer.close", new Rect(959, 21, 149, 48), "Готово", Close);
            BuildComputerCard(panel, 0, "computer.shop", "Зоомагазин", shopCardArt, Open);
            BuildComputerCard(panel, 1, "computer.vet", "Ветеринарная станция", vetCardArt, OpenVet);
            BuildComputerCard(panel, 2, "computer.listings", "Площадка объявлений", listingsCardArt, OpenListings);
            BuildComputerCard(panel, 3, "computer.technical-shop", "Техническая лавка", technicalShopCardArt, OpenTechnicalShop);
        }

        private void BuildComputerCard(Transform panel, int index, string id, string title, Texture2D art,
            UnityEngine.Events.UnityAction open)
        {
            const int columns = 3;
            var bounds = new Rect(30 + index % columns * 367, 108 + index / columns * 277, 344, 258);
            var button = ui.Button(panel, id, bounds, Sage, open ?? (() => { }));
            var imageBounds = new Rect(5, 5, 334, 198);
            var picture = ui.Picture(button.transform, "Фон", imageBounds, art);
            if (art != null)
            {
                float height = art.width * imageBounds.height / (imageBounds.width * art.height);
                picture.uvRect = height <= 1 ? new Rect(0, (1 - height) * .5f, 1, height)
                    : new Rect((1 - 1 / height) * .5f, 0, 1 / height, 1);
            }
            ui.Label(button.transform, title, new Rect(6, 205, 332, 47), 24, Paper, TextAnchor.MiddleCenter, true);
            button.interactable = open != null;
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
        }
    }
}
