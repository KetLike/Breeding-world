using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BreedingWorld
{
    internal sealed class ArchiveCardHover : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
    {
        private Action<PointerEventData> show, move;
        private Action hide;

        internal void Configure(Action showPortrait, Action hidePortrait)
        {
            show = _ => showPortrait?.Invoke();
            move = null;
            hide = hidePortrait;
        }

        internal void Configure(Action<PointerEventData> followPointer, Action hideTooltip)
        {
            show = move = followPointer;
            hide = hideTooltip;
        }

        public void OnPointerEnter(PointerEventData eventData) => show?.Invoke(eventData);

        public void OnPointerMove(PointerEventData eventData) => move?.Invoke(eventData);

        public void OnPointerExit(PointerEventData eventData) => hide?.Invoke();

        private void OnDisable() => hide?.Invoke();
    }
}
