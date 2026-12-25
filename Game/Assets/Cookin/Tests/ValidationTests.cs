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
        }

        [OneTimeSetUp]
        public void StartAll()
        {
            runs.Clear();
            foreach (double size in new[] { 10.0, 20.0, 30.0, 40.0 }) Start($"cube {size}", () => TenderCube(size));
            Start("cold start", ColdStart);
            Start("slices", Slices);
            foreach (double oil in new[] { 150.0, 170.0, 190.0 }) Start($"stick {oil}", () => Stick(oil));
            Start("fries 185", () => Fries(185.0, 6.0));
            Start("fries 177.5", () => Fries(177.5, 8.0));
            Start("raw fries", RawFries);
            Start("fries 160", () => Fries(160.0, 22.0));
            Start("fries 140", () => Fries(140.0, 15.0));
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
            double done = 0.0;
            Cook(cube, 2400.0, (_, __) => new Exposure(99.5, 20000.0), (t, grid) =>
            {
                if (grid.ReadingAt(Middle(cube)).Firmness > Firm90) return false;
                done = t / 60.0;
                return true;
            }, 2.0);
            return new Result { Value = done, Report = $"middle of a {millimetres} mm cube is tender after {F(done)} min" };
        }

        /// <summary>Kasai 1998: minutes until the middle of a cube in water at 99.5 C is 90% softened.</summary>
        [TestCase(10, 8.5)]
        [TestCase(20, 12.6)]
        [TestCase(30, 19.1)]
        [TestCase(40, 27.7)]
        public void CubesTurnTenderOnTime(double millimetres, double published)
        {
            double done = Of($"cube {millimetres}").Value;
            TestContext.WriteLine($"published {F(published)} min, {F(100.0 * (done / published - 1.0))}%");
            Assert.That(done, Is.EqualTo(published).Within(6).Percent);
        }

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
        /// one warmed faster than plain conduction allows, even with perfect contact. The limit only guards against getting worse.
        /// </summary>
        [Test]
        public void KnownMissCubeHeatedFromColdLagsTheThermometer() => Assert.That(Of("cold start").Value, Is.LessThan(9.0));

        static Result Slices()
        {
            double[] published = { 79.90, 75.71, 70.38, 64.67, 58.96, 55.28, 52.64, 51.45, 50.33, 49.43, 49.12 };
            // Water left as a share of the first water, so that a slightly different potato can be compared.
            double Left(double percent) => percent / (100.0 - percent) / (79.90 / 20.10);
            return Drier(Shapes.Block(1, PotatoKind.Waxy, 0.040, 0.005, 0.040), Oil(150.0), 1.0, published.Select((p, i) => (30.0 * i, Left(p))).ToArray(), "s", 1.0);
        }

        /// <summary>
        /// Sahin 1999: water left in 5 mm slices in oil at 150 C. The simulation dries them much too slowly, although it is about
        /// right for sticks. The limit only guards against getting worse.
        /// </summary>
        [Test]
        public void KnownMissThinSlicesInOilDryTooSlowly() => Assert.That(Of("slices").Value, Is.LessThan(0.28));

        static Result Stick(double oil)
        {
            FoodPiece stick = Shapes.Block(1, Potato(0.80, 1070.0), 0.050, 0.012, 0.012);
            var below = new Double3(Middle(stick).X, Middle(stick).Y - 0.005, Middle(stick).Z);
            double boils = 0.0, middleBoils = 0.0, last = 0.0;
            CookingGrid after = Cook(stick, 360.0, Oil(oil), (t, grid) =>
            {
                last = grid.ReadingAt(below).Temperature;
                if (boils == 0.0 && last >= 99.0) boils = t;
                if (middleBoils == 0.0 && grid.ReadingAt(Middle(stick)).Temperature >= 98.0) middleBoils = t;
                return false;
            });
            double left = after.WaterMass / after.Piece.DryMass / 4.0;
            return new Result { Value = left, Report = $"water left {F(left, "F2")}; 1 mm deep boils at {F(boils, "F0")} s and ends at {F(last, "F0")} C (published 35-50 s, 103-137 C); middle near boiling at {F(middleBoils, "F0")} s (published 90-150 s)" };
        }

        /// <summary>Dehghannya 2026: raw 12 x 12 x 50 mm sticks. Dry-basis water about 4.0 at the start and as given after 360 s.</summary>
        [TestCase(170, 1.8)]
        [TestCase(190, 1.4)]
        public void SticksInOilDryAsMeasured(double oil, double dryBasisAfterSixMinutes)
        {
            TestContext.WriteLine($"published {F(dryBasisAfterSixMinutes / 4.0, "F2")}");
            Assert.That(Of($"stick {oil}").Value, Is.EqualTo(dryBasisAfterSixMinutes / 4.0).Within(0.15));
        }

        /// <summary>The same sticks at 150 C, where 0.63 of the water was left. The gap grew a little when food began to shrink.</summary>
        [Test]
        public void KnownMissSticksInCoolerOilDryTooFast() => Assert.That(Of("stick 150").Value, Is.EqualTo(2.5 / 4.0).Within(0.17));

        static Result Fries(double oil, double minutes)
        {
            FoodPiece fry = Shapes.Block(1, Potato(0.664, 1050.0), 0.040, 0.010, 0.010);
            double golden = double.PositiveInfinity;
            var text = new List<string>();
            Cook(fry, minutes * 60.0, Oil(oil), (t, grid) =>
            {
                if (t % 60 != 0 && t % 5 != 0) return false;
                PieceReading now = grid.Summary();
                if (double.IsInfinity(golden) && now.Browning >= Golden) golden = t / 60.0;
                if (t % 60 == 0 && (t <= 480 || t % 300 == 0))
                    text.Add($"{t / 60:F0} min water {F(100.0 * grid.WaterMass / (grid.WaterMass + grid.Piece.DryMass), "F0")}%, darkening {F(now.Browning, "F2")}, hottest {F(now.Hottest, "F0")} C");
                return false;
            });
            return new Result { Value = golden, Report = $"{oil} C: golden at {F(golden)} min; {string.Join("; ", text)}" };
        }

        /// <summary>
        /// Schuten 2004 (WUR): minutes until pre-fried 10 mm fries reach the wanted colour. The speed was fitted at 177.5 C, so
        /// only the others are a check, and there the simulation reacts too little to the oil's temperature.
        /// </summary>
        [TestCase(185, 3.0, 60)]
        [TestCase(177.5, 5.84, 6)]
        [TestCase(160, 20.0, 50)]
        public void FriesTurnGoldenOnTime(double oil, double published, double percent)
        {
            double golden = Of($"fries {oil}").Value;
            TestContext.WriteLine($"published {F(published)} min, {F(100.0 * (golden / published - 1.0))}%");
            Assert.That(golden, Is.EqualTo(published).Within(percent).Percent);
        }

        [Test]
        public void FriesInCoolOilStayPale() => Assert.That(Of("fries 140").Value, Is.EqualTo(double.PositiveInfinity));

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
            double vapour = 0.08 * Water.SaturatedVapour(51.0);
            return Drier(Shapes.Block(1, PotatoKind.AllRound, 0.040, 0.010, 0.030), (_, __) => new Exposure(51.0, 26.0, vapour, 20.0), 60.0,
                published.Select(p => (p.minutes, (p.grams - 2.70) / (14.47 - 2.70))).ToArray(), "min", 5.0);
        }

        /// <summary>Boutelba 2018: slabs of about 30 x 40 x 10 mm drying in air at 51 C, 1 m/s, 8% humidity.</summary>
        [Test]
        public void SlabDriesInWarmAirAsMeasured() => Assert.That(Of("drying").Value, Is.LessThan(0.12));

        /// <summary>The same food after lying in room air until it is cool.</summary>
        static CookingGrid Cool(CookingGrid hot, double minutes)
        {
            var air = new Exposure[hot.Patches.Count];
            double room = KitchenData.RoomTemperature.Value, moving = KitchenData.AirConvection.Value;
            for (int i = 0; i < air.Length; i++)
                air[i] = new Exposure(room, moving + KitchenData.AirRadiation.Value, KitchenData.RoomHumidity.Value * Water.SaturatedVapour(room), moving);
            for (int i = 0; i < minutes * 60.0; i++) hot.Advance(1.0, air);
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
