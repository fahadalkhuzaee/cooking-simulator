using System;
using System.Collections.Generic;

namespace Cookin.Simulation
{
    /// <summary>Where a piece is and how it is turned, in metres.</summary>
    public readonly struct Placement
    {
        public readonly Double3 Position;
        readonly Double3 right, up, forward;
        readonly Squeeze squeeze;

        /// <param name="x">Turn, as a unit quaternion.</param>
        /// <param name="squeeze">How far the food has shrunk.</param>
        public Placement(Double3 position, double x, double y, double z, double w, Squeeze squeeze = default)
        {
            this.squeeze = squeeze;
            Position = position;
            right = new Double3(1.0 - 2.0 * (y * y + z * z), 2.0 * (x * y + w * z), 2.0 * (x * z - w * y));
            up = new Double3(2.0 * (x * y - w * z), 1.0 - 2.0 * (x * x + z * z), 2.0 * (y * z + w * x));
            forward = new Double3(2.0 * (x * z + w * y), 2.0 * (y * z - w * x), 1.0 - 2.0 * (x * x + y * y));
        }

        public Double3 Turn(Double3 direction) => right * direction.X + up * direction.Y + forward * direction.Z;
        /// <summary>From the raw food's own coordinates to where that spot is now.</summary>
        public Double3 ToKitchen(Double3 point) => Position + Turn(squeeze.Apply(point));
    }

    public enum Spot
    {
        Air,
        Pot,
        Pan
    }

    /// <summary>The stove and the air. Works out what every part of a piece's surface is touching.</summary>
    public sealed class Kitchen
    {
        /// <summary>Food this close to the pan counts as touching it. Real food sags a little into full contact.</summary>
        const double ContactGap = 0.0004;
        /// <summary>Beyond this gap the pan heats the food through moving air, not through a still layer.</summary>
        const double StillAir = 0.004;

        public readonly Vessel Pot, Pan;
        readonly double room = KitchenData.RoomTemperature.Value, convection = KitchenData.AirConvection.Value, airTransfer, roomVapour;

        public Kitchen(Double3 potFloor, double potRadius, double potDepth, double potFilling, Double3 panFloor, double panRadius, double panDepth, double panFilling)
        {
            Pot = new Vessel("Pot", potFloor, potRadius, potDepth, potFilling, Contents.Water, KitchenData.PotHeat.Value, KitchenData.PotLoss.Value);
            Pan = new Vessel("Pan", panFloor, panRadius, panDepth, panFilling, Contents.Oil, KitchenData.PanHeat.Value, KitchenData.PanLoss.Value);
            Pan.Set(false, 180.0);
            airTransfer = convection + KitchenData.AirRadiation.Value;
            roomVapour = KitchenData.RoomHumidity.Value * Water.SaturatedVapour(room);
        }

        public Spot SpotOf(Double3 point)
        {
            if (IsIn(Pot, point)) return Spot.Pot;
            return IsIn(Pan, point) ? Spot.Pan : Spot.Air;
        }

        static bool IsIn(Vessel vessel, Double3 point)
        {
            double x = point.X - vessel.Floor.X, z = point.Z - vessel.Floor.Z, height = point.Y - vessel.Floor.Y;
            return height > -0.004 && height < vessel.Depth && x * x + z * z < vessel.Radius * vessel.Radius;
        }

        /// <summary>Fills in what each patch of a piece is touching.</summary>
        /// <param name="steamFlux">Steam the piece has been giving off, in kg per m2 and second. It stirs the oil.</param>
        /// <param name="potLevel">Height of the liquid in the pot above its floor, in metres.</param>
        public void Expose(IReadOnlyList<CookingGrid.Patch> patches, Placement place, double steamFlux, double potLevel, Exposure[] touching)
        {
            var air = new Exposure(room, airTransfer, roomVapour, convection);
            Exposure liquid = PotLiquid(steamFlux);
            // Air above a hot pot is as warm as the pot and full of steam, so nothing dries there.
            var steam = new Exposure(Math.Min(Pot.Temperature, Water.BoilingPoint.Value), airTransfer);
            for (int i = 0; i < touching.Length; i++)
            {
                Double3 point = place.ToKitchen(patches[i].Point);
                switch (SpotOf(point))
                {
                    case Spot.Pot:
                        bool under = Pot.Contents != Contents.Nothing && point.Y - Pot.Floor.Y < potLevel;
                        touching[i] = under ? liquid : Pot.Contents == Contents.Water ? steam : new Exposure(0.5 * (room + Pot.Temperature), airTransfer, roomVapour, convection);
                        break;
                    case Spot.Pan:
                        touching[i] = OnPan(point.Y - Pan.Floor.Y, place.Turn(patches[i].Normal).Y, steamFlux);
                        break;
                    default:
                        touching[i] = air;
                        break;
                }
            }
        }

        Exposure PotLiquid(double steamFlux)
        {
            if (Pot.Contents == Contents.Water)
                return new Exposure(Pot.Temperature, Pot.IsBoiling ? KitchenData.BoilingWaterTransfer.Value : KitchenData.HotWaterTransfer(Pot.Temperature));
            return Exposure.Oil(Pot.Temperature, OilTransfer(steamFlux));
        }

        static double OilTransfer(double steamFlux)
        {
            double calm = KitchenData.CalmOilTransfer.Value, share = Math.Min(steamFlux / KitchenData.FullBubbling.Value, 1.0);
            return calm + share * (KitchenData.BubblingOilTransfer.Value - calm);
        }

        /// <summary>Heat reaches the underside through the thin gap between food and pan, filled with oil or air.</summary>
        Exposure OnPan(double gap, double facing, double steamFlux)
        {
            bool oiled = Pan.Contents == Contents.Oil;
            double oilDepth = oiled ? Pan.Level() : 0.0, still = Math.Max(gap - ContactGap, 0.0);
            if (facing < -0.2 && still < StillAir)
            {
                double contact = (oiled ? KitchenData.OiledContactTransfer : KitchenData.DryContactTransfer).Value;
                double throughOil = Math.Min(still, oilDepth) / KitchenData.OilConductivity.Value;
                double throughAir = Math.Max(still - oilDepth, 0.0) / KitchenData.AirConductivity.Value;
                // Steam pushes its way out from under the food, so nothing dries into this gap below boiling.
                double transfer = 1.0 / (1.0 / contact + throughOil + throughAir);
                return oilDepth > 0.0 && gap < Math.Max(oilDepth, ContactGap) ? Exposure.Oil(Pan.Temperature, transfer) : new Exposure(Pan.Temperature, transfer);
            }
            if (gap < oilDepth) return Exposure.Oil(Pan.Temperature, OilTransfer(steamFlux));
            // The air just above a pan is warmer than the room, fading with height.
            double warmth = 0.35 * Math.Exp(-gap / 0.02);
            return new Exposure(room + warmth * (Pan.Temperature - room), airTransfer, roomVapour, convection);
        }
    }
}
