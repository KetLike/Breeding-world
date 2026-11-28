using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    public sealed partial class GameMenu
    {
        private readonly List<Texture2D> starterPortraits = new();

        private Button BuildStarterSelection(Transform root)
        {
            const int width = 1088;
            RectTransform panel = CenteredPanel(root, "Стартовые физзы", width, 672);
            ui.Label(panel, "Выберите любые две пары. Все физзы среднего размера, без анализа ДНК.",
                new Rect(24, 67, width - 48, 32), 19, Muted);
            Text count = ui.Label(panel, "", new Rect(24, 566, 588, 32), 22, Cream, bold: true);
            AddNotice(panel, 628, 604);
            AddButton(panel, "Назад", new Rect(628, 599, 176, 48), Back, Recess, 18);
            Button start = AddButton(panel, "Начать игру", new Rect(820, 599, 244, 48), StartNewGame, Selected, 21);

            var options = new (Button Button, Text Status)[starterPairs.Length];
            var template = new StarterSpriteTemplate();
            for (int i = 0; i < starterPairs.Length; i++)
            {
                int index = i;
                StarterFizzPair pair = starterPairs[i];
                var bounds = new Rect(24 + i % 2 * 528, 111 + i / 2 * 232, 512, 216);
                Button option = ui.Button(panel, pair.Title, bounds, Recess, () => TogglePair(index));
                controls.Add(option);
                ui.Label(option.transform, pair.Title, new Rect(15, 8, 317, 32), 21, Cream, bold: true);
                Text status = ui.Label(option.transform, "", new Rect(332, 8, 165, 32), 17, Muted,
                    TextAnchor.MiddleRight, bold: true);
                BuildStarterPreview(option.transform, template, pair.First, 14);
                BuildStarterPreview(option.transform, template, pair.Second, 264);
                options[i] = (option, status);
            }

            RefreshSelection();
            return options[0].Button;

            void TogglePair(int index)
            {
                if (!selectedStarterPairs.Remove(index) && selectedStarterPairs.Count < StarterFizzPair.SelectionCount)
                    selectedStarterPairs.Add(index);
                RefreshSelection();
                SetNavigation(null);
            }

            void RefreshSelection()
            {
                bool ready = selectedStarterPairs.Count == StarterFizzPair.SelectionCount;
                count.text = $"Выбрано пар · {selectedStarterPairs.Count} из {StarterFizzPair.SelectionCount}";
                start.interactable = ready;
                for (int i = 0; i < options.Length; i++)
                {
                    var (button, status) = options[i];
                    bool selected = selectedStarterPairs.Contains(i);
                    button.interactable = selected || !ready;
                    button.image.color = selected ? Selected : Recess;
                    status.text = selected ? "Выбрана" : ready ? "" : "Выбрать";
                    status.color = selected ? Mint : Muted;
                }
            }
        }

        private void BuildStarterPreview(Transform parent, StarterSpriteTemplate template, CreatureArchiveEntry fizz, float x)
        {
            var tile = ui.Block(parent, fizz.Name, new Rect(x, 46, 234, 156), Ink).rectTransform;
            ui.Label(tile, fizz.Name, new Rect(12, 8, 210, 29), 19, Cream, bold: true);
            ui.Block(tile, "Фон портрета", new Rect(8, 40, 89, 105), Panel);
            var portrait = EggUi.Portrait(ui, tile, new Rect(8, 45, 89, 89));
            Texture2D texture = template.CreateThumbnail(fizz.PortraitPalette, fizz.Eye, fizz.Mouth);
            starterPortraits.Add(texture);
            SetPicture(portrait, texture);

            int y = 41;
            foreach (var (trait, label) in InspectorTraits)
            {
                if (!fizz.Genotype.IsTraitActive(trait))
                    continue;

                ui.Label(tile, label, new Rect(100, y, 114, 24), 14, Muted);
                ui.Label(tile, EggUi.TraitGradeLabel(fizz.Genotype, trait), new Rect(214, y, 17, 24),
                    15, Cream, TextAnchor.MiddleCenter, bold: true);
                y += 25;
            }
        }

        private void ReleaseStarterSelection()
        {
            foreach (Texture2D portrait in starterPortraits)
                Destroy(portrait);
            starterPortraits.Clear();
            starterPairs = null;
            selectedStarterPairs.Clear();
        }
    }
}
