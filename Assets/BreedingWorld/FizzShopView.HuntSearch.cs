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
        private readonly List<(HuntSearch Search, Button Button, Text Label)> huntSearchButtons = new();
        private HuntSearch huntSearch = HuntSearch.Ordinary;
        private RectTransform huntSearchPanel;
        private Text huntRankTitle, huntRankDetail, huntSearchHint;
        private bool huntRankAdvanced;

        private bool NeedsHuntTrait => huntSearch.TargetsTrait || huntBait != null;
        private HuntGradeOdds CurrentHuntOdds => huntBait?.Odds ?? huntSearch.Odds;

        private void BuildHuntSearchSelection(Transform panel)
        {
            huntRankTitle = ui.Label(panel, "", new Rect(445, 16, 484, 28), 22, Wood, TextAnchor.MiddleRight, true);
            huntRankDetail = ui.Label(panel, "", new Rect(445, 44, 484, 27), 18, Sage, TextAnchor.MiddleRight);
            huntSearchPanel = Place(panel, "Способ поиска", new Rect(409, 483, 675, 106));
            ui.Label(huntSearchPanel, "Способ поиска", new Rect(0, 0, 675, 27), 21, Wood, bold: true);
            foreach (HuntSearch search in HuntSearch.Options)
            {
                var button = Action(ui, huntSearchPanel, $"hunt.search.{search.Id}",
                    new Rect(huntSearchButtons.Count * 227, 29, 219, 48), "", () => SelectHuntSearch(search), 18);
                huntSearchButtons.Add((search, button, button.GetComponentInChildren<Text>()));
            }
            huntSearchHint = ui.Label(huntSearchPanel, "", new Rect(0, 78, 675, 28), 18, Sage);
            huntSearchPanel.gameObject.SetActive(false);
        }

        private void RefreshHuntSearchSelection()
        {
            huntRankTitle.text = $"Ранг охоты · {state.HuntRank.Rank}";
            HuntSearch next = HuntSearch.Options.FirstOrDefault(search => !state.CanUseHuntSearch(search));
            huntRankDetail.text = next == null ? $"Всего поимок · {state.SuccessfulHunts}"
                : $"До ранга «{next.Rank}» · {state.SuccessfulHunts} / {next.RequiredCatches} поимок";

            huntSearchPanel.gameObject.SetActive(huntTarget != null);
            if (huntTarget == null || !state.CanUseHuntSearch(huntSearch))
                huntSearch = HuntSearch.Ordinary;

            foreach (var (search, button, label) in huntSearchButtons)
            {
                bool available = state.CanUseHuntSearch(search);
                button.interactable = available;
                button.image.color = huntSearch == search ? Sage : Wood;
                label.text = available ? search.Name : $"{search.Name}\nПосле {search.RequiredCatches} поимок";
            }
            huntSearchHint.text = huntSearch.SpeedPercent > 100
                ? $"Дикий физз двигается на {huntSearch.SpeedPercent - 100}% быстрее."
                : huntSearch.TargetsTrait ? "Поиск по одному выбранному параметру." : "";
        }

        private void SelectHuntSearch(HuntSearch search)
        {
            if (huntTarget == null || !state.CanUseHuntSearch(search))
                return;

            huntSearch = search;
            UpdateHuntSelection();
        }
    }
}
