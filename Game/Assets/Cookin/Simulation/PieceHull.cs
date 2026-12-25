using System;
using System.Collections.Generic;

namespace Cookin.Simulation
{
    /// <summary>A piece's outermost points: enough to collide with it and to measure it, with hollows filled in.</summary>
    public sealed class PieceHull
    {
        // Physics engines allow 255 flat sides. This many corners can never make more.
        const int Directions = 125;

        public readonly Double3[] Corners;
        /// <summary>Length, width and thickness in metres, as callipers would measure them.</summary>
        public readonly double Length, Width, Thickness;
        /// <summary>The three square directions those were measured in. Through is the thin one.</summary>
        internal readonly Double3 Along, Across, Through;
        internal readonly double ExtentAlong, ExtentAcross;

        public PieceHull(FoodPiece piece, PieceSurface surface)
        {
            var directions = new List<Double3>();
            foreach (Face face in piece.Faces)
                if (face.Surface is PlaneSurface plane) directions.Add(plane.Normal);
            for (int i = 0; i < Directions; i++)
            {
                double y = 1.0 - 2.0 * (i + 0.5) / Directions, ring = Math.Sqrt(1.0 - y * y), turn = i * 2.399963229728653;
                directions.Add(new Double3(ring * Math.Cos(turn), y, ring * Math.Sin(turn)));
            }

            var furthest = new Double3[Directions];
            int first = directions.Count - Directions;
            Workers.For(0, Directions, i => furthest[i] = Furthest(surface.Positions, directions[first + i]));
            Corners = new List<Double3>(new HashSet<Double3>(furthest)).ToArray();

            Double3 thin = Narrowest(directions, out Thickness);
            var around = new List<Double3>(directions.Count);
            foreach (Double3 direction in directions)
            {
                Double3 flat = direction - thin * Double3.Dot(direction, thin);
                if (flat.Length > 0.01) around.Add(flat.Normalized);
            }
            Double3 narrow = Narrowest(around, out double width);
            Through = thin;
            Across = narrow;
            Along = Double3.Cross(thin, narrow);
            double length = Extent(Along);
            ExtentAlong = length;
            ExtentAcross = width;
            Width = Math.Min(width, length);
            Length = Math.Max(width, length);
        }

        static Double3 Furthest(Double3[] points, Double3 direction)
        {
            double best = double.MinValue;
            Double3 furthest = default;
            foreach (Double3 p in points)
            {
                double reach = Double3.Dot(p, direction);
                if (reach <= best) continue;
                best = reach;
                furthest = p;
            }
            return furthest;
        }

        Double3 Narrowest(List<Double3> directions, out double extent)
        {
            extent = double.MaxValue;
            Double3 narrowest = default;
            foreach (Double3 direction in directions)
            {
                double here = Extent(direction);
                if (here >= extent) continue;
                extent = here;
                narrowest = direction;
            }
            return narrowest;
        }

        double Extent(Double3 direction)
        {
            double min = double.MaxValue, max = double.MinValue;
            foreach (Double3 corner in Corners)
            {
                double reach = Double3.Dot(corner, direction);
                min = Math.Min(min, reach);
                max = Math.Max(max, reach);
            }
            return max - min;
        }
    }
}
