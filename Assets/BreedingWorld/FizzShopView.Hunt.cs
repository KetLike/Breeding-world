using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BreedingWorld.EggUi;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    public sealed partial class FizzShopView
    {
        private const int CompanionRowHeight = 74;
        private const int HuntCompanionListHeight = 379;
        private const int HuntCompanionListHeightWithTarget = 302;
        private const float TrackWidth = 864;
        private const string FizzHelp = "После первого промаха физз задаёт ровный темп на одну попытку.";
        private static readonly Rect HuntBounds = new(195, 163, 1146, 712);
        private static readonly Color HitColor = Hex(0x86ad71);
        private static readonly Color ControlColor = Hex(0xe8ba60);

        [SerializeField] private Texture2D huntGladeArt;

        private readonly List<(Button Button, RawImage Portrait, Text Name, Text Grades)> huntRows = new();
        private readonly Dictionary<CreatureArchiveEntry, Texture2D> huntThumbnails = new();
        private RectTransform frontDoorPage, huntSetupPage, huntEncounterPage, huntTrack, huntMarker, timeLeft;
        private RectTransform greenBand, controlBand;
        private SmoothScrollRect huntScroll;
        private Text huntCompanionHint, huntProgress, huntStatus, huntInstruction, hunterName;
        private Text huntDoorCooldown, huntSetupCooldown;
        private RawImage wildPortrait, hunterPortrait;
        private Button huntFizzCard, huntTargetBack, departButton, catchButton, huntDone;
        private Texture2D trophyIcon, wildTexture;
        private CreatureSpecies huntTarget;
        private CreatureArchiveEntry huntCompanion;
        private CreatureCapture capture;
        private CreatureOffspring wildFizz;
        private int observedHuntRevision;

        private void BuildFrontDoor()
        {
            frontDoorPage = Place(view, "Входная дверь", ViewBounds);
            var panel = Panel(ui, frontDoorPage, "Входная дверь", new Rect(195, 292, 1146, 448));
            ui.Label(panel, "Входная дверь", new Rect(30, 14, 592, 60), 35, Wood, bold: true);
            Action(ui, panel, "front-door.close", new Rect(959, 21, 149, 48), "Готово", Close);

            var huntCard = BuildReceptionCard(panel, 0, "front-door.hunt", "Охота", huntGladeArt, OpenHuntSetup);
            var cooldown = ui.Block(huntCard.transform, "Пауза между охотами", new Rect(15, 156, 314, 37), Sage);
            huntDoorCooldown = ui.Label(cooldown.transform, "", new Rect(0, 0, 314, 37), 19, Paper,
                TextAnchor.MiddleCenter, bold: true);
            cooldown.gameObject.SetActive(false);
            var shows = BuildReceptionCard(panel, 1, "front-door.shows", "Выставки", null, null);
            var tile = ui.Block(shows.transform, "Витрина", new Rect(5, 5, 334, 198), Hex(0xd9c9ac), false);
            trophyIcon = MakePixelIcon("Кубок", new[]
            {
                ".............", "...ggggggg...", ".gghhhhhhhgg.", ".g.gyyyyyg.g.", ".g.gyyyyyg.g.",
                "..ggyyyyygg..", "....gyyyg....", ".....gyg.....", "......g......", "......g......",
                ".....ggg.....", "....ghhhg....", "....ggggg...."
            }, ".ghy", new[] { Color.clear, Hex(0x7d6145), Hex(0xe3c589), Hex(0xc7a36b) });
            ui.Picture(tile.transform, "Кубок", new Rect(115, 33, 104, 104), trophyIcon);
            ui.Label(tile.transform, "Пока закрыто", new Rect(0, 150, 334, 32), 19, Wood, TextAnchor.MiddleCenter);
        }

        private void BuildHuntSetup()
        {
            huntSetupPage = Place(view, "Подготовка к охоте", ViewBounds);
            var panel = Panel(ui, huntSetupPage, "Подготовка к охоте", HuntBounds);
            ui.Label(panel, "Охота", new Rect(30, 14, 592, 60), 35, Wood, bold: true);
            Action(ui, panel, "hunt.setup.back", new Rect(959, 21, 149, 48), "Назад", OpenFrontDoor);
            BuildHuntSearchSelection(panel);
            ui.Label(panel, "Кого ловим", new Rect(30, 93, 170, 40), 25, Wood, bold: true);
            huntTargetBack = Action(ui, panel, "hunt.target.back", new Rect(205, 93, 169, 40), "К списку целей",
                ReturnToHuntTargets, 18);
            huntTargetBack.gameObject.SetActive(false);
            ui.Label(panel, "Кого берём с собой", new Rect(409, 93, 600, 40), 25, Wood, bold: true);

            huntFizzCard = ui.Button(panel, "hunt.target.fizz", new Rect(30, 143, 344, 243), Linen, () =>
            {
                huntTarget = CreatureSpecies.Fizz;
                UpdateHuntSelection();
            });
            var tile = ui.Block(huntFizzCard.transform, "Вид", new Rect(9, 9, 326, 114), Hex(0xe4e6cc));
            ui.Picture(tile.transform, "Физз", new Rect(122, 16, 82, 82), fizzSpeciesIcon);
            ui.Label(huntFizzCard.transform, CreatureSpecies.Fizz.Name, new Rect(18, 129, 308, 37), 25, Wood,
                TextAnchor.MiddleCenter, true);
            ui.Label(huntFizzCard.transform, "Ровно прыгает. Бегунок\nзамедляется при приземлении.",
                new Rect(14, 168, 316, 59), 19, Sage, TextAnchor.MiddleCenter);

            BuildHuntBaitSelection(panel);
            huntScroll = BuildScroll(ui, panel, "Обитатели питомника", "hunt.companions.scrollbar",
                new Rect(409, 143, 675, HuntCompanionListHeight), CompanionRowHeight);
            huntCompanionHint = ui.Label(panel, "", new Rect(409, 536, 674, 62), 20, Sage);
            huntSetupNotice = ui.Label(panel, "", new Rect(409, 589, 674, 31), 18, Sage, bold: true);
            huntSetupCooldown = ui.Label(panel, "", new Rect(409, 621, 390, 55), 20, Sage, bold: true);
            departButton = Action(ui, panel, "hunt.depart", new Rect(823, 621, 285, 55), "На охоту", BeginHunt, 23);
        }

        public void OpenFrontDoor()
        {
            ClearHuntEncounter();
            state.Synchronize();
            huntTarget = null;
            huntCompanion = null;
            huntBait = null;
            huntSoughtTrait = CreatureTrait.None;
            huntSearch = HuntSearch.Ordinary;
            ShowComputerPage(ComputerPage.FrontDoor);
            inventory.SetAvailable(false);
            view.gameObject.SetActive(true);
            RefreshHuntCooldown();
        }

        private void OpenHuntSetup()
        {
            if (state.PendingHuntCatch != null)
            {
                OpenHuntResult();
                return;
            }

            ClearHuntEncounter();
            state.Synchronize();
            huntSetupNotice.text = "";
            ShowComputerPage(ComputerPage.HuntSetup);
            RefreshHuntCompanions();
            huntScroll.ScrollToTop();
        }

        private void RefreshHuntCompanions()
        {
            observedHuntRevision = state.HabitatRevision;
            if (!state.CanTakeOnHunt(huntCompanion))
                huntCompanion = null;

            for (int i = huntRows.Count; i < state.Roster.Count; i++)
            {
                int index = i;
                var button = ui.Button(huntScroll.content, $"hunt.companion.{i}",
                    new Rect(5, 5 + i * CompanionRowHeight, 665, CompanionRowHeight - 5), Paper, () =>
                    {
                        if (index >= state.Roster.Count || !state.CanTakeOnHunt(state.Roster[index]))
                            return;
                        huntCompanion = state.Roster[index];
                        UpdateHuntSelection();
                    });
                var colors = button.colors;
                colors.disabledColor = new Color(.8f, .8f, .8f);
                button.colors = colors;
                var portrait = Portrait(ui, button.transform, new Rect(8, 3, 60, 60));
                var name = ui.Label(button.transform, "", new Rect(82, 4, 565, 29), 22, Wood, bold: true);
                var grades = ui.Label(button.transform, "", new Rect(82, 34, 565, 27), 18, Sage);
                huntRows.Add((button, portrait, name, grades));
            }

            for (int i = 0; i < huntRows.Count; i++)
            {
                var row = huntRows[i];
                bool present = i < state.Roster.Count;
                row.Button.gameObject.SetActive(present);
                if (!present)
                    continue;

                CreatureArchiveEntry entry = state.Roster[i];
                CreatureGenotype genes = entry.Genotype;
                bool resting = state.IsHuntCompanionResting(entry);
                row.Button.interactable = !resting;
                SetPicture(row.Portrait, HuntThumbnail(entry));
                row.Name.text = $"{entry.Name} · {entry.Species.Name}";
                row.Grades.text = resting ? "Отдыхает до следующей охоты"
                    : $"Реакция {TraitGradeLabel(genes, CreatureTrait.Reaction)}     " +
                      $"Точность {TraitGradeLabel(genes, CreatureTrait.Accuracy)}     " +
                      $"Контроль {TraitGradeLabel(genes, CreatureTrait.Control)}";
            }
            UpdateHuntSelection();
        }

        private void ReturnToHuntTargets()
        {
            huntTarget = null;
            UpdateHuntSelection();
            EventSystem.current?.SetSelectedGameObject(huntFizzCard.gameObject);
        }

        private void UpdateHuntSelection()
        {
            bool hasTarget = huntTarget != null;
            huntFizzCard.image.color = hasTarget ? Chosen : Linen;
            huntTargetBack.gameObject.SetActive(hasTarget);
            for (int i = 0; i < state.Roster.Count && i < huntRows.Count; i++)
                huntRows[i].Button.image.color = state.Roster[i] == huntCompanion ? Chosen : Paper;

            int listHeight = hasTarget ? HuntCompanionListHeightWithTarget : HuntCompanionListHeight;
            huntScroll.viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, listHeight);
            huntScroll.verticalScrollbar.GetComponent<RectTransform>().SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, listHeight);
            huntScroll.content.sizeDelta = new Vector2(675, Mathf.Max(listHeight, 5 + state.Roster.Count * CompanionRowHeight));
            huntCompanionHint.rectTransform.anchoredPosition = new Vector2(409, hasTarget ? -445 : -536);
            huntCompanionHint.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, hasTarget ? 37 : 62);

            RefreshHuntSearchSelection();
            RefreshHuntBaitSelection();
            RefreshHuntCooldown();
            huntCompanionHint.text = huntCompanion != null
                ? huntCompanion.Species.Id == CreatureSpecies.Fizz.Id ? FizzHelp : ""
                : state.Roster.Count == 0 ? "В питомнике пока нет спутников." : "Выберите одного спутника.";
        }

        private void RefreshHuntCooldown()
        {
            double remaining = state.HuntCooldownRemaining;
            string time = remaining > 0 ? Timer(remaining) : "";
            string message = remaining > 0 ? $"Следующая охота через {time}" : "";
            switch (computerPage)
            {
                case ComputerPage.FrontDoor:
                    bool pending = state.PendingHuntCatch != null;
                    huntDoorCooldown.transform.parent.gameObject.SetActive(pending || remaining > 0);
                    huntDoorCooldown.text = pending ? "Пойманное существо ждёт клетки"
                        : remaining > 0 ? $"Снова через {time}" : "";
                    break;
                case ComputerPage.HuntSetup:
                    huntSetupCooldown.text = message;
                    departButton.interactable = state.PendingHuntCatch == null && remaining == 0 &&
                        huntTarget != null && state.CanTakeOnHunt(huntCompanion) && state.CanUseHuntSearch(huntSearch) &&
                        (!NeedsHuntTrait || huntSoughtTrait != CreatureTrait.None);
                    break;
            }
        }

        private Texture2D HuntThumbnail(CreatureArchiveEntry entry)
        {
            if (!huntThumbnails.TryGetValue(entry, out Texture2D thumbnail))
            {
                thumbnail = template.CreateThumbnail(entry.PortraitPalette, entry.Eye, entry.Mouth);
                huntThumbnails.Add(entry, thumbnail);
            }
            return thumbnail;
        }

        private void BuildHuntEncounter()
        {
            huntEncounterPage = Place(view, "Поимка", ViewBounds);
            var panel = Panel(ui, huntEncounterPage, "Поимка", HuntBounds);
            ui.Label(panel, "Поимка", new Rect(30, 14, 592, 60), 35, Wood, bold: true);
            Action(ui, panel, "hunt.encounter.back", new Rect(959, 21, 149, 48), "Назад", OpenHuntSetup);
            var stage = ui.Block(panel, "Поляна", new Rect(30, 91, 1078, 270), Hex(0xe4e6cc)).rectTransform;
            var landscape = AddReceptionArt(stage, new Rect(8, 8, 1062, 199), huntGladeArt);
            landscape.color = new Color(1, 1, 1, .62f);
            ui.Block(stage, "Земля", new Rect(8, 207, 1062, 55), Hex(0xd5dfbb), false);
            wildPortrait = Portrait(ui, stage, new Rect(225, 18, 202, 202));
            hunterPortrait = Portrait(ui, stage, new Rect(651, 54, 164, 164));
            wildPortrait.rectTransform.pivot = hunterPortrait.rectTransform.pivot = new Vector2(.5f, 0);
            ui.Label(stage, "Дикий физз", new Rect(156, 225, 340, 34), 22, Wood, TextAnchor.MiddleCenter, true);
            hunterName = ui.Label(stage, "", new Rect(563, 225, 340, 34), 20, Sage, TextAnchor.MiddleCenter);

            huntProgress = ui.Label(panel, "", new Rect(79, 374, 980, 43), 24, Wood, TextAnchor.MiddleCenter, true);
            huntTrack = ui.Block(panel, "Шкала поимки", new Rect(137, 427, TrackWidth, 40), Sage, false).rectTransform;
            controlBand = ui.Block(huntTrack, "Допуск Контроля", new Rect(0, 4, 0, 32), ControlColor, false).rectTransform;
            greenBand = ui.Block(huntTrack, "Зона попадания", new Rect(0, 4, 0, 32), HitColor, false).rectTransform;
            huntMarker = ui.Block(huntTrack, "Бегунок", new Rect(0, -5, 5, 50), Paper, false).rectTransform;
            ui.Block(huntMarker, "Контур", new Rect(0, 0, 2, 50), Wood, false);
            var timer = ui.Block(huntTrack, "Время попытки", new Rect(0, 48, TrackWidth, 5), Linen, false).rectTransform;
            timeLeft = ui.Block(timer, "Осталось", new Rect(0, 0, TrackWidth, 5), Sage, false).rectTransform;
            huntInstruction = ui.Label(panel, "", new Rect(79, 490, 980, 36), 20, Sage, TextAnchor.MiddleCenter);
            huntStatus = ui.Label(panel, "", new Rect(79, 531, 980, 55), 23, Wood, TextAnchor.MiddleCenter, true);
            catchButton = Action(ui, panel, "hunt.catch", new Rect(429, 610, 280, 57), "Поймать", TryHuntCatch, 25);
            huntDone = Action(ui, panel, "hunt.done", new Rect(429, 610, 280, 57), "К выбору", OpenHuntSetup, 23);
        }

        private void BeginHunt()
        {
            if (computerPage != ComputerPage.HuntSetup)
                return;

            state.Synchronize();
            if (state.PendingHuntCatch != null || state.HuntCooldownRemaining > 0 || huntTarget != CreatureSpecies.Fizz ||
                !state.CanTakeOnHunt(huntCompanion) || !state.CanUseHuntSearch(huntSearch) ||
                (NeedsHuntTrait && !HuntSearch.SupportsTrait(huntTarget, huntSoughtTrait)))
                return;
            if (huntBait != null && !state.TryUseHuntBait(huntBait, huntTarget, huntSoughtTrait))
                return;

            capture = new CreatureCapture(huntCompanion.Genotype, !state.HasCompletedHunt, huntSearch);
            wildFizz = CreatureCapture.RollWildFizz(CurrentHuntOdds, huntSoughtTrait);
            wildTexture = template.CreateTexture(wildFizz.Genes.Palette, wildFizz.Eye, wildFizz.Mouth);
            SetPicture(wildPortrait, wildTexture);
            SetPicture(hunterPortrait, HuntThumbnail(huntCompanion));
            hunterName.text = $"Спутник · {huntCompanion.Name}";
            huntStatus.text = capture.ControlWidth > 0
                ? "Жёлтая зона один раз засчитывает близкое попадание."
                : "";
            huntTrack.gameObject.SetActive(true);
            catchButton.gameObject.SetActive(true);
            huntDone.gameObject.SetActive(false);
            ShowComputerPage(ComputerPage.HuntEncounter);
            StartHuntAttempt();
            PaintHuntEncounter();
        }

        private void UpdateHuntEncounter()
        {
            if (capture == null || capture.Finished)
                return;

            HandleHuntHit(capture.Tick(Time.deltaTime));
            if (capture is { Finished: false })
                PaintHuntEncounter();
        }

        private void TryHuntCatch()
        {
            if (computerPage != ComputerPage.HuntEncounter || !GameMenu.AllowsGameplayInput || capture == null)
                return;
            HandleHuntHit(capture.TryCatch());
            if (capture is { Finished: false })
                PaintHuntEncounter();
        }

        private void PaintHuntEncounter()
        {
            if (capture.Ready && !catchButton.interactable)
            {
                huntInstruction.text = "Нажмите «Поймать» в зелёной зоне.";
                catchButton.interactable = true;
            }
            huntMarker.anchoredPosition = new Vector2(TrackWidth * capture.Marker - 2.5f, 5);
            timeLeft.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, TrackWidth * capture.Remaining);
            PoseHuntPortraits();
        }

        private void StartHuntAttempt()
        {
            huntProgress.text = $"Попытка {capture.Attempts + 1} из {CreatureCapture.MaxAttempts}   ·   " +
                $"Попадания {capture.Hits} из {CreatureCapture.RequiredHits}";
            huntInstruction.text = "Приготовьтесь…";
            catchButton.interactable = false;
            SetHuntBand(greenBand, capture.GreenHalfWidth);
            SetHuntBand(controlBand, capture.GreenHalfWidth + capture.ControlWidth);
            controlBand.gameObject.SetActive(capture.ControlWidth > 0);
        }

        private static void SetHuntBand(RectTransform band, float halfWidth)
        {
            band.anchoredPosition = new Vector2(TrackWidth * (.5f - halfWidth), -4);
            band.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, TrackWidth * halfWidth * 2);
        }

        private void PoseHuntPortraits()
        {
            wildPortrait.rectTransform.anchoredPosition = new Vector2(326, -220 + 35 * capture.Jump);
            wildPortrait.rectTransform.localScale = new Vector3(1 + .09f * capture.Crouch, 1 - .14f * capture.Crouch, 1);
            hunterPortrait.rectTransform.anchoredPosition = new Vector2(733, -218 + (capture.Steadied ? 27 * capture.Jump : 0));
        }

        private void HandleHuntHit(CaptureHit hit)
        {
            if (hit == CaptureHit.None)
                return;

            if (!capture.Finished)
            {
                huntStatus.text = hit switch
                {
                    CaptureHit.Green => "Попадание!",
                    CaptureHit.Control => "Жёлтый допуск засчитал попадание.",
                    _ when capture.Steadied => $"Промах. {huntCompanion.Name} задаёт ровный темп.",
                    _ => "Промах."
                };
                StartHuntAttempt();
                return;
            }

            HuntSearch previousRank = state.HuntRank;
            state.CompleteHunt(huntCompanion, capture.Won ? wildFizz : null);
            if (capture.Won)
            {
                huntRankAdvanced = previousRank != state.HuntRank;
                huntResultSaveFailed = !GameMenu.SaveActiveGame();
                OpenHuntResult();
                return;
            }

            huntTrack.gameObject.SetActive(false);
            catchButton.gameObject.SetActive(false);
            huntDone.gameObject.SetActive(true);
            huntInstruction.text = $"Попадания {capture.Hits} из {CreatureCapture.RequiredHits}";
            wildPortrait.rectTransform.anchoredPosition = new Vector2(326, -220);
            wildPortrait.rectTransform.localScale = Vector3.one;
            hunterPortrait.rectTransform.anchoredPosition = new Vector2(733, -218);
            huntProgress.text = "Физз убежал";
            huntStatus.text = "Можно вернуться к выбору и попробовать снова.";
        }

        private void ClearHuntEncounter()
        {
            capture = null;
            if (wildTexture == null)
                return;
            SetPicture(wildPortrait, null);
            Destroy(wildTexture);
            wildTexture = null;
        }

        private void ReleaseHuntTextures()
        {
            Destroy(trophyIcon);
            Destroy(wildTexture);
            foreach (Texture2D thumbnail in huntThumbnails.Values)
                Destroy(thumbnail);
        }
    }
}
