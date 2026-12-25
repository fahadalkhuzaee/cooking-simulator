using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cookin.Simulation;
using NUnit.Framework;

namespace Cookin.Tests
{
    public class CarvingTests
    {
        static Double3 RandomDirection(Random random)
        {
            while (true)
            {
                var d = new Double3(random.NextDouble() * 2 - 1, random.NextDouble() * 2 - 1, random.NextDouble() * 2 - 1);
                if (d.Length > 0.1 && d.Length < 1.0) return d.Normalized;
            }
        }

        static CutResult Peel(FoodPiece piece, Double3 direction, Double3 along, ref int id)
        {
            Double3 centre = piece.CentreOfMass, from = centre + direction * 0.08;
            Double3 side = Double3.Cross(direction, along).Normalized * 0.018;
            if (!piece.Raycast(from - side, direction * -1.0, out Double3 a, out Double3 na)) return null;
            if (!piece.Raycast(from + side, direction * -1.0, out Double3 b, out Double3 nb)) return null;
            PeelSurface blade = PeelStroke.Follow(piece, a, na, b, nb, out _);
            return blade == null ? null : Cutter.Apply(piece, blade, ref id, true);
        }

        [Test]
        public void PeelIsAThinStripWithSkinOnOneSide()
        {
            int id = 2;
            FoodPiece potato = FoodPiece.CreatePotato(1);
            CutResult cut = Peel(potato, new Double3(0, 1, 0), new Double3(0, 0, 1), ref id);
            Assert.That(cut.Succeeded, Is.True, cut.Refusal);
            Assert.That(cut.Removed.Count, Is.EqualTo(1));
            PieceSurface strip = PieceSurface.Build(cut.Removed[0]);
            double thickness = cut.Removed[0].Volume / strip.SkinArea;
            TestContext.WriteLine($"strip {cut.Removed[0].Mass * 1000:F2} g, mean thickness {thickness * 1000:F2} mm, skin {strip.SkinArea * 1e4:F1} cm2, flesh {strip.FleshArea * 1e4:F1} cm2");
            Assert.That(thickness, Is.InRange(0.0004, PeelStroke.Depth));
            Assert.That(strip.SkinArea / strip.FleshArea, Is.EqualTo(1.0).Within(0.1));
            Assert.That(cut.Kept[0].Id, Is.EqualTo(potato.Id), "a peeled potato is still the same piece");
        }

        [Test]
        public void PeelerDirectionMatchesItsShape()
        {
            var blade = new PeelSurface(new Double3(0, 0, 0), new Double3(1, 0, 0), new Double3(0, 1, 0), 0.03, 0.01, new[] { 0.0, 0.001, 0.0005, -0.001, -0.002 });
            var random = new Random(5);
            const double h = 1e-8;
            for (int i = 0; i < 500; i++)
            {
                var p = new Double3(random.NextDouble() * 0.03, random.NextDouble() * 0.012 - 0.003, random.NextDouble() * 0.022 - 0.011);
                var slope = new Double3(
                    blade.Value(p + new Double3(h, 0, 0)) - blade.Value(p - new Double3(h, 0, 0)),
                    blade.Value(p + new Double3(0, h, 0)) - blade.Value(p - new Double3(0, h, 0)),
                    blade.Value(p + new Double3(0, 0, h)) - blade.Value(p - new Double3(0, 0, h)));
                Assert.That((blade.Inward(p) - slope.Normalized).Length, Is.LessThan(1e-4), $"at {p.X}, {p.Y}, {p.Z}");
            }
        }

        [Test]
        public void TwoHundredRandomOperationsKeepEveryMeshClosedAndAllTheMass()
        {
            var random = new Random(11);
            FoodPiece potato = FoodPiece.CreatePotato(1);
            var pieces = new List<FoodPiece> { potato };
            var everyPiece = new List<FoodPiece>();
            int id = 2, done = 0, refused = 0;
            for (int i = 0; i < 200; i++)
            {
                pieces.Sort((a, b) => b.SampleCount.CompareTo(a.SampleCount));
                FoodPiece piece = pieces[random.Next(Math.Min(6, pieces.Count))];
                Double3 direction = RandomDirection(random);
                CutResult cut;
                switch (i % 3)
                {
                    case 0:
                        cut = Cutter.Apply(piece, PlaneSurface.Through(piece.CentreOfMass + direction * (random.NextDouble() * 0.006), direction), ref id);
                        break;
                    case 1:
                        piece.Raycast(piece.CentreOfMass + direction * 0.1, direction * -1.0, out Double3 hit, out _);
                        cut = Cutter.Apply(piece, new SphereSurface(hit, 0.003 + random.NextDouble() * 0.007), ref id, true);
                        break;
                    default:
                        cut = Peel(piece, direction, RandomDirection(random), ref id);
                        break;
                }
                if (cut == null || !cut.Succeeded)
                {
                    refused++;
                    continue;
                }
                done++;
                pieces.Remove(piece);
                pieces.AddRange(cut.Kept);
                pieces.AddRange(cut.Removed);
                everyPiece.AddRange(cut.Kept);
                everyPiece.AddRange(cut.Removed);
                Assert.That(pieces.Sum(p => p.SampleCount), Is.EqualTo(potato.SampleCount), $"after operation {i}");
            }

            var volumeErrors = new double[everyPiece.Count];
            var closed = new bool[everyPiece.Count];
            Parallel.For(0, everyPiece.Count, i =>
            {
                PieceSurface surface = PieceSurface.Build(everyPiece[i]);
                closed[i] = IsClosed(surface);
                if (everyPiece[i].Mass > 0.001) volumeErrors[i] = Math.Abs(surface.EnclosedVolume() / everyPiece[i].Volume - 1.0);
            });
            double worstVolume = volumeErrors.Max();
            TestContext.WriteLine($"{everyPiece.Count} meshes checked, {done} operations done, {refused} refused, {pieces.Count} pieces, worst mesh volume error {worstVolume:P2}");
            Assert.That(done, Is.GreaterThan(100));
            Assert.That(closed.All(c => c), Is.True, "a mesh has a hole");
            Assert.That(worstVolume, Is.LessThan(0.02));
        }

        [Test]
        public void SavingAndLoadingGivesTheSamePiece()
        {
            int id = 2;
            FoodPiece piece = Cutter.Apply(FoodPiece.CreatePotato(1), PlaneSurface.Through(new Double3(0.01, 0, 0), new Double3(1, 0.3, 0)), ref id).Kept[0];
            piece = Cutter.Apply(piece, new SphereSurface(new Double3(-0.01, 0.03, 0), 0.012), ref id, true).Kept[0];
            piece = Peel(piece, new Double3(0, 0, -1), new Double3(0, 1, 0), ref id).Kept[0];

            byte[] first = Save(piece);
            FoodPiece loaded;
            using (var reader = new BinaryReader(new MemoryStream(first))) loaded = PieceFile.Read(reader);
            Assert.That(Save(loaded), Is.EqualTo(first));
            Assert.That(loaded.SampleCount, Is.EqualTo(piece.SampleCount));
            Assert.That(PieceSurface.Build(loaded).Area, Is.EqualTo(PieceSurface.Build(piece).Area));
        }

        static byte[] Save(FoodPiece piece)
        {
            var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream)) PieceFile.Write(writer, piece);
            return stream.ToArray();
        }

        /// <summary>On a closed surface every directed edge is matched by one in the opposite direction.</summary>
        static bool IsClosed(PieceSurface surface)
        {
            var numbers = new Dictionary<Double3, int>();
            int[] number = surface.Positions.Select(p => numbers.TryGetValue(p, out int n) ? n : numbers[p] = numbers.Count).ToArray();
            var balance = new Dictionary<long, int>();
            foreach (int[] t in new[] { surface.SkinTriangles, surface.FleshTriangles })
            {
                for (int i = 0; i < t.Length; i++)
                {
                    int a = number[t[i]], b = number[t[i % 3 == 2 ? i - 2 : i + 1]];
                    if (a == b) continue;
                    long key = a < b ? (long)a << 32 | (uint)b : (long)b << 32 | (uint)a;
                    balance.TryGetValue(key, out int sum);
                    balance[key] = sum + (a < b ? 1 : -1);
                }
            }
            return balance.Values.All(sum => sum == 0);
        }
    }
}
