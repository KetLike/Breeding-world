namespace BreedingWorld
{
    [System.Flags]
    public enum CreatureTrait
    {
        None = 0,
        Exterior = 1 << 0,
        Plasticity = 1 << 1,
        Composure = 1 << 2,
        Reaction = 1 << 3,
        Accuracy = 1 << 4,
        Control = 1 << 5,
        All = Exterior | Plasticity | Composure | Reaction | Accuracy | Control
    }

    public readonly struct CreatureTraitGrades
    {
        private readonly GeneGrade exterior;
        private readonly GeneGrade plasticity;
        private readonly GeneGrade composure;
        private readonly GeneGrade reaction;
        private readonly GeneGrade accuracy;
        private readonly GeneGrade control;

        public CreatureTraitGrades(GeneGrade exterior, GeneGrade plasticity, GeneGrade composure,
            GeneGrade reaction, GeneGrade accuracy, GeneGrade control)
        {
            this.exterior = exterior;
            this.plasticity = plasticity;
            this.composure = composure;
            this.reaction = reaction;
            this.accuracy = accuracy;
            this.control = control;
        }

        public GeneGrade this[CreatureTrait trait] => trait switch
        {
            CreatureTrait.Exterior => exterior,
            CreatureTrait.Plasticity => plasticity,
            CreatureTrait.Composure => composure,
            CreatureTrait.Reaction => reaction,
            CreatureTrait.Accuracy => accuracy,
            CreatureTrait.Control => control,
            _ => throw new System.ArgumentOutOfRangeException(nameof(trait))
        };

        internal CreatureTraitGrades ForActiveTraits(CreatureTrait activeTraits)
        {
            return new CreatureTraitGrades(
                (activeTraits & CreatureTrait.Exterior) != 0 ? exterior : GeneGrade.E,
                (activeTraits & CreatureTrait.Plasticity) != 0 ? plasticity : GeneGrade.E,
                (activeTraits & CreatureTrait.Composure) != 0 ? composure : GeneGrade.E,
                (activeTraits & CreatureTrait.Reaction) != 0 ? reaction : GeneGrade.E,
                (activeTraits & CreatureTrait.Accuracy) != 0 ? accuracy : GeneGrade.E,
                (activeTraits & CreatureTrait.Control) != 0 ? control : GeneGrade.E);
        }
    }
}
