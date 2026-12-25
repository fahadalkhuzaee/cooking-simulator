using System;

namespace Cookin.Simulation
{
    /// <summary>A pot of water with a shelf full of holes above it and a lid on top. Food on the shelf sits in the steam.</summary>
    public sealed class Steamer : IHeater
    {
        /// <summary>The pot of water below.</summary>
        public readonly Vessel Water;
        /// <summary>Height of the shelf above the floor of the pot, and of the lid above the shelf, in metres.</summary>
        public const double ShelfHeight = 0.070, LidHeight = 0.110;

        /// <summary>Pressure of the water vapour around the food, in Pa.</summary>
        public double Vapour { get; private set; } = Kitchen.RoomVapour;
        /// <summary>Share of the air around the food that is steam.</summary>
        public double Steam => Vapour / Simulation.Water.NormalPressure;

        public string Name => Water.Name;
        public double Temperature => Water.Temperature;
        public double Target => Water.Target;
        public double HighestTarget => Water.HighestTarget;
        public bool IsOn => Water.IsOn;
        public double Power => Water.Power;
        public Double3 Shelf => Water.Floor + new Double3(0.0, ShelfHeight, 0.0);

        public Steamer(Double3 floor, double radius, double filling)
        {
            Water = new Vessel("Steamer", floor, radius, ShelfHeight, filling, Contents.Water, KitchenData.PotHeat.Value, KitchenData.PotLoss.Value);
        }

        public void Set(bool on, double target) => Water.Set(on, target);

        public bool Holds(Double3 point)
        {
            double x = point.X - Shelf.X, z = point.Z - Shelf.Z, height = point.Y - Shelf.Y;
            return height > -0.004 && height < LidHeight && x * x + z * z < Water.Radius * Water.Radius;
        }

        /// <summary>Moves time forward.</summary>
        /// <param name="steamTaken">Steam that turned to water on the food during this time, in kg.</param>
        public void Advance(double seconds, double steamTaken)
        {
            Water.Advance(seconds, 0.0);
            double hot = Water.Temperature, room = Math.PI * Water.Radius * Water.Radius * LidHeight;
            double most = KitchenData.SteamUnderLid.Value * Math.Min(Simulation.Water.SteamPressure(hot), Simulation.Water.NormalPressure);
            // Steam rises from the water until the space under the lid is full. What does not fit leaves past the lid.
            double perPascal = room * Simulation.Water.VapourDensity(1.0, hot), supply = Water.SteamRate > 0.0 ? Water.SteamRate : Rising(hot, most);
            // Cold food takes steam in proportion to what there is, so it can never take more than that.
            double taking = Math.Max(steamTaken, 0.0) / Math.Max(Vapour, 1.0), given = Math.Max(-steamTaken, 0.0);
            // Some always leaks out, so once the water stops boiling or is gone, the steam goes too.
            double leaking = KitchenData.SteamerVenting.Value * seconds * Simulation.Water.VapourDensity(1.0, hot);
            supply += leaking / seconds * Kitchen.RoomVapour;
            Vapour = Math.Clamp((Vapour * perPascal + supply * seconds + given) / (perPascal + taking + leaking), 0.0, most);
        }

        /// <summary>Vapour rising from hot water that does not boil, in kg/s.</summary>
        double Rising(double hot, double most) => Water.LiquidMass <= 0.0 ? 0.0
            : Math.PI * Water.Radius * Water.Radius * KitchenData.AirConvection.Value * Simulation.Water.VapourPerHeat * Math.Max(most - Vapour, 0.0) / Simulation.Water.NormalPressure;

        /// <summary>Puts back a saved state.</summary>
        public void Restore(double liquidMass, double temperature, double target, bool isOn, double vapour)
        {
            Water.Restore(Contents.Water, liquidMass, temperature, target, isOn);
            Vapour = vapour;
        }
    }
}
