using System;
using System.Collections.Generic;

namespace Cookin.Simulation
{
    /// <summary>
    /// A microwave oven. Its waves come from all sides, go in through the surface, fade as the food soaks them up, and
    /// bounce back from the far side. Food behind other food gets less. Checked against the exact answer for balls, see Science folder.
    /// </summary>
    public sealed class Microwave : IHeater
    {
        /// <summary>Food dries and moves slowly compared with this many seconds, so where the heat goes is worked out this often.</summary>
        const double Refresh = 10.0;
        const int Rays = 24, MostBlobs = 600;
        const double Lowest = 100.0;

        /// <summary>One piece inside, or several just like it that share their state.</summary>
        public sealed class Item
        {
            public readonly CookingGrid Grid;
            /// <summary>Where the piece lies that stands for all of them.</summary>
            public readonly Placement Place;
            /// <summary>Where the others lie.</summary>
            public readonly Placement[] Others;
            internal double[] Light;
            public Item(CookingGrid grid, Placement place, Placement[] others = null)
            {
                Grid = grid;
                Place = place;
                Others = others ?? Array.Empty<Placement>();
            }
        }

        /// <summary>Middle of the glass plate that food lies on, in metres.</summary>
        public readonly Double3 Shelf;
        public readonly double HalfWidth, HalfDepth, Height;
        double untilRefresh;

        public string Name => "Microwave";
        /// <summary>Of the air inside, in C. The waves heat the food and not the air.</summary>
        public double Temperature { get; private set; } = KitchenData.RoomTemperature.Value;
        /// <summary>Chosen power, in W. This is what a litre of water would take in, not what the oven takes from the wall.</summary>
        public double Target { get; private set; } = 800.0;
        public double HighestTarget => KitchenData.MicrowavePower.Value;
        public bool IsOn { get; private set; }
        /// <summary>What the food is taking in, in W. A small amount of food cannot take it all.</summary>
        public double Power { get; private set; }
        /// <summary>Pressure of the water vapour in its air, in Pa.</summary>
        public double Vapour { get; private set; } = Kitchen.RoomVapour;

        public Microwave(Double3 shelf, double halfWidth, double halfDepth, double height)
        {
            Shelf = shelf;
            HalfWidth = halfWidth;
            HalfDepth = halfDepth;
            Height = height;
        }

        public bool Holds(Double3 point) =>
            Math.Abs(point.X - Shelf.X) < HalfWidth && Math.Abs(point.Z - Shelf.Z) < HalfDepth && point.Y > Shelf.Y - 0.004 && point.Y < Shelf.Y + Height;

        public void Set(bool on, double target)
        {
            IsOn = on;
            Target = Math.Clamp(target, Lowest, HighestTarget);
        }

        /// <summary>Shares the waves out over the food before it is moved forward in time.</summary>
        /// <param name="changed">True when food was put in, taken out or moved.</param>
        public void Heat(Item[] food, double seconds, bool changed)
        {
            Power = 0.0;
            if (!IsOn || food.Length == 0)
            {
                foreach (Item item in food) item.Grid.TakeMicrowaves(0.0);
                untilRefresh = 0.0;
                return;
            }
            untilRefresh -= seconds;
            if (changed || untilRefresh <= 0.0)
            {
                if (changed || Array.Exists(food, item => item.Light == null)) Illuminate(food);
                Workers.ForEach(food, item => item.Grid.SoakUp(item.Light));
                untilRefresh = Refresh;
            }
            double soaked = 0.0, litres = 0.0;
            foreach (Item item in food)
            {
                soaked += item.Grid.Soaked * (1 + item.Others.Length);
                litres += 1000.0 * item.Grid.WetVolume * (1 + item.Others.Length);
            }
            if (soaked <= 0.0) return;
            Power = Target * (1.0 - Math.Exp(-KitchenData.MicrowaveUptake.Value * litres));
            foreach (Item item in food) item.Grid.TakeMicrowaves(Power / soaked);
        }

        /// <summary>
        /// Works out how much of the waves gets to each part of each surface past the other pieces. The waves are 12 cm long,
        /// so they do not bounce along through the narrow gaps between pieces.
        /// </summary>
        static void Illuminate(Item[] food)
        {
            // The first ones are the pieces that stand for the rest. Past a certain number, one large blob takes the place of several small ones.
            var blobs = new List<Blob>();
            foreach (Item item in food) blobs.Add(new Blob(item.Grid, item.Place, 1));
            int others = 0;
            foreach (Item item in food) others += item.Others.Length;
            int together = 1 + others / MostBlobs;
            foreach (Item item in food)
                for (int i = 0; i < item.Others.Length; i += together) blobs.Add(new Blob(item.Grid, item.Others[i], Math.Min(together, item.Others.Length - i)));
            var open = new double[food.Length][];
            Workers.For(0, food.Length, i =>
            {
                int[] spots = food[i].Grid.LightSpots;
                open[i] = new double[spots.Length];
                for (int s = 0; s < spots.Length; s++)
                {
                    CookingGrid.Patch patch = food[i].Grid.Patches[spots[s]];
                    Double3 from = food[i].Place.ToKitchen(patch.Point), normal = food[i].Place.Turn(patch.Normal);
                    Double3 side = Double3.Cross(normal, Math.Abs(normal.X) < 0.7 ? new Double3(1.0, 0.0, 0.0) : new Double3(0.0, 1.0, 0.0)).Normalized, other = Double3.Cross(normal, side);
                    for (int r = 0; r < Rays; r++)
                    {
                        double sine = Math.Sqrt((r + 0.5) / Rays), turn = r * 2.399963229728653;
                        Double3 ray = normal * Math.Sqrt(1.0 - sine * sine) + side * (sine * Math.Cos(turn)) + other * (sine * Math.Sin(turn));
                        bool blocked = false;
                        for (int j = 0; j < blobs.Count && !blocked; j++) blocked = j != i && blobs[j].Meets(from, ray);
                        if (!blocked) open[i][s] += 1.0 / Rays;
                    }
                }
            });

            for (int i = 0; i < food.Length; i++) food[i].Light = open[i];
        }

        /// <summary>A piece as other pieces see it: an ellipsoid as large as the food.</summary>
        readonly struct Blob
        {
            readonly Double3 centre, a, b, c;

            /// <param name="pieces">How many pieces it stands for.</param>
            public Blob(CookingGrid grid, Placement place, int pieces)
            {
                PieceHull hull = grid.Hull;
                double x = 0.5 * hull.ExtentAlong, y = 0.5 * hull.ExtentAcross, z = 0.5 * hull.Thickness;
                double scale = Math.Pow(pieces * grid.Volume / (4.0 / 3.0 * Math.PI * x * y * z), 1.0 / 3.0);
                centre = place.ToKitchen(grid.Piece.CentreOfMass);
                a = place.Turn(hull.Along) * (1.0 / (x * scale));
                b = place.Turn(hull.Across) * (1.0 / (y * scale));
                c = place.Turn(hull.Through) * (1.0 / (z * scale));
            }

            public bool Meets(Double3 from, Double3 ray)
            {
                Double3 apart = from - centre;
                var p = new Double3(Double3.Dot(apart, a), Double3.Dot(apart, b), Double3.Dot(apart, c));
                var d = new Double3(Double3.Dot(ray, a), Double3.Dot(ray, b), Double3.Dot(ray, c));
                double dd = Double3.Dot(d, d), pd = Double3.Dot(p, d), root = pd * pd - dd * (Double3.Dot(p, p) - 1.0);
                return root > 0.0 && (Math.Sqrt(root) - pd) / dd > 0.0005;
            }
        }

        /// <summary>Moves its air forward in time. The fan blows room air through, and that carries the steam away.</summary>
        public void Advance(double seconds, double heatTaken, double steamGiven)
        {
            double flow = KitchenData.MicrowaveVenting.Value, room = KitchenData.RoomTemperature.Value;
            double carries = flow * 353.0 / (Temperature + 273.15) * Water.AirHeat.Value;
            Temperature = Math.Clamp(room - Math.Min(heatTaken, 0.0) / seconds / carries, room, 100.0);
            double settled = Kitchen.RoomVapour + steamGiven / seconds / (flow * Water.VapourDensity(1.0, Temperature));
            Vapour = Math.Clamp(settled, 0.0, Water.NormalPressure);
        }

        /// <summary>Puts back a saved state.</summary>
        public void Restore(double temperature, double vapour, double target, bool isOn)
        {
            Temperature = temperature;
            Vapour = vapour;
            untilRefresh = 0.0;
            Set(isOn, target);
        }
    }
}
