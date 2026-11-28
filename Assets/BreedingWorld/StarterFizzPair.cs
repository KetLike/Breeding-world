using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BreedingWorld
{
    internal sealed class StarterFizzPair
    {
        internal const int SelectionCount = 2;
        private const string IdPrefix = "starter-";
        private static readonly CreatureTrait[] GradedTraits =
        {
            CreatureTrait.Exterior, CreatureTrait.Composure, CreatureTrait.Reaction, CreatureTrait.Accuracy
        };

        internal readonly string Title;
        internal readonly CreatureArchiveEntry First, Second;

        private StarterFizzPair(int index, string title,
            (string Name, int Fur, StarterEye Eye, StarterMouth Mouth) first,
            (string Name, int Fur, StarterEye Eye, StarterMouth Mouth) second)
        {
            Title = title;
            int firstTrait = Random.Range(0, GradedTraits.Length);
            int secondTrait = (firstTrait + Random.Range(1, GradedTraits.Length)) % GradedTraits.Length;
            First = CreateFizz(index * 2 + 1, first, second.Fur, GradedTraits[firstTrait]);
            Second = CreateFizz(index * 2 + 2, second, first.Fur, GradedTraits[secondTrait]);
        }

        internal static StarterFizzPair[] CreateChoices() => new[]
        {
            new StarterFizzPair(0, "Красный и бирюзовый",
                ("Коралл", 0xe84e4e, StarterEye.Squint, StarterMouth.Grin),
                ("Лагуна", 0x4ee8e8, StarterEye.Wide, StarterMouth.Smile)),
            new StarterFizzPair(1, "Зелёный и пурпурный",
                ("Клевер", 0x5bd85b, StarterEye.Relaxed, StarterMouth.Cat),
                ("Фуксия", 0xd85bd8, StarterEye.Slit, StarterMouth.Laugh)),
            new StarterFizzPair(2, "Синий и жёлтый",
                ("Кобальт", 0x5e5ee4, StarterEye.Slit, StarterMouth.Smirk),
                ("Лютик", 0xe4e45e, StarterEye.Wide, StarterMouth.Surprise)),
            new StarterFizzPair(3, "Чёрный и белый",
                ("Уголёк", 0x303030, StarterEye.Relaxed, StarterMouth.Neutral),
                ("Снежок", 0xf2f2f2, StarterEye.Squint, StarterMouth.Smile))
        };

        internal static bool IsStarterId(string id) => id != null && id.Length == IdPrefix.Length + 1 &&
            id.StartsWith(IdPrefix, StringComparison.Ordinal) && id[^1] is >= '1' and <= '8';

        private static CreatureArchiveEntry CreateFizz(int number,
            (string Name, int Fur, StarterEye Eye, StarterMouth Mouth) appearance, int iris, CreatureTrait bestTrait)
        {
            GeneGrade RollGrade(CreatureTrait trait) => trait == bestTrait ? GeneGrade.B
                : (GeneGrade)Random.Range((int)GeneGrade.E, (int)GeneGrade.B);

            var grades = new CreatureTraitGrades(RollGrade(CreatureTrait.Exterior), GeneGrade.E,
                RollGrade(CreatureTrait.Composure), RollGrade(CreatureTrait.Reaction), RollGrade(CreatureTrait.Accuracy),
                GeneGrade.E);
            var palette = new StarterPalette(Rgb(appearance.Fur), Rgb(iris));
            var genes = new CreatureGenotype(CreatureSpecies.Fizz, SizeGene.Medium, CreatureSex.Sexless, grades, palette);
            return new CreatureArchiveEntry($"{IdPrefix}{number}", appearance.Name, CreatureSpecies.Fizz,
                appearance.Eye, appearance.Mouth, genotype: genes);
        }

        private static Color32 Rgb(int value) => new((byte)(value >> 16), (byte)(value >> 8), (byte)value, 255);
    }
}
