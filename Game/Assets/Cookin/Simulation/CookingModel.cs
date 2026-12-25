using System;
using System.Collections.Concurrent;

namespace Cookin.Simulation
{
    /// <summary>
    /// How potato behaves as it heats and dries. Slow formulas are worked out once into tables,
    /// because the grid asks for them millions of times a second.
    /// </summary>
    public sealed class CookingModel
    {
        internal const double HottestInTable = 300.0, TableStep = 0.25, WettestInTable = 1.0, MoistureStep = 0.002;
        const int TableSize = (int)(HottestInTable / TableStep) + 2, MoistureSize = (int)(WettestInTable / MoistureStep) + 2;

        /// <summary>The plain numbers, in a form native code can use.</summary>
        internal struct Fixed
        {
            public double ConductivityAtZero, ConductivitySlope, CrustConductivity;
            /// <summary>Heat needed to warm 1 kg of dry matter, or of water, by one degree, in J/kgK.</summary>
            public double DryHeat, WaterHeat;
            /// <summary>Heat that boils 1 kg of water away, in J/kg.</summary>
            public double LatentHeat;
            /// <summary>In C.</summary>
            public double Boiling;
            /// <summary>Water per kg of dry matter when raw.</summary>
            public double RawMoisture;
            /// <summary>Dry matter in each cubic metre of food, which stays the same because the food does not shrink.</summary>
            public double DryDensity;
            public double SoftestFirmness;
            /// <summary>Zero for test materials that only conduct heat.</summary>
            public byte Cooks;

            public double Conductivity(double celsius, double moisture)
            {
                // Conductivity falls slowly at first and quickly at the end, as in the frying slices of Sahin 1999.
                double wet = Math.Sqrt(Math.Min(Math.Max(moisture / RawMoisture, 0.0), 1.0));
                double raw = ConductivityAtZero + ConductivitySlope * Math.Min(celsius, 100.0);
                return CrustConductivity + wet * (raw - CrustConductivity);
            }
        }

        internal readonly Fixed Values;
        internal readonly double[] StarchLimit, StarchRate, FirmnessLimit, SofteningRate, BrowningRate, WaterMovement, BoilingAt, Activity;

        CookingModel(Fixed values)
        {
            values.WaterHeat = RawPotato.WaterHeat;
            values.LatentHeat = Water.LatentHeat.Value;
            values.Boiling = Water.BoilingPoint.Value;
            values.SoftestFirmness = CookingData.SoftestFirmness.Value;
            Values = values;
            StarchLimit = Tabulate(CookingData.StarchLimit);
            FirmnessLimit = Tabulate(CookingData.FirmnessLimit);
            StarchRate = Tabulate(CookingData.StarchRate);
            SofteningRate = Tabulate(CookingData.SofteningRate);
            BrowningRate = Tabulate(CookingData.BrowningRate);
            WaterMovement = Tabulate(CookingData.WaterDiffusivity);
            BoilingAt = ByMoisture(CookingData.BoilingPointAt);
            Activity = ByMoisture(CookingData.WaterActivity);
        }

        static double[] Tabulate(Func<double, double> formula)
        {
            var table = new double[TableSize];
            for (int i = 0; i < TableSize; i++) table[i] = formula(i * TableStep);
            return table;
        }

        static double[] ByMoisture(Func<double, double> formula)
        {
            var table = new double[MoistureSize];
            for (int i = 0; i < MoistureSize; i++) table[i] = formula(Math.Max(i * MoistureStep, 1e-4));
            return table;
        }

        static readonly ConcurrentDictionary<PotatoKind, CookingModel> models = new ConcurrentDictionary<PotatoKind, CookingModel>();

        public static CookingModel For(PotatoKind kind) => models.GetOrAdd(kind, Build);

        static CookingModel Build(PotatoKind kind)
        {
            // Conductivity follows a straight line through its two known temperatures.
            double cool = RawPotato.ConductivityAt(10.0), slope = (RawPotato.ConductivityAt(75.0) - cool) / 65.0;
            double water = kind.Water.Value, dry = 1.0 - water, compared = RawPotato.ConductivityFor(water);
            return new CookingModel(new Fixed
            {
                ConductivityAtZero = compared * (cool - 10.0 * slope),
                ConductivitySlope = compared * slope,
                CrustConductivity = CookingData.CrustConductivity.Value,
                DryDensity = kind.Density.Value * dry,
                RawMoisture = water / dry,
                DryHeat = RawPotato.DryHeat.Value,
                Cooks = 1
            });
        }

        /// <summary>A plain solid with fixed properties, for comparing with exact solutions.</summary>
        public static CookingModel Inert(PotatoKind kind, double conductivity, double heatPerVolume)
        {
            double water = kind.Water.Value, dry = 1.0 - water;
            return new CookingModel(new Fixed
            {
                ConductivityAtZero = conductivity,
                CrustConductivity = conductivity,
                DryDensity = kind.Density.Value * dry,
                RawMoisture = water / dry,
                DryHeat = (heatPerVolume / kind.Density.Value - water * RawPotato.WaterHeat) / dry
            });
        }
    }
}
