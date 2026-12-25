using Cookin.Rendering;
using UnityEngine;

namespace Cookin.Interaction
{
    /// <summary>
    /// Shows the total mass of whatever is resting on the plate, on a small pixel display that needs no font.
    /// </summary>
    public sealed class KitchenScale : MonoBehaviour
    {
        const float Reach = 150f * SceneScale.UnitsPerMillimetre;
        const int Characters = 9, Width = Characters * 4 + 1, Height = 11;

        [SerializeField] Worktop worktop;
        [SerializeField] Renderer plate;
        [SerializeField] Renderer display;
        [SerializeField] Color lit;
        [SerializeField] Color dark;

        Texture2D pixels;
        string shown;

        public double Mass { get; private set; }

        void Awake()
        {
            pixels = new Texture2D(Width, Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            display.material.mainTexture = pixels;
        }

        void OnDestroy()
        {
            Destroy(display.material);
            Destroy(pixels);
        }

        void Update()
        {
            Bounds area = plate.bounds;
            Mass = 0.0;
            foreach (KitchenPiece piece in worktop.Pieces)
            {
                Vector3 centre = piece.CentreOfMass;
                bool over = Mathf.Abs(centre.x - area.center.x) < area.extents.x && Mathf.Abs(centre.z - area.center.z) < area.extents.z
                    && centre.y > area.max.y && centre.y < area.max.y + Reach;
                if (over && !piece.Held) Mass += piece.Reading.Mass;
            }
            Draw(Worktop.Grams(Mass));
        }

        void Draw(string text)
        {
            if (text == shown) return;
            shown = text;
            var colours = new Color[Width * Height];
            for (int i = 0; i < colours.Length; i++) colours[i] = dark;
            int left = Width - 4 * text.Length;
            for (int c = 0; c < text.Length; c++)
            {
                string shape = Shape(text[c]);
                int drop = text[c] == 'g' ? 2 : 0;
                for (int i = 0; i < shape.Length; i++)
                {
                    int x = left + 4 * c + i % 3, y = Height - 4 - drop - i / 3;
                    if (shape[i] == '#' && x >= 0) colours[x + Width * y] = lit;
                }
            }
            pixels.SetPixels(colours);
            pixels.Apply(false);
        }

        /// <summary>Three pixels wide and five high, row by row from the top.</summary>
        static string Shape(char character)
        {
            switch (character)
            {
                case '0': return "####.##.##.####";
                case '1': return ".#.##..#..#.###";
                case '2': return "###..#####..###";
                case '3': return "###..####..####";
                case '4': return "#.##.####..#..#";
                case '5': return "####..###..####";
                case '6': return "####..####.####";
                case '7': return "###..#..#..#..#";
                case '8': return "####.#####.####";
                case '9': return "####.####..####";
                case '.': return ".............#.";
                case 'g': return "####.####..####";
                default: return "...............";
            }
        }
    }
}
