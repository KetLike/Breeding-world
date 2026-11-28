using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BreedingWorld.EggUi;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    public sealed partial class FizzShopView
    {
        private static readonly Color ReleaseColor = Hex(0x814a3c);
        private readonly (Button Button, Text Label)[] huntCages = new (Button, Text)[FizzNurseryState.MaxCageCount];
        private RectTransform huntResultPage, huntReleaseConfirmation;
        private CreatureInspectionCard huntCaughtCard;
        private CanvasGroup huntResultControls;
        private Button huntPlaceCatch, huntKeepCatch;
        private Text huntCageHint, huntResultRank, huntResultNotice, huntSetupNotice;
        private int huntSelectedCage = -1;
        private bool huntResultSaveFailed;

        private void BuildHuntResult()
        {
            huntResultPage = Place(view, "Результат охоты", ViewBounds);
            var panel = Panel(ui, huntResultPage, "Результат охоты", HuntBounds);
            huntResultControls = panel.gameObject.AddComponent<CanvasGroup>();
            ui.Label(panel, "Пойманное существо", new Rect(30, 14, 742, 60), 35, Wood, bold: true);
            Action(ui, panel, "hunt.result.leave", new Rect(861, 21, 247, 48), "Выйти из охоты", LeaveHuntResult);

            var card = ui.Block(panel, "Карточка пойманного существа",
                new Rect(30, 101, CreatureInspectionCard.Width, CreatureInspectionCard.Height), Linen);
            huntCaughtCard = new CreatureInspectionCard(ui, card.transform, Vector2.zero, HuntThumbnail);

            ui.Label(panel, "Куда поселить", new Rect(782, 101, 326, 40), 25, Wood, bold: true);
            huntCageHint = ui.Label(panel, "", new Rect(782, 143, 326, 71), 19, Sage);
            for (int i = 0; i < huntCages.Length; i++)
            {
                int cage = i;
                var button = ui.Button(panel, $"hunt.result.cage.{cage + 1}",
                    new Rect(782 + i % 2 * 167, 220 + i / 2 * 64, 159, 55), Linen,
                    () => SelectHuntCage(cage));
                var colors = button.colors;
                colors.disabledColor = new Color(.82f, .82f, .82f);
                button.colors = colors;
                var label = ui.Label(button.transform, "", new Rect(4, 0, 151, 55), 19, Wood, TextAnchor.MiddleCenter);
                huntCages[i] = (button, label);
            }

            huntPlaceCatch = Action(ui, panel, "hunt.result.place", new Rect(782, 491, 326, 47),
                "Поселить", PlaceHuntCatch);
            huntResultRank = ui.Label(panel, "", new Rect(30, 553, 750, 42), 22, Wood, bold: true);
            huntResultNotice = ui.Label(panel, "", new Rect(30, 603, 750, 55), 20, Sage);
            var release = Action(ui, panel, "hunt.result.release", new Rect(861, 608, 247, 50),
                "Отпустить", OpenHuntReleaseConfirmation);
            release.image.color = ReleaseColor;

            huntReleaseConfirmation = Place(huntResultPage, "Подтверждение выпуска", ViewBounds);
            var confirmation = Panel(ui, huntReleaseConfirmation, "Подтверждение выпуска", new Rect(457, 337, 622, 350));
            ui.Label(confirmation, "Отпустить существо?", new Rect(27, 18, 560, 57), 31, Wood, bold: true);
            ui.Label(confirmation, "Существо вернётся на волю. Результат этой поимки будет удалён.",
                new Rect(27, 91, 560, 105), 23, Wood);
            huntKeepCatch = Action(ui, confirmation, "hunt.release.cancel", new Rect(27, 248, 250, 54),
                "Отмена", CloseHuntReleaseConfirmation);
            var confirm = Action(ui, confirmation, "hunt.release.confirm", new Rect(337, 248, 250, 54),
                "Отпустить", ReleaseHuntCatch);
            confirm.image.color = ReleaseColor;
            huntReleaseConfirmation.gameObject.SetActive(false);
        }

        private void OpenHuntResult()
        {
            ClearHuntEncounter();
            state.Synchronize();
            huntSelectedCage = -1;
            CloseHuntReleaseConfirmation();
            huntCaughtCard.Show(state.PendingHuntCatch);
            huntResultRank.text = huntRankAdvanced ? $"Новый ранг охоты · {state.HuntRank.Rank}"
                : $"Ранг охоты · {state.HuntRank.Rank}   ·   Всего поимок {state.SuccessfulHunts}";
            ShowComputerPage(ComputerPage.HuntResult);
            RefreshHuntResult();
        }

        private void RefreshHuntResult()
        {
            if (!state.CanPlaceHuntCatch(huntSelectedCage))
                huntSelectedCage = -1;

            bool hasVacancy = false;
            for (int i = 0; i < huntCages.Length; i++)
            {
                var (button, label) = huntCages[i];
                bool owned = state.OwnsCage(i);
                button.gameObject.SetActive(owned);
                if (!owned)
                    continue;

                bool available = state.CanPlaceHuntCatch(i);
                hasVacancy |= available;
                button.interactable = available;
                button.image.color = i == huntSelectedCage ? Chosen : Linen;
                label.text = $"Клетка {i + 1}\n{state.Count(i)} / {FizzNurseryState.Capacity}";
            }
            huntPlaceCatch.interactable = huntSelectedCage >= 0;
            huntCageHint.text = hasVacancy ? "Выберите клетку со свободным местом."
                : "Все клетки заполнены. Освободите место и вернитесь через «Охоту».";
            double remaining = state.HuntCooldownRemaining;
            huntResultNotice.text = huntResultSaveFailed
                ? "Не удалось записать сохранение. Существо ждёт в текущей игре."
                : remaining > 0 ? $"Следующая охота через {Timer(remaining)}" : "";
        }

        private void SelectHuntCage(int cage)
        {
            if (huntReleaseConfirmation.gameObject.activeSelf || !state.CanPlaceHuntCatch(cage))
                return;

            huntSelectedCage = cage;
            RefreshHuntResult();
        }

        private void PlaceHuntCatch()
        {
            if (huntReleaseConfirmation.gameObject.activeSelf)
                return;

            CreatureArchiveEntry caught = state.PendingHuntCatch;
            int cage = huntSelectedCage;
            if (!state.TryPlaceHuntCatch(cage))
            {
                RefreshHuntResult();
                return;
            }
            FinishHuntResult($"{caught.Name} в клетке {cage + 1}.");
        }

        private void OpenHuntReleaseConfirmation()
        {
            if (state.PendingHuntCatch == null)
                return;

            huntResultControls.interactable = false;
            huntResultControls.blocksRaycasts = false;
            huntReleaseConfirmation.gameObject.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(huntKeepCatch.gameObject);
        }

        private void CloseHuntReleaseConfirmation()
        {
            huntReleaseConfirmation.gameObject.SetActive(false);
            huntResultControls.interactable = true;
            huntResultControls.blocksRaycasts = true;
            EventSystem.current?.SetSelectedGameObject(null);
        }

        private void ReleaseHuntCatch()
        {
            if (!huntReleaseConfirmation.gameObject.activeSelf)
                return;

            CreatureArchiveEntry caught = state.PendingHuntCatch;
            if (!state.TryReleaseHuntCatch())
                return;

            CloseHuntReleaseConfirmation();
            if (huntThumbnails.Remove(caught, out Texture2D portrait))
                Destroy(portrait);
            FinishHuntResult($"{caught.Name} вернулся на волю.");
        }

        private void FinishHuntResult(string message)
        {
            bool saved = GameMenu.SaveActiveGame();
            huntCaughtCard.Show(null);
            OpenHuntSetup();
            huntSetupNotice.text = saved ? message : $"{message} Не удалось записать сохранение.";
        }

        private void LeaveHuntResult()
        {
            if (huntReleaseConfirmation.gameObject.activeSelf)
            {
                CloseHuntReleaseConfirmation();
                return;
            }
            if (huntResultSaveFailed)
                huntResultSaveFailed = !GameMenu.SaveActiveGame();
            Close();
        }
    }
}
