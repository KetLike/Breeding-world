using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static BreedingWorld.EggUi;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    internal sealed class CreatureInspectionCard
    {
        internal const int Width = 727;
        internal const int Height = 437;

        private readonly RectTransform content;
        private readonly RawImage preview;
        private readonly Text name, appearance, analysis, exhibitionHeading, exhibitionRibbons;
        private readonly Text[] grades = new Text[InspectorTraits.Length];
        private readonly Func<CreatureArchiveEntry, Texture2D> getPortrait;

        internal CreatureInspectionCard(NurseryUI ui, Transform parent, Vector2 position,
            Func<CreatureArchiveEntry, Texture2D> getPortrait)
        {
            this.getPortrait = getPortrait;
            content = Place(parent, "Данные Физза", new Rect(position.x, position.y, Width, Height));
            var frame = ui.Block(content, "Портрет Физза", new Rect(19, 18, 154, 154), Paper).rectTransform;
            preview = Portrait(ui, frame, new Rect(10, 10, 134, 134));
            name = ui.Label(content, "", new Rect(193, 13, 513, 43), 29, Wood, bold: true);
            appearance = ui.Label(content, "", new Rect(194, 58, 512, 119), 20, Wood);
            analysis = ui.Label(content, "", new Rect(20, 177, 687, 36), 18, Sage);
            exhibitionHeading = ui.Label(content, "Выставки", new Rect(20, 219, 685, 26), 19, Sage, bold: true);
            ui.Label(content, "Бои и захват", new Rect(20, 309, 685, 26), 19, Sage, bold: true);
            exhibitionRibbons = ui.Label(content, "", new Rect(20, 398, 685, 33), 18, Sage);
            for (int i = 0; i < InspectorTraits.Length; i++)
            {
                int y = i < 3 ? 252 : 342;
                var tile = ui.Block(content, InspectorTraits[i].Label, new Rect(19 + i % 3 * 232, y, 222, 54), Paper)
                    .rectTransform;
                ui.Label(tile, InspectorTraits[i].Label, new Rect(9, 0, 160, 54), 18, Wood);
                grades[i] = ui.Label(tile, "", new Rect(169, 0, 45, 54), 23, Wood, TextAnchor.MiddleCenter, true);
            }
        }

        internal void Show(CreatureArchiveEntry pet)
        {
            content.gameObject.SetActive(pet != null);
            if (pet == null)
                return;

            CreatureGenotype genes = pet.Genotype;
            SetPicture(preview, getPortrait(pet));
            name.text = pet.Name;
            string sex = genes.Sex switch
            {
                CreatureSex.Female => "Самка",
                CreatureSex.Male => "Самец",
                CreatureSex.Hermaphrodite => "Гермафродит",
                _ => "Бесполый"
            };
            string traits = pet.Analysis != null
                ? $"Размер · {genes.SizeLabel}\n" +
                    $"Шерсть · {StarterPalette.DescribeColor(genes.Palette.Fur)}\n" +
                    $"Радужка · {StarterPalette.DescribeColor(genes.Palette.Iris)}"
                : "Размер · ???\nШерсть · ???\nРадужка · ???";
            appearance.text = $"Вид · {genes.Species}      Пол · {sex}\n{traits}";
            analysis.text = pet.Analysis == null ? "Сохранённого анализа ДНК пока нет"
                : $"Анализ ДНК · {pet.Analysis.Code}";
            exhibitionHeading.text = "Выставки";
            for (int i = 0; i < InspectorTraits.Length; i++)
            {
                var (trait, label) = InspectorTraits[i];
                ShowTraitGrade(grades[i], genes, trait);
                if (pet.ExhibitionTraining == trait)
                {
                    grades[i].text = pet.ExhibitionGrade(trait).ToString();
                    exhibitionHeading.text = $"Выставки · тренировка: {label} {ExhibitionTrainingGrades(pet, trait)}";
                }
            }
            exhibitionRibbons.text = pet.ExhibitionRibbons == CreatureTrait.None ? "" : "Розетки · " +
                string.Join(", ", InspectorTraits.Where(item => (pet.ExhibitionRibbons & item.Trait) != CreatureTrait.None)
                    .Select(item => item.Label));
        }
    }
}
