using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    public sealed partial class FizzNursery
    {
        private static readonly (string Label, Color Color)[] Needs =
        {
            ("Голод", Hex(0xc7863e)),
            ("Жажда", Hex(0x4b9fb7)),
            ("Счастье", Hex(0xc47189))
        };
        private static readonly Color SleepingTint = Hex(0xafa8b6);
        private static readonly Color HeartColor = Hex(0xba466e);

        private sealed class ResidentView
        {
            internal RectTransform Root;
            internal RawImage Portrait;
            internal Text Name;
            internal Button Inspect;
            internal Meter[] Meters;
            internal GameObject SleepBadge;
            internal CreatureArchiveEntry Entry;
        }

        private readonly struct Meter
        {
            private readonly RectTransform fill;
            private readonly float width;
            private readonly Text value;

            internal Meter(RectTransform fill, float width, Text value)
            {
                this.fill = fill;
                this.width = width;
                this.value = value;
            }

            internal void Set(double fraction)
            {
                fill.sizeDelta = new Vector2(width * (float)fraction, fill.sizeDelta.y);
                if (value != null)
                    value.text = $"{Percent(fraction)}%";
            }
        }

        private RectTransform careDetails, careHeader, careRename;
        private RawImage carePortrait;
        private Text careName, careState, careBreeding, pettingHeart, pettingFeedback;
        private EggUi.TraitGrid careGrades;
        private CreatureDetailsView creatureDetails;
        private InputField careNameInput;
        private Button previousCare, nextCare;
        private CreatureArchiveEntry inspectedFizz;
        private Meter[] detailMeters;
        private float nextCareRefresh;
        private float lastPetAt;
        private int observedHabitatRevision = -1;

        private ResidentView BuildResident()
        {
            var spot = Place(habitat, "Место Физза", new Rect(0, 0, 176, 170));
            SpriteImage(spot, "Тень", new Rect(27, 111, 122, 37), shadowArt).color = Shadow;
            RawImage portrait = Portrait(spot, new Rect());
            var plaque = ui.Block(spot, "Имя", new Rect(7, 141, 162, 29), Wood).rectTransform;
            Text name = ui.Label(plaque, "", new Rect(4, 0, 154, 29), 19, Paper, TextAnchor.MiddleCenter, true);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 10;
            name.resizeTextMaxSize = 19;
            var strip = ui.Block(spot, "Состояние", new Rect(15, -23, 146, 18), Paper).rectTransform;
            var meters = new Meter[Needs.Length];
            for (int i = 0; i < Needs.Length; i++)
                meters[i] = BuildMeter(strip, new Rect(7 + i * 45, 4, 41, 10), Needs[i].Color);

            var badge = ui.Block(spot, "Спячка", new Rect(92, 107, 78, 26), Sage).rectTransform;
            ui.Label(badge, "Спячка", new Rect(0, 0, 78, 26), 16, Paper, TextAnchor.MiddleCenter, true);
            badge.gameObject.SetActive(false);

            var resident = new ResidentView
            {
                Root = spot, Portrait = portrait, Name = name, Meters = meters, SleepBadge = badge.gameObject
            };
            resident.Inspect = ui.Button(spot, "", new Rect(), Color.clear, () => OpenCareDetails(resident.Entry));
            resident.Inspect.transition = Selectable.Transition.None;
            resident.Inspect.gameObject.AddComponent<StarterPortraitHitArea>().Configure(portrait, template);
            return resident;
        }

        private void BuildCareDetails()
        {
            careDetails = CreateView(habitat.parent, "Карточка Физза");
            careDetails.anchorMin = Vector2.zero;
            careDetails.anchorMax = Vector2.one;
            careDetails.offsetMin = careDetails.offsetMax = Vector2.zero;

            var backdrop = ui.Block(careDetails, "nursery.care.dismiss", ViewBounds,
                new Color(.12f, .10f, .07f, .68f), false);
            backdrop.raycastTarget = true;
            backdrop.rectTransform.anchorMin = Vector2.zero;
            backdrop.rectTransform.anchorMax = Vector2.one;
            backdrop.rectTransform.offsetMin = backdrop.rectTransform.offsetMax = Vector2.zero;
            var dismiss = backdrop.gameObject.AddComponent<Button>();
            dismiss.navigation = new Navigation { mode = Navigation.Mode.None };
            dismiss.onClick.AddListener(CloseCareDetails);

            var layout = CreateView(careDetails, "Макет карточки");
            var border = ui.Block(layout, "Рамка", new Rect(328, 210, 880, 604), Wood);
            border.raycastTarget = true;
            var panel = ui.Block(border.transform, "Состояние Физза", new Rect(4, 4, 872, 596), Paper).rectTransform;
            BuildCareHeader(panel);
            ui.Block(panel, "Разделитель", new Rect(30, 82, 812, 2), Linen, false);

            var portraitArea = ui.Block(panel, "Физз", new Rect(30, 106, 336, 236), Linen).rectTransform;
            carePortrait = Portrait(portraitArea, new Rect(65, 15, 206, 206));
            pettingHeart = ui.Label(portraitArea, "♥", new Rect(133, 19, 70, 64), 53, HeartColor, TextAnchor.MiddleCenter);
            pettingHeart.enabled = false;
            ActionButton(panel, "nursery.pet", new Rect(30, 356, 336, 52), "Погладить", PetInspectedFizz);
            pettingFeedback = ui.Label(panel, "", new Rect(30, 411, 336, 29), 19, Sage, TextAnchor.MiddleCenter, true);
            careGrades = new EggUi.TraitGrid(ui, panel, careDetails, new Rect(30, 443, 106, 58), "nursery.care.grade");

            detailMeters = new Meter[Needs.Length];
            for (int i = 0; i < Needs.Length; i++)
            {
                int y = 103 + 72 * i;
                ui.Label(panel, Needs[i].Label, new Rect(395, y, 331, 36), 24, Wood, bold: true);
                Text value = ui.Label(panel, "", new Rect(746, y, 96, 36), 22, Wood, TextAnchor.MiddleRight, true);
                detailMeters[i] = BuildMeter(panel, new Rect(395, y + 39, 447, 13), Needs[i].Color, value);
            }
            ui.Label(panel, "Полная шкала — потребность удовлетворена.", new Rect(395, 324, 447, 31), 18, Sage);
            careState = ui.Label(panel, "", new Rect(395, 367, 447, 44), 22, Wood, bold: true);
            careBreeding = ui.Label(panel, "", new Rect(395, 425, 447, 96), 20, Sage);
            previousCare = ActionButton(panel, "nursery.care.prev", new Rect(738, 522, 48, 44), "←", () => BrowseCare(-1));
            nextCare = ActionButton(panel, "nursery.care.next", new Rect(794, 522, 48, 44), "→", () => BrowseCare(1));
            creatureDetails = new CreatureDetailsView(ui, template, careDetails, "nursery", GetPortrait, portraits);
            creatureDetails.AddInfoButton(portraitArea, "nursery.care.info", () => inspectedFizz, careGrades.HideTooltip);
            careDetails.gameObject.SetActive(false);
        }

        private void BuildCareHeader(Transform panel)
        {
            var headerBounds = new Rect(0, 0, 872, 82);
            var editBounds = new Rect(490, 22, 183, 46);
            var closeBounds = new Rect(685, 22, 157, 46);
            careHeader = Place(panel, "Имя Физза", headerBounds);
            careName = ui.Label(careHeader, "", new Rect(30, 18, 448, 54), 34, Wood, bold: true);
            careName.resizeTextForBestFit = true;
            careName.resizeTextMinSize = 23;
            careName.resizeTextMaxSize = 34;
            ActionButton(careHeader, "nursery.care.rename", editBounds, "Сменить имя", OpenCareRename);
            ActionButton(careHeader, "nursery.care.close", closeBounds, "Готово", CloseCareDetails);

            careRename = Place(panel, "Смена имени", headerBounds);
            var field = ui.Block(careRename, "nursery.care.name.input", new Rect(30, 22, 448, 46), Linen);
            field.raycastTarget = true;
            careNameInput = field.gameObject.AddComponent<InputField>();
            careNameInput.targetGraphic = field;
            careNameInput.textComponent = ui.Label(field.transform, "", new Rect(12, 1, 424, 44), 27, Wood);
            careNameInput.textComponent.supportRichText = false;
            careNameInput.placeholder = ui.Label(field.transform, "Введите имя", new Rect(12, 1, 424, 44), 23, Sage);
            careNameInput.characterLimit = FizzNurseryState.MaxFizzNameLength;
            careNameInput.onValidateInput = (_, _, character) => character is '<' or '>' ? '\0' : character;
            var save = ActionButton(careRename, "nursery.care.name.save", editBounds, "Сохранить", SaveCareRename);
            careNameInput.onValueChanged.AddListener(name => save.interactable = FizzNurseryState.ValidatedFizzName(name) != null);
            careNameInput.onSubmit.AddListener(_ => SaveCareRename());
            ActionButton(careRename, "nursery.care.name.cancel", closeBounds, "Отмена", CloseCareRename);
            careRename.gameObject.SetActive(false);
        }

        private void OpenCareRename()
        {
            careHeader.gameObject.SetActive(false);
            careRename.gameObject.SetActive(true);
            careNameInput.text = inspectedFizz.Name;
            EventSystem.current?.SetSelectedGameObject(careNameInput.gameObject);
            careNameInput.ActivateInputField();
        }

        private void SaveCareRename()
        {
            if (!state.TryRename(inspectedFizz, careNameInput.text))
                return;

            careName.text = inspectedFizz.Name;
            CloseCareRename();
            RefreshCare();
        }

        private void CloseCareRename()
        {
            EventSystem.current?.SetSelectedGameObject(null);
            careRename.gameObject.SetActive(false);
            careHeader.gameObject.SetActive(true);
        }

        private Meter BuildMeter(Transform parent, Rect bounds, Color color, Text value = null)
        {
            var track = ui.Block(parent, "Шкала", bounds, Hex(0xc5ae93), false).rectTransform;
            var fill = ui.Block(track, "Значение", new Rect(0, 0, bounds.width, bounds.height), color, false);
            return new Meter(fill.rectTransform, bounds.width, value);
        }

        private static int Percent(double fraction) => (int)Math.Ceiling(fraction * 100 - 1e-8);

        private static void DisplayMeters(Meter[] meters, FizzCondition condition)
        {
            meters[0].Set(condition.Hunger);
            meters[1].Set(condition.Thirst);
            meters[2].Set(condition.Happiness);
        }

        private void SetHabitatInput(bool enabled)
        {
            EventSystem.current?.SetSelectedGameObject(null);
            habitatControls.blocksRaycasts = habitatControls.interactable = enabled;
            inventory.SetAvailable(enabled);
        }

        private void OpenCareDetails(CreatureArchiveEntry entry)
        {
            if (careRename.gameObject.activeSelf)
                CloseCareRename();

            careGrades.HideTooltip();
            inspectedFizz = entry;
            careName.text = entry.Name;
            careGrades.Show(entry.Genotype);
            SetPicture(carePortrait, GetPortrait(entry));
            pettingHeart.enabled = false;
            pettingFeedback.text = "";
            SetHabitatInput(false);
            careDetails.gameObject.SetActive(true);
            RefreshCare();
        }

        private void CloseCareDetails()
        {
            creatureDetails.Close();
            if (careRename.gameObject.activeSelf)
                CloseCareRename();

            careDetails.gameObject.SetActive(false);
            inspectedFizz = null;
            SetHabitatInput(true);
        }

        private void BrowseCare(int direction)
        {
            var pets = state.Residents(activeCage).ToArray();
            if (pets.Length < 2)
                return;

            int index = Array.IndexOf(pets, inspectedFizz);
            OpenCareDetails(pets[(index + direction + pets.Length) % pets.Length]);
        }

        private void PetInspectedFizz()
        {
            int gain = state.Pet(inspectedFizz);
            pettingFeedback.text = gain > 0 ? $"Счастье +{gain}%" : "Погладили";
            lastPetAt = Time.unscaledTime;
            pettingHeart.enabled = true;
            AnimatePetting();
            RefreshCare();
        }

        private void AnimatePetting()
        {
            if (inspectedFizz == null || !pettingHeart.enabled)
                return;

            float progress = (Time.unscaledTime - lastPetAt) / 1.2f;
            pettingHeart.enabled = progress < 1;
            pettingHeart.rectTransform.anchoredPosition = new Vector2(133, -90 + progress * 82);
            pettingHeart.color = new Color(HeartColor.r, HeartColor.g, HeartColor.b, 1 - Mathf.Clamp01(progress));
        }

        private void RefreshCare()
        {
            nextCareRefresh = Time.unscaledTime + .2f;
            state.Synchronize();
            if (observedHabitatRevision != state.HabitatRevision)
            {
                observedHabitatRevision = state.HabitatRevision;
                if (activeCage < 0)
                    RefreshRoom();
                else
                {
                    RefreshResidents();
                    if (management.gameObject.activeSelf)
                        RefreshManagement();
                }
            }
            if (activeCage < 0)
                return;

            RefreshSupplies();
            RefreshEggs();
            foreach (ResidentView resident in residents)
            {
                if (!resident.Root.gameObject.activeSelf)
                    continue;

                FizzCondition condition = state.ConditionOf(resident.Entry);
                DisplayMeters(resident.Meters, condition);
                resident.Portrait.color = condition.IsHibernating ? SleepingTint : Color.white;
                resident.SleepBadge.SetActive(condition.IsHibernating);
            }

            if (inspectedFizz == null)
                return;

            previousCare.interactable = nextCare.interactable = state.Count(activeCage) > 1;
            FizzCondition detail = state.ConditionOf(inspectedFizz);
            DisplayMeters(detailMeters, detail);
            carePortrait.color = detail.IsHibernating ? SleepingTint : Color.white;
            careState.text = detail.IsHibernating ? SleepStatus(detail) : "Бодрствует";
            double cooldown = state.SecondsUntil(detail.BreedingAvailableAt);
            string readiness = inspectedFizz.IsSterilized ? "Стерилизован · размножение недоступно"
                : cooldown > 0 ? $"Размножение через {EggUi.Timer(cooldown)}"
                : detail.Happiness <= 0 ? "Для размножения нужно счастье выше нуля"
                : detail.IsHibernating ? "Размножение после пробуждения" : "Готов к размножению";
            careBreeding.text = detail.LastClutchSize > 0
                ? $"Яиц в последней кладке · {detail.LastClutchSize}\n{readiness}" : readiness;
        }

        private static string SleepStatus(FizzCondition condition)
        {
            if (condition.Hunger <= 0 && condition.Thirst <= 0)
                return "Спячка · нужны корм и вода";

            return condition.Hunger <= 0 ? "Спячка · нужен корм" : "Спячка · нужна вода";
        }
    }
}
