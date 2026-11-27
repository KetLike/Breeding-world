using UnityEngine;
using UnityEngine.EventSystems;
using static BreedingWorld.NurseryUI;
using static BreedingWorld.EggUi;

namespace BreedingWorld
{
    public sealed partial class FizzShopView
    {
        private enum ComputerPage { Hub, Shop, Vet }

        [SerializeField] private Texture2D shopCardArt, vetCardArt, listingsCardArt;

        private ComputerPage computerPage;
        private RectTransform computerHub, shopPage, vetPage;

        private void BuildComputer()
        {
            computerHub = Place(view, "Компьютер", ViewBounds);
            var panel = Panel(ui, computerHub, "Компьютер", new Rect(195, 163, 1146, 712));
            ui.Label(panel, "Компьютер", new Rect(30, 14, 592, 60), 35, Wood, bold: true);
            Action(ui, panel, "computer.close", new Rect(959, 21, 149, 48), "Готово", Close);
            BuildComputerCard(panel, 30, "computer.shop", "Зоомагазин", shopCardArt, Open);
            BuildComputerCard(panel, 397, "computer.vet", "Ветеринарная станция", vetCardArt, OpenVet);
            BuildComputerCard(panel, 764, "computer.listings", "Площадка объявлений", listingsCardArt, null);
        }

        private void BuildComputerCard(Transform panel, float x, string id, string title, Texture2D art,
            UnityEngine.Events.UnityAction open)
        {
            var button = ui.Button(panel, id, new Rect(x, 108, 344, 318), Sage, open ?? (() => { }));
            var picture = ui.Picture(button.transform, "Фон", new Rect(5, 5, 334, 245), art);
            if (art != null)
            {
                float height = art.width * 245f / (334 * art.height);
                picture.uvRect = height <= 1 ? new Rect(0, (1 - height) * .5f, 1, height)
                    : new Rect((1 - 1 / height) * .5f, 0, 1 / height, 1);
            }
            ui.Label(button.transform, title, new Rect(6, 252, 332, 60), 24, Paper, TextAnchor.MiddleCenter, true);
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
        }
    }
}
