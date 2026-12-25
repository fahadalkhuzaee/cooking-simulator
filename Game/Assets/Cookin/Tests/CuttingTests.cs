using System;
using System.Collections.Generic;
using System.Linq;
using Cookin.Simulation;
using NUnit.Framework;

namespace Cookin.Tests
{
    public class CuttingTests
    {
        const double Radius = 0.030;
        static readonly Double3 Offcentre = new Double3(0.00031, -0.00017, 0.00023);

        static FoodPiece Ball()
        {
            var reach = new Double3(0.031, 0.031, 0.031);
            return FoodPiece.Create(1, new SphereSurface(Offcentre, Radius), new Box(reach * -1.0, reach), 20.0, PotatoKind.AllRound);
        }

        static Double3 RandomDirection(Random random)
        {
            while (true)
            {
                var d = new Double3(random.NextDouble() * 2 - 1, random.NextDouble() * 2 - 1, random.NextDouble() * 2 - 1);
                if (d.Length > 0.1 && d.Length < 1.0) return d.Normalized;
            }
        }

        [Test]
        public void SphereVolumeIsWithinATenthOfAPercent()
        {
            double exact = 4.0 / 3.0 * Math.PI * Math.Pow(Radius, 3);
            FoodPiece ball = Ball();
            PieceSurface surface = PieceSurface.Build(ball);
            TestContext.WriteLine($"grid error {ball.Volume / exact - 1:P4}, mesh volume error {surface.EnclosedVolume() / exact - 1:P3}, mesh area error {surface.Area / (4 * Math.PI * Radius * Radius) - 1:P3}");
            Assert.That(ball.Volume, Is.EqualTo(exact).Within(0.1).Percent);
            Assert.That(surface.EnclosedVolume(), Is.EqualTo(exact).Within(0.5).Percent);
            Assert.That(surface.Area, Is.EqualTo(4.0 * Math.PI * Radius * Radius).Within(0.5).Percent);
        }

        [Test]
        public void SphereCapsAreWithinHalfAPercent()
        {
            var random = new Random(7);
            FoodPiece ball = Ball();
            double worst = 0.0;
            for (int i = 0; i < 12; i++)
            {
                int id = 2;
                Double3 normal = RandomDirection(random);
                double distance = (random.NextDouble() * 1.4 - 0.7) * Radius;
                CutResult cut = Cutter.Apply(ball, PlaneSurface.Through(Offcentre + normal * distance, normal), ref id);
                double height = Radius - distance;
                double exact = Math.PI * height * height * (3.0 * Radius - height) / 3.0;
                worst = Math.Max(worst, Math.Abs(cut.Removed.Single().Volume / exact - 1.0));
            }
            TestContext.WriteLine($"worst cap error {worst:P4}");
            Assert.That(worst, Is.LessThan(0.005));
        }

        [Test]
        public void SeventeenRandomCutsLoseNothing()
        {
            var random = new Random(3);
            FoodPiece potato = FoodPiece.CreatePotato(1);
            var pieces = new List<FoodPiece> { potato };
            int id = 2;
            for (int i = 0; i < 17; i++)
            {
                Double3 normal = RandomDirection(random);
                var plane = PlaneSurface.Through(RandomDirection(random) * (random.NextDouble() * 0.015), normal);
                pieces = pieces.SelectMany(piece =>
                {
                    CutResult cut = Cutter.Apply(piece, plane, ref id, false, 0.0);
                    return cut.Succeeded ? cut.Kept.Concat(cut.Removed) : new[] { piece };
                }).ToList();
            }
            TestContext.WriteLine($"{pieces.Count} pieces");
            Assert.That(pieces.Count, Is.GreaterThan(100));
            Assert.That(pieces.Sum(p => p.SampleCount), Is.EqualTo(potato.SampleCount));
            Assert.That(pieces.Sum(p => p.Mass), Is.EqualTo(potato.Mass).Within(1e-9).Percent);
            Assert.That(pieces.Sum(p => p.WaterMass), Is.EqualTo(potato.WaterMass).Within(1e-9).Percent);
        }

        [Test]
        public void RepeatingACutTakesNothingMore()
        {
            int id = 2;
            FoodPiece potato = FoodPiece.CreatePotato(1);
            var plane = PlaneSurface.Through(new Double3(0.0031, 0, 0), new Double3(1, 0.4, 0.2));
            FoodPiece kept = Cutter.Apply(potato, plane, ref id).Kept.Single();
            CutResult again = Cutter.Apply(kept, plane, ref id);
            Assert.That(again.Succeeded, Is.False);

            var scoop = new SphereSurface(new Double3(0, 0.030, 0), 0.010);
            FoodPiece carved = Cutter.Apply(potato, scoop, ref id, true).Kept.Single();
            Assert.That(Cutter.Apply(carved, scoop, ref id, true).Succeeded, Is.False);
        }

        [Test]
        public void OneCutThroughACurvedPieceMakesThree()
        {
            int id = 2;
            // Scooping the top leaves a saddle, so a level cut just above its floor frees both ends.
            FoodPiece saddle = Cutter.Apply(FoodPiece.CreatePotato(1), new SphereSurface(new Double3(0, 0.075, 0), 0.070), ref id, true).Kept[0];
            CutResult cut = Cutter.Apply(saddle, PlaneSurface.Through(new Double3(0, 0.014, 0), new Double3(0, 1, 0)), ref id);
            Assert.That(cut.Kept.Count + cut.Removed.Count, Is.EqualTo(3));
        }

        [Test]
        public void CubeHasFlatFacesAndSharpEdges()
        {
            const double side = 0.020;
            int id = 2;
            FoodPiece piece = Ball();
            foreach (var axis in new[] { new Double3(1, 0, 0), new Double3(0, 1, 0), new Double3(0, 0, 1) })
            {
                // Tilted, so the faces do not line up with the grid.
                Double3 n = Tilt(axis);
                piece = Cutter.Apply(piece, PlaneSurface.Through(n * (side / 2), n), ref id).Kept[0];
                piece = Cutter.Apply(piece, PlaneSurface.Through(n * (-side / 2), n * -1.0), ref id).Kept[0];
            }
            PieceSurface surface = PieceSurface.Build(piece);
            TestContext.WriteLine($"grid volume error {piece.Volume / Math.Pow(side, 3) - 1:P3}, mesh area error {surface.Area / (6 * side * side) - 1:P3}");
            Assert.That(piece.Volume, Is.EqualTo(Math.Pow(side, 3)).Within(0.5).Percent);
            Assert.That(surface.Area, Is.EqualTo(6.0 * side * side).Within(1.0).Percent);
            Assert.That(surface.SkinArea, Is.Zero);
            double furthest = surface.Positions.Max(p => p.Length);
            var hull = new PieceHull(piece, surface);
            foreach (double size in new[] { hull.Length, hull.Width, hull.Thickness }) Assert.That(size, Is.EqualTo(side).Within(0.0003));
            Assert.That(furthest, Is.EqualTo(side / 2 * Math.Sqrt(3)).Within(0.0003), "corners must reach the true corner");
        }

        static Double3 Tilt(Double3 v)
        {
            double a = 0.4, b = 0.7;
            var r = new Double3(v.X * Math.Cos(a) - v.Y * Math.Sin(a), v.X * Math.Sin(a) + v.Y * Math.Cos(a), v.Z);
            return new Double3(r.X, r.Y * Math.Cos(b) - r.Z * Math.Sin(b), r.Y * Math.Sin(b) + r.Z * Math.Cos(b));
        }

        [Test]
        public void CrumbsAndMissesAreRefused()
        {
            int id = 2;
            FoodPiece ball = Ball();
            var x = new Double3(1, 0, 0);
            Assert.That(Cutter.Apply(ball, PlaneSurface.Through(x * 0.0300, x), ref id).Refusal, Does.Contain("crumb"));
            Assert.That(Cutter.Apply(ball, PlaneSurface.Through(x * 0.04, x), ref id).Refusal, Does.Contain("does not touch"));
            Assert.That(Cutter.Apply(ball, new SphereSurface(Offcentre, 0.05), ref id).Refusal, Does.Contain("whole piece"));
            Assert.That(id, Is.EqualTo(2), "a refused cut must not use up numbers");
        }

        [Test]
        public void MassPropertiesMatchASolidSphere()
        {
            FoodPiece ball = Ball();
            double exact = 0.4 * ball.Mass * Radius * Radius;
            Assert.That((ball.CentreOfMass - Offcentre).Length, Is.LessThan(1e-6));
            for (int i = 0; i < 3; i++) Assert.That(ball.Inertia[i], Is.EqualTo(exact).Within(0.1).Percent);
            for (int i = 3; i < 6; i++) Assert.That(Math.Abs(ball.Inertia[i]), Is.LessThan(exact * 1e-3));
        }

        [Test]
        public void PrincipalAxesRebuildTheInertia()
        {
            int id = 2;
            FoodPiece wedge = Cutter.Apply(FoodPiece.CreatePotato(1), PlaneSurface.Through(new Double3(0.02, 0.01, 0), new Double3(1, 0.8, 0.5)), ref id).Removed[0];
            var axes = new PrincipalAxes(wedge.Inertia);
            double xx = axes.MomentX * axes.X.X * axes.X.X + axes.MomentY * axes.Y.X * axes.Y.X + axes.MomentZ * axes.Z.X * axes.Z.X;
            double xy = axes.MomentX * axes.X.X * axes.X.Y + axes.MomentY * axes.Y.X * axes.Y.Y + axes.MomentZ * axes.Z.X * axes.Z.Y;
            Assert.That(xx, Is.EqualTo(wedge.Inertia[0]).Within(1e-9).Percent);
            Assert.That(xy, Is.EqualTo(wedge.Inertia[3]).Within(wedge.Inertia[0] * 1e-9));
            Assert.That(Math.Abs(Double3.Dot(axes.X, axes.Y)), Is.LessThan(1e-9));
        }
    }
}
