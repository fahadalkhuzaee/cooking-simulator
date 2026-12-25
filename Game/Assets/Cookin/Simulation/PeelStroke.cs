using System;

namespace Cookin.Simulation
{
    /// <summary>Turns a drag across a piece into the path of a peeler blade that follows the surface.</summary>
    public static class PeelStroke
    {
        public const double Depth = 0.0012;
        const double HalfBlade = 0.020;
        const double Shortest = 0.006;
        const double Spacing = 0.0015;
        const double LiftAtEnds = 0.0003;
        const double RayHeight = 0.040;

        /// <summary>Returns null, with a reason, when the drag cannot be followed.</summary>
        public static PeelSurface Follow(FoodPiece piece, Double3 from, Double3 fromNormal, Double3 to, Double3 toNormal, out string refusal, double depth = Depth)
        {
            Double3 path = to - from;
            double length = path.Length;
            refusal = "Drag further to peel.";
            if (length < Shortest) return null;

            Double3 along = path.Normalized;
            Double3 outward = fromNormal + toNormal;
            outward -= along * Double3.Dot(outward, along);
            refusal = "That stroke bends too far around. Peel a shorter strip.";
            if (outward.Length < 0.8) return null;
            outward = outward.Normalized;

            int last = Math.Max(4, (int)Math.Ceiling(length / Spacing));
            var heights = new double[last + 1];
            double height = 0.0;
            for (int i = 0; i <= last; i++)
            {
                Double3 above = from + along * (length * i / last) + outward * RayHeight;
                if (piece.Raycast(above, outward * -1.0, out Double3 hit, out _)) height = Double3.Dot(hit - from, outward);
                heights[i] = height + (i == 0 || i == last ? LiftAtEnds : -depth);
            }
            refusal = null;
            return new PeelSurface(from, along, outward, length, HalfBlade, heights);
        }
    }
}
