using System;

namespace Cookin.Simulation
{
    /// <summary>
    /// How potato changes as it cooks. Sources and the data these were checked against are in the Science folder.
    /// A formula that joins two sources, or bends one, is Estimated even when its parts are not.
    /// </summary>
    public static class CookingData
    {
        const double GasConstant = 8.314;
        /// <summary>Below these temperatures nothing noticeable happens, in C.</summary>
        public const double ColdestChange = 48.0, ColdestBrowning = 108.0;

        const string Slices = "Gholamibozanjani 2021, Foods 10:1679";
        const string Softening = "Matsuura 1989, doi 10.3136/nskkk1962.36.2_97, and Kasai 1998, doi 10.11428/jhej1987.49.373";
        const string Plateaus = "Kasai and Shimada 1985, doi 10.3136/nskkk1962.32.360, read off a figure";
        const string Starch = "Shiotsubo 1984, doi 10.1271/bbb1961.48.1";

        public static PhysicalValue CrustConductivity => new PhysicalValue(0.11, "W/(m K)", Slices, "fried discs, 180 C oil", DataStatus.Literature);
        public static PhysicalValue SoftestFirmness => new PhysicalValue(0.068, "share of raw", Plateaus, "99.5 C, flat plunger", DataStatus.Literature);

        public static PhysicalValue SofteningAtBoiling => new PhysicalValue(5.51e-3, "1/s", Softening, "99.5 C", DataStatus.Literature);
        public static PhysicalValue SofteningEnergy => new PhysicalValue(145000.0, "J/mol", Softening, "80 to 99.5 C, extrapolated outside", DataStatus.Literature);

        public static PhysicalValue StarchMiddle => new PhysicalValue(61.1, "C", Starch, "half of the starch swells", DataStatus.Literature);
        public static PhysicalValue StarchSteepness => new PhysicalValue(490000.0, "J/mol", Starch, "van 't Hoff", DataStatus.Literature);
        public static PhysicalValue StarchAt65 => new PhysicalValue(1.67e-2, "1/s", Starch + ", refitted to its points", "65 C, starch in water", DataStatus.Estimated);
        public static PhysicalValue StarchEnergy => new PhysicalValue(92000.0, "J/mol", Starch, "+-25 kJ/mol", DataStatus.Literature);

        /// <summary>
        /// Set so that 10 mm factory fries turn golden after about 5.84 min at 175 to 180 C, then checked against 20 colour
        /// readings from the same report at 160 to 185 C: one straight line serves them all. Thin slices of a sugary
        /// potato (Abduh 2021, doi 10.3390/foods10102307) brown four times as fast; sugar makes the difference.
        /// </summary>
        public static PhysicalValue BrowningAt150 => new PhysicalValue(2.5e-4, "1/s", "Fitted to Schuten 2004, WUR report 023, Table 3; checked against its Figure 2", "150 C surface", DataStatus.Estimated);
        public static PhysicalValue BrowningEnergy => new PhysicalValue(94850.0, "J/mol", "Sahin 2000, Eur Food Res Technol 211:165-168, abstract", "150 to 180 C oil", DataStatus.Literature);

        public static PhysicalValue WaterMovementAt50 => new PhysicalValue(4e-10, "m2/s", "Low end of Rahman & Kumar 2011 (3.9 to 8.6e-10, shrinkage included), fitted to the drying slab, see Science folder", "50 C, good to about a factor of 2", DataStatus.Estimated);
        public static PhysicalValue WaterMovementEnergy => new PhysicalValue(27000.0, "J/mol", "Blend of drying studies, see Science folder", "40 to 70 C, extrapolated above", DataStatus.Estimated);

        /// <summary>
        /// Drying food first shrinks by the volume of the water it loses. Once this little is left it is stiff, keeps its size,
        /// and further water leaves empty pores behind.
        /// </summary>
        public static PhysicalValue StiffAt => new PhysicalValue(0.45, "share of raw water", "Fitted to the size and pores of fried slices, Zheng 2020; air drying stiffens later (Nowak 1998, 0.1), see Science folder", "studies disagree widely", DataStatus.Estimated);
        /// <summary>Oil that stays on the food when it is lifted out.</summary>
        public static PhysicalValue ClingingOil => new PhysicalValue(0.07, "kg/m2", "Fitted to the typical total of six frying studies, see Science folder", "fries and slices, 150 to 190 C", DataStatus.Estimated);
        /// <summary>
        /// Water that gets out through potato skin. Hundreds of times less than from cut flesh. Boiling water under the skin
        /// still escapes freely, as from a potato that was pricked or has split.
        /// </summary>
        public static PhysicalValue SkinLeak => new PhysicalValue(2.8e-10, "kg/(m2 s Pa)", "Worked out from a storage figure of 25 ng/(kg s Pa) for whole potatoes, from memory, not opened", "raw, mature skin", DataStatus.Estimated);
        /// <summary>Water that stays on food when steam turns to water on it. More than this runs off.</summary>
        public static PhysicalValue ClingingWater => new PhysicalValue(0.085, "kg/m2", "Worked out from Yamada 2002, doi 10.11428/jhej1987.53.331, Figure 5: 1.5% gained by a 40 g disc of 70.65 cm2", "potato after 5 minutes in steam at 100 C", DataStatus.Literature);
        /// <summary>Steam streaming out keeps most oil out of the pores while food fries.</summary>
        public static PhysicalValue PoresFilledWhileFrying => new PhysicalValue(0.07, "share of pores", "Fitted to the oil taken in while frying, Jia 2017 (37% of the total), and to METU 2015", "food in hot oil", DataStatus.Estimated);

        /// <summary>
        /// Share of the pores that oil can fill. Steam holds them open until it cools and turns back to water, and the
        /// near-vacuum that leaves behind draws in whatever is on the outside.
        /// </summary>
        public static double PoresOpenToOil(double celsius)
        {
            double always = PoresFilledWhileFrying.Value;
            return always + (1.0 - always) * Math.Max(0.0, 1.0 - Water.SteamPressure(Math.Min(celsius, 100.0)) / Water.SteamPressure(100.0));
        }

        static double Arrhenius(PhysicalValue rate, double at, PhysicalValue energy, double celsius) =>
            rate.Value * Math.Exp(-energy.Value / GasConstant * (1.0 / (celsius + 273.15) - 1.0 / (at + 273.15)));

        /// <summary>Share of the starch that swells in the end if kept at this temperature.</summary>
        public static double StarchLimit(double celsius) =>
            1.0 / (1.0 + Math.Exp(-StarchSteepness.Value / GasConstant * (1.0 / (StarchMiddle.Value + 273.15) - 1.0 / (celsius + 273.15))));

        public static double StarchRate(double celsius) => Arrhenius(StarchAt65, 65.0, StarchEnergy, Math.Min(celsius, 110.0));
        public static double SofteningRate(double celsius) => Arrhenius(SofteningAtBoiling, 99.5, SofteningEnergy, Math.Min(celsius, 115.0));

        static readonly double[] PlateauAt = { 65.0, 70.0, 75.0, 80.0, 85.0, 90.0, 95.0, 99.5 };
        static readonly double[] Plateau = { 1.0, 0.96, 0.61, 0.26, 0.195, 0.114, 0.077, 0.068 };

        /// <summary>Potato kept below boiling stops softening at a firmness that depends on the temperature, however long it waits.</summary>
        public static double FirmnessLimit(double celsius)
        {
            if (celsius <= PlateauAt[0]) return Plateau[0];
            for (int i = 1; i < Plateau.Length; i++)
                if (celsius < PlateauAt[i])
                    return Plateau[i - 1] + (Plateau[i] - Plateau[i - 1]) * (celsius - PlateauAt[i - 1]) / (PlateauAt[i] - PlateauAt[i - 1]);
            return Plateau[Plateau.Length - 1];
        }

        /// <summary>
        /// Darkening of a surface at this temperature. Lightness falls as exp(-darkening). Browning needs a dry surface, and a
        /// surface in its own steam is only dry once it is well above 100 C, so dryness follows from the temperature.
        /// </summary>
        public static double BrowningRate(double celsius)
        {
            double activity = Water.NormalPressure / Water.SteamPressure(celsius);
            double dry = Math.Clamp((0.75 - activity) / (0.75 - 0.45), 0.0, 1.0);
            return dry * dry * (3.0 - 2.0 * dry) * Arrhenius(BrowningAt150, 150.0, BrowningEnergy, Math.Min(celsius, 260.0));
        }

        public static double WaterDiffusivity(double celsius) => Arrhenius(WaterMovementAt50, 50.0, WaterMovementEnergy, Math.Min(celsius, 150.0));

        /// <summary>
        /// How strongly moist food pushes out water, compared with pure water. Moisture is kg water per kg dry matter.
        /// Estimated: a common curve shape, placed so that half is reached at about twice the published single layer of 0.04 to 0.06.
        /// </summary>
        public static double WaterActivity(double moisture)
        {
            if (moisture <= 0.0) return 0.0;
            double power = Math.Pow(moisture / 0.10, 1.0 / 0.40);
            return power / (1.0 + power);
        }

        /// <summary>Temperature at which vapour from the food reaches normal air pressure (Clausius-Clapeyron).</summary>
        public static double BoilingPointAt(double moisture)
        {
            double kelvin = Water.LatentHeat.Value * 0.018015 / GasConstant;
            double lift = -Math.Log(WaterActivity(moisture)) / kelvin;
            return Math.Min(1.0 / (1.0 / 373.15 - lift) - 273.15, 260.0);
        }
    }
}
