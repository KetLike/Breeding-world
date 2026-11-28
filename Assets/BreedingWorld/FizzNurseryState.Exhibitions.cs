using System;
using System.Collections.Generic;
using System.Linq;

namespace BreedingWorld
{
    internal sealed class TeamExhibition
    {
        internal const CreatureTrait Traits = CreatureTrait.Exterior | CreatureTrait.Plasticity | CreatureTrait.Composure;

        internal static readonly IReadOnlyList<TeamExhibition> Classes = Array.AsReadOnly(new[]
        {
            new TeamExhibition(CreatureSpecies.Fizz, "Городская", "Клеверный двор",
                (CreatureTrait.Exterior, GeneGrade.E), (CreatureTrait.Composure, GeneGrade.E)),
            new TeamExhibition(CreatureSpecies.Fizz, "Региональная", "Ореховая роща",
                (CreatureTrait.Exterior, GeneGrade.C), (CreatureTrait.Composure, GeneGrade.B)),
            new TeamExhibition(CreatureSpecies.Fizz, "Чемпионат", "Северный сад",
                (CreatureTrait.Exterior, GeneGrade.A), (CreatureTrait.Composure, GeneGrade.S))
        });

        internal readonly string Title, Rival;
        internal readonly CreatureSpecies Species;
        internal readonly IReadOnlyList<(CreatureTrait Trait, GeneGrade Grade)> Rings;

        private TeamExhibition(CreatureSpecies species, string title, string rival,
            params (CreatureTrait, GeneGrade)[] rings)
        {
            Species = species;
            Title = title;
            Rival = rival;
            Rings = Array.AsReadOnly(rings);
        }

        internal static bool IsExhibitionTrait(CreatureTrait trait) =>
            trait is CreatureTrait.Exterior or CreatureTrait.Plasticity or CreatureTrait.Composure;
    }

    internal sealed class TeamExhibitionResult
    {
        internal readonly struct Ring
        {
            internal readonly CreatureArchiveEntry Entrant;
            internal readonly CreatureTrait Trait;
            internal readonly GeneGrade Grade, RivalGrade;
            internal int Placement => Grade.CompareTo(RivalGrade);

            internal Ring(CreatureArchiveEntry entrant, CreatureTrait trait, GeneGrade grade, GeneGrade rivalGrade) =>
                (Entrant, Trait, Grade, RivalGrade) = (entrant, trait, grade, rivalGrade);
        }

        internal readonly TeamExhibition Exhibition;
        internal readonly IReadOnlyList<Ring> Rings;
        internal readonly int Coins, Wins, Losses;
        internal readonly bool FirstCup;
        internal bool Won => Wins > Rings.Count / 2;
        internal bool Lost => Losses > Rings.Count / 2;

        internal TeamExhibitionResult(TeamExhibition exhibition, Ring[] rings, int coins, bool unclaimedCup)
        {
            Exhibition = exhibition;
            Rings = Array.AsReadOnly(rings);
            Coins = coins;
            Wins = rings.Count(ring => ring.Placement > 0);
            Losses = rings.Count(ring => ring.Placement < 0);
            FirstCup = unclaimedCup && Won;
        }
    }

    internal sealed partial class FizzNurseryState
    {
        private const double ExhibitionInterval = 5 * 60;
        private const int ExhibitionAppearanceFee = 2;

        private readonly List<string[]> exhibitionCups = new();
        private string[] pendingExhibitionTraining = Array.Empty<string>();
        private double nextExhibitionAt;

        internal int UnlockedExhibitionClass => Math.Min(exhibitionCups.Count, TeamExhibition.Classes.Count - 1);
        internal double ExhibitionWait => SecondsUntil(nextExhibitionAt);
        internal IReadOnlyList<string> ExhibitionCupTeam(int index) =>
            (uint)index < (uint)exhibitionCups.Count ? exhibitionCups[index] : Array.Empty<string>();
        internal bool HasExhibitionCup(int index) => (uint)index < (uint)exhibitionCups.Count;

        internal IEnumerable<CreatureArchiveEntry> PendingExhibitionTrainees => pendingExhibitionTraining.Length == 0
            ? Enumerable.Empty<CreatureArchiveEntry>()
            : OwnedFizz.Where(entry => pendingExhibitionTraining.Contains(entry.Id) && entry.CanTrainForExhibition);

        internal bool CanEnterExhibition(TeamExhibition exhibition, CreatureArchiveEntry entry, CreatureTrait trait) =>
            entry != null && locations.ContainsKey(entry) && entry.Species == exhibition.Species &&
            entry.Genotype.IsTraitActive(trait);

        internal bool CanRunExhibition(int index, IReadOnlyList<CreatureArchiveEntry> team)
        {
            if ((uint)index > (uint)UnlockedExhibitionClass || ExhibitionWait > 0 || PendingExhibitionTrainees.Any())
                return false;

            TeamExhibition exhibition = TeamExhibition.Classes[index];
            return team.Count == exhibition.Rings.Count && team.Distinct().Count() == team.Count &&
                exhibition.Rings.Select((ring, i) => CanEnterExhibition(exhibition, team[i], ring.Trait)).All(valid => valid);
        }

        internal TeamExhibitionResult RunExhibition(int index, IReadOnlyList<CreatureArchiveEntry> team)
        {
            Synchronize();
            if (!CanRunExhibition(index, team))
                return null;

            TeamExhibition exhibition = TeamExhibition.Classes[index];
            var rings = exhibition.Rings.Select((ring, i) => new TeamExhibitionResult.Ring(
                team[i], ring.Trait, team[i].ExhibitionGrade(ring.Trait), ring.Grade)).ToArray();
            int payout = Math.Min(ExhibitionAppearanceFee, int.MaxValue - Coins);
            var result = new TeamExhibitionResult(exhibition, rings, payout, index == exhibitionCups.Count);

            foreach (var ring in rings.Where(ring => ring.Placement > 0))
                ring.Entrant.AwardExhibitionRibbon(ring.Trait);
            if (result.FirstCup)
            {
                exhibitionCups.Add(team.Select(entry => entry.Name).ToArray());
                DisplayNewExhibitionCup(index);
            }
            pendingExhibitionTraining = result.Won
                ? team.Where(entry => entry.CanTrainForExhibition).Select(entry => entry.Id).ToArray()
                : Array.Empty<string>();
            Coins += payout;
            nextExhibitionAt = simulatedUntil + ExhibitionInterval;
            HabitatRevision++;
            return result;
        }

        internal bool TryClaimExhibitionTraining(CreatureArchiveEntry entry, CreatureTrait trait)
        {
            if (!OwnsFizz(entry) || !pendingExhibitionTraining.Contains(entry.Id) || !entry.TryTrainForExhibition(trait))
                return false;

            pendingExhibitionTraining = Array.Empty<string>();
            HabitatRevision++;
            return true;
        }
    }
}
