using System;
using System.Globalization;
using UnityEngine;

namespace BreedingWorld
{
    public readonly struct StarterPalette
    {
        internal enum ColorFamily { Grey, Black, White, Red, Yellow, Green, Cyan, Blue, Lilac }

        internal static readonly StarterPalette Artwork = new(new Color32(205, 120, 209, 255),
            new Color32(239, 163, 29, 255));
        private static readonly CultureInfo DisplayCulture = CultureInfo.GetCultureInfo("ru-RU");

        public readonly Color32 Fur;
        public readonly Color32 Iris;

        public StarterPalette(Color32 fur, Color32 iris)
        {
            Fur = new Color32(fur.r, fur.g, fur.b, 255);
            Iris = new Color32(iris.r, iris.g, iris.b, 255);
        }

        public string FurHex => ToHex(Fur);
        public string IrisHex => ToHex(Iris);

        internal static string DescribeColor(Color32 color)
        {
            int chroma = Mathf.Max(color.r, color.g, color.b) - Mathf.Min(color.r, color.g, color.b);
            string percent = (chroma * 100f / byte.MaxValue).ToString("0.#", DisplayCulture);
            return $"{ColorFamilyName(ClassifyColor(color))} · {percent}%";
        }

        internal static ColorFamily ClassifyColor(Color32 color)
        {
            int max = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
            int min = Mathf.Min(color.r, Mathf.Min(color.g, color.b));
            // HSV S × V is the RGB channel spread, normalized to the channel range.
            int chroma = (max - min) * 100;
            int value = max * 100;
            if (chroma < 5 * byte.MaxValue)
            {
                if (value < 30 * byte.MaxValue)
                    return ColorFamily.Black;
                if (value > 80 * byte.MaxValue)
                    return ColorFamily.White;
            }
            else if (chroma >= 30 * byte.MaxValue)
            {
                Color.RGBToHSV(color, out float hue, out _, out _);
                // The small offset keeps exact sector boundaries on the upper side after float conversion.
                int sector = Mathf.FloorToInt(hue * 6f + .500001f) % 6;
                return sector switch
                {
                    1 => ColorFamily.Yellow,
                    2 => ColorFamily.Green,
                    3 => ColorFamily.Cyan,
                    4 => ColorFamily.Blue,
                    5 => ColorFamily.Lilac,
                    _ => ColorFamily.Red
                };
            }
            return ColorFamily.Grey;
        }

        internal static string ColorFamilyName(ColorFamily family) => family switch
        {
            ColorFamily.Black => "Черный",
            ColorFamily.White => "Белый",
            ColorFamily.Red => "Красный",
            ColorFamily.Yellow => "Жёлтый",
            ColorFamily.Green => "Зелёный",
            ColorFamily.Cyan => "Циан",
            ColorFamily.Blue => "Синий",
            ColorFamily.Lilac => "Лиловый",
            _ => "Серый"
        };

        public static bool TryParse(string furHex, string irisHex, out StarterPalette palette)
        {
            if (TryParseRgb(furHex, out Color32 fur) && TryParseRgb(irisHex, out Color32 iris))
            {
                palette = new StarterPalette(fur, iris);
                return true;
            }

            palette = default;
            return false;
        }

        private static bool TryParseRgb(string hex, out Color32 rgb)
        {
            rgb = default;
            if (hex == null || hex.Length != 7 || hex[0] != '#' ||
                !int.TryParse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int value))
                return false;

            rgb = new Color32((byte)(value >> 16), (byte)(value >> 8), (byte)value, 255);
            return true;
        }

        private static string ToHex(Color32 color) => $"#{color.r:X2}{color.g:X2}{color.b:X2}";
    }
}
