using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    [DisallowMultipleComponent]
    public sealed partial class FizzNursery : MonoBehaviour
    {
        private const int RackCapacity = FizzNurseryState.MaxCageCount;
        private const int Capacity = FizzNurseryState.Capacity;
        private static readonly float[] ShelfTops = { 50, 197, 332, 462 };
        private static readonly Rect ViewBounds = new(0, 0, 1536, 1024);
        private static readonly Color Paper = Hex(0xfff0d6);
        private static readonly Color Wood = Hex(0x4f3a28);
        private static readonly Color Sage = Hex(0x294d43);
        private static readonly Color Linen = Hex(0xebdabc);
        private static readonly Color PaleSage = Hex(0xcdddb5);
        private static readonly Color Shadow = new Color32(100, 57, 29, 109);

        [SerializeField] private Sprite roomArt, doorArt, rackArt, cageArt, habitatArt;
        [SerializeField] private Sprite smallBedArt, hammockArt;
        [SerializeField] private Sprite bottleArt, fullBottleArt, bowlArt, fullBowlArt, shadowArt;

        private readonly Dictionary<CreatureArchiveEntry, Texture2D> portraits = new();
        private readonly GameObject[] cageHotspots = new GameObject[RackCapacity];
        private readonly Text[] cageLabels = new Text[RackCapacity];
        private readonly RawImage[,] miniatures = new RawImage[RackCapacity, Capacity];
        private readonly ResidentView[] residents = new ResidentView[Capacity];

        private NurseryUI ui;
        private StarterSpriteTemplate template;
        private FizzNurseryState state;
        private EggInventoryView inventory;
        private RectTransform room, habitat, feedNotice;
        private Text habitatTitle, habitatEmpty, waterStatus, foodStatus, feedNoticeLabel;
        private Image bottle, bowl, habitatBackground;
        private int activeCage = -1;
        private float feedNoticeUntil;

        private void Awake()
        {
            state = FizzNurseryState.Session;
            ui = new NurseryUI();
            template = new StarterSpriteTemplate();

            var canvas = new GameObject("Питомник · интерфейс", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = new Vector2(1536, 864);

            room = CreateView(canvas.transform, "Питомник");
            habitat = CreateView(canvas.transform, "Внутри клетки");
            BuildRoom();
            BuildHabitat();
            BuildManagement();
            BuildCareDetails();
            BuildEggDetails();
            BuildRobotMenu();
            inventory = canvas.gameObject.AddComponent<EggInventoryView>();
            habitat.gameObject.SetActive(false);
            habitat.gameObject.AddComponent<RoomOverlay>();
            RefreshRoom();
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCareRefresh)
            {
                RefreshCare();
                RefreshRobotMenu();
            }
            if (activeCage < 0)
            {
                if (selectedRobot != null && !inventory.BlocksEscapeThisFrame && GameMenu.UseGameplayEscape())
                    CloseRobot();
                return;
            }

            if (feedNotice.gameObject.activeSelf && Time.unscaledTime >= feedNoticeUntil)
                feedNotice.gameObject.SetActive(false);
            AnimatePetting();

            if (careDetails.gameObject.activeSelf && GameMenu.AllowsGameplayInput &&
                Mouse.current?.rightButton.wasPressedThisFrame == true)
            {
                if (creatureDetails.IsOpen)
                    creatureDetails.Back();
                else
                    CloseCareDetails();
                return;
            }

            if (inventory.BlocksEscapeThisFrame || !GameMenu.UseGameplayEscape())
                return;

            if (creatureDetails.IsOpen)
                creatureDetails.Back();
            else if (careRename.gameObject.activeInHierarchy)
                CloseCareRename();
            else if (careDetails.gameObject.activeSelf)
                CloseCareDetails();
            else if (eggDetails.gameObject.activeSelf)
                CloseEggDetails();
            else if (management.gameObject.activeSelf)
                CloseManagement();
            else
                CloseHabitat();
        }

        private void OnDestroy()
        {
            creatureDetails?.Release();
            foreach (Texture2D portrait in portraits.Values)
                Destroy(portrait);
            Destroy(eggIcon);
            ui?.Release();
        }

        private static RectTransform CreateView(Transform parent, string name)
        {
            var view = Place(parent, name, ViewBounds);
            view.anchorMin = view.anchorMax = view.pivot = new Vector2(.5f, .5f);
            view.anchoredPosition = Vector2.zero;
            return view;
        }

        private void BuildRoom()
        {
            SpriteImage(room, "Стены и пол", ViewBounds, roomArt);
            var door = SpriteImage(room, "nursery.exit", new Rect(90, 278, 288, 454), doorArt);
            Vector2 rackPosition = new(961, 397);
            Vector2 rackScale = new(.52f, .60f);
            var rack = Place(room, "Стеллаж", new Rect(rackPosition, new Vector2(1000, 614)));
            rack.localScale = new Vector3(rackScale.x, rackScale.y, 1);
            SpriteImage(rack, "Тень стеллажа", new Rect(-9, 547, 1038, 116), shadowArt).color = Shadow;
            SpriteImage(rack, "Стеллаж с четырьмя полками", new Rect(0, 0, 1000, 614), rackArt);

            var tips = Place(room, "Подсказки", ViewBounds);
            BindHotspot(door, tips, "Приёмная", "Вернуться в приёмную.", new Vector2(234, 163),
                () => SceneManager.LoadScene("Reception"));
            for (int i = 0; i < RackCapacity; i++)
            {
                int cageIndex = i;
                Vector2 position = new(118 + i % 2 * 419, ShelfTops[i / 2]);
                var cage = SpriteImage(rack, $"nursery.cage.{i + 1}", new Rect(position, new Vector2(348, 123)), cageArt);
                cageHotspots[i] = cage.gameObject;
                for (int j = 0; j < Capacity; j++)
                    miniatures[i, j] = Portrait(cage.transform, new Rect(76 + j * 40, 48, 46, 46));

                Vector2 topCenter = rackPosition + Vector2.Scale(position + new Vector2(174, 0), rackScale);
                var badge = ui.Block(room, "Табличка", new Rect(topCenter.x - 86, topCenter.y + 62, 172, 24), Wood)
                    .rectTransform;
                cageLabels[i] = ui.Label(badge, "", new Rect(4, 0, 164, 24), 18, Paper,
                    TextAnchor.MiddleCenter, true);
                BindHotspot(cage, tips, CageName(cageIndex), "Заглянуть внутрь.",
                    topCenter - new Vector2(0, 110), () => OpenHabitat(cageIndex));
            }
            BuildRobotHotspots(tips);
            tips.SetAsLastSibling();
        }

        private void BuildHabitat()
        {
            habitatBackground = SpriteImage(habitat, "Подстилка и мягкий уголок", ViewBounds, habitatArt);
            ActionButton(habitat, "nursery.back", new Rect(48, 105, 214, 54), "К стеллажу", CloseHabitat);
            var header = ui.Block(habitat, "Текущая клетка", new Rect(575, 105, 386, 54), Paper).rectTransform;
            ActionButton(header, "nursery.cage.prev", new Rect(6, 6, 47, 42), "←", () => SwitchCage(-1));
            habitatTitle = ui.Label(header, "", new Rect(55, 0, 276, 54), 26, Wood, TextAnchor.MiddleCenter, true);
            ActionButton(header, "nursery.cage.next", new Rect(333, 6, 47, 42), "→", () => SwitchCage(1));
            ActionButton(habitat, "nursery.manage", new Rect(1144, 105, 344, 54), "Физзы · Управление", OpenManagement);
            habitatEmpty = ui.Label(habitat, "Клетка пока пуста", new Rect(605, 639, 420, 48), 25, Wood,
                TextAnchor.MiddleCenter, true);

            for (int i = 0; i < Capacity; i++)
                residents[i] = BuildResident();

            bottle = SpriteImage(habitat, "nursery.water", new Rect(1282, 337, 94, 278), bottleArt);
            bowl = SpriteImage(habitat, "nursery.food", new Rect(1220, 719, 200, 130), bowlArt);
            waterStatus = SupplyStatus("Поилка", new Rect(1218, 624, 212, 41));
            foodStatus = SupplyStatus("Кормушка", new Rect(1218, 860, 212, 41));
            var tips = Place(habitat, "Подсказки", ViewBounds);
            BindHotspot(bottle, tips, "Поилка", "Нажмите, чтобы налить воду.", new Vector2(1324, 222), () =>
            {
                state.FillWater(activeCage);
                RefreshCare();
            });
            BindHotspot(bowl, tips, "Кормушка", "Одна пачка за наполнение.", new Vector2(1320, 605), FillFeeder);
            BuildNest();
            feedNotice = ui.Block(habitat, "Уведомление о корме", new Rect(459, 858, 618, 51), Sage).rectTransform;
            feedNoticeLabel = ui.Label(feedNotice, "", new Rect(12, 0, 594, 51), 21, Paper,
                TextAnchor.MiddleCenter, true);
            feedNotice.gameObject.SetActive(false);
        }

        private void FillFeeder()
        {
            FeedResult result = state.FeedCage(activeCage);
            feedNoticeLabel.text = result switch
            {
                FeedResult.Filled => $"Кормушка наполнена · Пачек осталось {state.FoodPacks}",
                FeedResult.EmptyInventory => "Корм закончился · Магазин в приёмной",
                FeedResult.Unavailable => "Клетка ещё не куплена",
                _ => "Кормушка уже полна"
            };
            feedNoticeUntil = Time.unscaledTime + 4;
            feedNotice.gameObject.SetActive(true);
            RefreshCare();
        }

        private Text SupplyStatus(string name, Rect bounds)
        {
            var plaque = ui.Block(habitat, name, bounds, Paper).rectTransform;
            return ui.Label(plaque, "", new Rect(3, 0, bounds.width - 6, bounds.height), 18, Wood,
                TextAnchor.MiddleCenter, true);
        }

        private void OpenHabitat(int cage)
        {
            if (!state.OwnsCage(cage))
                return;

            activeCage = cage;
            feedNotice.gameObject.SetActive(false);
            EventSystem.current?.SetSelectedGameObject(null);
            room.gameObject.SetActive(false);
            habitat.gameObject.SetActive(true);
            RefreshHabitat();
        }

        private void SwitchCage(int direction) =>
            OpenHabitat((activeCage + direction + state.CageCount) % state.CageCount);

        private void CloseHabitat()
        {
            EventSystem.current?.SetSelectedGameObject(null);
            activeCage = -1;
            habitat.gameObject.SetActive(false);
            RefreshRoom();
            room.gameObject.SetActive(true);
        }

        private void RefreshRoom()
        {
            RefreshRobotHotspots();
            for (int i = 0; i < RackCapacity; i++)
            {
                bool owned = state.OwnsCage(i);
                cageHotspots[i].SetActive(owned);
                cageLabels[i].transform.parent.gameObject.SetActive(owned);
                if (!owned)
                    continue;

                var pets = state.Residents(i).ToArray();
                cageLabels[i].text = $"{CageName(i)}   ·   {pets.Length} / {Capacity}";
                for (int j = 0; j < Capacity; j++)
                    SetPicture(miniatures[i, j], j < pets.Length ? GetPortrait(pets[j]) : null);
            }
        }

        private void RefreshHabitat()
        {
            RefreshResidents();
            RefreshCare();
        }

        private void RefreshResidents()
        {
            var pets = state.Residents(activeCage).ToArray();
            habitatTitle.text = $"{CageName(activeCage)}   ·   {pets.Length} / {Capacity}";
            habitatEmpty.enabled = pets.Length == 0;
            for (int i = 0; i < Capacity; i++)
            {
                var resident = residents[i];
                resident.Root.gameObject.SetActive(i < pets.Length);
                if (i >= pets.Length)
                    continue;

                CreatureArchiveEntry pet = pets[i];
                resident.Entry = pet;
                resident.Inspect.name = $"nursery.inspect.{pet.Id}";
                int row = i / 3;
                int rowCount = Mathf.Min(3, pets.Length - row * 3);
                resident.Root.anchoredPosition = new Vector2(724 + (i % 3 - (rowCount - 1) * .5f) * 184,
                    -(455 + row * 214));
                float size = pet.Genotype.Size switch
                {
                    SizeGene.Small => 141,
                    SizeGene.Large => 172,
                    _ => 156
                };
                var rect = resident.Portrait.rectTransform;
                rect.anchoredPosition = new Vector2((176 - size) * .5f, -132 + size * StarterSpriteTemplate.PortraitFloor);
                rect.sizeDelta = Vector2.one * size;
                resident.Inspect.image.rectTransform.anchoredPosition = rect.anchoredPosition;
                resident.Inspect.image.rectTransform.sizeDelta = rect.sizeDelta;
                SetPicture(resident.Portrait, GetPortrait(pet));
                resident.Name.text = pet.Name;
            }
        }

        private void RefreshSupplies()
        {
            double water = state.WaterLevel(activeCage);
            double food = state.FoodLevel(activeCage);
            bottle.sprite = water > 0 ? fullBottleArt : bottleArt;
            bowl.sprite = food > 0 ? fullBowlArt : bowlArt;
            waterStatus.text = water > 0 ? $"Вода · {Percent(water)}%" : "Поилка пуста";
            foodStatus.text = food > 0 ? $"Корм · {Percent(food)}%" : "Кормушка пуста";
        }

        private Texture2D GetPortrait(CreatureArchiveEntry pet)
        {
            if (!portraits.TryGetValue(pet, out Texture2D portrait))
            {
                portrait = template.CreateTexture(pet.PortraitPalette, pet.Eye, pet.Mouth);
                portraits.Add(pet, portrait);
            }
            return portrait;
        }

        private RawImage Portrait(Transform parent, Rect bounds)
        {
            RawImage portrait = ui.Picture(parent, "Физз", bounds);
            portrait.uvRect = StarterSpriteTemplate.PortraitUv;
            return portrait;
        }

        private static string CageName(int cage) => $"Клетка {cage + 1}";

        private static Image SpriteImage(Transform parent, string name, Rect bounds, Sprite sprite)
        {
            var image = Place(parent, name, bounds).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private void BindHotspot(Image graphic, Transform tips, string title, string description, Vector2 position,
            UnityAction onClick)
        {
            graphic.raycastTarget = true;
            var outline = graphic.gameObject.AddComponent<Outline>();
            outline.effectColor = Hex(0x0ead9e);
            outline.effectDistance = new Vector2(4, 4);
            var button = graphic.gameObject.AddComponent<Button>();
            button.targetGraphic = graphic;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = PaleSage;
            button.colors = colors;
            button.onClick.AddListener(onClick);

            const float width = 329;
            var tip = ui.Block(tips, $"Подсказка · {title}", new Rect(position.x - width / 2, position.y, width, 94),
                Sage).rectTransform;
            ui.Label(tip, title, new Rect(17, 7, width - 34, 32), 24, Paper, bold: true);
            ui.Label(tip, description, new Rect(17, 38, width - 34, 49), 19, PaleSage);
            tip.gameObject.SetActive(false);
            graphic.gameObject.AddComponent<RoomHotspot>().SetTooltip(tip.gameObject);
        }

        private Button ActionButton(Transform parent, string id, Rect bounds, string label, UnityAction click)
        {
            var button = ui.Button(parent, id, bounds, Sage, click);
            ui.Label(button.transform, label, new Rect(7, 0, bounds.width - 14, bounds.height),
                22, Paper, TextAnchor.MiddleCenter, true);
            return button;
        }
    }
}
