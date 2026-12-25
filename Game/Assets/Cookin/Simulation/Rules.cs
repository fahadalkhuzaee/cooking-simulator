using System.Collections.Generic;

namespace Cookin.Simulation
{
    /// <summary>Somewhere food can be.</summary>
    public enum Place
    {
        Board,
        Pot,
        Pan,
        Scale,
        Drawer,
        Oven,
        AirFryer,
        Steamer,
        Microwave,
        Bath
    }

    /// <summary>
    /// What cannot be done to food, and why. Every method gives the reason in plain words, or null when it can be done.
    /// The menus show these reasons, and nothing is done without asking here first.
    /// </summary>
    public static class Rules
    {
        /// <summary>Cuts thinner than this need food that is still firm. Our judgement.</summary>
        public const double FineCut = 0.010;
        /// <summary>Food thinner than this cannot be held and peeled. Our judgement.</summary>
        public const double ThinnestToPeel = 0.015;
        const double LeastSkin = 0.01;

        static readonly string[] Names = { "on the board", "in the pot", "in the pan", "on the scale", "in the drawer", "in the oven", "in the air fryer", "in the steamer", "in the microwave", "in the warm bath" };

        public static string Where(Place place) => Names[(int)place];

        static string NotOnTheBoard(Place where) => where == Place.Board ? null : $"It is {Where(where)}. Move it to the board first.";

        /// <param name="food">Every kind of piece in the portion.</param>
        /// <param name="scales">How much smaller than raw each is now, as a share of its length.</param>
        /// <param name="firmness">Compared with raw, 1 to 0.</param>
        public static string WhyNotCut(Place where, IReadOnlyList<FoodPiece> food, IReadOnlyList<double> scales, double firmness, NamedCut cut)
        {
            string why = NotOnTheBoard(where);
            if (why != null) return why;
            if (firmness <= Doneness.Tender && cut.Form != CutForm.Lengthwise && cut.Thickness.Value < FineCut) return "It is too soft. Cuts this fine would fall apart.";
            for (int i = 0; i < food.Count; i++)
            {
                string size = Preparation.WhyNot(food[i], scales[i], cut);
                if (size == null) return null;
                why ??= size;
            }
            return why;
        }

        /// <param name="skin">Share of the outside that is skin.</param>
        /// <param name="thickness">Of a piece, in metres.</param>
        public static string WhyNotPeel(Place where, double skin, double thickness)
        {
            string why = NotOnTheBoard(where);
            if (why != null) return why;
            if (skin < LeastSkin) return "There is no skin left on it.";
            return thickness < ThinnestToPeel ? "The pieces are too thin to peel. Peel first, then cut." : null;
        }

        /// <param name="lidShut">The steamer is locked or has pressure in it.</param>
        public static string WhyNotMove(Place from, Place to, bool lidShut)
        {
            if (from == to) return $"It is already {Where(to)}.";
            return lidShut && (from == Place.Steamer || to == Place.Steamer) ? "The lid is shut. Let the steam out first, then wait for the pressure to drop." : null;
        }

        /// <summary>For food that would not go in: no room to lie down, or the liquid would run over.</summary>
        public static string NoRoom(Place to) => $"There is no room for all of it {Where(to)}.";
        public static string Overflow(Place to) => $"The liquid would run over with this much {Where(to)}.";

        public static string WhyNotTurnOver(Place where, bool lidShut)
        {
            if (where == Place.Drawer) return "Take it out of the drawer first.";
            if (where == Place.Pot || where == Place.Bath) return "In liquid, every side gets the same heat.";
            return where == Place.Steamer && lidShut ? WhyNotMove(where, Place.Board, true) : null;
        }

        /// <param name="width">Of a piece as it lies now, in metres.</param>
        public static string WhyNotStandOn(double width, double height) => height > 1.6 * width || width > 1.6 * height ? "It is too flat to lie on that side." : null;

        public static string WhyNotDivide(int pieces) => pieces < 2 ? "It is a single piece." : null;
    }
}
