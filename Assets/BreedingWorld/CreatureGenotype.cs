using UnityEngine;

namespace BreedingWorld
{
    public enum GeneGrade { E, D, C, B, A, S, SS }
    public enum EarGene { Curled, Scalloped, None }
    public enum TailGene { Plume, Fan, None }
    [System.Flags]
    public enum MarkGene { None = 0, SunTuft = 1, Freckles = 2 }
    public enum SizeGene { Small, Large, Medium }
    public enum CreatureSex { Female, Male, Hermaphrodite, Sexless }
    public enum ReproductionMode { Sexual, Asexual }

    public readonly struct CreatureGenotype
    {
        private const CreatureTrait StarterTraits = CreatureTrait.Exterior | CreatureTrait.Composure
            | CreatureTrait.Reaction | CreatureTrait.Accuracy;

        public readonly EarGene Ears;
        public readonly TailGene Tail;
        public readonly MarkGene Mark;
        public readonly SizeGene Size;
        private readonly CreatureSpecies species;
        private readonly CreatureSex sex;
        public readonly CreatureTraitGrades Grades;
        public readonly StarterPalette Palette;

        public CreatureGenotype(CreatureSpecies species, EarGene ears, TailGene tail, MarkGene mark,
            SizeGene size, CreatureSex sex, CreatureTraitGrades grades, StarterPalette palette)
        {
            if ((uint)sex > (uint)CreatureSex.Sexless)
                throw new System.ArgumentOutOfRangeException(nameof(sex));

            this.species = species ?? throw new System.ArgumentNullException(nameof(species));
            this.sex = sex;
            Ears = ears;
            Tail = tail;
            Mark = mark;
            Size = size;
            Grades = grades.ForActiveTraits(TraitsFor(ears));
            Palette = palette;
        }

        public CreatureSpecies SpeciesDefinition => species ?? CreatureSpecies.Fizz;
        public string Species => SpeciesDefinition.Name;
        public CreatureSex Sex => SpeciesDefinition.FixedSex ?? sex;
        public ReproductionMode Reproduction => Sex == CreatureSex.Sexless ? ReproductionMode.Asexual : ReproductionMode.Sexual;
        public CreatureTrait ActiveTraits => TraitsFor(Ears);
        public bool IsTraitActive(CreatureTrait trait) => trait != CreatureTrait.None && (ActiveTraits & trait) == trait;

        private static CreatureTrait TraitsFor(EarGene ears) => ears switch
        {
            EarGene.Curled or EarGene.Scalloped => CreatureTrait.All,
            _ => StarterTraits
        };

        public string SizeLabel => Size switch
        {
            SizeGene.Small => "Маленький",
            SizeGene.Large => "Большой",
            _ => "Средний"
        };

        public string ShapeLabel => (Ears switch
        {
            EarGene.Curled => "Уши-завитки",
            EarGene.Scalloped => "Уши-лепестки",
            _ => "Без ушей"
        }) + " · " + (Tail switch
        {
            TailGene.Plume => "хвост-перо",
            TailGene.Fan => "хвост-веер",
            _ => "без хвоста"
        });

        public string MarkLabel => Mark switch
        {
            MarkGene.None => "Без отметин",
            MarkGene.SunTuft => "Хохолок",
            MarkGene.Freckles => "Веснушки",
            _ => "Хохолок и веснушки"
        };

        public static readonly CreatureGenotype Sun = new(CreatureSpecies.Fizz, EarGene.None,
            TailGene.None, MarkGene.None, SizeGene.Medium, CreatureSex.Sexless,
            new CreatureTraitGrades(exterior: GeneGrade.B, plasticity: GeneGrade.E, composure: GeneGrade.B,
                reaction: GeneGrade.A, accuracy: GeneGrade.SS, control: GeneGrade.E),
            new StarterPalette(new Color32(255, 218, 50, 255), new Color32(58, 224, 255, 255)));

        public static readonly CreatureGenotype Lilac = new(CreatureSpecies.Fizz, EarGene.None,
            TailGene.None, MarkGene.None, SizeGene.Medium, CreatureSex.Sexless,
            new CreatureTraitGrades(exterior: GeneGrade.A, plasticity: GeneGrade.E, composure: GeneGrade.S,
                reaction: GeneGrade.C, accuracy: GeneGrade.B, control: GeneGrade.E),
            new StarterPalette(Color.white, Color.white));

        public static bool CanCross(CreatureGenotype first, CreatureGenotype second)
        {
            if (first.SpeciesDefinition.Id != second.SpeciesDefinition.Id || first.Reproduction != second.Reproduction)
                return false;

            return first.Reproduction == ReproductionMode.Asexual
                || first.Sex == CreatureSex.Hermaphrodite || second.Sex == CreatureSex.Hermaphrodite
                || first.Sex != second.Sex;
        }

        public static CreatureGenotype[] Cross(CreatureGenotype first, CreatureGenotype second)
        {
            if (!CanCross(first, second))
                throw new System.InvalidOperationException("The creatures cannot breed together.");

            return new[]
            {
                Inherit(first.Ears, second.Tail, first.Mark | second.Mark, first, second),
                Inherit(first.Ears, first.Tail, first.Mark, first, second),
                Inherit(second.Ears, first.Tail, second.Mark, first, second),
                Inherit(second.Ears, second.Tail, first.Mark | second.Mark, first, second)
            };
        }

        private static CreatureGenotype Inherit(EarGene ears, TailGene tail,
            MarkGene mark, CreatureGenotype first, CreatureGenotype second)
        {
            CreatureTrait active = TraitsFor(ears);
            GeneGrade Pick(CreatureTrait trait)
            {
                if ((active & trait) == 0)
                    return GeneGrade.E;
                return Random.Range(0, 2) == 0 ? first.Grades[trait] : second.Grades[trait];
            }

            CreatureSpecies species = first.SpeciesDefinition;
            return new CreatureGenotype(species, ears, tail, mark, RollSize(first.Size, second.Size),
                species.FixedSex ?? RollSex(first.Reproduction),
                new CreatureTraitGrades(Pick(CreatureTrait.Exterior), Pick(CreatureTrait.Plasticity),
                    Pick(CreatureTrait.Composure), Pick(CreatureTrait.Reaction), Pick(CreatureTrait.Accuracy),
                    Pick(CreatureTrait.Control)),
                new StarterPalette(
                    StarterColorInheritance.Inherit(first.Palette.Fur, second.Palette.Fur),
                    StarterColorInheritance.Inherit(first.Palette.Iris, second.Palette.Iris)));
        }

        private static CreatureSex RollSex(ReproductionMode mode)
        {
            if (mode == ReproductionMode.Asexual)
                return CreatureSex.Sexless;

            return Random.Range(0, 100) switch
            {
                < 45 => CreatureSex.Female,
                < 90 => CreatureSex.Male,
                _ => CreatureSex.Hermaphrodite
            };
        }

        private static SizeGene RollSize(SizeGene first, SizeGene second)
        {
            int smallParents = (first == SizeGene.Small ? 1 : 0) + (second == SizeGene.Small ? 1 : 0);
            int largeParents = (first == SizeGene.Large ? 1 : 0) + (second == SizeGene.Large ? 1 : 0);
            int smallChance = smallParents switch { 0 => 10, 1 => 30, _ => 60 };
            int largeChance = largeParents switch { 0 => 5, 1 => 10, _ => 20 };
            int roll = Random.Range(0, 100);
            if (roll < smallChance)
                return SizeGene.Small;
            return roll >= 100 - largeChance ? SizeGene.Large : SizeGene.Medium;
        }
    }
}
