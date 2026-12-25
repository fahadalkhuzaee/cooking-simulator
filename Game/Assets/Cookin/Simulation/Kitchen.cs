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
        Pan,
        Oven,
        AirFryer,
        Steamer,
        Microwave,
        Bath
    }

    /// <summary>The stove, the oven, the air fryer, the steamer, the microwave, the warm bath and the air. Works out what every part of a piece's surface is touching.</summary>
    public sealed class Kitchen
    {
        /// <summary>Food this close to the pan counts as touching it. Real food sags a little into full contact.</summary>
        const double ContactGap = 0.0004;
        /// <summary>Beyond this gap the pan heats the food through moving air, not through a still layer.</summary>
        const double StillAir = 0.004;
        /// <summary>Steam in the air above hot water without a lid, against the most it could hold.</summary>
        const double SteamOverPot = 0.9;

        /// <summary>Inside sizes from the middle of the shelf, in metres.</summary>
        public const double OvenHalfWidth = 0.21, OvenHalfDepth = 0.17, OvenHeight = 0.16, FryerHalfWidth = 0.11, FryerHeight = 0.10, SteamerRadius = 0.10, MicrowaveHalfWidth = 0.15, MicrowaveHeight = 0.18, BathRadius = 0.11, BathDepth = 0.13;
        /// <summary>Water in the steamer, in m3.</summary>
        const double SteamerFilling = 0.0015;
        /// <summary>Water in the bath, in m3, and the hottest it is made for, in C.</summary>
        const double BathFilling = 0.0040, HottestBath = 95.0;

        /// <summary>Food in the bath is sealed in a bag, so it is under water but never touches it.</summary>
        public readonly Vessel Pot, Pan, Bath;
        public readonly HotBox Oven, AirFryer;
        public readonly Steamer Steamer;
        public readonly Microwave Microwave;
        readonly double room = KitchenData.RoomTemperature.Value, convection = KitchenData.AirConvection.Value;

        /// <summary>Pressure of the water vapour in the kitchen air, in Pa.</summary>
        public static double RoomVapour => KitchenData.RoomHumidity.Value * Water.SteamPressure(KitchenData.RoomTemperature.Value);

        public Kitchen(Double3 potFloor, double potRadius, double potDepth, double potFilling, Double3 panFloor, double panRadius, double panDepth, double panFilling,
            Double3 ovenShelf, Double3 fryerShelf, Double3 steamerFloor, Double3 microwaveShelf, Double3 bathFloor)
        {
            Pot = new Vessel("Pot", potFloor, potRadius, potDepth, potFilling, Contents.Water, KitchenData.PotHeat.Value, KitchenData.PotLoss.Value);
            Pan = new Vessel("Pan", panFloor, panRadius, panDepth, panFilling, Contents.Oil, KitchenData.PanHeat.Value, KitchenData.PanLoss.Value);
            Pan.Set(false, 180.0);
            Oven = HotBox.Oven(ovenShelf, OvenHalfWidth, OvenHalfDepth, OvenHeight);
            AirFryer = HotBox.AirFryer(fryerShelf, FryerHalfWidth, FryerHalfWidth, FryerHeight);
            Steamer = new Steamer(steamerFloor, SteamerRadius, SteamerFilling);
            Microwave = new Microwave(microwaveShelf, MicrowaveHalfWidth, MicrowaveHalfWidth, MicrowaveHeight);
            Bath = new Vessel("Warm bath", bathFloor, BathRadius, BathDepth, BathFilling, Contents.Water, KitchenData.PotHeat.Value, KitchenData.PotLoss.Value, HottestBath);
            Bath.Set(false, 65.0);
        }

        public Spot SpotOf(Double3 point)
        {
            if (IsIn(Pot, point)) return Spot.Pot;
            if (IsIn(Pan, point)) return Spot.Pan;
            if (Oven.Holds(point)) return Spot.Oven;
            if (AirFryer.Holds(point)) return Spot.AirFryer;
            if (Steamer.Holds(point)) return Spot.Steamer;
            if (Microwave.Holds(point)) return Spot.Microwave;
            return IsIn(Bath, point) ? Spot.Bath : Spot.Air;
        }

        /// <summary>What heats food at this spot, or null in the open air.</summary>
        public IHeater HeaterAt(Spot spot)
        {
            switch (spot)
            {
                case Spot.Pot: return Pot;
                case Spot.Pan: return Pan;
                case Spot.Oven: return Oven;
                case Spot.AirFryer: return AirFryer;
                case Spot.Steamer: return Steamer;
                case Spot.Microwave: return Microwave;
                case Spot.Bath: return Bath;
                default: return null;
            }
        }

        /// <summary>Pressure around food at this spot, in Pa.</summary>
        public double PressureAt(Spot spot) => spot == Spot.Steamer ? Steamer.Pressure : Water.NormalPressure;

        public HotBox BoxAt(Spot spot) => spot == Spot.Oven ? Oven : spot == Spot.AirFryer ? AirFryer : null;

        /// <summary>Where food can lie at this spot. Food piled any higher would be in the way of the lid, the door or the rim.</summary>
        public Room RoomAt(Spot spot)
        {
            const double heap = 0.10;
            switch (spot)
            {
                case Spot.Pot: return new Room(Pot.Floor, Pot.Radius, Pot.Radius, Pot.Depth, true);
                case Spot.Pan: return new Room(Pan.Floor, Pan.Radius, Pan.Radius, Pan.Depth, true);
                case Spot.Bath: return new Room(Bath.Floor, Bath.Radius, Bath.Radius, Bath.Depth, true);
                case Spot.Steamer: return new Room(Steamer.Shelf, SteamerRadius, SteamerRadius, Steamer.LidHeight, true);
                case Spot.Oven: return new Room(Oven.Shelf, OvenHalfWidth, OvenHalfDepth, heap, false);
                case Spot.AirFryer: return new Room(AirFryer.Shelf, FryerHalfWidth, FryerHalfWidth, FryerHeight, false);
                case Spot.Microwave: return new Room(Microwave.Shelf, MicrowaveHalfWidth, MicrowaveHalfWidth, heap, false);
                default: throw new ArgumentOutOfRangeException(nameof(spot), spot, "Only for places that heat food.");
            }
        }

        /// <summary>Whether a pot of liquid runs over once this much food, in m3, is under its surface.</summary>
        public bool RunsOver(Spot spot, double food)
        {
            if (!(HeaterAt(spot) is Vessel vessel) || vessel.IsShallow || vessel.Contents == Contents.Nothing) return false;
            return (vessel.LiquidMass / vessel.LiquidDensity + food) / (Math.PI * vessel.Radius * vessel.Radius) > vessel.Depth;
        }

        static bool IsIn(Vessel vessel, Double3 point)
        {
            double x = point.X - vessel.Floor.X, z = point.Z - vessel.Floor.Z, height = point.Y - vessel.Floor.Y;
            return height > -0.004 && height < vessel.Depth && x * x + z * z < vessel.Radius * vessel.Radius;
        }

        /// <summary>Fills in what each patch of a piece is touching.</summary>
        /// <param name="steamFlux">Steam the piece has been giving off, in kg per m2 and second. It stirs the oil.</param>
        /// <param name="potLevel">Height of the liquid in the pot above its floor, in metres.</param>
        /// <param name="width">How thick the piece is to air flowing past, in metres.</param>
        /// <param name="above">In an oven or air fryer, the share of the heat taken by food above this piece, counting half of its own.</param>
        public void Expose(IReadOnlyList<CookingGrid.Patch> patches, Placement place, double steamFlux, double potLevel, double width, double above, Exposure[] touching)
        {
            var air = Exposure.Air(room, convection, RoomVapour, room);
            Exposure liquid = PotLiquid(steamFlux);
            // Air above hot water is as warm as the water and nearly full of steam.
            double steamy = Math.Min(Pot.Temperature, Water.BoilingPoint.Value), warm = 0.5 * (room + Pot.Temperature);
            Exposure overPot = Pot.Contents == Contents.Water ? Exposure.Air(steamy, convection, SteamOverPot * Water.SteamPressure(steamy), steamy) : Exposure.Air(warm, convection, RoomVapour, warm);
            Exposure ovenAir = InBox(Oven, width, above), fryerAir = InBox(AirFryer, width, above);
            double steam = Math.Min(Steamer.Temperature, Steamer.Water.Boiling);
            Exposure inSteam = Exposure.Air(steam, convection, Steamer.Vapour, steam);
            Exposure inMicrowave = Exposure.Air(Microwave.Temperature, convection, Microwave.Vapour, Microwave.Temperature);
            var inBag = new Exposure(Bath.Temperature, KitchenData.BathTransfer.Value);
            for (int i = 0; i < touching.Length; i++)
            {
                Double3 point = place.ToKitchen(patches[i].Point);
                switch (SpotOf(point))
                {
                    case Spot.Pot:
                        bool under = Pot.Contents != Contents.Nothing && point.Y - Pot.Floor.Y < potLevel;
                        touching[i] = under ? liquid : overPot;
                        break;
                    case Spot.Pan:
                        touching[i] = OnPan(point.Y - Pan.Floor.Y, place.Turn(patches[i].Normal).Y, steamFlux);
                        break;
                    case Spot.Oven:
                        double facing = place.Turn(patches[i].Normal).Y;
                        if (facing < -0.2 && point.Y - Oven.Shelf.Y < StillAir) touching[i] = OnTray(point.Y - Oven.Shelf.Y, ovenAir);
                        else touching[i] = Oven.GrillOn ? Exposure.Air(ovenAir.Temperature, ovenAir.Convection, ovenAir.Vapour, Oven.SeenFrom(facing)) : ovenAir;
                        break;
                    case Spot.AirFryer:
                        touching[i] = fryerAir;
                        break;
                    case Spot.Steamer:
                        touching[i] = inSteam;
                        break;
                    case Spot.Microwave:
                        touching[i] = inMicrowave;
                        break;
                    case Spot.Bath:
                        touching[i] = inBag;
                        break;
                    default:
                        touching[i] = air;
                        break;
                }
            }
        }

        static Exposure InBox(HotBox box, double width, double above) => Exposure.Air(box.AirAt(above), box.AirTransfer(width), box.Vapour, box.WallsAt(above));

        /// <summary>The oven's air and walls heat the thin tray from below, and the tray heats the food.</summary>
        Exposure OnTray(double gap, Exposure air)
        {
            double kelvin = air.Walls + 273.15, shining = 4.0 * air.Emissivity * 5.670e-8 * kelvin * kelvin * kelvin;
            double still = Math.Max(gap - ContactGap, 0.0) / KitchenData.AirConductivity.Value;
            return new Exposure(air.Temperature, 1.0 / (1.0 / (air.Convection + shining) + 1.0 / KitchenData.DryContactTransfer.Value + still));
        }

        Exposure PotLiquid(double steamFlux)
        {
            if (Pot.Contents == Contents.Water)
                return new Exposure(Pot.Temperature, Pot.IsBoiling ? KitchenData.BoilingWaterTransfer.Value : KitchenData.HotWaterTransfer(Pot.Temperature));
            return Exposure.Oil(Pot.Temperature, OilTransfer(steamFlux));
        }

        static double OilTransfer(double steamFlux)
        {
            double calm = KitchenData.CalmOilTransfer.Value, share = Math.Clamp(steamFlux / KitchenData.FullBubbling.Value, 0.0, 1.0);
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
            double beside = room + warmth * (Pan.Temperature - room);
            return Exposure.Air(beside, convection, RoomVapour, beside);
        }
    }
}
