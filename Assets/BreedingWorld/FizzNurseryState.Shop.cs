using System.Collections.Generic;
using System.Linq;

namespace BreedingWorld
{
    internal enum FeedResult { Filled, EmptyInventory, FullFeeder, Unavailable }
    internal enum FizzCageLevel { SmallBed = 1, LargeBed, Hammock }

    internal sealed partial class FizzNurseryState
    {
        internal const int FoodPrice = 10;
        internal const int FizzPrice = 5;
        internal const int EggPrice = 2;
        internal const int CagePrice = 25;
        internal const int DnaAnalysisPrice = 10;
        internal const int SterilizationPrice = 15;

        private int lastDnaAnalysisNumber;
        private readonly Dictionary<HuntBait, int> huntBaitStock = new();

        internal int Coins { get; private set; } = FoodPrice;
        internal int FoodPacks { get; private set; } = 3;
        internal FizzCageLevel CageLevel { get; private set; } = FizzCageLevel.SmallBed;
        internal IEnumerable<CreatureArchiveEntry> OwnedFizz => roster.Concat(heldFizz);
        internal IEnumerable<CreatureArchiveEntry> DnaArchive => OwnedFizz.Where(entry => entry.Analysis != null)
            .OrderBy(entry => entry.Analysis.Number);

        internal int HuntBaitCount(HuntBait bait) =>
            bait != null && huntBaitStock.TryGetValue(bait, out int count) ? count : 0;

        internal bool CanBuyHuntBait(HuntBait bait) =>
            bait != null && NurseryRatingLevel >= bait.RequiredRating && Coins >= bait.Price && HuntBaitCount(bait) < int.MaxValue;

        internal bool TryBuyHuntBait(HuntBait bait)
        {
            if (!CanBuyHuntBait(bait))
                return false;

            huntBaitStock[bait] = HuntBaitCount(bait) + 1;
            Coins -= bait.Price;
            return true;
        }

        internal bool TryUseHuntBait(HuntBait bait, CreatureSpecies target, CreatureTrait trait)
        {
            int count = HuntBaitCount(bait);
            if (count == 0 || !bait.Supports(target, trait))
                return false;

            if (count == 1)
                huntBaitStock.Remove(bait);
            else
                huntBaitStock[bait] = count - 1;
            return true;
        }

        internal bool CanBuyDnaAnalysis(CreatureArchiveEntry entry) =>
            OwnsFizz(entry) && entry.Analysis == null && Coins >= DnaAnalysisPrice &&
            lastDnaAnalysisNumber < int.MaxValue;

        internal bool TryBuyDnaAnalysis(CreatureArchiveEntry entry)
        {
            if (!CanBuyDnaAnalysis(entry))
                return false;

            entry.Analyze(++lastDnaAnalysisNumber);
            Coins -= DnaAnalysisPrice;
            HabitatRevision++;
            return true;
        }

        internal bool CanSterilize(CreatureArchiveEntry entry) =>
            OwnsFizz(entry) && !entry.IsSterilized && Coins >= SterilizationPrice;

        internal bool TrySterilize(CreatureArchiveEntry entry)
        {
            if (!CanSterilize(entry))
                return false;

            Synchronize();
            entry.Sterilize();
            Coins -= SterilizationPrice;
            HabitatRevision++;
            return true;
        }

        private bool OwnsFizz(CreatureArchiveEntry entry) =>
            entry != null && (locations.ContainsKey(entry) || heldFizz.Contains(entry));

        internal static int CageUpgradePrice(FizzCageLevel level) => level switch
        {
            FizzCageLevel.LargeBed => 50,
            FizzCageLevel.Hammock => 100,
            _ => 0
        };

        internal bool IsNextCageUpgrade(FizzCageLevel level) => (int)level == (int)CageLevel + 1;

        internal bool TryBuyCageUpgrade(FizzCageLevel level)
        {
            int price = CageUpgradePrice(level);
            if (price == 0 || !IsNextCageUpgrade(level) || Coins < price)
                return false;

            Synchronize();
            Coins -= price;
            CageLevel = level;
            HabitatRevision++;
            return true;
        }

        internal bool TryBuyFood()
        {
            if (Coins < FoodPrice)
                return false;

            Coins -= FoodPrice;
            FoodPacks++;
            return true;
        }

        internal bool TryBuyCage()
        {
            if (CageCount >= MaxCageCount || Coins < CagePrice)
                return false;

            Synchronize();
            Coins -= CagePrice;
            CageCount++;
            HabitatRevision++;
            HatchReadyEggs();
            return true;
        }

        internal FeedResult FeedCage(int cage)
        {
            if (!OwnsCage(cage))
                return FeedResult.Unavailable;

            Synchronize();
            // A feeder displayed as 100% does not spend another pack.
            if (FoodLevel(cage) > .99)
                return FeedResult.FullFeeder;
            if (FoodPacks == 0)
                return FeedResult.EmptyInventory;

            RefillFeeder(cage);
            return FeedResult.Filled;
        }

        private void RefillFeeder(int cage)
        {
            FoodPacks--;
            food[cage] = SupplyCapacity;
        }

        internal int SaleLocation(CreatureArchiveEntry entry) => locations.TryGetValue(entry, out int cage) ? cage : MaxCageCount;

        internal bool TrySell(IReadOnlyCollection<CreatureArchiveEntry> pets, IReadOnlyCollection<FizzEgg> eggs, out int payout)
        {
            Synchronize();
            payout = 0;
            if (pets.Count + eggs.Count == 0 || pets.Distinct().Count() != pets.Count ||
                eggs.Distinct().Count() != eggs.Count ||
                pets.Any(pet => !OwnsFizz(pet)) ||
                eggs.Any(egg => !storedEggs.Contains(egg)))
                return false;

            foreach (CreatureArchiveEntry pet in pets)
                RemoveSoldFizz(pet);
            foreach (FizzEgg egg in eggs)
                storedEggs.Remove(egg);

            payout = pets.Count * FizzPrice + eggs.Count * EggPrice;
            CompleteSale(payout, creaturesFreed: pets.Count > 0);
            return true;
        }

        private void RemoveSoldFizz(CreatureArchiveEntry pet)
        {
            if (!locations.Remove(pet, out int cage))
            {
                heldFizz.Remove(pet);
                return;
            }

            roster.Remove(pet);
            conditions.Remove(pet);
            if (cage >= 0)
                population[cage]--;
        }

        private void CompleteSale(int payout, bool creaturesFreed)
        {
            Coins += payout;
            HabitatRevision++;
            if (creaturesFreed)
            {
                HatchReadyEggs();
                HatchIncubatorEggs();
            }
        }
    }
}
