using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cookin.Simulation;
using NUnit.Framework;

namespace Cookin.Tests
{
    /// <summary>
    /// Microwaves, the grill, pressure and the warm bath: first whether nothing gets lost, then against published experiments.
    /// The limits describe how well it does today and the misses are listed in Science/Validation.md.
    /// </summary>
    public class InsideHeatTests
    {
        static readonly Dictionary<string, Task<(double value, string report)>> runs = new Dictionary<string, Task<(double, string)>>();

        [OneTimeSetUp]
        public void StartAll()
        {
            runs.Clear();
            foreach (int layers in new[] { 1, 3 }) Start($"stack {layers}", () => Stack(layers));
            Start("radiant oven", RadiantOven);
            Start("steamed", () => Steamed(false));
            Start("under pressure", () => Steamed(true));
            foreach (double pace in Slower.Keys) Start($"warming {pace}", () => WarmedFirst(t => Math.Min(25.0 + pace * t / 60.0, 99.5), 74.5 / pace * 60.0));
            Start("held at 70", () => WarmedFirst(_ => 70.0, 600.0));
            Start("not warmed", () => WarmedFirst(_ => 20.0, 60.0));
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

        static CookingGrid Grid(FoodPiece food) => new CookingGrid(food, PieceSurface.Build(food));
        static Exposure[] All(CookingGrid grid, Exposure exposure) => Enumerable.Repeat(exposure, grid.Patches.Count).ToArray();
        static Exposure Air(double celsius) => Exposure.Air(celsius, 8.0, 0.95 * Water.SteamPressure(celsius), celsius);

        static FoodPiece SmallPotato(double grams)
        {
            double size = 0.6;
            for (int i = 0; i < 5; i++) size *= Math.Pow(0.001 * grams / FoodPiece.CreatePotato(1, new PotatoShape(0, size), Potato(0.80, 1080)).Mass, 1.0 / 3.0);
            return FoodPiece.CreatePotato(1, new PotatoShape(0, size), Potato(0.80, 1080));
        }

        [Test]
        public void SteamFormulaMatchesTheSteamTables()
        {
            // C and Pa, standard steam-table values.
            foreach ((double celsius, double pressure) in new[] { (20.0, 2339.0), (50.0, 12352.0), (80.0, 47414.0), (100.0, 101418.0), (110.0, 143376.0), (120.0, 198670.0) })
            {
                Assert.That(Water.SteamPressure(celsius), Is.EqualTo(pressure).Within(0.5).Percent);
                Assert.That(Water.DewPoint(Water.SteamPressure(celsius)), Is.EqualTo(celsius).Within(1e-6));
            }
            Assert.That(Water.BoilingAt(198670.0), Is.EqualTo(120.2).Within(0.6));
        }

        [Test]
        public void FoodTakesInExactlyTheHeatTheWavesBring()
        {
            CookingGrid grid = Grid(SmallPotato(100));
            var oven = new Microwave(default, 1.0, 1.0, 1.0);
            oven.Set(true, 800.0);
            var item = new[] { new Microwave.Item(grid, new Placement(default, 0, 0, 0, 1)) };
            // Nothing can get in or out through the surface.
            Exposure[] shut = All(grid, new Exposure(20.0, 0.0));
            double brought = 0.0, held = grid.Piece.Mass, before = grid.Summary().Mean;
            for (int t = 0; t < 20; t++)
            {
                oven.Heat(item, 1.0, t == 0);
                brought += oven.Power;
                grid.Advance(1.0, shut);
            }
            Assert.That(grid.HeatIn, Is.EqualTo(brought).Within(1e-6).Percent);
            Assert.That(grid.MicrowavePower, Is.EqualTo(oven.Power).Within(1e-6).Percent);
            double specific = brought / held / (grid.Summary().Mean - before);
            TestContext.WriteLine($"{F(oven.Power, "F0")} W for 20 s warmed {F(1000 * held)} g by {F(grid.Summary().Mean - before)} C, so {F(specific, "F0")} J/kgK");
            Assert.That(specific, Is.InRange(3300.0, 3800.0));
        }

        [Test]
        public void ALittleFoodCannotTakeAllThePower()
        {
            // 1 - exp(-14.7 x litres), the mean of four ovens in Housova & Hoke 2002.
            foreach (double grams in new[] { 20.0, 100.0 })
            {
                CookingGrid grid = Grid(SmallPotato(grams));
                var oven = new Microwave(default, 1.0, 1.0, 1.0);
                oven.Set(true, 800.0);
                oven.Heat(new[] { new Microwave.Item(grid, new Placement(default, 0, 0, 0, 1)) }, 1.0, true);
                Assert.That(oven.Power, Is.EqualTo(800.0 * (1.0 - Math.Exp(-14.7 * grams / 1080.0))).Within(1.0).Percent);
            }
        }

        [Test]
        public void WavesHeatABallAsTheExactAnswerSays()
        {
            // Mie's exact solution for a ball of potato, 19 mm in radius, waves from all sides: heating against the average, from the middle outwards.
            double[] exact = { 8.2, 6.7, 4.2, 2.2, 1.4, 1.3, 1.1, 0.8, 0.7, 0.8 };
            const double radius = 0.019;
            FoodPiece ball = FoodPiece.CreatePotato(1, new PotatoShape(0, 1.0), Potato(0.80, 1080));
            Double3 middle = ball.CentreOfMass;
            int id = 2;
            for (int i = 0; i < 200; i++)
            {
                Double3 out_ = Direction(i, 200);
                ball = Cutter.Apply(ball, PlaneSurface.Through(middle + out_ * radius, out_), ref id, true, 0).Kept[0];
            }
            CookingGrid grid = Grid(ball);
            var oven = new Microwave(default, 1.0, 1.0, 1.0);
            oven.Set(true, 200.0);
            var item = new[] { new Microwave.Item(grid, new Placement(default, 0, 0, 0, 1)) };
            double start = grid.Summary().Mean;
            oven.Heat(item, 1.0, true);
            grid.Advance(1.0, All(grid, new Exposure(20.0, 0.0)));
            double mean = grid.Summary().Mean - start, off = 0.0;
            var line = "";
            for (int shell = 0; shell < exact.Length; shell++)
            {
                double here = 0.0;
                for (int i = 0; i < 60; i++) here += (grid.ReadingAt(middle + Direction(i, 60) * (radius * (shell + 0.5) / exact.Length)).Temperature - start) / mean / 60.0;
                line += $"{F(here)} ({F(exact[shell])}) ";
                off = Math.Max(off, Math.Abs(here / exact[shell] - 1.0));
            }
            TestContext.WriteLine($"{line}largest difference {F(100 * off, "F0")}%");
            Assert.That(off, Is.LessThan(0.30));

            Double3 Direction(int i, int of)
            {
                double y = 1.0 - 2.0 * (i + 0.5) / of, ring = Math.Sqrt(1.0 - y * y), turn = i * 2.399963229728653;
                return new Double3(ring * Math.Cos(turn), y, ring * Math.Sin(turn));
            }
        }

        /// <summary>
        /// Deivasigamani, University of Guelph: 445 g of baby potatoes, 774 W measured, thermometers in the middle of potatoes.
        /// How they lay in the dish is assumed. Gives the seconds until the last potato reaches 99 C.
        /// </summary>
        static (double, string) Stack(int layers)
        {
            FoodPiece food = SmallPotato(29.7);
            PieceSurface surface = PieceSurface.Build(food);
            var hull = new PieceHull(food, surface);
            double wide = 2.0 * Math.Pow(food.Volume * 3.0 / (4.0 * Math.PI), 1.0 / 3.0) * 1.02;
            var items = new List<Microwave.Item>();
            for (int layer = 0; layer < layers; layer++)
                for (int i = 0; i < 15 / layers; i++)
                {
                    double shift = layers == 1 ? 0.0 : layer % 2;
                    var at = new Double3((i / 3 + 0.5 * shift) * wide, 0.735 * layer * wide, (i % 3 + 0.4 * shift) * wide);
                    items.Add(new Microwave.Item(new CookingGrid(food, surface, hull), new Placement(at, 0, 0, 0, 1)));
                }
            var oven = new Microwave(default, 1.0, 1.0, 1.0);
            oven.Set(true, 774.0);
            var hot = new double[items.Count];
            for (int t = 0; t < 400 && hot.Any(h => h == 0.0); t += 2)
            {
                oven.Heat(items.ToArray(), 2.0, t == 0);
                // The air in the dish was measured too: 100 C after about 3 minutes.
                double air = Math.Min(20.0 + t * 80.0 / 180.0, 99.9);
                for (int i = 0; i < hot.Length; i++)
                {
                    CookingGrid grid = items[i].Grid;
                    grid.Advance(2.0, All(grid, Air(air)));
                    if (hot[i] == 0.0 && grid.ReadingAt(food.CentreOfMass).Temperature >= 99.0) hot[i] = t + 2.0;
                }
            }
            Array.Sort(hot);
            string measured = layers == 1 ? "80 s outside, 89 s in the middle" : "120 s outside, 308 s in the shaded middle";
            return (hot[hot.Length - 1], $"{layers} layers: potatoes reach 99 C after {hot[0]} to {hot[hot.Length - 1]} s, half of them by {hot[hot.Length / 2]} s (measured {measured})");
        }

        [Test]
        public void MicrowavedPotatoesHeatAsMeasured() => Assert.That(Of("stack 1"), Is.InRange(68.0, 95.0));

        [Test]
        public void PotatoesInTheShadeOfOthersTakeMuchLonger() => Assert.That(Of("stack 3"), Is.InRange(150.0, 320.0));

        /// <summary>
        /// Kirmaci 2015, University of Georgia: frozen strips in an oven that heats by radiation. Twelve runs, four wall temperatures.
        /// Frozen food is not simulated. The strips start with the same heat missing instead, which is as if they were at -75 C.
        /// </summary>
        static (double, string) RadiantOven()
        {
            double[] walls = { 293.7, 318.4, 344.0, 368.6 }, minutes = { 13, 14.5, 16, 9, 10.5, 12, 7.5, 9, 10.5, 6.5, 8, 9.5 }, under = { 9.1, 10.2, 10.8, 6.8, 7.8, 8.9, 5.4, 6.1, 7.5, 4.6, 5.8, 6.8 };
            double[] measured = { 57.50, 55.23, 49.92, 61.35, 61.48, 50.98, 62.46, 58.49, 49.34, 61.21, 60.25, 50.80 };
            var water = new double[12];
            Parallel.For(0, 12, i =>
            {
                FoodPiece food = Shapes.Block(1, Potato(0.7258, 1060), 0.050, 0.010, 0.010);
                CookingGrid cold = Grid(food);
                Exposure[] colder = All(cold, new Exposure(-75.0, 20000.0));
                for (int t = 0; t < 20; t++) cold.Advance(60.0, colder);
                food = cold.Snapshot();
                CookingGrid grid = Grid(food);
                double all = 60.0 * minutes[i], lit = 60.0 * under[i], wall = walls[i / 3], top = 245.0 * wall / 368.6, from = 0.25 * (all - lit);
                for (double t = 0.0; t < all; t++)
                {
                    double x = 113.0 * t / all, air = x < 45 ? 40 + (top - 40) * x / 45 : x < 78 ? top : x < 89 ? top + (140 - top) * (x - 78) / 11 : 140 - 88 * (x - 89) / 24;
                    grid.Advance(1.0, All(grid, Exposure.Air(air, 11.0, Kitchen.RoomVapour, t > from && t < from + lit ? wall : air)));
                }
                water[i] = 100.0 * grid.WaterMass / (grid.WaterMass + food.DryMass);
            });
            double off = Math.Sqrt(water.Zip(measured, (a, b) => (a - b) * (a - b)).Average());
            return (off, $"Water at the end, in %: {string.Join(" ", water.Zip(measured, (a, b) => $"{F(a)} ({F(b)})"))}; typically {F(off)} points off, measured to about 1.2");
        }

        [Test]
        public void StronglyRadiatedHeatDriesFriesAsMeasured() => Assert.That(Of("radiant oven"), Is.LessThan(3.0));

        [Test]
        public void TheGrillBrownsTheTopAndNotTheUnderside()
        {
            FoodPiece food = Shapes.Block(1, PotatoKind.AllRound, 0.04, 0.02, 0.04);
            CookingGrid grid = Grid(food);
            HotBox oven = HotBox.Oven(default, 0.21, 0.17, 0.16);
            oven.Set(true, 250.0);
            oven.SetFan(false);
            oven.SetGrill(true);
            for (int t = 0; t < 300; t++) oven.Advance(1.0, 0.0, 0.0);
            Assert.That(oven.SeenFrom(1.0), Is.GreaterThan(oven.SeenFrom(0.0)));
            Assert.That(oven.SeenFrom(-1.0), Is.EqualTo(oven.Temperature).Within(1e-6));
            for (int t = 0; t < 780; t++)
            {
                double heat = grid.HeatIn, steam = grid.SteamMass;
                grid.Advance(1.0, grid.Patches.Select(p => p.Normal.Y < -0.5 ? new Exposure(oven.Temperature, 20.0)
                    : Exposure.Air(oven.Temperature, oven.AirTransfer(grid.Width), oven.Vapour, oven.SeenFrom(p.Normal.Y))).ToArray());
                oven.Advance(1.0, grid.HeatIn - heat, grid.SteamMass - steam);
            }
            Double3 middle = food.Bounds.Centre, up = new Double3(0.0, 0.0095, 0.0);
            CellReading top = grid.ReadingAt(middle + up), low = grid.ReadingAt(middle - up);
            TestContext.WriteLine($"After 13 minutes: top {F(top.Temperature)} C, darkened {F(top.Browning, "F2")}; underside {F(low.Temperature)} C, darkened {F(low.Browning, "F2")}; grill {F(0.001 * oven.GrillHeat)} kW/m2");
            Assert.That(top.Browning, Is.GreaterThan(0.2));
            Assert.That(low.Browning, Is.LessThan(0.05));
            Assert.That(double.IsNaN(grid.Summary().Mean), Is.False);
        }

        [Test]
        public void FoodDriedToNothingStaysAValidNumber()
        {
            CookingGrid grid = Grid(Shapes.Block(1, PotatoKind.AllRound, 0.012, 0.004, 0.012));
            Exposure[] fierce = All(grid, Exposure.Air(180.0, 8.0, 3000.0, 430.0));
            for (int t = 0; t < 600; t++) grid.Advance(1.0, fierce);
            PieceReading end = grid.Summary();
            Assert.That(end.Hottest, Is.InRange(200.0, 431.0));
            Assert.That(grid.WaterMass, Is.GreaterThanOrEqualTo(0.0));
        }

        [Test]
        public void ALockedLidRaisesThePressureAndTheBoilingPoint()
        {
            var steamer = new Steamer(default, 0.10, 0.0010);
            steamer.Set(true, 100.0);
            steamer.Lock(true);
            Assert.That(steamer.CanOpen, Is.False);
            for (int t = 0; t < 600; t++) steamer.Advance(1.0, 0.0);
            TestContext.WriteLine($"Locked: {F(steamer.Temperature)} C, {F(0.001 * steamer.Pressure)} kPa, {F(100 * steamer.Steam)}% steam");
            Assert.That(steamer.Temperature, Is.EqualTo(120.3).Within(0.5));
            Assert.That(steamer.Pressure, Is.EqualTo(Water.NormalPressure + 100000.0).Within(1.0).Percent);
            steamer.Set(false, 100.0);
            steamer.Lock(false);
            double water = steamer.Water.LiquidMass;
            int wait = 0;
            for (; !steamer.CanOpen && wait < 600; wait++) steamer.Advance(1.0, 0.0);
            for (int t = 0; t < 60; t++) steamer.Advance(1.0, 0.0);
            // Water at 120 C has 84 kJ/kg too much heat for 100 C, and boils off until that is gone.
            TestContext.WriteLine($"Opened after {wait} s at {F(steamer.Temperature)} C, {F(1000 * (water - steamer.Water.LiquidMass))} g of water flashed to steam");
            Assert.That(wait, Is.InRange(20, 200));
            Assert.That(steamer.Temperature, Is.LessThan(100.5));
            Assert.That(water - steamer.Water.LiquidMass, Is.InRange(0.020, 0.060));
        }

        [Test]
        public void HotFoodBoilsByItselfWhenThePressureDrops()
        {
            CookingGrid grid = Grid(Shapes.Block(1, PotatoKind.AllRound, 0.02, 0.02, 0.02));
            double high = Water.NormalPressure + 100000.0;
            Exposure[] steam = All(grid, Exposure.Air(120.0, 200.0, 0.98 * high, 120.0));
            for (int t = 0; t < 900; t++) grid.Advance(1.0, steam, high);
            Assert.That(grid.Summary().Coldest, Is.GreaterThan(117.0));
            double before = grid.WaterMass, heat = grid.Summary().Mean - 100.0;
            Exposure[] shut = All(grid, new Exposure(100.0, 0.0));
            grid.Advance(5.0, shut);
            double lost = (before - grid.WaterMass) / grid.Piece.Mass;
            TestContext.WriteLine($"{F(heat)} C above boiling turned {F(100 * lost, "F2")}% of the weight into steam and left {F(grid.Summary().Hottest)} C");
            Assert.That(lost, Is.EqualTo(3600.0 * heat / 2257000.0).Within(8.0).Percent);
            Assert.That(grid.Summary().Hottest, Is.LessThan(102.0));
        }

        /// <summary>
        /// A 40 g potato. Under pressure: whole tenths of minutes taken, plus the firmness of the middle. Steamed: minutes until its middle is as soft as pressure cooking for 3 minutes, then 5 of standing, leaves it.
        /// </summary>
        static (double, string) Steamed(bool locked)
        {
            CookingGrid grid = Grid(SmallPotato(40));
            var steamer = new Steamer(default, 0.10, 0.0008);
            steamer.Set(true, 100.0);
            if (locked) steamer.Lock(true);
            double full = 0.0, target = locked ? 0.0 : runs["under pressure"].GetAwaiter().GetResult().value % 1.0, given = 0.0;
            for (int t = 1; t < 3000; t++)
            {
                double hot = Math.Min(steamer.Temperature, steamer.Water.Boiling);
                grid.Advance(1.0, All(grid, Exposure.Air(hot, 8.0, steamer.Vapour, hot)), steamer.Pressure);
                steamer.Advance(1.0, given - grid.SteamMass);
                given = grid.SteamMass;
                double middle = grid.ReadingAt(grid.Piece.CentreOfMass).Firmness;
                if (!locked && middle <= target) return (t / 60.0, $"Steamed: the middle is as soft after {F(t / 60.0)} min, with {F(100 * grid.Summary().Firmness, "F0")}% of the firmness left overall");
                if (!locked) continue;
                if (full == 0.0 && steamer.Temperature > steamer.Water.Boiling - 0.5) full = t;
                if (full > 0.0 && t == full + 180.0) steamer.Set(false, 100.0);
                if (full > 0.0 && t == full + 480.0) steamer.Lock(false);
                if (full > 0.0 && t > full + 480.0 && steamer.CanOpen) return (Math.Floor(t / 6.0) + middle, $"Under pressure: done after {F(t / 60.0)} min, middle {F(100 * middle, "F0")}% firm, {F(100 * grid.Summary().Firmness, "F0")}% overall");
            }
            return (99.0, "Never");
        }

        [Test]
        public void PressureCookingIsFasterThanSteaming()
        {
            // Shibukawa & Suzuki 1985 say about half the time and a softer outside. The simulation saves less.
            double minutes = Math.Floor(Of("under pressure")) / 10.0;
            Assert.That(minutes / Of("steamed"), Is.InRange(0.45, 0.85));
        }

        /// <summary>How much slower potato softens in boiling water after being warmed at so many degrees a minute. doi 10.3136/fstr.FSTR-D-22-00181, Table 1.</summary>
        static readonly Dictionary<double, double> Slower = new Dictionary<double, double> { [1] = 0.110 / 0.351, [2] = 0.141 / 0.351, [5] = 0.197 / 0.351, [10] = 0.283 / 0.351 };

        static (double, string) WarmedFirst(Func<double, double> before, double seconds)
        {
            FoodPiece food = Shapes.Block(1, Potato(0.80, 1080), 0.010, 0.010, 0.010);
            CookingGrid grid = Grid(food);
            var firm = new double[2];
            for (double t = 0.0; t < seconds + 240.0; t += 2.0)
            {
                grid.Advance(2.0, All(grid, new Exposure(t < seconds ? before(t) : 99.5, 2500.0)));
                if (Math.Abs(t + 2.0 - seconds - 120.0) < 1.5) firm[0] = grid.ReadingAt(food.CentreOfMass).Firmness;
            }
            firm[1] = grid.ReadingAt(food.CentreOfMass).Firmness;
            // Firmness that never goes away does not count.
            const double always = 0.05;
            return (Math.Log((firm[0] - always) / (firm[1] - always)) / 2.0, $"Middle softens at {F(Math.Log((firm[0] - always) / (firm[1] - always)) / 2.0, "F3")} per minute");
        }

        [Test]
        public void PotatoWarmedSlowlyStaysFirmerWhenItBoils()
        {
            double plain = Of("not warmed");
            foreach (KeyValuePair<double, double> pace in Slower)
            {
                double share = Of($"warming {pace.Key}") / plain;
                TestContext.WriteLine($"{pace.Key} C a minute: {F(share, "F2")} of the usual speed, measured {F(pace.Value, "F2")}");
                Assert.That(share, Is.EqualTo(pace.Value).Within(0.15));
            }
            // Sato 2016, doi 10.3136/fstr.22.193.
            Assert.That(Of("held at 70") / plain, Is.EqualTo(0.50).Within(0.08));
        }

        [Test]
        public void SavedFoodRemembersThatItWasWarmedFirst()
        {
            CookingGrid grid = Grid(Shapes.Block(1, PotatoKind.AllRound, 0.010, 0.010, 0.010));
            Exposure[] warm = All(grid, new Exposure(65.0, 500.0));
            for (int t = 0; t < 900; t++) grid.Advance(1.0, warm);
            FoodPiece food = grid.Snapshot();
            var file = new MemoryStream();
            using (var writer = new BinaryWriter(file, System.Text.Encoding.UTF8, true)) PieceFile.Write(writer, food);
            file.Position = 0;
            CookingGrid again = Grid(PieceFile.Read(new BinaryReader(file)));
            Exposure[] boiling = All(grid, new Exposure(99.5, 2500.0));
            for (int t = 0; t < 300; t++)
            {
                grid.Advance(1.0, boiling);
                again.Advance(1.0, boiling);
            }
            CookingGrid never = Grid(Shapes.Block(1, PotatoKind.AllRound, 0.010, 0.010, 0.010));
            for (int t = 0; t < 300; t++) never.Advance(1.0, boiling);
            Assert.That(again.Summary().Firmness, Is.EqualTo(grid.Summary().Firmness).Within(1e-4));
            Assert.That(again.Summary().Firmness, Is.GreaterThan(1.3 * never.Summary().Firmness));
        }

        [Test]
        public void EachNewPlaceIsKnownToTheKitchen()
        {
            var kitchen = new Kitchen(new Double3(0, 0, 0), 0.10, 0.11, 0.0022, new Double3(0.3, 0, 0), 0.13, 0.04, 0.00005,
                new Double3(1, 0, 0), new Double3(2, 0, 0), new Double3(3, 0, 0), new Double3(4, 0, 0), new Double3(5, 0, 0));
            Assert.That(kitchen.SpotOf(new Double3(4, 0.01, 0)), Is.EqualTo(Spot.Microwave));
            Assert.That(kitchen.SpotOf(new Double3(5, 0.01, 0)), Is.EqualTo(Spot.Bath));
            CookingGrid grid = Grid(Shapes.Block(1, PotatoKind.AllRound, 0.02, 0.02, 0.02));
            var touching = new Exposure[grid.Patches.Count];
            kitchen.Bath.Restore(Contents.Water, 4.0, 65.0, 65.0, true);
            kitchen.Expose(grid.Patches, new Placement(new Double3(5, 0.02, 0), 0, 0, 0, 1), 0.0, 0.0, 0.02, 0.5, touching);
            // In a bag: warmed by the water, but no water or oil gets in or out.
            Assert.That(touching.All(spot => spot.Temperature == 65.0 && spot.Vapour < 0.0 && !spot.IsOil), Is.True);
            kitchen.Bath.Set(true, 200.0);
            Assert.That(kitchen.Bath.Target, Is.EqualTo(95.0));
        }
    }
}
