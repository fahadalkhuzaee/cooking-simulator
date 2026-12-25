using System;

namespace Cookin.Simulation
{
    /// <summary>
    /// Everyday words for what the simulation calculates. "Tender" follows a published taste panel; the other borders are
    /// judgement calls. These describe texture and colour only, and never say whether food is safe.
    /// </summary>
    public static class Doneness
    {
        /// <summary>
        /// Share of raw firmness left when potato counts as cooked. A panel (Kasai 1998) called it cooked once 85 to 97% of the
        /// softening was done; these are the two ends.
        /// </summary>
        public const double Tender = 0.208, Soft = 0.096;
        /// <summary>Darkening at which fries are called golden, and brown. Judgement, placed on published fry colours.</summary>
        public const double Golden = 0.10, Brown = 0.31, Burnt = 0.90;

        public static string Softness(double firmness)
        {
            if (firmness > 0.92) return "raw";
            if (firmness > 0.55) return "hard";
            if (firmness > Tender) return "firm";
            return firmness > Soft ? "tender" : "very soft";
        }

        /// <param name="browning">Darkening: lightness falls as exp(-darkening).</param>
        public static string Colour(double browning)
        {
            if (browning < 0.03) return "pale";
            if (browning < Golden) return "lightly coloured";
            if (browning < Brown) return "golden";
            if (browning < 0.55) return "brown";
            return browning < Burnt ? "dark brown" : "burnt";
        }

        /// <summary>How much of the lightness is gone, 0 to 1. Easier to read than darkening itself.</summary>
        public static double Darkness(double browning) => 1.0 - Math.Exp(-browning);
    }
}
