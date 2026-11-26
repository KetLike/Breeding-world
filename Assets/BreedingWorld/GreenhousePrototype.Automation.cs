#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UI;

namespace BreedingWorld
{
    public sealed partial class GreenhousePrototype
    {
        private bool previousRunInBackground;

        private void EnableBackgroundPlay()
        {
            previousRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
        }

        private void RestoreBackgroundPlay()
        {
            Application.runInBackground = previousRunInBackground;
        }

        public RectTransform AutomationUiRoot => root;
        public GameObject AutomationLaboratory => laboratory;
        public Button AutomationBackgroundButton => backgroundButton;

        public object ReadAutomationState()
        {
            return new
            {
                view = interfaceCanvas.isActiveAndEnabled ? "genoscope" : "laboratory",
                phase = children == null ? "pair" : "preview",
                status = previewStatus.text,
                can_breed = CanBreedPair,
                archive_slot = archiveSlot >= 0 ? archiveSlot + 1 : (int?)null,
                archive_species = archiveSpecies?.Id,
                archive_species_menu_open = archiveSpeciesMenu.gameObject.activeInHierarchy,
                selected = ReadSelectedPet(),
                parents = new[] { ReadParent(0), ReadParent(1) }
            };
        }

        private object ReadSelectedPet()
        {
            if (selectedChild < 0 && selectedParent < 0)
                return null;

            bool isChild = selectedChild >= 0;
            CreatureArchiveEntry parent = isChild ? null : parents[selectedParent];
            CreatureGenotype genes = isChild ? children[selectedChild].Genes : parent.Analysis.Genotype;
            return new
            {
                id = isChild ? ChildIds[selectedChild] : ParentId(parent),
                name = parent?.Name,
                label = isChild ? ChildLabel(selectedChild) : parent.Name,
                role = isChild ? "child" : "parent",
                analysis_code = parent?.Analysis.Code,
                genotype = new
                {
                    species = genes.Species,
                    species_id = genes.SpeciesDefinition.Id,
                    sex = genes.Sex.ToString().ToLowerInvariant(),
                    reproduction = genes.Reproduction.ToString().ToLowerInvariant(),
                    size = genes.Size.ToString(),
                    fur_hex = genes.Palette.FurHex,
                    iris_hex = genes.Palette.IrisHex,
                    ears = genes.Ears.ToString(),
                    tail = genes.Tail.ToString(),
                    marks = genes.Mark.ToString(),
                    traits = new
                    {
                        exterior = ReadTrait(genes, CreatureTrait.Exterior),
                        plasticity = ReadTrait(genes, CreatureTrait.Plasticity),
                        composure = ReadTrait(genes, CreatureTrait.Composure),
                        reaction = ReadTrait(genes, CreatureTrait.Reaction),
                        accuracy = ReadTrait(genes, CreatureTrait.Accuracy),
                        control = ReadTrait(genes, CreatureTrait.Control)
                    }
                }
            };
        }

        private static object ReadTrait(CreatureGenotype genes, CreatureTrait trait) => new
        {
            active = genes.IsTraitActive(trait),
            grade = genes.Grades[trait].ToString()
        };

        private object ReadParent(int index)
        {
            CreatureArchiveEntry parent = parents[index];
            if (parent == null)
                return null;

            DnaAnalysis analysis = parent.Analysis;
            return new
            {
                slot = index + 1,
                id = ParentId(parent),
                name = parent.Name,
                analysis_code = analysis.Code,
                species = parent.Species.Name,
                species_id = parent.Species.Id,
                sex = analysis.Genotype.Sex.ToString().ToLowerInvariant(),
                reproduction = analysis.Genotype.Reproduction.ToString().ToLowerInvariant()
            };
        }
    }
}
#endif
