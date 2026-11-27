using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    [DisallowMultipleComponent]
    public sealed partial class GreenhousePrototype : MonoBehaviour
    {
        private const string DeviceName = "Геноскоп";
        private static readonly Vector2 DesignSize = new(1200, 740);
        private static readonly string[] ChildIds = { "child.1", "child.2", "child.3", "child.4" };
        private const float PortraitDisplayScale = .60f;
        private const float StagePetTop = 63f;
        private const float StagePetSize = 227f;
        private static readonly Vector2 EmptyParentSlotSize = new(117, 115);
        private static readonly Rect InspectorPetBounds = new(24, 65, 110, 107);
        private static readonly Rect GalleryPetBounds = new(24, 9, 111, 111);

        private sealed class OffspringPreview
        {
            public readonly CreatureGenotype Genes;
            public readonly (StarterEye Eye, StarterMouth Mouth) Expression;
            public readonly Texture2D Art;

            public OffspringPreview(CreatureGenotype genes, (StarterEye Eye, StarterMouth Mouth) expression, Texture2D art)
            {
                Genes = genes;
                Expression = expression;
                Art = art;
            }
        }

        private readonly CreatureArchiveEntry[] parents = new CreatureArchiveEntry[2];
        private readonly Dictionary<CreatureArchiveEntry, Texture2D> analysisPortraits = new();
        private readonly Button[] parentButtons = new Button[2];
        private readonly RawImage[] stagePets = new RawImage[2];
        private readonly Button[] parentPortraitButtons = new Button[2];
        private readonly Button[] replaceButtons = new Button[2];
        private readonly RectTransform[] emptyParentMarkers = new RectTransform[2];
        private readonly RawImage[] parentSexIcons = new RawImage[2];
        private readonly Image[] parentFurSwatches = new Image[2];
        private readonly Text[] parentLabels = new Text[2];
        private readonly Text[] parentArchiveLabels = new Text[2];
        private readonly Button[] childButtons = new Button[4];
        private readonly RawImage[] childPortraits = new RawImage[4];
        private readonly RawImage[] childSexIcons = new RawImage[4];
        private readonly Text[] childLabels = new Text[4];
        private readonly Text[] statLabels = new Text[InspectorTraits.Length];
        private readonly Text[] statValues = new Text[InspectorTraits.Length];
        private readonly Texture2D[] sexIcons = new Texture2D[4];
        private OffspringPreview[] children;
        private StarterSpriteTemplate starterTemplate;

        [SerializeField] private GameObject laboratory;
        [SerializeField] private GameObject workstation;

        private NurseryUI ui;
        private Canvas interfaceCanvas;
        private RectTransform root;
        private RectTransform inspectorDetails;
        private RawImage inspectPortrait, inspectSexIcon, inspectSpeciesIcon;
        private Text inspectTitle, inspectRole, inspectHint, sizeValue, furValue, irisValue, childHint;
        private Text actionLabel, previewStatus;
        private Text inspectSpeciesName, geneCodeFeedback;
        private Button backgroundButton, breedingButton, copyGeneCodeButton;
        private Texture2D deviceArt, fizzSpeciesIcon;
        private int selectedParent = -1;
        private int selectedChild = -1;

        private bool HasParentPair => parents[0] != null && parents[1] != null;
        private bool CanBreedPair => HasParentPair &&
            CreatureGenotype.CanCross(parents[0].Analysis.Genotype, parents[1].Analysis.Genotype);
        private bool ParentsShareSpecies => parents[0].Species.Id == parents[1].Species.Id;
        private bool CanCopyGeneCode => selectedChild >= 0 && CreatureGeneCode.Supports(children[selectedChild].Genes);

        private void Awake()
        {
            if (workstation != null)
                workstation.SetActive(FizzNurseryState.Session.HasGenoscope);

            ui = new NurseryUI();
            starterTemplate = new StarterSpriteTemplate();
            deviceArt = BuildDeviceIcon();
            fizzSpeciesIcon = BuildFizzSpeciesIcon();
            for (int i = 0; i < sexIcons.Length; i++)
                sexIcons[i] = BuildSexIcon((CreatureSex)i);
            BuildInterface();
            interfaceCanvas.gameObject.SetActive(laboratory == null);
            interfaceCanvas.gameObject.AddComponent<RoomOverlay>();
            FitToScreen();
            ClearSelection();
            RefreshPreviewStatus();
        }

        private Texture2D GetAnalysisPortrait(CreatureArchiveEntry entry)
        {
            if (!analysisPortraits.TryGetValue(entry, out Texture2D portrait))
            {
                portrait = starterTemplate.CreateTexture(entry.Analysis.Genotype.Palette, entry.Eye, entry.Mouth);
                analysisPortraits.Add(entry, portrait);
            }
            return portrait;
        }

        private void DestroyPreviewTextures()
        {
            if (children == null)
                return;

            foreach (OffspringPreview child in children)
                Destroy(child.Art);
        }

        private void OnDestroy()
        {
            foreach (Texture2D portrait in analysisPortraits.Values)
                Destroy(portrait);
            DestroyPreviewTextures();
            Destroy(deviceArt);
            Destroy(fizzSpeciesIcon);
            foreach (Texture2D icon in sexIcons)
                Destroy(icon);
            ui?.Release();
        }

        private void Update()
        {
            if (!interfaceCanvas.isActiveAndEnabled)
                return;

            FitToScreen();
            if ((archiveSlot >= 0 || laboratory != null) && GameMenu.UseGameplayEscape())
            {
                if (archiveSlot >= 0 && archiveSpeciesMenu.gameObject.activeSelf)
                    SetSpeciesMenuOpen(false);
                else if (archiveSlot >= 0)
                    CloseArchive();
                else if (laboratory != null)
                    CloseInterface();
            }

            for (int i = 0; i < stagePets.Length; i++)
            {
                if (parents[i] == null)
                    continue;

                var rect = stagePets[i].rectTransform;
                float offset = i == selectedParent ? Mathf.Round(2 * Mathf.Sin(Time.unscaledTime * 2.6f)) : 0f;
                float restingY = -StagePetTop + (rect.sizeDelta.y - StagePetSize) * StarterSpriteTemplate.PortraitFloor;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, restingY + offset);
                parentPortraitButtons[i].image.rectTransform.anchoredPosition = rect.anchoredPosition;
            }
        }

        public void OpenInterface()
        {
            if (laboratory != null && !FizzNurseryState.Session.HasGenoscope)
                return;

            if (laboratory != null)
                laboratory.SetActive(false);

            FitToScreen();
            interfaceCanvas.gameObject.SetActive(true);
        }

        private void CloseInterface()
        {
            for (int i = 0; i < parents.Length; i++)
            {
                parents[i] = null;
                RefreshParentSlot(i);
            }

            DestroyPreviewTextures();
            children = null;
            ClearSelection();
            RefreshPreviewStatus();
            interfaceCanvas.gameObject.SetActive(false);
            laboratory.SetActive(true);
        }

        private static Texture2D LoadArt(string name)
        {
            var texture = Resources.Load<Texture2D>("BreedingWorld/" + name);
            if (texture != null)
                texture.filterMode = FilterMode.Point;
            return texture;
        }

        private void BuildInterface()
        {
            var canvas = new GameObject(DeviceName + " · интерфейс", typeof(RectTransform), typeof(Canvas),
                typeof(GraphicRaycaster)).GetComponent<Canvas>();
            interfaceCanvas = canvas;
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var events = new GameObject("Мышь", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
            }

            var backdropImage = ui.Block(canvas.transform, "selection.clear", new Rect(), Ink, false);
            backdropImage.raycastTarget = true;
            backgroundButton = backdropImage.gameObject.AddComponent<Button>();
            backgroundButton.targetGraphic = backdropImage;
            backgroundButton.transition = Selectable.Transition.None;
            backgroundButton.navigation = new Navigation { mode = Navigation.Mode.None };
            backgroundButton.onClick.AddListener(HandleBackdropClick);
            var backdrop = backdropImage.rectTransform;
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;

            root = Place(canvas.transform, DeviceName, new Rect(Vector2.zero, DesignSize));
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
            root.anchoredPosition = Vector2.zero;
            ui.Grid(root, new Rect(Vector2.zero, DesignSize), Line);

            var dashboard = Place(root, "Экран прогноза", new Rect(Vector2.zero, DesignSize));
            dashboardGroup = dashboard.gameObject.AddComponent<CanvasGroup>();
            var header = ui.Frame(dashboard, DeviceName, new Rect(28, 20, 1144, 68));
            ui.Picture(header, "Символ ДНК", new Rect(12, 6, 56, 56), deviceArt);
            ui.Label(header, DeviceName, new Rect(80, 0, 360, 45), 33, Cream, bold: true);
            ui.Label(header, "Прогноз потомства по анализам ДНК", new Rect(82, 41, 490, 19), 15, Muted);
            if (laboratory != null)
            {
                var close = ui.Button(header, "genoscope.close", new Rect(910, 14, 217, 40), Recess, CloseInterface);
                ui.Label(close.transform, "В лабораторию", new Rect(6, 0, 205, 40), 17, Mint,
                    TextAnchor.MiddleCenter, true);
            }
            BuildGreenhouse(dashboard);
            BuildInspector(dashboard);
            BuildPreviewPanel(dashboard);
            BuildGallery(dashboard);
            BuildArchive();
        }

        private void BuildGreenhouse(RectTransform dashboard)
        {
            var panel = ui.Frame(dashboard, "Оранжерея", new Rect(28, 104, 732, 365));
            ui.Picture(panel, "Пиксельная оранжерея", new Rect(4, 4, 724, 357), LoadArt("Greenhouse"));
            ui.Reticle(panel, new Rect(12, 12, 708, 341), Trace);
            var title = ui.Block(panel, "Метка пары", new Rect(20, 20, 234, 32), Ink).rectTransform;
            ui.Block(title, "Метка камеры", new Rect(11, 13, 6, 6), Mint, false);
            ui.Label(title, "Камера наблюдения", new Rect(25, 0, 203, 32), 15, Cream, bold: true);

            for (int i = 0; i < parents.Length; i++)
            {
                int index = i;
                float x = StagePortraitX(i);
                float floor = StagePetTop + StagePetSize * StarterSpriteTemplate.PortraitFloor;
                var pad = ui.Block(panel, "Площадка образца", new Rect(x + 32, floor - 7, 163, 20),
                    new Color(.04f, .12f, .19f, .74f)).rectTransform;
                ui.Block(pad, "Кромка площадки", new Rect(11, 16, 141, 2), Trace, false);
                ui.Block(pad, "Подсветка площадки", new Rect(59, 16, 45, 2), Mint, false);
                stagePets[i] = ui.Picture(panel, "Портрет из архива", new Rect());
                stagePets[i].uvRect = StarterSpriteTemplate.PortraitUv;
                var hit = ui.Button(panel, "", new Rect(), Color.clear, () => SelectParent(index));
                parentPortraitButtons[i] = hit;
                hit.transition = Selectable.Transition.None;
                hit.gameObject.AddComponent<StarterPortraitHitArea>().Configure(stagePets[i], starterTemplate);
                Rect markerBounds = new(Vector2.zero, EmptyParentSlotSize);
                var marker = ui.Block(hit.transform, "Пустое место родителя", markerBounds,
                    new Color(.04f, .12f, .19f, .6f), false).rectTransform;
                ui.Reticle(marker, markerBounds, Mint);
                ui.Label(marker, "+", markerBounds, 30, Mint, TextAnchor.MiddleCenter);
                emptyParentMarkers[i] = marker;
                float controlsX = x + (StagePetSize - 254) / 2;
                var button = ui.Button(panel, "", new Rect(controlsX, 301, 160, 48), Ink, () => SelectParent(index));
                parentButtons[i] = button;
                parentFurSwatches[i] = ui.Block(button.transform, "Цвет окраса", new Rect(10, 20, 8, 8), Cream, false);
                parentLabels[i] = ui.Label(button.transform, "", new Rect(25, 0, 110, 48), 16, Cream, bold: true);
                parentSexIcons[i] = ui.Picture(button.transform, "Значок пола", new Rect(137, 15, 18, 18));

                var replace = ui.Button(panel, $"archive.open.{i + 1}", new Rect(controlsX + 166, 301, 88, 48),
                    Recess, () => OpenArchive(index));
                replaceButtons[i] = replace;
                parentArchiveLabels[i] = ui.Label(replace.transform, "", new Rect(3, 0, 82, 48), 14, Mint,
                    TextAnchor.MiddleCenter, true);
                RefreshParentSlot(i);
            }
        }

        private static float StagePortraitX(int slot) => slot == 0 ? 116f : 400f;

        private static string ParentId(CreatureArchiveEntry entry) => $"parent.{entry.Id}";

        private void RefreshParentSlot(int slot)
        {
            CreatureArchiveEntry entry = parents[slot];
            bool empty = entry == null;
            emptyParentMarkers[slot].gameObject.SetActive(empty);
            parentFurSwatches[slot].enabled = !empty;
            parentArchiveLabels[slot].text = empty ? "Выбрать" : "Заменить";
            if (empty)
            {
                SetPicture(stagePets[slot], null);
                SetPicture(parentSexIcons[slot], null);
                float x = StagePortraitX(slot) + (StagePetSize - EmptyParentSlotSize.x) / 2;
                Rect emptyBounds = new(new Vector2(x, 118), EmptyParentSlotSize);
                SetPortraitBounds(stagePets[slot], emptyBounds);
                SetPortraitBounds(parentPortraitButtons[slot].image.rectTransform, emptyBounds);
                parentPortraitButtons[slot].name = $"parent.empty.{slot + 1}.portrait";
                parentButtons[slot].name = $"parent.empty.{slot + 1}";
                parentLabels[slot].text = $"Родитель {slot + 1}";
                return;
            }

            CreatureGenotype genes = entry.Analysis.Genotype;
            string id = ParentId(entry);
            Rect bounds = ScalePortraitBounds(new Rect(StagePortraitX(slot), StagePetTop, StagePetSize, StagePetSize),
                genes.Size);
            SetPortraitBounds(stagePets[slot].rectTransform, bounds);
            SetPicture(stagePets[slot], GetAnalysisPortrait(entry));
            parentPortraitButtons[slot].name = id + ".portrait";
            SetPortraitBounds(parentPortraitButtons[slot].image.rectTransform, bounds);
            parentButtons[slot].name = id;
            parentLabels[slot].text = entry.Name;
            parentFurSwatches[slot].color = genes.Palette.Fur;
            SetPicture(parentSexIcons[slot], sexIcons[(int)genes.Sex]);
        }

        private void BuildInspector(RectTransform dashboard)
        {
            var frame = ui.Frame(dashboard, "Генотип", new Rect(776, 104, 396, 365));
            ui.Label(frame, "Генотип", new Rect(20, 13, 190, 29), 21, Cream, bold: true);
            ui.Block(frame, "Линия", new Rect(20, 51, 356, 1), Line, false);
            inspectHint = ui.Label(frame, "Выберите анализ ДНК или вариант потомства",
                new Rect(20, 62, 356, 30), 15, Muted);
            var panel = Place(frame, "Данные генотипа", new Rect(0, 0, 396, 365));
            inspectorDetails = panel;
            inspectRole = ui.Label(panel, "", new Rect(220, 15, 154, 25), 14, Mint, TextAnchor.MiddleRight);

            ui.Well(panel, "Фон портрета", new Rect(20, 64, 118, 109));
            inspectPortrait = ui.Picture(panel, "Портрет", InspectorPetBounds);
            inspectPortrait.uvRect = StarterSpriteTemplate.PortraitUv;
            inspectSexIcon = ui.Picture(panel, "Значок пола", new Rect(154, 65, 24, 24));
            inspectTitle = ui.Label(panel, "", new Rect(184, 62, 192, 30), 21, Cream, bold: true);
            ui.Label(panel, "Размер", new Rect(154, 101, 69, 20), 13, Muted);
            sizeValue = ui.Label(panel, "", new Rect(227, 101, 149, 20), 15, Cream);
            ui.Label(panel, "Шерсть", new Rect(154, 123, 69, 20), 13, Muted);
            furValue = ui.Label(panel, "", new Rect(227, 123, 149, 20), 15, Cream);
            ui.Label(panel, "Радужка", new Rect(154, 145, 69, 20), 13, Muted);
            irisValue = ui.Label(panel, "", new Rect(227, 145, 149, 20), 15, Cream);
            ui.Label(panel, "Вид", new Rect(154, 166, 69, 19), 13, Muted);
            inspectSpeciesIcon = ui.Picture(panel, "Значок вида", new Rect(227, 165, 20, 20));
            inspectSpeciesName = ui.Label(panel, "", new Rect(253, 165, 123, 21), 15, Cream);

            ui.Label(panel, "Выставки", new Rect(20, 183, 356, 17), 12, Mint, bold: true);
            ui.Label(panel, "Бои и захват", new Rect(20, 246, 356, 17), 12, Lilac, bold: true);
            for (int i = 0; i < InspectorTraits.Length; i++)
            {
                string label = InspectorTraits[i].Label;
                int x = 20 + i % 3 * 121;
                int y = 203 + i / 3 * 63;
                var tile = ui.Block(panel, label, new Rect(x, y, 114, 38), Recess);
                statLabels[i] = ui.Label(tile.transform, label, new Rect(3, 3, 108, 14), 12, Cream,
                    TextAnchor.MiddleCenter);
                statValues[i] = ui.Label(tile.transform, "", new Rect(7, 17, 100, 19), 16, Cream,
                    TextAnchor.MiddleCenter, true);
            }

            copyGeneCodeButton = ui.Button(panel, "genocode.copy", new Rect(20, 328, 184, 28), Selected,
                CopySelectedGeneCode);
            ui.Label(copyGeneCodeButton.transform, "Скопировать генокод", new Rect(4, 0, 176, 28),
                14, Cream, TextAnchor.MiddleCenter, true);
            geneCodeFeedback = ui.Label(panel, "", new Rect(215, 328, 161, 28), 13, Mint);
        }

        private void BuildPreviewPanel(RectTransform dashboard)
        {
            var panel = ui.Frame(dashboard, "Моделирование помёта", new Rect(28, 485, 422, 226));
            ui.Label(panel, "Моделирование помёта", new Rect(20, 13, 382, 32), 21, Cream, bold: true);
            ui.Block(panel, "Линия", new Rect(20, 54, 382, 1), Line, false);
            ui.Well(panel, "Фон прибора", new Rect(20, 70, 116, 134));
            ui.Picture(panel, DeviceName, new Rect(30, 89, 96, 96), deviceArt);
            previewStatus = ui.Label(panel, "", new Rect(154, 72, 248, 24), 16, Mint, bold: true);
            ui.Label(panel, "Каждый запуск моделирует четыре варианта потомства.",
                new Rect(154, 101, 248, 43), 15, Muted);

            breedingButton = ui.Button(panel, "breeding.advance", new Rect(154, 161, 248, 43), Mint, GenerateLitter);
            actionLabel = ui.Label(breedingButton.transform, "", new Rect(4, 0, 240, 43), 17, Ink,
                TextAnchor.MiddleCenter, true);
        }

        private void BuildGallery(RectTransform dashboard)
        {
            var panel = ui.Frame(dashboard, "Возможное потомство", new Rect(466, 485, 706, 226));
            ui.Label(panel, "Возможное потомство", new Rect(20, 13, 285, 32), 21, Cream, bold: true);
            childHint = ui.Label(panel, "", new Rect(313, 17, 373, 26), 14, Muted, TextAnchor.MiddleRight);

            for (int i = 0; i < childButtons.Length; i++)
            {
                int index = i;
                var button = ui.Button(panel, ChildIds[i], new Rect(20 + i * 169, 56, 159, 152), Ink,
                    () => SelectChild(index));
                childButtons[i] = button;
                ui.Well(button.transform, "Фон портрета", new Rect(5, 5, 149, 113));
                childPortraits[i] = ui.Picture(button.transform, "Портрет", GalleryPetBounds);
                childPortraits[i].uvRect = StarterSpriteTemplate.PortraitUv;
                childSexIcons[i] = ui.Picture(button.transform, "Значок пола", new Rect(129, 11, 18, 18));
                childLabels[i] = ui.Label(button.transform, ChildLabel(i), new Rect(5, 118, 149, 29), 15, Cream,
                    TextAnchor.MiddleCenter, true);
            }
        }

        private void FitToScreen()
        {
            float scale = Mathf.Min(Screen.width / DesignSize.x, Screen.height / DesignSize.y);
            root.localScale = Vector3.one * Mathf.Max(.01f, scale);
        }

        private void GenerateLitter()
        {
            if (archiveSlot >= 0 || !CanBreedPair)
                return;

            CreatureOffspring[] offspring = CreatureOffspring.Inherit(parents[0].Analysis.Genotype,
                parents[1].Analysis.Genotype, ChildIds.Length);
            var litter = new OffspringPreview[offspring.Length];
            for (int i = 0; i < litter.Length; i++)
            {
                CreatureOffspring child = offspring[i];
                Texture2D art = starterTemplate.CreateTexture(child.Genes.Palette, child.Eye, child.Mouth);
                litter[i] = new OffspringPreview(child.Genes, (child.Eye, child.Mouth), art);
            }

            DestroyPreviewTextures();
            children = litter;
            if (selectedChild >= 0)
                ClearSelection();
            else
                RefreshGallery();
            RefreshPreviewStatus();
        }

        private void RefreshPreviewStatus()
        {
            breedingButton.interactable = CanBreedPair;
            actionLabel.text = children == null ? "Скрестить пару" : "Сгенерировать новый помет";
            previewStatus.text = !HasParentPair ? "Выберите двух родителей"
                : !ParentsShareSpecies ? "Разные виды"
                : !breedingButton.interactable ? "Пара несовместима"
                : children == null ? "Пара совместима" : "Прогноз готов";
            previewStatus.color = breedingButton.interactable ? Mint : Apricot;
        }

        private static string ChildLabel(int index) => $"Вариант {index + 1}";

        private void RefreshGallery()
        {
            bool ready = children != null;
            childHint.text = ready ? "Откройте карточку, чтобы посмотреть генотип"
                : !HasParentPair ? "Выберите двух родителей из архива"
                : !ParentsShareSpecies ? "Для прогноза нужны родители одного вида"
                : CanBreedPair ? "Варианты появятся после скрещивания" : "Для прогноза нужна совместимая пара";
            for (int i = 0; i < childButtons.Length; i++)
            {
                childButtons[i].interactable = ready;
                childButtons[i].image.color = ready && i == selectedChild ? Selected : Ink;
                SetPicture(childPortraits[i], ready ? children[i].Art : null);
                SetPicture(childSexIcons[i], ready ? sexIcons[(int)children[i].Genes.Sex] : null);
                if (ready)
                    SetPortraitBounds(childPortraits[i], ScalePortraitBounds(GalleryPetBounds, children[i].Genes.Size));
                childLabels[i].color = ready ? (i == selectedChild ? Mint : Cream) : Muted;
            }
        }

        private void SelectParent(int index)
        {
            if (parents[index] == null)
            {
                OpenArchive(index);
                return;
            }

            selectedParent = index;
            selectedChild = -1;
            RefreshSelection();
        }

        private void SelectChild(int index)
        {
            if (children == null)
                return;

            selectedParent = -1;
            selectedChild = index;
            RefreshSelection();
        }

        private void ClearSelection()
        {
            selectedParent = -1;
            selectedChild = -1;
            EventSystem.current?.SetSelectedGameObject(null);
            RefreshSelection();
        }

        private void RefreshSelection()
        {
            bool hasSelection = selectedChild >= 0 || selectedParent >= 0;
            inspectorDetails.gameObject.SetActive(hasSelection);
            inspectHint.enabled = !hasSelection;
            copyGeneCodeButton.gameObject.SetActive(CanCopyGeneCode);
            geneCodeFeedback.text = "";
            if (selectedChild >= 0)
            {
                OffspringPreview child = children[selectedChild];
                UpdateInspector(ChildLabel(selectedChild), "Прогноз", child.Genes, child.Art);
            }
            else if (selectedParent >= 0)
            {
                CreatureArchiveEntry parent = parents[selectedParent];
                UpdateInspector(parent.Name, $"Анализ {parent.Analysis.Code}", parent.Analysis.Genotype,
                    GetAnalysisPortrait(parent));
            }
            else
            {
                SetPicture(inspectPortrait, null);
                SetPicture(inspectSexIcon, null);
            }

            for (int i = 0; i < parentButtons.Length; i++)
                parentButtons[i].image.color = i == selectedParent ? Selected : Ink;
            RefreshGallery();
        }

        private void CopySelectedGeneCode()
        {
            if (archiveSlot >= 0 || !CanCopyGeneCode)
                return;

            OffspringPreview child = children[selectedChild];
            GUIUtility.systemCopyBuffer = CreatureGeneCode.Encode(child.Genes, child.Expression.Eye, child.Expression.Mouth);
            geneCodeFeedback.text = "Генокод скопирован";
        }

        private void UpdateInspector(string title, string role, CreatureGenotype genes, Texture2D art)
        {
            inspectRole.text = role;
            inspectTitle.text = title;
            SetPicture(inspectSexIcon, sexIcons[(int)genes.Sex]);
            SetPicture(inspectPortrait, art);
            SetPortraitBounds(inspectPortrait, ScalePortraitBounds(InspectorPetBounds, genes.Size));
            sizeValue.text = genes.SizeLabel;
            furValue.text = StarterPalette.DescribeColor(genes.Palette.Fur);
            irisValue.text = StarterPalette.DescribeColor(genes.Palette.Iris);
            SetPicture(inspectSpeciesIcon, GetSpeciesIcon(genes.SpeciesDefinition));
            inspectSpeciesName.text = genes.Species;
            for (int i = 0; i < InspectorTraits.Length; i++)
            {
                CreatureTrait trait = InspectorTraits[i].Trait;
                bool active = genes.IsTraitActive(trait);
                statLabels[i].color = active ? Cream : Muted;
                ShowGrade(statValues[i], genes.Grades[trait], active);
            }
        }

        private static Rect ScalePortraitBounds(Rect bounds, SizeGene size)
        {
            float scale = size switch
            {
                SizeGene.Small => .84f,
                SizeGene.Large => 1.12f,
                _ => 1f
            };
            Vector2 delta = bounds.size * (scale * PortraitDisplayScale - 1f);
            return new Rect(bounds.x - delta.x * .5f, bounds.y - delta.y * StarterSpriteTemplate.PortraitFloor,
                bounds.width + delta.x, bounds.height + delta.y);
        }

        private static void SetPortraitBounds(RawImage portrait, Rect bounds)
            => SetPortraitBounds(portrait.rectTransform, bounds);

        private static void SetPortraitBounds(RectTransform rect, Rect bounds)
        {
            rect.anchoredPosition = new Vector2(bounds.x, -bounds.y);
            rect.sizeDelta = bounds.size;
        }

        private static void ShowGrade(Text label, GeneGrade grade, bool active)
        {
            if (!active)
            {
                label.text = "—";
                label.color = Muted;
                return;
            }

            label.text = grade.ToString();
            label.color = grade >= GeneGrade.S ? Apricot : grade >= GeneGrade.A ? Mint : Cream;
        }

        private Texture2D GetSpeciesIcon(CreatureSpecies species)
            => species.Id == CreatureSpecies.Fizz.Id ? fizzSpeciesIcon : null;

        private static Texture2D BuildSexIcon(CreatureSex sex)
        {
            var rows = sex switch
            {
                CreatureSex.Female => new[]
                {
                    "...............", ".....#####.....", "....##...##....",
                    "...##.....##...", "...##.....##...", "...##.....##...",
                    "...##.....##...", "...##.....##...", "....##...##....",
                    ".....#####.....", ".......#.......", "....#######....",
                    "....#######....", ".......#.......", "..............."
                },
                CreatureSex.Male => new[]
                {
                    "...............", ".........#####.", ".........#####.",
                    "..........####.", ".........##.##.", "...#######..##.",
                    "..##...##......", ".##.....##.....", ".##.....##.....",
                    ".##.....##.....", ".##.....##.....", ".##.....##.....",
                    "..##...##......", "...#####.......", "..............."
                },
                CreatureSex.Hermaphrodite => new[]
                {
                    "...............", ".........#####.", ".........#####.",
                    "..........####.", "....###..##.##.", "...##.####..##.",
                    "..##...##......", "..##...##......", "..##...##......",
                    "...##.##.......", "....###........", ".....#.........",
                    "...#####.......", "...#####.......", ".....#........."
                },
                CreatureSex.Sexless => new[]
                {
                    "...............", "......###......", "......###......",
                    ".....##.##.....", "....##...##....", "...##.....##...",
                    "..##.......##..", ".##.#######.##.", "..###########..",
                    "...##.....##...", "....##...##....", ".....##.##.....",
                    "......###......", "......###......", "..............."
                },
                _ => throw new System.ArgumentOutOfRangeException(nameof(sex))
            };
            return MakePixelIcon($"Пол · {sex}", rows, "#", new[] { Cream });
        }

        private static Texture2D BuildDeviceIcon()
        {
            return MakePixelIcon(DeviceName, new[]
            {
                "..TTTTTT........TTTTTT..",
                ".T....................T.",
                "T.....MM........LL.....T",
                "T.....MMRRRRRRRRLL.....T",
                "......MMM......LLL......",
                ".......MMMRRRRLLL.......",
                "........MMM..LLL........",
                ".........MMMLLL.........",
                "..........MMLL..........",
                "...........LL...........",
                "..........LLMM..........",
                ".........LLLMMM.........",
                "........LLL..MMM........",
                ".......LLLRRRRMMM.......",
                "......LLL......MMM......",
                "......LLRRRRRRRRMM......",
                "......LL........MM......",
                "......LLRRRRRRRRMM......",
                "......LLL......MMM......",
                ".......LLLRRRRMMM.......",
                "T.......LLL..MMM.......T",
                "T........LLLMMM........T",
                ".T....................T.",
                "..TTTTTT........TTTTTT.."
            }, "TRML", new[] { Trace, Line, Mint, Lilac });
        }
    }
}
