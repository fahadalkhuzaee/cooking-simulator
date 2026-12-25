using System;
using System.Collections.Generic;
using System.Linq;
using Cookin.Rendering;
using Cookin.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cookin.Interaction
{
    /// <summary>Food that belongs together: a potato, or everything that came from one cut.</summary>
    public sealed class Batch
    {
        public readonly int Number;
        public string Name;
        public readonly List<KitchenPiece> Pieces;
        public Place Place;
        /// <summary>Quarter turns about the long side since it was laid down.</summary>
        public int Quarters;

        public Batch(int number, string name, IEnumerable<KitchenPiece> pieces, Place place, int quarters = 0)
        {
            Number = number;
            Name = name;
            Pieces = pieces.ToList();
            Place = place;
            Quarters = quarters;
            foreach (KitchenPiece piece in Pieces) piece.Batch = this;
        }

        public int Count => Pieces.Sum(piece => piece.Count);
        public PotatoKind Kind => Pieces[0].Food.Kind;
        /// <summary>All of it taken as one.</summary>
        public PieceReading Reading => PieceReading.Of(Pieces.Select(piece => (piece.Reading, piece.Count)));
        public string Weight => Story.Grams(Pieces.Sum(piece => piece.Count * piece.Reading.Mass));
    }

    /// <summary>
    /// One piece of food and every other piece just like it, which share its state. Points in the food are given as they were
    /// when it was raw; ToWorld and ToFood allow for shrinking.
    /// </summary>
    public sealed class KitchenPiece
    {
        const int MostAtOnce = 1000;
        static readonly int Glow = Shader.PropertyToID("_Glow"), SlicePlane = Shader.PropertyToID("_Slice");

        readonly Resting resting;
        readonly MaterialPropertyBlock look = new MaterialPropertyBlock();
        /// <summary>Middle of the underside of each one as it was laid, in metres. Null in the drawer.</summary>
        Double3[] spots;
        double floor;
        float rise;
        Matrix4x4[] places = Array.Empty<Matrix4x4>(), slicePlaces = Array.Empty<Matrix4x4>();
        Bounds bounds;
        Quaternion turn = Quaternion.identity;
        PieceSlice slice;
        Vector4 slicePlane;

        public readonly PieceModel Model;
        /// <summary>How many of these there are.</summary>
        public readonly int Count;
        public Batch Batch { get; set; }
        /// <summary>True once it has left the kitchen. Undo can bring it back.</summary>
        public bool Gone { get; set; } = true;
        public FoodPiece Food => Model.Food;
        /// <summary>Null until the piece meets something hot.</summary>
        public PieceCooking Cooking { get; private set; }
        /// <summary>What one piece is like right now.</summary>
        public PieceReading Reading => Model.Reading;
        /// <summary>How much smaller than raw any one length is now, as a share.</summary>
        public double Scale => Model.Shape.Scale;
        /// <summary>Share of the food under the surface of a liquid.</summary>
        public double Sunk { get; private set; }

        public KitchenPiece(PieceModel model, int count)
        {
            Model = model;
            Count = count;
            resting = new Resting(model.Food, model.Surface, model.Hull);
        }

        bool OnSide => (Batch.Quarters & 1) != 0;
        /// <summary>Room it needs as it was raw, in metres.</summary>
        public double Length => resting.Length;
        public double Width => OnSide ? resting.Height : resting.Width;
        public double Height => OnSide ? resting.Width : resting.Height;
        /// <summary>Height as it is now.</summary>
        public double HeightNow => Height - Model.Shape.Shorter;

        public IReadOnlyList<Double3> Spots => spots;
        public bool IsShown => spots != null;

        /// <param name="where">Middle of the underside of each one, or null when it goes into the drawer.</param>
        public void Lay(Double3[] where, double floorHeight)
        {
            spots = where;
            floor = floorHeight;
            rise = 0f;
            Sunk = 0.0;
            FindPlaces();
        }

        /// <summary>The room each one takes up, for laying other food around it.</summary>
        public IEnumerable<Lying> Taken() => spots == null ? Enumerable.Empty<Lying>() : spots.Select(spot => new Lying(spot, Length, Width, Height));

        /// <summary>Height of the underside of one of them now. As food shrinks, what lies on top comes down with it.</summary>
        double Underside(int copy) => floor + (spots[copy].Y - floor) * HeightNow / Height + rise;

        void FindPlaces()
        {
            if (spots == null) return;
            if (places.Length != spots.Length) places = new Matrix4x4[spots.Length];
            var lying = Quaternion.Inverse(Quaternion.LookRotation(SceneScale.Direction(resting.Across), -SceneScale.Direction(resting.Down)));
            turn = Quaternion.Euler(90f * Batch.Quarters, 0f, 0f) * lying;
            Vector3 middle = turn * SceneScale.ToScene(Model.Shape.Apply(resting.Middle));
            for (int i = 0; i < places.Length; i++)
            {
                var centre = new Double3(spots[i].X, Underside(i) + 0.5 * HeightNow, spots[i].Z);
                Vector3 at = SceneScale.ToScene(centre);
                places[i] = Matrix4x4.TRS(at - middle, turn, Vector3.one);
                if (i == 0) bounds = new Bounds(at, Vector3.zero);
                else bounds.Encapsulate(at);
            }
            bounds.Expand((float)(Length + Width + Height) * SceneScale.UnitsPerMetre);
            PlaceSlices();
        }

        /// <summary>The one that stands for all the others.</summary>
        int Typical => spots.Length / 2;
        Vector3 Origin(int copy) => places[copy].GetColumn(3);

        /// <summary>Where one of them is, for the simulation.</summary>
        Placement PlacementOf(int copy) => SceneScale.PlacementOf(Origin(copy), turn, Model.Shape);
        /// <summary>Food in the drawer is somewhere in the open air.</summary>
        public Placement Placement => spots == null ? SceneScale.PlacementOf(new Vector3(0f, -100f, 0f), Quaternion.identity, Model.Shape) : PlacementOf(Typical);
        public Placement[] OtherPlacements()
        {
            if (spots == null) return Array.Empty<Placement>();
            var others = new List<Placement>(spots.Length - 1);
            for (int i = 0; i < spots.Length; i++)
                if (i != Typical) others.Add(PlacementOf(i));
            return others.ToArray();
        }
        /// <summary>Of the middles of all of them, in metres.</summary>
        public double MeanHeight => spots == null ? 0.0 : Enumerable.Range(0, spots.Length).Average(Underside) + 0.5 * HeightNow;
        /// <summary>Of the highest one above the floor it was laid on, before any floating.</summary>
        public double Top => spots == null ? 0.0 : spots.Max(spot => spot.Y - floor) * HeightNow / Height + HeightNow;

        /// <summary>Lifts all of them by the same distance, in metres, when they float.</summary>
        public void Float(double by, double surface)
        {
            if (spots == null) return;
            if (Math.Abs(by - rise) > 1e-5)
            {
                rise = (float)by;
                FindPlaces();
            }
            double under = 0.0;
            for (int i = 0; i < spots.Length; i++) under += Math.Clamp((surface - Underside(i)) / HeightNow, 0.0, 1.0);
            Sunk = under / spots.Length;
        }

        public Vector3 ToWorld(Double3 point, int copy) => places[copy].MultiplyPoint3x4(SceneScale.ToScene(Model.Shape.Apply(point)));
        Double3 ToFoodDirection(Vector3 direction) => SceneScale.ToFoodDirection(Quaternion.Inverse(turn) * direction);
        /// <summary>A direction in the scene as a line through the raw food would follow it.</summary>
        public Double3 AlongInFood(Vector3 direction) => Model.Shape.UndoDirection(ToFoodDirection(direction)).Normalized;

        /// <summary>Finds the nearest of them that a line of sight meets.</summary>
        /// <param name="intoSlice">If the food is opened up, hit its cut face instead of the hidden part in front of it.</param>
        /// <param name="within">Only look this far. Set to the distance found.</param>
        public bool Raycast(Ray ray, bool intoSlice, ref float within, out int copy, out Double3 point, out Double3 normal)
        {
            copy = -1;
            point = normal = default;
            if (spots == null || !bounds.IntersectRay(ray, out float enter) || enter > within) return false;
            Quaternion back = Quaternion.Inverse(turn);
            Vector3 along = back * ray.direction, middle = SceneScale.ToScene(Model.Shape.Apply(resting.Middle));
            float reach = 0.5f * (float)Math.Sqrt(Length * Length + Width * Width + Height * Height) * SceneScale.UnitsPerMetre;
            for (int i = 0; i < places.Length; i++)
            {
                Vector3 from = back * (ray.origin - Origin(i)), apart = middle - from;
                float nearest = Vector3.Dot(apart, along);
                if (nearest - reach > within || (apart - along * nearest).sqrMagnitude > reach * reach) continue;
                if (!Meets(ray, from, i, intoSlice, out Double3 hit, out Double3 hitNormal)) continue;
                float distance = Vector3.Distance(ray.origin, ToWorld(hit, i));
                if (distance >= within) continue;
                (within, copy, point, normal) = (distance, i, hit, hitNormal);
            }
            return copy >= 0;
        }

        bool Meets(Ray ray, Vector3 from, int copy, bool intoSlice, out Double3 point, out Double3 normal)
        {
            if (intoSlice && slice != null)
            {
                Vector3 facing = slicePlane;
                float above = Vector3.Dot(facing, ray.origin - Origin(copy)) - slicePlane.w, fall = -Vector3.Dot(facing, ray.direction);
                if (above > 0f && fall > 1e-4f)
                {
                    from = Quaternion.Inverse(turn) * (ray.GetPoint(above / fall) - Origin(copy));
                    point = Model.Shape.Undo(SceneScale.ToFood(from));
                    normal = ToFoodDirection(facing);
                    if (Food.Contains(point)) return true;
                }
            }
            return Food.Raycast(Model.Shape.Undo(SceneScale.ToFood(from)), AlongInFood(ray.direction), out point, out normal);
        }

        /// <summary>The state of the food at a point on or just under its surface.</summary>
        public CellReading At(Double3 point, Double3 normal)
        {
            if (Cooking == null) return new CellReading(Reading.Mean, 1.0 - Reading.SteamLost / Reading.RawMass, Reading.Starch, Reading.Firmness, Reading.Browning);
            return slice != null ? Cooking.Grid.ReadingAt(point) : Cooking.Grid.ReadingOf(Cooking.Grid.NodeUnder(point, normal));
        }

        public bool IsOpen => slice != null;

        public void Highlight(bool on) => look.SetFloat(Glow, on ? 1f : 0f);

        /// <summary>Takes on the results of the last stretch of cooking.</summary>
        public void Take(PieceCooking cooking)
        {
            Cooking = cooking;
            Model.Reading = cooking.Reading;
            Model.Paint(cooking.Look);
            Model.Reshape(cooking.Grid.Shape);
            FindPlaces();
        }

        /// <summary>Writes the live state into the food itself, before it is cut, copied or saved. Safe on another thread while nothing cooks.</summary>
        public FoodPiece Settle()
        {
            if (Cooking != null) Model.Record(Cooking.Grid.Snapshot());
            return Food;
        }

        /// <summary>Lets go of the live state once it is written down. It is worked out again when needed.</summary>
        public void Rest()
        {
            Settle();
            Cooking = null;
            HideSlice();
            Highlight(false);
        }

        /// <summary>Opens the food to show its inside, cut by an upright plane facing the viewer.</summary>
        /// <param name="along">Where to cut: -1 at the near side, 0 in the middle, 1 at the far side.</param>
        public void ShowSlice(Material material, Color flesh, Vector3 viewDirection, float along)
        {
            if (spots == null) return;
            var away = new Vector3(viewDirection.x, 0f, viewDirection.z);
            away = away.sqrMagnitude < 1e-4f ? Vector3.forward : away.normalized;
            Double3 inward = ToFoodDirection(away), up = ToFoodDirection(Vector3.up), right = ToFoodDirection(Vector3.Cross(Vector3.up, away));
            double near = double.MaxValue, far = double.MinValue;
            foreach (Double3 corner in Model.Hull.Corners)
            {
                double at = Double3.Dot(Model.Shape.Apply(corner) - Food.CentreOfMass, inward);
                near = Math.Min(near, at);
                far = Math.Max(far, at);
            }
            Double3 through = Food.CentreOfMass + inward * (along < 0f ? -along * near : along * far);
            slice ??= new PieceSlice(material, flesh);
            slice.Draw(Model, Cooking?.Grid, through, right, up);
            PlaceSlices();

            // The shader hides what lies on the viewer's side of the plane, measured from each one's own origin.
            Vector3 facing = -away;
            slicePlane = new Vector4(facing.x, facing.y, facing.z, Vector3.Dot(facing, turn * SceneScale.ToScene(through)));
            look.SetVector(SlicePlane, slicePlane);
        }

        void PlaceSlices()
        {
            if (slice == null) return;
            if (slicePlaces.Length != places.Length) slicePlaces = new Matrix4x4[places.Length];
            for (int i = 0; i < places.Length; i++) slicePlaces[i] = places[i] * slice.Place;
        }

        public void HideSlice()
        {
            if (slice == null) return;
            slice.Dispose();
            slice = null;
            look.SetVector(SlicePlane, Vector4.zero);
        }

        /// <summary>Draws all of them for this frame.</summary>
        public void Draw(Material skin, Material flesh)
        {
            if (spots == null) return;
            var how = new RenderParams(skin) { matProps = look, worldBounds = bounds, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true };
            DrawMany(how, Model.Display, 0, places);
            how.material = flesh;
            DrawMany(how, Model.Display, 1, places);
            if (slice == null) return;
            DrawMany(new RenderParams(slice.Material) { worldBounds = bounds, shadowCastingMode = ShadowCastingMode.Off }, PieceSlice.Quad, 0, slicePlaces);
        }

        static void DrawMany(RenderParams how, Mesh mesh, int part, Matrix4x4[] where)
        {
            if (mesh.GetIndexCount(part) == 0) return;
            for (int start = 0; start < where.Length; start += MostAtOnce) Graphics.RenderMeshInstanced(how, mesh, part, where, Math.Min(MostAtOnce, where.Length - start), start);
        }

        public Vector3 Middle(int copy) => places[copy].MultiplyPoint3x4(SceneScale.ToScene(Food.CentreOfMass));
        public Vector3 Middle() => spots == null ? Vector3.zero : bounds.center;

        public void Destroy()
        {
            HideSlice();
            Model.Destroy();
        }
    }
}
