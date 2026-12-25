using System;
using Cookin.Simulation;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Cookin.Rendering
{
    /// <summary>The flat inside of a piece that has been opened up to look at. The food itself stays whole.</summary>
    public sealed class PieceSlice : IDisposable
    {
        const double ShapeStep = FoodPiece.SampleSize, StateStep = 0.0005, Margin = 0.001;
        static readonly int State = Shader.PropertyToID("_State"), Shape = Shader.PropertyToID("_Shape"), RawColour = Shader.PropertyToID("_BaseColor");
        static Mesh quad;

        readonly GameObject view;
        readonly Material material, source;
        Texture2D shape, state;
        byte[] shapePixels;
        ushort[] statePixels;

        public PieceSlice(Transform piece, Material slice, Color flesh)
        {
            view = new GameObject("Slice", typeof(MeshFilter), typeof(MeshRenderer));
            view.transform.SetParent(piece, false);
            if (!quad) quad = MakeQuad();
            view.GetComponent<MeshFilter>().sharedMesh = quad;
            source = slice;
            material = new Material(slice);
            material.SetColor(RawColour, flesh);
            view.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        static Mesh MakeQuad() => new Mesh
        {
            name = "Slice",
            vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) },
            uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
            triangles = new[] { 0, 2, 1, 2, 3, 1 },
            normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back }
        };

        /// <summary>Draws the cut face. The place and directions are those of the food as it is now, after shrinking.</summary>
        /// <param name="grid">The cooking food, or null when it is raw throughout.</param>
        public void Draw(PieceModel model, CookingGrid grid, Double3 through, Double3 right, Double3 up)
        {
            material.renderQueue = source.renderQueue;
            FoodPiece food = model.Food;
            Squeeze squeeze = model.Shape;
            double left = double.MaxValue, bottom = double.MaxValue, width = double.MinValue, height = double.MinValue;
            foreach (Double3 raw in model.Hull.Corners)
            {
                Double3 corner = squeeze.Apply(raw);
                double u = Double3.Dot(corner - through, right), v = Double3.Dot(corner - through, up);
                left = Math.Min(left, u);
                bottom = Math.Min(bottom, v);
                width = Math.Max(width, u);
                height = Math.Max(height, v);
            }
            left -= Margin;
            bottom -= Margin;
            width += Margin - left;
            height += Margin - bottom;

            int nx = Math.Max(2, (int)Math.Ceiling(width / ShapeStep)), ny = Math.Max(2, (int)Math.Ceiling(height / ShapeStep));
            int sx = Math.Max(2, (int)Math.Ceiling(width / StateStep)), sy = Math.Max(2, (int)Math.Ceiling(height / StateStep));
            Fit(ref shape, ref shapePixels, nx, ny, 1, TextureFormat.R8, Shape);
            Fit(ref state, ref statePixels, sx, sy, 4, TextureFormat.RGBAHalf, State);

            byte[] shapeOut = shapePixels;
            Workers.For(0, ny, y =>
            {
                for (int x = 0; x < nx; x++)
                    shapeOut[x + nx * y] = food.Contains(squeeze.Undo(through + right * (left + width * (x + 0.5) / nx) + up * (bottom + height * (y + 0.5) / ny))) ? byte.MaxValue : (byte)0;
            });
            ushort[] stateOut = statePixels;
            CellReading untouched = Raw(food);
            Workers.For(0, sy, y =>
            {
                for (int x = 0; x < sx; x++)
                {
                    CellReading here = untouched;
                    grid?.TryReadingAt(squeeze.Undo(through + right * (left + width * (x + 0.5) / sx) + up * (bottom + height * (y + 0.5) / sy)), out here);
                    Vector4 packed = FoodPalette.Pack(here);
                    for (int c = 0; c < 4; c++) stateOut[4 * (x + sx * y) + c] = Mathf.FloatToHalf(packed[c]);
                }
            });
            shape.SetPixelData(shapePixels, 0);
            shape.Apply(false);
            state.SetPixelData(statePixels, 0);
            state.Apply(false);

            view.transform.localPosition = SceneScale.ToScene(through + right * (left + 0.5 * width) + up * (bottom + 0.5 * height));
            view.transform.localRotation = Quaternion.LookRotation(SceneScale.Direction(Double3.Cross(right, up)), SceneScale.Direction(up));
            view.transform.localScale = new Vector3((float)width, (float)height, 1f) * SceneScale.UnitsPerMetre;
        }

        static CellReading Raw(FoodPiece food)
        {
            PieceReading whole = PieceReading.Untouched(food);
            return new CellReading(whole.Mean, whole.Mass / whole.RawMass, whole.Starch, whole.Firmness, whole.Browning);
        }

        void Fit<T>(ref Texture2D texture, ref T[] pixels, int width, int height, int channels, TextureFormat format, int slot)
        {
            if (texture && texture.width == width && texture.height == height) return;
            if (texture) Object.Destroy(texture);
            texture = new Texture2D(width, height, format, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            pixels = new T[width * height * channels];
            material.SetTexture(slot, texture);
        }

        public void Dispose()
        {
            Object.Destroy(shape);
            Object.Destroy(state);
            Object.Destroy(material);
            Object.Destroy(view);
        }
    }
}
