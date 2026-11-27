using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static BreedingWorld.NurseryUI;
using static BreedingWorld.EggUi;

namespace BreedingWorld
{
    [DisallowMultipleComponent]
    public sealed class EggIncubatorView : MonoBehaviour
    {
        private const int SlotCount = FizzNurseryState.IncubatorSlotCount;
        private const int HoldingCapacity = FizzNurseryState.IncubatorHoldingCapacity;

        [SerializeField] private EggInventoryView inventory;
        [SerializeField] private RectTransform topCage;
        [SerializeField] private GameObject workstation;

        private sealed class IncubatorSlot
        {
            internal Button Button;
            internal RawImage Preview;
            internal Text State;
            internal Text Unknown;
            internal FizzEgg Egg;
            internal Texture2D Texture;
        }

        private readonly IncubatorSlot[] slots = new IncubatorSlot[SlotCount];
        private readonly (Button Button, Text Label)[] destinations = new (Button, Text)[FizzNurseryState.MaxCageCount];
        private readonly RawImage[] cagePreviews = new RawImage[HoldingCapacity];
        private readonly Dictionary<CreatureArchiveEntry, Texture2D> heldPortraits = new();

        private FizzNurseryState state;
        private StarterSpriteTemplate template;
        private NurseryUI ui;
        private RectTransform view, main, holding, geneCodeSection;
        private Text geneCode, holdingCount, holdingTitle, heldName, heldStatus;
        private RawImage heldPortrait;
        private TraitGrid heldGrades;
        private CreatureDetailsView creatureDetails;
        private Texture2D unknownPreview;
        private Button copyCode, returnEgg, previousHeld, nextHeld, heldInfo;
        private int selectedSlot = -1;
        private int heldIndex;
        private float nextRefresh;
        private string HoldingOccupancy => $"Верхняя клетка · {state.HeldFizz.Count} / {HoldingCapacity}";
        private CreatureArchiveEntry SelectedHeld => (uint)heldIndex < (uint)state.HeldFizz.Count
            ? state.HeldFizz[heldIndex] : null;

        private void Awake()
        {
            state = FizzNurseryState.Session;
            template = new StarterSpriteTemplate();
            ui = new NurseryUI();
            view = CanvasView(topCage.GetComponentInParent<Canvas>(), "Инкубатор", 20);
            BuildIncubator();
            BuildHolding();
            for (int i = 0; i < cagePreviews.Length; i++)
                cagePreviews[i] = Portrait(ui, topCage, new Rect(5 + i * 24, 5, 28, 30));
            view.gameObject.SetActive(false);
            view.gameObject.AddComponent<RoomOverlay>();
            if (workstation != null)
                workstation.SetActive(state.HasIncubator);
            RefreshTopCage();
        }

        private Texture2D BuildUnknownPreview()
        {
            Color32[] pixels = template.Compose(CreatureGenotype.Sun.Palette, StarterEye.Relaxed, StarterMouth.Smile);
            int size = StarterSpriteTemplate.CanvasSize;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int i = y * size + x;
                if (pixels[i].a == 0)
                    continue;

                bool edge = x == 0 || x == size - 1 || y == 0 || y == size - 1 || pixels[i - 1].a == 0 ||
                    pixels[i + 1].a == 0 || pixels[i - size].a == 0 || pixels[i + size].a == 0;
                byte shade = edge ? (byte)100 : (byte)154;
                pixels[i] = new Color32(shade, shade, shade, pixels[i].a);
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Неизвестный детёныш",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return texture;
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextRefresh)
                Refresh();
            if (!view.gameObject.activeSelf)
                return;

            if (creatureDetails.IsOpen && GameMenu.AllowsGameplayInput &&
                Mouse.current?.rightButton.wasPressedThisFrame == true)
            {
                creatureDetails.Back();
                return;
            }

            if (inventory.BlocksEscapeThisFrame || !GameMenu.UseGameplayEscape())
                return;

            if (creatureDetails.IsOpen)
                creatureDetails.Back();
            else if (holding.gameObject.activeSelf)
                Open();
            else
                Close();
        }

        private void BuildIncubator()
        {
            main = Place(view, "Инкубация", ViewBounds);
            var panel = Panel(ui, main, "Инкубатор", new Rect(249, 197, 1038, 630));
            ui.Label(panel, "Инкубатор", new Rect(30, 19, 530, 56), 36, Wood, bold: true);
            Action(ui, panel, "incubator.close", new Rect(852, 23, 148, 48), "Готово", Close);
            ui.Label(panel, "Скорость инкубации ×2", new Rect(32, 82, 660, 32), 21, Sage);

            for (int i = 0; i < SlotCount; i++)
            {
                int index = i;
                var button = ui.Button(panel, $"incubator.slot.{i + 1}", new Rect(31 + i * 246, 131, 227, 235),
                    Linen, () => SelectSlot(index));
                ui.Label(button.transform, $"Ячейка {i + 1}", new Rect(0, 8, 227, 37), 22, Wood,
                    TextAnchor.MiddleCenter, true);
                var picture = Portrait(ui, button.transform, new Rect(57, 57, 113, 113));
                var question = ui.Label(button.transform, "?", new Rect(57, 57, 113, 113), 53, Paper,
                    TextAnchor.MiddleCenter, true);
                question.enabled = false;
                var timer = ui.Label(button.transform, "", new Rect(8, 175, 211, 46), 20, Sage,
                    TextAnchor.MiddleCenter, true);
                slots[i] = new IncubatorSlot { Button = button, Preview = picture, State = timer, Unknown = question };
            }

            geneCodeSection = Place(panel, "Генокод детёныша", new Rect(0, 0, 1030, 622));
            ui.Label(geneCodeSection, "Генокод детёныша", new Rect(32, 384, 660, 40), 22, Wood, bold: true);
            var codeField = ui.Block(geneCodeSection, "Генокод", new Rect(31, 427, 662, 51), Linen).rectTransform;
            geneCode = ui.Label(codeField, "", new Rect(13, 0, 637, 51), 21, Wood);
            copyCode = Action(ui, geneCodeSection, "incubator.code.copy", new Rect(713, 427, 287, 51), "Скопировать генокод",
                CopyGeneCode);
            returnEgg = Action(ui, panel, "incubator.egg.return", new Rect(713, 375, 287, 44), "Вернуть в инвентарь",
                ReturnEgg);

            ui.Block(panel, "Разделитель", new Rect(31, 506, 969, 2), Linen, false);
            holdingCount = ui.Label(panel, "", new Rect(32, 527, 625, 59), 24, Wood, bold: true);
            Action(ui, panel, "incubator.holding", new Rect(706, 534, 294, 51), "Управление клеткой", OpenHolding);
        }

        private void BuildHolding()
        {
            holding = Place(view, "Верхняя клетка", ViewBounds);
            var panel = Panel(ui, holding, "Управление верхней клеткой", new Rect(249, 208, 1038, 609));
            holdingTitle = ui.Label(panel, "", new Rect(30, 20, 630, 54), 34, Wood, bold: true);
            Action(ui, panel, "incubator.holding.back", new Rect(747, 23, 252, 48), "К инкубатору", Open);
            var portraitFrame = ui.Block(panel, "Физз", new Rect(33, 107, 219, 221), Linen).rectTransform;
            heldPortrait = Portrait(ui, portraitFrame, new Rect(21, 20, 177, 177));
            heldName = ui.Label(panel, "", new Rect(284, 107, 382, 54), 28, Wood, bold: true);
            heldName.resizeTextForBestFit = true;
            heldName.resizeTextMinSize = 20;
            heldName.resizeTextMaxSize = 28;
            heldStatus = ui.Label(panel, "", new Rect(285, 171, 382, 52), 22, Sage);
            previousHeld = Action(ui, panel, "incubator.holding.prev", new Rect(284, 268, 180, 48), "Предыдущий",
                () => ChangeHeld(-1));
            nextHeld = Action(ui, panel, "incubator.holding.next", new Rect(478, 268, 180, 48), "Следующий",
                () => ChangeHeld(1));
            heldGrades = new TraitGrid(ui, panel, holding, new Rect(698, 141, 94, 72), "incubator.holding.grade");

            ui.Block(panel, "Разделитель", new Rect(33, 358, 964, 2), Linen, false);
            ui.Label(panel, "Переселить в питомник", new Rect(33, 377, 956, 48), 24, Wood, bold: true);
            for (int i = 0; i < destinations.Length; i++)
            {
                int cage = i;
                Button button = Action(ui, panel, $"incubator.move.{i + 1}",
                    new Rect(33 + i % 4 * 245, 435 + i / 4 * 73, 226, 64),
                    "", () => MoveHeld(cage));
                destinations[i] = (button, button.GetComponentInChildren<Text>());
            }

            creatureDetails = new CreatureDetailsView(ui, template, holding, "incubator", GetHeldPortrait, heldPortraits);
            heldInfo = creatureDetails.AddInfoButton(portraitFrame, "incubator.holding.info", () => SelectedHeld,
                heldGrades.HideTooltip);
        }

        public void Open() => OpenView(false);

        public void OpenHolding() => OpenView(true);

        private void OpenView(bool showHolding)
        {
            if (!state.HasIncubator)
                return;

            creatureDetails.Close();
            EventSystem.current?.SetSelectedGameObject(null);
            main.gameObject.SetActive(!showHolding);
            holding.gameObject.SetActive(showHolding);
            inventory.SetAvailable(false);
            view.gameObject.SetActive(true);
            Refresh();
        }

        private void Close()
        {
            creatureDetails.Close();
            EventSystem.current?.SetSelectedGameObject(null);
            view.gameObject.SetActive(false);
            inventory.SetAvailable(true);
        }

        private void SelectSlot(int index)
        {
            if ((uint)index >= (uint)state.AvailableIncubatorSlots)
                return;

            state.Synchronize();
            if (state.IncubatorEgg(index) != null)
            {
                selectedSlot = index;
                Refresh();
                return;
            }

            inventory.Open("Выбрать яйцо для инкубатора", egg =>
            {
                if (!state.TryInstallEgg(index, egg))
                    return false;

                selectedSlot = index;
                Refresh();
                return true;
            });
        }

        private void CopyGeneCode()
        {
            if (state.HasIncubatorPreview && state.IncubatorEgg(selectedSlot) is FizzEgg egg)
                GUIUtility.systemCopyBuffer = egg.GeneCode;
        }

        private void ReturnEgg()
        {
            state.TryReturnEgg(selectedSlot);
            Refresh();
        }

        private void Refresh()
        {
            nextRefresh = Time.unscaledTime + .2f;
            state.Synchronize();
            RefreshTopCage();
            if (!view.gameObject.activeSelf)
                return;

            if (holding.gameObject.activeSelf)
                RefreshHolding();
            else
                RefreshIncubator();
        }

        private void RefreshIncubator()
        {
            int available = state.AvailableIncubatorSlots;
            bool hasPreview = state.HasIncubatorPreview;
            if (state.IncubatorEgg(selectedSlot) == null)
            {
                selectedSlot = -1;
                for (int i = 0; i < available; i++)
                {
                    if (state.IncubatorEgg(i) == null)
                        continue;
                    selectedSlot = i;
                    break;
                }
            }

            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                slot.Button.gameObject.SetActive(i < available);
                if (i >= available)
                    continue;

                slot.Button.image.rectTransform.anchoredPosition = new Vector2(31 + (SlotCount - available) * 123 + i * 246, -131);
                FizzEgg egg = state.IncubatorEgg(i);
                bool showPortrait = egg != null && hasPreview;
                if (slot.Egg != egg || (slot.Texture != null) != showPortrait)
                {
                    Destroy(slot.Texture);
                    slot.Egg = egg;
                    slot.Texture = showPortrait ? template.CreateTexture(egg.Offspring.Genes.Palette,
                        egg.Offspring.Eye, egg.Offspring.Mouth) : null;
                    SetPicture(slot.Preview, egg == null ? null : slot.Texture ?? (unknownPreview ??= BuildUnknownPreview()));
                }
                slot.Unknown.enabled = egg != null && !hasPreview;
                slot.Button.image.color = i == selectedSlot ? Hex(0xc4d7ad) : Linen;
                slot.State.text = IncubatorEggStatus(egg);
            }

            geneCodeSection.gameObject.SetActive(hasPreview);
            geneCode.text = hasPreview ? state.IncubatorEgg(selectedSlot)?.GeneCode ?? "Поместите яйцо в ячейку" : "";
            copyCode.interactable = hasPreview && selectedSlot >= 0;
            returnEgg.interactable = selectedSlot >= 0;
            holdingCount.text = HoldingOccupancy;
        }

        private string IncubatorEggStatus(FizzEgg egg)
        {
            if (egg == null)
                return "Поместить яйцо";

            double remaining = state.SecondsUntil(egg.HatchesAt);
            return remaining <= 0 ? "Готово · ждёт места" : $"До вылупления · {Timer(remaining)}";
        }

        private void RefreshTopCage()
        {
            for (int i = 0; i < cagePreviews.Length; i++)
                SetPicture(cagePreviews[i], i < state.HeldFizz.Count ? GetHeldPortrait(state.HeldFizz[i]) : null);
        }

        private void RefreshHolding()
        {
            int count = state.HeldFizz.Count;
            holdingTitle.text = HoldingOccupancy;
            heldIndex = Mathf.Clamp(heldIndex, 0, Mathf.Max(0, count - 1));
            CreatureArchiveEntry pet = SelectedHeld;
            SetPicture(heldPortrait, pet == null ? null : GetHeldPortrait(pet));
            heldInfo.gameObject.SetActive(pet != null);
            heldName.text = pet == null ? "Верхняя клетка пока пуста" : $"{pet.Name} · {heldIndex + 1} из {count}";
            heldStatus.text = pet == null ? "" : pet.IsSterilized
                ? "В спячке до переселения\nСтерилизован" : "В спячке до переселения";
            heldGrades.Show(pet?.Genotype);
            previousHeld.interactable = heldIndex > 0;
            nextHeld.interactable = heldIndex < count - 1;
            for (int i = 0; i < destinations.Length; i++)
            {
                bool owned = state.OwnsCage(i);
                destinations[i].Button.gameObject.SetActive(owned);
                if (!owned)
                    continue;

                int occupied = state.Count(i);
                destinations[i].Label.text = $"Клетка {i + 1}\n{occupied} / {FizzNurseryState.Capacity}";
                destinations[i].Button.interactable = pet != null && occupied < FizzNurseryState.Capacity;
            }
        }

        private void ChangeHeld(int delta)
        {
            heldIndex += delta;
            RefreshHolding();
        }

        private void MoveHeld(int destination)
        {
            if (SelectedHeld is CreatureArchiveEntry pet && state.TryMoveHeldFizz(pet, destination))
                Refresh();
        }

        private Texture2D GetHeldPortrait(CreatureArchiveEntry pet)
        {
            if (!heldPortraits.TryGetValue(pet, out Texture2D portrait))
            {
                portrait = template.CreateTexture(pet.PortraitPalette, pet.Eye, pet.Mouth);
                heldPortraits.Add(pet, portrait);
            }
            return portrait;
        }

        private void OnDestroy()
        {
            creatureDetails?.Release();
            if (view != null)
                Destroy(view.parent.gameObject);
            foreach (var slot in slots)
                Destroy(slot?.Texture);
            Destroy(unknownPreview);
            foreach (var portrait in heldPortraits.Values)
                Destroy(portrait);
            ui?.Release();
        }
    }
}
