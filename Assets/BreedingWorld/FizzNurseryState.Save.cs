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
            public int incubatorLevel;
            public bool hasGenoscope;
            public bool hasCompletedHunt;
            public int successfulHunts;
            public double nextHuntAt;
            public string lastHuntCompanionId;
            public string pendingHuntCatchId;
            public HuntBaitSave[] huntBaits;
            public double nextExhibitionAt;
            public ExhibitionCupSave[] exhibitionCups;
            public int[] awardStandCups;
            public string[] pendingExhibitionTraining;
            public CreatureSave[] creatures;
            public ResidentSave[] residents;
            public string[] heldFizz;
            public CageSave[] cages;
            public EggSave[] storedEggs;
            public IncubatorSave[] incubator;
            public RobotSave[] robots;
            public int nurseryRating; // Legacy rating awarded one point per sale.
            public int nurseryRatingPoints;
            public BuyerListing[] buyerListings;
            public double nextBuyerRefreshAt;
        }

        [Serializable]
        internal sealed class HuntBaitSave
        {
            public string id;
            public int count;
        }

        [Serializable]
        internal sealed class ExhibitionCupSave
        {
            public string[] team;
        }

        [Serializable]
        internal sealed class CreatureSave
        {
            public string id, name;
            public string firstParent, secondParent;
            public AppearanceSave appearance;
            public int analysisNumber;
            public bool sterilized;
            public CreatureTrait exhibitionTraining, exhibitionRibbons;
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
        internal sealed class RobotSave
        {
            public int slot, level, tasks;
            public bool rented;
            public double nextRentAt, nextPetAt;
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
            public SizeGene size;
            public CreatureSex sex;
            public StarterEye eye;
            public StarterMouth mouth;
            public Color32 fur, iris;
            public GeneGrade[] grades;

            internal AppearanceSave(CreatureGenotype genes, StarterEye eye, StarterMouth mouth)
            {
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
                Require(Enum.IsDefined(typeof(SizeGene), size) && Enum.IsDefined(typeof(CreatureSex), sex) &&
                    Enum.IsDefined(typeof(StarterEye), eye) && Enum.IsDefined(typeof(StarterMouth), mouth) &&
                    grades?.Length == 6 && grades.All(grade => (uint)grade <= (uint)GeneGrade.SS));
                var traits = new CreatureTraitGrades(grades[0], grades[1], grades[2], grades[3], grades[4], grades[5]);
                var genes = new CreatureGenotype(CreatureSpecies.Fizz, size, sex, traits,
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
            if (PendingHuntCatch != null)
                pending.Push(PendingHuntCatch);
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
                newbornNumber = creatureNumber,
                hasCompletedHunt = HasCompletedHunt,
                successfulHunts = SuccessfulHunts,
                nextHuntAt = nextHuntAt,
                lastHuntCompanionId = lastHuntCompanionId,
                pendingHuntCatchId = PendingHuntCatch?.Id,
                huntBaits = HuntBait.Catalogue.Where(huntBaitStock.ContainsKey)
                    .Select(bait => new HuntBaitSave { id = bait.Id, count = huntBaitStock[bait] }).ToArray(),
                nextExhibitionAt = nextExhibitionAt,
                exhibitionCups = exhibitionCups.Select(team => new ExhibitionCupSave { team = team.ToArray() }).ToArray(),
                awardStandCups = awardStandCups.ToArray(),
                pendingExhibitionTraining = PendingExhibitionTrainees.Select(entry => entry.Id).ToArray(),
                lastAnalysisNumber = lastDnaAnalysisNumber,
                incubatorLevel = (int)CurrentIncubatorLevel,
                hasGenoscope = HasGenoscope,
                fizzCageLevel = (int)CageLevel,
                nurseryRatingPoints = NurseryRatingPoints,
                buyerListings = buyerListings?.ToArray(),
                nextBuyerRefreshAt = nextBuyerRefreshAt,
                creatures = creatures.Select(entry => new CreatureSave
                {
                    id = entry.Id,
                    name = entry.Name,
                    firstParent = entry.FirstParent?.Id,
                    secondParent = entry.SecondParent?.Id,
                    analysisNumber = entry.Analysis?.Number ?? 0,
                    sterilized = entry.IsSterilized,
                    exhibitionTraining = entry.ExhibitionTraining,
                    exhibitionRibbons = entry.ExhibitionRibbons,
                    appearance = StartingFizz.Contains(entry) && !StarterFizzPair.IsStarterId(entry.Id) ? null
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
                robots = robots.Where(robot => robot != null).Select(robot => new RobotSave
                {
                    slot = robot.Slot,
                    level = robot.Level,
                    tasks = (int)robot.Tasks,
                    rented = robot.Rented,
                    nextRentAt = robot.NextRentAt,
                    nextPetAt = robot.NextPetAt
                }).ToArray(),
                incubator = incubatorSlots.Select((egg, slot) => egg == null ? null : new IncubatorSave
                {
                    slot = slot,
                    egg = new EggSave(egg, egg.HatchesAt)
                }).Where(entry => entry != null).ToArray()
            };
        }

        internal static FizzNurseryState Restore(Progress saved)
        {
            Require(saved != null && saved.successfulHunts >= 0 && InRange(saved.elapsed, 0, double.MaxValue) &&
                InRange(saved.nextHuntAt, 0, saved.elapsed + HuntCooldown) &&
                InRange(saved.nextExhibitionAt, 0, saved.elapsed + ExhibitionInterval) &&
                InRange(saved.nextBreedingCheck - saved.elapsed, 0, BreedingCheckInterval + .001) &&
                saved.nextBreedingCheck > saved.elapsed && saved.coins >= 0 && saved.foodPacks >= 0 &&
                saved.newbornNumber >= 0 && saved.lastAnalysisNumber >= 0 &&
                saved.nurseryRating >= 0 && saved.nurseryRatingPoints >= 0 &&
                (saved.nurseryRating == 0 || saved.nurseryRatingPoints == 0) &&
                (uint)saved.incubatorLevel <= (uint)IncubatorLevel.Preview &&
                (uint)saved.fizzCageLevel <= (uint)FizzCageLevel.Hammock &&
                saved.creatures != null && saved.residents != null &&
                saved.heldFizz?.Length <= IncubatorHoldingCapacity &&
                saved.cages != null && saved.cages.Length <= MaxCageCount &&
                saved.storedEggs != null && saved.incubator != null);

            var restored = new FizzNurseryState(Time.timeAsDouble - saved.elapsed)
            {
                simulatedUntil = saved.elapsed,
                nextBreedingCheck = saved.nextBreedingCheck,
                Coins = saved.coins,
                FoodPacks = saved.foodPacks,
                NurseryRatingPoints = saved.nurseryRating > 0
                    ? MigrateLegacyRating(saved.nurseryRating) : saved.nurseryRatingPoints,
                creatureNumber = saved.newbornNumber,
                HasCompletedHunt = saved.hasCompletedHunt,
                SuccessfulHunts = saved.successfulHunts,
                nextHuntAt = saved.nextHuntAt,
                nextExhibitionAt = saved.nextExhibitionAt,
                lastHuntCompanionId = saved.lastHuntCompanionId,
                CageCount = saved.cages.Length,
                // Old saves already had both instruments and the full incubator.
                CurrentIncubatorLevel = saved.incubatorLevel == 0 ? IncubatorLevel.Preview : (IncubatorLevel)saved.incubatorLevel,
                HasGenoscope = saved.incubatorLevel == 0 || saved.hasGenoscope,
                // Saves made before upgrades already used the large bed.
                CageLevel = saved.fizzCageLevel == 0 ? FizzCageLevel.LargeBed : (FizzCageLevel)saved.fizzCageLevel
            };
            Require(restored.HasIncubator || !restored.HasGenoscope && saved.heldFizz.Length == 0);
            var legacyStarters = CreatureArchive.Creatures.Where(entry => entry.Species == CreatureSpecies.Fizz)
                .ToDictionary(entry => entry.Id, StringComparer.Ordinal);
            var starters = new List<CreatureArchiveEntry>();
            var creatures = new Dictionary<string, CreatureArchiveEntry>(StringComparer.Ordinal);
            // Build older creatures first, so parent references always point to existing entries.
            foreach (CreatureSave record in saved.creatures.OrderBy(record => CreatureNumber(record?.id)))
            {
                Require(record != null && !string.IsNullOrEmpty(record.id) && ValidatedFizzName(record.name) != null &&
                    record.analysisNumber >= 0);
                bool hasParents = !string.IsNullOrEmpty(record.firstParent) || !string.IsNullOrEmpty(record.secondParent);
                int number = CreatureNumber(record.id);
                CreatureArchiveEntry creature;
                if (legacyStarters.TryGetValue(record.id, out CreatureArchiveEntry template))
                {
                    Require(!hasParents);
                    creature = new CreatureArchiveEntry(template.Id, record.name, template.Species, template.Eye,
                        template.Mouth, template.Analysis, template.Genotype);
                }
                else
                {
                    bool isStarter = StarterFizzPair.IsStarterId(record.id);
                    Require(record.appearance != null &&
                        (isStarter ? !hasParents : number > 0 && number <= saved.newbornNumber));
                    Require(!hasParents || !record.id.StartsWith(CaughtIdPrefix, StringComparison.Ordinal));
                    CreatureArchiveEntry first = null, second = null;
                    if (hasParents)
                    {
                        Require(record.firstParent != record.secondParent &&
                            CreatureNumber(record.firstParent) < number && CreatureNumber(record.secondParent) < number);
                        first = FindCreature(record.firstParent);
                        second = FindCreature(record.secondParent);
                    }
                    CreatureOffspring appearance = record.appearance.Restore();
                    creature = new CreatureArchiveEntry(record.id, record.name, CreatureSpecies.Fizz,
                        appearance.Eye, appearance.Mouth, genotype: appearance.Genes,
                        firstParent: first, secondParent: second);
                }
                if (record.analysisNumber > 0)
                {
                    if (creature.Analysis == null)
                        creature.Analyze(record.analysisNumber);
                    else
                        Require(creature.Analysis.Number == record.analysisNumber);
                }
                if (record.sterilized)
                    creature.Sterilize();
                if (record.exhibitionTraining != CreatureTrait.None)
                    Require(creature.TryTrainForExhibition(record.exhibitionTraining));
                CreatureTrait allowedRibbons = TeamExhibition.Traits & creature.Genotype.ActiveTraits;
                Require((record.exhibitionRibbons & ~allowedRibbons) == CreatureTrait.None);
                creature.AwardExhibitionRibbon(record.exhibitionRibbons);
                Require(creatures.TryAdd(record.id, creature));
                if (number == 0)
                    starters.Add(creature);
            }
            if (starters.Count == legacyStarters.Count && legacyStarters.Keys.All(creatures.ContainsKey))
            {
                restored.StartingFizz = legacyStarters.Keys.Select(FindCreature).ToArray();
            }
            else
            {
                Require(starters.Count == StarterFizzPair.SelectionCount * 2 &&
                    starters.All(entry => StarterFizzPair.IsStarterId(entry.Id)));
                restored.StartingFizz = starters;
            }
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
            ExhibitionCupSave[] cups = saved.exhibitionCups ?? Array.Empty<ExhibitionCupSave>();
            Require(cups.Length <= TeamExhibition.Classes.Count);
            for (int i = 0; i < cups.Length; i++)
            {
                string[] team = cups[i]?.team;
                Require(team?.Length == TeamExhibition.Classes[i].Rings.Count &&
                    team.All(name => ValidatedFizzName(name) == name && name != null));
                restored.exhibitionCups.Add(team.ToArray());
            }
            restored.RestoreAwardStand(saved.awardStandCups);
            string[] trainees = saved.pendingExhibitionTraining ?? Array.Empty<string>();
            Require(trainees.Length <= TeamExhibition.Classes.Max(exhibition => exhibition.Rings.Count) &&
                trainees.Length == trainees.Distinct().Count());
            foreach (string id in trainees)
            {
                CreatureArchiveEntry trainee = FindCreature(id);
                Require(restored.OwnsFizz(trainee) && trainee.CanTrainForExhibition);
            }
            restored.pendingExhibitionTraining = trainees.ToArray();
            if (!string.IsNullOrEmpty(saved.pendingHuntCatchId))
            {
                CreatureArchiveEntry caught = FindCreature(saved.pendingHuntCatchId);
                Require(restored.HasCompletedHunt && caught.Id.StartsWith(CaughtIdPrefix, StringComparison.Ordinal) &&
                    !restored.OwnsFizz(caught) && caught.Analysis == null && !caught.IsSterilized);
                restored.PendingHuntCatch = caught;
            }
            // Older saves tracked individual captures and the most recent cooldown.
            if (restored.SuccessfulHunts == 0)
            {
                int knownCaptures = creatures.Keys.Count(id => id.StartsWith(CaughtIdPrefix, StringComparison.Ordinal));
                restored.SuccessfulHunts = Math.Max(knownCaptures, saved.nextHuntAt > 0 ? 1 : 0);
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
                Require(record != null && (uint)record.slot < (uint)restored.AvailableIncubatorSlots &&
                    restored.incubatorSlots[record.slot] == null);
                restored.incubatorSlots[record.slot] = RestoreEgg(record.egg, 2);
            }

            foreach (RobotSave record in saved.robots ?? Array.Empty<RobotSave>())
            {
                Require(record != null && (uint)record.slot < MaxRobotCount && restored.robots[record.slot] == null &&
                    record.level is 1 or 2 && (uint)record.tasks <= (uint)RobotTask.All);
                var tasks = (RobotTask)record.tasks;
                Require(RobotTaskCount(tasks) <= record.level &&
                    (record.rented ? InRange(record.nextRentAt - saved.elapsed, 0, RobotRentInterval + .001) : record.nextRentAt == 0) &&
                    ((tasks & RobotTask.Pet) != 0 ? InRange(record.nextPetAt - saved.elapsed, 0, RobotPetInterval + .001) : record.nextPetAt == 0));
                restored.robots[record.slot] = new HelperRobot(record.slot, record.level, record.rented)
                {
                    Tasks = tasks,
                    NextRentAt = record.nextRentAt,
                    NextPetAt = record.nextPetAt
                };
            }
            if (saved.nextBuyerRefreshAt != 0 || saved.buyerListings?.Length > 0)
            {
                var listings = saved.buyerListings ?? Array.Empty<BuyerListing>();
                int listingRating = saved.nurseryRating > 0 ? saved.nurseryRating : restored.NurseryRatingPoints;
                Require(listings.Length <= restored.BuyerListingLimit && listings.All(listing =>
                    listing != null && listing.IsValidSave(listingRating)) &&
                    listings.Select(listing => listing.BuyerName).Distinct().Count() == listings.Length &&
                    listings.Count(listing => listing.IsPinned) <= restored.BuyerPinLimit);
                Require(saved.nextBuyerRefreshAt == 0 ||
                    InRange(saved.nextBuyerRefreshAt - saved.elapsed, 0, BuyerRefreshInterval + .001) &&
                    saved.nextBuyerRefreshAt > saved.elapsed);
                restored.buyerListings = listings.Select(listing => listing.WithSupportedRequirements()).ToArray();
                restored.nextBuyerRefreshAt = saved.nextBuyerRefreshAt == 0
                    ? saved.elapsed + BuyerRefreshInterval : saved.nextBuyerRefreshAt;
            }
            else
                Require(restored.NurseryRatingPoints == 0);

            foreach (HuntBaitSave record in saved.huntBaits ?? Array.Empty<HuntBaitSave>())
            {
                HuntBait bait = HuntBait.Catalogue.FirstOrDefault(offer => offer.Id == record?.id);
                Require(bait != null && record.count > 0 && restored.huntBaitStock.TryAdd(bait, record.count));
            }
            return restored;
        }

        private static int CreatureNumber(string id)
        {
            if (id == null)
                return 0;
            string prefix = id.StartsWith(CaughtIdPrefix, StringComparison.Ordinal) ? CaughtIdPrefix : "newborn-";
            return id.StartsWith(prefix, StringComparison.Ordinal) &&
                int.TryParse(id.AsSpan(prefix.Length), out int number) ? number : 0;
        }

        private static bool InRange(double value, double min, double max) => value >= min && value <= max;

        private static void Require(bool valid)
        {
            if (!valid)
                throw new InvalidDataException("Invalid nursery progress.");
        }
    }
}
