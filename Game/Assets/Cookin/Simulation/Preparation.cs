using System;
using System.Collections.Generic;
using System.Linq;

namespace Cookin.Simulation
{
    /// <summary>What a cut or a peeling left on the board.</summary>
    public sealed class Prepared
    {
        /// <summary>Why nothing was done, or null.</summary>
        public string Refusal;
        /// <summary>The pieces that were wanted, and what came off.</summary>
        public List<Share> Pieces = new List<Share>(), Rest = new List<Share>();
    }

    /// <summary>
    /// Named cuts, made the way kitchens teach them: square the food off, then cut the block into equal pieces. Everything
    /// goes through the same cutter as any other cut, so what comes off and what stays always add up.
    /// </summary>
    public static class Preparation
    {
        /// <summary>Depth of a peeler's cut, in metres.</summary>
        public static readonly PhysicalValue PeelDepth = new PhysicalValue(0.0012, "m", "Our estimate for a hand peeler", "takes about a tenth of the weight", DataStatus.Estimated);
        /// <summary>Every piece of cooked food is different, so each has to be worked out on its own. In a browser this many still run.</summary>
        public const int MostCookedPieces = 80;
        /// <summary>Slices with less than this share of the largest one go to the rest.</summary>
        const double SmallestEnd = 0.25;
        const double Millimetre = 0.001;

        static readonly Double3[] Axes = { new Double3(1, 0, 0), new Double3(0, 1, 0), new Double3(0, 0, 1) };

        static readonly Dictionary<PotatoKind, FoodPiece> ordinary = new Dictionary<PotatoKind, FoodPiece>();

        /// <summary>Making a potato takes far longer than cutting it, so each kind is made only once.</summary>
        static FoodPiece Ordinary(PotatoKind kind)
        {
            lock (ordinary)
            {
                if (!ordinary.TryGetValue(kind, out FoodPiece potato)) ordinary[kind] = potato = FoodPiece.CreatePotato(0, new PotatoShape(), kind);
                return potato;
            }
        }

        /// <summary>One full piece of a cut from the middle of an ordinary potato, on whole cells.</summary>
        internal static FoodPiece Example(PotatoKind kind, NamedCut cut)
        {
            FoodPiece potato = Ordinary(kind);
            int id = 1;
            switch (cut.Form)
            {
                case CutForm.Block:
                    var size = new Double3(cut.Longest.Value, cut.Thickness.Value, cut.Width.Value);
                    Double3 corner = Whole(new Double3(-0.5 * size.X, 0.003 - 0.5 * size.Y, -0.5 * size.Z));
                    return CarveOut(potato, new Box(corner, corner + size), null, ref id);
                case CutForm.Slice:
                    var low = new Double3(0.0, -0.1, -0.1);
                    return CarveOut(potato, new Box(low, new Double3(cut.Thickness.Value, 0.1, 0.1)), null, ref id);
                default:
                    return ShareOut(potato, cut.Parts, ref id)[0];
            }
        }

        static Double3 Whole(Double3 p) => new Double3(Math.Floor(p.X / Millimetre + 1e-6), Math.Floor(p.Y / Millimetre + 1e-6), Math.Floor(p.Z / Millimetre + 1e-6)) * Millimetre;

        /// <summary>Why food cannot be cut like this, judged by its size alone. Null when it can.</summary>
        /// <param name="scale">How much smaller than raw any one length is now, as a share.</param>
        public static string WhyNot(FoodPiece piece, double scale, NamedCut cut)
        {
            switch (cut.Form)
            {
                case CutForm.Lengthwise:
                    return IsUncut(piece) ? null : "Only a whole potato can be cut this way.";
                case CutForm.Slice:
                    Double3 half = piece.Bounds.HalfSize;
                    double length = 2.0 * scale * Math.Max(half.X, Math.Max(half.Y, half.Z));
                    return length >= 2.0 * cut.Thickness.Value ? null : $"Too short for slices of {cut.SizeText}.";
                default:
                    return Fit(piece, scale, cut, true) != null ? null : $"Too small. {cut.Name} needs {cut.SizeText}.";
            }
        }

        static bool IsUncut(FoodPiece piece)
        {
            foreach (Face face in piece.Faces)
                if (!(face.Surface is PotatoSurface || face.Surface is PeeledSurface || face.Surface is PeelSurface)) return false;
            return true;
        }

        /// <summary>Cuts food up.</summary>
        /// <param name="scales">For each share, how much smaller than raw any one length is now.</param>
        public static Prepared Cut(IReadOnlyList<Share> food, IReadOnlyList<double> scales, NamedCut cut, ref int nextId)
        {
            var result = new Prepared();
            string refusal = null;
            bool changed = false;
            for (int i = 0; i < food.Count; i++)
            {
                FoodPiece piece = food[i].Piece;
                string why = WhyNot(piece, scales[i], cut);
                Prepared one = why == null ? CutOne(piece, scales[i], cut, ref nextId) : null;
                if (one == null || one.Refusal != null)
                {
                    // A short last piece can be too small for a cut that suits the others.
                    refusal ??= why ?? one.Refusal;
                    result.Rest.Add(food[i]);
                    continue;
                }
                changed |= one.Rest.Count > 0 || one.Pieces.Sum(share => share.Count) > 1;
                foreach (Share made in one.Pieces) result.Pieces.Add(new Share(made.Piece, made.Count * food[i].Count));
                foreach (Share left in one.Rest) result.Rest.Add(new Share(left.Piece, left.Count * food[i].Count));
            }
            if (result.Pieces.Count == 0) return new Prepared { Refusal = refusal };
            if (!changed) return new Prepared { Refusal = "It is already cut like that." };
            result.Pieces = Together(result.Pieces);
            result.Rest = Together(result.Rest);
            if (result.Pieces.Count > MostCookedPieces)
                return new Prepared { Refusal = $"That makes {result.Pieces.Count} different pieces, and {MostCookedPieces} is the most that can be followed. Choose a larger cut." };
            return result;
        }

        static Prepared CutOne(FoodPiece piece, double scale, NamedCut cut, ref int id)
        {
            var made = new Prepared();
            if (cut.Form == CutForm.Lengthwise)
            {
                made.Pieces.AddRange(ShareOut(piece, cut.Parts, ref id).Select(part => new Share(part, 1)));
                return made;
            }
            if (cut.Form == CutForm.Slice)
            {
                Slice(piece, cut.Thickness.Value / scale, made, ref id);
                return made;
            }

            Grid grid = Fit(piece, scale, cut, false);
            var rest = new List<FoodPiece>();
            FoodPiece block = CarveOut(piece, grid.Box, rest, ref id);
            made.Rest.AddRange(rest.Select(part => new Share(part, 1)));
            if (piece.IsRaw && grid.IsWhole)
            {
                // Raw flesh is the same everywhere, so every piece of the block is the same as the one in its corner.
                FoodPiece first = CarveOut(block, new Box(grid.Box.Min, grid.Box.Min + grid.Step), null, ref id);
                if (first.SampleCount * grid.Count != block.SampleCount) throw new InvalidOperationException("The pieces do not add up to the block.");
                made.Pieces.Add(new Share(first, grid.Count));
                return made;
            }
            if (grid.Count > MostCookedPieces)
                return new Prepared { Refusal = $"That makes {grid.Count} pieces, each cooked differently, and {MostCookedPieces} is the most that can be followed. Choose a larger cut." };
            var parts = new List<FoodPiece> { block };
            for (int axis = 0; axis < 3; axis++)
            {
                double start = Along(grid.Box.Min, axis), step = Along(grid.Step, axis);
                int count = axis == 0 ? grid.X : axis == 1 ? grid.Y : grid.Z;
                var planes = Enumerable.Range(1, count - 1).Select(i => start + i * step).ToList();
                var next = new List<FoodPiece>();
                foreach (FoodPiece part in parts) next.AddRange(Split(part, Axes[axis], planes, ref id));
                parts = next;
            }
            made.Pieces.AddRange(parts.Select(part => new Share(part, 1)));
            return made;
        }

        static double Along(Double3 p, int axis) => axis == 0 ? p.X : axis == 1 ? p.Y : p.Z;

        static void Slice(FoodPiece piece, double thickness, Prepared made, ref int id)
        {
            Double3 half = piece.Bounds.HalfSize;
            int axis = half.X >= half.Y - 1e-9 && half.X >= half.Z - 1e-9 ? 0 : half.Y >= half.Z ? 1 : 2;
            double low = Along(piece.Bounds.Min, axis), length = 2.0 * Along(half, axis);
            int count = (int)Math.Floor(length / thickness + 1e-6);
            // What is over is shared between the two ends, on whole samples.
            double start = low + Math.Floor(0.5 * (length - count * thickness) / FoodPiece.SampleSize + 1e-6) * FoodPiece.SampleSize;
            var planes = Enumerable.Range(0, count + 1).Select(i => start + i * thickness).ToList();
            List<FoodPiece> parts = Split(piece, Axes[axis], planes, ref id);
            double largest = parts.Max(part => part.Volume);
            foreach (FoodPiece part in parts)
                (IsFullSlice(part) ? made.Pieces : made.Rest).Add(new Share(part, 1));

            bool IsFullSlice(FoodPiece part)
            {
                double at = Along(part.CentreOfMass, axis);
                return at > planes[0] && at < planes[count] && part.Volume >= SmallestEnd * largest;
            }
        }

        /// <summary>Cuts along many parallel planes, halving each time, which is far quicker than one after the other.</summary>
        static List<FoodPiece> Split(FoodPiece piece, Double3 normal, List<double> planes, ref int id)
        {
            if (planes.Count == 0) return new List<FoodPiece> { piece };
            int middle = planes.Count / 2;
            CutResult cut = Cutter.Apply(piece, new PlaneSurface(normal, planes[middle]), ref id, false, 0.0);
            List<double> below = planes.GetRange(0, middle), above = planes.GetRange(middle + 1, planes.Count - middle - 1);
            var parts = new List<FoodPiece>();
            if (!cut.Succeeded)
            {
                // The plane passes the piece by, so only the planes on the piece's own side are left to try.
                return Split(piece, normal, Double3.Dot(piece.CentreOfMass, normal) < planes[middle] ? below : above, ref id);
            }
            foreach (FoodPiece part in cut.Kept) parts.AddRange(Split(part, normal, below, ref id));
            foreach (FoodPiece part in cut.Removed) parts.AddRange(Split(part, normal, above, ref id));
            return parts;
        }

        /// <summary>Planes through the middle, all along the length.</summary>
        static List<FoodPiece> ShareOut(FoodPiece piece, int parts, ref int id)
        {
            var pieces = new List<FoodPiece> { piece };
            Double3 middle = piece.CentreOfMass;
            for (int i = 0; i < parts / 2; i++)
            {
                double angle = Math.PI * i / (parts / 2);
                var plane = PlaneSurface.Through(middle, new Double3(0.0, Math.Sin(angle), Math.Cos(angle)));
                var next = new List<FoodPiece>();
                foreach (FoodPiece one in pieces)
                {
                    CutResult cut = Cutter.Apply(one, plane, ref id, false, 0.0);
                    if (cut.Succeeded)
                    {
                        next.AddRange(cut.Kept);
                        next.AddRange(cut.Removed);
                    }
                    else next.Add(one);
                }
                pieces = next;
            }
            return pieces;
        }

        /// <summary>Takes the skin off, in strips along the length.</summary>
        public static Prepared Peel(IReadOnlyList<Share> food, IReadOnlyList<double> scales, ref int nextId)
        {
            var result = new Prepared();
            for (int i = 0; i < food.Count; i++)
            {
                FoodPiece piece = food[i].Piece;
                PotatoShape shape = piece.Faces.Where(face => face.IsSkin).Select(face => (face.Surface as PotatoSurface)?.Shape).FirstOrDefault(s => s != null);
                CutResult cut = shape == null ? null : Cutter.Apply(piece, new PeeledSurface(shape, PeelDepth.Value / scales[i]), ref nextId, false, 0.0);
                if (cut == null || !cut.Succeeded || cut.Removed.Count == 0)
                {
                    result.Pieces.Add(food[i]);
                    continue;
                }
                // The tool is the peeled potato, so what it takes is what the cook keeps.
                result.Pieces.Add(new Share(cut.Removed[0].Renamed(piece.Id), food[i].Count));
                foreach (FoodPiece strip in cut.Kept.SelectMany(shell => Strips(shell)).Concat(cut.Removed.Skip(1)))
                    result.Rest.Add(new Share(strip, food[i].Count));
            }
            int id = nextId;
            result.Rest = Together(result.Rest).Select(share => new Share(share.Piece.Renamed(id++), share.Count)).ToList();
            nextId = id;
            if (result.Rest.Count == 0) result.Refusal = "There is no skin left on it.";
            return result;

            List<FoodPiece> Strips(FoodPiece shell)
            {
                int spare = 1;
                return ShareOut(shell, 8, ref spare);
            }
        }

        /// <summary>Counts equal raw pieces as one share.</summary>
        internal static List<Share> Together(List<Share> shares)
        {
            var together = new List<Share>();
            foreach (Share share in shares)
            {
                int same = together.FindIndex(other => other.Piece.IsLike(share.Piece));
                if (same < 0) together.Add(share);
                else together[same] = new Share(together[same].Piece, together[same].Count + share.Count);
            }
            return together;
        }

        /// <summary>Keeps what is inside the box. The six parts outside it are added to the rest.</summary>
        static FoodPiece CarveOut(FoodPiece piece, Box box, List<FoodPiece> rest, ref int id)
        {
            // Largest faces first, as a cook squares off a potato: top, bottom, sides, then the ends.
            foreach (int axis in new[] { 1, 2, 0 })
            {
                foreach (PlaneSurface plane in new[] { new PlaneSurface(Axes[axis], Along(box.Max, axis)), new PlaneSurface(Axes[axis] * -1.0, -Along(box.Min, axis)) })
                {
                    CutResult cut = Cutter.Apply(piece, plane, ref id, false, 0.0);
                    if (!cut.Succeeded) continue;
                    piece = cut.Kept[0];
                    rest?.AddRange(cut.Removed);
                    rest?.AddRange(cut.Kept.Skip(1));
                }
            }
            return piece;
        }

        /// <summary>A block inside the food, and how it is divided.</summary>
        sealed class Grid
        {
            public Box Box;
            public Double3 Step;
            public int X, Y, Z;
            /// <summary>True when every piece covers whole samples.</summary>
            public bool IsWhole;
            public int Count => X * Y * Z;
        }

        /// <summary>Finds the block that makes the most food into full pieces, lying along the food's own axes. Null when not even one fits.</summary>
        /// <param name="oneIsEnough">Only asks whether there is room for a single piece.</param>
        static Grid Fit(FoodPiece piece, double scale, NamedCut cut, bool oneIsEnough)
        {
            Box bounds = piece.Bounds;
            Double3 size = bounds.HalfSize * 2.0;
            bool whole = scale > 1.0 - 1e-9;
            double thin = cut.Thickness.Value / scale, wide = cut.Width.Value / scale;
            var tries = new List<(double volume, Double3 step, int x, int y, int z)>();
            double least = cut.Shortest.Value;
            for (double length = oneIsEnough ? least : cut.Longest.Value; length > least - 1e-9; length -= 0.005)
            {
                double along = length / scale;
                foreach (Double3 step in Ways(along, wide, thin))
                {
                    int most(double room, double each) => oneIsEnough ? Math.Min(1, (int)Math.Floor(room / each + 1e-6)) : (int)Math.Floor(room / each + 1e-6);
                    for (int x = most(size.X, step.X); x > 0; x--)
                        for (int y = most(size.Y, step.Y); y > 0; y--)
                            for (int z = most(size.Z, step.Z); z > 0; z--)
                                tries.Add((x * y * z * step.X * step.Y * step.Z, step, x, y, z));
                }
            }
            tries.Sort((a, b) => b.volume.CompareTo(a.volume));

            foreach ((double _, Double3 step, int x, int y, int z) in tries)
            {
                var half = new Double3(0.5 * x * step.X, 0.5 * y * step.Y, 0.5 * z * step.Z);
                foreach (Double3 shift in Shifts)
                {
                    Double3 corner = piece.CentreOfMass - half + shift;
                    corner = Inside(whole ? Whole(corner + new Double3(0.0005, 0.0005, 0.0005)) : corner, half);
                    var box = new Box(corner, corner + half * 2.0);
                    if (!Holds(piece, box)) continue;
                    return new Grid { Box = box, Step = step, X = x, Y = y, Z = z, IsWhole = whole };
                }
            }
            return null;

            Double3 Inside(Double3 corner, Double3 half) => new Double3(
                Math.Clamp(corner.X, bounds.Min.X, Math.Max(bounds.Min.X, bounds.Max.X - 2.0 * half.X)),
                Math.Clamp(corner.Y, bounds.Min.Y, Math.Max(bounds.Min.Y, bounds.Max.Y - 2.0 * half.Y)),
                Math.Clamp(corner.Z, bounds.Min.Z, Math.Max(bounds.Min.Z, bounds.Max.Z - 2.0 * half.Z)));
        }

        /// <summary>The ways a block can lie along the axes.</summary>
        static IEnumerable<Double3> Ways(double length, double width, double thickness)
        {
            if (length == width && width == thickness)
            {
                yield return new Double3(length, width, thickness);
                yield break;
            }
            yield return new Double3(length, thickness, width);
            yield return new Double3(width, length, thickness);
            yield return new Double3(thickness, width, length);
            if (length == width || width == thickness) yield break;
            yield return new Double3(length, width, thickness);
            yield return new Double3(thickness, length, width);
            yield return new Double3(width, thickness, length);
        }

        /// <summary>Up to 3 mm away from the middle, nearest first.</summary>
        static readonly Double3[] Shifts = (from x in Enumerable.Range(-3, 7) from y in Enumerable.Range(-3, 7) from z in Enumerable.Range(-3, 7)
            orderby x * x + y * y + z * z select new Double3(x, y, z) * Millimetre).ToArray();

        /// <summary>Whether a box is all food: its corners, the middles of its edges and faces, and points in between.</summary>
        static bool Holds(FoodPiece piece, Box box)
        {
            const double inset = 0.00005;
            Double3 middle = box.Centre, half = box.HalfSize - new Double3(inset, inset, inset);
            // Corners first, because they are the first to stick out.
            for (int c = 0; c < 8; c++)
                if (!At((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1)) return false;
            for (int x = -2; x <= 2; x++)
                for (int y = -2; y <= 2; y++)
                    for (int z = -2; z <= 2; z++)
                        if ((Math.Abs(x) == 2 || Math.Abs(y) == 2 || Math.Abs(z) == 2) && !At(0.5 * x, 0.5 * y, 0.5 * z)) return false;
            return true;

            bool At(double x, double y, double z) => piece.Contains(middle + new Double3(x * half.X, y * half.Y, z * half.Z));
        }
    }
}
