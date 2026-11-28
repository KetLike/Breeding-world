using System;
using System.Collections.Generic;

namespace BreedingWorld
{
    internal sealed class HuntSearch
    {
        internal static readonly HuntSearch Ordinary = new("ordinary", "Обычная охота", "Новичок",
            0, HuntGradeOdds.Natural, 100);
        internal static readonly HuntSearch Tracks = new("tracks", "По следу", "Следопыт",
            2, new HuntGradeOdds(30, 0, 0), 100);
        internal static readonly HuntSearch RareTracks = new("rare-tracks", "По редкому следу", "Знаток",
            5, new HuntGradeOdds(30, 5, 0), 115);
        internal static IReadOnlyList<HuntSearch> Options { get; } = Array.AsReadOnly(new[] { Ordinary, Tracks, RareTracks });

        internal readonly string Id, Name, Rank;
        internal readonly int RequiredCatches, SpeedPercent;
        internal readonly HuntGradeOdds Odds;
        internal bool TargetsTrait => this != Ordinary;

        private HuntSearch(string id, string name, string rank, int requiredCatches, HuntGradeOdds odds, int speedPercent)
        {
            Id = id;
            Name = name;
            Rank = rank;
            RequiredCatches = requiredCatches;
            Odds = odds;
            SpeedPercent = speedPercent;
        }

        internal static bool SupportsTrait(CreatureSpecies species, CreatureTrait trait) =>
            species != null && trait != CreatureTrait.None && trait != CreatureTrait.All &&
            Enum.IsDefined(typeof(CreatureTrait), trait) && (CreatureGenotype.TraitsFor(species) & trait) != 0;
    }
}
