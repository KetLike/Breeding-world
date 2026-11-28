using System;
using System.Collections.Generic;
using Random = UnityEngine.Random;

namespace BreedingWorld
{
    internal readonly struct HuntGradeOdds
    {
        internal static readonly HuntGradeOdds Natural = new(20, 0, 0);

        internal readonly int A, S, SS;

        internal HuntGradeOdds(int a, int s, int ss) => (A, S, SS) = (a, s, ss);

        internal string Description => $"A {A}%   ·   S {S}%   ·   SS {SS}%";

        internal GeneGrade Roll()
        {
            int roll = Random.Range(0, 100);
            if (roll < SS)
                return GeneGrade.SS;
            if (roll < SS + S)
                return GeneGrade.S;
            if (roll < SS + S + A)
                return GeneGrade.A;
            return (GeneGrade)Random.Range((int)GeneGrade.E, (int)GeneGrade.A);
        }
    }

    internal sealed class HuntBait
    {
        internal static IReadOnlyList<HuntBait> Catalogue { get; } = Array.AsReadOnly(new HuntBait[]
        {
            new("fizz.standard", CreatureSpecies.Fizz, "Обычная", 5, 1, new HuntGradeOdds(30, 15, 0)),
            new("fizz.strong", CreatureSpecies.Fizz, "Усиленная", 15, 3, new HuntGradeOdds(35, 20, 10))
        });

        internal readonly string Id, ShortName;
        internal readonly CreatureSpecies Species;
        internal readonly int Price, RequiredRating;
        internal readonly HuntGradeOdds Odds;

        private HuntBait(string id, CreatureSpecies species, string shortName, int price, int requiredRating,
            HuntGradeOdds odds)
        {
            Id = id;
            Species = species;
            ShortName = shortName;
            Price = price;
            RequiredRating = requiredRating;
            Odds = odds;
        }

        internal bool Supports(CreatureSpecies species, CreatureTrait trait) =>
            Species.Id == species?.Id && trait != CreatureTrait.None && trait != CreatureTrait.All &&
            Enum.IsDefined(typeof(CreatureTrait), trait) && (CreatureGenotype.TraitsFor(species) & trait) != 0;
    }
}
