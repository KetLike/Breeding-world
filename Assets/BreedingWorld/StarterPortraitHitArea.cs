using UnityEngine;
using UnityEngine.UI;

namespace BreedingWorld
{
    internal sealed class StarterPortraitHitArea : MonoBehaviour, ICanvasRaycastFilter
    {
        private RawImage portrait;
        private StarterSpriteTemplate template;

        internal void Configure(RawImage image, StarterSpriteTemplate spriteTemplate)
        {
            portrait = image;
            template = spriteTemplate;
        }

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera camera)
        {
            if (portrait == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    portrait.rectTransform, screenPoint, camera, out Vector2 point))
                return false;

            Rect rect = portrait.rectTransform.rect;
            if (!rect.Contains(point))
                return false;

            if (portrait.texture == null)
                return true;

            Vector2 uv = Rect.NormalizedToPoint(portrait.uvRect, Rect.PointToNormalized(rect, point));
            return template.HasVisiblePixel(uv);
        }
    }
}
