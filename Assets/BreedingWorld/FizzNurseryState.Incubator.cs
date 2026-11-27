using System;
using System.Collections.Generic;

namespace BreedingWorld
{
    internal enum IncubatorLevel { None = 1, Basic, Expanded, Preview }

    internal sealed partial class FizzNurseryState
    {
        internal const int IncubatorHoldingCapacity = 6;
        internal const int IncubatorSlotCount = 4;
        internal const int GenoscopePrice = 75;

        private readonly List<FizzEgg> storedEggs = new();
        private readonly FizzEgg[] incubatorSlots = new FizzEgg[IncubatorSlotCount];
        private readonly List<CreatureArchiveEntry> heldFizz = new();

        internal IReadOnlyList<FizzEgg> StoredEggs => storedEggs;
        internal IReadOnlyList<CreatureArchiveEntry> HeldFizz => heldFizz;
        internal IncubatorLevel CurrentIncubatorLevel { get; private set; } = IncubatorLevel.None;
        internal bool HasGenoscope { get; private set; }
        internal bool HasIncubator => CurrentIncubatorLevel != IncubatorLevel.None;
        internal bool HasIncubatorPreview => CurrentIncubatorLevel == IncubatorLevel.Preview;
        internal int AvailableIncubatorSlots => CurrentIncubatorLevel switch
        {
            IncubatorLevel.None => 0,
            IncubatorLevel.Basic => 2,
            _ => IncubatorSlotCount
        };

        internal FizzEgg IncubatorEgg(int slot) => (uint)slot < (uint)AvailableIncubatorSlots ? incubatorSlots[slot] : null;

        internal static int IncubatorPrice(IncubatorLevel level) => level switch
        {
            IncubatorLevel.Basic => 10,
            IncubatorLevel.Expanded => 25,
            IncubatorLevel.Preview => 50,
            _ => 0
        };

        internal bool CanBuyIncubatorLevel(IncubatorLevel level) => IncubatorPrice(level) > 0 &&
            (int)level == (int)CurrentIncubatorLevel + 1 && Coins >= IncubatorPrice(level);

        internal bool TryBuyIncubatorLevel(IncubatorLevel level)
        {
            if (!CanBuyIncubatorLevel(level))
                return false;

            Coins -= IncubatorPrice(level);
            CurrentIncubatorLevel = level;
            return true;
        }

        internal bool CanBuyGenoscope => HasIncubator && !HasGenoscope && Coins >= GenoscopePrice;

        internal bool TryBuyGenoscope()
        {
            if (!CanBuyGenoscope)
                return false;

            Coins -= GenoscopePrice;
            HasGenoscope = true;
            return true;
        }

        internal bool TryStoreEgg(int cage, FizzEgg egg)
        {
            Synchronize();
            if (egg == null || !OwnsCage(cage) || !eggs[cage].Remove(egg))
                return false;

            StoreEgg(egg);
            HabitatRevision++;
            return true;
        }

        internal void StoreAllEggs(int cage)
        {
            Synchronize();
            if (!OwnsCage(cage) || eggs[cage].Count == 0)
                return;

            foreach (FizzEgg egg in eggs[cage])
                StoreEgg(egg);
            eggs[cage].Clear();
            HabitatRevision++;
        }

        internal bool TryPlaceStoredEgg(int cage, FizzEgg egg)
        {
            Synchronize();
            if (egg == null || !OwnsCage(cage) || eggs[cage].Count >= NestCapacity || !storedEggs.Remove(egg))
                return false;

            egg.Resume(simulatedUntil, 1);
            List<FizzEgg> nest = eggs[cage];
            int next = nest.FindIndex(other => other.HatchesAt > egg.HatchesAt);
            nest.Insert(next < 0 ? nest.Count : next, egg);
            HabitatRevision++;
            HatchReadyEggs();
            return true;
        }

        private void StoreEgg(FizzEgg egg)
        {
            egg.Pause(simulatedUntil);
            storedEggs.Add(egg);
        }

        internal bool TryInstallEgg(int slot, FizzEgg egg)
        {
            Synchronize();
            if (egg == null || (uint)slot >= (uint)AvailableIncubatorSlots || incubatorSlots[slot] != null || !storedEggs.Remove(egg))
                return false;

            egg.Resume(simulatedUntil, 2);
            incubatorSlots[slot] = egg;
            HatchIncubatorEggs();
            return true;
        }

        internal bool TryReturnEgg(int slot)
        {
            Synchronize();
            if ((uint)slot >= (uint)AvailableIncubatorSlots || incubatorSlots[slot] is not FizzEgg egg)
                return false;

            incubatorSlots[slot] = null;
            StoreEgg(egg);
            return true;
        }

        internal bool TryMoveHeldFizz(CreatureArchiveEntry pet, int cage)
        {
            Synchronize();
            if (!HasIncubator || !OwnsCage(cage) || Count(cage) >= Capacity || !heldFizz.Remove(pet))
                return false;

            AddResident(pet, cage);
            conditions[pet].BreedingAvailableAt = simulatedUntil + BreedingCooldown;
            HabitatRevision++;
            HatchIncubatorEggs();
            return true;
        }

        private double NextIncubatorHatch()
        {
            if (heldFizz.Count >= IncubatorHoldingCapacity)
                return double.PositiveInfinity;

            int slot = NextIncubatorSlot();
            return slot < 0 ? double.PositiveInfinity : Math.Max(simulatedUntil, incubatorSlots[slot].HatchesAt);
        }

        private int NextIncubatorSlot()
        {
            int next = -1;
            for (int slot = 0; slot < AvailableIncubatorSlots; slot++)
            {
                FizzEgg egg = incubatorSlots[slot];
                if (egg != null && (next < 0 || egg.HatchesAt < incubatorSlots[next].HatchesAt))
                    next = slot;
            }
            return next;
        }

        private void HatchIncubatorEggs()
        {
            while (heldFizz.Count < IncubatorHoldingCapacity)
            {
                int slot = NextIncubatorSlot();
                if (slot < 0 || incubatorSlots[slot].HatchesAt > simulatedUntil)
                    return;

                heldFizz.Add(CreateNewborn(incubatorSlots[slot]));
                incubatorSlots[slot] = null;
            }
        }
    }
}
