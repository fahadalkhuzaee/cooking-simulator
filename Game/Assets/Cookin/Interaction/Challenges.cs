using System;
using System.Collections.Generic;
using System.Linq;
using Cookin.Simulation;
using UnityEngine;

namespace Cookin.Interaction
{
    /// <summary>Small goals, judged only from what the simulation says about the food.</summary>
    public sealed class Challenges : MonoBehaviour
    {
        public sealed class Challenge
        {
            public string Name, Goal, Progress = "";
            public bool Done;
            /// <summary>Returns whether it is met, and how far along it is in words.</summary>
            internal Func<(bool met, string progress)> Judge;
        }

        const float JudgeEvery = 0.5f;

        [SerializeField] Worktop worktop;
        [SerializeField] Cookery cookery;

        float next;

        public IReadOnlyList<Challenge> All { get; private set; }
        public event Action<Challenge> Met;

        void Awake()
        {
            All = new[]
            {
                New("Fifty grams", "Cut a piece that weighs 50 g, give or take half a gram.", FiftyGrams),
                New("Even dice", "Cut 8 pieces of 5 to 12 g. The heaviest may be at most 5% heavier than the lightest.", EvenDice),
                New("Thin peel", "Peel a whole potato until less than 5% of the outside is skin, losing at most 15% of its weight.", ThinPeel),
                New("Boiled through", "Boil a piece of at least 40 g until even its hardest spot is tender, before the whole turns very soft.", BoiledThrough),
                New("Two sizes, one finish", "Have a piece over 30 g and one under 15 g, both hot, both tender, and equally firm to within 5 points.", OneFinish),
                New("Golden chips", "Fry 6 chips, each at least 50 mm long: golden outside, tender inside.", GoldenChips),
                New("Both sides", "Pan-fry a piece at least 8 mm thick to golden all round, with a tender middle.", BothSides),
                New("Baked in its skin", "Bake a whole potato of at least 150 g, skin on, until even its coldest spot passes 92 °C.", BakedWhole),
                New("Nothing lost", "Steam a piece of at least 10 g until tender all through, with at least 97% of its raw weight left.", NothingLost),
                New("Chips without the bath", "Air-fry 6 chips, each at least 45 mm long when done: golden outside, tender inside, less than 1% oil.", AirChips)
            };
            foreach (Challenge challenge in All) challenge.Done = PlayerPrefs.GetInt(Key(challenge), 0) == 1;
        }

        static Challenge New(string name, string goal, Func<(bool, string)> judge) => new Challenge { Name = name, Goal = goal, Judge = judge };
        static string Key(Challenge challenge) => "challenge " + challenge.Name;

        public void Forget()
        {
            foreach (Challenge challenge in All)
            {
                challenge.Done = false;
                PlayerPrefs.DeleteKey(Key(challenge));
            }
        }

        void Update()
        {
            if (Time.unscaledTime < next || worktop.Busy) return;
            next = Time.unscaledTime + JudgeEvery;
            foreach (Challenge challenge in All)
            {
                (bool met, string progress) = challenge.Judge();
                challenge.Progress = progress;
                if (!met || challenge.Done) continue;
                challenge.Done = true;
                PlayerPrefs.SetInt(Key(challenge), 1);
                Met?.Invoke(challenge);
            }
        }

        IEnumerable<KitchenPiece> Food => worktop.Pieces.Where(piece => !worktop.IsInTray(piece));
        static bool IsTender(double firmness) => firmness <= Doneness.Tender;
        static bool IsGolden(double browning) => browning >= Doneness.Golden && browning < Doneness.Brown;
        static double Grams(KitchenPiece piece) => piece.Reading.Mass * 1000.0;

        (bool, string) FiftyGrams()
        {
            KitchenPiece best = Food.OrderBy(p => Math.Abs(Grams(p) - 50.0)).FirstOrDefault();
            return best ? (Math.Abs(Grams(best) - 50.0) <= 0.5, $"Closest: {Worktop.Grams(best.Reading.Mass)}") : (false, "");
        }

        (bool, string) EvenDice()
        {
            const int needed = 8;
            double[] masses = Food.Select(Grams).Where(g => g >= 5.0 && g <= 12.0).OrderBy(g => g).ToArray();
            if (masses.Length < needed) return (false, $"{masses.Length} of {needed} pieces");
            double spread = Enumerable.Range(0, masses.Length - needed + 1).Min(i => masses[i + needed - 1] / masses[i] - 1.0);
            return (spread <= 0.05, $"Best 8 differ by {100.0 * spread:F1}%");
        }

        (bool, string) ThinPeel()
        {
            KitchenPiece largest = Food.OrderByDescending(p => p.Reading.Mass).FirstOrDefault();
            if (!largest || worktop.PutInMass < 0.1) return (false, "Needs a whole potato");
            double skin = largest.Model.Surface.SkinArea / largest.Model.Surface.Area, lost = 1.0 - largest.Food.RawMass / worktop.PutInMass;
            return (skin < 0.05 && lost <= 0.15, $"Skin left {100.0 * skin:F0}%, weight lost {100.0 * lost:F1}%");
        }

        (bool, string) BoiledThrough()
        {
            KitchenPiece best = Food.Where(p => p.Cooking != null && p.Food.RawMass >= 0.040 && p.Reading.Browning < 0.03).OrderBy(p => p.Reading.Firmest).FirstOrDefault();
            if (!best) return (false, "Nothing boiled yet");
            PieceReading now = best.Reading;
            return (IsTender(now.Firmest) && now.Firmness > Doneness.Soft, $"Hardest spot {100.0 * now.Firmest:F0}% firm, average {100.0 * now.Firmness:F0}%");
        }

        (bool, string) OneFinish()
        {
            KitchenPiece[] hot = Food.Where(p => p.Cooking != null && p.Reading.Mean > 60.0 && IsTender(p.Reading.Firmness)).ToArray();
            KitchenPiece[] large = hot.Where(p => p.Food.RawMass > 0.030).ToArray(), small = hot.Where(p => p.Food.RawMass < 0.015).ToArray();
            if (large.Length == 0 || small.Length == 0) return (false, $"Hot and tender: {large.Length} large, {small.Length} small");
            double gap = large.Min(a => small.Min(b => Math.Abs(a.Reading.Firmness - b.Reading.Firmness)));
            return (gap <= 0.05, $"Firmness differs by {100.0 * gap:F0} points");
        }

        (bool, string) GoldenChips()
        {
            const int needed = 6;
            int good = Food.Count(p => p.Cooking != null && p.Model.Hull.Length >= 0.050 && IsGolden(p.Reading.Browning) && IsTender(p.Reading.Firmness));
            return (good >= needed, $"{good} of {needed} chips");
        }

        (bool, string) BakedWhole()
        {
            KitchenPiece best = Food.Where(p => cookery.HasBeenIn(p, Spot.Oven) && p.Food.RawMass >= 0.150 && p.Model.Surface.SkinArea > 0.95 * p.Model.Surface.Area)
                .OrderByDescending(p => p.Reading.Coldest).FirstOrDefault();
            return best ? (best.Reading.Coldest >= 92.0, $"Coldest spot {best.Reading.Coldest:F0} °C") : (false, "Nothing whole baked yet");
        }

        (bool, string) NothingLost()
        {
            KitchenPiece best = Food.Where(p => cookery.HasBeenIn(p, Spot.Steamer) && p.Food.RawMass >= 0.010).OrderBy(p => p.Reading.Firmest).FirstOrDefault();
            if (!best) return (false, "Nothing steamed yet");
            double left = best.Reading.Mass / best.Food.RawMass;
            return (IsTender(best.Reading.Firmest) && left >= 0.97, $"Hardest spot {100.0 * best.Reading.Firmest:F0}% firm, {100.0 * left:F0}% of its weight");
        }

        (bool, string) AirChips()
        {
            const int needed = 6;
            int good = Food.Count(p => cookery.HasBeenIn(p, Spot.AirFryer) && p.Model.Hull.Length >= 0.045 && p.Reading.Oil < 0.01 * p.Reading.Mass
                && IsGolden(p.Reading.Browning) && IsTender(p.Reading.Firmness));
            return (good >= needed, $"{good} of {needed} chips");
        }

        (bool, string) BothSides()
        {
            KitchenPiece best = Food.Where(p => cookery.HasBeenIn(p, Spot.Pan) && p.Model.Hull.Thickness >= 0.008).OrderBy(p => Math.Abs(p.Reading.Browning - 0.2)).FirstOrDefault();
            if (!best) return (false, "Nothing pan-fried yet");
            return (IsGolden(best.Reading.Browning) && IsTender(best.Reading.Firmness), $"{Doneness.Colour(best.Reading.Browning)} outside, {Doneness.Softness(best.Reading.Firmness)} inside");
        }
    }
}
