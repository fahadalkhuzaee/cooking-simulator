using System;
using System.Collections.Generic;
using System.Linq;

namespace Cookin.Simulation
{
    /// <summary>A flat place food can lie on, in metres.</summary>
    public readonly struct Room
    {
        public readonly Double3 Centre;
        /// <summary>From the middle to the sides. A round place has its radius twice.</summary>
        public readonly double HalfLength, HalfWidth, Height;
        public readonly bool IsRound;

        public Room(Double3 centre, double halfLength, double halfWidth, double height, bool isRound)
        {
            Centre = centre;
            HalfLength = halfLength;
            HalfWidth = halfWidth;
            Height = height;
            IsRound = isRound;
        }
    }

    /// <summary>The space one piece takes up. Middle is at the height of its lowest point.</summary>
    public readonly struct Lying
    {
        public readonly Double3 Middle;
        public readonly double Length, Width, Height;

        public Lying(Double3 middle, double length, double width, double height)
        {
            Middle = middle;
            Length = length;
            Width = width;
            Height = height;
        }
    }

    /// <summary>
    /// Lays pieces out in rows, starting from the middle, and in layers once the floor is full. Nothing rolls or falls, so the
    /// same food always ends up lying the same way.
    /// </summary>
    public static class Arrangement
    {
        /// <summary>Between two pieces side by side, in metres. Our choice.</summary>
        const double Gap = 0.0015;

        /// <summary>Finds a place for every piece, or gives null when they do not all fit.</summary>
        /// <param name="taken">What already lies there.</param>
        /// <param name="length">Room for the largest piece, across and away from the cook.</param>
        /// <param name="heights">Of each piece, in the order they are put down.</param>
        public static Double3[] Lay(Room room, IReadOnlyList<Lying> taken, double length, double width, IReadOnlyList<double> heights)
        {
            var ground = new HeightMap(room, taken);
            List<Double3> spots = null;
            double[] tops = null;
            int free = -1;
            for (int shift = 0; shift < 4; shift++)
            {
                List<Double3> candidate = Spots(room, length, width, (shift & 1) != 0, (shift & 2) != 0);
                var top = new double[candidate.Count];
                int empty = 0;
                for (int i = 0; i < top.Length; i++)
                {
                    top[i] = ground.Highest(candidate[i], length, width);
                    if (top[i] == 0.0) empty++;
                }
                if (spots != null && (empty < free || empty == free && candidate.Count <= spots.Count)) continue;
                (spots, tops, free) = (candidate, top, empty);
            }
            if (spots.Count == 0) return null;

            var order = new SortedSet<(double top, int spot)>();
            for (int i = 0; i < spots.Count; i++) order.Add((Rounded(tops[i]), i));
            var places = new Double3[heights.Count];
            for (int i = 0; i < places.Length; i++)
            {
                (double top, int spot) lowest = order.Min;
                // One layer may stick out, as a whole potato does in a pan. A heap may not.
                if (lowest.top > 0.0 && lowest.top + heights[i] > room.Height) return null;
                order.Remove(lowest);
                places[i] = spots[lowest.spot] + new Double3(0.0, lowest.top, 0.0);
                order.Add((Rounded(lowest.top + heights[i]), lowest.spot));
            }
            return places;
        }

        /// <summary>Between two portions, in metres. Our choice.</summary>
        const double Apart = 0.008;

        /// <summary>Tall food hides the gap from a cook who looks from the front, so the gap grows with the height, up to this much.</summary>
        const double MostExtra = 0.020;

        /// <summary>
        /// Lays a portion out next to the others with a clear gap, in one layer if it can and in up to three if it must. Without
        /// room for that it goes wherever there is space, or gives null when it does not fit at all.
        /// </summary>
        /// <param name="others">The box around each portion that lies there.</param>
        /// <param name="taken">Every piece that lies there.</param>
        public static Double3[] LayApart(Room room, IReadOnlyList<Lying> others, IReadOnlyList<Lying> taken, double length, double width, IReadOnlyList<double> heights)
        {
            double tallest = heights.Count > 0 ? heights.Max() : 0.0;
            for (int layers = 1; others.Count > 0 && layers <= 3; layers++)
            {
                int each = (heights.Count + layers - 1) / layers, most = Math.Max(1, (int)Math.Round(Math.Sqrt(each * (width + Gap) / (length + Gap))));
                foreach (int across in new[] { most, Math.Max(1, most / 2), 2 * most })
                {
                    int rows = (each + across - 1) / across;
                    double halfLength = 0.5 * (across * (length + Gap)), halfWidth = 0.5 * (rows * (width + Gap));
                    if (!FreePatch(room, others, halfLength, halfWidth, layers * tallest, out Double3 middle)) continue;
                    Double3[] places = Lay(new Room(middle, halfLength, halfWidth, room.Height, false), Array.Empty<Lying>(), length, width, heights);
                    if (places != null) return places;
                }
            }
            return Lay(room, taken, length, width, heights);
        }

        /// <summary>Finds the free patch of this size that is nearest to the middle.</summary>
        static bool FreePatch(Room room, IReadOnlyList<Lying> others, double halfLength, double halfWidth, double height, out Double3 middle)
        {
            const double step = 0.0025;
            middle = room.Centre;
            double nearest = double.MaxValue;
            int most = (int)(room.HalfLength / step), deep = (int)(room.HalfWidth / step);
            for (int j = -deep; j <= deep; j++)
                for (int i = -most; i <= most; i++)
                {
                    double x = i * step, z = j * step, away = x * x + z * z, farX = Math.Abs(x) + halfLength, farZ = Math.Abs(z) + halfWidth;
                    if (away >= nearest || (room.IsRound ? farX * farX + farZ * farZ > room.HalfLength * room.HalfLength : farX > room.HalfLength || farZ > room.HalfWidth)) continue;
                    Double3 at = room.Centre + new Double3(x, 0.0, z);
                    bool free = true;
                    for (int k = 0; k < others.Count && free; k++)
                        free = Math.Abs(at.X - others[k].Middle.X) >= halfLength + 0.5 * others[k].Length + Apart || Math.Abs(at.Z - others[k].Middle.Z) >= halfWidth + 0.5 * others[k].Width + Apart + Math.Min(MostExtra, Math.Max(height, others[k].Height));
                    if (!free) continue;
                    nearest = away;
                    middle = at;
                }
            return nearest < double.MaxValue;
        }

        /// <summary>The box around several pieces.</summary>
        public static Lying Around(IEnumerable<Lying> pieces)
        {
            double left = double.MaxValue, right = double.MinValue, near = double.MaxValue, far = double.MinValue, floor = double.MaxValue, top = double.MinValue;
            foreach (Lying piece in pieces)
            {
                left = Math.Min(left, piece.Middle.X - 0.5 * piece.Length);
                right = Math.Max(right, piece.Middle.X + 0.5 * piece.Length);
                near = Math.Min(near, piece.Middle.Z - 0.5 * piece.Width);
                far = Math.Max(far, piece.Middle.Z + 0.5 * piece.Width);
                floor = Math.Min(floor, piece.Middle.Y);
                top = Math.Max(top, piece.Middle.Y + piece.Height);
            }
            return new Lying(new Double3(0.5 * (left + right), floor, 0.5 * (near + far)), right - left, far - near, top - floor);
        }

        /// <summary>So that heights that should be equal are.</summary>
        static double Rounded(double height) => Math.Round(height * 1e6) * 1e-6;

        /// <summary>Rows of places on the floor, nearest the middle first.</summary>
        static List<Double3> Spots(Room room, double length, double width, bool halfAlong, bool halfAcross)
        {
            var spots = new List<Double3>();
            double stepX = length + Gap, stepZ = width + Gap;
            int most = (int)Math.Ceiling(room.HalfLength / stepX) + 1, deep = (int)Math.Ceiling(room.HalfWidth / stepZ) + 1;
            for (int j = -deep; j <= deep; j++)
                for (int i = -most; i <= most; i++)
                {
                    double x = (i + (halfAlong ? 0.5 : 0.0)) * stepX, z = (j + (halfAcross ? 0.5 : 0.0)) * stepZ, farX = Math.Abs(x) + 0.5 * length, farZ = Math.Abs(z) + 0.5 * width;
                    if (room.IsRound ? farX * farX + farZ * farZ > room.HalfLength * room.HalfLength * 1.0001 : farX > room.HalfLength + 1e-9 || farZ > room.HalfWidth + 1e-9) continue;
                    spots.Add(room.Centre + new Double3(x, 0.0, z));
                }
            Double3 centre = room.Centre;
            spots.Sort((a, b) => (a - centre).Length.CompareTo((b - centre).Length));
            return spots;
        }

        /// <summary>How high the food already reaches at each square millimetre.</summary>
        sealed class HeightMap
        {
            const double Square = 0.001;
            readonly double left, near, floor;
            readonly int sizeX, sizeZ;
            readonly float[] heights;

            public HeightMap(Room room, IReadOnlyList<Lying> taken)
            {
                left = room.Centre.X - room.HalfLength;
                near = room.Centre.Z - room.HalfWidth;
                floor = room.Centre.Y;
                sizeX = (int)Math.Ceiling(2.0 * room.HalfLength / Square) + 1;
                sizeZ = (int)Math.Ceiling(2.0 * room.HalfWidth / Square) + 1;
                heights = new float[sizeX * sizeZ];
                foreach (Lying piece in taken)
                {
                    float top = (float)(piece.Middle.Y + piece.Height - floor);
                    (int x0, int x1, int z0, int z1) = Under(piece.Middle, piece.Length, piece.Width);
                    for (int z = z0; z <= z1; z++)
                        for (int x = x0; x <= x1; x++) heights[x + sizeX * z] = Math.Max(heights[x + sizeX * z], top);
                }
            }

            public double Highest(Double3 middle, double length, double width)
            {
                (int x0, int x1, int z0, int z1) = Under(middle, length, width);
                float highest = 0f;
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++) highest = Math.Max(highest, heights[x + sizeX * z]);
                return highest;
            }

            (int, int, int, int) Under(Double3 middle, double length, double width) => (
                Index(middle.X - left - 0.5 * length + 1e-6, sizeX), Index(middle.X - left + 0.5 * length - 1e-6, sizeX),
                Index(middle.Z - near - 0.5 * width + 1e-6, sizeZ), Index(middle.Z - near + 0.5 * width - 1e-6, sizeZ));

            static int Index(double away, int size) => Math.Clamp((int)Math.Floor(away / Square), 0, size - 1);
        }
    }
}
