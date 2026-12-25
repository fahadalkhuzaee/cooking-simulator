using System;

namespace Cookin.Simulation
{
    /// <summary>A point or direction in metres, in the frame of the original uncut food.</summary>
    public readonly struct Double3
    {
        public readonly double X, Y, Z;

        public Double3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public double Length => Math.Sqrt(Dot(this, this));
        public Double3 Normalized => this * (1.0 / Math.Max(Length, 1e-300));

        public static Double3 operator +(Double3 a, Double3 b) => new Double3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Double3 operator -(Double3 a, Double3 b) => new Double3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Double3 operator *(Double3 a, double s) => new Double3(a.X * s, a.Y * s, a.Z * s);
        public static double Dot(Double3 a, Double3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        public static Double3 Cross(Double3 a, Double3 b) =>
            new Double3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    }

    public readonly struct Box
    {
        public readonly Double3 Min, Max;

        public Box(Double3 min, Double3 max)
        {
            Min = min;
            Max = max;
        }

        public Double3 Centre => (Min + Max) * 0.5;
        public Double3 HalfSize => (Max - Min) * 0.5;
    }
}
