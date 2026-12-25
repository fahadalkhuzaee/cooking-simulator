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
        /// <summary>Share of radiated heat that food takes in, and gives off.</summary>
        public static PhysicalValue FoodEmissivity => new PhysicalValue(0.95, "share", "Usual textbook value for moist food, not opened", "potato", DataStatus.Estimated);

        /// <summary>Speed of the air past the food in a home oven with its fan on.</summary>
        public static PhysicalValue OvenAirSpeed => new PhysicalValue(1.0, "m/s", "Chosen to give about 16 W/m2K, a fan-oven value seen only in a search result", "home oven", DataStatus.Estimated);
        public static PhysicalValue FryerAirSpeed => new PhysicalValue(2.85, "m/s", "Coria-Hernandez 2023, doi 10.1002/fsn3.3617", "home air fryer; Li 2025, doi 10.1016/j.foodchem.2025.143664, tested 1.8 to 5.0", DataStatus.Literature);
        /// <summary>Hot air that gets to the food each second. Food can take no more heat than this air brings.</summary>
        public static PhysicalValue OvenAirFlow => new PhysicalValue(0.030, "m3/s", Assumed, "home oven fan; so large that it hardly matters", DataStatus.Estimated);
        public static PhysicalValue FryerAirFlow => new PhysicalValue(0.0025, "m3/s", "Fitted to Dong 2022, doi 10.3389/fnut.2022.889901, Table 1", "300 g of fries, 180 to 200 C", DataStatus.Estimated);

        /// <summary>
        /// Heat transfer from air blowing past a piece, in W/m2K. Small pieces take heat faster than large ones.
        /// Whitaker's formula for flow across a cylinder, as printed in Somashekar 2020, Lund University (record 9027397).
        /// </summary>
        /// <param name="width">How thick the piece is to the air, in metres.</param>
        /// <param name="celsius">Between the temperature of the air and the food.</param>
        public static double MovingAirTransfer(double speed, double width, double celsius)
        {
            double kelvin = (celsius + 273.15) / 273.15;
            double conductivity = 0.0241 * Math.Pow(kelvin, 0.81), thickness = 1.33e-5 * Math.Pow(kelvin, 1.77);
            double flow = speed * width / thickness;
            double moving = (0.4 * Math.Sqrt(flow) + 0.06 * Math.Pow(flow, 2.0 / 3.0)) * Math.Pow(0.71, 0.4) * conductivity / width;
            return Math.Max(moving, AirConvection.Value);
        }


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
        /// <summary>Most of the space above boiling water under a lid that is steam. The rest is air.</summary>
        public static PhysicalValue SteamUnderLid => new PhysicalValue(0.95, "share", Assumed, "steamer at a steady boil", DataStatus.Estimated);

        /// <summary>Steam that leaks out past the lid and is replaced by room air. At a boil far more steam rises than this.</summary>
        public static PhysicalValue SteamerVenting => new PhysicalValue(0.0002, "m3/s", Assumed, "loose lid", DataStatus.Estimated);

        public static PhysicalValue OvenPower => new PhysicalValue(2500.0, "W", Assumed, "home electric oven", DataStatus.Estimated);
        public static PhysicalValue OvenHeat => new PhysicalValue(7000.0, "J/K", Assumed, "inner walls, tray and racks; heats to 200 C in about 10 minutes", DataStatus.Estimated);
        public static PhysicalValue OvenLoss => new PhysicalValue(3.5, "W/K", Assumed, "home electric oven", DataStatus.Estimated);
        /// <summary>Air that leaks out and is replaced by room air. It carries the steam away.</summary>
        public static PhysicalValue OvenVenting => new PhysicalValue(0.002, "m3/s", Assumed, "home oven with its door shut", DataStatus.Estimated);
        public static PhysicalValue FryerPower => new PhysicalValue(1500.0, "W", Assumed, "home air fryer", DataStatus.Estimated);
        public static PhysicalValue FryerHeat => new PhysicalValue(1300.0, "J/K", "Worked out from 3 minutes of preheating to 200 C, Coria-Hernandez 2023", "home air fryer", DataStatus.Estimated);
        public static PhysicalValue FryerLoss => new PhysicalValue(2.0, "W/K", Assumed, "home air fryer", DataStatus.Estimated);
        public static PhysicalValue FryerVenting => new PhysicalValue(0.005, "m3/s", Assumed, "home air fryer", DataStatus.Estimated);
        public static PhysicalValue MicrowavePower => new PhysicalValue(1000.0, "W", Assumed, "highest setting of a home oven, as taken in by a litre of water", DataStatus.Estimated);
        /// <summary>A little food takes in less than the full power: the share is 1 - exp(-uptake x litres).</summary>
        public static PhysicalValue MicrowaveUptake => new PhysicalValue(14.7, "1/litre", "Housova & Hoke 2002, Czech J Food Sci 20:117-124, mean of four ovens (11.8 to 17.8)", "water, 50 to 1000 ml", DataStatus.Literature);
        public static PhysicalValue MicrowaveVenting => new PhysicalValue(0.010, "m3/s", Assumed, "fan of a home microwave oven", DataStatus.Estimated);

        /// <summary>Share of the grill's power that comes down as radiated heat onto the shelf. The rest warms the walls and the air.</summary>
        public static PhysicalValue GrillShare => new PhysicalValue(0.60, "share", Assumed, "element under the roof of a home oven", DataStatus.Estimated);
        /// <summary>Most ovens grill with the door ajar, so they lose more heat.</summary>
        public static PhysicalValue GrillLoss => new PhysicalValue(9.0, "W/K", Assumed, "home electric oven with its door ajar", DataStatus.Estimated);
        /// <summary>Over the pressure of the air outside, held by the valve.</summary>
        public static PhysicalValue CookerPressure => new PhysicalValue(100000.0, "Pa", "Usual for home pressure cookers; Kawaguchi gives up to 2 kg/cm2 in all, 120 C", "home pressure cooker", DataStatus.Literature);
        /// <summary>Time for most of the pressure to leave when the valve is opened.</summary>
        public static PhysicalValue ReleaseTime => new PhysicalValue(20.0, "s", Assumed, "valve opened by hand", DataStatus.Estimated);
        /// <summary>From stirred warm water through a plastic bag.</summary>
        public static PhysicalValue BathTransfer => new PhysicalValue(150.0, "W/(m2 K)", Assumed, "food sealed in a bag in a stirred bath", DataStatus.Estimated);
        public static PhysicalValue PanLoss => new PhysicalValue(1.6, "W/K", Assumed, "open pan to the room", DataStatus.Estimated);
    }
}
