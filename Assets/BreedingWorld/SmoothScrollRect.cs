using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BreedingWorld
{
    internal sealed class SmoothScrollRect : ScrollRect
    {
        private const float WheelSmoothTime = .12f;
        private float wheelTarget, wheelVelocity;
        private bool wheelActive;

        public override void OnScroll(PointerEventData eventData)
        {
            if (!IsActive())
                return;

            float distance = content.rect.height - viewport.rect.height;
            if (distance <= 0)
                return;

            StopMovement();
            if (!wheelActive)
                wheelTarget = verticalNormalizedPosition;
            wheelTarget = Mathf.Clamp01(wheelTarget + eventData.scrollDelta.y * scrollSensitivity / distance);
            wheelActive = true;
        }

        public override void OnBeginDrag(PointerEventData eventData)
        {
            StopWheel();
            base.OnBeginDrag(eventData);
        }

        internal void StopWheel()
        {
            wheelActive = false;
            wheelVelocity = 0;
        }

        internal void ScrollToTop()
        {
            Canvas.ForceUpdateCanvases();
            StopWheel();
            StopMovement();
            verticalNormalizedPosition = 1;
        }

        protected override void OnDisable()
        {
            StopWheel();
            base.OnDisable();
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (!wheelActive)
                return;

            verticalNormalizedPosition = Mathf.SmoothDamp(verticalNormalizedPosition, wheelTarget, ref wheelVelocity,
                WheelSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            if (Mathf.Abs(verticalNormalizedPosition - wheelTarget) < .001f)
            {
                verticalNormalizedPosition = wheelTarget;
                StopWheel();
            }
        }
    }
}
