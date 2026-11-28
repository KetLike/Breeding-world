using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    public sealed partial class GameMenu
    {
        private static readonly Vector2 DesignSize = new(1200, 740);
        private static readonly Color Backdrop = new Color32(5, 11, 19, 205);
        private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
        private static readonly HashSet<RoomOverlay> openRoomOverlays = new();
        private readonly List<Button> controls = new();
        private NurseryUI ui;
        private RectTransform canvasRoot, pageRoot;
        private Texture2D titleArtwork, titleShade;
        private Text notice;
        private Button launcher;

        private void BuildCanvas()
        {
            ui = new NurseryUI();
            var canvas = new GameObject("Интерфейс меню", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            canvasRoot = (RectTransform)canvas.transform;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = DesignSize;

            titleArtwork = Resources.Load<Texture2D>("BreedingWorld/Greenhouse");
            titleShade = new Texture2D(64, 1, TextureFormat.RGBA32, false)
            {
                name = "Затемнение стартового экрана",
                wrapMode = TextureWrapMode.Clamp
            };
            for (int x = 0; x < titleShade.width; x++)
            {
                float position = (float)x / (titleShade.width - 1);
                Color shade = Ink;
                shade.a = Mathf.SmoothStep(.98f, .06f, Mathf.InverseLerp(.24f, .87f, position));
                titleShade.SetPixel(x, 0, shade);
            }
            titleShade.Apply();
        }

        private void ReleaseCanvas()
        {
            ReleaseStarterSelection();
            ui.Release();
            Destroy(titleShade);
        }

        private void Show(Page next)
        {
            EventSystem.current?.SetSelectedGameObject(null);
            if (pageRoot != null)
            {
                pageRoot.gameObject.SetActive(false);
                Destroy(pageRoot.gameObject);
            }
            if (page == Page.StarterPairs)
                ReleaseStarterSelection();
            controls.Clear();
            notice = null;
            launcher = null;
            page = next;
            pageRoot = Place(canvasRoot, next.ToString(), default);
            Stretch(pageRoot);

            if (next == Page.Gameplay)
            {
                BuildLauncher();
                return;
            }

            if (currentSlot < 0)
                BuildTitleBackground();
            if (next != Page.Title)
                Fill("Затемнение меню", Backdrop);

            var center = Place(pageRoot, "Содержимое меню", new Rect(Vector2.zero, DesignSize));
            center.anchorMin = center.anchorMax = new Vector2(.5f, .5f);
            center.pivot = new Vector2(.5f, .5f);
            center.anchoredPosition = Vector2.zero;
            Button initial = next switch
            {
                Page.Title => BuildTitle(center),
                Page.Pause => BuildPause(center),
                Page.NewSlots => BuildSlots(center, newGame: true),
                Page.LoadSlots => BuildSlots(center, newGame: false),
                Page.ConfirmNew => BuildNewConfirmation(center),
                Page.StarterPairs => BuildStarterSelection(center),
                Page.ConfirmReturn => BuildReturnConfirmation(center),
                _ => null
            };
            SetNavigation(initial);
        }

        private void BuildTitleBackground()
        {
            Fill("Фон стартового экрана", Ink);
            if (titleArtwork == null)
                return;

            var art = ui.Picture(pageRoot, "Оранжерея", default, titleArtwork);
            Stretch(art.rectTransform);
            art.color = new Color32(160, 204, 216, 255);
            var aspect = art.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            aspect.aspectRatio = (float)titleArtwork.width / titleArtwork.height;
            Stretch(ui.Picture(pageRoot, "Градиент", default, titleShade).rectTransform);
        }

        private void BuildLauncher()
        {
            launcher = AddButton(pageRoot, "Меню", new Rect(0, 0, 110, 40), OpenPause, Recess, 17);
            RectTransform rect = launcher.image.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-24, -22);
            launcher.navigation = new Navigation { mode = Navigation.Mode.None };
            RefreshLauncher();
        }

        internal static void SetRoomOverlayOpen(RoomOverlay overlay, bool open)
        {
            if (open)
                openRoomOverlays.Add(overlay);
            else
                openRoomOverlays.Remove(overlay);

            if (instance != null)
                instance.RefreshLauncher();
        }

        private void RefreshLauncher()
        {
            if (launcher != null)
                launcher.gameObject.SetActive(openRoomOverlays.Count == 0);
        }

        private Button BuildTitle(Transform root)
        {
            var title = Place(root, "Стартовый экран", new Rect(112, 101, 500, 580));
            ui.Block(title, "Акцент", new Rect(2, 0, 54, 4), Mint, false);
            ui.Label(title, "Breeding", new Rect(0, 20, 490, 79), 77, Cream, bold: true)
                .verticalOverflow = VerticalWrapMode.Overflow;
            ui.Label(title, "World", new Rect(0, 93, 490, 82), 77, Mint, bold: true)
                .verticalOverflow = VerticalWrapMode.Overflow;
            bool canContinue = saves.ReadLatest(out _) >= 0;
            Button resume = AddButton(title, "Продолжить", new Rect(2, 218, 314, 54), ContinueLatest, Selected);
            resume.interactable = canContinue;
            Button start = AddButton(title, "Новая игра", new Rect(2, 283, 314, 54),
                () => Show(Page.NewSlots), canContinue ? Recess : Selected);
            AddButton(title, "Загрузить игру", new Rect(2, 348, 314, 54), () => Show(Page.LoadSlots), Recess);
            AddButton(title, "Настройки", new Rect(2, 413, 314, 54), () => { }, Recess);
            AddButton(title, "Выход из игры", new Rect(2, 478, 314, 54), Quit, Recess);
            notice = ui.Label(title, "", new Rect(2, 540, 490, 38), 17, Mint);
            return canContinue ? resume : start;
        }

        private Button BuildPause(Transform root)
        {
            RectTransform panel = CenteredPanel(root, "Меню игры", 438, 464);
            ui.Label(panel, $"Слот {currentSlot + 1}", new Rect(24, 63, 300, 28), 16, Muted);
            AddButton(panel, "Сохранить игру", new Rect(24, 105, 390, 48), SaveManually, Selected);
            AddButton(panel, "Загрузить игру", new Rect(24, 161, 390, 48), () => Show(Page.LoadSlots), Recess);
            AddButton(panel, "Настройки", new Rect(24, 217, 390, 48), () => { }, Recess);
            AddButton(panel, "В главное меню", new Rect(24, 273, 390, 48), () => Show(Page.ConfirmReturn), Recess);
            AddButton(panel, "Выход из игры", new Rect(24, 329, 390, 48), Quit, Recess);
            AddNotice(panel, 438, 398);
            return AddButton(panel, "Продолжить", new Rect(292, 25, 122, 37), Back, Recess, 15);
        }

        private Button BuildSlots(Transform root, bool newGame)
        {
            RectTransform panel = CenteredPanel(root, newGame ? "Новая игра" : "Загрузить игру", 508, 474);
            ui.Label(panel, "Выберите слот сохранения", new Rect(24, 66, 460, 30), 18, Muted);
            Button firstAvailable = null;
            for (int slot = 0; slot < GameSaveStore.SlotCount; slot++)
            {
                int chosen = slot;
                GameSaveStore.SlotStatus slotStatus = saves.Read(slot, out GameSaveStore.Save saved);
                bool occupied = slotStatus == GameSaveStore.SlotStatus.Saved;
                string details = slotStatus switch
                {
                    GameSaveStore.SlotStatus.Saved => $"{GameSaveStore.RoomName(saved.scene)}  ·  " +
                        new DateTime(saved.savedAtUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy HH:mm", Russian),
                    GameSaveStore.SlotStatus.Unavailable => "Сохранение недоступно",
                    _ => "Пусто"
                };
                Button row = ui.Button(panel, $"Слот {slot + 1}", new Rect(24, 112 + slot * 78, 460, 68),
                    occupied ? Selected : Recess,
                    newGame ? () => SelectNewSlot(chosen, slotStatus) : () => LoadSlot(chosen));
                row.interactable = newGame || occupied;
                controls.Add(row);
                ui.Label(row.transform, $"Слот {slot + 1}", new Rect(16, 9, 428, 27), 21, Cream, bold: true);
                ui.Label(row.transform, details, new Rect(17, 36, 426, 25), 16, Muted);
                if (row.interactable && firstAvailable == null)
                    firstAvailable = row;
            }
            AddNotice(panel, 508, 344);
            Button back = AddButton(panel, "Назад", new Rect(24, 399, 460, 48), Back, Recess, 18);
            return firstAvailable ?? back;
        }

        private Button BuildNewConfirmation(Transform root)
        {
            bool overwrites = selectedSlotStatus != GameSaveStore.SlotStatus.Empty;
            string message = overwrites
                ? $"Новая игра в слоте {selectedSlot + 1} заменит существующее сохранение."
                : $"Начать новую игру в слоте {selectedSlot + 1}?";
            return BuildConfirmation(root, "Новая игра", message, "Далее", OpenStarterSelection);
        }

        private Button BuildReturnConfirmation(Transform root) => BuildConfirmation(root, "В главное меню",
            $"Вы вернётесь на стартовый экран. Прогресс автоматически сохранится в слоте {currentSlot + 1}.",
            "В главное меню", ReturnToTitle);

        private Button BuildConfirmation(Transform root, string title, string message, string confirm, UnityAction action)
        {
            RectTransform panel = CenteredPanel(root, title, 508, 268);
            ui.Label(panel, message, new Rect(24, 74, 460, 66), 19, Cream, TextAnchor.UpperLeft);
            Button cancel = AddButton(panel, "Отмена", new Rect(24, 196, 224, 48), Back, Recess, 18);
            AddButton(panel, confirm, new Rect(260, 196, 224, 48), action, Selected, 18);
            AddNotice(panel, 508, 142);
            return cancel;
        }

        private RectTransform CenteredPanel(Transform root, string title, float width, float height)
        {
            RectTransform panel = ui.Frame(root, title, new Rect((DesignSize.x - width) / 2,
                (DesignSize.y - height) / 2, width, height));
            ui.Label(panel, title, new Rect(24, 21, width - 48, 43), 32, Cream, bold: true);
            return panel;
        }

        private void Fill(string name, Color color)
        {
            Image image = ui.Block(pageRoot, name, default, color, false);
            image.raycastTarget = true;
            Stretch(image.rectTransform);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private Button AddButton(Transform parent, string label, Rect bounds, UnityAction action, Color color, int size = 21)
        {
            Button button = ui.Button(parent, label, bounds, color, action);
            ui.Label(button.transform, label, new Rect(0, 0, bounds.width, bounds.height), size, Cream,
                TextAnchor.MiddleCenter, bold: true);
            controls.Add(button);
            return button;
        }

        private void AddNotice(Transform parent, float width, float y)
        {
            notice = ui.Label(parent, "", new Rect(24, y, width - 48, 38), 17, Mint);
        }

        private void SetNotice(string message, bool error)
        {
            notice.color = error ? Apricot : Mint;
            notice.text = message;
        }

        private void LockPage() => pageRoot.gameObject.AddComponent<CanvasGroup>().interactable = false;

        private void SetNavigation(Button initial)
        {
            var available = controls.FindAll(button => button.interactable);
            for (int i = 0; i < available.Count; i++)
            {
                Button previous = available[(i + available.Count - 1) % available.Count];
                Button next = available[(i + 1) % available.Count];
                available[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = previous,
                    selectOnLeft = previous,
                    selectOnDown = next,
                    selectOnRight = next
                };
            }
            if (initial != null)
                EventSystem.current?.SetSelectedGameObject(initial.gameObject);
        }
    }
}
