using Cookin.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cookin.Rendering
{
    /// <summary>Everything worked out about a piece's shape. Safe to build on another thread.</summary>
    public sealed class PieceGeometry
    {
        public readonly FoodPiece Food;
        public readonly PieceSurface Surface;
        public readonly PieceHull Hull;

        public PieceGeometry(FoodPiece food)
        {
            Food = food;
            Surface = PieceSurface.Build(food);
            Hull = new PieceHull(food, Surface);
        }
    }

    /// <summary>The Unity meshes for one piece. They belong to the piece for life, so undo can show it again at once.</summary>
    public sealed class PieceModel
    {
        /// <summary>The piece as it was last written down. While it cooks, the live state is in its CookingGrid.</summary>
        public FoodPiece Food { get; private set; }
        public PieceSurface Surface { get; }
        /// <summary>What the piece was like when last looked at. Undo needs it.</summary>
        public PieceReading Reading { get; set; }
        public PieceHull Hull { get; }
        public double SurfaceArea { get; }
        /// <summary>Submesh 0 is skin, submesh 1 is flesh.</summary>
        public Mesh Display { get; }
        /// <summary>Simplified convex shape for collisions.</summary>
        public Mesh Collision { get; }

        public PieceModel(PieceGeometry geometry)
        {
            Food = geometry.Food;
            Hull = geometry.Hull;
            PieceSurface surface = Surface = geometry.Surface;
            SurfaceArea = surface.Area;

            var normals = new Vector3[surface.Normals.Length];
            for (int i = 0; i < normals.Length; i++) normals[i] = SceneScale.Direction(surface.Normals[i]);
            Display = new Mesh { name = $"Piece {Food.Id}", indexFormat = IndexFormat.UInt32, subMeshCount = 2 };
            Display.SetVertices(ToScene(surface.Positions));
            Display.SetNormals(normals);
            Display.SetTriangles(surface.SkinTriangles, 0);
            Display.SetTriangles(surface.FleshTriangles, 1);
            Display.MarkDynamic();
            PieceReading whole = Reading = PieceReading.Untouched(Food);
            var look = new Vector4[normals.Length];
            Vector4 raw = FoodPalette.Pack(new CellReading(whole.Mean, whole.Mass / whole.RawMass, whole.Starch, whole.Firmness, whole.Browning));
            for (int i = 0; i < look.Length; i++) look[i] = raw;
            Paint(look);

            // Unity wraps these corners itself; the triangles only need to mention every corner.
            Vector3[] corners = ToScene(Hull.Corners);
            var triangles = new int[(corners.Length - 2) * 3];
            for (int i = 0; i < corners.Length - 2; i++)
            {
                triangles[3 * i + 1] = i + 1;
                triangles[3 * i + 2] = i + 2;
            }
            Collision = new Mesh { name = $"Hull {Food.Id}", vertices = corners, triangles = triangles };
        }

        /// <summary>Gives every vertex the state of the food there. The shader turns it into colour.</summary>
        public void Paint(Vector4[] look) => Display.SetUVs(0, look);

        /// <summary>Writes down a new condition of the same piece.</summary>
        public void Record(FoodPiece food) => Food = food;

        static Vector3[] ToScene(Double3[] points)
        {
            var scene = new Vector3[points.Length];
            for (int i = 0; i < scene.Length; i++) scene[i] = SceneScale.ToScene(points[i]);
            return scene;
        }

        public void Destroy()
        {
            Object.Destroy(Display);
            Object.Destroy(Collision);
        }
    }
}
