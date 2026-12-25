using System;

namespace Cookin.Simulation
{
    /// <summary>
    /// An oven or an air fryer: a closed box of hot air. Its walls and its air have one temperature. Steam from the food
    /// stays in the air until it leaks out.
    /// </summary>
    public sealed class HotBox : IHeater
    {
        /// <summary>Watts added for each degree below the chosen temperature.</summary>
        const double Eagerness = 400.0;
        const double Coolest = 40.0;
        /// <summary>Stefan-Boltzmann constant, in W/(m2 K4).</summary>
        const double Radiation = 5.670374e-8;
        /// <summary>Seconds for the air around the food to follow a change. Short, but long enough to keep the sums steady.</summary>
        const double Mixing = 10.0;
        /// <summary>Air is never cooled below about the temperature of wet food.</summary>
        const double CoolestExhaust = 60.0;

        public string Name { get; }
        /// <summary>Middle of the shelf that food lies on, in metres.</summary>
        public readonly Double3 Shelf;
        /// <summary>From that middle to the sides, and up to the top, in metres.</summary>
        public readonly double HalfWidth, HalfDepth, Height;
        /// <summary>True where food lies on a solid tray, false where it lies on a mesh that air blows through.</summary>
        public readonly bool HasTray;
        /// <summary>True when its fan cannot be turned off.</summary>
        public readonly bool AlwaysBlows;
        readonly double fullPower, metalHeat, loss, venting, airSpeed, airFlow, volume;

        /// <summary>In C.</summary>
        public double Temperature { get; private set; }
        /// <summary>How much the food cools the air on its way through, in C. A full basket cools it a lot.</summary>
        public double Drop { get; private set; }
        public double Target { get; private set; }
        public double HighestTarget { get; }
        public bool IsOn { get; private set; }
        public bool FanOn { get; private set; }
        /// <summary>True when the heat comes from a glowing element under the roof.</summary>
        public bool GrillOn { get; private set; }
        /// <summary>Radiated heat coming down onto the shelf from the grill, in W/m2.</summary>
        public double GrillHeat => GrillOn ? Power * KitchenData.GrillShare.Value / (4.0 * HalfWidth * HalfDepth) : 0.0;
        public double Power { get; private set; }
        /// <summary>Pressure of the water vapour in its air, in Pa.</summary>
        public double Vapour { get; private set; }
        /// <summary>Share of its air that is steam.</summary>
        public double Steam => Vapour / Water.NormalPressure;

        HotBox(string name, Double3 shelf, double halfWidth, double halfDepth, double height, bool hasTray, double volume, double highest, double usual,
            double fullPower, double metalHeat, double loss, double venting, double airSpeed, double airFlow)
        {
            Name = name;
            Shelf = shelf;
            HalfWidth = halfWidth;
            HalfDepth = halfDepth;
            Height = height;
            HasTray = hasTray;
            AlwaysBlows = !hasTray;
            this.volume = volume;
            this.fullPower = fullPower;
            this.metalHeat = metalHeat;
            this.loss = loss;
            this.venting = venting;
            this.airSpeed = airSpeed;
            this.airFlow = airFlow;
            HighestTarget = highest;
            Target = usual;
            FanOn = true;
            Temperature = KitchenData.RoomTemperature.Value;
            Vapour = Kitchen.RoomVapour;
        }

        public static HotBox Oven(Double3 shelf, double halfWidth, double halfDepth, double height) =>
            new HotBox("Oven", shelf, halfWidth, halfDepth, height, true, 0.060, 250.0, 200.0, KitchenData.OvenPower.Value, KitchenData.OvenHeat.Value,
                KitchenData.OvenLoss.Value, KitchenData.OvenVenting.Value, KitchenData.OvenAirSpeed.Value, KitchenData.OvenAirFlow.Value);

        public static HotBox AirFryer(Double3 shelf, double halfWidth, double halfDepth, double height) =>
            new HotBox("Air fryer", shelf, halfWidth, halfDepth, height, false, 0.006, 200.0, 180.0, KitchenData.FryerPower.Value, KitchenData.FryerHeat.Value,
                KitchenData.FryerLoss.Value, KitchenData.FryerVenting.Value, KitchenData.FryerAirSpeed.Value, KitchenData.FryerAirFlow.Value);

        public bool Holds(Double3 point) =>
            Math.Abs(point.X - Shelf.X) < HalfWidth && Math.Abs(point.Z - Shelf.Z) < HalfDepth && point.Y > Shelf.Y - 0.004 && point.Y < Shelf.Y + Height;

        public void Set(bool on, double target)
        {
            IsOn = on;
            Target = Math.Clamp(target, Coolest, HighestTarget);
        }

        public void SetFan(bool on) => FanOn = on || AlwaysBlows;

        /// <summary>Changes between the grill and ordinary baking. Only an oven has a grill.</summary>
        public void SetGrill(bool on) => GrillOn = on && HasTray;

        /// <summary>How hot walls all round would have to be to radiate as much onto a surface as the walls and the grill do together, in C.</summary>
        /// <param name="facing">Upward part of the direction the surface faces: 1 for the top, 0 for the sides, -1 for the underside.</param>
        public double SeenFrom(double facing)
        {
            double kelvin = Temperature + Water.KelvinAtZero, grill = GrillHeat * 0.5 * (1.0 + facing) / Radiation;
            return Math.Sqrt(Math.Sqrt(kelvin * kelvin * kelvin * kelvin + grill)) - Water.KelvinAtZero;
        }

        /// <summary>Air around one piece, in C. Hot air comes in from the top, so the food on top gets the hottest.</summary>
        /// <param name="above">Share of the heat that is taken by the food above it, counting half of its own.</param>
        public double AirAt(double above) => Temperature - Drop * above;
        /// <summary>What a piece faces: the walls of an oven, or in a basket food and metal that are only as hot as the air there.</summary>
        public double WallsAt(double above) => HasTray ? Temperature : AirAt(above);

        /// <summary>Hot air passes the food from top to bottom. For each piece, the share of the heat that is gone before the air gets to its middle.</summary>
        /// <param name="heights">Of the middle of each piece, in metres.</param>
        /// <param name="heats">What each piece takes in, in W.</param>
        public static double[] HeatAbove(double[] heights, double[] heats)
        {
            // Two pieces this far apart in height, in metres, lie one above the other. Closer ones share the same air.
            const double layer = 0.008;
            var above = new double[heights.Length];
            double all = 0.0;
            foreach (double heat in heats) all += Math.Max(heat, 0.0);
            for (int i = 0; i < above.Length; i++)
            {
                if (all > 0.0)
                    for (int j = 0; j < heights.Length; j++) above[i] += Math.Max(heats[j], 0.0) / all * Math.Clamp(0.5 + 0.5 * (heights[j] - heights[i]) / layer, 0.0, 1.0);
                else above[i] = 0.5;
            }
            return above;
        }

        /// <summary>Heat transfer by its moving air, in W/m2K, for a piece this thick.</summary>
        public double AirTransfer(double width) =>
            IsOn && FanOn ? KitchenData.MovingAirTransfer(airSpeed, width, 0.5 * (Temperature + 100.0)) : KitchenData.AirConvection.Value;

        /// <summary>Moves time forward.</summary>
        /// <param name="heatTaken">Heat that food took from it during this time, in joules.</param>
        /// <param name="steamGiven">Water that food gave to its air during this time, in kg.</param>
        public void Advance(double seconds, double heatTaken, double steamGiven)
        {
            double lost = (GrillOn && IsOn ? KitchenData.GrillLoss.Value : loss) * (Temperature - KitchenData.RoomTemperature.Value);
            Power = 0.0;
            if (IsOn)
            {
                double wanted = lost + heatTaken / seconds + Math.Min(Eagerness, metalHeat / seconds) * (Target - Temperature);
                // A grill glows at full power until the oven is too hot.
                Power = GrillOn && Temperature < Target ? fullPower : Math.Clamp(wanted, 0.0, fullPower);
            }
            Temperature += ((Power - lost) * seconds - heatTaken) / metalHeat;
            double carries = airFlow * 353.0 / (Temperature + 273.15) * Water.AirHeat.Value;
            double cooled = Math.Clamp(heatTaken / seconds / carries, 0.0, Math.Max(Temperature - CoolestExhaust, 0.0));
            Drop += (cooled - Drop) * (1.0 - Math.Exp(-seconds / Mixing));

            // Steam mixes into the air at once. The same share of it leaks out as of the air.
            double stays = Math.Exp(-venting * seconds / volume);
            double settled = Kitchen.RoomVapour + steamGiven / seconds / (venting * Water.VapourDensity(1.0, Temperature));
            Vapour = Math.Clamp(settled + (Vapour - settled) * stays, 0.0, Water.NormalPressure);
        }

        /// <summary>Puts back a saved state.</summary>
        public void Restore(double temperature, double vapour, double target, bool isOn, bool fanOn, bool grillOn = false)
        {
            Temperature = temperature;
            Vapour = vapour;
            Set(isOn, target);
            SetFan(fanOn);
            SetGrill(grillOn);
        }
    }
}
