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
    /// Compares the simulation with experiments other people published. The limits describe how well it does today, so that a
    /// change that makes it worse is noticed. They are not a claim of accuracy; the misses are listed in Science/Validation.md.
    /// All experiments are simulated side by side when the first test starts, because one after another takes many minutes.
    /// </summary>
    public class ValidationTests
    {
        const double Firm90 = 0.068 + 0.932 * 0.10, Golden = 0.128;

        static readonly Dictionary<string, Task<Result>> runs = new Dictionary<string, Task<Result>>();

        sealed class Result
        {
            public string Report = "";
            /// <summary>What the test judges. Its meaning differs per experiment.</summary>
            public double Value;
            public double Other;
            public double[] Darkening;
        }

        [OneTimeSetUp]
        public void StartAll()
        {
            runs.Clear();
            foreach (double size in new[] { 10.0, 20.0, 30.0, 40.0 }) Start($"cube {size}", () => TenderCube(size));
            Start("cold start", ColdStart);
            Start("slices", Slices);
            foreach (double oil in new[] { 150.0, 170.0, 190.0 }) Start($"stick {oil}", () => Stick(oil));
            foreach (double oil in FactoryFries.Keys) Start($"factory {oil}", () => Factory(oil));
            foreach ((double oil, double minutes) in new[] { (185.0, 6.0), (177.5, 8.0), (160.0, 14.0) }) Start($"golden {oil}", () => TurningGolden(oil, minutes));
            foreach (double oil in SteadyFries.Keys) Start($"steady {oil}", () => Steady(oil));
            Start("raw fries", RawFries);
            foreach ((double size, double water) in new[] { (30.0, 80.0), (30.0, 90.0), (20.0, 80.0), (20.0, 90.0) }) Start($"warming {size} {water}", () => Warming(size, water));
            foreach (double oil in new[] { 160.0, 190.0 }) Start($"small cylinders {oil}", () => SmallCylinders(oil));
            foreach (double oil in new[] { 150.0, 170.0 }) Start($"surface {oil}", () => Surface(oil));
            Start("drying", Drying);
            Start("thick", ThickPieces);
            Start("small", SmallPieces);
            Start("crisps", Crisps);
            Start("long fries", LongFries);
            Start("factory oil", FactoryFriesOil);
        }

        static void Start(string name, Func<Result> run) => runs[name] = Task.Run(run);

        static Result Of(string name)
        {
            Result result = runs[name].GetAwaiter().GetResult();
            TestContext.WriteLine(result.Report);
            return result;
        }

        /// <summary>Cooks a piece with every side in the same surroundings, as in a stirred pot or fryer. Stops when told to.</summary>
        /// <param name="around">Gives the surroundings from the time and from the steam leaving, in kg/m2s.</param>
        /// <param name="look">Called after every pause. Returning true ends the run.</param>
        static CookingGrid Cook(FoodPiece food, double seconds, Func<double, double, Exposure> around, Func<double, CookingGrid, bool> look, double pause = 1.0)
        {
            PieceSurface surface = PieceSurface.Build(food);
            var grid = new CookingGrid(food, surface);
            var touching = new Exposure[grid.Patches.Count];
            double flux = 0.0;
            for (double t = 0.0; t < seconds - 1e-9; t += pause)
            {
                Exposure all = around(t, flux);
                for (int i = 0; i < touching.Length; i++) touching[i] = all;
                double steam = grid.SteamMass;
                grid.Advance(pause, touching);
                flux += ((grid.SteamMass - steam) / pause / grid.Area - flux) * (1.0 - Math.Exp(-pause / 2.0));
                if (look(t + pause, grid)) break;
            }
            return grid;
        }

        static Func<double, double, Exposure> Oil(double celsius) => (_, flux) =>
        {
            double calm = KitchenData.CalmOilTransfer.Value;
            return Exposure.Oil(celsius, calm + Math.Min(flux / KitchenData.FullBubbling.Value, 1.0) * (KitchenData.BubblingOilTransfer.Value - calm));
        };

        static Exposure InWater(double celsius) =>
            new Exposure(celsius, celsius >= 99.5 ? KitchenData.BoilingWaterTransfer.Value : KitchenData.HotWaterTransfer(celsius));

        /// <summary>A potato as wet as the one in a published experiment.</summary>
        static PotatoKind Potato(double water, double density) => new PotatoKind("Published", "",
            new PhysicalValue(water, "share of mass", "The experiment", "", DataStatus.Literature),
            new PhysicalValue(density, "kg/m3", "Assumed", "", DataStatus.Estimated));

        static Double3 Middle(FoodPiece food) => food.Bounds.Centre;
        static string F(double value, string format = "F1") => value.ToString(format, CultureInfo.InvariantCulture);

        static Result TenderCube(double millimetres)
        {
            FoodPiece cube = Shapes.Block(1, PotatoKind.AllRound, millimetres / 1000.0, millimetres / 1000.0, millimetres / 1000.0);
            double done = 0.0, late = 0.0, raw = 1.0, softened = 0.0, due = 60.0 * Tender[millimetres];
            Cook(cube, 2400.0, (_, __) => new Exposure(99.5, 20000.0), (t, grid) =>
            {
                CellReading middle = grid.ReadingAt(Middle(cube));
                // The study's own sum: softening from the temperature alone, without the firming of slowly warmed potato.
                raw *= Math.Exp(-2.0 * CookingData.SofteningRate(middle.Temperature));
                if (done == 0.0 && raw <= 0.1) done = t / 60.0;
                if (softened == 0.0 && t >= due) softened = (1.0 - middle.Firmness) / (1.0 - CookingData.SoftestFirmness.Value);
                if (middle.Firmness > Firm90) return false;
                late = t / 60.0;
                return done > 0.0 && softened > 0.0;
            }, 2.0);
            return new Result { Value = done, Other = softened, Report = $"middle of a {millimetres} mm cube is tender after {F(done)} min by the study's formula, {F(late)} min with firming" };
        }

        /// <summary>Kasai 1998: minutes until the middle of a cube in water at 99.5 C is 90% softened, by the authors' own calculation.</summary>
        static readonly Dictionary<double, double> Tender = new Dictionary<double, double> { [10] = 8.5, [20] = 12.6, [30] = 19.1, [40] = 27.7 };

        /// <summary>Tests heat and timing. The authors left out that slowly warmed potato firms, so it is left out here too.</summary>
        [TestCase(10)]
        [TestCase(20)]
        [TestCase(30)]
        [TestCase(40)]
        public void CubesTurnTenderOnTime(double millimetres)
        {
            double published = Tender[millimetres];
            double done = Of($"cube {millimetres}").Value;
            TestContext.WriteLine($"published {F(published)} min, {F(100.0 * (done / published - 1.0))}%");
            Assert.That(done, Is.EqualTo(published).Within(6).Percent);
        }

        /// <summary>The same with everything the simulation does. The authors' taste panel called potato cooked from 85 to 97% softened.</summary>
        [TestCase(10)]
        [TestCase(20)]
        [TestCase(30)]
        public void CubesAreCookedAtThePublishedTime(double millimetres) => Assert.That(Of($"cube {millimetres}").Other, Is.InRange(0.85, 0.97));

        /// <summary>The middle of a large cube warms slowly and firms, so it is a little underdone by the panel's measure.</summary>
        [Test]
        public void KnownMissLargeCubeIsCookedTooLate() => Assert.That(Of("cube 40").Other, Is.InRange(0.80, 0.85));

        static readonly double[] Minutes = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 11.6, 12.8, 14.8, 16.8, 20, 25, 30 };

        static Result ColdStart()
        {
            double[] water = { 22.5, 33, 43, 55.5, 68, 80, 91, 99.5, 99.5, 99.5, 99.5, 99.5, 99.5, 98, 95, 93, 90, 84, 80 };
            double[] middle = { 22.5, 23.5, 25.5, 29, 33.5, 40, 48, 57, 65, 73, 79, 84, 86, 90, 93.5, 94, 93, 89, 84.5 };
            FoodPiece cube = Shapes.Block(1, PotatoKind.AllRound, 0.030, 0.030, 0.030);
            double squares = 0.0;
            int next = 1;
            var text = new List<string>();
            // Food starts at 20 C, but this cube started at 22.5 C, so it first rests in water of that temperature.
            const double rest = 1200.0;
            Cook(cube, rest + 1800.0, (t, _) => t < rest ? new Exposure(22.5, 20000.0) : InWater(Between(Minutes, water, (t - rest) / 60.0)), (t, grid) =>
            {
                if (t - rest < Minutes[next] * 60.0 - 1e-6) return false;
                double miss = grid.ReadingAt(Middle(cube)).Temperature - middle[next++];
                squares += miss * miss;
                text.Add(F(miss));
                return next == Minutes.Length;
            });
            double typical = Math.Sqrt(squares / (Minutes.Length - 1));
            return new Result { Value = typical, Report = $"typical miss {F(typical)} C; simulated minus measured each time: {string.Join(" ", text)}" };
        }

        /// <summary>
        /// Kasai 1998, Fig. 2: the measured middle of a 3 cm cube heated from cold together with its water. The real
        /// one warmed faster than plain conduction allows, even with perfect contact, and moved within the first minute. Cubes put
        /// straight into hot water (see below) do not do that, so the thermometer is suspected. The limit only guards against getting worse.
        /// </summary>
        [Test]
        public void KnownMissCubeHeatedFromColdLagsTheThermometer() => Assert.That(Of("cold start").Value, Is.LessThan(9.0));

        static readonly Dictionary<(double size, double water), double[]> Vidaurre = new Dictionary<(double, double), double[]>
        {
            [(30, 80)] = new[] { 21.76, 23.82, 28.98, 36.76, 44.55 }, [(30, 90)] = new[] { 21.85, 24.12, 30.54, 39.83, 49.02 },
            [(20, 80)] = new[] { 23.59, 37.28, 51.85, 62.15, 65.93 }, [(20, 90)] = new[] { 25.13, 42.36, 58.53, 69.69, 73.71 }
        };

        static Result Warming(double millimetres, double water)
        {
            double[] middle = Vidaurre[(millimetres, water)];
            double side = millimetres / 1000.0, squares = 0.0;
            FoodPiece cube = StartingAt(21.5, Shapes.Block(1, Potato(0.80, 1080.0), side, side, side));
            var text = new List<string>();
            int next = 0;
            Cook(cube, millimetres == 30.0 ? 300.0 : 270.0, (_, __) => InWater(water), (t, grid) =>
            {
                if (t < (next < 4 ? 60.0 * (next + 1) : millimetres == 30.0 ? 300.0 : 270.0) - 1e-6) return false;
                double now = grid.ReadingAt(Middle(cube)).Temperature, miss = now - middle[next];
                text.Add($"{F(now)} ({F(middle[next])})");
                squares += miss * miss;
                return ++next == middle.Length;
            });
            double typical = Math.Sqrt(squares / middle.Length);
            return new Result { Value = typical, Report = $"middle of a {millimetres} mm cube in {water} C water, each minute, published in brackets: {string.Join(", ", text)}; typical miss {F(typical)} C" };
        }

        /// <summary>Vidaurre 2015: the middle of raw cubes put straight into still, hot water, read every second. Not used for fitting.</summary>
        [TestCase(30, 80, 2.0)]
        [TestCase(30, 90, 3.0)]
        [TestCase(20, 80, 4.0)]
        [TestCase(20, 90, 5.5)]
        public void CubesWarmUpInHotWater(double millimetres, double water, double limit) => Assert.That(Of($"warming {millimetres} {water}").Value, Is.LessThan(limit));

        /// <summary>The same piece, all of it at this temperature.</summary>
        static FoodPiece StartingAt(double celsius, FoodPiece food)
        {
            CookingGrid grid = Cook(food, 1800.0, (_, __) => new Exposure(celsius, 20000.0), (_, __) => false, 10.0);
            return grid.Snapshot();
        }

        static Result Slices()
        {
            double[] published = { 79.90, 75.71, 70.38, 64.67, 58.96, 55.28, 52.64, 51.45, 50.33, 49.43, 49.12 };
            // Water left as a share of the first water, so that a slightly different potato can be compared.
            double Left(double percent) => percent / (100.0 - percent) / (79.90 / 20.10);
            return Drier(Shapes.Block(1, PotatoKind.Waxy, 0.040, 0.005, 0.040), Oil(150.0), 1.0, published.Select((p, i) => (30.0 * i, Left(p))).ToArray(), "s", 1.0);
        }

        /// <summary>
        /// Sahin 1999: water left in 5 mm slices in oil at 150 C. The simulation dries them much too slowly, although it is about
        /// right for fries. The limit only guards against getting worse.
        /// </summary>
        [Test]
        public void KnownMissThinSlicesInOilDryTooSlowly() => Assert.That(Of("slices").Value, Is.LessThan(0.28));

        static Result Stick(double oil)
        {
            FoodPiece stick = Shapes.Block(1, Potato(0.80, 1070.0), 0.040, 0.012, 0.012);
            var below = new Double3(Middle(stick).X, Middle(stick).Y - 0.005, Middle(stick).Z);
            double boils = 0.0, middleBoils = 0.0, last = 0.0;
            CookingGrid after = Cook(stick, 360.0, Oil(oil), (t, grid) =>
            {
                last = grid.ReadingAt(below).Temperature;
                if (boils == 0.0 && last >= 99.0) boils = t;
                if (middleBoils == 0.0 && grid.ReadingAt(Middle(stick)).Temperature >= 98.0) middleBoils = t;
                return false;
            });
            Cool(after, 5.0);
            double left = after.WaterMass / after.Piece.DryMass / 4.0;
            return new Result { Value = left, Report = $"water left {F(left, "F2")}; 1 mm deep boils at {F(boils, "F0")} s and ends at {F(last, "F0")} C (published 35-50 s, 103-137 C); middle near boiling at {F(middleBoils, "F0")} s (published 90-150 s)" };
        }

        /// <summary>Dehghannya 2026: raw 12 x 12 x 40 mm sticks, left at room temperature for some minutes before weighing. Dry-basis water
        /// about 4.0 at the start and as given after 360 s. Their oil cooled by 15 to 40% at the bottom when the food went in; here it does not.</summary>
        [TestCase(170, 1.8)]
        [TestCase(190, 1.4)]
        public void SticksInOilDryAsMeasured(double oil, double dryBasisAfterSixMinutes)
        {
            TestContext.WriteLine($"published {F(dryBasisAfterSixMinutes / 4.0, "F2")}");
            Assert.That(Of($"stick {oil}").Value, Is.EqualTo(dryBasisAfterSixMinutes / 4.0).Within(0.15));
        }

        /// <summary>The same sticks at 150 C, where 0.63 of the water was left. That oil fell to about the boiling point of water around the food.</summary>
        [Test]
        public void KnownMissSticksInCoolerOilDryTooFast() => Assert.That(Of("stick 150").Value, Is.EqualTo(2.5 / 4.0).Within(0.17));

        /// <summary>Water as a share of weight, and colour grade, after 2 to 6 minutes. Read off Figures 1 and 2.</summary>
        static readonly Dictionary<double, (double[] water, double[] grade)> FactoryFries = new Dictionary<double, (double[], double[])>
        {
            [140] = (new[] { 58.1, 55.2, 52.4, 51.1, 49.6 }, new[] { 2.57, 2.67, 2.00, 2.00, 1.95 }),
            [160] = (new[] { 56.2, 52.5, 48.4, 45.7, 45.9 }, new[] { 2.16, 2.10, 2.21, 2.40, 2.48 }),
            [175] = (new[] { 53.0, 49.9, 45.9, 44.1, 41.5 }, new[] { 2.17, 2.20, 2.61, 2.68, 2.85 }),
            [180] = (new[] { 53.4, 49.7, 47.2, 43.0, 37.9 }, new[] { 2.40, 2.28, 2.55, 2.68, 2.95 }),
            [185] = (new[] { 53.2, 49.8, 44.5, 41.1, 38.5 }, new[] { 2.20, 3.00, 3.15, 3.20, 3.70 })
        };
        /// <summary>Fat as a share of the dry matter, before frying and after 2 to 6 minutes, Figure 4. The water figures count it as weight.</summary>
        static readonly double[] FactoryFat = { 0.107, 0.182, 0.186, 0.192, 0.198, 0.200 };

        static Result Factory(double oil)
        {
            (double[] water, double[] grade) = FactoryFries[oil];
            double WaterPerDry(double percent, double fat) => percent / ((100.0 - percent) * (1.0 - fat));
            // They came from the fridge, and were chilled again before weighing.
            FoodPiece fry = StartingAt(4.0, Shapes.Block(1, Potato(0.689, 1060.0), 0.040, 0.010, 0.010));
            var result = new Result { Darkening = new double[5] };
            var text = new List<string>();
            double squares = 0.0;
            Cook(fry, 360.0, Oil(oil), (t, grid) =>
            {
                if (t < 119.0 || t % 60 != 0) return false;
                int i = (int)(t / 60.0) - 2;
                FoodPiece lifted = grid.Snapshot();
                double left = Cool(new CookingGrid(lifted, PieceSurface.Build(lifted)), 30.0, 4.0).WaterMass / fry.WaterMass;
                double published = WaterPerDry(water[i], FactoryFat[i + 1]) / WaterPerDry(66.4, FactoryFat[0]);
                squares += (left - published) * (left - published);
                result.Darkening[i] = grid.Summary().Browning;
                text.Add($"{i + 2} min {F(left, "F2")} ({F(published, "F2")}), darkening {F(result.Darkening[i], "F3")}, grade {F(grade[i], "F2")}");
                return false;
            });
            result.Value = Math.Sqrt(squares / 5.0);
            result.Report = $"{oil} C, water left, published in brackets: {string.Join("; ", text)}; typical miss {F(result.Value, "F3")}";
            return result;
        }

        /// <summary>Schuten 2004 (WUR): 10 mm pre-fried fries, 1 kg in 35 litres of steady oil. The simulated ones had no crust to begin with.</summary>
        [TestCase(140)]
        [TestCase(160)]
        [TestCase(175)]
        [TestCase(180)]
        [TestCase(185)]
        public void FactoryFriesDryAsMeasured(double oil) => Assert.That(Of($"factory {oil}").Value, Is.LessThan(0.125));

        static Result TurningGolden(double oil, double minutes)
        {
            FoodPiece fry = StartingAt(4.0, Shapes.Block(1, Potato(0.689, 1060.0), 0.040, 0.010, 0.010));
            double golden = double.PositiveInfinity;
            Cook(fry, minutes * 60.0, Oil(oil), (t, grid) =>
            {
                if (t % 5 != 0 || grid.Summary().Browning < Golden) return false;
                golden = t / 60.0;
                return true;
            });
            return new Result { Value = golden, Report = $"{oil} C: golden after {F(golden)} min" };
        }

        /// <summary>
        /// The report's own times to the wanted colour, read from curves it drew through its points. Real fries are quicker at
        /// 185 C than the simulated ones. The 20 min at 160 C is far beyond the 6 min that were fried, so it is shown but not relied on.
        /// </summary>
        [TestCase(185, 3.0, 50)]
        [TestCase(177.5, 5.84, 15)]
        [TestCase(160, 20.0, 60)]
        public void FriesTurnGoldenAboutOnTime(double oil, double published, double percent)
        {
            double golden = Of($"golden {oil}").Value;
            TestContext.WriteLine($"published {F(published)} min, {F(100.0 * (golden / published - 1.0))}%");
            Assert.That(golden, Is.EqualTo(published).Within(percent).Percent);
        }

        /// <summary>
        /// The same fries: 20 colour readings at 160 to 185 C against the simulated darkening. One straight line must serve all
        /// temperatures.
        /// </summary>
        [Test]
        public void ColourFollowsTimeAndOilTemperature()
        {
            var points = new List<(double oil, double dark, double grade)>();
            foreach (double oil in new[] { 160.0, 175.0, 180.0, 185.0 })
            {
                double[] dark = Of($"factory {oil}").Darkening;
                for (int i = 0; i < 5; i++) points.Add((oil, dark[i], FactoryFries[oil].grade[i]));
            }
            double x = points.Average(p => p.dark), y = points.Average(p => p.grade);
            double xx = points.Sum(p => (p.dark - x) * (p.dark - x)), xy = points.Sum(p => (p.dark - x) * (p.grade - y)), yy = points.Sum(p => (p.grade - y) * (p.grade - y));
            double steep = xy / xx, together = xy / Math.Sqrt(xx * yy);
            double golden = y + steep * (Golden - x);
            TestContext.WriteLine($"grade = {F(y - steep * x, "F2")} + {F(steep, "F2")} x darkening, correlation {F(together, "F2")}; what is called golden is grade {F(golden, "F2")}, the report aims at 2.8");
            Assert.That(together, Is.GreaterThan(0.85));
            Assert.That(golden, Is.EqualTo(2.8).Within(0.2));
            foreach (var group in points.GroupBy(p => p.oil))
            {
                double off = group.Average(p => p.grade - y - steep * (p.dark - x));
                TestContext.WriteLine($"{group.Key} C: real fries are {F(off, "F2")} grades darker than the line");
                Assert.That(Math.Abs(off), Is.LessThan(0.25), $"{group.Key} C");
            }
        }

        [Test]
        public void FriesInCoolOilStayPale() => Assert.That(Of("factory 140").Darkening[4], Is.LessThan(0.2 * Golden));

        /// <summary>Water per kg of oil-free dry matter after 1 to 4 minutes, 5.25 at the start. Read off Figure 3.</summary>
        static readonly Dictionary<double, double[]> SteadyFries = new Dictionary<double, double[]>
        {
            [140] = new[] { 4.64, 3.54, 3.19, 2.85 }, [155] = new[] { 3.97, 3.23, 2.77, 2.41 }, [170] = new[] { 3.60, 2.95, 2.48, 2.15 }, [185] = new[] { 3.55, 2.93, 2.41, 2.06 }
        };

        static Result Steady(double oil) => Drier(Shapes.Block(1, Potato(0.84, 1050.0), 0.040, 0.008, 0.008), Oil(oil), 1.0,
            new[] { (0.0, 1.0) }.Concat(SteadyFries[oil].Select((w, i) => (60.0 * (i + 1), w / 5.25))).ToArray(), "s", 1.0);

        /// <summary>
        /// Ziaiifar 2008, pastel-00003693: raw 8 mm fries, a hundred times their weight of oil, kept within 1 C. The best controlled
        /// experiment found. The strength of the bubbling comes from the same thesis, the rest is independent.
        /// </summary>
        [TestCase(140)]
        [TestCase(155)]
        [TestCase(170)]
        [TestCase(185)]
        public void RawFriesInSteadyOilDryAsMeasured(double oil) => Assert.That(Of($"steady {oil}").Value, Is.LessThan(0.08));

        static Result SmallCylinders(double oil)
        {
            double[] water = oil == 160.0 ? new[] { 3.97, 3.25, 2.7, 2.3, 1.7, 1.5, 1.0 } : new[] { 3.9, 2.95, 2.1, 1.6, 1.25, 1.1, 0.3 };
            double[] at = { 0, 10, 20, 30, 60, 120, 240 };
            // A block with the same volume and the same volume for its area.
            return Drier(Shapes.Block(1, Potato(0.80, 1070.0), 0.006, 0.00532, 0.00532), Oil(oil), 1.0, at.Select((t, i) => (t, water[i] / water[0])).ToArray(), "s", 1.0);
        }

        /// <summary>Huang and Fu 2014: raw cylinders of 6 x 6 mm. The real ones lost a fifth of their water in 10 s, the simulated ones start later.</summary>
        [TestCase(160)]
        [TestCase(190)]
        public void KnownMissSmallPiecesStartDryingTooLate(double oil) => Assert.That(Of($"small cylinders {oil}").Value, Is.LessThan(0.22));

        static Result Surface(double oil)
        {
            double surface = 0.0;
            var text = new List<string>();
            Cook(Shapes.Block(1, Potato(0.79, 1080.0), 0.040, 0.0085, 0.0085), 540.0, Oil(oil), (t, grid) =>
            {
                if (t % 180 != 0) return false;
                surface = grid.SurfaceTemperature();
                text.Add($"{t / 60:F0} min {F(surface, "F0")} C");
                return false;
            });
            return new Result { Value = surface, Report = $"surface in {oil} C oil: {string.Join(", ", text)}" };
        }

        /// <summary>Gokmen 2006: the surface of 8.5 mm fries after 9 minutes. The simulated one is hotter; how deep the real probe lay is not known.</summary>
        [TestCase(150, 120)]
        [TestCase(170, 148)]
        public void KnownMissSurfaceRunsHotterThanItsProbe(double oil, double published)
        {
            TestContext.WriteLine($"published {published} C");
            Assert.That(Of($"surface {oil}").Value - published, Is.InRange(0.0, 24.0));
        }

        static Result RawFries()
        {
            CookingGrid after = Cook(Shapes.Block(1, PotatoKind.Floury, 0.040, 0.010, 0.010), 480.0, Oil(180.0), (_, __) => false);
            double darkening = after.Summary().Browning;
            return new Result { Value = darkening, Report = $"darkening {F(darkening, "F2")}, published 0.15 to 0.35 for potatoes that were not pale" };
        }

        /// <summary>Gikundi 2024: raw 10 mm fries, 8 min at 180 C. Golden to well browned, depending on the potato. Not used for fitting.</summary>
        [Test]
        public void RawFriesBrownLikeRealOnes() => Assert.That(Of("raw fries").Value, Is.InRange(0.149, 0.351));

        static Result Drying()
        {
            (double minutes, double grams)[] published = { (0, 14.47), (60, 11.14), (120, 8.67), (240, 6.38) };
            double vapour = 0.08 * Water.SteamPressure(51.0);
            return Drier(Shapes.Block(1, PotatoKind.AllRound, 0.040, 0.010, 0.030), (_, __) => Exposure.Measured(51.0, 26.0, vapour, 20.0), 60.0,
                published.Select(p => (p.minutes, (p.grams - 2.70) / (14.47 - 2.70))).ToArray(), "min", 5.0);
        }

        /// <summary>Boutelba 2018: slabs of about 30 x 40 x 10 mm drying in air at 51 C, 1 m/s, 8% humidity.</summary>
        [Test]
        public void SlabDriesInWarmAirAsMeasured() => Assert.That(Of("drying").Value, Is.LessThan(0.12));

        /// <summary>The same food after lying in room air until it is cool.</summary>
        static CookingGrid Cool(CookingGrid hot, double minutes, double room = 20.0)
        {
            var air = new Exposure[hot.Patches.Count];
            for (int i = 0; i < air.Length; i++)
                air[i] = Exposure.Air(room, KitchenData.AirConvection.Value, KitchenData.RoomHumidity.Value * Water.SteamPressure(room), room);
            for (int i = 0; i < minutes * 30.0; i++) hot.Advance(2.0, air);
            return hot;
        }

        static CookingGrid FryAndCool(FoodPiece food, double celsius, double seconds) => Cool(Cook(food, seconds, Oil(celsius), (_, __) => false), 10.0);

        /// <param name="now">What it is like once out of the oil.</param>
        static string Fried(CookingGrid grid, PieceReading now)
        {
            double dry = grid.Piece.DryMass;
            return $"volume lost {F(1.0 - now.Volume / grid.Piece.Volume, "F2")}, water {F(100.0 * grid.WaterMass / now.Mass)}%, oil {F(100.0 * now.Oil / now.Mass)}% or {F(now.Oil / dry, "F3")} kg/kg dry, {F(100.0 * grid.OilOutside / Math.Max(now.Oil, 1e-12), "F0")}% of it outside";
        }

        /// <summary>Fries a piece once and judges the volume it has lost at each published moment.</summary>
        static Result Shrinking(FoodPiece food, double celsius, double[] seconds, double[] lost, string[] oil)
        {
            var text = new List<string>();
            double squares = 0.0;
            int next = 0;
            Cook(food, seconds[seconds.Length - 1], Oil(celsius), (t, grid) =>
            {
                if (t < seconds[next] - 1e-6) return false;
                PieceReading now = grid.Summary().WithMoreOil(grid.OilAboutToCling);
                double miss = 1.0 - now.Volume / food.Volume - lost[next];
                squares += miss * miss;
                text.Add($"{seconds[next]:F0} s {Fried(grid, now)} (published {F(lost[next], "F2")}, {oil[next]}); step {F(grid.TimeStep, "F3")}");
                return ++next == seconds.Length;
            });
            return new Result { Value = Math.Sqrt(squares / seconds.Length), Report = string.Join("\n", text) };
        }

        static Result ThickPieces() => Shrinking(Shapes.Block(1, Potato(0.80, 1070.0), 0.0514, 0.020, 0.0514), 180.0,
            new[] { 240.0, 480.0, 720.0, 960.0, 1200.0 }, new[] { 0.14, 0.23, 0.27, 0.32, 0.28 }, new[] { "oil 2.2%", "2.5%", "2.7%", "2.9%", "3.3%" });

        static Result SmallPieces() => Shrinking(Shapes.Block(1, Potato(0.80, 1070.0), 0.010, 0.005, 0.010), 170.0,
            new[] { 40.0, 80.0, 120.0, 160.0, 200.0, 240.0 }, new[] { 0.481, 0.517, 0.533, 0.536, 0.546, 0.625 }, new[] { "", "", "", "", "", "" });

        static Result Crisps()
        {
            FoodPiece slice = Shapes.Block(1, Potato(0.798, 1070.0), 0.045, 0.0016, 0.045);
            CookingGrid grid = FryAndCool(slice, 165.0, 240.0);
            double shorter = grid.Shape.Shorter;
            return new Result { Value = grid.Summary().Oil / slice.DryMass, Report = $"{Fried(grid, grid.Summary())}; {F(1000.0 * shorter, "F2")} mm off each side, {F(100.0 * shorter / 0.045)}% of the width (published 5%)" };
        }

        static Result LongFries()
        {
            CookingGrid hot = Cook(Shapes.Block(1, Potato(0.80, 1070.0), 0.060, 0.008, 0.008), 360.0, Oil(170.0), (_, __) => false);
            double during = hot.OilMass;
            var cooling = new List<string>();
            for (int i = 0; i < 5; i++)
            {
                Cool(hot, 0.5);
                cooling.Add($"{30 * (i + 1)} s {F(100.0 * hot.OilOutside / hot.OilMass, "F0")}% still outside");
            }
            Cool(hot, 8.0);
            double all = hot.OilMass;
            return new Result { Value = during / all, Report = $"{Fried(hot, hot.Summary())}; taken in while frying {F(100.0 * during / all, "F0")}%, drawn in while cooling {F(100.0 * (all - during - hot.OilOutside) / all, "F0")}%; {string.Join(", ", cooling)}" };
        }

        static Result FactoryFriesOil()
        {
            var text = new List<string>();
            double miss = 0.0;
            foreach ((double oil, double minutes, double gain) in new[] { (140.0, 4.0, 0.109), (175.0, 4.0, 0.116), (185.0, 4.0, 0.121), (185.0, 3.0, 0.107) })
            {
                CookingGrid grid = FryAndCool(Shapes.Block(1, Potato(0.664, 1050.0), 0.040, 0.010, 0.010), oil, 60.0 * minutes);
                miss = Math.Max(miss, Math.Abs(grid.Summary().Oil / grid.Piece.DryMass - gain));
                text.Add($"{oil} C {minutes} min {Fried(grid, grid.Summary())} (published gain {F(gain, "F3")} kg/kg dry)");
            }
            return new Result { Value = miss, Report = string.Join("\n", text) };
        }

        /// <summary>METU thesis 2015: cylinders 58 mm wide and 20 mm thick, here a block with the same volume for its area.</summary>
        [Test]
        public void ThickPiecesShrinkAsMeasured() => Assert.That(Of("thick").Value, Is.LessThan(0.06));

        /// <summary>Huang 2023: 10 x 10 x 5 mm. These shrank by half in 40 s, more than the water they had lost by then can explain.</summary>
        [Test]
        public void KnownMissSmallPiecesShrinkTooLittle() => Assert.That(Of("small").Value, Is.LessThan(0.22));

        /// <summary>Zheng 2020: 1.6 mm slices held 0.393 kg of oil per kg of solids. Good to about half.</summary>
        [Test]
        public void CrispsTakeUpOilAsMeasured() => Assert.That(Of("crisps").Value, Is.EqualTo(0.393).Within(50).Percent);

        /// <summary>Jia 2017: 37% of the oil went in while frying, the rest afterwards. Used to choose the numbers.</summary>
        [Test]
        public void MostOilEntersWhileCooling() => Assert.That(Of("long fries").Value, Is.EqualTo(0.37).Within(0.10));

        /// <summary>Schuten 2004: fat gained by factory fries while frying them again. Used to choose the numbers.</summary>
        [Test]
        public void FactoryFriesTakeUpOilAsMeasured() => Assert.That(Of("factory oil").Value, Is.LessThan(0.025));

        /// <summary>Compares the water left with published values, and judges the typical miss.</summary>
        static Result Drier(FoodPiece food, Func<double, double, Exposure> around, double unit, (double time, double left)[] published, string unitName, double pause)
        {
            var text = new List<string>();
            double squares = 0.0, first = food.WaterMass;
            int next = 1;
            Cook(food, published[published.Length - 1].time * unit, around, (t, grid) =>
            {
                if (t < published[next].time * unit - 1e-6) return false;
                double left = grid.WaterMass / first, miss = left - published[next].left;
                squares += miss * miss;
                text.Add($"{published[next].time:F0} {unitName} {F(left, "F2")} ({F(published[next].left, "F2")})");
                next++;
                return next == published.Length;
            }, pause);
            double typical = Math.Sqrt(squares / (published.Length - 1));
            return new Result { Value = typical, Report = $"water left, published in brackets: {string.Join(", ", text)}; typical miss {F(typical, "F3")}" };
        }

        static double Between(double[] at, double[] values, double x)
        {
            for (int i = 1; i < at.Length; i++)
                if (x <= at[i]) return values[i - 1] + (values[i] - values[i - 1]) * (x - at[i - 1]) / (at[i] - at[i - 1]);
            return values[values.Length - 1];
        }
    }
}
