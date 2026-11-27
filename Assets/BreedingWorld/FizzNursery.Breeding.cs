using UnityEngine;
using UnityEngine.UI;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    public sealed partial class FizzNursery
    {
        private readonly Button[] nestEggs = new Button[FizzNurseryState.MaxNestCapacity];
        private FizzCageLevel displayedCageLevel;
        private Texture2D eggIcon;
        private RectTransform eggDetails;
        private Button nestButton, takeAllEggs, placeEgg, previousEgg, nextEgg;
        private Text nestLabel, eggTitle, eggTimer, eggParents;
        private Meter incubationMeter;
        private int displayedEgg;
        private FizzEgg selectedEgg;

        private void BuildNest()
        {
            eggIcon = EggUi.Icon();

            for (int i = 0; i < nestEggs.Length; i++)
            {
                int index = i;
                Button button = ui.Button(habitat, $"nursery.egg.{i + 1}", new Rect(0, 0, 67, 74),
                    Color.clear, () => OpenEggDetails(index));
                button.transition = Selectable.Transition.None;
                ui.Picture(button.transform, "Яйцо", new Rect(0, 0, 67, 74), eggIcon);
                button.gameObject.SetActive(false);
                nestEggs[i] = button;
            }
            nestButton = ActionButton(habitat, "nursery.eggs", new Rect(180, 841, 116, 48), "Яйца", () => OpenEggDetails(0));
            nestLabel = nestButton.GetComponentInChildren<Text>();
            nestLabel.fontSize = 18;
            takeAllEggs = ActionButton(habitat, "nursery.eggs.take.all", new Rect(306, 841, 153, 48),
                "Забрать все", TakeAllEggs);
            placeEgg = EggUi.Action(ui, habitat, "nursery.eggs.place", new Rect(469, 841, 184, 48),
                "Выложить яйцо", OpenEggPlacement, 19);
        }

        private void BuildEggDetails()
        {
            eggDetails = CreateView(habitat.parent, "Инкубация");
            ui.Block(eggDetails, "Затемнение", ViewBounds, new Color(.12f, .10f, .07f, .68f), false)
                .raycastTarget = true;
            var frame = ui.Block(eggDetails, "Рамка", new Rect(368, 280, 800, 418), Wood).rectTransform;
            var panel = ui.Block(frame, "Яйцо Физза", new Rect(4, 4, 792, 410), Paper).rectTransform;
            ui.Picture(panel, "Яйцо", new Rect(31, 26, 39, 43), eggIcon);
            eggTitle = ui.Label(panel, "", new Rect(86, 19, 519, 58), 31, Wood, bold: true);
            ActionButton(panel, "nursery.egg.close", new Rect(617, 24, 145, 48), "Готово", CloseEggDetails);
            ui.Block(panel, "Разделитель", new Rect(30, 87, 732, 2), Linen, false);
            eggTimer = ui.Label(panel, "", new Rect(30, 106, 732, 42), 23, Sage, bold: true);
            incubationMeter = BuildMeter(panel, new Rect(30, 158, 732, 13), Hex(0xa77891));
            ui.Label(panel, "Родители", new Rect(30, 185, 732, 40), 21, Wood, bold: true);
            var parentsBackground = ui.Block(panel, "Родительская пара", new Rect(30, 232, 732, 55), Linen).rectTransform;
            eggParents = ui.Label(parentsBackground, "", new Rect(13, 0, 706, 55), 22, Wood);
            previousEgg = ActionButton(panel, "nursery.egg.prev", new Rect(30, 322, 149, 48), "Предыдущее",
                () => SelectEgg(displayedEgg - 1));
            nextEgg = ActionButton(panel, "nursery.egg.next", new Rect(191, 322, 149, 48), "Следующее",
                () => SelectEgg(displayedEgg + 1));
            ActionButton(panel, "nursery.egg.take", new Rect(465, 322, 297, 48), "Забрать в инвентарь", TakeEgg);
            eggDetails.gameObject.SetActive(false);
        }

        private void OpenEggDetails(int index)
        {
            if (state.EggsIn(activeCage).Count == 0)
                return;

            SetHabitatInput(false);
            eggDetails.gameObject.SetActive(true);
            SelectEgg(index);
        }

        private void SelectEgg(int index)
        {
            var eggs = state.EggsIn(activeCage);
            displayedEgg = Mathf.Clamp(index, 0, eggs.Count - 1);
            selectedEgg = eggs[displayedEgg];
            RefreshEggDetails();
        }

        private void CloseEggDetails()
        {
            eggDetails.gameObject.SetActive(false);
            selectedEgg = null;
            SetHabitatInput(true);
        }

        private void TakeEgg()
        {
            if (state.TryStoreEgg(activeCage, selectedEgg))
                CloseEggDetails();
            RefreshCare();
        }

        private void TakeAllEggs()
        {
            state.StoreAllEggs(activeCage);
            RefreshCare();
        }

        private void OpenEggPlacement()
        {
            int cage = activeCage;
            inventory.Open($"Выложить яйцо · {CageName(cage)}", egg =>
            {
                bool placed = state.TryPlaceStoredEgg(cage, egg);
                RefreshCare();
                return placed;
            });
        }

        private void RefreshEggs()
        {
            if (displayedCageLevel != state.CageLevel)
                UpdateNestLayout();

            var eggs = state.EggsIn(activeCage);
            for (int i = 0; i < nestEggs.Length; i++)
                nestEggs[i].gameObject.SetActive(i < eggs.Count);
            nestButton.gameObject.SetActive(eggs.Count > 0);
            takeAllEggs.gameObject.SetActive(eggs.Count > 0);
            placeEgg.interactable = eggs.Count < state.NestCapacity && state.StoredEggs.Count > 0;
            if (eggs.Count > 0)
                nestLabel.text = $"Яйца {eggs.Count}/{state.NestCapacity}";
            if (selectedEgg == null)
                return;

            if (eggs.Count == 0)
            {
                CloseEggDetails();
                return;
            }

            for (int i = 0; i < eggs.Count; i++)
            {
                if (eggs[i] != selectedEgg)
                    continue;

                displayedEgg = i;
                RefreshEggDetails();
                return;
            }
            SelectEgg(displayedEgg);
        }

        private void UpdateNestLayout()
        {
            displayedCageLevel = state.CageLevel;
            habitatBackground.sprite = displayedCageLevel switch
            {
                FizzCageLevel.SmallBed => smallBedArt,
                FizzCageLevel.Hammock => hammockArt,
                _ => habitatArt
            };
            for (int i = 0; i < state.NestCapacity; i++)
            {
                Vector2 position = displayedCageLevel == FizzCageLevel.SmallBed
                    ? new Vector2(225 + i * 84, -723)
                    : i < 4 ? new Vector2(137 + i * 89, -678) : new Vector2(258 + (i - 4) * 94, -400);
                nestEggs[i].image.rectTransform.anchoredPosition = position;
            }
        }

        private void RefreshEggDetails()
        {
            int total = state.EggsIn(activeCage).Count;
            double remaining = state.SecondsUntil(selectedEgg.HatchesAt);
            eggTitle.text = $"Яйцо {displayedEgg + 1} из {total}";
            eggTimer.text = remaining > 0 ? $"До вылупления · {EggUi.Timer(remaining)}" : "Ждёт свободного места";
            incubationMeter.Set(1 - remaining / FizzNurseryState.IncubationDuration);
            eggParents.text = selectedEgg.ParentNames;
            previousEgg.interactable = displayedEgg > 0;
            nextEgg.interactable = displayedEgg < total - 1;
        }

    }
}
