using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace BreedingWorld
{
    internal sealed partial class FizzNurseryState
    {
        [Serializable]
        internal sealed class Progress
        {
            public double elapsed;
            public double nextBreedingCheck;
            public int coins, foodPacks, newbornNumber, fizzCageLevel;
            public int lastAnalysisNumber;
            public CreatureSave[] creatures;
            public ResidentSave[] residents;
            public string[] heldFizz;
            public CageSave[] cages;
            public EggSave[] storedEggs;
            public IncubatorSave[] incubator;
        }

        [Serializable]
        internal sealed class CreatureSave
        {
            public string id, name;
            public string firstParent, secondParent;
            public AppearanceSave appearance;
            public int analysisNumber;
            public bool sterilized;
        }

        [Serializable]
        internal sealed class ResidentSave
        {
            public string id;
            public int cage, lastClutchSize;
            public double hunger, thirst, happiness, breedingAvailableAt;
        }

        [Serializable]
        internal sealed class CageSave
        {
            public double water, food;
            public EggSave[] eggs;
        }

        [Serializable]
        internal sealed class IncubatorSave
        {
            public int slot;
            public EggSave egg;
        }

        [Serializable]
        internal sealed class EggSave
        {
            public AppearanceSave appearance;
            public string firstParent, secondParent;
            public double time;

            internal EggSave(FizzEgg egg, double time)
            {
                appearance = new AppearanceSave(egg.Offspring.Genes, egg.Offspring.Eye, egg.Offspring.Mouth);
                firstParent = egg.FirstParent.Id;
                secondParent = egg.SecondParent.Id;
                this.time = time;
            }
        }

        [Serializable]
        internal sealed class AppearanceSave
        {
            public EarGene ears;
            public TailGene tail;
            public MarkGene mark;
            public SizeGene size;
            public CreatureSex sex;
            public StarterEye eye;
            public StarterMouth mouth;
            public Color32 fur, iris;
            public GeneGrade[] grades;

            internal AppearanceSave(CreatureGenotype genes, StarterEye eye, StarterMouth mouth)
            {
                ears = genes.Ears;
                tail = genes.Tail;
                mark = genes.Mark;
                size = genes.Size;
                sex = genes.Sex;
                this.eye = eye;
                this.mouth = mouth;
                fur = genes.Palette.Fur;
                iris = genes.Palette.Iris;
                grades = new[] { genes.Grades[CreatureTrait.Exterior], genes.Grades[CreatureTrait.Plasticity],
                    genes.Grades[CreatureTrait.Composure], genes.Grades[CreatureTrait.Reaction],
                    genes.Grades[CreatureTrait.Accuracy], genes.Grades[CreatureTrait.Control] };
            }

            internal CreatureOffspring Restore()
            {
                Require(Enum.IsDefined(typeof(EarGene), ears) && Enum.IsDefined(typeof(TailGene), tail) &&
                    (mark & ~(MarkGene.SunTuft | MarkGene.Freckles)) == MarkGene.None &&
                    Enum.IsDefined(typeof(SizeGene), size) && Enum.IsDefined(typeof(CreatureSex), sex) &&
                    Enum.IsDefined(typeof(StarterEye), eye) && Enum.IsDefined(typeof(StarterMouth), mouth) &&
                    grades?.Length == 6 && grades.All(grade => (uint)grade <= (uint)GeneGrade.SS));
                var traits = new CreatureTraitGrades(grades[0], grades[1], grades[2], grades[3], grades[4], grades[5]);
                var genes = new CreatureGenotype(CreatureSpecies.Fizz, ears, tail, mark, size, sex, traits,
                    new StarterPalette(fur, iris));
                return new CreatureOffspring(genes, eye, mouth);
            }
        }

        internal Progress Capture()
        {
            Synchronize();
            var allEggs = eggs.Take(CageCount).SelectMany(nest => nest).Concat(storedEggs)
                .Concat(incubatorSlots.Where(egg => egg != null));
            var creatures = new HashSet<CreatureArchiveEntry>();
            // A descendant or egg can be the only remaining reference to a sold parent.
            var pending = new Stack<CreatureArchiveEntry>(StartingFizz.Concat(OwnedFizz).Concat(
                allEggs.SelectMany(egg => new[] { egg.FirstParent, egg.SecondParent })));
            while (pending.TryPop(out CreatureArchiveEntry descendant))
            {
                if (!creatures.Add(descendant))
                    continue;
                if (descendant.FirstParent != null)
                    pending.Push(descendant.FirstParent);
                if (descendant.SecondParent != null)
                    pending.Push(descendant.SecondParent);
            }

            return new Progress
            {
                elapsed = simulatedUntil,
                nextBreedingCheck = nextBreedingCheck,
                coins = Coins,
                foodPacks = FoodPacks,
                newbornNumber = newbornNumber,
                lastAnalysisNumber = lastDnaAnalysisNumber,
                fizzCageLevel = (int)CageLevel,
                creatures = creatures.Select(entry => new CreatureSave
                {
                    id = entry.Id,
                    name = entry.Name,
                    firstParent = entry.FirstParent?.Id,
                    secondParent = entry.SecondParent?.Id,
                    analysisNumber = entry.Analysis?.Number ?? 0,
                    sterilized = entry.IsSterilized,
                    appearance = StartingFizz.Contains(entry) ? null
                        : new AppearanceSave(entry.Genotype, entry.Eye, entry.Mouth)
                }).ToArray(),
                residents = roster.Select(entry =>
                {
                    FizzCondition condition = conditions[entry];
                    return new ResidentSave
                    {
                        id = entry.Id,
                        cage = locations[entry],
                        hunger = condition.Hunger,
                        thirst = condition.Thirst,
                        happiness = condition.Happiness,
                        breedingAvailableAt = condition.BreedingAvailableAt,
                        lastClutchSize = condition.LastClutchSize
                    };
                }).ToArray(),
                heldFizz = heldFizz.Select(entry => entry.Id).ToArray(),
                cages = eggs.Take(CageCount).Select((nest, cage) => new CageSave
                {
                    water = water[cage],
                    food = food[cage],
                    eggs = nest.Select(egg => new EggSave(egg, egg.HatchesAt)).ToArray()
                }).ToArray(),
                storedEggs = storedEggs.Select(egg => new EggSave(egg, egg.StoredRemaining)).ToArray(),
                incubator = incubatorSlots.Select((egg, slot) => egg == null ? null : new IncubatorSave
                {
                    slot = slot,
                    egg = new EggSave(egg, egg.HatchesAt)
                }).Where(entry => entry != null).ToArray()
            };
        }

        internal static FizzNurseryState Restore(Progress saved)
        {
            Require(saved != null && InRange(saved.elapsed, 0, double.MaxValue) &&
                InRange(saved.nextBreedingCheck - saved.elapsed, 0, BreedingCheckInterval + .001) &&
                saved.nextBreedingCheck > saved.elapsed && saved.coins >= 0 && saved.foodPacks >= 0 &&
                saved.newbornNumber >= 0 && saved.lastAnalysisNumber >= 0 &&
                (uint)saved.fizzCageLevel <= (uint)FizzCageLevel.Hammock &&
                saved.creatures != null && saved.residents != null &&
                saved.heldFizz?.Length <= IncubatorHoldingCapacity &&
                saved.cages != null && saved.cages.Length <= MaxCageCount &&
                saved.storedEggs != null && saved.incubator != null);

            var restored = new FizzNurseryState(Time.timeAsDouble - saved.elapsed, populate: false)
            {
                simulatedUntil = saved.elapsed,
                nextBreedingCheck = saved.nextBreedingCheck,
                Coins = saved.coins,
                FoodPacks = saved.foodPacks,
                newbornNumber = saved.newbornNumber,
                CageCount = saved.cages.Length,
                // Saves made before upgrades already used the large bed.
                CageLevel = saved.fizzCageLevel == 0 ? FizzCageLevel.LargeBed : (FizzCageLevel)saved.fizzCageLevel
            };
            var starters = restored.StartingFizz.ToDictionary(entry => entry.Id);
            var creatures = new Dictionary<string, CreatureArchiveEntry>(StringComparer.Ordinal);
            // Build older creatures first, so parent references always point to existing entries.
            foreach (CreatureSave record in saved.creatures.OrderBy(record => BirthNumber(record?.id)))
            {
                Require(record != null && !string.IsNullOrEmpty(record.id) && ValidatedFizzName(record.name) != null &&
                    record.analysisNumber >= 0);
                bool hasParents = !string.IsNullOrEmpty(record.firstParent) || !string.IsNullOrEmpty(record.secondParent);
                if (!starters.TryGetValue(record.id, out CreatureArchiveEntry creature))
                {
                    int number = BirthNumber(record.id);
                    Require(number > 0 && number <= saved.newbornNumber && record.appearance != null);
                    CreatureArchiveEntry first = null, second = null;
                    if (hasParents)
                    {
                        Require(record.firstParent != record.secondParent &&
                            BirthNumber(record.firstParent) < number && BirthNumber(record.secondParent) < number);
                        first = FindCreature(record.firstParent);
                        second = FindCreature(record.secondParent);
                    }
                    CreatureOffspring appearance = record.appearance.Restore();
                    creature = new CreatureArchiveEntry(record.id, record.name, CreatureSpecies.Fizz,
                        appearance.Eye, appearance.Mouth, genotype: appearance.Genes,
                        firstParent: first, secondParent: second);
                }
                else
                {
                    Require(!hasParents);
                }
                creature.Rename(record.name);
                if (record.analysisNumber > 0)
                {
                    if (creature.Analysis == null)
                        creature.Analyze(record.analysisNumber);
                    else
                        Require(creature.Analysis.Number == record.analysisNumber);
                }
                if (record.sterilized)
                    creature.Sterilize();
                Require(creatures.TryAdd(record.id, creature));
            }
            Require(starters.Keys.All(creatures.ContainsKey));
            var analysisNumbers = creatures.Values.Where(entry => entry.Analysis != null)
                .Select(entry => entry.Analysis.Number).ToArray();
            Require(analysisNumbers.Distinct().Count() == analysisNumbers.Length);
            restored.lastDnaAnalysisNumber = Math.Max(saved.lastAnalysisNumber, analysisNumbers.DefaultIfEmpty().Max());

            CreatureArchiveEntry FindCreature(string id)
            {
                if (id != null && creatures.TryGetValue(id, out CreatureArchiveEntry entry))
                    return entry;
                throw new InvalidDataException("A creature referenced by this save is missing.");
            }

            foreach (ResidentSave record in saved.residents)
            {
                Require(record != null && record.cage >= -1 && record.cage < restored.CageCount &&
                    (record.cage < 0 || restored.Count(record.cage) < Capacity) &&
                    InRange(record.hunger, 0, 1) && InRange(record.thirst, 0, 1) &&
                    InRange(record.happiness, 0, 1) && InRange(record.breedingAvailableAt, 0, double.MaxValue) &&
                    record.lastClutchSize >= 0 && record.lastClutchSize <= MaxClutchSize);
                CreatureArchiveEntry entry = FindCreature(record.id);
                Require(!restored.locations.ContainsKey(entry));
                restored.AddResident(entry, record.cage);
                FizzCondition condition = restored.conditions[entry];
                condition.Hunger = record.hunger;
                condition.Thirst = record.thirst;
                condition.Happiness = record.happiness;
                condition.BreedingAvailableAt = record.breedingAvailableAt;
                condition.LastClutchSize = record.lastClutchSize;
            }

            foreach (string id in saved.heldFizz)
            {
                CreatureArchiveEntry entry = FindCreature(id);
                Require(!restored.locations.ContainsKey(entry) && !restored.heldFizz.Contains(entry));
                restored.heldFizz.Add(entry);
            }

            FizzEgg RestoreEgg(EggSave record, double rate)
            {
                Require(record?.appearance != null && InRange(record.time, 0, double.MaxValue));
                return new FizzEgg(record.appearance.Restore(), FindCreature(record.firstParent),
                    FindCreature(record.secondParent), rate == 0 ? double.PositiveInfinity : record.time,
                    incubationRate: rate == 0 ? 1 : rate, suspendedRemaining: rate == 0 ? record.time : 0);
            }

            for (int cage = 0; cage < restored.CageCount; cage++)
            {
                CageSave record = saved.cages[cage];
                Require(record?.eggs?.Length <= restored.NestCapacity && InRange(record.water, 0, SupplyCapacity) &&
                    InRange(record.food, 0, SupplyCapacity));
                restored.water[cage] = record.water;
                restored.food[cage] = record.food;
                restored.eggs[cage].AddRange(record.eggs.Select(egg => RestoreEgg(egg, 1)).OrderBy(egg => egg.HatchesAt));
            }
            restored.storedEggs.AddRange(saved.storedEggs.Select(egg => RestoreEgg(egg, 0)));
            foreach (IncubatorSave record in saved.incubator)
            {
                Require(record != null && (uint)record.slot < restored.incubatorSlots.Length && restored.incubatorSlots[record.slot] == null);
                restored.incubatorSlots[record.slot] = RestoreEgg(record.egg, 2);
            }
            return restored;
        }

        private static int BirthNumber(string id) =>
            id != null && id.StartsWith("newborn-", StringComparison.Ordinal) &&
            int.TryParse(id.AsSpan("newborn-".Length), out int number) ? number : 0;

        private static bool InRange(double value, double min, double max) => value >= min && value <= max;

        private static void Require(bool valid)
        {
            if (!valid)
                throw new InvalidDataException("Invalid nursery progress.");
        }
    }
}
