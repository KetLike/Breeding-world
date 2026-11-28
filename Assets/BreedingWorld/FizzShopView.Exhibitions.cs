using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static BreedingWorld.EggUi;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    public sealed partial class FizzShopView
    {
        private const int ExhibitionRowHeight = 73;
        private static readonly Rect ExhibitionBounds = new(195, 163, 1146, 712);
        private static readonly int MaxExhibitionTeam = TeamExhibition.Classes.Max(exhibition => exhibition.Rings.Count);

        private readonly Button[] exhibitionClassButtons = new Button[TeamExhibition.Classes.Count];
        private readonly (Button Button, Text Title, Text Rival, Text Entrant)[] exhibitionRingButtons =
            new (Button, Text, Text, Text)[MaxExhibitionTeam];
        private readonly List<(Button Button, RawImage Portrait, Text Name, Text Grades)> exhibitionRows = new();
        private readonly CreatureArchiveEntry[] exhibitionTeam = new CreatureArchiveEntry[MaxExhibitionTeam];
        private CreatureArchiveEntry[] exhibitionRoster = Array.Empty<CreatureArchiveEntry>();
        private CreatureArchiveEntry[] exhibitionTrainees = Array.Empty<CreatureArchiveEntry>();
        private readonly Text[] exhibitionScores = new Text[MaxExhibitionTeam];
        private readonly Text[] exhibitionTrainingNames = new Text[MaxExhibitionTeam];
        private readonly Button[,] exhibitionTrainingOptions = new Button[MaxExhibitionTeam, 3];
        private RectTransform exhibitionSetupPage, exhibitionResultPage, exhibitionTrainingPanel;
        private SmoothScrollRect exhibitionScroll;
        private Button exhibitionEnter, exhibitionContinue, exhibitionConfirmTraining;
        private Text exhibitionRival, exhibitionCup, exhibitionHint, exhibitionResultTitle, exhibitionAwards, exhibitionNotice;
        private Text exhibitionTrainingChoice, exhibitionDoorStatus;
        private TeamExhibitionResult exhibitionResult;
        private CreatureArchiveEntry exhibitionTrainee;
        private CreatureTrait exhibitionTrainingTrait;
        private string exhibitionTrainingMessage = "";
        private int exhibitionClass, exhibitionRing, exhibitionRosterRevision;
        private bool exhibitionSaveFailed;

        private void BuildExhibitions()
        {
            exhibitionSetupPage = Place(view, "Подготовка к выставке", ViewBounds);
            var panel = Panel(ui, exhibitionSetupPage, "Подготовка к выставке", ExhibitionBounds);
            ui.Label(panel, "Командные выставки", new Rect(30, 14, 780, 60), 35, Wood, bold: true);
            Action(ui, panel, "exhibition.back", new Rect(959, 21, 149, 48), "К двери", LeaveExhibitions);

            for (int i = 0; i < exhibitionClassButtons.Length; i++)
            {
                int index = i;
                exhibitionClassButtons[i] = Action(ui, panel, $"exhibition.class.{i}",
                    new Rect(30 + i * 242, 88, 232, 45), TeamExhibition.Classes[i].Title,
                    () => SelectExhibitionClass(index));
            }

            exhibitionRival = ui.Label(panel, "", new Rect(30, 140, 1078, 33), 22, Wood);
            exhibitionCup = ui.Label(panel, "", new Rect(30, 174, 1078, 30), 19, Sage, bold: true);
            ui.Label(panel, "Ринги", new Rect(30, 210, 356, 39), 25, Wood, bold: true);
            ui.Label(panel, "Участники питомника", new Rect(419, 210, 665, 39), 25, Wood, bold: true);
            for (int i = 0; i < exhibitionRingButtons.Length; i++)
            {
                int index = i;
                var button = ui.Button(panel, $"exhibition.ring.{i}", new Rect(30, 252 + i * 109, 356, 98),
                    Linen, () => HighlightExhibitionRing(index));
                exhibitionRingButtons[i] = (button,
                    ui.Label(button.transform, "", new Rect(15, 7, 199, 39), 23, Wood, bold: true),
                    ui.Label(button.transform, "", new Rect(215, 7, 126, 39), 19, Wood, TextAnchor.MiddleRight, true),
                    ui.Label(button.transform, "", new Rect(15, 48, 326, 37), 20, Sage));
            }

            exhibitionScroll = BuildScroll(ui, panel, "Участники", "exhibition.roster.scrollbar",
                new Rect(419, 252, 665, 341), ExhibitionRowHeight);
            exhibitionHint = ui.Label(panel, "", new Rect(30, 613, 755, 62), 20, Sage);
            exhibitionEnter = Action(ui, panel, "exhibition.enter", new Rect(809, 620, 299, 55),
                "Выставить команду", EnterExhibition, 23);
            BuildExhibitionResult();
        }

        private void BuildExhibitionResult()
        {
            exhibitionResultPage = Place(view, "Результат выставки", ViewBounds);
            var panel = Panel(ui, exhibitionResultPage, "Результат выставки", ExhibitionBounds);
            exhibitionResultTitle = ui.Label(panel, "", new Rect(30, 14, 820, 60), 35, Wood, bold: true);
            Action(ui, panel, "exhibition.result.back", new Rect(959, 21, 149, 48), "К двери", LeaveExhibitions);

            for (int i = 0; i < exhibitionScores.Length; i++)
            {
                var row = ui.Block(panel, "Оценка ринга", new Rect(30, 93 + i * 50, 1078, 44), Linen).transform;
                exhibitionScores[i] = ui.Label(row, "", new Rect(14, 0, 1050, 44), 21, Wood);
            }
            exhibitionAwards = ui.Label(panel, "", new Rect(30, 247, 1078, 39), 21, Sage, bold: true);

            exhibitionTrainingPanel = Place(panel, "Выбор тренировки", new Rect(30, 302, 1078, 290));
            ui.Label(exhibitionTrainingPanel, "Тренировка за победу", new Rect(0, 0, 1078, 36), 25, Wood, bold: true);
            ui.Label(exhibitionTrainingPanel, "Выберите одного участника и один параметр. Каждое существо можно обучить один раз.",
                new Rect(0, 38, 1078, 32), 19, Sage);
            for (int i = 0; i < exhibitionTrainingNames.Length; i++)
            {
                int index = i;
                var row = ui.Block(exhibitionTrainingPanel, "Участник команды", new Rect(0, 78 + i * 63, 1078, 56), Linen).transform;
                exhibitionTrainingNames[i] = ui.Label(row, "", new Rect(12, 0, 247, 56), 20, Wood, bold: true);
                exhibitionTrainingNames[i].resizeTextForBestFit = true;
                exhibitionTrainingNames[i].resizeTextMinSize = 12;
                exhibitionTrainingNames[i].resizeTextMaxSize = 20;
                for (int t = 0; t < exhibitionTrainingOptions.GetLength(1); t++)
                {
                    CreatureTrait trait = InspectorTraits[t].Trait;
                    exhibitionTrainingOptions[i, t] = Action(ui, row, $"exhibition.training.{i}.{trait}",
                        new Rect(267 + t * 266, 7, 256, 42), "", () => ChooseExhibitionTraining(index, trait), 18);
                }
            }
            exhibitionTrainingChoice = ui.Label(panel, "", new Rect(30, 602, 750, 58), 20, Sage, bold: true);
            exhibitionConfirmTraining = Action(ui, panel, "exhibition.training.confirm", new Rect(819, 600, 289, 55),
                "Провести тренировку", ConfirmExhibitionTraining, 22);
            exhibitionContinue = Action(ui, panel, "exhibition.result.continue", new Rect(819, 600, 289, 55),
                "К выставкам", OpenExhibitions, 22);
            exhibitionNotice = ui.Label(panel, "", new Rect(30, 661, 1078, 35), 18, Wood);
        }

        private void OpenExhibitions()
        {
            if (!RetryExhibitionSave())
                return;

            state.Synchronize();
            exhibitionResult = null;
            exhibitionTrainee = null;
            exhibitionTrainingMessage = "";
            if (state.PendingExhibitionTrainees.Any())
            {
                ShowComputerPage(ComputerPage.ExhibitionResult);
                RefreshExhibitionResult();
                return;
            }

            ShowComputerPage(ComputerPage.ExhibitionSetup);
            SelectExhibitionClass(exhibitionClass);
        }

        private void RefreshExhibitionDoor()
        {
            double wait = state.ExhibitionWait;
            bool hasTraining = state.PendingExhibitionTrainees.Any();
            exhibitionDoorStatus.transform.parent.gameObject.SetActive(hasTraining || wait > 0);
            exhibitionDoorStatus.text = hasTraining ? "Доступна тренировка"
                : wait > 0 ? $"Снова через {Timer(wait)}" : "";
        }

        private void SelectExhibitionClass(int index)
        {
            if (index > state.UnlockedExhibitionClass)
                return;

            exhibitionClass = index;
            exhibitionRing = 0;
            Array.Clear(exhibitionTeam, 0, exhibitionTeam.Length);
            TeamExhibition exhibition = TeamExhibition.Classes[index];
            exhibitionRival.text = $"Соперник · питомник «{exhibition.Rival}». Для победы возьмите большинство рингов.";
            IReadOnlyList<string> cupTeam = state.ExhibitionCupTeam(index);
            exhibitionCup.text = cupTeam.Count > 0 ? $"Кубок класса · {string.Join(", ", cupTeam)}"
                : index == TeamExhibition.Classes.Count - 1 ? "Первая победа приносит кубок класса."
                : "Первая победа приносит кубок и открывает следующий класс.";
            for (int i = 0; i < exhibitionClassButtons.Length; i++)
            {
                Button button = exhibitionClassButtons[i];
                button.interactable = i <= state.UnlockedExhibitionClass;
                button.image.color = i == index ? Wood : Sage;
            }
            RefreshExhibitionRoster();
            exhibitionScroll.ScrollToTop();
        }

        private void RefreshExhibitionRoster()
        {
            exhibitionRosterRevision = state.HabitatRevision;
            TeamExhibition exhibition = TeamExhibition.Classes[exhibitionClass];
            exhibitionRoster = state.Roster.Where(entry => entry.Species == exhibition.Species).ToArray();
            for (int i = 0; i < exhibition.Rings.Count; i++)
            {
                if (!state.CanEnterExhibition(exhibition, exhibitionTeam[i], exhibition.Rings[i].Trait))
                    exhibitionTeam[i] = null;
            }

            for (int i = exhibitionRows.Count; i < exhibitionRoster.Length; i++)
            {
                int index = i;
                var row = ui.Button(exhibitionScroll.content, $"exhibition.entrant.{i}",
                    new Rect(5, 5 + i * ExhibitionRowHeight, 655, ExhibitionRowHeight - 5), Paper,
                    () => AssignExhibitionEntrant(index));
                exhibitionRows.Add((row, Portrait(ui, row.transform, new Rect(8, 3, 60, 60)),
                    ui.Label(row.transform, "", new Rect(82, 5, 559, 29), 22, Wood, bold: true),
                    ui.Label(row.transform, "", new Rect(82, 34, 559, 27), 18, Sage)));
            }

            for (int i = 0; i < exhibitionRows.Count; i++)
            {
                var row = exhibitionRows[i];
                bool present = i < exhibitionRoster.Length;
                row.Button.gameObject.SetActive(present);
                if (!present)
                    continue;

                CreatureArchiveEntry entry = exhibitionRoster[i];
                SetPicture(row.Portrait, HuntThumbnail(entry));
                row.Grades.text = string.Join("     ", exhibition.Rings.Select(ring =>
                    $"{ExhibitionTraitLabel(ring.Trait)} " + (entry.Genotype.IsTraitActive(ring.Trait)
                        ? entry.ExhibitionGrade(ring.Trait).ToString() : "—")));
            }
            exhibitionScroll.content.sizeDelta = new Vector2(665, Mathf.Max(341, 5 + exhibitionRoster.Length * ExhibitionRowHeight));
            RefreshExhibitionSelection();
        }

        private void HighlightExhibitionRing(int index)
        {
            exhibitionRing = index;
            RefreshExhibitionSelection();
        }

        private void AssignExhibitionEntrant(int index)
        {
            TeamExhibition exhibition = TeamExhibition.Classes[exhibitionClass];
            if (index >= exhibitionRoster.Length ||
                !state.CanEnterExhibition(exhibition, exhibitionRoster[index], exhibition.Rings[exhibitionRing].Trait))
                return;

            CreatureArchiveEntry entrant = exhibitionRoster[index];
            int previous = Array.IndexOf(exhibitionTeam, entrant);
            if (previous == exhibitionRing)
                exhibitionTeam[exhibitionRing] = null;
            else
            {
                CreatureArchiveEntry displaced = exhibitionTeam[exhibitionRing];
                exhibitionTeam[exhibitionRing] = entrant;
                if (previous >= 0)
                {
                    exhibitionTeam[previous] = state.CanEnterExhibition(exhibition, displaced, exhibition.Rings[previous].Trait)
                        ? displaced : null;
                }
                int emptyRing = Array.IndexOf(exhibitionTeam, null, 0, exhibition.Rings.Count);
                if (emptyRing >= 0)
                    exhibitionRing = emptyRing;
            }
            RefreshExhibitionSelection();
        }

        private void RefreshExhibitionSelection()
        {
            TeamExhibition exhibition = TeamExhibition.Classes[exhibitionClass];
            for (int i = 0; i < exhibitionRingButtons.Length; i++)
            {
                var card = exhibitionRingButtons[i];
                card.Button.gameObject.SetActive(i < exhibition.Rings.Count);
                if (i >= exhibition.Rings.Count)
                    continue;

                var ring = exhibition.Rings[i];
                CreatureArchiveEntry entrant = exhibitionTeam[i];
                card.Button.image.color = i == exhibitionRing ? Chosen : Linen;
                card.Title.text = ExhibitionTraitLabel(ring.Trait);
                card.Rival.text = $"Соперник {ring.Grade}";
                card.Entrant.text = entrant == null ? "Выберите участника"
                    : $"{entrant.Name} · {entrant.ExhibitionGrade(ring.Trait)}";
            }

            for (int i = 0; i < exhibitionRoster.Length; i++)
            {
                var row = exhibitionRows[i];
                CreatureArchiveEntry entry = exhibitionRoster[i];
                int assigned = Array.IndexOf(exhibitionTeam, entry);
                row.Button.interactable = state.CanEnterExhibition(exhibition, entry, exhibition.Rings[exhibitionRing].Trait);
                row.Button.image.color = assigned >= 0 ? Chosen : Paper;
                row.Name.text = assigned >= 0
                    ? $"{entry.Name} · {ExhibitionTraitLabel(exhibition.Rings[assigned].Trait)}" : entry.Name;
            }
            RefreshExhibitionAvailability();
        }

        private void RefreshExhibitionAvailability()
        {
            double wait = state.ExhibitionWait;
            TeamExhibition exhibition = TeamExhibition.Classes[exhibitionClass];
            var team = new ArraySegment<CreatureArchiveEntry>(exhibitionTeam, 0, exhibition.Rings.Count);
            exhibitionEnter.interactable = state.CanRunExhibition(exhibitionClass, team);
            exhibitionHint.text = wait > 0 ? $"Следующая выставка через {Timer(wait)}. Можно заранее собрать команду."
                : exhibitionRoster.Length < exhibition.Rings.Count
                    ? $"Нужно участников одного вида ({exhibition.Species.Name}): {exhibition.Rings.Count}."
                : exhibitionEnter.interactable && !team.Any(entrant => entrant.CanTrainForExhibition)
                    ? "У выбранной команды нет доступных тренировок."
                : "По одному существу на ринг. Выберите ринг слева, затем участника справа.";
        }

        private void EnterExhibition()
        {
            TeamExhibition exhibition = TeamExhibition.Classes[exhibitionClass];
            exhibitionResult = state.RunExhibition(exhibitionClass,
                new ArraySegment<CreatureArchiveEntry>(exhibitionTeam, 0, exhibition.Rings.Count));
            if (exhibitionResult == null)
            {
                RefreshExhibitionRoster();
                return;
            }

            exhibitionSaveFailed = !GameMenu.SaveActiveGame();
            if (exhibitionResult.FirstCup)
                RefreshAwardStand();
            ShowComputerPage(ComputerPage.ExhibitionResult);
            RefreshExhibitionResult();
        }

        private void RefreshExhibitionResult()
        {
            TeamExhibitionResult result = exhibitionResult;
            exhibitionTrainees = state.PendingExhibitionTrainees.ToArray();
            bool hasTraining = exhibitionTrainees.Length > 0;
            exhibitionResultTitle.text = result == null ? "Награда за выставку"
                : result.Won ? "Победа питомника" : result.Lost ? "Победа соперника" : "Ничья";
            for (int i = 0; i < exhibitionScores.Length; i++)
            {
                Text score = exhibitionScores[i];
                bool present = result != null && i < result.Rings.Count;
                score.transform.parent.gameObject.SetActive(present);
                if (!present)
                    continue;

                var ring = result.Rings[i];
                string placement = ring.Placement > 0 ? "Розетка" : ring.Placement < 0 ? "Победа соперника" : "Равные оценки";
                score.text = $"{ExhibitionTraitLabel(ring.Trait)} · {ring.Entrant.Name} {ring.Grade} / соперник {ring.RivalGrade} · {placement}";
            }
            exhibitionAwards.text = result == null ? "" : $"Гонорар · {CoinAmount(result.Coins)}" +
                (result.FirstCup ? $"     Кубок · {result.Exhibition.Title}" : "");
            exhibitionTrainingPanel.gameObject.SetActive(hasTraining);
            exhibitionTrainingPanel.anchoredPosition = new Vector2(30, result == null ? -94 : -302);
            for (int i = 0; i < exhibitionTrainingNames.Length; i++)
            {
                Text name = exhibitionTrainingNames[i];
                name.transform.parent.gameObject.SetActive(i < exhibitionTrainees.Length);
                if (i >= exhibitionTrainees.Length)
                    continue;

                CreatureArchiveEntry entry = exhibitionTrainees[i];
                name.text = entry.Name;
                int option = 0;
                for (int t = 0; t < exhibitionTrainingOptions.GetLength(1); t++)
                {
                    var (trait, label) = InspectorTraits[t];
                    Button button = exhibitionTrainingOptions[i, t];
                    button.gameObject.SetActive(entry.CanTrainExhibitionTrait(trait));
                    button.image.color = entry == exhibitionTrainee && trait == exhibitionTrainingTrait ? Wood : Sage;
                    if (button.gameObject.activeSelf)
                    {
                        button.GetComponent<RectTransform>().anchoredPosition = new Vector2(267 + option * 266, -7);
                        option++;
                        GeneGrade grade = entry.Genotype.Grades[trait];
                        button.GetComponentInChildren<Text>().text = $"{label} · {grade} → {grade + 1}";
                    }
                }
            }

            exhibitionConfirmTraining.gameObject.SetActive(hasTraining);
            exhibitionConfirmTraining.interactable = hasTraining && exhibitionTrainees.Contains(exhibitionTrainee);
            exhibitionContinue.gameObject.SetActive(!hasTraining);
            exhibitionTrainingChoice.text = exhibitionTrainingMessage.Length > 0 ? exhibitionTrainingMessage
                : exhibitionConfirmTraining.interactable
                    ? $"{exhibitionTrainee.Name} · {ExhibitionTraitLabel(exhibitionTrainingTrait)}"
                    : result?.Won == true && !hasTraining ? "У участников нет доступных тренировок." : "";
            exhibitionNotice.text = exhibitionSaveFailed ? "Не удалось записать сохранение. Попробуем снова при выходе." : "";
        }

        private void ChooseExhibitionTraining(int index, CreatureTrait trait)
        {
            if (index >= exhibitionTrainees.Length || !exhibitionTrainees[index].CanTrainExhibitionTrait(trait))
                return;

            exhibitionTrainee = exhibitionTrainees[index];
            exhibitionTrainingTrait = trait;
            RefreshExhibitionResult();
        }

        private void ConfirmExhibitionTraining()
        {
            if (state.TryClaimExhibitionTraining(exhibitionTrainee, exhibitionTrainingTrait))
            {
                exhibitionTrainingMessage = $"{exhibitionTrainee.Name} · {ExhibitionTraitLabel(exhibitionTrainingTrait)} " +
                    ExhibitionTrainingGrades(exhibitionTrainee, exhibitionTrainingTrait);
                exhibitionSaveFailed = !GameMenu.SaveActiveGame();
                exhibitionTrainee = null;
            }
            RefreshExhibitionResult();
        }

        private void LeaveExhibitions()
        {
            if (RetryExhibitionSave())
                OpenFrontDoor();
        }

        private bool RetryExhibitionSave()
        {
            if (!exhibitionSaveFailed)
                return true;

            exhibitionSaveFailed = !GameMenu.SaveActiveGame();
            if (exhibitionSaveFailed)
                RefreshExhibitionResult();
            return !exhibitionSaveFailed;
        }

        private static string ExhibitionTraitLabel(CreatureTrait trait) => InspectorTraits.First(item => item.Trait == trait).Label;
    }
}
