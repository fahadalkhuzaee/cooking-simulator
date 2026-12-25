using System;
using System.Collections.Generic;
using System.Linq;

namespace Cookin.Simulation
{
    /// <summary>A piece of food and how many just like it there are.</summary>
    public readonly struct Share
    {
        public readonly FoodPiece Piece;
        public readonly int Count;

        public Share(FoodPiece piece, int count)
        {
            Piece = piece;
            Count = count;
        }

        public double Mass => Piece.Mass * Count;
    }

    /// <summary>
    /// Food of a chosen weight, ready cut. The size of a piece is that of the cut, so more weight means more pieces.
    /// The last piece, or the last two, are shorter, so that the weight comes out as asked.
    /// </summary>
    public static class Portion
    {
        /// <summary>In kg.</summary>
        public const double Most = 1.0, LightestPotato = 0.030, HeaviestPotato = 0.350;
        /// <summary>More pieces than this cannot be drawn smoothly.</summary>
        public const int MostPieces = 10000;
        /// <summary>A shorter last piece than this share of a full one is shared out over two.</summary>
        const double ShortestShare = 0.25;

        static readonly Dictionary<(PotatoKind, NamedCut), FoodPiece> known = new Dictionary<(PotatoKind, NamedCut), FoodPiece>();

        /// <summary>One full piece of a cut, taken from the middle of an ordinary potato.</summary>
        public static FoodPiece Full(PotatoKind kind, NamedCut cut)
        {
            lock (known)
            {
                if (!known.TryGetValue((kind, cut), out FoodPiece piece)) known[(kind, cut)] = piece = Preparation.Example(kind, cut);
                return piece;
            }
        }

        /// <summary>Why this much cannot be brought out, or null when it can.</summary>
        /// <param name="cut">Null for whole potatoes.</param>
        public static string WhyNot(PotatoKind kind, NamedCut cut, double kilograms)
        {
            if (!(kilograms > 0.0)) return "Choose an amount first.";
            if (kilograms > Most + 1e-9) return $"At most {Story.Grams(Most)} at a time.";
            if (cut == null) return kilograms < LightestPotato - 1e-9 ? $"The smallest potato weighs {Story.Grams(LightestPotato)}. For less, take it cut." : null;
            double one = Full(kind, cut).Mass;
            if (kilograms < one * (1.0 - 1e-6)) return $"One {cut.Piece} of this cut weighs {Story.Grams(one)}. Choose more, or a finer cut.";
            return kilograms / one > MostPieces ? $"That is more than {MostPieces} pieces. The most of this cut is {Story.Grams(MostPieces * one)}." : null;
        }

        /// <param name="nextId">Number for the first piece. Moves on past the last one used.</param>
        public static List<Share> Make(PotatoKind kind, NamedCut cut, double kilograms, ref int nextId, int seed = 0)
        {
            string refusal = WhyNot(kind, cut, kilograms);
            if (refusal != null) throw new ArgumentException(refusal);
            var shares = new List<Share>();
            if (cut == null)
            {
                int potatoes = (int)Math.Ceiling(kilograms / HeaviestPotato - 1e-9);
                shares.Add(new Share(Whole(nextId++, kind, kilograms / potatoes, seed), potatoes));
                return shares;
            }
            FoodPiece full = Full(kind, cut);
            int count = (int)Math.Floor(kilograms / full.Mass + 1e-6);
            double rest = kilograms - count * full.Mass;
            int shorter = 0;
            if (rest > 1e-5 * full.Mass)
            {
                shorter = rest < ShortestShare * full.Mass ? 2 : 1;
                if (shorter == 2)
                {
                    count--;
                    rest = 0.5 * (rest + full.Mass);
                }
            }
            if (count > 0) shares.Add(new Share(full.Renamed(nextId++), count));
            if (shorter > 0) shares.Add(new Share(Shortened(full, rest).Renamed(nextId++), shorter));
            return shares;
        }

        /// <summary>A whole potato of this weight.</summary>
        public static FoodPiece Whole(int id, PotatoKind kind, double kilograms, int seed)
        {
            double size = Math.Pow(kilograms / 0.244, 1.0 / 3.0);
            FoodPiece potato = null;
            for (int i = 0; i < 5; i++)
            {
                potato = FoodPiece.CreatePotato(id, new PotatoShape(seed, size), kind);
                if (Math.Abs(potato.Mass / kilograms - 1.0) < 2e-5) break;
                size *= Math.Pow(kilograms / potato.Mass, 1.0 / 3.0);
            }
            return potato;
        }

        /// <summary>The same piece cut shorter to this weight. The cut leans a little, so that it can take off a few samples at a time.</summary>
        static FoodPiece Shortened(FoodPiece full, double kilograms)
        {
            Double3 size = full.Bounds.HalfSize;
            Double3 across = size.X >= size.Y - 1e-9 && size.X >= size.Z - 1e-9 ? new Double3(1.0, 0.061, 0.037) : size.Y >= size.Z ? new Double3(0.061, 1.0, 0.037) : new Double3(0.061, 0.037, 1.0);
            Double3 normal = across.Normalized, middle = full.CentreOfMass;
            double low = -size.Length, high = size.Length;
            FoodPiece best = full;
            for (int i = 0; i < 26; i++)
            {
                double at = 0.5 * (low + high);
                int spare = 1;
                CutResult cut = Cutter.Apply(full, PlaneSurface.Through(middle + normal * at, normal), ref spare, true, 0.0);
                double kept = cut.Succeeded ? cut.Kept.Sum(piece => piece.Mass) : at > 0.0 ? full.Mass : 0.0;
                if (cut.Succeeded && cut.Kept.Count == 1 && Math.Abs(kept - kilograms) < Math.Abs(best.Mass - kilograms)) best = cut.Kept[0];
                if (kept > kilograms) high = at;
                else low = at;
            }
            return best;
        }

        /// <summary>
        /// Lets several pieces stand for a large number of equal ones, so that those at the bottom of a heap and those at the top
        /// can cook differently. Each stands for its neighbours.
        /// </summary>
        public static List<Share> Spread(IReadOnlyList<Share> shares, ref int nextId, int groups = 8)
        {
            var spread = new List<Share>();
            int largest = shares.Count == 0 ? 0 : shares.Max(share => share.Count);
            bool shared = false;
            foreach (Share share in shares)
            {
                // Only the largest group is shared out, so that there are never more than asked for.
                bool most = !shared && share.Count == largest;
                int parts = most ? Math.Min(share.Count, Math.Max(1, groups - (shares.Count - 1))) : 1;
                shared |= most;
                for (int i = 0, given = 0; i < parts; i++)
                {
                    int upTo = (int)((long)share.Count * (i + 1) / parts);
                    spread.Add(new Share(i == 0 ? share.Piece : share.Piece.Renamed(nextId++), upTo - given));
                    given = upTo;
                }
            }
            return spread;
        }
    }
}
