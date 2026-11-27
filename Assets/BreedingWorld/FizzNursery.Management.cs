using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    public sealed partial class FizzNursery
    {
        private const int IncomingRowHeight = 49;
        private static readonly Color Selection = Hex(0xc4d7ad);
        private readonly (Button Button, RawImage Portrait, Text Name)[] residentRows =
            new (Button, RawImage, Text)[Capacity];
        private readonly (Button Button, Text Label)[] destinations = new (Button, Text)[RackCapacity];
        private readonly List<(Button Button, RawImage Portrait, Text Name, Text Origin)> incomingRows = new();
        private CreatureArchiveEntry[] displayedResidents;
        private CreatureArchiveEntry selectedResident;
        private RectTransform management, incomingContent;
        private CanvasGroup habitatControls;
        private ScrollRect incomingScroll;
        private Text managementTitle, residentsHint, incomingHint;

        private void BuildManagement()
        {
            habitatControls = habitat.gameObject.AddComponent<CanvasGroup>();
            management = CreateView(habitat.parent, "Управление клеткой");
            ui.Block(management, "Затемнение", ViewBounds, new Color(.12f, .10f, .07f, .68f), false)
                .raycastTarget = true;
            var frame = ui.Block(management, "Рамка", new Rect(239, 198, 1058, 628), Wood).rectTransform;
            var panel = ui.Block(frame, "Распределение Физзов", new Rect(4, 4, 1050, 620), Paper).rectTransform;
            managementTitle = ui.Label(panel, "", new Rect(30, 17, 640, 52), 32, Wood, bold: true);
            ActionButton(panel, "nursery.manage.close", new Rect(861, 21, 157, 46), "Готово", CloseManagement);
            ui.Block(panel, "Разделитель", new Rect(30, 81, 990, 2), Linen, false);
            ui.Block(panel, "Разделитель списков", new Rect(523, 104, 2, 482), Linen, false);
            ui.Label(panel, "В этой клетке", new Rect(30, 98, 455, 36), 24, Wood, bold: true);
            ui.Label(panel, "Подселить", new Rect(549, 98, 465, 36), 24, Wood, bold: true);
            residentsHint = ui.Label(panel, "", new Rect(30, 131, 460, 33), 19, Wood);
            incomingHint = ui.Label(panel, "", new Rect(549, 131, 465, 33), 19, Wood);

            for (int i = 0; i < Capacity; i++)
            {
                int row = i;
                Button button = ui.Button(panel, "", new Rect(30, 170 + 47 * i, 464, 42), Linen, () =>
                {
                    selectedResident = displayedResidents[row];
                    RefreshManagement();
                });
                var portrait = Portrait(button.transform, new Rect(7, -1, 43, 43));
                var name = ui.Label(button.transform, "", new Rect(62, 0, 385, 42), 20, Wood, bold: true);
                residentRows[i] = (button, portrait, name);
            }

            ui.Label(panel, "Переместить в", new Rect(30, 460, 455, 40), 22, Wood, bold: true);
            for (int i = 0; i < destinations.Length; i++)
            {
                int cage = i;
                Button button = ui.Button(panel, $"nursery.move.{i + 1}", new Rect(30, 503, 110, 45), Sage,
                    () => MoveCreature(selectedResident, cage));
                Text label = ui.Label(button.transform, "", new Rect(4, 0, 102, 45), 18, Paper,
                    TextAnchor.MiddleCenter, true);
                destinations[i] = (button, label);
            }

            var viewport = ui.Block(panel, "Список для подселения", new Rect(549, 169, 470, 416), Linen, false);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            incomingScroll = viewport.gameObject.AddComponent<ScrollRect>();
            incomingScroll.viewport = viewport.rectTransform;
            incomingScroll.horizontal = false;
            incomingScroll.movementType = ScrollRect.MovementType.Clamped;
            incomingScroll.scrollSensitivity = 46;
            incomingContent = Place(viewport.transform, "Физзы из других клеток", new Rect(0, 0, 470, 416));
            incomingScroll.content = incomingContent;
            management.gameObject.SetActive(false);
        }

        private void EnsureIncomingRows()
        {
            for (int i = incomingRows.Count; i < state.Roster.Count; i++)
            {
                int index = i;
                Button button = ui.Button(incomingContent, "", new Rect(5, 4, 460, 44), Paper,
                    () => MoveCreature(state.Roster[index], activeCage));
                var portrait = Portrait(button.transform, new Rect(8, 0, 43, 43));
                var name = ui.Label(button.transform, "", new Rect(59, 0, 215, 44), 20, Wood, bold: true);
                var origin = ui.Label(button.transform, "", new Rect(276, 0, 160, 44), 18, Sage, TextAnchor.MiddleRight);
                incomingRows.Add((button, portrait, name, origin));
            }
        }

        private void OpenManagement()
        {
            selectedResident = null;
            SetHabitatInput(false);
            management.gameObject.SetActive(true);
            RefreshManagement();
            Canvas.ForceUpdateCanvases();
            incomingScroll.StopMovement();
            incomingScroll.verticalNormalizedPosition = 1;
        }

        private void CloseManagement()
        {
            management.gameObject.SetActive(false);
            SetHabitatInput(true);
        }

        private void MoveCreature(CreatureArchiveEntry creature, int destination)
        {
            if (!state.TryMove(creature, destination))
                return;

            if (selectedResident == creature)
                selectedResident = null;
            EventSystem.current?.SetSelectedGameObject(null);
            RefreshHabitat();
            RefreshManagement();
        }

        private void RefreshManagement()
        {
            EnsureIncomingRows();
            displayedResidents = state.Residents(activeCage).ToArray();
            int count = displayedResidents.Length;
            managementTitle.text = $"{CageName(activeCage)}   ·   {count} / {Capacity}";
            residentsHint.text = count == 0 ? "Здесь пока никого нет." : "Выберите Физза и клетку назначения.";
            for (int i = 0; i < Capacity; i++)
            {
                var row = residentRows[i];
                row.Button.gameObject.SetActive(i < count);
                if (i >= count)
                    continue;

                CreatureArchiveEntry pet = displayedResidents[i];
                row.Button.name = $"nursery.resident.{pet.Id}";
                row.Button.image.color = selectedResident == pet ? Selection : Linen;
                row.Name.text = pet.Name;
                SetPicture(row.Portrait, GetPortrait(pet));
            }

            int visible = 0;
            for (int i = 0; i < destinations.Length; i++)
            {
                var destination = destinations[i];
                bool available = state.OwnsCage(i) && i != activeCage;
                destination.Button.gameObject.SetActive(available);
                if (!available)
                    continue;

                int occupied = state.Count(i);
                destination.Button.image.rectTransform.anchoredPosition =
                    new Vector2(30 + visible % 4 * 119, -(503 + visible / 4 * 51));
                destination.Label.text = $"{CageName(i)}\n{occupied} / {Capacity}";
                destination.Button.interactable = selectedResident != null && occupied < Capacity;
                visible++;
            }

            visible = 0;
            for (int i = 0; i < incomingRows.Count; i++)
            {
                var row = incomingRows[i];
                CreatureArchiveEntry pet = i < state.Roster.Count ? state.Roster[i] : null;
                bool show = pet != null && state.CageOf(pet) != activeCage;
                row.Button.gameObject.SetActive(show);
                if (!show)
                    continue;

                int origin = state.CageOf(pet);
                row.Button.name = $"nursery.add.{pet.Id}";
                row.Button.image.rectTransform.anchoredPosition = new Vector2(5, -4 - visible * IncomingRowHeight);
                row.Button.interactable = count < Capacity;
                row.Name.text = pet.Name;
                SetPicture(row.Portrait, GetPortrait(pet));
                row.Origin.text = origin < 0 ? "Без клетки" : CageName(origin);
                visible++;
            }
            incomingContent.sizeDelta = new Vector2(470, Mathf.Max(416, visible * IncomingRowHeight + 4));
            incomingHint.text = count >= Capacity ? "Клетка заполнена."
                : visible == 0 ? "Все Физзы уже в этой клетке." : "Выберите Физза из списка.";
        }
    }
}
