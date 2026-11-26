using System.Collections.Generic;
using System.Linq;

namespace BreedingWorld
{
    internal enum FeedResult { Filled, EmptyInventory, FullFeeder }

    internal sealed partial class FizzNurseryState
    {
        internal const int FoodPrice = 10;
        internal const int FizzPrice = 5;
        internal const int EggPrice = 2;

        internal int Coins { get; private set; } = FoodPrice;
        internal int FoodPacks { get; private set; } = 3;
        internal IEnumerable<CreatureArchiveEntry> OwnedFizz => roster.Concat(heldFizz);

        internal bool TryBuyFood()
        {
            if (Coins < FoodPrice)
                return false;

            Coins -= FoodPrice;
            FoodPacks++;
            return true;
        }

        internal FeedResult FeedCage(int cage)
        {
            Synchronize();
            // A feeder displayed as 100% does not spend another pack.
            if (FoodLevel(cage) > .99)
                return FeedResult.FullFeeder;
            if (FoodPacks == 0)
                return FeedResult.EmptyInventory;

            FoodPacks--;
            food[cage] = SupplyCapacity;
            return FeedResult.Filled;
        }

        internal int SaleLocation(CreatureArchiveEntry entry) => locations.TryGetValue(entry, out int cage) ? cage : CageCount;

        internal bool TrySell(IReadOnlyCollection<CreatureArchiveEntry> pets, IReadOnlyCollection<FizzEgg> eggs, out int payout)
        {
            Synchronize();
            payout = 0;
            if (pets.Count + eggs.Count == 0 || pets.Distinct().Count() != pets.Count ||
                eggs.Distinct().Count() != eggs.Count ||
                pets.Any(pet => pet == null || !locations.ContainsKey(pet) && !heldFizz.Contains(pet)) ||
                eggs.Any(egg => !storedEggs.Contains(egg)))
                return false;

            foreach (CreatureArchiveEntry pet in pets)
            {
                if (locations.Remove(pet, out int cage))
                {
                    roster.Remove(pet);
                    conditions.Remove(pet);
                    if (cage >= 0)
                        population[cage]--;
                }
                else
                {
                    heldFizz.Remove(pet);
                }
            }
            foreach (FizzEgg egg in eggs)
                storedEggs.Remove(egg);

            payout = pets.Count * FizzPrice + eggs.Count * EggPrice;
            Coins += payout;
            HabitatRevision++;
            if (pets.Count > 0)
            {
                HatchReadyEggs();
                HatchIncubatorEggs();
            }
            return true;
        }
    }
}
