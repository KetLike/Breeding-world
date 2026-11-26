using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    public sealed partial class GreenhousePrototype
    {
        private const int ArchiveColumns = 2;
        private const int ArchiveRowHeight = 88;
        private const int ArchiveWidth = 664;
        private const int ArchiveListHeight = 344;
        private readonly List<(CreatureArchiveEntry Entry, Button Button, Text Name, Text Status)> archiveCards = new();
        private readonly List<(CreatureSpecies Species, Button Button)> speciesOptions = new();
        private CanvasGroup dashboardGroup;
        private CanvasGroup archiveListGroup;
        private RectTransform archiveOverlay, archiveSpeciesMenu, archivePortraitPopup, hoveredArchiveCard;
        private ScrollRect archiveScroll;
        private RawImage archivePortrait;
        private Text archiveTarget, archiveSpeciesLabel, archiveEmpty, archiveMissing;
        private Button archiveClose, archiveSpeciesButton;
        private CreatureSpecies archiveSpecies;
        private int archiveSlot = -1;

        private void BuildArchive()
        {
            archiveOverlay = Place(root, "Выбор анализа ДНК", new Rect(Vector2.zero, DesignSize));
            ui.Button(archiveOverlay, "archive.dismiss", new Rect(Vector2.zero, DesignSize),
                new Color(.02f, .04f, .09f, .84f), CloseArchive).transition = Selectable.Transition.None;
            var panel = ui.Frame(archiveOverlay, "Архив анализов ДНК", new Rect(246, 98, 708, 544));
            panel.GetComponent<Image>().raycastTarget = true;
            ui.Label(panel, "Архив анализов ДНК", new Rect(22, 16, 500, 34), 26, Cream, bold: true);
            archiveTarget = ui.Label(panel, "", new Rect(23, 57, 397, 27), 16, Mint);
            archiveClose = ui.Button(panel, "archive.close", new Rect(576, 17, 110, 35), Recess, CloseArchive);
            ui.Label(archiveClose.transform, "Закрыть", new Rect(0, 0, 110, 35), 15, Cream,
                TextAnchor.MiddleCenter, true);
            archiveSpeciesButton = ui.Button(panel, "archive.species", new Rect(452, 54, 234, 34), Ink,
                () => SetSpeciesMenuOpen(!archiveSpeciesMenu.gameObject.activeSelf));
            archiveSpeciesLabel = ui.Label(archiveSpeciesButton.transform, "", new Rect(54, 0, 154, 34), 15, Cream,
                bold: true);
            ui.Label(archiveSpeciesButton.transform, "Вид", new Rect(12, 0, 32, 34), 13, Muted);
            ui.Label(archiveSpeciesButton.transform, "▾", new Rect(207, 0, 18, 34), 17, Mint, TextAnchor.MiddleCenter);
            ui.Block(panel, "Линия", new Rect(22, 94, 664, 1), Line, false);

            var viewport = ui.Block(panel, "Список анализов", new Rect(22, 110, ArchiveWidth, ArchiveListHeight), Panel, false);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            archiveListGroup = viewport.gameObject.AddComponent<CanvasGroup>();
            var content = Place(viewport.transform, "Сохранённые анализы", new Rect(0, 0, ArchiveWidth, 0));
            archiveScroll = viewport.gameObject.AddComponent<ScrollRect>();
            archiveScroll.viewport = viewport.rectTransform;
            archiveScroll.content = content;
            archiveScroll.horizontal = false;
            archiveScroll.movementType = ScrollRect.MovementType.Clamped;
            archiveScroll.scrollSensitivity = 36f;
            archiveScroll.onValueChanged.AddListener(_ => PositionArchivePortrait());

            foreach (CreatureArchiveEntry entry in CreatureArchive.Creatures.Where(entry => entry.Species != CreatureSpecies.Fizz)
                .Concat(FizzNurseryState.Session.StartingFizz))
            {
                if (entry.Analysis != null)
                    archiveCards.Add(BuildAnalysisCard(content, entry));
            }

            archiveEmpty = ui.Label(viewport.transform, "Для выбранного вида пока нет анализов ДНК.",
                new Rect(14, 12, ArchiveWidth - 28, 35), 15, Muted);
            ui.Block(panel, "Линия", new Rect(22, 468, 664, 1), Line, false);
            ui.Label(panel, "В архиве хранятся результаты проведённых анализов.", new Rect(22, 479, 664, 22), 14, Muted);
            archiveMissing = ui.Label(panel, "", new Rect(22, 505, 664, 19), 13, Muted);
            archivePortraitPopup = ui.Frame(panel, "Портрет из анализа ДНК", new Rect(0, 0, 146, 146));
            ui.Well(archivePortraitPopup, "Фон портрета", new Rect(6, 6, 134, 134));
            const float portraitSide = 120 * PortraitDisplayScale;
            const float portraitInset = (146 - portraitSide) / 2;
            archivePortrait = ui.Picture(archivePortraitPopup, "Портрет",
                new Rect(portraitInset, portraitInset, portraitSide, portraitSide));
            archivePortrait.uvRect = StarterSpriteTemplate.PortraitUv;
            archivePortraitPopup.gameObject.SetActive(false);
            BuildSpeciesMenu(panel);
            archiveOverlay.gameObject.SetActive(false);
        }

        private (CreatureArchiveEntry Entry, Button Button, Text Name, Text Status) BuildAnalysisCard(
            Transform list, CreatureArchiveEntry entry)
        {
            CreatureGenotype genes = entry.Analysis.Genotype;
            var card = ui.Button(list, $"analysis.{entry.Id}", new Rect(0, 0, 326, 76), Ink, () => ChooseAnalysis(entry));
            RectTransform cardRect = card.image.rectTransform;
            card.gameObject.AddComponent<ArchiveCardHover>().Configure(
                () => ShowArchivePortrait(entry, cardRect),
                () =>
                {
                    if (hoveredArchiveCard == cardRect)
                        HideArchivePortrait();
                });
            var name = ui.Label(card.transform, entry.Name, new Rect(56, 6, 139, 25), 17, Cream, bold: true);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 10;
            name.resizeTextMaxSize = 17;
            ui.Block(card.transform, "Цвет шерсти", new Rect(14, 15, 28, 46), genes.Palette.Fur);
            ui.Block(card.transform, "Цвет радужки", new Rect(19, 28, 18, 18), genes.Palette.Iris);
            ui.Picture(card.transform, "Значок пола", new Rect(56, 34, 18, 18), sexIcons[(int)genes.Sex]);
            string sex = genes.Sex switch
            {
                CreatureSex.Female => "самка",
                CreatureSex.Male => "самец",
                CreatureSex.Hermaphrodite => "гермафродит",
                _ => "бесполое"
            };
            ui.Label(card.transform, $"{genes.SizeLabel} · {sex}", new Rect(80, 31, 138, 23), 13, Muted);
            ui.Picture(card.transform, "Значок вида", new Rect(199, 8, 20, 20), GetSpeciesIcon(entry.Species));
            ui.Label(card.transform, entry.Analysis.Code, new Rect(222, 7, 90, 24), 13, Mint, TextAnchor.MiddleRight);
            BuildArchiveGrades(card.transform, genes);
            var status = ui.Label(card.transform, "", new Rect(56, 54, 163, 16), 11, Apricot);
            return (entry, card, name, status);
        }

        private void ShowArchivePortrait(CreatureArchiveEntry entry, RectTransform card)
        {
            if (archiveSlot < 0 || archiveSpeciesMenu.gameObject.activeSelf)
                return;

            hoveredArchiveCard = card;
            SetPicture(archivePortrait, GetAnalysisPortrait(entry));
            PositionArchivePortrait();
            archivePortraitPopup.gameObject.SetActive(true);
        }

        private void PositionArchivePortrait()
        {
            if (hoveredArchiveCard == null)
                return;

            var panel = (RectTransform)archivePortraitPopup.parent;
            Vector3 center = panel.InverseTransformPoint(hoveredArchiveCard.TransformPoint(hoveredArchiveCard.rect.center));
            Vector2 size = archivePortraitPopup.sizeDelta;
            const float gap = 12f;
            float x = center.x < panel.rect.width * .5f ? -size.x - gap : panel.rect.width + gap;
            float y = Mathf.Clamp(-center.y - size.y * .5f, 0, panel.rect.height - size.y);
            archivePortraitPopup.anchoredPosition = new Vector2(x, -y);
        }

        private void HideArchivePortrait()
        {
            hoveredArchiveCard = null;
            archivePortraitPopup.gameObject.SetActive(false);
            SetPicture(archivePortrait, null);
        }

        private void BuildArchiveGrades(Transform card, CreatureGenotype genes)
        {
            const int columns = 3;
            for (int i = 0; i < InspectorTraits.Length; i++)
            {
                CreatureTrait trait = InspectorTraits[i].Trait;
                var bounds = new Rect(224 + i % columns * 30, 31 + i / columns * 18, 28, 17);
                var cell = ui.Block(card, "Оценка", bounds, Recess);
                if (genes.IsTraitActive(trait))
                {
                    var label = ui.Label(cell.transform, "", new Rect(Vector2.zero, bounds.size), 13, Cream,
                        TextAnchor.MiddleCenter, true);
                    ShowGrade(label, genes.Grades[trait], active: true);
                }
            }
        }

        private void BuildSpeciesMenu(RectTransform panel)
        {
            var species = CreatureArchive.Creatures.Select(entry => entry.Species).GroupBy(s => s.Id)
                .Select(group => group.First()).OrderBy(s => s.Name).ToArray();
            archiveSpeciesMenu = Place(panel, "Меню видов", new Rect(0, 88, 708, 456));
            ui.Button(archiveSpeciesMenu, "archive.species.dismiss", new Rect(0, 0, 708, 456),
                Color.clear, () => SetSpeciesMenuOpen(false)).transition = Selectable.Transition.None;
            var popup = ui.Frame(archiveSpeciesMenu, "Виды", new Rect(452, 2, 234, 12 + (species.Length + 1) * 36));
            popup.GetComponent<Image>().raycastTarget = true;
            AddSpeciesOption(popup, null, 0);
            for (int i = 0; i < species.Length; i++)
                AddSpeciesOption(popup, species[i], i + 1);
            archiveSpeciesMenu.gameObject.SetActive(false);
        }

        private void AddSpeciesOption(Transform popup, CreatureSpecies species, int index)
        {
            var option = ui.Button(popup, $"archive.species.{species?.Id ?? "all"}", new Rect(6, 6 + index * 36, 222, 34),
                Ink, () =>
                {
                    archiveSpecies = species;
                    RefreshArchiveCards();
                    SetSpeciesMenuOpen(false);
                });
            ui.Label(option.transform, SpeciesOptionLabel(species), new Rect(12, 0, 197, 34), 15, Cream);
            speciesOptions.Add((species, option));
        }

        private static string SpeciesOptionLabel(CreatureSpecies species)
            => species?.Name ?? "Все виды";

        private void SetSpeciesMenuOpen(bool open)
        {
            if (open)
                HideArchivePortrait();

            archiveSpeciesMenu.gameObject.SetActive(open);
            archiveListGroup.interactable = !open;
            if (open)
            {
                foreach (var option in speciesOptions)
                    option.Button.image.color = option.Species == archiveSpecies ? Selected : Ink;
            }

            EventSystem.current?.SetSelectedGameObject(open
                ? speciesOptions.Find(option => option.Species == archiveSpecies).Button.gameObject
                : archiveSpeciesButton.gameObject);
        }

        private bool MatchesSpeciesFilter(CreatureArchiveEntry entry)
            => archiveSpecies == null || entry.Species.Id == archiveSpecies.Id;

        private void RefreshArchiveCards()
        {
            archiveSpeciesLabel.text = SpeciesOptionLabel(archiveSpecies);
            int visibleCount = 0;
            foreach (var card in archiveCards)
            {
                bool visible = MatchesSpeciesFilter(card.Entry);
                card.Button.gameObject.SetActive(visible);
                if (!visible)
                    continue;

                card.Button.image.rectTransform.anchoredPosition = new Vector2(
                    visibleCount % ArchiveColumns * 338, -(visibleCount / ArchiveColumns) * ArchiveRowHeight);
                visibleCount++;
                bool current = card.Entry == parents[archiveSlot];
                bool inOtherSlot = card.Entry == parents[1 - archiveSlot];
                card.Button.interactable = !inOtherSlot;
                card.Button.image.color = current ? Selected : Ink;
                card.Name.text = card.Entry.Name;
                card.Status.text = current ? "Текущая запись" : inOtherSlot ? "В другом месте пары" : "";
            }

            int rows = (visibleCount + ArchiveColumns - 1) / ArchiveColumns;
            archiveScroll.content.sizeDelta =
                new Vector2(ArchiveWidth, Mathf.Max(ArchiveListHeight, rows * ArchiveRowHeight - 12));
            archiveEmpty.enabled = visibleCount == 0;
            int missing = CreatureArchive.Creatures.Where(entry => entry.Species != CreatureSpecies.Fizz)
                .Concat(FizzNurseryState.Session.OwnedFizz)
                .Count(entry => entry.Analysis == null && MatchesSpeciesFilter(entry));
            archiveMissing.text = $"Существа без анализа ДНК · {missing}";
            Canvas.ForceUpdateCanvases();
            archiveScroll.StopMovement();
            archiveScroll.verticalNormalizedPosition = 1f;
        }

        private void OpenArchive(int slot)
        {
            archiveSlot = slot;
            CreatureArchiveEntry parent = parents[slot];
            archiveTarget.text = parent == null ? $"Выбор анализа · место {slot + 1}"
                : $"Замена анализа · место {slot + 1} · {parent.Name}";

            dashboardGroup.interactable = false;
            dashboardGroup.blocksRaycasts = false;
            archiveOverlay.gameObject.SetActive(true);
            RefreshArchiveCards();
            EventSystem.current?.SetSelectedGameObject(archiveClose.gameObject);
        }

        private void CloseArchive()
        {
            if (archiveSlot < 0)
                return;

            int slot = archiveSlot;
            archiveSlot = -1;
            HideArchivePortrait();
            archiveSpeciesMenu.gameObject.SetActive(false);
            archiveListGroup.interactable = true;
            archiveOverlay.gameObject.SetActive(false);
            dashboardGroup.blocksRaycasts = true;
            dashboardGroup.interactable = true;
            EventSystem.current?.SetSelectedGameObject(replaceButtons[slot].gameObject);
        }

        private void ChooseAnalysis(CreatureArchiveEntry entry)
        {
            int slot = archiveSlot;
            if (slot < 0 || entry.Analysis == null || !MatchesSpeciesFilter(entry) || entry == parents[1 - slot])
                return;

            CloseArchive();
            if (entry == parents[slot])
                return;

            parents[slot] = entry;
            DestroyPreviewTextures();
            children = null;
            RefreshParentSlot(slot);
            SelectParent(slot);
            RefreshPreviewStatus();
        }

        private void HandleBackdropClick()
        {
            if (archiveSlot >= 0)
                CloseArchive();
            else
                ClearSelection();
        }
    }
}
