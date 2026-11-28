using System;
using System.Collections.Generic;
using UnityEngine;

namespace BreedingWorld
{
    internal sealed class CreatureArchiveEntry
    {
        internal readonly string Id;
        internal string Name { get; private set; }
        internal readonly CreatureSpecies Species;
        internal readonly StarterEye Eye;
        internal readonly StarterMouth Mouth;
        internal DnaAnalysis Analysis { get; private set; }
        internal bool IsSterilized { get; private set; }
        internal CreatureTrait ExhibitionTraining { get; private set; }
        internal CreatureTrait ExhibitionRibbons { get; private set; }
        internal readonly CreatureGenotype Genotype;
        internal readonly CreatureArchiveEntry FirstParent, SecondParent;
        internal StarterPalette PortraitPalette => Genotype.Palette;

        internal CreatureArchiveEntry(string id, string name, CreatureSpecies species, StarterEye eye, StarterMouth mouth,
            DnaAnalysis analysis = null, CreatureGenotype? genotype = null,
            CreatureArchiveEntry firstParent = null, CreatureArchiveEntry secondParent = null)
        {
            Genotype = analysis?.Genotype ?? genotype ?? throw new ArgumentException("A creature needs a genotype.");
            if (Genotype.SpeciesDefinition.Id != species.Id)
                throw new ArgumentException("The genotype must match the creature's species.", nameof(genotype));

            Id = id;
            Name = name;
            Species = species;
            Eye = eye;
            Mouth = mouth;
            Analysis = analysis;
            FirstParent = firstParent;
            SecondParent = secondParent;
        }

        internal void Rename(string name) => Name = name;
        internal void Analyze(int number) => Analysis = new DnaAnalysis(number, Genotype);
        internal void Sterilize() => IsSterilized = true;

        internal GeneGrade ExhibitionGrade(CreatureTrait trait) =>
            ExhibitionTraining == trait && trait != CreatureTrait.None
                ? Genotype.Grades[trait] + 1 : Genotype.Grades[trait];

        internal bool CanTrainForExhibition => CanTrainExhibitionTrait(CreatureTrait.Exterior) ||
            CanTrainExhibitionTrait(CreatureTrait.Plasticity) || CanTrainExhibitionTrait(CreatureTrait.Composure);

        internal bool CanTrainExhibitionTrait(CreatureTrait trait) => ExhibitionTraining == CreatureTrait.None &&
            TeamExhibition.IsExhibitionTrait(trait) && Genotype.IsTraitActive(trait) && Genotype.Grades[trait] < GeneGrade.SS;

        internal bool TryTrainForExhibition(CreatureTrait trait)
        {
            if (!CanTrainExhibitionTrait(trait))
                return false;

            ExhibitionTraining = trait;
            return true;
        }

        internal void AwardExhibitionRibbon(CreatureTrait traits) => ExhibitionRibbons |= traits;
    }

    internal sealed class DnaAnalysis
    {
        internal readonly string Code;
        internal readonly int Number;
        internal readonly CreatureGenotype Genotype;

        internal DnaAnalysis(int number, CreatureGenotype genotype)
        {
            Number = number;
            Code = $"ДНК-{number:D3}";
            Genotype = genotype;
        }
    }

    internal static class CreatureArchive
    {
        internal static readonly CreatureArchiveEntry Sun =
            new("sun", "Солнцехвост", CreatureSpecies.Fizz, StarterEye.Relaxed, StarterMouth.Smile,
                new DnaAnalysis(1, CreatureGenotype.Sun));
        internal static readonly CreatureArchiveEntry Lilac =
            new("lilac", "Сиреневик", CreatureSpecies.Fizz, StarterEye.Squint, StarterMouth.Cat,
                new DnaAnalysis(2, CreatureGenotype.Lilac));

        internal static IReadOnlyList<CreatureArchiveEntry> Creatures { get; } = Array.AsReadOnly(new[]
        {
            Sun,
            Lilac,
            new CreatureArchiveEntry("mint", "Мята", CreatureSpecies.Fizz, StarterEye.Wide, StarterMouth.Smile,
                new DnaAnalysis(3, FizzGenes(SizeGene.Small, 0x75edb3, 0x8964ec,
                    GeneGrade.C, GeneGrade.A, GeneGrade.S, GeneGrade.B))),
            new CreatureArchiveEntry("obsidian", "Обсидиан", CreatureSpecies.Fizz, StarterEye.Slit, StarterMouth.Smirk,
                new DnaAnalysis(4, FizzGenes(SizeGene.Large, 0x404654, 0xf6a443,
                    GeneGrade.S, GeneGrade.B, GeneGrade.C, GeneGrade.A))),
            new CreatureArchiveEntry("spark", "Искра", CreatureSpecies.Fizz, StarterEye.Wide, StarterMouth.Grin,
                new DnaAnalysis(5, FizzGenes(SizeGene.Medium, 0xf26477, 0xfbe370,
                    GeneGrade.A, GeneGrade.C, GeneGrade.S, GeneGrade.C))),
            new CreatureArchiveEntry("granite", "Гранит", CreatureSpecies.Fizz, StarterEye.Relaxed, StarterMouth.Cat,
                new DnaAnalysis(6, FizzGenes(SizeGene.Large, 0x577bd0, 0xb8f68b,
                    GeneGrade.B, GeneGrade.S, GeneGrade.D, GeneGrade.A))),
            new CreatureArchiveEntry("bindweed", "Вьюнок", CreatureSpecies.Fizz, StarterEye.Squint, StarterMouth.Smile,
                new DnaAnalysis(7, FizzGenes(SizeGene.Small, 0xc959e9, 0x54deed,
                    GeneGrade.S, GeneGrade.C, GeneGrade.A, GeneGrade.S))),
            new CreatureArchiveEntry("dew", "Роса", CreatureSpecies.Fizz, StarterEye.Wide, StarterMouth.Smile,
                genotype: UnanalysedFizz(0xf0bfc9, 0x69b4b1)),
            new CreatureArchiveEntry("clover", "Клевер", CreatureSpecies.Fizz, StarterEye.Relaxed, StarterMouth.Cat,
                genotype: UnanalysedFizz(0xa6cc72, 0xb186d4))
        });

        private static CreatureGenotype UnanalysedFizz(int fur, int iris) =>
            FizzGenes(SizeGene.Medium, fur, iris, GeneGrade.E, GeneGrade.E, GeneGrade.E, GeneGrade.E);

        private static CreatureGenotype FizzGenes(SizeGene size, int fur, int iris,
            GeneGrade exterior, GeneGrade composure, GeneGrade reaction, GeneGrade accuracy)
        {
            return new CreatureGenotype(CreatureSpecies.Fizz, size, CreatureSex.Sexless,
                new CreatureTraitGrades(exterior, GeneGrade.E, composure, reaction, accuracy, GeneGrade.E),
                new StarterPalette(Rgb(fur), Rgb(iris)));
        }

        private static Color32 Rgb(int value) => new((byte)(value >> 16), (byte)(value >> 8), (byte)value, 255);
    }
}
