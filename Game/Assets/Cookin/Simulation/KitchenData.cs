using System;

namespace Cookin.Simulation
{
    /// <summary>The kitchen around the food: how strongly each surrounding heats or cools it, and what the stove can do. Sources are in the Science folder.</summary>
    public static class KitchenData
    {
        const string Assumed = "Assumed", Lund = "Nguyen Trong 2022, MSc thesis, Lund University (record 9089746)";
        const string Strips = "Huang 2023, doi 10.1016/j.fochx.2023.100605, Table 3";
        const string OilDensities = "Esteban 2012, Biomass Bioenergy 42:164-171, sunflower oil", OilHeat = "Zongo 2019, Adv Chem Eng Sci 9:44-64, rapeseed oil";

        public static PhysicalValue RoomTemperature => new PhysicalValue(20.0, "C", Assumed, "kitchen air", DataStatus.Estimated);
        public static PhysicalValue RoomHumidity => new PhysicalValue(0.50, "share of saturated", Assumed, "kitchen air", DataStatus.Estimated);
        /// <summary>By moving air alone. This part also carries water vapour away.</summary>
        public static PhysicalValue AirConvection => new PhysicalValue(8.0, "W/(m2 K)", "Fits Hoke 2008, Czech J Food Sci 26:199-210, less radiation", "still air, a few cm of food", DataStatus.Estimated);
        public static PhysicalValue AirRadiation => new PhysicalValue(6.0, "W/(m2 K)", "Worked out for an emissivity of 0.95", "surface at 20 to 60 C", DataStatus.Estimated);

        public static PhysicalValue BoilingWaterTransfer => new PhysicalValue(3000.0, "W/(m2 K)", Lund, "full boil; the measurement gives at least this", DataStatus.Literature);
        static readonly double[] WaterAt = { 60.0, 85.0, 90.0, 97.0, 99.0 }, WaterTransfer = { 350.0, 450.0, 625.0, 2000.0, 2500.0 };

        /// <summary>From water that is not boiling, in W/m2K. Measured at 85 to 99 C (Lund thesis above); assumed below that.</summary>
        public static double HotWaterTransfer(double celsius)
        {
            if (celsius <= WaterAt[0]) return WaterTransfer[0];
            for (int i = 1; i < WaterAt.Length; i++)
                if (celsius < WaterAt[i])
                    return WaterTransfer[i - 1] + (WaterTransfer[i] - WaterTransfer[i - 1]) * (celsius - WaterAt[i - 1]) / (WaterAt[i] - WaterAt[i - 1]);
            return WaterTransfer[WaterAt.Length - 1];
        }

        public static PhysicalValue CalmOilTransfer => new PhysicalValue(250.0, "W/(m2 K)", Strips, "170 C, first seconds; two other studies agree", DataStatus.Literature);
        /// <summary>Studies of fries and slices put the peak at 570 to 670; one of a thick cylinder says 1100.</summary>
        public static PhysicalValue BubblingOilTransfer => new PhysicalValue(650.0, "W/(m2 K)", "Costa 1999, quoted by Ziaiifar 2008, pastel-00003693, who measured 670 at 185 C", "180 C, fries, strongest bubbling", DataStatus.Literature);
        /// <summary>Steam leaving each square metre when oil bubbles that strongly.</summary>
        public static PhysicalValue FullBubbling => new PhysicalValue(0.009, "kg/(m2 s)", "Worked out from the water 8 mm fries lost in their first minute, Ziaiifar 2008, Figure 3", "170 to 185 C", DataStatus.Estimated);
        public static PhysicalValue OiledContactTransfer => new PhysicalValue(500.0, "W/(m2 K)", "Vine 2020, J Food Eng 275:109868, seen only in a search result", "potato slices on a hot plate", DataStatus.Estimated);
        public static PhysicalValue DryContactTransfer => new PhysicalValue(200.0, "W/(m2 K)", "Vine 2020, J Food Eng 275:109868, seen only in a search result", "potato slices on a hot plate", DataStatus.Estimated);

        public static PhysicalValue OilConductivity => new PhysicalValue(0.145, "W/(m K)", OilHeat, "180 C, between its measured points", DataStatus.Literature);
        public static PhysicalValue AirConductivity => new PhysicalValue(0.032, "W/(m K)", "Standard value, not opened", "air near 120 C", DataStatus.Estimated);
        public static PhysicalValue OilSpecificHeat => new PhysicalValue(2470.0, "J/(kg K)", OilHeat, "180 C, between its measured points", DataStatus.Literature);
        public static PhysicalValue OilDensityAtZero => new PhysicalValue(931.0, "kg/m3", OilDensities, "straight line, measured 10 to 140 C", DataStatus.Literature);
        public static PhysicalValue OilDensityFall => new PhysicalValue(0.64145, "kg/(m3 K)", OilDensities, "straight line, measured 10 to 140 C", DataStatus.Literature);
        public static double OilDensity(double celsius) => OilDensityAtZero.Value - OilDensityFall.Value * celsius;
        /// <summary>Above this, the oil smokes.</summary>
        public static PhysicalValue SmokePoint => new PhysicalValue(230.0, "C", "Lists for refined oils run from about 204 to 254 C", "fresh refined oil", DataStatus.Estimated);

        public static PhysicalValue BurnerPower => new PhysicalValue(2000.0, "W", Assumed, "one ring", DataStatus.Estimated);
        public static PhysicalValue BoilingPower => new PhysicalValue(900.0, "W", Assumed, "enough for a steady rolling boil", DataStatus.Estimated);
        public static PhysicalValue PotHeat => new PhysicalValue(900.0, "J/K", Assumed, "1.1 kg heat-proof glass pot", DataStatus.Estimated);
        public static PhysicalValue PanHeat => new PhysicalValue(700.0, "J/K", Assumed, "1.4 kg steel pan", DataStatus.Estimated);
        public static PhysicalValue PotLoss => new PhysicalValue(2.5, "W/K", Assumed, "pot walls and liquid surface to the room", DataStatus.Estimated);
        public static PhysicalValue PanLoss => new PhysicalValue(1.6, "W/K", Assumed, "open pan to the room", DataStatus.Estimated);
    }
}
