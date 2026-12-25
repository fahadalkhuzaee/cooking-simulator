using System.Diagnostics;
using System.Linq;
using Cookin.Simulation;
using NUnit.Framework;

namespace Cookin.Tests
{
    /// <summary>A browser has one thread for everything. The food must not notice.</summary>
    public class WorkersTests
    {
        [TearDown]
        public void Restore() => Workers.Alone = false;

        [Test]
        public void OneThreadCutsAndCooksTheSame()
        {
            (double mass, double middle, double brown, double area, string times) many = CutAndFry(false), one = CutAndFry(true);
            TestContext.WriteLine($"many threads: {many.times}; one thread: {one.times}");
            Assert.That(one.mass, Is.EqualTo(many.mass).Within(1e-9).Percent);
            Assert.That(one.middle, Is.EqualTo(many.middle).Within(1e-9));
            Assert.That(one.brown, Is.EqualTo(many.brown).Within(1e-9));
            Assert.That(one.area, Is.EqualTo(many.area).Within(1e-9).Percent);
        }

        static (double, double, double, double, string) CutAndFry(bool alone)
        {
            Workers.Alone = alone;
            var watch = Stopwatch.StartNew();
            FoodPiece potato = FoodPiece.CreatePotato(1);
            double made = watch.Elapsed.TotalMilliseconds;
            int next = 2;
            CutResult cut = Cutter.Apply(potato, PlaneSurface.Through(potato.CentreOfMass, new Double3(1, 0, 0)), ref next);
            PieceSurface surface = PieceSurface.Build(cut.Kept[0]);
            double cutting = watch.Elapsed.TotalMilliseconds - made;
            var grid = new CookingGrid(cut.Kept[0], surface);
            Exposure[] oil = Enumerable.Repeat(new Exposure(180.0, 400.0), grid.Patches.Count).ToArray();
            double before = watch.Elapsed.TotalMilliseconds;
            for (int i = 0; i < 60; i++) grid.Advance(1.0, oil);
            double cooking = watch.Elapsed.TotalMilliseconds - before;
            PieceReading end = grid.Summary();
            return (end.Mass, grid.TemperatureAt(cut.Kept[0].CentreOfMass), end.Browning, surface.Area,
                $"potato {made:F0} ms, cut in half {cutting:F0} ms, 60 s of frying half a potato {cooking:F0} ms");
        }
    }
}
