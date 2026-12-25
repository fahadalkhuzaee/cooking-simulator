using System;
using System.Linq;
using Cookin.Simulation;
using NUnit.Framework;

namespace Cookin.Tests
{
    public class KitchenTests
    {
        internal static Kitchen NewKitchen() => new Kitchen(new Double3(0, 0, 0), 0.10, 0.11, 0.0022, new Double3(0.3, 0, 0), 0.13, 0.04, 0.00005,
            new Double3(1, 0, 0), new Double3(2, 0, 0), new Double3(3, 0, 0), new Double3(4, 0, 0), new Double3(5, 0, 0));

        [Test]
        public void CubeFryAndFlowerWeighTheSame()
        {
            FoodPiece cube = Shapes.Block(1, PotatoKind.AllRound, 0.020, 0.020, 0.020);
            FoodPiece fry = Shapes.Block(2, PotatoKind.AllRound, 0.080, 0.010, 0.010);
            FoodPiece flower = Shapes.Flower(3, PotatoKind.AllRound, cube.Mass);
            double cubeArea = PieceSurface.Build(cube).Area, fryArea = PieceSurface.Build(fry).Area, flowerArea = PieceSurface.Build(flower).Area;
            TestContext.WriteLine($"cube {cube.Mass * 1000:F3} g, {cubeArea * 1e4:F1} cm2; fry {fry.Mass * 1000:F3} g, {fryArea * 1e4:F1} cm2; flower {flower.Mass * 1000:F3} g, {flowerArea * 1e4:F1} cm2");
            Assert.That(cube.Volume, Is.EqualTo(8e-6).Within(1e-6).Percent);
            Assert.That(fry.Volume, Is.EqualTo(8e-6).Within(1e-6).Percent);
            Assert.That(flower.Mass, Is.EqualTo(cube.Mass).Within(0.3).Percent);
            Assert.That(cubeArea, Is.EqualTo(24e-4).Within(0.5).Percent);
            Assert.That(flowerArea, Is.GreaterThan(cubeArea));
        }

        /// <summary>The energy put in must equal the energy in the water, the pot, the steam and the room.</summary>
        [Test]
        public void PotBalancesItsEnergyAndBoilsAway()
        {
            Vessel pot = NewKitchen().Pot;
            pot.Set(true, 100.0);
            double water = pot.LiquidMass, supplied = 0.0, lost = 0.0, boiledAt = 0.0;
            for (int s = 0; s < 1800; s++)
            {
                lost += KitchenData.PotLoss.Value * (pot.Temperature - 20.0);
                pot.Advance(1.0, 0.0);
                supplied += pot.Power;
                if (boiledAt == 0.0 && pot.IsBoiling) boiledAt = s;
            }
            double held = (KitchenData.PotHeat.Value + pot.LiquidMass * Water.SpecificHeat.Value) * (pot.Temperature - 20.0);
            double steam = water - pot.LiquidMass, carried = steam * (Water.LatentHeat.Value + Water.SpecificHeat.Value * 80.0);
            TestContext.WriteLine($"boils after {boiledAt / 60.0:F1} min; 30 min boils away {steam * 1000:F0} g of {water * 1000:F0} g; supplied {supplied / 1000:F0} kJ");
            Assert.That(held + carried + lost, Is.EqualTo(supplied).Within(0.01).Percent);
            Assert.That(pot.Temperature, Is.EqualTo(100.0).Within(0.01));
            Assert.That(boiledAt, Is.InRange(300.0, 900.0));
        }

        [Test]
        public void PanReachesItsTemperatureWithoutOvershooting()
        {
            Vessel pan = NewKitchen().Pan;
            pan.Set(true, 180.0);
            double hottest = 0.0;
            for (int s = 0; s < 900; s++)
            {
                pan.Advance(1.0, s > 400 ? 200.0 : 0.0);
                hottest = Math.Max(hottest, pan.Temperature);
            }
            Assert.That(hottest, Is.LessThan(181.0));
            Assert.That(pan.Temperature, Is.EqualTo(180.0).Within(1.5));
        }

        [Test]
        public void EachSideMeetsTheRightSurroundings()
        {
            Kitchen kitchen = NewKitchen();
            kitchen.Pan.Restore(Contents.Oil, kitchen.Pan.LiquidMass, 180.0, 180.0, true);
            kitchen.Pot.Restore(Contents.Water, kitchen.Pot.LiquidMass, 100.0, 100.0, true);
            FoodPiece cube = Shapes.Block(1, PotatoKind.AllRound, 0.020, 0.020, 0.020);
            var grid = new CookingGrid(cube, PieceSurface.Build(cube));
            var touching = new Exposure[grid.Patches.Count];

            // The cube's own middle is 3 mm up, so its underside sits on the pan's floor here.
            kitchen.Expose(grid.Patches, new Placement(new Double3(0.3, 0.0072, 0), 0, 0, 0, 1), 0.0, 0.0, grid.Width, 0.5, touching);
            for (int i = 0; i < touching.Length; i++)
            {
                double facing = grid.Patches[i].Normal.Y;
                if (facing < -0.9) Assert.That(touching[i].Temperature, Is.EqualTo(180.0));
                if (facing > 0.9) Assert.That(touching[i].Temperature, Is.LessThan(100.0));
            }

            kitchen.Expose(grid.Patches, new Placement(new Double3(0, 0.03, 0), 0, 0, 0, 1), 0.0, kitchen.Pot.Level(), grid.Width, 0.5, touching);
            Assert.That(touching.All(t => t.Temperature == 100.0 && t.Vapour < 0.0));

            kitchen.Expose(grid.Patches, new Placement(new Double3(-0.5, 0.03, 0), 0, 0, 0, 1), 0.0, 0.0, grid.Width, 0.5, touching);
            Assert.That(touching.All(t => t.Temperature == 20.0 && t.Vapour > 0.0));
        }

        /// <summary>Turning a placement must agree with ordinary rotation: a quarter turn about the vertical takes x to -z.</summary>
        [Test]
        public void PlacementTurnsTheRightWay()
        {
            double half = Math.Sqrt(0.5);
            Double3 turned = new Placement(default, 0, half, 0, half).Turn(new Double3(1, 0, 0));
            Assert.That((turned - new Double3(0, 0, -1)).Length, Is.LessThan(1e-12));
        }

        [Test]
        public void RecipeReadsInOrderAndForgetsWhatWasUndone()
        {
            var story = new Story();
            Assert.That(story.Recipe(), Is.Empty);
            story.Add(new Step { Kind = StepKind.Start, Start = 0, Text = "Take 1 all-round potato, 244 g." });
            PieceNote[] halves = { Note(1, 0.120), Note(2, 0.124) }, quarters = { Note(3, 0.060), Note(4, 0.060), Note(5, 0.062), Note(6, 0.062) };
            story.Add(new Step { Kind = StepKind.Cut, Start = 5, Pieces = halves });
            int second = story.Add(new Step { Kind = StepKind.Cut, Start = 9, Pieces = quarters });
            foreach (PieceNote piece in quarters)
                story.Add(new Step
                {
                    Kind = StepKind.Heat, Start = 60 + piece.Id, End = 960 + piece.Id, Spot = Spot.Pot, Contents = Contents.Water, MediumAtStart = 100, Medium = 99.6,
                    Pieces = new[] { piece }, After = new PieceReading(piece.Mass, piece.Mass, 98, 94, 100, default, 1, 0.1, 0.2, 0, 0, 1e-5)
                });
            string recipe = story.Recipe();
            TestContext.WriteLine(recipe);
            Assert.That(recipe, Does.StartWith("Boiled potato"));
            Assert.That(recipe, Does.Contain("2. Cut into 4 pieces, about 62 g each."));
            Assert.That(recipe, Does.Contain("3. Cook 4 pieces (244 g) in water at 100 °C for 15 min. The coldest point reaches 94 °C."));
            Assert.That(recipe, Does.Not.Contain("safe"));

            story.TakeBack(second, quarters.Select(p => p.Id).ToArray());
            Assert.That(story.Recipe(), Does.Contain("2. Cut into 2 pieces"));
            Assert.That(story.Recipe(), Does.Not.Contain("Cook"));
        }

        static PieceNote Note(int id, double mass) => new PieceNote { Id = id, Mass = mass, Length = 0.05, Width = 0.04, Thickness = 0.03 };
    }
}
