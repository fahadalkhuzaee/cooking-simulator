using System;

namespace Cookin.Simulation
{
    /// <summary>
    /// The outline of one uncut potato in metres, long axis along x, with gentle lumps.
    /// It is a formula, not a mesh, so display and simulation can both sample the same potato.
    /// </summary>
    public sealed class PotatoShape
    {
        const double Bend = 0.003;
        const double Bluntness = 2.4;

        readonly double halfLength, halfWidth, halfHeight, bend, phase1, phase2, phase3;
        /// <summary>The slow part of the formula, worked out once for each place along x where the grid takes samples.</summary>
        readonly Ring[] rings;

        /// <summary>The first potato: 100 x 68 x 60 mm.</summary>
        public PotatoShape() : this(0, 1.0) { }

        /// <param name="seed">Gives each potato its own proportions and lumps. The same seed always gives the same potato.</param>
        /// <param name="size">1 is a potato about 100 mm long.</param>
        public PotatoShape(int seed, double size)
        {
            Seed = seed;
            Size = size;
            var random = new Random(seed);
            halfLength = 0.050 * size * Vary(0.10);
            halfWidth = 0.034 * size * Vary(0.07);
            halfHeight = 0.030 * size * Vary(0.07);
            bend = Bend * size * Vary(0.80);
            phase1 = 0.6 + Turn();
            phase2 = -1.1 + Turn();
            phase3 = 0.4 + Turn();
            rings = new Ring[2 * (int)Math.Ceiling(halfLength / FoodPiece.SampleSize)];
            for (int i = 0; i < rings.Length; i++) rings[i] = RingAt(FoodPiece.SamplePosition(i - rings.Length / 2, 0, 0).X);

            double Vary(double share) => seed == 0 ? 1.0 : 1.0 + share * (2.0 * random.NextDouble() - 1.0);
            double Turn() => seed == 0 ? 0.0 : 2.0 * Math.PI * random.NextDouble();
        }

        public int Seed { get; }
        public double Size { get; }
        public double HalfLength => halfLength;

        /// <summary>Half the size of a box that is sure to hold the potato, in whole cells.</summary>
        public Double3 Reach
        {
            get
            {
                double across = Math.Ceiling(1000.0 * (1.055 * Math.Max(halfWidth, halfHeight) + bend)) * 0.001;
                return new Double3(Math.Ceiling(1000.0 * halfLength) * 0.001, across, across);
            }
        }

        /// <summary>Height of the centreline at x.</summary>
        public double CentreHeight(double x)
        {
            double u = x / halfLength;
            return bend * (1.0 - u * u);
        }

        /// <summary>Distance from the centreline to the skin. Angle 0 points along z, a quarter turn along y.</summary>
        public double Radius(double x, double angle) => Radius(x, Math.Cos(angle), Math.Sin(angle));

        /// <summary>How far a point lies inside the skin, measured straight out from the centreline. Negative outside.</summary>
        public double Depth(double x, double y, double z)
        {
            double height = y - CentreHeight(x);
            double distance = Math.Sqrt(height * height + z * z);
            double beyondTip = Math.Max(Math.Abs(x) - halfLength, 0.0);
            if (distance < 1e-12) return Radius(x, 1.0, 0.0) - beyondTip;
            return Radius(x, z / distance, height / distance) - distance - beyondTip;
        }

        /// <summary>How much longer the way straight out is than the shortest way to the skin, at x.</summary>
        public double Slant(double x)
        {
            double u = Math.Min(Math.Abs(x / halfLength), 0.9999);
            double slope = 0.5 * Bluntness * Math.Pow(u, Bluntness - 1.0) / Math.Sqrt(1.0 - Math.Pow(u, Bluntness)) * 0.5 * (halfWidth + halfHeight) / halfLength;
            return Math.Sqrt(1.0 + slope * slope);
        }

        public bool Contains(double x, double y, double z) => Depth(x, y, z) > 0.0;

        double Radius(double x, double cos, double sin)
        {
            if (Math.Abs(x / halfLength) >= 1.0) return 0.0;

            int place = (int)Math.Floor(x / FoodPiece.SampleSize) + rings.Length / 2;
            Ring ring = place >= 0 && place < rings.Length && rings[place].X == x ? rings[place] : RingAt(x);
            double across = halfHeight * cos;
            double up = halfWidth * sin;
            double ellipse = halfWidth * halfHeight / Math.Sqrt(across * across + up * up);

            // sin(phase + n * angle), expanded so no inverse trigonometry is needed per sample.
            double cos2 = cos * cos - sin * sin, sin2 = 2.0 * sin * cos;
            double cos3 = cos2 * cos - sin2 * sin, sin3 = sin2 * cos + cos2 * sin;
            double lumps = 1.0
                + 0.030 * (ring.Sin1 * cos + ring.Cos1 * sin)
                + 0.014 * (ring.Sin2 * cos2 + ring.Cos2 * sin2)
                + 0.009 * (ring.Sin3 * cos3 + ring.Cos3 * sin3);
            return ring.Taper * ellipse * lumps;
        }

        Ring RingAt(double x)
        {
            double u = x / halfLength;
            double a = 2.3 * u + phase1, b = 3.7 * u + phase2, c = 6.1 * u + phase3;
            return new Ring
            {
                X = x,
                Taper = Math.Sqrt(1.0 - Math.Pow(Math.Min(Math.Abs(u), 1.0), Bluntness)),
                Sin1 = Math.Sin(a), Cos1 = Math.Cos(a),
                Sin2 = Math.Sin(b), Cos2 = Math.Cos(b),
                Sin3 = Math.Sin(c), Cos3 = Math.Cos(c)
            };
        }

        /// <summary>Everything about the outline at one x that does not depend on the angle.</summary>
        struct Ring
        {
            public double X, Taper, Sin1, Cos1, Sin2, Cos2, Sin3, Cos3;
        }
    }
}
