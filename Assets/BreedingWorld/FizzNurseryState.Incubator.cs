using System;
using System.Collections.Generic;

namespace BreedingWorld
{
    internal sealed partial class FizzNurseryState
    {
        internal const int IncubatorHoldingCapacity = 6;
        internal const int IncubatorSlotCount = 4;

        private readonly List<FizzEgg> storedEggs = new();
        private readonly FizzEgg[] incubatorSlots = new FizzEgg[IncubatorSlotCount];
        private readonly List<CreatureArchiveEntry> heldFizz = new();

        internal IReadOnlyList<FizzEgg> StoredEggs => storedEggs;
        internal IReadOnlyList<CreatureArchiveEntry> HeldFizz => heldFizz;
        internal FizzEgg IncubatorEgg(int slot) => incubatorSlots[slot];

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
            if (egg == null || (uint)slot >= incubatorSlots.Length || incubatorSlots[slot] != null || !storedEggs.Remove(egg))
                return false;

            egg.Resume(simulatedUntil, 2);
            incubatorSlots[slot] = egg;
            HatchIncubatorEggs();
            return true;
        }

        internal bool TryReturnEgg(int slot)
        {
            Synchronize();
            if ((uint)slot >= incubatorSlots.Length || incubatorSlots[slot] is not FizzEgg egg)
                return false;

            incubatorSlots[slot] = null;
            StoreEgg(egg);
            return true;
        }

        internal bool TryMoveHeldFizz(CreatureArchiveEntry pet, int cage)
        {
            Synchronize();
            if (!OwnsCage(cage) || Count(cage) >= Capacity || !heldFizz.Remove(pet))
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
            for (int slot = 0; slot < incubatorSlots.Length; slot++)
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
