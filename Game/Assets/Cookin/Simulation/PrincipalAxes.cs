using System;

namespace Cookin.Simulation
{
    /// <summary>The three directions a piece spins cleanly about, and its moment of inertia about each, in kg m2.</summary>
    public readonly struct PrincipalAxes
    {
        public readonly Double3 X, Y, Z;
        public readonly double MomentX, MomentY, MomentZ;

        public PrincipalAxes(double[] inertia)
        {
            var m = new[,]
            {
                { inertia[0], inertia[3], inertia[4] },
                { inertia[3], inertia[1], inertia[5] },
                { inertia[4], inertia[5], inertia[2] }
            };
            var axes = new[,] { { 1.0, 0.0, 0.0 }, { 0.0, 1.0, 0.0 }, { 0.0, 0.0, 1.0 } };

            // Jacobi's method: rotate away one off-diagonal product at a time.
            for (int sweep = 0; sweep < 12; sweep++)
            {
                Rotate(m, axes, 0, 1);
                Rotate(m, axes, 0, 2);
                Rotate(m, axes, 1, 2);
            }
            X = new Double3(axes[0, 0], axes[1, 0], axes[2, 0]);
            Y = new Double3(axes[0, 1], axes[1, 1], axes[2, 1]);
            Z = Double3.Cross(X, Y);
            MomentX = m[0, 0];
            MomentY = m[1, 1];
            MomentZ = m[2, 2];
        }

        static void Rotate(double[,] m, double[,] axes, int p, int q)
        {
            if (Math.Abs(m[p, q]) <= 1e-15 * (Math.Abs(m[p, p]) + Math.Abs(m[q, q]))) return;
            double theta = (m[q, q] - m[p, p]) / (2.0 * m[p, q]);
            double t = (theta >= 0.0 ? 1.0 : -1.0) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1.0));
            double c = 1.0 / Math.Sqrt(t * t + 1.0), s = t * c;
            for (int k = 0; k < 3; k++)
            {
                double a = m[k, p], b = m[k, q];
                m[k, p] = c * a - s * b;
                m[k, q] = s * a + c * b;
            }
            for (int k = 0; k < 3; k++)
            {
                double a = m[p, k], b = m[q, k];
                m[p, k] = c * a - s * b;
                m[q, k] = s * a + c * b;
                a = axes[k, p];
                b = axes[k, q];
                axes[k, p] = c * a - s * b;
                axes[k, q] = s * a + c * b;
            }
        }
    }
}
