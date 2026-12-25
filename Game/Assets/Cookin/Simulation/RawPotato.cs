using System;

namespace Cookin.Simulation
{
    /// <summary>
    /// Base thermal properties of raw potato flesh. Everything else is calculated from these.
    /// The paper was opened and read on 2026-12-25, and agrees with the values quoted in the build brief.
    /// </summary>
    public static class RawPotato
    {
        const string Paper = "Yamada 1970, Nippon Nogeikagaku Kaishi 44:587-590, doi 10.1271/nogeikagaku1924.44.587";

        const double CoolCelsius = 10.0;
        const double HotCelsius = 75.0;

        public static PhysicalValue ConductivityCool =>
            new PhysicalValue(0.485, "W/(m K)", Paper, "10 C, 76% moisture", DataStatus.Literature);

        public static PhysicalValue ConductivityHot =>
            new PhysicalValue(0.556, "W/(m K)", Paper, "75 C, 76% moisture", DataStatus.Literature);

        public static PhysicalValue SpecificHeat =>
            new PhysicalValue(3390.0, "J/(kg K)", Paper, "76% moisture, from its straight-line fit", DataStatus.Literature);

        public static PhysicalValue Density =>
            new PhysicalValue(1080.0, "kg/m3", "Build brief, until the owner measures it", "raw", DataStatus.Estimated);

        public static PhysicalValue WaterFraction =>
            new PhysicalValue(0.76, "kg/kg", "Build brief, the moisture its heat values refer to", "raw", DataStatus.Estimated);

        public static PhysicalValue StartingTemperature =>
            new PhysicalValue(20.0, "C", "Assumed room temperature", "before cooking", DataStatus.Estimated);

        /// <summary>The dry matter's own share of the specific heat, per kg of dry matter.</summary>
        public static PhysicalValue DryHeat =>
            new PhysicalValue(1340.0, "J/(kg K)", Paper, "our fit to its seven points from 23 to 83% moisture, keeping the 76% value", DataStatus.Estimated);

        /// <summary>The water's share, per kg of water, in J/(kg K). Slightly less than for water on its own.</summary>
        public static double WaterHeat => (SpecificHeat.Value - (1.0 - WaterFraction.Value) * DryHeat.Value) / WaterFraction.Value;

        /// <summary>Conductivity of a wetter or drier kind of potato compared with this one (the paper's fit above 60% moisture).</summary>
        public static double ConductivityFor(double waterFraction) => (0.207 + 0.407 * waterFraction) / (0.207 + 0.407 * WaterFraction.Value);

        /// <summary>Linear between the two known temperatures and held constant outside them.</summary>
        public static double ConductivityAt(double celsius)
        {
            double t = Math.Clamp((celsius - CoolCelsius) / (HotCelsius - CoolCelsius), 0.0, 1.0);
            return ConductivityCool.Value + t * (ConductivityHot.Value - ConductivityCool.Value);
        }

        /// <summary>Thermal diffusivity in m2/s.</summary>
        public static double DiffusivityAt(double celsius)
        {
            return ConductivityAt(celsius) / (Density.Value * SpecificHeat.Value);
        }

        /// <summary>Largest stable explicit time step, in seconds, for an interior cell of the given size in metres.</summary>
        public static double StableTimeStep(double cellSize, double celsius)
        {
            return cellSize * cellSize / (6.0 * DiffusivityAt(celsius));
        }
    }
}
