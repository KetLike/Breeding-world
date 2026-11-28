using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BreedingWorld
{
    internal sealed partial class FizzNurseryState
    {
        internal const int StartingCageCount = 2;
        internal const int MaxCageCount = 8;
        internal const int Capacity = 6;
        internal const int MaxFizzNameLength = 20;
        private const double SupplyCapacity = Capacity * 10 * 60;
        private const double NeedLossSeconds = 10 * 60;
        private const double NeedRecoverySeconds = 60;
        private const double HappinessLossSeconds = 10 * 60;
        private const double GroupRecoverySeconds = 20 * 60;
        private const double PettingBoost = .20;
        private const double HuntCooldown = 10 * 60;
        private const string CaughtIdPrefix = "caught-";

        private static FizzNurseryState session;

        private readonly List<CreatureArchiveEntry> roster = new();
        private readonly Dictionary<CreatureArchiveEntry, int> locations = new();
        private readonly Dictionary<CreatureArchiveEntry, FizzCondition> conditions = new();
        // Each resident uses one unit of each available supply per game second.
        private readonly double[] water = new double[MaxCageCount];
        private readonly double[] food = new double[MaxCageCount];
        private readonly int[] population = new int[MaxCageCount];
        private readonly double[] fedSeconds = new double[MaxCageCount];
        private readonly double[] hydratedSeconds = new double[MaxCageCount];
        private readonly double timeOrigin;
        private double simulatedUntil;
        private double nextHuntAt;
        private string lastHuntCompanionId;

        internal static FizzNurseryState Session
        {
            get
            {
                if (session == null)
                {
                    StarterFizzPair[] choices = StarterFizzPair.CreateChoices();
                    session = CreateNew(choices[0], choices[1]);
                }
                session.Synchronize();
                return session;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => session = null;

        internal static FizzNurseryState CreateNew(StarterFizzPair first, StarterFizzPair second)
        {
            var fresh = new FizzNurseryState(Time.timeAsDouble)
            {
                StartingFizz = new[] { first.First, first.Second, second.First, second.Second },
                CurrentIncubatorLevel = IncubatorLevel.Basic
            };
            for (int i = 0; i < fresh.StartingFizz.Count; i++)
                fresh.AddResident(fresh.StartingFizz[i], i / 2);
            return fresh;
        }

        internal static void UseSession(FizzNurseryState state) => session = state;

        private FizzNurseryState(double timeOrigin) => this.timeOrigin = timeOrigin;

        private IReadOnlyList<CreatureArchiveEntry> StartingFizz { get; set; }
        internal int CageCount { get; private set; } = StartingCageCount;
        internal bool OwnsCage(int cage) => (uint)cage < (uint)CageCount;
        internal IReadOnlyList<CreatureArchiveEntry> Roster => roster;
        internal bool HasCompletedHunt { get; private set; }
        internal int SuccessfulHunts { get; private set; }
        internal HuntSearch HuntRank => HuntSearch.Options.Last(CanUseHuntSearch);
        internal double HuntCooldownRemaining => SecondsUntil(nextHuntAt);
        internal CreatureArchiveEntry PendingHuntCatch { get; private set; }

        internal bool CanUseHuntSearch(HuntSearch search) => search != null && SuccessfulHunts >= search.RequiredCatches;

        internal bool IsHuntCompanionResting(CreatureArchiveEntry entry) =>
            entry != null && roster.Count > 1 && entry.Id == lastHuntCompanionId;

        internal bool CanTakeOnHunt(CreatureArchiveEntry entry) =>
            entry != null && locations.ContainsKey(entry) && !IsHuntCompanionResting(entry);

        internal void CompleteHunt(CreatureArchiveEntry companion, CreatureOffspring? wild)
        {
            if (PendingHuntCatch != null)
                return;

            Synchronize();
            HasCompletedHunt = true;
            lastHuntCompanionId = companion.Id;
            if (!wild.HasValue)
                return;

            int number = ++creatureNumber;
            CreatureOffspring encounter = wild.Value;
            CreatureSpecies species = encounter.Genes.SpeciesDefinition;
            PendingHuntCatch = new CreatureArchiveEntry($"{CaughtIdPrefix}{number}", $"{species.Name} {number}", species,
                encounter.Eye, encounter.Mouth, genotype: encounter.Genes);
            if (SuccessfulHunts < int.MaxValue)
                SuccessfulHunts++;
            nextHuntAt = simulatedUntil + HuntCooldown;
        }

        internal bool CanPlaceHuntCatch(int cage) =>
            PendingHuntCatch != null && OwnsCage(cage) && Count(cage) < Capacity;

        internal bool TryPlaceHuntCatch(int cage)
        {
            Synchronize();
            if (!CanPlaceHuntCatch(cage))
                return false;

            AddNewResident(PendingHuntCatch, cage);
            PendingHuntCatch = null;
            HabitatRevision++;
            return true;
        }

        internal bool TryReleaseHuntCatch()
        {
            if (PendingHuntCatch == null)
                return false;

            PendingHuntCatch = null;
            return true;
        }

        internal int CageOf(CreatureArchiveEntry entry) => locations[entry];
        internal IEnumerable<CreatureArchiveEntry> Residents(int cage) => Roster.Where(entry => CageOf(entry) == cage);
        internal int Count(int cage) => population[cage];
        internal FizzCondition ConditionOf(CreatureArchiveEntry entry) => conditions[entry];
        internal double WaterLevel(int cage) => water[cage] / SupplyCapacity;
        internal double FoodLevel(int cage) => food[cage] / SupplyCapacity;

        internal static string ValidatedFizzName(string name)
        {
            name = name?.Trim();
            return string.IsNullOrEmpty(name) || name.Length > MaxFizzNameLength ||
                name.Any(character => char.IsControl(character) || character == '<' || character == '>') ? null : name;
        }

        internal bool TryRename(CreatureArchiveEntry entry, string name)
        {
            string trimmedName = ValidatedFizzName(name);
            if (trimmedName == null || entry == null || !locations.TryGetValue(entry, out int cage) || cage < 0)
                return false;

            if (entry.Name != trimmedName)
            {
                entry.Rename(trimmedName);
                HabitatRevision++;
            }
            return true;
        }

        internal void FillWater(int cage)
        {
            if (!OwnsCage(cage))
                return;

            Synchronize();
            water[cage] = SupplyCapacity;
        }

        internal int Pet(CreatureArchiveEntry entry)
        {
            Synchronize();
            var condition = conditions[entry];
            double previous = condition.Happiness;
            condition.Happiness = Math.Min(1, previous + PettingBoost);
            return (int)Math.Round((condition.Happiness - previous) * 100);
        }

        internal void Synchronize() => AdvanceTo(Time.timeAsDouble - timeOrigin);

        private void AdvanceTo(double gameTime)
        {
            double nextEvent = NextEventTime();
            while (nextEvent <= gameTime)
            {
                AdvanceConditions(nextEvent);
                HatchReadyEggs();
                HatchIncubatorEggs();
                ProcessRobotEvents();
                if (nextBreedingCheck <= nextEvent)
                {
                    nextBreedingCheck += BreedingCheckInterval;
                    CheckBreeding();
                }
                nextEvent = NextEventTime();
            }
            AdvanceConditions(gameTime);
            AdvanceBuyerListings();
        }

        private double NextEventTime() => Math.Min(Math.Min(nextBreedingCheck, NextRobotEvent()),
            Math.Min(NextNaturalHatch(), NextIncubatorHatch()));

        private void AdvanceConditions(double gameTime)
        {
            double elapsed = gameTime - simulatedUntil;
            if (elapsed <= 0)
                return;

            simulatedUntil = gameTime;
            for (int cage = 0; cage < CageCount; cage++)
            {
                fedSeconds[cage] = Consume(ref food[cage], population[cage], elapsed);
                hydratedSeconds[cage] = Consume(ref water[cage], population[cage], elapsed);
            }

            foreach (var entry in locations)
            {
                int cage = entry.Value;
                if (cage < 0)
                    continue;

                FizzCondition condition = conditions[entry.Key];
                condition.Hunger = UpdateNeed(condition.Hunger, fedSeconds[cage], elapsed);
                condition.Thirst = UpdateNeed(condition.Thirst, hydratedSeconds[cage], elapsed);
                condition.Happiness = population[cage] switch
                {
                    >= 4 => Math.Min(1, condition.Happiness + elapsed / GroupRecoverySeconds),
                    3 => condition.Happiness,
                    _ => Math.Max(0, condition.Happiness - elapsed / HappinessLossSeconds)
                };
            }
        }

        private static double Consume(ref double supply, int count, double elapsed)
        {
            if (count == 0)
                return 0;

            double suppliedTime = Math.Min(elapsed, supply / count);
            supply = Math.Max(0, supply - elapsed * count);
            return suppliedTime;
        }

        private static double UpdateNeed(double value, double suppliedTime, double elapsed) =>
            Math.Max(0, Math.Min(1, value + suppliedTime / NeedRecoverySeconds)
                - (elapsed - suppliedTime) / NeedLossSeconds);

        internal bool TryMove(CreatureArchiveEntry entry, int destination)
        {
            Synchronize();
            if (entry == null || !OwnsCage(destination) || !locations.TryGetValue(entry, out int origin) ||
                origin == destination || Count(destination) >= Capacity)
                return false;

            locations[entry] = destination;
            if (origin >= 0)
                population[origin]--;
            population[destination]++;
            HatchReadyEggs();
            return true;
        }

        private void AddResident(CreatureArchiveEntry entry, int cage)
        {
            roster.Add(entry);
            locations.Add(entry, cage);
            conditions.Add(entry, new FizzCondition());
            if (cage >= 0)
                population[cage]++;
        }
    }

    internal sealed class FizzCondition
    {
        internal double Hunger = 1;
        internal double Thirst = 1;
        internal double Happiness = 1;
        internal double BreedingAvailableAt;
        internal int LastClutchSize;
        internal bool IsHibernating => Hunger <= 0 || Thirst <= 0;
    }
}
