using UnityEngine;

namespace BreedingWorld
{
    internal static class StarterColorInheritance
    {
        internal static Color32 Inherit(Color32 first, Color32 second)
        {
            Color32 inherited = Random.Range(0, 100) switch
            {
                < 30 => first,
                < 60 => second,
                _ => Mix(first, second, Random.Range(.25f, .75f))
            };

            return Random.Range(0, 100) switch
            {
                < 90 => inherited,
                < 99 => MinorMutation(inherited),
                _ => MajorMutation(inherited)
            };
        }

        private static Color32 Mix(Color32 first, Color32 second, float weight)
        {
            Color.RGBToHSV(first, out float firstHue, out float firstSaturation, out float firstValue);
            Color.RGBToHSV(second, out float secondHue, out float secondSaturation, out float secondValue);

            float hue = firstSaturation == 0f ? secondHue : firstHue;
            if (firstSaturation > 0f && secondSaturation > 0f)
            {
                float arc = Mathf.DeltaAngle(firstHue * 360f, secondHue * 360f);
                if (Mathf.Abs(arc) == 180f && Random.Range(0, 2) == 0)
                    arc = -arc;
                hue += arc * weight / 360f;
            }

            return ToRgb(hue, Mathf.Lerp(firstSaturation, secondSaturation, weight),
                Mathf.Lerp(firstValue, secondValue, weight));
        }

        private static Color32 MinorMutation(Color32 inherited)
        {
            Color.RGBToHSV(inherited, out float hue, out float saturation, out float value);
            int component = value == 0f ? 2 : Random.Range(saturation == 0f ? 1 : 0, 3);
            if (component == 2)
                return ToRgb(hue, saturation, Shift(value));

            Color32 mutated = component == 0
                ? ToRgb(hue + SignedOffset(5f, 20f) / 360f, saturation, value)
                : ToRgb(saturation == 0f ? Random.value : hue, Shift(saturation), value);

            // A small hue or saturation change can round back to the same 8-bit color.
            return mutated.Equals(inherited) ? ToRgb(hue, saturation, Shift(value)) : mutated;
        }

        private static Color32 MajorMutation(Color32 inherited)
        {
            Color.RGBToHSV(inherited, out _, out _, out float value);
            float hue = Random.value;
            float saturation = Random.Range(.5f, 1f);
            float brightness = Mathf.Clamp(value + Random.Range(-.08f, .08f), .08f, 1f);
            return ToRgb(hue, saturation, brightness);
        }

        private static float Shift(float value)
        {
            float offset = SignedOffset(.05f, .12f);
            float shifted = value + offset;
            return shifted < 0f || shifted > 1f ? value - offset : shifted;
        }

        private static float SignedOffset(float min, float max)
        {
            float amount = Random.Range(min, max);
            return Random.Range(0, 2) == 0 ? -amount : amount;
        }

        private static Color32 ToRgb(float hue, float saturation, float value)
            => Color.HSVToRGB(Mathf.Repeat(hue, 1f), saturation, value);
    }
}
