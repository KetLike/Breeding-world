using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    internal static class EggUi
    {
        internal static readonly Rect ViewBounds = new(0, 0, 1536, 1024);
        internal static readonly Color Paper = Hex(0xfff0d6);
        internal static readonly Color Wood = Hex(0x4f3a28);
        internal static readonly Color Sage = Hex(0x294d43);
        internal static readonly Color Linen = Hex(0xebdabc);

        internal static RectTransform CanvasView(Canvas room, string name, int order)
        {
            var canvas = new GameObject(name, typeof(RectTransform), typeof(Canvas),
                typeof(GraphicRaycaster)).GetComponent<Canvas>();
            var root = (RectTransform)canvas.transform;
            root.SetParent(room.transform, false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            canvas.overrideSorting = true;
            canvas.sortingOrder = order;
            var view = Place(root, name, ViewBounds);
            view.anchorMin = view.anchorMax = view.pivot = new Vector2(.5f, .5f);
            view.anchoredPosition = Vector2.zero;
            return view;
        }

        internal static RectTransform Panel(NurseryUI ui, Transform view, string name, Rect bounds)
        {
            ui.Block(view, "Затемнение", ViewBounds, new Color(.12f, .10f, .07f, .68f), false).raycastTarget = true;
            var frame = ui.Block(view, "Рамка", bounds, Wood).rectTransform;
            return ui.Block(frame, name, new Rect(4, 4, bounds.width - 8, bounds.height - 8), Paper).rectTransform;
        }

        internal static Button Action(NurseryUI ui, Transform parent, string name, Rect bounds, string label,
            UnityAction click, int size = 21)
        {
            var button = ui.Button(parent, name, bounds, Sage, click);
            ui.Label(button.transform, label, new Rect(4, 0, bounds.width - 8, bounds.height),
                size, Paper, TextAnchor.MiddleCenter, true);
            return button;
        }

        internal static SmoothScrollRect BuildScroll(NurseryUI ui, Transform parent, string name, string barName,
            Rect bounds, float sensitivity)
        {
            var viewport = ui.Block(parent, name, bounds, Linen, false);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<SmoothScrollRect>();
            scroll.viewport = viewport.rectTransform;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = sensitivity;
            scroll.content = Place(viewport.transform, "Содержимое", new Rect(0, 0, bounds.width, bounds.height));

            var track = ui.Block(parent, barName, new Rect(bounds.xMax + 8, bounds.y, 16, bounds.height), Linen);
            track.raycastTarget = true;
            var slide = Place(track.transform, "Область ползунка", new Rect(2, 2, 12, bounds.height - 4));
            var handle = ui.Block(slide, "Ползунок", new Rect(), Sage);
            handle.rectTransform.sizeDelta = Vector2.zero;
            handle.raycastTarget = true;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            var pointerDown = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            pointerDown.callback.AddListener(_ => scroll.StopWheel());
            track.gameObject.AddComponent<EventTrigger>().triggers.Add(pointerDown);
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return scroll;
        }

        internal static RawImage Portrait(NurseryUI ui, Transform parent, Rect bounds)
        {
            var portrait = ui.Picture(parent, "Физз", bounds);
            portrait.uvRect = StarterSpriteTemplate.PortraitUv;
            return portrait;
        }

        internal static GameObject BuildEggSpeciesBadge(NurseryUI ui, Transform parent, Rect bounds, Texture icon)
        {
            var badge = ui.Block(parent, "Вид", bounds, Linen);
            ui.Picture(badge.transform, "Значок вида", new Rect(2, 2, bounds.width - 4, bounds.height - 4), icon);
            return badge.gameObject;
        }

        internal static Action<FizzEgg> BuildEggParents(NurseryUI ui, Transform parent, Rect bounds,
            int fontSize, Color textColor, Color portraitBackground, Func<CreatureArchiveEntry, Texture2D> getPortrait)
        {
            const float gap = 26;
            float width = (bounds.width - gap) / 2;
            var first = BuildParent("Первый родитель", bounds.x);
            var second = BuildParent("Второй родитель", bounds.x + width + gap);
            ui.Label(parent, "×", new Rect(bounds.x + width, bounds.y, gap, bounds.height), fontSize, textColor,
                TextAnchor.MiddleCenter);
            return egg =>
            {
                first.Name.text = egg.FirstParent.Name;
                second.Name.text = egg.SecondParent.Name;
                SetPicture(first.Portrait, getPortrait(egg.FirstParent));
                SetPicture(second.Portrait, getPortrait(egg.SecondParent));
            };

            (RawImage Portrait, Text Name) BuildParent(string title, float x)
            {
                float size = bounds.height;
                var frame = ui.Block(parent, title, new Rect(x, bounds.y, size, size), portraitBackground);
                var portrait = Portrait(ui, frame.transform, new Rect(2, 2, size - 4, size - 4));
                var name = ui.Label(parent, "", new Rect(x + size + 8, bounds.y, width - size - 8, size),
                    fontSize, textColor, bold: true);
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 12;
                name.resizeTextMaxSize = fontSize;
                return (portrait, name);
            }
        }

        internal static void ShowTraitGrade(Text target, CreatureGenotype genes, CreatureTrait trait)
        {
            GeneGrade grade = genes.Grades[trait];
            target.text = genes.IsTraitActive(trait) ? grade.ToString() : "—";
            target.color = grade >= GeneGrade.S ? Hex(0x975121) : grade >= GeneGrade.A ? Sage : Wood;
        }

        internal static Texture2D Icon() => MakePixelIcon("Яйцо Физза", new[]
        {
            "....ooo....",
            "...oHHHo...",
            "..oHCCCHo..",
            "..oHCsCHo..",
            ".oHCCCCCHo.",
            ".oHCCCscHo.",
            "oHCCsCCcCHo",
            "oHCCCCCCCCo",
            "oCCCCsCCcco",
            "oCccCCCCcco",
            ".occccccco.",
            "..ooooooo.."
        }, "oHCcs", new[] { Hex(0x856550), Hex(0xfff7e4), Hex(0xffe1b1), Hex(0xe1ad7d), Hex(0xbc88a1) });

        internal static string Timer(double remaining)
        {
            int seconds = (int)Math.Ceiling(remaining);
            return $"{seconds / 60:00}:{seconds % 60:00}";
        }
    }
}
