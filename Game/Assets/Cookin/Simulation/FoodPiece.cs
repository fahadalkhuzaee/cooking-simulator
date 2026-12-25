using System;
using System.Collections.Generic;

namespace Cookin.Simulation
{
    /// <summary>One boundary of a piece, and which side of it the piece is on.</summary>
    public readonly struct Face
    {
        public readonly Surface Surface;
        public readonly bool InsideSurface;
        public readonly bool IsSkin;

        public Face(Surface surface, bool insideSurface, bool isSkin)
        {
            Surface = surface;
            InsideSurface = insideSurface;
            IsSkin = isSkin;
        }

        /// <summary>Positive on the side where the piece is.</summary>
        public double Depth(Double3 p) => InsideSurface ? Surface.Value(p) : -Surface.Value(p);

        public Double3 OutwardNormal(Double3 p) => Surface.Inward(p) * (InsideSurface ? -1.0 : 1.0);
    }

    /// <summary>
    /// A solid piece of food on a 1 mm grid. Each cell is a 64-bit mask saying which of its 4 x 4 x 4
    /// samples are food, so mass is a whole number of samples and cutting can neither create nor lose any.
    /// A piece never changes: tools return new pieces, which makes undo a matter of keeping the old ones.
    /// </summary>
    public sealed class FoodPiece
    {
        public const double CellSize = 0.001;
        public const int SamplesPerSide = 4;
        public const double SampleSize = CellSize / SamplesPerSide;
        public const double SampleVolume = SampleSize * SampleSize * SampleSize;
        internal const ulong Full = ulong.MaxValue;

        public readonly int Id, ParentId;
        public readonly PotatoKind Kind;
        public readonly IReadOnlyList<Face> Faces;

        internal readonly int OffsetX, OffsetY, OffsetZ, SizeX, SizeY, SizeZ;
        internal readonly ulong[] Cells;
        internal readonly Condition Condition;

        public readonly long SampleCount;
        public readonly Double3 CentreOfMass;
        /// <summary>Share of the occupied cells that are completely filled. Low for thin pieces.</summary>
        internal readonly double Solidity;
        /// <summary>Moments of inertia about the centre of mass, kg m2: xx, yy, zz, then the products xy, xz, yz.</summary>
        public readonly double[] Inertia;

        internal FoodPiece(int id, int parentId, PotatoKind kind, Condition condition, IReadOnlyList<Face> faces,
            int offsetX, int offsetY, int offsetZ, int sizeX, int sizeY, int sizeZ, ulong[] cells)
        {
            Id = id;
            ParentId = parentId;
            Kind = kind;
            Condition = condition;
            OffsetX = offsetX;
            OffsetY = offsetY;
            OffsetZ = offsetZ;
            SizeX = sizeX;
            SizeY = sizeY;
            SizeZ = sizeZ;
            Cells = cells;
            Faces = FacesNear(faces, PaddedBounds());

            var sums = new Moments(this);
            SampleCount = sums.Count;
            CentreOfMass = sums.Centre;
            Solidity = sums.Solidity;
            WaterMass = RawMass * kind.Water.Value * MeanOf(condition.Water);
            OilMass = DryMass * (MeanOf(condition.Oil) + MeanOf(condition.Film));
            // Water loss and oil are treated as even for balance, and the shape as the raw one.
            Inertia = sums.Inertia(Density);
        }

        /// <summary>The same piece in a new condition.</summary>
        internal FoodPiece(FoodPiece same, Condition condition)
        {
            Id = same.Id;
            ParentId = same.ParentId;
            Kind = same.Kind;
            Condition = condition;
            OffsetX = same.OffsetX;
            OffsetY = same.OffsetY;
            OffsetZ = same.OffsetZ;
            SizeX = same.SizeX;
            SizeY = same.SizeY;
            SizeZ = same.SizeZ;
            Cells = same.Cells;
            Faces = same.Faces;
            SampleCount = same.SampleCount;
            CentreOfMass = same.CentreOfMass;
            Solidity = same.Solidity;
            WaterMass = RawMass * Kind.Water.Value * MeanOf(condition.Water);
            OilMass = DryMass * (MeanOf(condition.Oil) + MeanOf(condition.Film));
            Inertia = new double[same.Inertia.Length];
            for (int i = 0; i < Inertia.Length; i++) Inertia[i] = same.Inertia[i] * (Density / same.Density);
        }

        double MeanOf(double[] values)
        {
            if (values.Length == 1) return values[0];
            double sum = 0.0;
            for (int i = 0; i < Cells.Length; i++)
                if (Cells[i] != 0) sum += Separation.Count(Cells[i]) * values[i];
            return sum / SampleCount;
        }

        double MeanOf(float[] values)
        {
            if (values.Length == 1) return values[0];
            double sum = 0.0;
            for (int i = 0; i < Cells.Length; i++)
                if (Cells[i] != 0) sum += Separation.Count(Cells[i]) * (double)values[i];
            return sum / SampleCount;
        }

        /// <summary>Average over the piece's volume, in C.</summary>
        public double MeanTemperature => MeanOf(Condition.Temperature);
        /// <summary>True when cooking has not touched this piece yet.</summary>
        public bool IsRaw => Condition.IsUniform;

        /// <summary>Of the food as it was raw. Drying makes the real piece smaller; see Squeeze.</summary>
        public double Volume => SampleCount * SampleVolume;
        /// <summary>What this much food weighed before any cooking.</summary>
        public double RawMass => Volume * Kind.Density.Value;
        public double DryMass => RawMass * (1.0 - Kind.Water.Value);
        public readonly double WaterMass;
        /// <summary>Oil taken up while frying, inside and on the outside.</summary>
        public readonly double OilMass;
        /// <summary>Calculated from what the piece is made of, so mass, volume and density can never disagree.</summary>
        public double Mass => DryMass + WaterMass + OilMass;
        /// <summary>Mass for each m3 the food had when raw.</summary>
        public double Density => Mass / Volume;
        public double WaterFraction => WaterMass / Mass;
        /// <summary>Water that has left as steam, over the piece's whole history.</summary>
        public double SteamLost => RawMass - DryMass - WaterMass;

        public Box Bounds => new Box(
            new Double3(OffsetX, OffsetY, OffsetZ) * CellSize,
            new Double3(OffsetX + SizeX, OffsetY + SizeY, OffsetZ + SizeZ) * CellSize);

        /// <summary>Fills a new grid from a closed shape.</summary>
        public static FoodPiece Create(int id, Surface shape, Box bounds, double temperature, PotatoKind kind)
        {
            int ox = (int)Math.Floor(bounds.Min.X / CellSize), oy = (int)Math.Floor(bounds.Min.Y / CellSize), oz = (int)Math.Floor(bounds.Min.Z / CellSize);
            int nx = (int)Math.Ceiling(bounds.Max.X / CellSize) - ox, ny = (int)Math.Ceiling(bounds.Max.Y / CellSize) - oy, nz = (int)Math.Ceiling(bounds.Max.Z / CellSize) - oz;
            var cells = new ulong[nx * ny * nz];
            Workers.For(0, nz, z =>
            {
                for (int y = 0; y < ny; y++)
                    for (int x = 0; x < nx; x++)
                        cells[x + nx * (y + ny * z)] = SamplesInside(shape, ox + x, oy + y, oz + z);
            });
            return new FoodPiece(id, 0, kind, Condition.Fresh(temperature), new[] { new Face(shape, true, true) }, ox, oy, oz, nx, ny, nz, cells);
        }

        public static FoodPiece CreatePotato(int id) => CreatePotato(id, new PotatoShape(), PotatoKind.AllRound);

        public static FoodPiece CreatePotato(int id, PotatoShape shape, PotatoKind kind)
        {
            Double3 reach = shape.Reach;
            return Create(id, new PotatoSurface(shape), new Box(reach * -1.0, reach), RawPotato.StartingTemperature.Value, kind);
        }

        /// <summary>The same food under another number.</summary>
        public FoodPiece Renamed(int id) => new FoodPiece(id, ParentId, Kind, Condition, Faces, OffsetX, OffsetY, OffsetZ, SizeX, SizeY, SizeZ, Cells);

        /// <summary>True for the same cut of food under another number.</summary>
        public bool HasShapeOf(FoodPiece other) => ReferenceEquals(Cells, other.Cells);

        /// <summary>True for raw pieces of the same kind, size and shape. Pieces with skin or a rounded side all count as different.</summary>
        internal bool IsLike(FoodPiece other)
        {
            if (Kind != other.Kind || SampleCount != other.SampleCount || SizeX != other.SizeX || SizeY != other.SizeY || SizeZ != other.SizeZ) return false;
            if (!IsRaw || !other.IsRaw || MeanTemperature != other.MeanTemperature || WaterMass != other.WaterMass) return false;
            for (int i = 0; i < Cells.Length; i++)
                if (Cells[i] != other.Cells[i]) return false;
            return true;
        }

        public FoodPiece Duplicate(int id)
        {
            return new FoodPiece(id, Id, Kind, Condition, Faces, OffsetX, OffsetY, OffsetZ, SizeX, SizeY, SizeZ, Cells);
        }

        internal static ulong SamplesInside(Surface surface, int cellX, int cellY, int cellZ)
        {
            ulong mask = 0;
            for (int i = 0; i < 64; i++)
            {
                var p = SamplePosition(cellX * 4 + (i & 3), cellY * 4 + ((i >> 2) & 3), cellZ * 4 + (i >> 4));
                if (surface.Value(p) > 0.0) mask |= 1UL << i;
            }
            return mask;
        }

        internal static Double3 SamplePosition(int x, int y, int z) =>
            new Double3((x + 0.5) * SampleSize, (y + 0.5) * SampleSize, (z + 0.5) * SampleSize);

        /// <summary>Whether a sample, counted from this piece's own corner, is food.</summary>
        internal bool HasSample(int x, int y, int z)
        {
            if (x < 0 || y < 0 || z < 0) return false;
            int cx = x >> 2, cy = y >> 2, cz = z >> 2;
            if (cx >= SizeX || cy >= SizeY || cz >= SizeZ) return false;
            return (Cells[cx + SizeX * (cy + SizeY * cz)] >> ((x & 3) + 4 * (y & 3) + 16 * (z & 3)) & 1UL) != 0;
        }

        public bool Contains(Double3 p) => HasSample(
            (int)Math.Floor(p.X / SampleSize) - OffsetX * 4,
            (int)Math.Floor(p.Y / SampleSize) - OffsetY * 4,
            (int)Math.Floor(p.Z / SampleSize) - OffsetZ * 4);

        /// <summary>Distance from a point inside to the nearest outside, in metres, to about 0.1 mm.</summary>
        public double DepthOf(Double3 point)
        {
            const int directions = 400;
            const double step = 0.0001;
            double nearest = 0.2;
            for (int i = 0; i < directions; i++)
            {
                double up = 1.0 - 2.0 * (i + 0.5) / directions, across = Math.Sqrt(1.0 - up * up), angle = 2.399963 * i;
                var way = new Double3(across * Math.Cos(angle), up, across * Math.Sin(angle));
                double depth = 0.0;
                while (depth < nearest && Contains(point + way * depth)) depth += step;
                nearest = Math.Min(nearest, depth);
            }
            return nearest;
        }

        /// <summary>Points spread evenly through the food, each standing for an equal share of it.</summary>
        public Double3[] SpreadPoints(int count)
        {
            var points = new Double3[count];
            long passed = 0;
            int next = 0;
            for (int i = 0; i < Cells.Length && next < count; i++)
            {
                if (Cells[i] == 0) continue;
                passed += Separation.Count(Cells[i]);
                while (next < count && passed > (long)((next + 0.5) / count * SampleCount))
                    points[next++] = new Double3(OffsetX + i % SizeX + 0.5, OffsetY + i / SizeX % SizeY + 0.5, OffsetZ + i / (SizeX * SizeY) + 0.5) * CellSize;
            }
            // Counting layer by layer lines the points up in planes; that is even enough for balance.
            Double3 mean = default;
            foreach (Double3 point in points) mean += point * (1.0 / count);
            for (int i = 0; i < count; i++) points[i] += CentreOfMass - mean;
            return points;
        }

        /// <summary>Finds where a ray first meets the piece's real surface, including inside hollows.</summary>
        public bool Raycast(Double3 origin, Double3 direction, out Double3 point, out Double3 normal)
        {
            const double step = SampleSize * 0.8;
            Double3 unit = direction.Normalized;
            Box box = Bounds;
            double enter = 0.0, leave = double.MaxValue;
            Clip(origin.X, unit.X, box.Min.X, box.Max.X, ref enter, ref leave);
            Clip(origin.Y, unit.Y, box.Min.Y, box.Max.Y, ref enter, ref leave);
            Clip(origin.Z, unit.Z, box.Min.Z, box.Max.Z, ref enter, ref leave);

            for (double t = enter; t <= leave; t += step)
            {
                Double3 inside = origin + unit * t;
                if (!Contains(inside)) continue;
                int face = FindBoundary(inside, inside - unit * step, AllFaces(), out point);
                normal = Faces[face].OutwardNormal(point);
                return true;
            }
            point = normal = default;
            return false;
        }

        static void Clip(double origin, double direction, double min, double max, ref double enter, ref double leave)
        {
            if (Math.Abs(direction) < 1e-12)
            {
                if (origin < min || origin > max) leave = -1.0;
                return;
            }
            double a = (min - origin) / direction, b = (max - origin) / direction;
            enter = Math.Max(enter, Math.Min(a, b));
            leave = Math.Min(leave, Math.Max(a, b));
        }

        int[] AllFaces()
        {
            var all = new int[Faces.Count];
            for (int i = 0; i < all.Length; i++) all[i] = i;
            return all;
        }

        /// <summary>Walking from a point in the piece to one outside, finds which of the given faces is passed first and where.</summary>
        internal int FindBoundary(Double3 inside, Double3 outside, int[] candidates, out Double3 point)
        {
            int first = -1, nearest = candidates[0];
            double firstT = double.MaxValue, nearestDepth = double.MaxValue;
            foreach (int i in candidates)
            {
                double end = Faces[i].Depth(outside);
                if (end < nearestDepth)
                {
                    nearest = i;
                    nearestDepth = end;
                }
                if (end > 0.0) continue;
                double t = Crossing(Faces[i], inside, outside, end);
                if (t >= firstT) continue;
                first = i;
                firstT = t;
            }

            // Only parts that were separated by a gap thinner than the step can miss every face.
            if (first < 0)
            {
                first = nearest;
                firstT = 0.5;
            }
            point = inside + (outside - inside) * firstT;
            return first;
        }

        static double Crossing(Face face, Double3 inside, Double3 outside, double end)
        {
            double start = face.Depth(inside);
            if (start <= 0.0) return 0.0;
            double low = 0.0, high = 1.0;
            Double3 path = outside - inside;
            for (int i = 0; i < 12; i++)
            {
                double t = low + (high - low) * start / (start - end);
                // Alternate with halving so a curved surface cannot stall the search.
                if (i % 3 == 2) t = 0.5 * (low + high);
                double value = face.Depth(inside + path * t);
                if (Math.Abs(value) < 1e-9) return t;
                if (value > 0.0)
                {
                    low = t;
                    start = value;
                }
                else
                {
                    high = t;
                    end = value;
                }
            }
            return 0.5 * (low + high);
        }

        Box PaddedBounds()
        {
            Box box = Bounds;
            var pad = new Double3(2.0 * CellSize, 2.0 * CellSize, 2.0 * CellSize);
            return new Box(box.Min - pad, box.Max + pad);
        }

        static IReadOnlyList<Face> FacesNear(IReadOnlyList<Face> faces, Box box)
        {
            var near = new List<Face>(faces.Count);
            foreach (Face face in faces)
                if (face.Surface.MayCross(box)) near.Add(face);
            return near;
        }
    }
}
