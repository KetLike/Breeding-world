using System;
using System.Linq;

namespace BreedingWorld
{
    [Flags]
    internal enum RobotTask { None = 0, Water = 1, Food = 2, Pet = 4, All = Water | Food | Pet }

    internal sealed class HelperRobot
    {
        internal readonly int Slot;
        internal readonly bool Rented;
        internal int Level;
        internal RobotTask Tasks;
        internal double NextRentAt, NextPetAt;

        internal bool CanUpgrade => !Rented && Level == 1;

        internal HelperRobot(int slot, int level, bool rented)
        {
            Slot = slot;
            Level = level;
            Rented = rented;
        }
    }

    internal sealed partial class FizzNurseryState
    {
        internal const int MaxRobotCount = 3;
        internal const double RobotRentInterval = 20 * 60;
        internal const double RobotPetInterval = 2 * 60;
        private const double RobotRefillThreshold = SupplyCapacity * .10;
        private const double SupplyTolerance = .000001;
        private readonly HelperRobot[] robots = new HelperRobot[MaxRobotCount];

        internal int RobotCount => robots.Count(robot => robot != null);
        internal HelperRobot RobotAt(int slot) => (uint)slot < MaxRobotCount ? robots[slot] : null;
        internal static int RobotPrice(int level, bool rented) => level switch
        {
            1 => rented ? 5 : 50,
            2 => rented ? 10 : 100,
            _ => 0
        };

        internal static int RobotUpgradePrice => RobotPrice(2, false) - RobotPrice(1, false);

        internal bool CanAcquireRobot(int level, bool rented) => RobotCount < MaxRobotCount &&
            RobotPrice(level, rented) > 0 && Coins >= RobotPrice(level, rented);

        internal bool TryAcquireRobot(int level, bool rented)
        {
            Synchronize();
            if (!CanAcquireRobot(level, rented))
                return false;

            int slot = Array.IndexOf(robots, null);
            robots[slot] = new HelperRobot(slot, level, rented)
            {
                NextRentAt = rented ? simulatedUntil + RobotRentInterval : 0
            };
            Coins -= RobotPrice(level, rented);
            HabitatRevision++;
            return true;
        }

        internal bool TryUpgradeRobot(int slot)
        {
            Synchronize();
            var robot = RobotAt(slot);
            if (robot == null || !robot.CanUpgrade || Coins < RobotUpgradePrice)
                return false;

            Coins -= RobotUpgradePrice;
            robot.Level = 2;
            HabitatRevision++;
            return true;
        }

        internal bool TryReturnRobot(HelperRobot robot)
        {
            Synchronize();
            if (robot == null || !robot.Rented || RobotAt(robot.Slot) != robot)
                return false;

            robots[robot.Slot] = null;
            HabitatRevision++;
            return true;
        }

        internal static int RobotTaskCount(RobotTask tasks) => ((tasks & RobotTask.Water) != 0 ? 1 : 0) +
            ((tasks & RobotTask.Food) != 0 ? 1 : 0) + ((tasks & RobotTask.Pet) != 0 ? 1 : 0);

        internal bool TrySetRobotTasks(HelperRobot robot, RobotTask tasks)
        {
            Synchronize();
            if (robot == null || RobotAt(robot.Slot) != robot || (tasks & ~RobotTask.All) != 0 || RobotTaskCount(tasks) > robot.Level)
                return false;

            if ((tasks & RobotTask.Pet) == 0)
                robot.NextPetAt = 0;
            else if ((robot.Tasks & RobotTask.Pet) == 0)
                robot.NextPetAt = simulatedUntil + RobotPetInterval;

            robot.Tasks = tasks;
            ProcessRobotEvents();
            return true;
        }

        private double NextRobotEvent()
        {
            double next = double.PositiveInfinity;
            RobotTask tasks = RobotTask.None;
            foreach (var robot in robots)
            {
                if (robot == null)
                    continue;

                tasks |= robot.Tasks;
                if (robot.Rented)
                    next = Math.Min(next, robot.NextRentAt);
                if ((robot.Tasks & RobotTask.Pet) != 0)
                    next = Math.Min(next, robot.NextPetAt);
            }

            if ((tasks & RobotTask.Water) != 0)
                next = Math.Min(next, NextRefill(water));
            if ((tasks & RobotTask.Food) != 0 && FoodPacks > 0)
                next = Math.Min(next, NextRefill(food));
            return Math.Max(simulatedUntil, next);
        }

        private double NextRefill(double[] supply)
        {
            double next = double.PositiveInfinity;
            for (int cage = 0; cage < CageCount; cage++)
            {
                if (NeedsRefill(supply[cage]))
                    return simulatedUntil;

                int occupants = population[cage];
                if (occupants > 0)
                    next = Math.Min(next, simulatedUntil + (supply[cage] - RobotRefillThreshold) / occupants);
            }
            return next;
        }

        private static bool NeedsRefill(double supply) => supply <= RobotRefillThreshold + SupplyTolerance;

        private void ProcessRobotEvents()
        {
            RobotTask tasks = RobotTask.None;
            for (int slot = 0; slot < robots.Length; slot++)
            {
                var robot = robots[slot];
                if (robot == null)
                    continue;

                if (robot.Rented && robot.NextRentAt <= simulatedUntil)
                {
                    int price = RobotPrice(robot.Level, true);
                    HabitatRevision++;
                    if (Coins < price)
                    {
                        robots[slot] = null;
                        continue;
                    }

                    Coins -= price;
                    robot.NextRentAt = simulatedUntil + RobotRentInterval;
                }

                tasks |= robot.Tasks;
                if ((robot.Tasks & RobotTask.Pet) != 0 && robot.NextPetAt <= simulatedUntil)
                {
                    PetLeastHappyFizz(robot.Level * .05);
                    robot.NextPetAt = simulatedUntil + RobotPetInterval;
                }
            }

            if ((tasks & RobotTask.Water) != 0)
                for (int cage = 0; cage < CageCount; cage++)
                    if (NeedsRefill(water[cage]))
                        water[cage] = SupplyCapacity;

            if ((tasks & RobotTask.Food) != 0)
                for (int cage = 0; cage < CageCount && FoodPacks > 0; cage++)
                    if (NeedsRefill(food[cage]))
                        RefillFeeder(cage);
        }

        private void PetLeastHappyFizz(double boost)
        {
            FizzCondition target = null;
            double lowest = 1;
            foreach (var entry in roster)
            {
                if (CageOf(entry) < 0)
                    continue;

                var condition = conditions[entry];
                if (condition.Happiness >= lowest)
                    continue;

                lowest = condition.Happiness;
                target = condition;
            }
            if (target != null)
                target.Happiness = Math.Min(1, target.Happiness + boost);
        }
    }
}
