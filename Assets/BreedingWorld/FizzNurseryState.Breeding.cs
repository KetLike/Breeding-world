using System;
using System.Collections.Generic;
using System.Linq;
using Random = UnityEngine.Random;

namespace BreedingWorld
{
    internal sealed partial class FizzNurseryState
    {
        private const double BreedingCheckInterval = 60;
        private const double BreedingCooldown = 10 * 60;
        internal const double IncubationDuration = 10 * 60;
        internal const int MaxNestCapacity = 6;
        private const int MaxClutchSize = 4;

        private readonly List<FizzEgg>[] eggs = Enumerable.Range(0, MaxCageCount)
            .Select(_ => new List<FizzEgg>()).ToArray();
        private double nextBreedingCheck = BreedingCheckInterval;
        private int creatureNumber;

        internal int HabitatRevision { get; private set; }
        internal int NestCapacity => CageLevel switch
        {
            FizzCageLevel.Hammock => MaxNestCapacity,
            FizzCageLevel.LargeBed => 4,
            _ => 2
        };
        internal IReadOnlyList<FizzEgg> EggsIn(int cage) => eggs[cage];
        internal double SecondsUntil(double gameTime) => Math.Max(0, gameTime - simulatedUntil);

        private void CheckBreeding()
        {
            for (int cage = 0; cage < CageCount; cage++)
            {
                int freeSpots = NestCapacity - eggs[cage].Count;
                if (Count(cage) < 2 || freeSpots <= 0)
                    continue;

                var ready = Residents(cage)
                    .Where(entry => !entry.IsSterilized && ReadyToBreed(conditions[entry]))
                    .OrderByDescending(entry => conditions[entry].Happiness)
                    .ThenBy(_ => Random.value)
                    .ToArray();
                if (ready.Length < 2)
                    continue;

                CreatureArchiveEntry first = ready[0];
                CreatureArchiveEntry second = ready.Skip(1)
                    .FirstOrDefault(entry => CreatureGenotype.CanCross(first.Genotype, entry.Genotype));
                if (second == null)
                    continue;

                FizzCondition firstCondition = conditions[first];
                FizzCondition secondCondition = conditions[second];
                double chance = firstCondition.Happiness * secondCondition.Happiness;
                if (chance < 1 && Random.value >= chance)
                    continue;

                int count = Random.Range(1, Math.Min(freeSpots, MaxClutchSize) + 1);
                foreach (var offspring in CreatureOffspring.Inherit(first.Genotype, second.Genotype, count))
                    eggs[cage].Add(new FizzEgg(offspring, first, second, simulatedUntil + IncubationDuration));
                firstCondition.LastClutchSize = secondCondition.LastClutchSize = count;
                firstCondition.BreedingAvailableAt = secondCondition.BreedingAvailableAt = simulatedUntil + BreedingCooldown;
                HabitatRevision++;
            }
        }

        private bool ReadyToBreed(FizzCondition condition) =>
            condition.Happiness > 0 && !condition.IsHibernating && condition.BreedingAvailableAt <= simulatedUntil;

        private double NextNaturalHatch()
        {
            // Ready eggs wait for a vacancy if the nursery is full.
            if (population.Take(CageCount).All(count => count >= Capacity))
                return double.PositiveInfinity;

            double next = double.PositiveInfinity;
            for (int cage = 0; cage < CageCount; cage++)
            {
                List<FizzEgg> nest = eggs[cage];
                if (nest.Count > 0)
                    next = Math.Min(next, nest[0].HatchesAt);
            }
            return Math.Max(simulatedUntil, next);
        }

        private void HatchReadyEggs()
        {
            for (int cage = 0; cage < CageCount; cage++)
            {
                List<FizzEgg> nest = eggs[cage];
                while (nest.Count > 0 && nest[0].HatchesAt <= simulatedUntil)
                {
                    int destination = HatchDestination(cage);
                    if (destination < 0)
                        return;

                    AddNewResident(CreateNewborn(nest[0]), destination);
                    nest.RemoveAt(0);
                    HabitatRevision++;
                }
            }
        }

        private void AddNewResident(CreatureArchiveEntry entry, int cage)
        {
            AddResident(entry, cage);
            conditions[entry].BreedingAvailableAt = simulatedUntil + BreedingCooldown;
        }

        private CreatureArchiveEntry CreateNewborn(FizzEgg egg)
        {
            CreatureOffspring child = egg.Offspring;
            int number = ++creatureNumber;
            return new CreatureArchiveEntry($"newborn-{number}", $"Физз {number}",
                child.Genes.SpeciesDefinition, child.Eye, child.Mouth, genotype: child.Genes,
                firstParent: egg.FirstParent, secondParent: egg.SecondParent);
        }

        private int HatchDestination(int home)
        {
            if (OwnsCage(home) && Count(home) < Capacity)
                return home;

            int destination = -1;
            int fewest = Capacity;
            for (int cage = 0; cage < CageCount; cage++)
            {
                int count = Count(cage);
                if (count >= fewest)
                    continue;
                destination = cage;
                fewest = count;
            }
            return destination;
        }
    }

    internal sealed class FizzEgg
    {
        internal readonly CreatureOffspring Offspring;
        internal readonly string GeneCode;
        internal readonly CreatureArchiveEntry FirstParent, SecondParent;
        internal double HatchesAt { get; private set; }
        private double suspendedRemaining;
        private double incubationRate = 1;

        internal FizzEgg(CreatureOffspring offspring, CreatureArchiveEntry first, CreatureArchiveEntry second,
            double hatchesAt, double incubationRate = 1, double suspendedRemaining = 0)
        {
            Offspring = offspring;
            GeneCode = offspring.GeneCode;
            FirstParent = first;
            SecondParent = second;
            HatchesAt = hatchesAt;
            this.incubationRate = incubationRate;
            this.suspendedRemaining = suspendedRemaining;
        }

        internal string ParentNames => $"{FirstParent.Name} × {SecondParent.Name}";
        internal double StoredRemaining => suspendedRemaining;

        internal void Pause(double now)
        {
            suspendedRemaining = Math.Max(0, HatchesAt - now) * incubationRate;
            HatchesAt = double.PositiveInfinity;
        }

        internal void Resume(double now, double rate)
        {
            incubationRate = rate;
            HatchesAt = now + suspendedRemaining / rate;
        }
    }
}
