using System;
using System.Linq;
using Cookin.Simulation;
using NUnit.Framework;

namespace Cookin.Tests
{
    /// <summary>Compares heating with exact textbook solutions: 20 C food whose surface meets 100 C.</summary>
    public class HeatTests
    {
        const double Diffusivity = 0.1422e-6, HeatPerVolume = 1080.0 * 3390.0, Conductivity = Diffusivity * HeatPerVolume;
        const double PerfectContact = 1e12;

        /// <summary>A block cut out of a ball of food, turned so its sides do not line up with the grid when asked.</summary>
        static FoodPiece Block(double x, double y, double z, bool tilted)
        {
            var reach = new Double3(0.055, 0.055, 0.055);
            FoodPiece piece = FoodPiece.Create(1, new SphereSurface(default, 0.0545), new Box(reach * -1.0, reach), 20.0, PotatoKind.AllRound);
            int id = 2;
            var axes = new[] { new Double3(1, 0, 0), new Double3(0, 1, 0), new Double3(0, 0, 1) };
            var half = new[] { x / 2, y / 2, z / 2 };
            for (int i = 0; i < 3; i++)
            {
                Double3 n = tilted ? Tilt(axes[i]) : axes[i];
                piece = Cutter.Apply(piece, PlaneSurface.Through(n * half[i], n), ref id).Kept[0];
                piece = Cutter.Apply(piece, PlaneSurface.Through(n * -half[i], n * -1.0), ref id).Kept[0];
            }
            return piece;
        }

        static Double3 Tilt(Double3 v)
        {
            double a = 0.4, b = 0.7;
            var r = new Double3(v.X * Math.Cos(a) - v.Y * Math.Sin(a), v.X * Math.Sin(a) + v.Y * Math.Cos(a), v.Z);
            return new Double3(r.X, r.Y * Math.Cos(b) - r.Z * Math.Sin(b), r.Y * Math.Sin(b) + r.Z * Math.Cos(b));
        }

        static CookingGrid Grid(FoodPiece piece) => new CookingGrid(piece, PieceSurface.Build(piece), CookingModel.Inert(piece.Kind, Conductivity, HeatPerVolume));

        static Exposure[] Everywhere(CookingGrid grid, double temperature, double transfer) =>
            Enumerable.Repeat(new Exposure(temperature, transfer), grid.Patches.Count).ToArray();

        /// <summary>Share of the starting difference left at the middle of a slab whose faces are held at a fixed temperature.</summary>
        static double SlabLeft(double thickness, double seconds)
        {
            double sum = 0.0, fourier = Diffusivity * seconds / (thickness * thickness);
            for (int n = 0; n < 60; n++)
            {
                double odd = 2 * n + 1;
                sum += (n % 2 == 0 ? 1.0 : -1.0) / odd * Math.Exp(-odd * odd * Math.PI * Math.PI * fourier);
            }
            return 4.0 / Math.PI * sum;
        }

        static double ExactTime(double x, double y, double z)
        {
            double low = 1.0, high = 20000.0;
            for (int i = 0; i < 60; i++)
            {
                double t = 0.5 * (low + high);
                if (SlabLeft(x, t) * SlabLeft(y, t) * SlabLeft(z, t) > 0.125) low = t;
                else high = t;
            }
            return low;
        }

        [TestCase(0.052, 0.052, 0.052, false, 0.02)]
        [TestCase(0.052, 0.052, 0.052, true, 0.02)]
        [TestCase(0.020, 0.020, 0.020, false, 0.02)]
        [TestCase(0.020, 0.020, 0.020, true, 0.02)]
        [TestCase(0.010, 0.010, 0.080, false, 0.03)]
        [TestCase(0.010, 0.010, 0.080, true, 0.03)]
        [TestCase(0.005, 0.030, 0.030, false, 0.05)]
        [TestCase(0.005, 0.030, 0.030, true, 0.05)]
        public void CentreReachesNinetyDegreesOnTime(double x, double y, double z, bool tilted, double allowed)
        {
            CookingGrid grid = Grid(Block(x, y, z, tilted));
            Exposure[] hot = Everywhere(grid, 100.0, PerfectContact);
            const double step = 0.5;
            double exact = ExactTime(x, y, z), time = 0.0, before = 20.0, now = 20.0;
            while (now < 90.0)
            {
                grid.Advance(step, hot);
                time += step;
                before = now;
                now = grid.TemperatureAt(default);
            }
            time -= step * (now - 90.0) / (now - before);
            TestContext.WriteLine($"{x * 1000} x {y * 1000} x {z * 1000} mm {(tilted ? "tilted" : "level")}: {time / 60.0:F3} min, exact {exact / 60.0:F3}, error {time / exact - 1.0:P2}, step {grid.TimeStep:F2} s, {grid.NodeCount} nodes");
            Assert.That(time, Is.EqualTo(exact).Within(100.0 * allowed).Percent);
        }

        /// <summary>A ball in moderately good contact. This only comes out right if the surface area is right.</summary>
        [Test]
        public void BallInLiquidMatchesTheExactSolution()
        {
            const double radius = 0.015, transfer = 100.0, seconds = 300.0;
            var reach = new Double3(0.016, 0.016, 0.016);
            CookingGrid grid = Grid(FoodPiece.Create(1, new SphereSurface(default, radius), new Box(reach * -1.0, reach), 20.0, PotatoKind.AllRound));
            grid.Advance(seconds, Everywhere(grid, 100.0, transfer));

            double biot = transfer * radius / Conductivity, fourier = Diffusivity * seconds / (radius * radius), left = 0.0;
            for (int n = 0; n < 40; n++)
            {
                // Roots of 1 - z / tan(z) = Bi, one in each interval of pi.
                double low = n * Math.PI + 1e-9, high = (n + 1) * Math.PI - 1e-9;
                for (int i = 0; i < 80; i++)
                {
                    double mid = 0.5 * (low + high);
                    if (1.0 - mid / Math.Tan(mid) < biot) low = mid;
                    else high = mid;
                }
                left += 4.0 * (Math.Sin(low) - low * Math.Cos(low)) / (2.0 * low - Math.Sin(2.0 * low)) * Math.Exp(-low * low * fourier);
            }
            double exact = 100.0 - 80.0 * left, centre = grid.TemperatureAt(default);
            TestContext.WriteLine($"centre after 5 min: {centre:F2} C, exact {exact:F2} C");
            Assert.That(centre, Is.EqualTo(exact).Within(0.8));
        }

        /// <summary>Frying drives heat in and water out at once. Every joule and every gram must be accounted for.</summary>
        [Test]
        public void HeatAndWaterAreNeitherMadeNorLost()
        {
            FoodPiece fry = Block(0.010, 0.010, 0.050, true);
            var grid = new CookingGrid(fry, PieceSurface.Build(fry));
            double heat = grid.HeatHeld, water = grid.WaterMass;
            Exposure[] oil = Everywhere(grid, 180.0, 400.0);
            for (int i = 0; i < 300; i++) grid.Advance(1.0, oil);
            PieceReading fried = grid.Summary();
            TestContext.WriteLine($"5 min at 180 C: heat in {grid.HeatIn:F1} J, left with steam {grid.SteamHeat:F1} J, water lost {grid.SteamMass / water:P1}, mean {fried.Mean:F1} C, hottest {fried.Hottest:F1} C, step {grid.TimeStep:F3} s");
            Assert.That(grid.SteamMass, Is.GreaterThan(0.0));
            Assert.That(fried.Hottest, Is.InRange(100.0, 180.0));
            Assert.That(grid.WaterMass + grid.SteamMass, Is.EqualTo(water).Within(1e-8).Percent);
            Assert.That(grid.HeatHeld + grid.SteamHeat - heat, Is.EqualTo(grid.HeatIn).Within(1e-8).Percent);
            Assert.That(grid.Snapshot().Mass, Is.EqualTo(fry.Mass - grid.SteamMass).Within(1e-8).Percent);
        }

        /// <summary>Hot food left in room air cools, dries a little, and never drops far below the room's own temperature.</summary>
        [Test]
        public void RestingInAirCoolsAndDries()
        {
            FoodPiece cube = Block(0.020, 0.020, 0.020, false);
            var grid = new CookingGrid(cube, PieceSurface.Build(cube));
            grid.Advance(1.0, Everywhere(grid, 95.0, 1e6));
            for (int i = 0; i < 900; i++) grid.Advance(1.0, Everywhere(grid, 95.0, 2000.0));
            double heat = grid.HeatHeld, start = grid.MeanTemperature, entered = grid.HeatIn, water = grid.WaterMass, steam = grid.SteamHeat;
            Exposure[] air = Enumerable.Repeat(Exposure.Air(20.0, 12.0, 0.5 * Water.SteamPressure(20.0), 20.0), grid.Patches.Count).ToArray();
            for (int i = 0; i < 600; i++) grid.Advance(1.0, air);
            TestContext.WriteLine($"10 min in air: {start:F1} to {grid.MeanTemperature:F1} C, lost {1.0 - grid.WaterMass / water:P1} of its water");
            Assert.That(grid.HeatHeld + grid.SteamHeat - steam - heat, Is.EqualTo(grid.HeatIn - entered).Within(1e-6).Percent);
            Assert.That(grid.MeanTemperature, Is.InRange(15.0, 60.0));
            Assert.That(grid.WaterMass, Is.LessThan(water));
        }

        [Test]
        public void WarmthEvensOutWithoutHeatFromOutside()
        {
            CookingGrid grid = Grid(Block(0.020, 0.020, 0.020, true));
            grid.Advance(20.0, Everywhere(grid, 100.0, PerfectContact));
            double mean = grid.MeanTemperature;
            grid.Advance(4000.0, Everywhere(grid, 0.0, 1e-30));
            grid.Extremes(out double coldest, out double hottest);
            Assert.That(coldest, Is.EqualTo(mean).Within(1e-3));
            Assert.That(hottest, Is.EqualTo(mean).Within(1e-3));
        }

        [Test]
        public void CuttingHotFoodKeepsItsHeat()
        {
            FoodPiece block = Block(0.020, 0.030, 0.012, true);
            CookingGrid grid = Grid(block);
            grid.Advance(40.0, Everywhere(grid, 100.0, 1000.0));
            FoodPiece warm = grid.Snapshot();
            int id = 10;
            CutResult cut = Cutter.Apply(warm, PlaneSurface.Through(default, new Double3(1, 0.3, 0.2)), ref id);
            double after = cut.Kept.Concat(cut.Removed).Sum(p => p.Volume * p.MeanTemperature);
            Assert.That(warm.MeanTemperature, Is.EqualTo(grid.MeanTemperature).Within(1e-9).Percent);
            Assert.That(after, Is.EqualTo(warm.Volume * warm.MeanTemperature).Within(1e-9).Percent);
        }
    }
}
