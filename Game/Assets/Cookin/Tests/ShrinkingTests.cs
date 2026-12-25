using System;
using System.IO;
using NUnit.Framework;
using Cookin.Simulation;

namespace Cookin.Tests
{
    /// <summary>Exact checks on shrinking and oil. How they compare with real food is in ValidationTests.</summary>
    public class ShrinkingTests
    {
        static Exposure[] All(CookingGrid grid, Exposure spot)
        {
            var around = new Exposure[grid.Patches.Count];
            for (int i = 0; i < around.Length; i++) around[i] = spot;
            return around;
        }

        static void Run(CookingGrid grid, Exposure spot, int seconds)
        {
            Exposure[] around = All(grid, spot);
            for (int i = 0; i < seconds; i++) grid.Advance(1.0, around);
        }

        static CookingGrid Fry(out FoodPiece food, int seconds = 180)
        {
            food = Shapes.Block(1, PotatoKind.AllRound, 0.060, 0.010, 0.010);
            var grid = new CookingGrid(food, PieceSurface.Build(food));
            Run(grid, Exposure.Oil(180.0, 500.0), seconds);
            return grid;
        }

        [Test]
        public void EverySideMovesInTheSame()
        {
            FoodPiece food = Shapes.Block(1, PotatoKind.AllRound, 0.050, 0.004, 0.030);
            var hull = new PieceHull(food, PieceSurface.Build(food));
            var squeeze = new Squeeze(hull, food.CentreOfMass, 0.6);
            Assert.That(squeeze.Kept, Is.EqualTo(0.6).Within(1e-9));
            Double3 point = food.CentreOfMass + new Double3(0.021, -0.001, 0.012);
            Assert.That((squeeze.Undo(squeeze.Apply(point)) - point).Length, Is.LessThan(1e-12));
            Assert.That((squeeze.Apply(food.CentreOfMass) - food.CentreOfMass).Length, Is.LessThan(1e-12));
            // The big faces of a slice lose little, its thin edges a lot.
            double length = hull.Length - squeeze.Shorter, width = hull.Width - squeeze.Shorter, thickness = hull.Thickness - squeeze.Shorter;
            Assert.That(length * width * thickness / (hull.Length * hull.Width * hull.Thickness), Is.EqualTo(0.6).Within(1e-9));
            Assert.That(squeeze.AreaLeft(new Double3(0, 1, 0)), Is.EqualTo(length * width / (hull.Length * hull.Width)).Within(1e-6));
            Assert.That(squeeze.AreaLeft(new Double3(1, 0, 0)), Is.EqualTo(width * thickness / (hull.Width * hull.Thickness)).Within(1e-6));
        }

        [Test]
        public void NoSqueezeChangesNothing()
        {
            Squeeze none = default;
            var point = new Double3(0.01, 0.02, 0.03);
            Assert.That((none.Apply(point) - point).Length, Is.Zero);
            Assert.That((none.Undo(point) - point).Length, Is.Zero);
            Assert.That(none.Kept, Is.EqualTo(1.0));
        }

        [Test]
        public void WeightIsDryMatterWaterAndOil()
        {
            CookingGrid grid = Fry(out FoodPiece food);
            Assert.That(grid.Summary().Oil, Is.GreaterThan(0.0));
            Run(grid, new Exposure(21.0, 10.0), 120);
            PieceReading now = grid.Summary();
            Assert.That(now.Oil, Is.EqualTo(grid.OilTaken).Within(1e-12));
            Assert.That(now.Mass, Is.EqualTo(food.DryMass + grid.WaterMass + grid.OilTaken).Within(1e-12));
            Assert.That(now.SteamLost, Is.EqualTo(food.WaterMass - grid.WaterMass).Within(1e-9));
            Assert.That(now.Volume, Is.LessThan(food.Volume));
            TestContext.WriteLine($"{food.Mass * 1000:F2} g raw, {now.Mass * 1000:F2} g fried, of it {now.Oil * 1000:F2} g oil, {100 * now.Volume / food.Volume:F0}% of its volume");
        }

        [Test]
        public void OilComesFromThePotAndGoesBack()
        {
            CookingGrid grid = Fry(out _);
            double during = grid.OilTaken;
            Run(grid, new Exposure(21.0, 10.0), 1);
            double lifted = grid.OilTaken;
            Assert.That(lifted, Is.GreaterThan(during));
            double outside = grid.OilOutside;
            // Straight back in: whatever still clings belongs to the bath again.
            Run(grid, Exposure.Oil(180.0, 500.0), 1);
            Assert.That(grid.OilOutside, Is.Zero);
            Assert.That(grid.OilMass, Is.EqualTo(grid.OilTaken).Within(1e-12));
            TestContext.WriteLine($"{during * 1000:F3} g while frying, {lifted * 1000:F3} g once lifted, {outside * 1000:F3} g of it still outside");
        }

        [Test]
        public void WaterAndSteamPutNoOilInTheFood()
        {
            FoodPiece food = Shapes.Block(1, PotatoKind.AllRound, 0.030, 0.010, 0.010);
            var grid = new CookingGrid(food, PieceSurface.Build(food));
            Run(grid, new Exposure(100.0, 1000.0), 300);
            Assert.That(grid.OilMass, Is.Zero);
            Assert.That(grid.Summary().Volume, Is.EqualTo(food.Volume).Within(1).Percent);
        }

        [Test]
        public void FriedFoodKeepsItsOilAndSizeWhenSavedAndCut()
        {
            CookingGrid grid = Fry(out FoodPiece food);
            Run(grid, new Exposure(21.0, 10.0), 20);
            FoodPiece fried = grid.Snapshot();
            Assert.That(fried.OilMass, Is.EqualTo(grid.OilMass).Within(0.001).Percent);
            Assert.That(fried.Mass, Is.EqualTo(grid.Summary().Mass).Within(0.001).Percent);

            using var file = new MemoryStream();
            using (var writer = new BinaryWriter(file, System.Text.Encoding.UTF8, true)) PieceFile.Write(writer, fried);
            file.Position = 0;
            FoodPiece back = PieceFile.Read(new BinaryReader(file));
            Assert.That(back.OilMass, Is.EqualTo(fried.OilMass).Within(1e-12));
            var again = new CookingGrid(back, PieceSurface.Build(back));
            Assert.That(again.Summary().Volume, Is.EqualTo(grid.Summary().Volume).Within(0.01).Percent);
            Assert.That(again.OilMass, Is.EqualTo(grid.OilMass).Within(0.01).Percent);
        }
    }
}
