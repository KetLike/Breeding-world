using System;
using System.Linq;

namespace BreedingWorld
{
    internal sealed partial class FizzNurseryState
    {
        internal const int AwardStandSlots = 3;
        private readonly int[] awardStandCups = new int[AwardStandSlots];

        internal int DisplayedExhibitionCup(int slot) => awardStandCups[slot] - 1;

        internal bool TrySetDisplayedExhibitionCup(int slot, int cup)
        {
            if ((uint)slot >= AwardStandSlots || (cup != -1 && !HasExhibitionCup(cup)))
                return false;

            int award = cup + 1;
            if (awardStandCups[slot] == award)
                return false;

            int previousSlot = award == 0 ? -1 : Array.IndexOf(awardStandCups, award);
            if (previousSlot >= 0)
                awardStandCups[previousSlot] = awardStandCups[slot];
            awardStandCups[slot] = award;
            return true;
        }

        private void DisplayNewExhibitionCup(int cup)
        {
            int empty = Array.IndexOf(awardStandCups, 0);
            if (empty >= 0)
                awardStandCups[empty] = cup + 1;
        }

        private void RestoreAwardStand(int[] displayedCups)
        {
            if (displayedCups == null || displayedCups.Length == 0)
            {
                for (int cup = 0; cup < Math.Min(AwardStandSlots, exhibitionCups.Count); cup++)
                    DisplayNewExhibitionCup(cup);
                return;
            }

            Require(displayedCups.Length == AwardStandSlots &&
                displayedCups.All(cup => cup >= 0 && cup <= exhibitionCups.Count) &&
                displayedCups.Where(cup => cup > 0).Distinct().Count() == displayedCups.Count(cup => cup > 0));
            Array.Copy(displayedCups, awardStandCups, AwardStandSlots);
        }
    }
}
