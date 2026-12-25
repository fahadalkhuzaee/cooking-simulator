using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cookin.Simulation;
using NUnit.Framework;

namespace Cookin.Tests
{
    public class PreparationTests
    {
        const double Millimetre = 0.001;
        static readonly double[] AsRaw = { 1.0 };

        static string[] CutNames => NamedCut.All.Select(cut => cut.Name).ToArray();
        static FoodPiece Potato() => FoodPiece.CreatePotato(1);
        static List<Share> One(FoodPiece piece, int count = 1) => new List<Share> { new Share(piece, count) };
        static long Samples(IEnumerable<Share> shares) => shares.Sum(share => (long)share.Piece.SampleCount * share.Count);

        static double[] Sorted(FoodPiece piece)
        {
            Double3 size = piece.Bounds.HalfSize * 2.0;
            var sides = new[] { size.X, size.Y, size.Z };
            Array.Sort(sides);
            return sides;
        }

        /// <summary>Whatever the cut, the pieces and what is left over are the potato, down to the last sample.</summary>
        [TestCaseSource(nameof(CutNames))]
        public void PiecesAndRestAddUpToThePotato(string name)
        {
            NamedCut cut = NamedCut.Called(name);
            FoodPiece potato = Potato();
            int id = 2;
            Prepared made = Preparation.Cut(One(potato), AsRaw, cut, ref id);
            Assert.That(made.Refusal, Is.Null);
            Assert.That(Samples(made.Pieces) + Samples(made.Rest), Is.EqualTo(potato.SampleCount));
            Assert.That(made.Pieces.Sum(s => s.Mass) + made.Rest.Sum(s => s.Mass), Is.EqualTo(potato.Mass).Within(1e-9));
            TestContext.WriteLine($"{name}: {made.Pieces.Sum(s => s.Count)} pieces, {1000.0 * made.Pieces.Sum(s => s.Mass):F1} g, rest {1000.0 * made.Rest.Sum(s => s.Mass):F1} g");
            foreach (Share share in made.Pieces)
            {
                double[] sides = Sorted(share.Piece);
                if (cut.Form == CutForm.Block)
                {
                    Assert.That(sides[0], Is.EqualTo(cut.Thickness.Value).Within(1e-9));
                    Assert.That(sides[1], Is.EqualTo(Math.Min(cut.Width.Value, cut.Longest.Value)).Within(1e-9));
                    Assert.That(sides[2], Is.InRange(cut.Shortest.Value - 1e-9, cut.Longest.Value + 1e-9));
                }
                if (cut.Form != CutForm.Slice) continue;
                // Bounds count whole cells, so a slice is measured on its surface.
                double[] along = PieceSurface.Build(share.Piece).Positions.Select(point => point.X).ToArray();
                Assert.That(along.Max() - along.Min(), Is.EqualTo(cut.Thickness.Value).Within(1e-5));
            }
            if (cut.Form == CutForm.Lengthwise) Assert.That(made.Pieces.Sum(s => s.Count), Is.EqualTo(cut.Parts));
        }

        /// <summary>The published sizes, written out once more here so that a slip in the list cannot pass unseen.</summary>
        [TestCase("Julienne", 3, 3, 30, 50)]
        [TestCase("Batonnet", 6, 6, 50, 60)]
        [TestCase("Chips", 10, 10, 60, 60)]
        [TestCase("Brunoise", 3, 3, 3, 3)]
        [TestCase("Small dice", 6, 6, 6, 6)]
        [TestCase("Medium dice", 13, 13, 13, 13)]
        [TestCase("Large dice", 20, 20, 20, 20)]
        [TestCase("Paysanne", 3, 10, 10, 10)]
        public void BlocksHaveTheirPublishedSize(string name, double thick, double wide, double shortest, double longest)
        {
            NamedCut cut = NamedCut.Called(name);
            Assert.That(new[] { cut.Thickness.Value, cut.Width.Value, cut.Shortest.Value, cut.Longest.Value },
                Is.EqualTo(new[] { thick * Millimetre, wide * Millimetre, shortest * Millimetre, longest * Millimetre }).Within(1e-12));
            Assert.That(cut.Thickness.Source, Is.Not.Empty);
        }

        /// <summary>More weight means more pieces of the same size, never larger ones.</summary>
        [TestCaseSource(nameof(CutNames))]
        public void AmountsComeOutToTheWeightAsked(string name)
        {
            NamedCut cut = NamedCut.Called(name);
            foreach (double grams in new[] { 2.0, 20.0, 250.0 })
            {
                int id = 1;
                string why = Portion.WhyNot(PotatoKind.AllRound, cut, grams * Millimetre);
                double one = Portion.Full(PotatoKind.AllRound, cut).Mass;
                if (grams * Millimetre < one)
                {
                    Assert.That(why, Is.Not.Null);
                    continue;
                }
                Assert.That(why, Is.Null);
                List<Share> shares = Portion.Make(PotatoKind.AllRound, cut, grams * Millimetre, ref id);
                Assert.That(shares.Sum(s => s.Mass), Is.EqualTo(grams * Millimetre).Within(1e-6));
                Assert.That(shares.Max(s => s.Piece.Mass), Is.EqualTo(one).Within(1e-12).Or.LessThan(one));
                List<Share> spread = Portion.Spread(shares, ref id);
                Assert.That(Samples(spread), Is.EqualTo(Samples(shares)));
                Assert.That(spread.Select(s => s.Piece.Id).Distinct().Count(), Is.EqualTo(spread.Count));
                Assert.That(spread.Count, Is.LessThanOrEqualTo(8));
            }
        }

        [Test]
        public void ImpossibleAmountsAreRefused()
        {
            PotatoKind kind = PotatoKind.AllRound;
            Assert.That(Portion.WhyNot(kind, null, 0.0), Is.Not.Null);
            Assert.That(Portion.WhyNot(kind, null, 1.1), Is.Not.Null);
            Assert.That(Portion.WhyNot(kind, null, 0.010), Is.Not.Null);
            Assert.That(Portion.WhyNot(kind, NamedCut.Called("Brunoise"), 1.0), Is.Not.Null);
            Assert.That(Portion.WhyNot(kind, null, 0.244), Is.Null);
        }

        [Test]
        public void PeelingTakesAllSkinAndNothingIsLost()
        {
            FoodPiece potato = Potato();
            int id = 2;
            Prepared made = Preparation.Peel(One(potato), AsRaw, ref id);
            Assert.That(made.Refusal, Is.Null);
            Assert.That(Samples(made.Pieces) + Samples(made.Rest), Is.EqualTo(potato.SampleCount));
            PieceSurface surface = PieceSurface.Build(made.Pieces[0].Piece);
            Assert.That(surface.SkinArea / surface.Area, Is.LessThan(0.01));
            Assert.That(Rules.WhyNotPeel(Place.Board, surface.SkinArea / surface.Area, 0.05), Is.Not.Null);
            Assert.That(Preparation.Peel(made.Pieces, AsRaw, ref id).Refusal, Is.Not.Null);

            // A peeled potato is still whole, so it can be cut in quarters, and it can be saved.
            Assert.That(Preparation.Cut(made.Pieces, AsRaw, NamedCut.Called("Quarters"), ref id).Pieces.Sum(s => s.Count), Is.EqualTo(4));
            var file = new MemoryStream();
            using (var writer = new BinaryWriter(file, System.Text.Encoding.UTF8, true)) PieceFile.Write(writer, made.Pieces[0].Piece);
            file.Position = 0;
            FoodPiece back = PieceFile.Read(new BinaryReader(file));
            Assert.That(back.SampleCount, Is.EqualTo(made.Pieces[0].Piece.SampleCount));
            Assert.That(PieceSurface.Build(back).Area, Is.EqualTo(surface.Area).Within(1e-12));
        }

        [TestCase("Batonnet", "Small dice")]
        [TestCase("Large dice", "Brunoise")]
        [TestCase("Thick slices", "Julienne")]
        [TestCase("Halves", "Thin slices")]
        public void CutFoodCanBeCutFurther(string first, string second)
        {
            int id = 2;
            List<Share> food = Preparation.Cut(One(Potato()), AsRaw, NamedCut.Called(first), ref id).Pieces;
            double[] scales = food.Select(_ => 1.0).ToArray();
            Prepared made = Preparation.Cut(food, scales, NamedCut.Called(second), ref id);
            Assert.That(made.Refusal, Is.Null);
            Assert.That(Samples(made.Pieces) + Samples(made.Rest), Is.EqualTo(Samples(food)));
        }

        [Test]
        public void EveryForbiddenStepIsRefusedWithAReason()
        {
            var potato = new[] { Potato() };
            NamedCut julienne = NamedCut.Called("Julienne"), wedges = NamedCut.Called("Wedges"), large = NamedCut.Called("Large dice");
            foreach (Place place in Enum.GetValues(typeof(Place)))
            {
                bool board = place == Place.Board;
                Assert.That(Rules.WhyNotCut(place, potato, AsRaw, 1.0, julienne) == null, Is.EqualTo(board), $"cut, {place}");
                Assert.That(Rules.WhyNotPeel(place, 1.0, 0.05) == null, Is.EqualTo(board), $"peel, {place}");
                Assert.That(Rules.WhyNotMove(place, place, false), Is.Not.Null);
                bool turns = place != Place.Drawer && place != Place.Pot && place != Place.Bath;
                Assert.That(Rules.WhyNotTurnOver(place, false) == null, Is.EqualTo(turns), $"turn, {place}");
                Assert.That(Rules.NoRoom(place), Does.Contain(Rules.Where(place)));
                if (place == Place.Steamer) continue;
                Assert.That(Rules.WhyNotMove(place, Place.Steamer, false), Is.Null);
                Assert.That(Rules.WhyNotMove(place, Place.Steamer, true), Is.Not.Null);
                Assert.That(Rules.WhyNotMove(Place.Steamer, place, true), Is.Not.Null);
            }
            Assert.That(Rules.WhyNotTurnOver(Place.Steamer, true), Is.Not.Null);

            // Soft food holds together in large pieces only.
            Assert.That(Rules.WhyNotCut(Place.Board, potato, AsRaw, 0.1, julienne), Is.Not.Null);
            Assert.That(Rules.WhyNotCut(Place.Board, potato, AsRaw, 0.1, large), Is.Null);
            Assert.That(Rules.WhyNotCut(Place.Board, potato, AsRaw, 0.1, wedges), Is.Null);

            // Pieces cannot become larger, and only a whole potato gives wedges.
            var dice = new[] { Portion.Full(PotatoKind.AllRound, NamedCut.Called("Small dice")) };
            foreach (string name in new[] { "Julienne", "Batonnet", "Chips", "Medium dice", "Large dice", "Paysanne", "Thick slices", "Wedges" })
                Assert.That(Rules.WhyNotCut(Place.Board, dice, AsRaw, 1.0, NamedCut.Called(name)), Is.Not.Null, name);
            Assert.That(Rules.WhyNotCut(Place.Board, dice, AsRaw, 1.0, NamedCut.Called("Brunoise")), Is.Null);

            Assert.That(Rules.WhyNotPeel(Place.Board, 0.0, 0.05), Is.Not.Null);
            Assert.That(Rules.WhyNotPeel(Place.Board, 0.5, 0.010), Is.Not.Null);
            Assert.That(Rules.WhyNotDivide(1), Is.Not.Null);
            Assert.That(Rules.WhyNotDivide(2), Is.Null);
            Assert.That(Rules.WhyNotStandOn(0.010, 0.003), Is.Not.Null);
            Assert.That(Rules.WhyNotStandOn(0.010, 0.010), Is.Null);
        }

        /// <summary>Food lies inside its place, never through other food, and does not go in when it is full.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void FoodLiesInRowsWithoutOverlap(bool isRound)
        {
            var room = new Room(new Double3(0.1, 0.02, 0.3), 0.13, 0.13, 0.04, isRound);
            var taken = new List<Lying>();
            for (int batch = 0; batch < 3; batch++)
            {
                double length = 0.06 - 0.02 * batch, width = 0.010 + 0.005 * batch, height = 0.010;
                Double3[] spots = Arrangement.Lay(room, taken, length, width, Enumerable.Repeat(height, 40).ToList());
                Assert.That(spots, Is.Not.Null);
                taken.AddRange(spots.Select(spot => new Lying(spot, length, width, height)));
            }
            for (int i = 0; i < taken.Count; i++)
            {
                Lying a = taken[i];
                Assert.That(a.Middle.Y, Is.GreaterThanOrEqualTo(room.Centre.Y - 1e-9));
                Assert.That(a.Middle.Y + a.Height, Is.LessThanOrEqualTo(room.Centre.Y + room.Height + 1e-9));
                double x = Math.Abs(a.Middle.X - room.Centre.X) + 0.5 * a.Length, z = Math.Abs(a.Middle.Z - room.Centre.Z) + 0.5 * a.Width;
                Assert.That(isRound ? Math.Sqrt(x * x + z * z) : Math.Max(x, z), Is.LessThanOrEqualTo(0.13 + 1e-6));
                for (int j = 0; j < i; j++)
                {
                    Lying b = taken[j];
                    bool apart = 2.0 * Math.Abs(a.Middle.X - b.Middle.X) > a.Length + b.Length - 1e-6 || 2.0 * Math.Abs(a.Middle.Z - b.Middle.Z) > a.Width + b.Width - 1e-6
                        || a.Middle.Y > b.Middle.Y + b.Height - 1e-6 || b.Middle.Y > a.Middle.Y + a.Height - 1e-6;
                    Assert.That(apart, $"{i} and {j}");
                }
            }
            Assert.That(Arrangement.Lay(room, taken, 0.06, 0.02, Enumerable.Repeat(0.02, 400).ToList()), Is.Null);
        }

        [Test]
        public void PortionsLieApart()
        {
            var room = new Room(default, 0.165, 0.105, 0.08, false);
            var others = new List<Lying>();
            foreach ((double length, double width, int count) in new[] { (0.100, 0.070, 1), (0.006, 0.006, 40), (0.060, 0.010, 8), (0.020, 0.020, 6) })
            {
                Double3[] spots = Arrangement.LayApart(room, others, others, length, width, Enumerable.Repeat(0.01, count).ToList());
                Assert.That(spots, Is.Not.Null);
                Lying box = Arrangement.Around(spots.Select(spot => new Lying(spot, length, width, 0.01)));
                foreach (Lying other in others)
                    Assert.That(Math.Max(2.0 * Math.Abs(box.Middle.X - other.Middle.X) - box.Length - other.Length, 2.0 * Math.Abs(box.Middle.Z - other.Middle.Z) - box.Width - other.Width), Is.GreaterThan(2.0 * 0.007));
                others.Add(box);
            }
        }

        [Test]
        public void PotRunsOverOnlyWhenItIsTooFull()
        {
            Kitchen kitchen = KitchenTests.NewKitchen();
            Assert.That(kitchen.RunsOver(Spot.Pot, 0.0005), Is.False);
            Assert.That(kitchen.RunsOver(Spot.Pot, 0.0020), Is.True);
            Assert.That(kitchen.RunsOver(Spot.Pan, 0.0020), Is.False);
        }

        /// <summary>Two equal pieces that share one state take as much from the microwaves as two that are worked out one by one.</summary>
        [Test]
        public void SharedPiecesTakeTheirPartOfTheMicrowaves()
        {
            FoodPiece cube = Shapes.Block(1, PotatoKind.AllRound, 0.020, 0.020, 0.020);
            PieceSurface surface = PieceSurface.Build(cube);
            var hull = new PieceHull(cube, surface);
            Placement left = new Placement(new Double3(-0.03, 0.02, 0), 0, 0, 0, 1), right = new Placement(new Double3(0.03, 0.02, 0), 0, 0, 0, 1);
            CookingGrid New() => new CookingGrid(cube, surface, hull);
            CookingGrid a = New(), b = New(), both = New();
            var apart = new Microwave(default, 1.0, 1.0, 1.0);
            apart.Set(true, 800.0);
            apart.Heat(new[] { new Microwave.Item(a, left), new Microwave.Item(b, right) }, 1.0, true);
            var together = new Microwave(default, 1.0, 1.0, 1.0);
            together.Set(true, 800.0);
            Assert.That(apart.IsOn);
            together.Heat(new[] { new Microwave.Item(both, left, new[] { right }) }, 1.0, true);
            Assert.That(2.0 * both.MicrowavePower, Is.EqualTo(together.Power).Within(1e-6).Percent);
            Assert.That(together.Power, Is.EqualTo(apart.Power).Within(1.0).Percent);
            TestContext.WriteLine($"apart {a.MicrowavePower:F1} + {b.MicrowavePower:F1} W, shared 2 x {both.MicrowavePower:F1} W");
        }

        [Test]
        public void SeveralPiecesReadAsOne()
        {
            var small = new PieceReading(0.010, 0.012, 50, 40, 60, default, 0.2, 0.8, 0.9, 0.1, 0.001, 1e-5);
            var large = new PieceReading(0.030, 0.030, 90, 80, 95, default, 0.6, 0.4, 0.5, 0.3, 0.0, 3e-5);
            PieceReading all = PieceReading.Of(new[] { (small, 3), (large, 1) });
            Assert.That(all.Mass, Is.EqualTo(0.060).Within(1e-12));
            Assert.That(all.RawMass, Is.EqualTo(0.066).Within(1e-12));
            Assert.That(all.Mean, Is.EqualTo(70.0).Within(1e-9));
            Assert.That(all.Coldest, Is.EqualTo(40.0));
            Assert.That(all.Hottest, Is.EqualTo(95.0));
            Assert.That(all.Oil, Is.EqualTo(0.003).Within(1e-12));
            Assert.That(all.Volume, Is.EqualTo(6e-5).Within(1e-15));
        }

        [Test]
        public void EveryExperimentCanBeSetOut()
        {
            foreach (Experiment experiment in Experiment.All)
            {
                int id = 1;
                foreach (Experiment.Item item in experiment.Items)
                {
                    List<Share> made = item.Make(id);
                    Assert.That(made, Is.Not.Empty, $"{experiment.Name}, {item.Name}");
                    id += made.Count;
                }
            }
            double[] masses = Experiment.All[0].Items.Select(item => item.Make(1).Sum(share => share.Mass)).ToArray();
            Assert.That(masses.Max() - masses.Min(), Is.LessThan(0.01 * masses.Max()));
        }
    }
}
