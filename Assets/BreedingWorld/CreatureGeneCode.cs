using System;

namespace BreedingWorld
{
    internal static class CreatureGeneCode
    {
        internal static bool Supports(CreatureGenotype genes) => genes.SpeciesDefinition.Id == CreatureSpecies.Fizz.Id;

        internal static string Encode(CreatureGenotype genes, StarterEye eye, StarterMouth mouth)
        {
            if (!Supports(genes))
                throw new ArgumentException("This species has no gene code format.", nameof(genes));

            string size = genes.Size switch
            {
                SizeGene.Small => "S",
                SizeGene.Medium => "M",
                SizeGene.Large => "L",
                _ => throw new ArgumentOutOfRangeException(nameof(genes))
            };
            string eyeCode = eye switch
            {
                StarterEye.Wide => "WI",
                StarterEye.Slit => "SL",
                StarterEye.Relaxed => "RE",
                StarterEye.Squint => "SQ",
                _ => throw new ArgumentOutOfRangeException(nameof(eye))
            };
            string mouthCode = mouth switch
            {
                StarterMouth.Cat => "CA",
                StarterMouth.Smile => "SM",
                StarterMouth.Grin => "GR",
                StarterMouth.Surprise => "SU",
                StarterMouth.Laugh => "LA",
                StarterMouth.Frown => "FR",
                StarterMouth.Neutral => "NE",
                StarterMouth.Smirk => "SK",
                _ => throw new ArgumentOutOfRangeException(nameof(mouth))
            };
            string grades = string.Join(".", Grade(genes, CreatureTrait.Exterior),
                Grade(genes, CreatureTrait.Plasticity), Grade(genes, CreatureTrait.Composure),
                Grade(genes, CreatureTrait.Reaction), Grade(genes, CreatureTrait.Accuracy),
                Grade(genes, CreatureTrait.Control));
            string fur = genes.Palette.FurHex.Substring(1);
            string iris = genes.Palette.IrisHex.Substring(1);

            return $"G1-FIZZ-{size}-X-{fur}-{iris}-{eyeCode}-{mouthCode}-{grades}";
        }

        private static string Grade(CreatureGenotype genes, CreatureTrait trait)
            => genes.IsTraitActive(trait) ? genes.Grades[trait].ToString() : "N";
    }
}
