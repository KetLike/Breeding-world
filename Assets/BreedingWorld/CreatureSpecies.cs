using System;

namespace BreedingWorld
{
    public sealed class CreatureSpecies
    {
        private const string FizzId = "fizz";
        public static CreatureSpecies Fizz { get; } = new(FizzId, "Физз", "Fizz");

        public string Id { get; }
        public string Name { get; }
        public string EnglishName { get; }
        public CreatureSex? FixedSex { get; }

        public CreatureSpecies(string id, string name, string englishName, CreatureSex? fixedSex = null)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("A species must have a stable identifier.", nameof(id));
            if (fixedSex.HasValue && (uint)fixedSex.Value > (uint)CreatureSex.Sexless)
                throw new ArgumentOutOfRangeException(nameof(fixedSex));

            Id = id;
            Name = name;
            EnglishName = englishName;
            FixedSex = id == FizzId ? CreatureSex.Sexless : fixedSex;
        }
    }
}
