using System;

namespace Cookin.Simulation
{
    /// <summary>
    /// How a drying piece has drawn in from its original shape. Every side moves inward by the same distance, so a slice gets
    /// thinner but hardly narrower, as real ones do. Flat faces stay flat. The default value changes nothing.
    /// </summary>
    public readonly struct Squeeze
    {
        readonly Double3 centre, x, y, z;
        /// <summary>Share taken off the length along each direction.</summary>
        readonly double lessX, lessY, lessZ;

        /// <summary>How much shorter the length, width and thickness each are, in metres.</summary>
        public readonly double Shorter;

        /// <summary>Volume left, as a share of the original.</summary>
        public double Kept => (1.0 - lessX) * (1.0 - lessY) * (1.0 - lessZ);
        /// <summary>The typical change of any one length, as a share.</summary>
        public double Scale => Math.Pow(Kept, 1.0 / 3.0);

        /// <param name="centre">The point that stays where it is.</param>
        /// <param name="kept">Share of the original volume to end up with.</param>
        public Squeeze(PieceHull hull, Double3 centre, double kept)
        {
            this.centre = centre;
            x = hull.Along;
            y = hull.Across;
            z = hull.Through;
            double a = hull.ExtentAlong, b = hull.ExtentAcross, c = hull.Thickness, low = 0.0, high = Math.Min(a, Math.Min(b, c));
            for (int i = 0; i < 50 && kept < 1.0; i++)
            {
                double middle = 0.5 * (low + high);
                if ((1.0 - middle / a) * (1.0 - middle / b) * (1.0 - middle / c) > kept) low = middle;
                else high = middle;
            }
            Shorter = low;
            lessX = low / a;
            lessY = low / b;
            lessZ = low / c;
        }

        /// <summary>From the original food to the food as it is now.</summary>
        public Double3 Apply(Double3 point) => point - Part(point - centre, lessX, lessY, lessZ);
        /// <summary>The way back, from the food as it is now to the original.</summary>
        public Double3 Undo(Double3 point) => point + Part(point - centre, lessX / (1.0 - lessX), lessY / (1.0 - lessY), lessZ / (1.0 - lessZ));

        /// <summary>Not a unit vector: its length shows how much that direction shrank.</summary>
        public Double3 ApplyDirection(Double3 direction) => direction - Part(direction, lessX, lessY, lessZ);
        public Double3 UndoDirection(Double3 direction) => direction + Part(direction, lessX / (1.0 - lessX), lessY / (1.0 - lessY), lessZ / (1.0 - lessZ));

        /// <summary>How much of its area a small patch of the surface has left.</summary>
        public double AreaLeft(Double3 normal) => Kept * UndoDirection(normal).Length;

        Double3 Part(Double3 v, double alongX, double alongY, double alongZ) =>
            x * (alongX * Double3.Dot(v, x)) + y * (alongY * Double3.Dot(v, y)) + z * (alongZ * Double3.Dot(v, z));
    }
}
