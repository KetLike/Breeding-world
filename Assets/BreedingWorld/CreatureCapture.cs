using UnityEngine;
using Random = UnityEngine.Random;

namespace BreedingWorld
{
    internal enum CaptureHit { None, Green, Control, Miss }

    internal sealed class CreatureCapture
    {
        internal const int RequiredHits = 2;
        internal const int MaxAttempts = 3;
        private const float ReadyTime = .6f;
        private const float NormalPass = 1.15f;
        private const float SteadyPass = 1.85f;

        private readonly GeneGrade reaction;
        private readonly float controlWidth;
        private readonly float normalPassDuration;
        private readonly bool steadiesAfterMiss;
        private float elapsed;
        private bool usedControl;
        private bool usedHelp;

        internal CreatureCapture(CreatureGenotype companion, bool tutorial, HuntSearch search)
        {
            reaction = companion.Grades[CreatureTrait.Reaction];
            normalPassDuration = NormalPass * 100 / search.SpeedPercent;
            GreenHalfWidth = .075f + .009f * (int)companion.Grades[CreatureTrait.Accuracy];
            controlWidth = companion.IsTraitActive(CreatureTrait.Control)
                ? .018f + .006f * (int)companion.Grades[CreatureTrait.Control]
                : tutorial ? .04f : 0;
            steadiesAfterMiss = companion.SpeciesDefinition.Id == CreatureSpecies.Fizz.Id;
        }

        internal int Attempts { get; private set; }
        internal int Hits { get; private set; }
        internal bool Won => Hits == RequiredHits;
        internal bool Finished => Won || Hits + MaxAttempts - Attempts < RequiredHits;
        internal bool Ready => !Finished && elapsed >= ReadyTime;
        internal bool Steadied { get; private set; }
        internal float GreenHalfWidth { get; }
        internal float ControlWidth => usedControl ? 0 : controlWidth;
        private float PassDuration => Steadied ? SteadyPass : normalPassDuration;
        private float AttemptDuration => PassDuration * (1.04f + .137f * (int)reaction);
        private float Travel => Mathf.Max(0, elapsed - ReadyTime) / PassDuration;
        private float Phase => Travel % 1;
        internal float Remaining => 1 - Mathf.Clamp01((elapsed - ReadyTime) / AttemptDuration);
        internal float Crouch => elapsed < ReadyTime ? Mathf.Clamp01((elapsed - .22f) / .38f) : 0;
        internal float Jump => Mathf.Sin(Mathf.PI * Mathf.Clamp01(Phase * 2));
        internal float Marker
        {
            get
            {
                // The wild Fizz slows near the middle as it lands. Its companion
                // can give the player a slower pass at a consistent speed instead.
                float progress = Steadied ? Phase : Phase switch
                {
                    < .36f => .4f * Phase / .36f,
                    < .64f => .4f + .2f * (Phase - .36f) / .28f,
                    _ => .6f + .4f * (Phase - .64f) / .36f
                };
                return Travel < 1 ? progress : 1 - progress;
            }
        }

        internal CaptureHit Tick(float seconds)
        {
            if (Finished)
                return CaptureHit.None;

            elapsed += seconds;
            return elapsed >= ReadyTime + AttemptDuration ? Record(CaptureHit.Miss) : CaptureHit.None;
        }

        internal CaptureHit TryCatch()
        {
            if (!Ready)
                return CaptureHit.None;

            float distance = Mathf.Abs(Marker - .5f);
            if (distance <= GreenHalfWidth)
                return Record(CaptureHit.Green);
            if (distance <= GreenHalfWidth + ControlWidth)
                return Record(CaptureHit.Control);
            return Record(CaptureHit.Miss);
        }

        private CaptureHit Record(CaptureHit hit)
        {
            Attempts++;
            if (hit != CaptureHit.Miss)
                Hits++;
            usedControl |= hit == CaptureHit.Control;
            Steadied = hit == CaptureHit.Miss && steadiesAfterMiss && !usedHelp && !Finished;
            usedHelp |= Steadied;
            if (!Finished)
                elapsed = 0;
            return hit;
        }

        internal static CreatureOffspring RollWildFizz(HuntGradeOdds targetedOdds, CreatureTrait targetedTrait)
        {
            // Roll the encounter once so the creature returned to the nursery
            // has the same appearance as the one the player caught.
            Color32 fur = Color.HSVToRGB(Random.value, Random.Range(.35f, .68f), Random.Range(.65f, .95f));
            Color32 iris = Color.HSVToRGB(Random.value, Random.Range(.45f, .85f), Random.Range(.7f, .98f));
            GeneGrade RollGrade(CreatureTrait trait) =>
                trait == targetedTrait ? targetedOdds.Roll() : HuntGradeOdds.Natural.Roll();
            var grades = new CreatureTraitGrades(RollGrade(CreatureTrait.Exterior), GeneGrade.E,
                RollGrade(CreatureTrait.Composure), RollGrade(CreatureTrait.Reaction),
                RollGrade(CreatureTrait.Accuracy), GeneGrade.E);
            var genes = new CreatureGenotype(CreatureSpecies.Fizz, (SizeGene)Random.Range(0, 3),
                CreatureSex.Sexless, grades, new StarterPalette(fur, iris));
            return new CreatureOffspring(genes, (StarterEye)Random.Range(0, 4), (StarterMouth)Random.Range(0, 8));
        }
    }
}
