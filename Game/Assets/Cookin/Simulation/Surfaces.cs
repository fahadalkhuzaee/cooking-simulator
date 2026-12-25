using System;

namespace Cookin.Simulation
{
    /// <summary>
    /// A boundary in space: the original skin, or the shape of a tool. Value is positive inside.
    /// For tools it never exceeds the true distance to the boundary, so whole cells can be skipped safely.
    /// </summary>
    public abstract class Surface
    {
        public abstract double Value(Double3 p);

        /// <summary>False only when the boundary certainly does not pass through the box.</summary>
        public virtual bool MayCross(Box box) => Math.Abs(Value(box.Centre)) <= box.HalfSize.Length;

        /// <summary>Unit direction in which Value grows, pointing into the shape.</summary>
        public virtual Double3 Inward(Double3 p)
        {
            const double h = 1e-5;
            return new Double3(
                Value(new Double3(p.X + h, p.Y, p.Z)) - Value(new Double3(p.X - h, p.Y, p.Z)),
                Value(new Double3(p.X, p.Y + h, p.Z)) - Value(new Double3(p.X, p.Y - h, p.Z)),
                Value(new Double3(p.X, p.Y, p.Z + h)) - Value(new Double3(p.X, p.Y, p.Z - h))).Normalized;
        }
    }

    /// <summary>Knife: everything on the side the normal points to.</summary>
    public sealed class PlaneSurface : Surface
    {
        public readonly Double3 Normal;
        public readonly double Offset;

        public PlaneSurface(Double3 normal, double offset)
        {
            Normal = normal;
            Offset = offset;
        }

        public static PlaneSurface Through(Double3 point, Double3 normal)
        {
            Double3 unit = normal.Normalized;
            return new PlaneSurface(unit, Double3.Dot(unit, point));
        }

        public override double Value(Double3 p) => Double3.Dot(Normal, p) - Offset;
        public override Double3 Inward(Double3 p) => Normal;

        public override bool MayCross(Box box)
        {
            Double3 half = box.HalfSize;
            double reach = Math.Abs(Normal.X) * half.X + Math.Abs(Normal.Y) * half.Y + Math.Abs(Normal.Z) * half.Z;
            return Math.Abs(Value(box.Centre)) <= reach;
        }
    }

    /// <summary>Round scoop.</summary>
    public sealed class SphereSurface : Surface
    {
        public readonly Double3 Centre;
        public readonly double Radius;

        public SphereSurface(Double3 centre, double radius)
        {
            Centre = centre;
            Radius = radius;
        }

        public override double Value(Double3 p) => Radius - (p - Centre).Length;
        public override Double3 Inward(Double3 p) => (Centre - p).Normalized;
    }

    /// <summary>
    /// Peeler: a straight blade swept along a path. Heights give the blade's height above Start,
    /// evenly spaced along the stroke, and are joined by a smooth curve.
    /// </summary>
    public sealed class PeelSurface : Surface
    {
        const double Reach = 0.008;

        public readonly Double3 Start, Along, Outward;
        public readonly double Length, HalfWidth;
        public readonly double[] Heights;
        readonly Double3 across;
        readonly double slopeScale;

        public PeelSurface(Double3 start, Double3 along, Double3 outward, double length, double halfWidth, double[] heights)
        {
            Start = start;
            Along = along;
            Outward = outward;
            Length = length;
            HalfWidth = halfWidth;
            Heights = heights;
            across = Double3.Cross(along, outward);

            // A Catmull-Rom curve is never steeper than 1.5 times the steepest gap between its points.
            double steepest = 0.0;
            for (int i = 1; i < heights.Length; i++)
                steepest = Math.Max(steepest, Math.Abs(heights[i] - heights[i - 1]));
            steepest *= 1.5 * (heights.Length - 1) / length;
            slopeScale = 1.0 / Math.Sqrt(1.0 + steepest * steepest);
        }

        public override double Value(Double3 p)
        {
            Double3 local = p - Start;
            double s = Double3.Dot(local, Along);
            double above = Double3.Dot(local, Outward) - HeightAt(s, out _);
            double inPath = Math.Min(Math.Min(s, Length - s), HalfWidth - Math.Abs(Double3.Dot(local, across)));
            return Math.Min(inPath, Math.Min(above, Reach - above) * slopeScale);
        }

        /// <summary>The direction of whichever limit is nearest: the blade, its sides, its ends or its reach.</summary>
        public override Double3 Inward(Double3 p)
        {
            Double3 local = p - Start;
            double s = Double3.Dot(local, Along), aside = Double3.Dot(local, across);
            double above = Double3.Dot(local, Outward) - HeightAt(s, out double slope);
            double value = Math.Min(above, Reach - above) * slopeScale;
            Double3 inward = (Outward - Along * slope).Normalized * (above <= Reach - above ? 1.0 : -1.0);
            if (s < value)
            {
                value = s;
                inward = Along;
            }
            if (Length - s < value)
            {
                value = Length - s;
                inward = Along * -1.0;
            }
            return HalfWidth - Math.Abs(aside) < value ? across * (aside > 0.0 ? -1.0 : 1.0) : inward;
        }

        double HeightAt(double s, out double slope)
        {
            int last = Heights.Length - 1;
            double scaled = Math.Clamp(s / Length, 0.0, 1.0) * last;
            int i = Math.Min((int)scaled, last - 1);
            double t = scaled - i;
            double b = Heights[i], c = Heights[i + 1];
            double a = Heights[Math.Max(i - 1, 0)], d = Heights[Math.Min(i + 2, last)];
            double linear = c - a, square = 2.0 * a - 5.0 * b + 4.0 * c - d, cube = 3.0 * (b - c) + d - a;
            slope = s < 0.0 || s > Length ? 0.0 : 0.5 * (linear + t * (2.0 * square + 3.0 * t * cube)) * last / Length;
            return b + 0.5 * t * (linear + t * (square + t * cube));
        }
    }

    /// <summary>The skin of an uncut potato. Its value is measured from the centreline, so it is not a true distance.</summary>
    public sealed class PotatoSurface : Surface
    {
        public readonly PotatoShape Shape;

        public PotatoSurface(PotatoShape shape) => Shape = shape;

        public override double Value(Double3 p) => Shape.Depth(p.X, p.Y, p.Z);
        public override bool MayCross(Box box) => true;
    }

    /// <summary>A potato as it is after peeling: everything deeper under the skin than the peeler goes.</summary>
    public sealed class PeeledSurface : Surface
    {
        public readonly PotatoShape Shape;
        public readonly double Depth;

        public PeeledSurface(PotatoShape shape, double depth)
        {
            Shape = shape;
            Depth = depth;
        }

        /// <summary>Near the ends the skin runs at a slant, so there the distance to it is shorter than straight out from the middle.</summary>
        public override double Value(Double3 p) => Shape.Depth(p.X, p.Y, p.Z) / Shape.Slant(p.X) - Depth;
        public override bool MayCross(Box box) => true;
    }
}
