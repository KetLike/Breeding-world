using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BreedingWorld
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image), typeof(Outline), typeof(Button))]
    public sealed class RoomHotspot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private GameObject tooltip;
        [SerializeField] private string destinationScene;

        private Outline outline;

        private void Awake()
        {
            GetComponent<Image>().alphaHitTestMinimumThreshold = .5f;
            outline = GetComponent<Outline>();
            SetHovered(false);

            if (!string.IsNullOrEmpty(destinationScene))
                GetComponent<Button>().onClick.AddListener(OpenDestination);
        }

        private void OpenDestination() => SceneManager.LoadScene(destinationScene);

        internal void SetTooltip(GameObject panel)
        {
            tooltip = panel;
            SetHovered(false);
        }

        public void OnPointerEnter(PointerEventData eventData) => SetHovered(true);

        public void OnPointerExit(PointerEventData eventData) => SetHovered(false);

        private void OnDisable() => SetHovered(false);

        private void SetHovered(bool hovered)
        {
            if (outline != null)
                outline.enabled = hovered;
            if (tooltip != null)
                tooltip.SetActive(hovered);
        }
    }
}
