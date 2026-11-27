using System;
using Random = UnityEngine.Random;

namespace BreedingWorld
{
    internal readonly struct CreatureOffspring
    {
        private static readonly StarterEye[] Eyes = (StarterEye[])Enum.GetValues(typeof(StarterEye));
        private static readonly StarterMouth[] Mouths = (StarterMouth[])Enum.GetValues(typeof(StarterMouth));

        internal readonly CreatureGenotype Genes;
        internal readonly StarterEye Eye;
        internal readonly StarterMouth Mouth;

        internal CreatureOffspring(CreatureGenotype genes, StarterEye eye, StarterMouth mouth)
        {
            Genes = genes;
            Eye = eye;
            Mouth = mouth;
        }

        internal string GeneCode => CreatureGeneCode.Encode(Genes, Eye, Mouth);

        internal static CreatureOffspring[] Inherit(CreatureGenotype first, CreatureGenotype second, int count)
        {
            var genes = CreatureGenotype.Cross(first, second);
            var offspring = new CreatureOffspring[count];
            for (int i = 0; i < count; i++)
                offspring[i] = new CreatureOffspring(genes[i], Eyes[Random.Range(0, Eyes.Length)],
                    Mouths[Random.Range(0, Mouths.Length)]);
            return offspring;
        }
    }
}
