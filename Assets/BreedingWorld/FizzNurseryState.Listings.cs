using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BreedingWorld
{
    internal enum BuyerParameter
    {
        // Preserve the numeric IDs used in saved listings.
        Sex = 0, Size = 1, Fur = 5, Iris = 6, Eye = 7, Mouth = 8, Sterilization = 9,
        Happiness = 12, Awake = 13, Exterior = 14, Plasticity = 15, Composure = 16,
        Reaction = 17, Accuracy = 18, Control = 19
    }

    [Serializable]
    internal struct BuyerRequirement
    {
        private static readonly int[] HappinessThresholds = { 50, 70, 85, 95 };
        private static readonly string[] SexLabels = { "Самка", "Самец", "Гермафродит", "Бесполый" };
        private static readonly string[] SizeLabels = { "Маленький", "Большой", "Средний" };
        private static readonly string[] EyeLabels = { "Прищур", "Широкий", "Узкий", "Спокойный" };
        private static readonly string[] MouthLabels =
            { "Кошачий", "Улыбка", "Широкая улыбка", "Удивление", "Смех", "Грусть", "Нейтральный", "Ухмылка" };

        [SerializeField] private BuyerParameter parameter;
        [SerializeField] private int value;

        internal BuyerParameter Parameter => parameter;
        private bool IsGrade => IsGradeParameter(parameter);

        private BuyerRequirement(BuyerParameter parameter, int value) => (this.parameter, this.value) = (parameter, value);

        private static bool IsGradeParameter(BuyerParameter parameter) =>
            parameter is >= BuyerParameter.Exterior and <= BuyerParameter.Control;

        private static CreatureTrait GradeTrait(BuyerParameter parameter) =>
            (CreatureTrait)(1 << ((int)parameter - (int)BuyerParameter.Exterior));

        internal static bool CanRequest(BuyerParameter parameter, CreatureGenotype genes) => parameter switch
        {
            BuyerParameter.Sex => genes.SpeciesDefinition.Id != CreatureSpecies.Fizz.Id,
            >= BuyerParameter.Exterior and <= BuyerParameter.Control => genes.IsTraitActive(GradeTrait(parameter)),
            _ => true
        };

        internal bool CanUse(CreatureGenotype genes) => IsValid && CanRequest(parameter, genes);

        internal bool ExceedsGradeCap(GeneGrade cap) => IsGrade && value > (int)cap;

        internal BuyerRequirement WithGradeCap(GeneGrade cap) =>
            ExceedsGradeCap(cap) ? new BuyerRequirement(parameter, (int)cap) : this;

        internal static BuyerRequirement Create(BuyerParameter parameter, CreatureArchiveEntry subject)
        {
            var requirement = new BuyerRequirement(parameter, 0);
            requirement.value = parameter switch
            {
                BuyerParameter.Happiness => HappinessThresholds[Random.Range(0, HappinessThresholds.Length)],
                BuyerParameter.Awake => 1,
                _ => requirement.Read(subject, null)
            };
            return requirement;
        }

        private bool IsValid => parameter switch
        {
            BuyerParameter.Sex => (uint)value < SexLabels.Length,
            BuyerParameter.Size => (uint)value < SizeLabels.Length,
            BuyerParameter.Fur or BuyerParameter.Iris => (uint)value <= (uint)StarterPalette.ColorFamily.Lilac,
            BuyerParameter.Eye => (uint)value < EyeLabels.Length,
            BuyerParameter.Mouth => (uint)value < MouthLabels.Length,
            BuyerParameter.Sterilization => value is 0 or 1,
            BuyerParameter.Awake => value == 1,
            BuyerParameter.Happiness => HappinessThresholds.Contains(value),
            _ => IsGrade && value is >= (int)GeneGrade.E and <= (int)GeneGrade.SS
        };

        internal bool IsValidSave => IsValid || (IsGrade && value == -1) || (int)parameter is 2 or 3 or 4 or 10 or 11;

        internal string Description
        {
            get
            {
                if (IsGrade)
                {
                    string label = NurseryUI.InspectorTraits[(int)parameter - (int)BuyerParameter.Exterior].Label;
                    return $"{label} · от {(GeneGrade)value}";
                }

                return parameter switch
                {
                    BuyerParameter.Sex => $"Пол · {SexLabels[value]}",
                    BuyerParameter.Size => $"Размер · {SizeLabels[value]}",
                    BuyerParameter.Fur => $"Шерсть · {StarterPalette.ColorFamilyName((StarterPalette.ColorFamily)value)}",
                    BuyerParameter.Iris => $"Радужка · {StarterPalette.ColorFamilyName((StarterPalette.ColorFamily)value)}",
                    BuyerParameter.Eye => $"Взгляд · {EyeLabels[value]}",
                    BuyerParameter.Mouth => $"Рот · {MouthLabels[value]}",
                    BuyerParameter.Sterilization => value == 1 ? "Стерилизован" : "Без стерилизации",
                    BuyerParameter.Happiness => $"Счастье · от {value}%",
                    _ => "Бодрствует"
                };
            }
        }

        internal bool Matches(CreatureArchiveEntry pet, FizzCondition condition)
        {
            int actual = Read(pet, condition);
            return (IsGrade || parameter == BuyerParameter.Happiness)
                ? actual >= value : actual == value;
        }

        private int Read(CreatureArchiveEntry pet, FizzCondition condition)
        {
            CreatureGenotype genes = pet.Genotype;
            if (IsGrade)
            {
                var trait = GradeTrait(parameter);
                return genes.IsTraitActive(trait) ? (int)genes.Grades[trait] : -1;
            }

            return parameter switch
            {
                BuyerParameter.Sex => (int)genes.Sex,
                BuyerParameter.Size => (int)genes.Size,
                BuyerParameter.Fur => (int)StarterPalette.ClassifyColor(genes.Palette.Fur),
                BuyerParameter.Iris => (int)StarterPalette.ClassifyColor(genes.Palette.Iris),
                BuyerParameter.Eye => (int)pet.Eye,
                BuyerParameter.Mouth => (int)pet.Mouth,
                BuyerParameter.Sterilization => pet.IsSterilized ? 1 : 0,
                BuyerParameter.Happiness => Percent(condition?.Happiness),
                _ => condition != null && !condition.IsHibernating ? 1 : 0
            };
        }

        private static int Percent(double? value) => value.HasValue ? (int)Math.Floor(value.Value * 100 + .000001) : -1;
    }

    [Serializable]
    internal sealed class BuyerListing
    {
        private static readonly string[] Buyers =
            { "Ася", "Мирон", "Лада", "Ян", "Софья", "Тихон", "Ника", "Феликс", "Алёна", "Лев", "Вера", "Майя" };
        private static readonly BuyerParameter[] Parameters = (BuyerParameter[])Enum.GetValues(typeof(BuyerParameter));

        internal const int MaxExtraRequirements = 7;
        internal const int PrestigePerLevel = 3;
        private const int MaxPrestige = 50;
        [SerializeField] private int buyer, prestige;
        [SerializeField] private bool pinned;
        [SerializeField] private BuyerRequirement[] requirements;

        internal bool IsPinned { get => pinned; set => pinned = value; }
        internal string BuyerName => Buyers[buyer];
        internal CreatureSpecies Species => CreatureSpecies.Fizz;
        internal IReadOnlyList<BuyerRequirement> Requirements => requirements;
        internal int RequirementCount => requirements.Length + 1;
        internal int FullPrice => Price(RequirementCount);

        private static int RankTier(int prestige) => Math.Min(MaxExtraRequirements - 2, prestige / PrestigePerLevel);
        private static int MinimumRequirements(int tier) => Math.Max(0, tier - 2);
        private static GeneGrade GradeCapForTier(int tier) => tier switch
        {
            <= 1 => GeneGrade.B,
            2 => GeneGrade.A,
            3 => GeneGrade.S,
            _ => GeneGrade.SS
        };

        internal static BuyerListing Roll(int level, BuyerListing[] current, CreatureArchiveEntry[] examples)
        {
            int[] available = Enumerable.Range(0, Buyers.Length)
                .Where(index => !current.Any(listing => listing?.buyer == index)).ToArray();
            int tier = level - 1;
            GeneGrade gradeCap = GradeCapForTier(tier);
            int count = Random.Range(MinimumRequirements(tier), 3 + tier);
            var subject = examples[Random.Range(0, examples.Length)];
            var parameters = Parameters.Where(parameter => BuyerRequirement.CanRequest(parameter, subject.Genotype)).ToArray();
            var extra = new BuyerRequirement[count];
            for (int i = 0; i < count; i++)
            {
                int other = Random.Range(i, parameters.Length);
                (parameters[i], parameters[other]) = (parameters[other], parameters[i]);
                extra[i] = BuyerRequirement.Create(parameters[i], subject).WithGradeCap(gradeCap);
            }

            return new BuyerListing
            {
                buyer = available[Random.Range(0, available.Length)],
                prestige = tier * PrestigePerLevel,
                requirements = extra
            };
        }

        internal int Price(int matched) => matched == 0 ? 0 : 5 + prestige + (matched - 1) * (4 + RankTier(prestige));

        internal bool IsValidSave(int rating)
        {
            int tier = RankTier(prestige);
            return (uint)buyer < Buyers.Length && prestige >= 0 && prestige <= Math.Min(rating, MaxPrestige) &&
                requirements != null && requirements.Length >= MinimumRequirements(tier) &&
                requirements.Length <= 2 + tier && requirements.All(requirement => requirement.IsValidSave) &&
                requirements.Select(requirement => requirement.Parameter).Distinct().Count() == requirements.Length;
        }

        internal BuyerListing WithSupportedRequirements()
        {
            var example = CreatureArchive.Creatures[buyer % CreatureArchive.Creatures.Count];
            GeneGrade gradeCap = GradeCapForTier(RankTier(prestige));
            if (requirements.All(requirement => requirement.CanUse(example.Genotype) && !requirement.ExceedsGradeCap(gradeCap)))
                return this;

            var available = Parameters.Where(parameter => BuyerRequirement.CanRequest(parameter, example.Genotype))
                .Except(requirements.Select(requirement => requirement.Parameter))
                .OrderBy(parameter => parameter == BuyerParameter.Happiness).ToArray();
            var updated = (BuyerRequirement[])requirements.Clone();
            int next = 0;
            for (int i = 0; i < updated.Length; i++)
            {
                var requirement = updated[i].CanUse(example.Genotype)
                    ? updated[i] : BuyerRequirement.Create(available[next++], example);
                updated[i] = requirement.WithGradeCap(gradeCap);
            }

            return new BuyerListing { buyer = buyer, prestige = prestige, pinned = pinned, requirements = updated };
        }
    }

    internal sealed partial class FizzNurseryState
    {
        internal const int MaxBuyerListingCount = 10;
        private const double BuyerRefreshInterval = 10 * 60;
        private static readonly int[] RatingThresholds = { 0, 6, 16, 32, 56, 92 };
        private BuyerListing[] buyerListings;
        private double nextBuyerRefreshAt;
        internal int NurseryRatingPoints { get; private set; }
        internal bool HasBuyerListings => buyerListings != null;
        internal int BuyerPinLimit => NurseryRatingLevel switch { <= 2 => 1, <= 4 => 2, 5 => 3, _ => 4 };
        internal int BuyerListingLimit => 2 + 2 * BuyerPinLimit;
        internal int PinnedBuyerListingCount => buyerListings?.Count(listing => listing.IsPinned) ?? 0;
        internal double BuyerRefreshRemaining => SecondsUntil(nextBuyerRefreshAt);

        internal int NurseryRatingLevel
        {
            get
            {
                for (int i = RatingThresholds.Length - 1; i > 0; i--)
                    if (NurseryRatingPoints >= RatingThresholds[i])
                        return i + 1;
                return 1;
            }
        }

        internal (int Earned, int Target)? RatingProgress
        {
            get
            {
                int level = NurseryRatingLevel;
                if (level == RatingThresholds.Length)
                    return null;

                int start = RatingThresholds[level - 1];
                return (NurseryRatingPoints - start, RatingThresholds[level] - start);
            }
        }

        private static int MigrateLegacyRating(int rating)
        {
            const int oldStep = BuyerListing.PrestigePerLevel;
            int tier = Math.Min(rating / oldStep, RatingThresholds.Length - 1);
            int start = RatingThresholds[tier];
            int remainder = rating - tier * oldStep;
            if (tier == RatingThresholds.Length - 1)
                return (int)Math.Min(int.MaxValue, (long)start + remainder);

            return start + remainder * (RatingThresholds[tier + 1] - start) / oldStep;
        }

        internal IReadOnlyList<BuyerListing> BuyerListings
        {
            get
            {
                if (buyerListings != null)
                    return buyerListings;

                nextBuyerRefreshAt = simulatedUntil + BuyerRefreshInterval;
                RefillBuyerListings();
                return buyerListings;
            }
        }

        private CreatureArchiveEntry[] BuyerExamples() => OwnedFizz.Concat(StartingFizz).Distinct().ToArray();

        private void AdvanceBuyerListings()
        {
            if (!HasBuyerListings || simulatedUntil < nextBuyerRefreshAt)
                return;

            double intervals = Math.Floor((simulatedUntil - nextBuyerRefreshAt) / BuyerRefreshInterval) + 1;
            nextBuyerRefreshAt += intervals * BuyerRefreshInterval;
            RefillBuyerListings();
        }

        private void RefillBuyerListings()
        {
            var updated = new BuyerListing[BuyerListingLimit];
            int position = 0;
            if (buyerListings != null)
                foreach (BuyerListing listing in buyerListings)
                    if (listing.IsPinned)
                        updated[position++] = listing;

            CreatureArchiveEntry[] examples = BuyerExamples();
            int level = NurseryRatingLevel;
            for (; position < updated.Length; position++)
                updated[position] = BuyerListing.Roll(level, updated, examples);
            buyerListings = updated;
        }

        internal bool TrySetBuyerListingPin(BuyerListing listing, bool pinned)
        {
            Synchronize();
            if (listing == null || buyerListings == null || !buyerListings.Contains(listing))
                return false;
            if (pinned && !listing.IsPinned && PinnedBuyerListingCount >= BuyerPinLimit)
                return false;

            listing.IsPinned = pinned;
            return true;
        }

        internal int BuyerMatchCount(BuyerListing listing, CreatureArchiveEntry pet)
        {
            if (listing == null || pet == null || pet.Species.Id != listing.Species.Id)
                return 0;

            conditions.TryGetValue(pet, out FizzCondition condition);
            int matches = 1;
            foreach (BuyerRequirement requirement in listing.Requirements)
                if (requirement.Matches(pet, condition))
                    matches++;
            return matches;
        }

        internal bool MeetsBuyerRequirement(BuyerRequirement requirement, CreatureArchiveEntry pet)
        {
            conditions.TryGetValue(pet, out FizzCondition condition);
            return requirement.Matches(pet, condition);
        }

        internal bool TrySellToBuyer(BuyerListing listing, CreatureArchiveEntry pet, int quotedPrice)
        {
            Synchronize();
            if (listing == null || buyerListings == null || !OwnsFizz(pet))
                return false;

            int slot = Array.IndexOf(buyerListings, listing);
            int matched = BuyerMatchCount(listing, pet);
            int price = listing.Price(matched);
            if (slot < 0 || price <= 0 || price != quotedPrice || Coins > int.MaxValue - price)
                return false;

            RemoveSoldFizz(pet);
            NurseryRatingPoints += Math.Min(matched, int.MaxValue - NurseryRatingPoints);
            buyerListings = buyerListings.Where(offer => offer != listing).ToArray();
            CompleteSale(price, creaturesFreed: true);
            return true;
        }
    }
}
