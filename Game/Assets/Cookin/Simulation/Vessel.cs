using System;

namespace Cookin.Simulation
{
    public enum Contents
    {
        Nothing,
        Water,
        Oil
    }

    /// <summary>
    /// A pot or pan on its own ring. It has one temperature throughout. The ring holds the chosen temperature the way an
    /// induction hob with a sensor does, but only within its power, so cold food really does cool the pot down.
    /// </summary>
    public sealed class Vessel : IHeater
    {
        /// <summary>Watts added for each degree below the chosen temperature.</summary>
        const double Eagerness = 400.0;

        public string Name { get; }
        /// <summary>Middle of the inside floor, in metres.</summary>
        public readonly Double3 Floor;
        public readonly double Radius, Depth;
        /// <summary>How much liquid it is filled with, in m3.</summary>
        public readonly double Filling;
        readonly double metalHeat, loss, hottestWater;

        public Contents Contents { get; private set; }
        /// <summary>In kg.</summary>
        public double LiquidMass { get; private set; }
        /// <summary>In C.</summary>
        public double Temperature { get; private set; }
        /// <summary>Temperature at which its water boils, in C. Higher when it is shut under pressure.</summary>
        public double Boiling { get; internal set; } = Water.BoilingPoint.Value;
        /// <summary>Chosen temperature in C.</summary>
        public double Target { get; private set; }
        public bool IsOn { get; private set; }
        /// <summary>What the ring is giving right now, in W.</summary>
        public double Power { get; private set; }
        /// <summary>Water boiling away right now, in kg/s.</summary>
        public double SteamRate { get; private set; }

        public Vessel(string name, Double3 floor, double radius, double depth, double filling, Contents contents, double metalHeat, double loss, double hottestWater = double.MaxValue)
        {
            this.hottestWater = hottestWater;
            Name = name;
            Floor = floor;
            Radius = radius;
            Depth = depth;
            Filling = filling;
            this.metalHeat = metalHeat;
            this.loss = loss;
            Fill(contents, KitchenData.RoomTemperature.Value);
        }

        public bool IsShallow => Depth < 0.06;
        public double LiquidDensity => Contents == Contents.Water ? Water.Density.Value : KitchenData.OilDensity(Temperature);
        double LiquidHeat => Contents == Contents.Water ? Water.SpecificHeat.Value : KitchenData.OilSpecificHeat.Value;
        double HeatCapacity => metalHeat + LiquidMass * LiquidHeat;
        public bool IsBoiling => Contents == Contents.Water && LiquidMass > 0.0 && Temperature >= Boiling - 0.2 && SteamRate > 1e-5;
        public double HighestTarget => Contents == Contents.Water ? Math.Min(Boiling, hottestWater) : IsShallow ? 260.0 : 200.0;
        public bool IsSmoking => Contents == Contents.Oil && Temperature > KitchenData.SmokePoint.Value;

        /// <summary>Height of the liquid above the floor, in metres.</summary>
        /// <param name="sunk">Volume of food under the surface, which pushes the liquid up.</param>
        public double Level(double sunk = 0.0) => Math.Min((LiquidMass / LiquidDensity + sunk) / (Math.PI * Radius * Radius), Depth);

        /// <summary>Empties it and fills it again.</summary>
        public void Fill(Contents contents, double celsius)
        {
            if (contents != Contents || Target == 0.0) Target = contents == Contents.Water ? 100.0 : 180.0;
            Contents = contents;
            Temperature = celsius;
            LiquidMass = contents == Contents.Nothing ? 0.0 : Filling * LiquidDensity;
            Target = Math.Min(Target, HighestTarget);
            SteamRate = 0.0;
        }

        public void Set(bool on, double target)
        {
            IsOn = on;
            Target = Math.Clamp(target, 40.0, HighestTarget);
        }

        /// <summary>Moves time forward.</summary>
        /// <param name="heatTaken">Heat that food took out of it during this time, in joules.</param>
        public void Advance(double seconds, double heatTaken)
        {
            bool boils = Contents == Contents.Water && LiquidMass > 0.0;
            double boiling = Boiling, full = KitchenData.BurnerPower.Value;
            double lost = loss * (Temperature - KitchenData.RoomTemperature.Value), capacity = HeatCapacity;
            Power = 0.0;
            if (IsOn)
            {
                // Never add more in one go than would reach the chosen temperature.
                double wanted = lost + heatTaken / seconds + Math.Min(Eagerness, capacity / seconds) * (Target - Temperature);
                if (boils && Target >= boiling) wanted = Math.Max(wanted, lost + heatTaken / seconds + KitchenData.BoilingPower.Value);
                if (boils && Target >= boiling && Temperature < boiling - 0.5) wanted = full;
                Power = Math.Clamp(wanted, 0.0, full);
            }

            Temperature += ((Power - lost) * seconds - heatTaken) / capacity;
            SteamRate = 0.0;
            if (!boils || Temperature <= boiling) return;
            double steam = Math.Min((Temperature - boiling) * capacity / Water.LatentHeat.Value, LiquidMass);
            Temperature -= steam * Water.LatentHeat.Value / capacity;
            LiquidMass -= steam;
            SteamRate = steam / seconds;
        }

        /// <summary>Food leaving the oil takes some along; food going back in returns what still clings to it.</summary>
        /// <param name="kilograms">Negative when it returns.</param>
        public void GiveOil(double kilograms)
        {
            if (Contents == Contents.Oil) LiquidMass = Math.Max(LiquidMass - kilograms, 0.0);
        }

        /// <summary>Puts back a saved state.</summary>
        public void Restore(Contents contents, double liquidMass, double temperature, double target, bool isOn)
        {
            Contents = contents;
            LiquidMass = liquidMass;
            Temperature = temperature;
            Set(isOn, target);
        }
    }
}
