using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BreedingWorld
{
    internal sealed class NurseryUI
    {
        internal static readonly (CreatureTrait Trait, string Label)[] InspectorTraits =
        {
            (CreatureTrait.Exterior, "Экстерьер"),
            (CreatureTrait.Plasticity, "Пластика"),
            (CreatureTrait.Composure, "Самообладание"),
            (CreatureTrait.Reaction, "Реакция"),
            (CreatureTrait.Accuracy, "Точность"),
            (CreatureTrait.Control, "Контроль")
        };

        internal static readonly Color Ink = Hex(0x09111e);
        internal static readonly Color Panel = Hex(0x111e30);
        internal static readonly Color Recess = Hex(0x12283a);
        internal static readonly Color Line = Hex(0x29475e);
        internal static readonly Color Trace = Hex(0x438197);
        internal static readonly Color Selected = Hex(0x255672);
        internal static readonly Color Cream = Hex(0xe8f5ff);
        internal static readonly Color Muted = Hex(0xa4bcd0);
        internal static readonly Color Apricot = Hex(0xffc493);
        internal static readonly Color Lilac = Hex(0xcbb9fa);
        internal static readonly Color Mint = Hex(0x7ae9ed);

        private readonly Font font;
        private readonly Sprite corners;
        private readonly Texture2D grid;

        internal NurseryUI()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var texture = new Texture2D(17, 17, TextureFormat.RGBA32, false);
            texture.name = "Panel corners";
            texture.filterMode = FilterMode.Point;
            for (int y = 0; y < 17; y++)
            for (int x = 0; x < 17; x++)
            {
                int a = Mathf.Min(x, 16 - x);
                int b = Mathf.Min(y, 16 - y);
                texture.SetPixel(x, y, a + b < 6 ? Color.clear : Color.white);
            }
            texture.Apply();
            corners = Sprite.Create(texture, new Rect(0, 0, 17, 17), new Vector2(.5f, .5f),
                100, 0, SpriteMeshType.FullRect, new Vector4(8, 8, 8, 8));

            const int gridSize = 32;
            grid = new Texture2D(gridSize, gridSize, TextureFormat.RGBA32, false)
            {
                name = "Genoscope grid",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            };
            var pixels = new Color32[gridSize * gridSize];
            for (int i = 0; i < gridSize; i++)
                pixels[i] = pixels[i * gridSize] = new Color32(255, 255, 255, 66);
            pixels[0] = new Color32(255, 255, 255, 150);
            grid.SetPixels32(pixels);
            grid.Apply();
        }

        internal static Color Hex(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);

        internal static string CoinAmount(int amount)
        {
            string unit = amount % 100 is >= 11 and <= 14 ? "монет" : (amount % 10) switch
            {
                1 => "монета",
                2 or 3 or 4 => "монеты",
                _ => "монет"
            };
            return $"{amount} {unit}";
        }

        internal static RectTransform Place(Transform parent, string name, Rect bounds)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(bounds.x, -bounds.y);
            rect.sizeDelta = bounds.size;
            return rect;
        }

        internal Image Block(Transform parent, string name, Rect bounds, Color color, bool cutCorners = true)
        {
            var image = Place(parent, name, bounds).gameObject.AddComponent<Image>();
            if (cutCorners)
            {
                image.sprite = corners;
                image.type = Image.Type.Sliced;
            }
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal RectTransform Frame(Transform parent, string name, Rect bounds)
        {
            var rect = Block(parent, name, bounds, Line).rectTransform;
            Block(rect, "Interior", new Rect(2, 2, bounds.width - 4, bounds.height - 4), Panel);
            Block(rect, "Top trace", new Rect(11, 0, Mathf.Min(62, bounds.width * .29f), 2), Trace, false);
            Block(rect, "Bottom trace", new Rect(bounds.width - 47, bounds.height - 2, 36, 2), Trace, false);
            return rect;
        }

        internal void Grid(Transform parent, Rect bounds, Color tint, float spacing = 32)
        {
            var dots = Picture(parent, "Grid", bounds, grid);
            dots.color = tint;
            dots.uvRect = new Rect(0, 0, bounds.width / spacing, bounds.height / spacing);
        }

        internal void Reticle(Transform parent, Rect bounds, Color color)
        {
            const float length = 9;
            const float stroke = 1;
            for (int i = 0; i < 4; i++)
            {
                bool right = i % 2 != 0;
                bool bottom = i >= 2;
                float x = right ? bounds.xMax : bounds.xMin;
                float y = bottom ? bounds.yMax : bounds.yMin;
                Block(parent, "Reticle", new Rect(right ? x - length : x, bottom ? y - stroke : y, length, stroke),
                    color, false);
                Block(parent, "Reticle", new Rect(right ? x - stroke : x, bottom ? y - length : y, stroke, length),
                    color, false);
            }
        }

        internal void Well(Transform parent, string name, Rect bounds)
        {
            Block(parent, name, bounds, Recess);
            Grid(parent, new Rect(bounds.x + 6, bounds.y + 6, bounds.width - 12, bounds.height - 12), Line, 20);
            Reticle(parent, new Rect(bounds.x + 6, bounds.y + 6, bounds.width - 12, bounds.height - 12), Trace);
        }

        internal void Release()
        {
            Object.Destroy(corners.texture);
            Object.Destroy(corners);
            Object.Destroy(grid);
        }

        internal Text Label(Transform parent, string value, Rect bounds, int size, Color color,
            TextAnchor alignment = TextAnchor.MiddleLeft, bool bold = false)
        {
            var label = Place(parent, value, bounds).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = alignment;
            label.color = color;
            label.text = value;
            label.raycastTarget = false;
            return label;
        }

        internal Button Button(Transform parent, string name, Rect bounds, Color color, UnityAction action)
        {
            var face = Block(parent, name, bounds, color);
            face.raycastTarget = true;
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            // Tint multiplies the underlying Image color. This makes hover, focus and press
            // work consistently for both light action buttons and dark portrait cards.
            colors.normalColor = new Color(.89f, .89f, .89f);
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.72f, .72f, .72f);
            colors.disabledColor = new Color(.57f, .57f, .57f);
            colors.fadeDuration = .08f;
            button.colors = colors;
            button.onClick.AddListener(action);
            return button;
        }

        internal RawImage Picture(Transform parent, string name, Rect bounds, Texture texture = null)
        {
            var image = Place(parent, name, bounds).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            image.enabled = texture != null;
            return image;
        }

        internal static void SetPicture(RawImage image, Texture texture)
        {
            image.texture = texture;
            image.enabled = texture != null;
        }

        internal static Texture2D BuildFizzFoodIcon() => MakePixelIcon("Корм для Физзов", new[]
        {
            "...oooooo...",
            "...oHHHHo...",
            "..oOOOOOOo..",
            "..oHHHHHHo..",
            ".oHHHHHHHHo.",
            ".oHssssssHo.",
            ".oHsCCCCsHo.",
            ".oHsCCCCsHo.",
            ".oHssssssHo.",
            ".oHHHHHHHHo.",
            ".oOOOOOOOOo.",
            "..oooooooo.."
        }, "oHOsC", new[] { Hex(0x73583f), Hex(0xffdb9f), Hex(0xb37b4a), Hex(0x729165), Hex(0xffefce) });

        internal static Texture2D BuildFizzSpeciesIcon() => MakePixelIcon(CreatureSpecies.Fizz.Name, new[]
        {
            "...............",
            ".....#####.....",
            "....#LLLLL#....",
            "...#LLLLLLL#...",
            "..#LLLLLLLLL#..",
            ".#LLLWWWWWLLL#.",
            ".#LLWWMWWWWLL#.",
            ".#LLWWMWWWWLL#.",
            ".#LLLWWWWWLLL#.",
            ".#LLLLLLLLLLL#.",
            ".#LLLL###LLLL#.",
            "..#LLLLLLLLL#..",
            "..###LLL###L#..",
            "...#########...",
            "..............."
        }, "#LWM", new[] { Ink, Lilac, Cream, Hex(0x694d81) });

        internal static Texture2D MakePixelIcon(string name, string[] rows, string keys, Color[] colors)
        {
            var texture = new Texture2D(rows[0].Length, rows.Length, TextureFormat.RGBA32, false);
            texture.name = name;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[0].Length; x++)
            {
                int key = keys.IndexOf(rows[y][x]);
                texture.SetPixel(x, rows.Length - y - 1, key < 0 ? Color.clear : colors[key]);
            }
            texture.Apply();
            return texture;
        }
    }
}
