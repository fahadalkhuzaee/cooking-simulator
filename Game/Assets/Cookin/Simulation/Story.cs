using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Cookin.Simulation
{
    /// <summary>One piece as it was at some moment. Sizes in metres, mass in kg.</summary>
    public struct PieceNote
    {
        public int Id;
        public double Mass, Length, Width, Thickness;
        /// <summary>Part of the mass that is cooking oil.</summary>
        public double Oil;
        /// <summary>How many pieces just like it there were.</summary>
        public int Count;
    }

    public enum StepKind
    {
        Start,
        Peel,
        Scoop,
        Cut,
        Heat
    }

    /// <summary>One thing the cook did.</summary>
    public sealed class Step
    {
        public int Number;
        public StepKind Kind;
        /// <summary>Seconds on the kitchen clock. End matters only for heating.</summary>
        public double Start, End;
        /// <summary>The instruction in words, where the numbers alone would not tell.</summary>
        public string Text;
        /// <summary>What came off, in kg.</summary>
        public double Removed;
        /// <summary>After cutting: the pieces there now. When heating: the one piece, as it went in.</summary>
        public PieceNote[] Pieces = Array.Empty<PieceNote>();
        public Spot Spot;
        public Contents Contents;
        /// <summary>The grill was on, or the lid was locked and there was pressure under it.</summary>
        public bool Special;
        /// <summary>Temperature of the pot or pan as the piece went in, and on average, in C. For a microwave oven, its power in W.</summary>
        public double MediumAtStart, Medium;
        /// <summary>The piece as it came out.</summary>
        public PieceReading After;

        public Step Copy() => (Step)MemberwiseClone();
    }

    /// <summary>Everything the cook did, in order, and the recipe that repeats it.</summary>
    public sealed class Story
    {
        const double SameTime = 45.0;

        readonly List<Step> steps = new List<Step>();
        int next = 1;

        public IReadOnlyList<Step> Steps => steps;

        /// <returns>A number that can take the step back.</returns>
        public int Add(Step step)
        {
            step.Number = next++;
            steps.Add(step);
            return step.Number;
        }

        public Story Copy()
        {
            var copy = new Story { next = next };
            copy.steps.AddRange(steps);
            return copy;
        }

        /// <summary>Forgets a step, and any heating of the pieces it made.</summary>
        public void TakeBack(int number, ICollection<int> madePieces)
        {
            steps.RemoveAll(s => s.Number == number || s.Number > number && s.Kind == StepKind.Heat && madePieces.Contains(s.Pieces[0].Id));
        }

        public void Write(BinaryWriter w)
        {
            w.Write(next);
            w.Write(steps.Count);
            foreach (Step step in steps)
            {
                w.Write(step.Number);
                w.Write((byte)step.Kind);
                w.Write(step.Start);
                w.Write(step.End);
                w.Write(step.Text ?? "");
                w.Write(step.Removed);
                w.Write(step.Pieces.Length);
                foreach (PieceNote piece in step.Pieces)
                {
                    w.Write(piece.Id);
                    foreach (double value in new[] { piece.Mass, piece.Length, piece.Width, piece.Thickness, piece.Oil }) w.Write(value);
                    w.Write(piece.Count);
                }
                w.Write((byte)step.Spot);
                w.Write((byte)step.Contents);
                w.Write(step.Special);
                w.Write(step.MediumAtStart);
                w.Write(step.Medium);
                PieceReading a = step.After;
                foreach (double value in new[] { a.Mass, a.RawMass, a.Mean, a.Coldest, a.Hottest, a.Starch, a.Firmness, a.Firmest, a.Browning, a.Oil, a.Volume }) w.Write(value);
            }
        }

        /// <param name="withOil">False for files made before food could take up oil.</param>
        /// <param name="withSpecial">False for files made before there was a grill or a pressure lid.</param>
        /// <param name="withCount">False for files made before several pieces could share one state.</param>
        public static Story Read(BinaryReader r, bool withOil = true, bool withSpecial = true, bool withCount = true)
        {
            var story = new Story { next = r.ReadInt32() };
            for (int left = r.ReadInt32(); left > 0; left--)
            {
                var step = new Step { Number = r.ReadInt32(), Kind = (StepKind)r.ReadByte(), Start = r.ReadDouble(), End = r.ReadDouble(), Text = r.ReadString(), Removed = r.ReadDouble() };
                step.Pieces = new PieceNote[r.ReadInt32()];
                for (int i = 0; i < step.Pieces.Length; i++)
                    step.Pieces[i] = new PieceNote { Id = r.ReadInt32(), Mass = r.ReadDouble(), Length = r.ReadDouble(), Width = r.ReadDouble(), Thickness = r.ReadDouble(), Oil = withOil ? r.ReadDouble() : 0.0, Count = withCount ? r.ReadInt32() : 1 };
                step.Spot = (Spot)r.ReadByte();
                step.Contents = (Contents)r.ReadByte();
                step.Special = withSpecial && r.ReadBoolean();
                step.MediumAtStart = r.ReadDouble();
                step.Medium = r.ReadDouble();
                step.After = new PieceReading(r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), default,
                    r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), withOil ? r.ReadDouble() : 0.0, withOil ? r.ReadDouble() : 0.0);
                story.steps.Add(step);
            }
            return story;
        }

        /// <summary>The recipe in plain words. Empty when nothing has been done yet.</summary>
        public string Recipe()
        {
            var lines = new List<string>();
            List<Step> ordered = steps.OrderBy(s => s.Start).ToList();
            for (int i = 0; i < ordered.Count;)
            {
                Step step = ordered[i];
                if (step.Kind == StepKind.Start || !string.IsNullOrEmpty(step.Text))
                {
                    lines.Add(step.Text);
                    i++;
                    continue;
                }
                // Several strokes in a row are one instruction.
                int end = i + 1;
                while (end < ordered.Count && ordered[end].Kind == step.Kind && string.IsNullOrEmpty(ordered[end].Text) && (step.Kind != StepKind.Heat || Alike(step, ordered[end]))) end++;
                List<Step> together = ordered.GetRange(i, end - i);
                lines.Add(step.Kind == StepKind.Heat ? Heating(together) : Handwork(together));
                i = end;
            }

            if (lines.Count == 0) return "";
            var text = new StringBuilder();
            text.AppendLine(Title()).AppendLine();
            for (int i = 0; i < lines.Count; i++) text.AppendLine($"{i + 1}. {lines[i]}");
            string result = Result();
            if (result != null) text.AppendLine().AppendLine(result);
            return text.ToString();
        }

        static bool Alike(Step a, Step b) =>
            a.Spot == b.Spot && a.Special == b.Special && a.Contents == b.Contents && Math.Abs(a.Start - b.Start) < SameTime && Math.Abs(a.End - b.End) < SameTime;

        string Title()
        {
            var ways = new List<string>();
            foreach (Step step in steps.Where(s => s.Kind == StepKind.Heat).OrderBy(s => s.Start))
            {
                string way = Way(step);
                if (!ways.Contains(way)) ways.Add(way);
            }
            if (ways.Count == 0) return "Prepared potato";
            string all = string.Join(", then ", ways);
            return char.ToUpperInvariant(all[0]) + all.Substring(1) + " potato";
        }

        static string Way(Step step)
        {
            if (step.Spot == Spot.Oven) return step.Special ? "grilled" : "oven-baked";
            if (step.Spot == Spot.Microwave) return "microwaved";
            if (step.Spot == Spot.Bath) return "slow-cooked in a bag";
            if (step.Spot == Spot.AirFryer) return "air-fried";
            if (step.Spot == Spot.Steamer) return step.Special ? "pressure-cooked" : "steamed";
            if (step.Spot == Spot.Pan) return step.Contents == Contents.Oil ? "pan-fried" : "dry-pan roasted";
            if (step.Contents == Contents.Oil) return "deep-fried";
            return step.Medium >= 97.0 ? "boiled" : "poached";
        }

        static string Handwork(List<Step> strokes)
        {
            Step last = strokes[strokes.Count - 1];
            double removed = strokes.Sum(s => s.Removed);
            if (last.Kind == StepKind.Peel) return $"Peel off {Count(strokes.Count, "strip")}, {Grams(removed)} in all.";
            if (last.Kind == StepKind.Scoop) return $"Scoop out {Grams(removed)} with a round scoop, in {Count(strokes.Count, "scoop")}.";

            PieceNote[] pieces = last.Pieces.OrderBy(p => p.Mass).ToArray();
            if (pieces.Length == 0) return $"Make {Count(strokes.Count, "cut")}.";
            PieceNote middle = pieces[pieces.Length / 2];
            double lightest = pieces[0].Mass, heaviest = pieces[pieces.Length - 1].Mass;
            string sizes = heaviest < 1.15 * lightest
                ? $"about {Grams(middle.Mass)} each"
                : $"mostly about {Grams(middle.Mass)}, from {Grams(lightest)} to {Grams(heaviest)}";
            return $"Cut into {Count(pieces.Length, "piece")}, {sizes}. A typical piece is {Size(middle)}.";
        }

        static string Heating(List<Step> pieces)
        {
            Step first = pieces[0];
            double before = pieces.Sum(s => Many(s) * s.Pieces[0].Mass), after = pieces.Sum(s => Many(s) * s.After.Mass);
            double minutes = pieces.Average(s => s.End - s.Start), medium = pieces.Average(s => s.Medium);
            string where;
            if (first.Spot == Spot.Oven) where = first.Special ? "under the grill" : "in the oven";
            else if (first.Spot == Spot.Microwave) where = "in the microwave";
            else if (first.Spot == Spot.Bath) where = "sealed in a bag in the warm bath";
            else if (first.Spot == Spot.AirFryer) where = "in the air fryer";
            else if (first.Spot == Spot.Steamer) where = first.Special ? "in the pressure cooker" : "in the steamer";
            else if (first.Spot == Spot.Pan) where = first.Contents == Contents.Oil ? "in an oiled pan" : "in a dry pan";
            else where = first.Contents == Contents.Oil ? "in deep oil" : "in water";
            string start = first.Spot == Spot.Microwave ? $"at {medium:F0} W" : first.MediumAtStart < medium - 15.0 ? $"starting at {first.MediumAtStart:F0} °C and averaging {medium:F0} °C" : $"at {medium:F0} °C";
            string text = $"Cook {Count(pieces.Sum(Many), "piece")} ({Grams(before)}) {where} {start} for {Duration(minutes)}.";
            double oil = pieces.Sum(s => Many(s) * (s.After.Oil - s.Pieces[0].Oil)), steam = before - after + oil;
            text += $" The coldest point reaches {pieces.Min(s => s.After.Coldest):F0} °C";
            text += steam > 0.02 * before ? $" and {Grams(steam)} of water leaves as steam." : ".";
            if (oil > 0.002 * before) text += $" {Grams(oil)} of oil comes out with {(pieces.Sum(Many) == 1 ? "it" : "them")}.";
            return text;
        }

        string Result()
        {
            // The last time each cooked piece came off the heat.
            List<Step> cooked = steps.Where(s => s.Kind == StepKind.Heat).GroupBy(s => s.Pieces[0].Id).Select(g => g.OrderBy(s => s.End).Last()).ToList();
            if (cooked.Count == 0) return null;
            double mass = cooked.Sum(s => Many(s) * s.After.Mass);
            double firmness = cooked.Sum(s => Many(s) * s.After.Firmness * s.After.Mass) / mass, browning = cooked.Sum(s => Many(s) * s.After.Browning * s.After.Mass) / mass;
            double oil = cooked.Sum(s => Many(s) * s.After.Oil);
            string fat = oil > 0.002 * mass ? $", {Grams(oil)} of it oil" : "";
            return $"You get {Grams(mass)} of potato{fat}: {Doneness.Softness(firmness)}, {Doneness.Colour(browning)}.";
        }

        /// <summary>How many pieces a heating step is about.</summary>
        static int Many(Step step) => Math.Max(step.Pieces[0].Count, 1);

        public static string Count(int number, string thing) => $"{number.ToString(CultureInfo.InvariantCulture)} {(number == 1 ? thing : thing == "half" ? "halves" : thing.EndsWith("potato") ? thing + "es" : thing + "s")}";
        public static string Grams(double kilograms) => (kilograms * 1000.0).ToString(kilograms < 0.010 ? "F1" : "F0", CultureInfo.InvariantCulture) + " g";
        static string Size(PieceNote p) => string.Format(CultureInfo.InvariantCulture, "{0:F0} × {1:F0} × {2:F0} mm", p.Length * 1000.0, p.Width * 1000.0, p.Thickness * 1000.0);

        public static string Duration(double seconds)
        {
            int whole = (int)Math.Round(seconds / 5.0) * 5;
            if (whole < 60) return $"{whole} s";
            if (whole < 600 && whole % 60 != 0) return $"{whole / 60} min {whole % 60} s";
            return $"{Math.Round(whole / 60.0):F0} min";
        }
    }
}
