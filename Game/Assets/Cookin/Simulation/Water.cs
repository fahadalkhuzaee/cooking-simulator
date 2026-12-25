using System;

namespace Cookin.Simulation
{
    /// <summary>Properties of water and moist air.</summary>
    public static class Water
    {
        const string Steam = "Standard steam-table value, not opened";

        public static PhysicalValue BoilingPoint => new PhysicalValue(100.0, "C", Steam, "sea-level pressure", DataStatus.Estimated);
        public static PhysicalValue SpecificHeat => new PhysicalValue(4180.0, "J/(kg K)", Steam, "20 to 100 C", DataStatus.Estimated);
        /// <summary>Heat that turns water at 100 C into steam at 100 C.</summary>
        public static PhysicalValue LatentHeat => new PhysicalValue(2257000.0, "J/kg", Steam, "100 C", DataStatus.Estimated);
        public static PhysicalValue Density => new PhysicalValue(960.0, "kg/m3", Steam, "near 100 C", DataStatus.Estimated);

        public static PhysicalValue CoolDensity => new PhysicalValue(998.0, "kg/m3", Steam, "20 C", DataStatus.Estimated);

        /// <summary>Air pressure at sea level, in Pa.</summary>
        public const double NormalPressure = 101325.0;
        const double KelvinAtZero = 273.15, VapourGasConstant = 461.5;

        /// <summary>Pressure of saturated steam in Pa. Magnus formula, good to about 0.5% from 0 to 100 C.</summary>
        public static double SteamPressure(double celsius) => 610.94 * Math.Exp(17.625 * celsius / (celsius + 243.04));

        /// <summary>Water vapour held by saturated air, in kg/m3.</summary>
        public static double SaturatedVapour(double celsius) => SteamPressure(celsius) / (VapourGasConstant * (celsius + KelvinAtZero));

        /// <summary>Latent heat below boiling, in J/kg. A straight line between the values at 0 and 100 C.</summary>
        public static double EvaporationHeat(double celsius) => 2501000.0 - 2440.0 * celsius;
    }
}
