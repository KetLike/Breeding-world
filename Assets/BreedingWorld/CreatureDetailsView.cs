using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BreedingWorld.EggUi;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    internal sealed class CreatureDetailsView
    {
        private const int PreviewGenerations = 3;
        private const int PortraitSize = 60;
        private const int GenerationSpacing = 89;
        private const int BranchGap = 24;
        private const int FullTreeTop = 52;
        private const int TreeWidth = 638;
        private const int FullViewportWidth = 1372;
        private const int FullViewportHeight = 475;
        private static readonly Color TreeLine = Hex(0xa08e73);
        private static readonly Color SelectedPortrait = Hex(0xcdddb5);
        private readonly NurseryUI ui;
        private readonly StarterSpriteTemplate template;
        private readonly string idPrefix;
        private readonly Func<CreatureArchiveEntry, Texture2D> getPortrait;
        private readonly IReadOnlyDictionary<CreatureArchiveEntry, Texture2D> existingPortraits;
        private readonly Dictionary<CreatureArchiveEntry, Texture2D> pedigreeThumbnails = new();
        private readonly CanvasGroup ownerControls;

        private sealed class PedigreePortrait
        {
            internal readonly CreatureArchiveEntry Creature;
            internal PedigreePortrait FirstParent, SecondParent;
            internal PedigreePortrait ExpandedBranch;
            internal Button Button;
            internal Vector2 Position;
            internal float BranchWidth;

            internal PedigreePortrait(CreatureArchiveEntry creature) => Creature = creature;
        }

        private RectTransform pedigreeDetails, pedigreeSummary, fullPedigree, ancestorDetails;
        private RectTransform previewTree, tooltipLayer, pedigreeTooltip;
        private CreatureInspectionCard summaryCard, ancestorCard;
        private ScrollRect pedigreeScroll;
        private Button showFullPedigree;
        private Text pedigreeAccess, previewCaption, fullCaption, fullSubject, sharedAncestorHint,
            tooltipTitle, tooltipGrades;
        private CreatureArchiveEntry subject, tooltipCreature;
        private bool returnToFullPedigree;

        internal bool IsOpen => pedigreeDetails.gameObject.activeSelf;

        internal CreatureDetailsView(NurseryUI ui, StarterSpriteTemplate template, RectTransform owner, string idPrefix,
            Func<CreatureArchiveEntry, Texture2D> getPortrait, IReadOnlyDictionary<CreatureArchiveEntry, Texture2D> existingPortraits)
        {
            this.ui = ui;
            this.template = template;
            this.idPrefix = idPrefix;
            this.getPortrait = getPortrait;
            this.existingPortraits = existingPortraits;
            ownerControls = owner.gameObject.AddComponent<CanvasGroup>();
            Build(owner.GetComponentInParent<Canvas>(includeInactive: true).transform);
        }

        internal Button AddInfoButton(RectTransform portraitFrame, string id,
            Func<CreatureArchiveEntry> getCreature, UnityAction dismissTooltip)
        {
            var button = EggUi.Action(ui, portraitFrame, id, new Rect(0, 0, 46, 46), "i", () =>
            {
                CreatureArchiveEntry creature = getCreature();
                if (creature == null)
                    return;

                dismissTooltip();
                Open(creature);
            }, 29);
            var rect = button.image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-6, -6);
            button.gameObject.AddComponent<ArchiveCardHover>()
                .Configure(pointer => ShowPedigreeTooltip(pointer, null), HidePedigreeTooltip);
            return button;
        }

        private void Build(Transform parent)
        {
            pedigreeDetails = Place(parent, "Подробная информация о Физзе", ViewBounds);
            Stretch(pedigreeDetails);
            var backdrop = ui.Block(pedigreeDetails, "Затемнение", ViewBounds,
                new Color(.12f, .10f, .07f, .68f), false);
            Stretch(backdrop.rectTransform);
            backdrop.raycastTarget = true;

            var layout = Place(pedigreeDetails, "Макет подробной информации", ViewBounds);
            layout.anchorMin = layout.anchorMax = layout.pivot = new Vector2(.5f, .5f);
            layout.anchoredPosition = Vector2.zero;
            pedigreeSummary = BuildPedigreePanel(layout, "Подробная информация", new Rect(42, 219, 1452, 586));
            ui.Label(pedigreeSummary, "Подробная информация", new Rect(26, 13, 1060, 56), 34, Wood, bold: true);
            AddAction(pedigreeSummary, "info.close", new Rect(1258, 19, 160, 46), "Готово", Close);
            ui.Block(pedigreeSummary, "Разделитель", new Rect(26, 75, 1392, 2), Linen, false);
            var card = ui.Block(pedigreeSummary, "Генотип", new Rect(26, 94, CreatureInspectionCard.Width,
                CreatureInspectionCard.Height), Linen);
            summaryCard = new CreatureInspectionCard(ui, card.transform, Vector2.zero, getPortrait);

            var treePanel = ui.Block(pedigreeSummary, "Генеалогическое древо",
                new Rect(780, 94, TreeWidth, 458), Linen).rectTransform;
            ui.Label(treePanel, "Генеалогическое древо", new Rect(19, 6, 600, 42), 26, Wood, bold: true);
            previewTree = Place(treePanel, "Три поколения предков", new Rect(0, 53, TreeWidth, 346));
            previewCaption = ui.Label(treePanel, "", new Rect(19, 126, 600, 48), 21, Sage, TextAnchor.MiddleCenter);
            showFullPedigree = AddAction(treePanel, "pedigree.full", new Rect(19, 399, 235, 43),
                "Полная родословная", OpenFullPedigree);
            pedigreeAccess = ui.Label(treePanel, "Доступна после анализа ДНК",
                new Rect(270, 399, 349, 43), 18, Sage);

            fullPedigree = BuildPedigreePanel(layout, "Полная родословная", new Rect(42, 195, 1452, 634));
            ui.Label(fullPedigree, "Полная родословная", new Rect(26, 11, 1150, 47), 34, Wood, bold: true);
            fullSubject = ui.Label(fullPedigree, "", new Rect(27, 56, 604, 30), 21, Sage);
            sharedAncestorHint = ui.Label(fullPedigree, "↗  Перейти к ветви общего предка",
                new Rect(654, 56, 572, 30), 18, Sage, TextAnchor.MiddleRight);
            AddAction(fullPedigree, "pedigree.back", new Rect(1258, 19, 160, 46), "Назад", Back);
            BuildPedigreeScroll(fullPedigree);
            fullCaption = ui.Label(fullPedigree, "Сведения о предках отсутствуют.",
                new Rect(26, 232, FullViewportWidth, 48), 24, Sage, TextAnchor.MiddleCenter);

            ancestorDetails = BuildPedigreePanel(layout, "Карточка из родословной", new Rect(350, 230, 836, 564));
            ui.Label(ancestorDetails, "Карточка существа", new Rect(30, 12, 580, 55), 33, Wood, bold: true);
            AddAction(ancestorDetails, "pedigree.card.back", new Rect(638, 18, 160, 46), "Назад", Back);
            var ancestorFrame = ui.Block(ancestorDetails, "Генотип", new Rect(50, 94, CreatureInspectionCard.Width,
                CreatureInspectionCard.Height), Linen);
            ancestorCard = new CreatureInspectionCard(ui, ancestorFrame.transform, Vector2.zero, getPortrait);

            tooltipLayer = Place(parent, "Подсказки родословной", ViewBounds);
            Stretch(tooltipLayer);
            pedigreeTooltip = ui.Block(tooltipLayer, "Сведения о существе", new Rect(0, 0, 355, 123), Sage)
                .rectTransform;
            tooltipTitle = ui.Label(pedigreeTooltip, "", new Rect(14, 4, 327, 34), 22, Paper, bold: true);
            tooltipGrades = ui.Label(pedigreeTooltip, "", new Rect(14, 40, 327, 73), 18, Paper);
            HidePedigreeTooltip();
            pedigreeDetails.gameObject.SetActive(false);
        }

        private Button AddAction(Transform parent, string id, Rect bounds, string label, UnityAction click) =>
            EggUi.Action(ui, parent, $"{idPrefix}.{id}", bounds, label, click, 22);

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private RectTransform BuildPedigreePanel(Transform parent, string title, Rect bounds)
        {
            var panel = Place(parent, title, new Rect(bounds.x + 4, bounds.y + 4, bounds.width - 8, bounds.height - 8));
            ui.Block(panel, "Рамка", new Rect(-4, -4, bounds.width, bounds.height), Wood);
            ui.Block(panel, "Фон", new Rect(Vector2.zero, panel.sizeDelta), Paper);
            return panel;
        }

        private void BuildPedigreeScroll(Transform parent)
        {
            var viewport = ui.Block(parent, "Поле родословной",
                new Rect(26, 99, FullViewportWidth, FullViewportHeight), Linen, false);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            pedigreeScroll = viewport.gameObject.AddComponent<ScrollRect>();
            pedigreeScroll.viewport = viewport.rectTransform;
            pedigreeScroll.content = Place(viewport.transform, "Предки", new Rect(0, 0, FullViewportWidth,
                FullViewportHeight));
            pedigreeScroll.movementType = ScrollRect.MovementType.Clamped;
            pedigreeScroll.scrollSensitivity = 55;
            pedigreeScroll.horizontalScrollbar = BuildPedigreeScrollbar(parent, $"{idPrefix}.pedigree.scroll.x",
                new Rect(26, 582, FullViewportWidth, 16), Scrollbar.Direction.LeftToRight);
            pedigreeScroll.verticalScrollbar = BuildPedigreeScrollbar(parent, $"{idPrefix}.pedigree.scroll.y",
                new Rect(1405, 99, 16, FullViewportHeight), Scrollbar.Direction.BottomToTop);
            pedigreeScroll.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            pedigreeScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        private Scrollbar BuildPedigreeScrollbar(Transform parent, string id, Rect bounds, Scrollbar.Direction direction)
        {
            var track = ui.Block(parent, id, bounds, Linen);
            track.raycastTarget = true;
            var slide = Place(track.transform, "Область ползунка", new Rect(2, 2, bounds.width - 4, bounds.height - 4));
            var handle = ui.Block(slide, "Ползунок", new Rect(), Sage);
            handle.raycastTarget = true;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.direction = direction;
            bar.targetGraphic = handle;
            bar.handleRect = handle.rectTransform;
            return bar;
        }

        private void Open(CreatureArchiveEntry creature)
        {
            HidePedigreeTooltip();
            EventSystem.current?.SetSelectedGameObject(null);
            ownerControls.interactable = ownerControls.blocksRaycasts = false;
            subject = creature;
            summaryCard.Show(subject);
            showFullPedigree.interactable = subject.Analysis != null;
            pedigreeAccess.enabled = !showFullPedigree.interactable;
            previewCaption.text = subject.FirstParent == null && subject.SecondParent == null
                ? "Сведения о предках отсутствуют." : "";
            RebuildPreview();
            fullPedigree.gameObject.SetActive(false);
            ancestorDetails.gameObject.SetActive(false);
            pedigreeSummary.gameObject.SetActive(true);
            pedigreeDetails.gameObject.SetActive(true);
        }

        private void OpenFullPedigree()
        {
            if (subject?.Analysis == null)
                return;

            HidePedigreeTooltip();
            EventSystem.current?.SetSelectedGameObject(null);
            fullSubject.text = subject.Name;
            fullCaption.enabled = subject.FirstParent == null && subject.SecondParent == null;
            pedigreeSummary.gameObject.SetActive(false);
            fullPedigree.gameObject.SetActive(true);
            FocusPedigreePortrait(RebuildFullTree());
        }

        private void OpenAncestorCard(CreatureArchiveEntry entry)
        {
            HidePedigreeTooltip();
            EventSystem.current?.SetSelectedGameObject(null);
            returnToFullPedigree = fullPedigree.gameObject.activeSelf;
            pedigreeSummary.gameObject.SetActive(false);
            fullPedigree.gameObject.SetActive(false);
            ancestorCard.Show(entry);
            ancestorDetails.gameObject.SetActive(true);
        }

        internal void Back()
        {
            HidePedigreeTooltip();
            EventSystem.current?.SetSelectedGameObject(null);
            if (ancestorDetails.gameObject.activeSelf)
            {
                ancestorDetails.gameObject.SetActive(false);
                fullPedigree.gameObject.SetActive(returnToFullPedigree);
                pedigreeSummary.gameObject.SetActive(!returnToFullPedigree);
            }
            else if (fullPedigree.gameObject.activeSelf)
            {
                fullPedigree.gameObject.SetActive(false);
                pedigreeSummary.gameObject.SetActive(true);
            }
            else
            {
                Close();
            }
        }

        internal void Close()
        {
            if (!IsOpen)
                return;

            HidePedigreeTooltip();
            EventSystem.current?.SetSelectedGameObject(null);
            pedigreeDetails.gameObject.SetActive(false);
            subject = null;
            ownerControls.interactable = ownerControls.blocksRaycasts = true;
        }

        internal void Release()
        {
            foreach (Texture2D portrait in pedigreeThumbnails.Values)
                UnityEngine.Object.Destroy(portrait);
            if (pedigreeDetails != null)
                UnityEngine.Object.Destroy(pedigreeDetails.gameObject);
            if (tooltipLayer != null)
                UnityEngine.Object.Destroy(tooltipLayer.gameObject);
        }

        private void RebuildPreview()
        {
            var portraits = new List<PedigreePortrait>();
            AddPortrait(subject, 0, 0, TreeWidth);
            RenderTree(previewTree, portraits);

            PedigreePortrait AddPortrait(CreatureArchiveEntry entry, int generation, float left, float width)
            {
                if (entry == null)
                    return null;

                var portrait = new PedigreePortrait(entry)
                {
                    Position = new Vector2(left + width / 2, 30 + generation * GenerationSpacing)
                };
                portraits.Add(portrait);
                if (generation < PreviewGenerations)
                {
                    float half = width / 2;
                    portrait.FirstParent = AddPortrait(entry.FirstParent, generation + 1, left, half);
                    portrait.SecondParent = AddPortrait(entry.SecondParent, generation + 1, left + half, half);
                }
                return portrait;
            }
        }

        private Vector2 RebuildFullTree()
        {
            var root = new PedigreePortrait(subject);
            var portraits = new List<PedigreePortrait> { root };
            var expanded = new Dictionary<CreatureArchiveEntry, PedigreePortrait> { { subject, root } };
            // Expand each ancestor at its closest occurrence. Other branches end at a linked portrait.
            for (int i = 0; i < portraits.Count; i++)
            {
                PedigreePortrait portrait = portraits[i];
                if (portrait.ExpandedBranch != null)
                    continue;
                portrait.FirstParent = AddParent(portrait.Creature.FirstParent);
                portrait.SecondParent = AddParent(portrait.Creature.SecondParent);
            }

            // Reserve a separate horizontal interval for each branch, starting at its leaves.
            for (int i = portraits.Count - 1; i >= 0; i--)
            {
                PedigreePortrait portrait = portraits[i];
                float firstWidth = portrait.FirstParent?.BranchWidth ?? 0;
                float secondWidth = portrait.SecondParent?.BranchWidth ?? 0;
                float gap = firstWidth > 0 && secondWidth > 0 ? BranchGap : 0;
                portrait.BranchWidth = Mathf.Max(PortraitSize, firstWidth + gap + secondWidth);
            }

            float width = Mathf.Max(FullViewportWidth, root.BranchWidth + 64);
            root.Position = new Vector2(width / 2, FullTreeTop);
            foreach (PedigreePortrait portrait in portraits)
            {
                float y = portrait.Position.y + GenerationSpacing;
                if (portrait.FirstParent != null)
                    portrait.FirstParent.Position = new Vector2(
                        portrait.Position.x - (portrait.BranchWidth - portrait.FirstParent.BranchWidth) / 2, y);
                if (portrait.SecondParent != null)
                    portrait.SecondParent.Position = new Vector2(
                        portrait.Position.x + (portrait.BranchWidth - portrait.SecondParent.BranchWidth) / 2, y);
            }
            float height = Mathf.Max(FullViewportHeight, portraits[^1].Position.y + PortraitSize / 2 + 22);
            pedigreeScroll.content.sizeDelta = new Vector2(width, height);
            sharedAncestorHint.enabled = expanded.Count < portraits.Count;
            RenderTree(pedigreeScroll.content, portraits);
            return root.Position;

            PedigreePortrait AddParent(CreatureArchiveEntry entry)
            {
                if (entry == null)
                    return null;

                var portrait = new PedigreePortrait(entry);
                if (expanded.TryGetValue(entry, out PedigreePortrait branch))
                    portrait.ExpandedBranch = branch;
                else
                    expanded.Add(entry, portrait);
                portraits.Add(portrait);
                return portrait;
            }
        }

        private void FocusPedigreePortrait(Vector2 position)
        {
            Canvas.ForceUpdateCanvases();
            pedigreeScroll.StopMovement();
            Vector2 viewport = pedigreeScroll.viewport.rect.size;
            Vector2 overflow = pedigreeScroll.content.rect.size - viewport;
            float x = overflow.x > 0 ? Mathf.Clamp01((position.x - viewport.x / 2) / overflow.x) : .5f;
            float y = overflow.y > 0 ? 1 - Mathf.Clamp01((position.y - viewport.y / 2) / overflow.y) : 1;
            pedigreeScroll.normalizedPosition = new Vector2(x, y);
        }

        private void RenderTree(RectTransform content, List<PedigreePortrait> portraits)
        {
            foreach (Transform old in content)
            {
                old.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(old.gameObject);
            }
            foreach (PedigreePortrait portrait in portraits)
                DrawFamilyLines(content, portrait);

            foreach (PedigreePortrait portrait in portraits)
            {
                CreatureArchiveEntry entry = portrait.Creature;
                var bounds = new Rect(portrait.Position.x - PortraitSize / 2, portrait.Position.y - PortraitSize / 2,
                    PortraitSize, PortraitSize);
                var button = ui.Button(content, $"{idPrefix}.pedigree.portrait.{entry.Id}", bounds,
                    entry == subject ? SelectedPortrait : Paper, () => OpenAncestorCard(entry));
                portrait.Button = button;
                SetPicture(Portrait(ui, button.transform, new Rect(3, 3, PortraitSize - 6, PortraitSize - 6)),
                    GetPedigreePortrait(entry));
                button.gameObject.AddComponent<ArchiveCardHover>()
                    .Configure(pointer => ShowPedigreeTooltip(pointer, entry), HidePedigreeTooltip);

                if (portrait.ExpandedBranch is PedigreePortrait branch)
                {
                    var jump = ui.Button(content, $"{idPrefix}.pedigree.branch.{entry.Id}",
                        new Rect(bounds.xMax - 18, bounds.y - 4, 22, 22), Sage, () =>
                        {
                            HidePedigreeTooltip();
                            FocusPedigreePortrait(branch.Position);
                            EventSystem.current?.SetSelectedGameObject(branch.Button.gameObject);
                        });
                    ui.Label(jump.transform, "↗", new Rect(0, 0, 22, 22), 16, Paper, TextAnchor.MiddleCenter, true);
                    jump.gameObject.AddComponent<ArchiveCardHover>()
                        .Configure(pointer => ShowPedigreeTooltip(pointer, null, "Перейти к ветви предка"),
                            HidePedigreeTooltip);
                }
            }
        }

        private void DrawFamilyLines(RectTransform content, PedigreePortrait child)
        {
            PedigreePortrait first = child.FirstParent ?? child.SecondParent;
            if (first == null)
                return;

            PedigreePortrait last = child.SecondParent ?? first;
            float childBottom = child.Position.y + PortraitSize / 2;
            float parentTop = first.Position.y - PortraitSize / 2;
            float middle = (childBottom + parentTop) / 2;
            float left = Mathf.Min(child.Position.x, first.Position.x);
            float right = Mathf.Max(child.Position.x, last.Position.x);
            DrawLine(new Rect(child.Position.x - 1, childBottom, 2, middle - childBottom + 1));
            if (right > left)
                DrawLine(new Rect(left - 1, middle - 1, right - left + 2, 2));
            DrawLine(new Rect(first.Position.x - 1, middle - 1, 2, parentTop - middle + 1));
            if (last != first)
                DrawLine(new Rect(last.Position.x - 1, middle - 1, 2, parentTop - middle + 1));

            void DrawLine(Rect bounds) => ui.Block(content, "Родственная связь", bounds, TreeLine, false);
        }

        private Texture2D GetPedigreePortrait(CreatureArchiveEntry entry)
        {
            if (existingPortraits.TryGetValue(entry, out Texture2D portrait))
                return portrait;
            if (!pedigreeThumbnails.TryGetValue(entry, out portrait))
            {
                portrait = template.CreateThumbnail(entry.PortraitPalette, entry.Eye, entry.Mouth);
                pedigreeThumbnails.Add(entry, portrait);
            }
            return portrait;
        }

        private void ShowPedigreeTooltip(PointerEventData pointer, CreatureArchiveEntry entry,
            string defaultTitle = "Подробная информация")
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(tooltipLayer, pointer.position,
                pointer.enterEventCamera, out Vector2 cursor))
                return;

            string title = entry?.Name ?? defaultTitle;
            if (!pedigreeTooltip.gameObject.activeSelf || tooltipCreature != entry || tooltipTitle.text != title)
            {
                tooltipCreature = entry;
                tooltipTitle.text = title;
                tooltipGrades.enabled = entry != null;
                if (entry != null)
                {
                    var grades = InspectorTraits.Select(trait =>
                        $"{trait.Label} · {EggUi.TraitGradeLabel(entry.Genotype, trait.Trait)}").ToArray();
                    tooltipGrades.text = $"{grades[0]}     {grades[1]}\n{grades[2]}     {grades[3]}\n{grades[4]}     {grades[5]}";
                }
                pedigreeTooltip.sizeDelta = entry == null ? new Vector2(286, 43) : new Vector2(355, 123);
            }

            Rect screen = tooltipLayer.rect;
            Vector2 size = pedigreeTooltip.sizeDelta;
            float x = Mathf.Clamp(cursor.x + 16, screen.xMin + 8, screen.xMax - size.x - 8);
            float y = Mathf.Clamp(cursor.y - 16, screen.yMin + size.y + 8, screen.yMax - 8);
            pedigreeTooltip.anchoredPosition = new Vector2(x - screen.xMin, y - screen.yMax);
            pedigreeTooltip.gameObject.SetActive(true);
        }

        private void HidePedigreeTooltip()
        {
            if (pedigreeTooltip != null)
                pedigreeTooltip.gameObject.SetActive(false);
        }
    }
}
