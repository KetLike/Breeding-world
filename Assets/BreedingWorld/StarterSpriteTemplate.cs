using System;
using UnityEngine;

namespace BreedingWorld
{
    public enum StarterEye { Squint, Wide, Slit, Relaxed }
    public enum StarterMouth { Cat, Smile, Grin, Surprise, Laugh, Frown, Neutral, Smirk }

    public sealed class StarterSpriteTemplate
    {
        public const int CanvasSize = 1254;
        private const float PortraitSize = 1178f;
        private const float PortraitTop = 2f;
        internal static readonly Rect PortraitUv = new(38f / CanvasSize,
            (CanvasSize - PortraitTop - PortraitSize) / CanvasSize, PortraitSize / CanvasSize, PortraitSize / CanvasSize);
        internal const float PortraitFloor = (1090f - PortraitTop) / PortraitSize;

        private static readonly RectInt EyeSlot = new(220, 374, 440, 419);
        private static readonly RectInt MouthSlot = new(305, 793, 229, 126);
        private const int EyeCount = 4;
        private const int MouthCount = 8;
        private const int EyeColumns = 2;
        private const int MouthColumns = 4;

        private readonly Color32[] body = ReadLayer("Body", CanvasSize, CanvasSize);
        private readonly Color32[] furMask = ReadLayer("FurMask", CanvasSize, CanvasSize);
        private readonly Color32[] eyes = ReadLayer("Eyes", EyeSlot.width * EyeColumns, EyeSlot.height * 2);
        private readonly Color32[] eyeFurMask = ReadLayer("EyeFurMask", EyeSlot.width * EyeColumns, EyeSlot.height * 2);
        private readonly Color32[] irisMask = ReadLayer("IrisMask", EyeSlot.width * EyeColumns, EyeSlot.height * 2);
        private readonly Color32[] mouths = ReadLayer("Mouths", MouthSlot.width * MouthColumns, MouthSlot.height * 2);
        private readonly Color32[] mouthFurMask = ReadLayer("MouthFurMask", MouthSlot.width * MouthColumns, MouthSlot.height * 2);

        internal bool HasVisiblePixel(Vector2 uv)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt(uv.x * CanvasSize), 0, CanvasSize - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt(uv.y * CanvasSize), 0, CanvasSize - 1);
            return body[y * CanvasSize + x].a >= 128;
        }

        // The caller owns the generated texture. Expression cels share a fixed anchor on the body.
        public Texture2D CreateTexture(StarterPalette palette, StarterEye eye = StarterEye.Squint,
            StarterMouth mouth = StarterMouth.Cat) => CreateTexture(palette, eye, mouth, 1);

        internal Texture2D CreateThumbnail(StarterPalette palette, StarterEye eye, StarterMouth mouth) =>
            CreateTexture(palette, eye, mouth, 11);

        private Texture2D CreateTexture(StarterPalette palette, StarterEye eye, StarterMouth mouth, int step)
        {
            Color32[] pixels = Compose(palette, eye, mouth, step);
            int size = CanvasSize / step;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = $"Starter {palette.FurHex} {palette.IrisHex} {eye} {mouth}",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return texture;
        }

        internal Color32[] Compose(StarterPalette palette, StarterEye eye, StarterMouth mouth) =>
            Compose(palette, eye, mouth, 1);

        private Color32[] Compose(StarterPalette palette, StarterEye eye, StarterMouth mouth, int step)
        {
            if ((uint)eye >= EyeCount)
                throw new ArgumentOutOfRangeException(nameof(eye));
            if ((uint)mouth >= MouthCount)
                throw new ArgumentOutOfRangeException(nameof(mouth));

            var furColors = RgbRamp.ForFur(palette.Fur);
            var irisColors = new RgbRamp(StarterPalette.Artwork.Iris, palette.Iris);
            int size = CanvasSize / step;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                int source = (y * step + step / 2) * CanvasSize + step / 2;
                int target = y * size;
                for (int x = 0; x < size; x++, source += step, target++)
                    pixels[target] = furMask[source].a != 0 ? furColors.Apply(body[source]) : body[source];
            }

            Blit(pixels, step, eyes, EyeSlot, EyeColumns, (int)eye, (eyeFurMask, furColors), (irisMask, irisColors));
            Blit(pixels, step, mouths, MouthSlot, MouthColumns, (int)mouth, (mouthFurMask, furColors));

            return pixels;
        }

        private static Color32[] ReadLayer(string name, int width, int height)
        {
            var texture = Resources.Load<Texture2D>("BreedingWorld/Starter/" + name);
            if (texture == null || !texture.isReadable || texture.width != width || texture.height != height)
                throw new InvalidOperationException($"Starter layer {name} must be a readable {width}×{height} texture.");

            return texture.GetPixels32();
        }

        private static void Blit(Color32[] pixels, int step, Color32[] atlas, RectInt slot, int columns, int frame,
            (Color32[] Mask, RgbRamp Colors) fur = default, (Color32[] Mask, RgbRamp Colors) iris = default)
        {
            int stride = slot.width * columns;
            int frameLeft = frame % columns * slot.width;
            int frameBottom = atlas.Length / stride - (frame / columns + 1) * slot.height;
            int slotBottom = CanvasSize - slot.yMax;
            int size = CanvasSize / step;
            int sampleOffset = step / 2;
            int FirstSampleAtOrAfter(int coordinate) => (coordinate - sampleOffset + step - 1) / step;
            int left = FirstSampleAtOrAfter(slot.xMin);
            int right = FirstSampleAtOrAfter(slot.xMax);
            int bottom = FirstSampleAtOrAfter(slotBottom);
            int top = FirstSampleAtOrAfter(CanvasSize - slot.yMin);
            for (int y = bottom; y < top; y++)
            {
                int sourceY = frameBottom + y * step + sampleOffset - slotBottom;
                int source = sourceY * stride + frameLeft + left * step + sampleOffset - slot.x;
                int target = y * size + left;
                for (int x = left; x < right; x++, source += step, target++)
                {
                    Color32 pixel = atlas[source];
                    if (pixel.a == 0)
                        continue;

                    if (iris.Mask != null && iris.Mask[source].a != 0)
                        pixel = iris.Colors.Apply(pixel);
                    else if (fur.Mask != null && fur.Mask[source].a != 0)
                        pixel = fur.Colors.Apply(pixel);

                    pixel.a = pixels[target].a;
                    pixels[target] = pixel;
                }
            }
        }

        private readonly struct RgbRamp
        {
            private const int FurMidpoint = 175;
            private const int FurHighlightPercent = 35;
            private const int FurLightnessLimit = 230;

            private readonly Color32[] tones;

            internal RgbRamp(Color32 reference, Color32 color)
            {
                // The authored iris color keeps the original artwork.
                tones = reference.r == color.r && reference.g == color.g && reference.b == color.b
                    ? null
                    : BuildTones(color, Lightness(reference), 100);
            }

            private RgbRamp(Color32[] tones) => this.tones = tones;

            internal static RgbRamp ForFur(Color32 color)
            {
                int lightness = Lightness(color);
                if (lightness > FurLightnessLimit)
                {
                    color = new Color32((byte)(color.r * FurLightnessLimit / lightness),
                        (byte)(color.g * FurLightnessLimit / lightness),
                        (byte)(color.b * FurLightnessLimit / lightness), 255);
                    lightness = Lightness(color);
                }

                int highlightPercent = Math.Min(FurHighlightPercent,
                    (FurLightnessLimit - lightness) * 100 / (255 - lightness));
                return new RgbRamp(BuildTones(color, FurMidpoint, highlightPercent));
            }

            private static Color32[] BuildTones(Color32 color, int midpoint, int highlightPercent)
            {
                var tones = new Color32[256];
                for (int tone = 0; tone < tones.Length; tone++)
                {
                    tones[tone] = new Color32(Shade(color.r, tone, midpoint, highlightPercent),
                        Shade(color.g, tone, midpoint, highlightPercent),
                        Shade(color.b, tone, midpoint, highlightPercent), 255);
                }

                return tones;
            }

            internal Color32 Apply(Color32 pixel)
            {
                if (tones == null)
                    return pixel;

                Color32 shaded = tones[Lightness(pixel)];
                shaded.a = pixel.a;
                return shaded;
            }

            private static int Lightness(Color32 color) => (54 * color.r + 183 * color.g + 19 * color.b + 128) >> 8;

            private static byte Shade(int color, int tone, int midpoint, int highlightPercent) => (byte)(tone <= midpoint
                ? tone * color / midpoint
                : color + (tone - midpoint) * (255 - color) * highlightPercent / ((255 - midpoint) * 100));
        }
    }
}
