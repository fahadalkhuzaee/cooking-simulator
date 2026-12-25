using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Cookin.Simulation;
using NUnit.Framework;

namespace Cookin.Tests
{
    /// <summary>
    /// Hot air, radiated heat and steam: first whether nothing gets lost, then against published experiments. As in ValidationTests,
    /// the limits describe how well it does today and the misses are listed in Science/Validation.md.
    /// </summary>
    public class OvenTests
    {
        static readonly Double3 Middle = new Double3(0.0, 0.003, 0.0);
        static readonly Dictionary<string, Task<(double value, string report)>> runs = new Dictionary<string, Task<(double, string)>>();

        [OneTimeSetUp]
        public void StartAll()
        {
            runs.Clear();
            foreach (double steam in Weights.Keys) Start($"disc {steam}", () => Disc(steam));
            foreach (double air in FryerWater.Keys) Start($"air fryer {air}", () => AirFryer(air));
            foreach (double air in HungFries.Keys) Start($"hung {air}", () => Hung(air));
            Start("whole", WholePotato);
        }

        static void Start(string name, Func<(double, string)> run) => runs[name] = Task.Run(run);

        static double Of(string name)
        {
            (double value, string report) = runs[name].GetAwaiter().GetResult();
            TestContext.WriteLine(report);
            return value;
        }

        static string F(double value, string format = "F1") => value.ToString(format, CultureInfo.InvariantCulture);

        static PotatoKind Potato(double water, double density) => new PotatoKind("Published", "",
            new PhysicalValue(water, "share of mass", "The experiment", "", DataStatus.Literature),
            new PhysicalValue(density, "kg/m3", "Assumed", "", DataStatus.Estimated));

        static CookingGrid Cook(FoodPiece food, double seconds, Exposure all, Action<double, CookingGrid> look, double pause = 1.0)
        {
            var grid = new CookingGrid(food, PieceSurface.Build(food));
            Exposure[] touching = Enumerable.Repeat(all, grid.Patches.Count).ToArray();
            for (double t = pause; t < seconds + 1e-9; t += pause)
            {
                grid.Advance(pause, touching);
                look(t, grid);
            }
            return grid;
        }

        /// <summary>The same raw food, all through at another temperature.</summary>
        static FoodPiece At(double celsius, FoodPiece food) => Cook(food, 3000.0, new Exposure(celsius, 20000.0), (_, __) => { }, 100.0).Snapshot();

        /// <summary>A round slab like the one in the experiment, cut with 24 straight strokes.</summary>
        static FoodPiece RoundSlab(PotatoKind kind, double radius, double thickness)
        {
            FoodPiece food = FoodPiece.CreatePotato(1, new PotatoShape(), kind);
            int next = 2;
            Double3 up = new Double3(0, 1, 0);
            Trim(up, 0.5 * thickness);
            Trim(up * -1.0, 0.5 * thickness);
            for (int i = 0; i < 24; i++) Trim(new Double3(Math.Cos(Math.PI * i / 12.0), 0.0, Math.Sin(Math.PI * i / 12.0)), radius);
            return food;

            void Trim(Double3 outward, double away) => food = Cutter.Apply(food, PlaneSurface.Through(Middle + outward * away, outward), ref next, true, 0.0).Kept[0];
        }

        /// <summary>Steam that settles brings heat and water. Both must add up, and what runs off counts too.</summary>
        [TestCase(100.0, 0.95)]
        [TestCase(150.0, 0.85)]
        [TestCase(200.0, 0.10)]
        public void NothingIsLostInSteam(double air, double steam)
        {
            FoodPiece cube = Shapes.Block(1, PotatoKind.AllRound, 0.020, 0.020, 0.020);
            var grid = new CookingGrid(cube, PieceSurface.Build(cube));
            double heat = grid.HeatHeld, water = grid.WaterMass, most = 0.0;
            Exposure[] around = Enumerable.Repeat(Exposure.Air(air, 30.0, steam * Water.NormalPressure, air), grid.Patches.Count).ToArray();
            for (int i = 0; i < 600; i++)
            {
                grid.Advance(1.0, around);
                most = Math.Max(most, grid.WaterMass / water);
            }
            TestContext.WriteLine($"water at most {most:P1}, at the end {grid.WaterMass / water:P1}, ran off {grid.Dripped * 1e6:F0} mg, heat in {grid.HeatIn:F1} J, middle {grid.MeanTemperature:F1} C");
            Assert.That(grid.WaterMass + grid.SteamMass, Is.EqualTo(water).Within(1e-8).Percent);
            Assert.That(grid.HeatHeld + grid.SteamHeat - heat, Is.EqualTo(grid.HeatIn).Within(1e-6).Percent);
            if (steam > 0.5) Assert.That(most, Is.GreaterThan(1.0));
        }

        /// <summary>However long food stays in steam below its boiling point, it never gets hotter than the steam.</summary>
        [Test]
        public void SteamNeverHeatsAboveItself()
        {
            FoodPiece cube = Shapes.Block(1, PotatoKind.AllRound, 0.010, 0.010, 0.010);
            CookingGrid grid = Cook(cube, 900.0, Exposure.Air(99.0, 8.0, 0.95 * Water.NormalPressure, 99.0), (_, __) => { });
            grid.Extremes(out double coldest, out double hottest);
            Assert.That(hottest, Is.LessThanOrEqualTo(99.01));
            Assert.That(coldest, Is.GreaterThan(97.0));
        }

        /// <summary>Skin keeps a raw potato from drying out on the shelf, and flesh does not.</summary>
        [Test]
        public void SkinHoldsTheWaterIn()
        {
            FoodPiece whole = FoodPiece.CreatePotato(1);
            Exposure room = Exposure.Air(20.0, 8.0, Kitchen.RoomVapour, 20.0);
            double unpeeled = Cook(whole, 3600.0, room, (_, __) => { }, 10.0).SteamMass / whole.Mass;
            FoodPiece block = Shapes.Block(1, PotatoKind.AllRound, 0.060, 0.040, 0.040);
            double bare = Cook(block, 3600.0, room, (_, __) => { }, 10.0).SteamMass / block.Mass;
            TestContext.WriteLine($"an hour in the room: {unpeeled:P3} lost with skin, {bare:P2} without");
            Assert.That(unpeeled, Is.LessThan(0.0002));
            Assert.That(bare, Is.GreaterThan(20.0 * unpeeled));
        }

        [Test]
        public void OvenAndAirFryerHeatUpAndHold()
        {
            foreach (HotBox box in new[] { HotBox.Oven(default, 0.21, 0.17, 0.16), HotBox.AirFryer(default, 0.11, 0.11, 0.10) })
            {
                box.Set(true, 200.0);
                double ready = 0.0, hottest = 0.0, supplied = 0.0, lost = 0.0, room = box.Temperature;
                for (int s = 1; s <= 3600; s++)
                {
                    double before = box.Temperature;
                    box.Advance(1.0, s > 1800 ? 300.0 : 0.0, 0.0);
                    supplied += box.Power;
                    lost += (box.HasTray ? KitchenData.OvenLoss : KitchenData.FryerLoss).Value * (before - room) + (s > 1800 ? 300.0 : 0.0);
                    if (ready == 0.0 && box.Temperature > 198.0) ready = s;
                    hottest = Math.Max(hottest, box.Temperature);
                }
                TestContext.WriteLine($"{box.Name}: 200 C after {ready / 60.0:F1} min, holds it with {box.Power:F0} W");
                Assert.That(hottest, Is.LessThan(201.0));
                Assert.That(box.Temperature, Is.EqualTo(200.0).Within(1.0));
                Assert.That((box.HasTray ? KitchenData.OvenHeat : KitchenData.FryerHeat).Value * (box.Temperature - room) + lost, Is.EqualTo(supplied).Within(0.01).Percent);
                Assert.That(ready, box.HasTray ? Is.InRange(420.0, 900.0) : Is.InRange(120.0, 300.0));
            }
        }

        [Test]
        public void SteamerFillsWithSteamAndColdFoodTakesIt()
        {
            var steamer = new Steamer(default, 0.10, 0.0015);
            steamer.Set(true, 100.0);
            Assert.That(steamer.Steam, Is.LessThan(0.05));
            for (int s = 0; s < 900; s++) steamer.Advance(1.0, 0.0);
            TestContext.WriteLine($"{steamer.Temperature:F1} C, {steamer.Steam:P0} steam");
            Assert.That(steamer.Steam, Is.EqualTo(KitchenData.SteamUnderLid.Value).Within(1e-6));
            for (int s = 0; s < 60; s++) steamer.Advance(1.0, 0.01);
            Assert.That(steamer.Steam, Is.InRange(0.0, 0.5));
            for (int s = 0; s < 60; s++) steamer.Advance(1.0, 0.0);
            Assert.That(steamer.Steam, Is.GreaterThan(0.9));
        }

        /// <summary>A steamer that has boiled dry no longer steams, however hot it is.</summary>
        [Test]
        public void SteamerThatBoiledDryHasNoSteam()
        {
            var steamer = new Steamer(default, 0.10, 0.0015);
            steamer.Restore(0.010, 100.0, 100.0, true, 0.95 * Water.NormalPressure);
            for (int s = 0; s < 300; s++) steamer.Advance(1.0, 0.0);
            TestContext.WriteLine($"{steamer.Water.LiquidMass * 1000.0:F1} g water, {steamer.Steam:P1} steam");
            Assert.That(steamer.Water.LiquidMass, Is.Zero);
            Assert.That(steamer.Steam, Is.LessThan(0.03));
        }

        /// <summary>Food on top takes the heat first. Food side by side shares it.</summary>
        [Test]
        public void HotAirReachesTheTopFirst()
        {
            double[] stacked = HotBox.HeatAbove(new[] { 0.03, 0.01 }, new[] { 100.0, 100.0 }), flat = HotBox.HeatAbove(new[] { 0.01, 0.01 }, new[] { 100.0, 100.0 });
            Assert.That(stacked, Is.EqualTo(new[] { 0.25, 0.75 }).Within(1e-9));
            Assert.That(flat, Is.EqualTo(new[] { 0.5, 0.5 }).Within(1e-9));
        }

        /// <summary>Weight change in percent after 5, 10 and 15 minutes at 100, 150 and 250 C, by share of steam. Read off Figure 5.</summary>
        static readonly Dictionary<double, double[][]> Weights = new Dictionary<double, double[][]>
        {
            [0.0] = new[] { new[] { -7, -12.5, -17 }, new[] { -10, -17.0, -21 }, new[] { -13, -23.5, -33 } },
            [0.58] = new[] { new[] { 0.3, 0, -4.5 }, new[] { -4, -11, -15.5 }, new[] { -12, -23.0, -33 } },
            [0.85] = new[] { new[] { 1.5, 1, -3 }, new[] { -2.5, -8.5, -15 }, new[] { -11.5, -22.5, -32.5 } }
        };

        static (double, string) Disc(double steam)
        {
            double[] air = { 100.0, 150.0, 250.0 };
            double squares = 0.0;
            string report = "";
            for (int i = 0; i < air.Length; i++)
            {
                var food = At(10.0, RoundSlab(Potato(0.79, 1075.0), 0.025, 0.020));
                double[] published = Weights[steam][i];
                string line = "";
                // The heat transfer was measured with a metal block of the same size. About 2 W/m2K less carries vapour, the rest is radiation.
                Cook(food, 900.0, Exposure.Measured(air[i], 62.0, Math.Max(steam * Water.NormalPressure, 1000.0), 60.0), (t, grid) =>
                {
                    if (t % 300.0 != 0.0) return;
                    double change = 100.0 * (grid.WaterMass - food.WaterMass) / food.Mass, real = published[(int)t / 300 - 1];
                    squares += (change - real) * (change - real);
                    line += $" {F(change)} ({F(real)})";
                });
                report += $"{air[i]} C air, {100.0 * steam:F0}% steam, 5, 10 and 15 min: weight{line} %\n";
            }
            double miss = Math.Sqrt(squares / 9.0);
            return (miss, report + $"typical miss {F(miss)} percent of the raw weight");
        }

        /// <summary>Yamada 2002, doi 10.11428/jhej1987.53.331: discs of 50 x 20 mm in an oven with and without steam. Nothing here was fitted to it.</summary>
        [TestCase(0.0)]
        [TestCase(0.58)]
        [TestCase(0.85)]
        public void DiscsInSteamAndHotAirChangeWeightAsMeasured(double steam) => Assert.That(Of($"disc {steam}"), Is.LessThan(2.5));

        /// <summary>Water in percent after 12, 15, 18, 21 and 24 minutes, and lightness.</summary>
        static readonly Dictionary<double, (double[] water, double[] light)> FryerWater = new Dictionary<double, (double[], double[])>
        {
            [180.0] = (new[] { 60.52, 54.02, 51.58, 43.82, 35.11 }, new[] { 76.45, 76.14, 74.95, 71.97, 69.38 }),
            [190.0] = (new[] { 59.22, 52.86, 46.21, 40.87, 32.98 }, new[] { 76.20, 75.68, 73.60, 71.15, 69.19 }),
            [200.0] = (new[] { 59.50, 49.92, 45.19, 33.79, 31.80 }, new[] { 77.39, 76.09, 73.87, 70.60, 64.70 })
        };

        static (double, string) AirFryer(double celsius)
        {
            const int layers = 5;
            // Fries start frozen. Ice is not simulated, so they start as cold as the heat needed to thaw them makes up for.
            var fry = At(-72.0, Shapes.Block(1, Potato(0.66, 1060.0), 0.060, 0.009, 0.009));
            HotBox box = HotBox.AirFryer(default, 0.11, 0.11, 0.10);
            box.Set(true, celsius);
            for (int s = 0; s < 600; s++) box.Advance(1.0, 0.0, 0.0);
            double perLayer = 0.300 / fry.Mass / layers;
            PieceSurface surface = PieceSurface.Build(fry);
            CookingGrid[] grids = Enumerable.Range(0, layers).Select(_ => new CookingGrid(fry, surface)).ToArray();
            double[] heights = Enumerable.Range(0, layers).Select(i => -0.009 * i).ToArray(), heats = new double[layers];
            var touching = new Exposure[grids[0].Patches.Count];
            double squares = 0.0;
            string report = "";
            for (int s = 1; s <= 1440; s++)
            {
                double[] above = HotBox.HeatAbove(heights, heats);
                double heat = 0.0, steam = 0.0;
                for (int i = 0; i < layers; i++)
                {
                    double heatBefore = grids[i].HeatIn, steamBefore = grids[i].SteamMass;
                    Exposure air = Exposure.Air(box.AirAt(above[i]), box.AirTransfer(grids[i].Width), box.Vapour, box.WallsAt(above[i]));
                    for (int p = 0; p < touching.Length; p++) touching[p] = air;
                    grids[i].Advance(1.0, touching);
                    heats[i] = grids[i].HeatIn - heatBefore;
                    heat += heats[i];
                    steam += grids[i].SteamMass - steamBefore;
                }
                box.Advance(1.0, heat * perLayer, steam * perLayer);
                if (s < 720 || s % 180 != 0) continue;
                int at = s / 180 - 4;
                double left = grids.Average(g => g.WaterMass), water = 100.0 * left / (left + fry.DryMass), light = 81.5 * grids.Average(g => Math.Exp(-g.Summary().Browning));
                double real = FryerWater[celsius].water[at];
                squares += (water - real) * (water - real);
                report += $"{s / 60} min water {F(water, "F0")}% ({F(real, "F0")}), lightness {F(light, "F0")} ({F(FryerWater[celsius].light[at], "F0")}); ";
            }
            double miss = Math.Sqrt(squares / 5.0);
            return (miss, $"{celsius} C: {report}typical miss {F(miss)} points of water");
        }

        /// <summary>Dong 2022, doi 10.3389/fnut.2022.889901: 300 g of frozen fries. The air flow was fitted to this, one number for all fifteen measurements.</summary>
        [TestCase(180.0)]
        [TestCase(190.0)]
        [TestCase(200.0)]
        public void FriesInAnAirFryerDryAsMeasured(double celsius) => Assert.That(Of($"air fryer {celsius}"), Is.LessThan(7.0));

        /// <summary>Share of the water left after 1000, 2000, 3000 and 4000 s, and the middle in C.</summary>
        static readonly Dictionary<double, (double[] left, double[] middle)> HungFries = new Dictionary<double, (double[], double[])>
        {
            [120.0] = (new[] { 0.54, 0.31, 0.19, 0.11 }, new[] { 77.0, 92.0, 100.0, 100.0 }),
            [100.0] = (new[] { 0.58, 0.34, 0.21, 0.12 }, new[] { 62.0, 80.0, 85.0, 88.0 })
        };

        static (double, string) Hung(double celsius)
        {
            var fry = At(15.0, Shapes.Block(1, Potato(0.80, 1080.0), 0.060, 0.010, 0.010));
            double transfer = KitchenData.MovingAirTransfer(3.0, 0.0095, 0.5 * (celsius + 80.0)), squares = 0.0;
            string report = "";
            Cook(fry, 4000.0, Exposure.Air(celsius, transfer, Kitchen.RoomVapour, celsius), (t, grid) =>
            {
                if (t % 1000.0 != 0.0) return;
                int at = (int)t / 1000 - 1;
                double left = grid.WaterMass / fry.WaterMass, real = HungFries[celsius].left[at];
                squares += (left - real) * (left - real);
                report += $"{t:F0} s {F(left, "F2")} left ({F(real, "F2")}), middle {F(grid.ReadingAt(fry.Bounds.Centre).Temperature, "F0")} C ({F(HungFries[celsius].middle[at], "F0")}); ";
            }, 2.0);
            double miss = Math.Sqrt(squares / 4.0);
            return (miss, $"{celsius} C, 3 m/s, {F(transfer, "F0")} W/m2K: {report}typical miss {F(miss, "F3")}");
        }

        /// <summary>Somashekar 2020, Lund University, record 9027397: peeled 10 mm fries hung in a convection oven. The simulated ones dry too fast, most of all at the start.</summary>
        [TestCase(100.0)]
        [TestCase(120.0)]
        public void KnownMissHungFriesDryTooFast(double celsius) => Assert.That(Of($"hung {celsius}"), Is.LessThan(0.14));

        static (double, string) WholePotato()
        {
            FoodPiece food = FoodPiece.CreatePotato(1);
            string report = $"{food.Mass * 1000.0:F0} g potato in its skin, 200 C fan oven:";
            CookingGrid grid = Cook(food, 3600.0, Exposure.Air(200.0, KitchenData.MovingAirTransfer(KitchenData.OvenAirSpeed.Value, 0.055, 150.0), 2000.0, 200.0), (t, g) =>
            {
                if (t % 900.0 == 0.0) report += $" {t / 60.0:F0} min middle {F(g.ReadingAt(food.Bounds.Centre).Temperature, "F0")} C, lost {F(100.0 * g.SteamMass / food.Mass)}%;";
            }, 5.0);
            return (grid.SteamMass / food.Mass, report);
        }

        /// <summary>Wilson 2002 is only known from a search result: 15 to 20% lost after an hour, oven temperature not given. So this is a loose check.</summary>
        [Test]
        public void WholePotatoLosesAboutAFifthInAnHour() => Assert.That(Of("whole"), Is.InRange(0.12, 0.27));
    }
}
