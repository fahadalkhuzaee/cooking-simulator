using System;
using System.Collections.Generic;

namespace Cookin.Simulation
{
    /// <summary>How a piece lies when it is put down: on its largest flat side, long side sideways.</summary>
    public sealed class Resting
    {
        /// <summary>Flat sides smaller than this share of the surface do not decide how a piece lies.</summary>
        const double SmallestSide = 0.08;

        /// <summary>Directions in the food itself. Down is the side it lies on.</summary>
        public readonly Double3 Down, Along, Across;
        /// <summary>Middle of the box it fits in.</summary>
        public readonly Double3 Middle;
        /// <summary>Room it takes up as it was raw, in metres: along, across and upwards.</summary>
        public readonly double Length, Width, Height;

        public Resting(FoodPiece piece, PieceSurface surface, PieceHull hull)
        {
            var sides = new List<Double3>();
            foreach (Face face in piece.Faces)
                if (face.Surface is PlaneSurface plane) sides.Add(plane.Normal * (face.InsideSurface ? -1.0 : 1.0));

            Down = hull.Through * -1.0;
            double best = SmallestSide * surface.Area, lowest = double.MaxValue;
            bool flat = false;
            foreach (Double3 side in sides)
            {
                double area = AreaFacing(surface, side), height = Extent(hull, side);
                // Of two sides about as large, the one that keeps the piece lower wins.
                bool larger = area > 1.02 * best, equal = flat && area > 0.98 * best && height < lowest - 1e-6;
                if (!larger && !equal) continue;
                best = Math.Max(best, area);
                lowest = height;
                Down = side;
                flat = true;
            }

            var around = new List<Double3>(sides) { hull.Along, hull.Across };
            double narrowest = double.MaxValue;
            foreach (Double3 direction in around)
            {
                Double3 level = direction - Down * Double3.Dot(direction, Down);
                if (level.Length < 0.1) continue;
                level = level.Normalized;
                double width = Extent(hull, level);
                if (width >= narrowest - 1e-9) continue;
                narrowest = width;
                Across = level;
            }
            Along = Double3.Cross(Across, Down).Normalized;
            Length = Extent(hull, Along);
            Width = narrowest;
            Height = Extent(hull, Down);
            Middle = Along * Halfway(hull, Along) + Across * Halfway(hull, Across) + Down * Halfway(hull, Down);
        }

        static double Extent(PieceHull hull, Double3 direction)
        {
            (double low, double high) = Ends(hull, direction);
            return high - low;
        }

        static double Halfway(PieceHull hull, Double3 direction)
        {
            (double low, double high) = Ends(hull, direction);
            return 0.5 * (low + high);
        }

        static (double low, double high) Ends(PieceHull hull, Double3 direction)
        {
            double low = double.MaxValue, high = double.MinValue;
            foreach (Double3 corner in hull.Corners)
            {
                double at = Double3.Dot(corner, direction);
                low = Math.Min(low, at);
                high = Math.Max(high, at);
            }
            return (low, high);
        }

        static double AreaFacing(PieceSurface surface, Double3 side)
        {
            double area = 0.0;
            foreach (int[] triangles in new[] { surface.SkinTriangles, surface.FleshTriangles })
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Double3 a = surface.Positions[triangles[i]], cross = Double3.Cross(surface.Positions[triangles[i + 1]] - a, surface.Positions[triangles[i + 2]] - a);
                    double size = cross.Length;
                    if (size > 0.0 && Math.Abs(Double3.Dot(cross, side)) > 0.995 * size && Double3.Dot(surface.Normals[triangles[i]], side) > 0.0) area += 0.5 * size;
                }
            return area;
        }
    }
}
