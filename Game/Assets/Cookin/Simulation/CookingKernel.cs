using System;
using Unity.Burst;

namespace Cookin.Simulation
{
    /// <summary>
    /// The inner loops of CookingGrid, compiled to native code by Burst because they run hundreds of millions of times
    /// a second. The pointers are only valid inside one call to CookingGrid.Advance.
    /// </summary>
    [BurstCompile(CompileSynchronously = true)]
    internal static unsafe class CookingKernel
    {
        /// <summary>Radiation constant, in W/m2K4.</summary>
        const double StefanBoltzmann = 5.670e-8;
        /// <summary>Some air always stays at the surface, however much steam there is.</summary>
        const double MostVapour = 0.99;

        public struct Grid
        {
            public double* Now, Next, Moisture, NextMoisture, Dry, Conductivity, Movement, Drain, DrainHeat, Dew, Started, Clinging, LinkSize, HeatFlow, WaterFlow, PatchFlow, PatchTransfer, PatchOutside, PatchArea, Inside;
            public float* Starch, Firmness, Browning, Firmed;
            public int* FirstLink, LinkTo, FirstPatch;
            public CookingGrid.Patch* Patches;
            public Exposure* Exposures;
            public double* StarchLimit, StarchRate, FirmnessLimit, SofteningRate, BrowningRate, WaterMovement, BoilingAt, Activity, FirmingRate;
            public CookingModel.Fixed Model;
            /// <summary>Pressure around the food in Pa, the boiling point of water there in C, and the heat that boils it, in J/kg.</summary>
            public double Pressure, Boiling, LatentHeat;
            public byte Drying;
            /// <summary>Volume of the whole piece as a share of its raw volume.</summary>
            public double Kept;
        }

        public struct Totals
        {
            public double LongestStep, Entered, SteamHeat, SteamMass, Dripped, KeptMass;
        }

        static double AtTemperature(double* table, double celsius)
        {
            double at = Math.Min(Math.Max(celsius, 0.0), CookingModel.HottestInTable) / CookingModel.TableStep;
            int i = (int)at;
            return table[i] + (at - i) * (table[i + 1] - table[i]);
        }

        static double AtMoisture(double* table, double moisture, out double slope)
        {
            double at = Math.Min(Math.Max(moisture, 0.0), CookingModel.WettestInTable) / CookingModel.MoistureStep;
            int i = (int)at;
            slope = (table[i + 1] - table[i]) / CookingModel.MoistureStep;
            return table[i] + (at - i) * (table[i + 1] - table[i]);
        }

        [BurstCompile(CompileSynchronously = true)]
        public static void Conduct(ref Grid g, int first, int end)
        {
            // The grid keeps the size of the raw food. Dried cells are really thinner than that, though the food around them
            // keeps them as wide as the whole piece, so heat and water have a shorter way through them.
            double together = Math.Pow(g.Kept, 4.0 / 3.0);
            for (int n = first; n < end; n++)
            {
                double kept = g.Model.VolumeKept(g.Moisture[n]);
                g.Conductivity[n] = g.Model.Conductivity(g.Now[n], g.Moisture[n]) * together / kept;
                g.Movement[n] = g.Drying != 0 ? AtTemperature(g.WaterMovement, g.Now[n]) * together / (kept * kept) : 0.0;
            }
        }

        /// <summary>Works out how easily heat and water move between nodes, and how fast wet surfaces dry into the air.</summary>
        [BurstCompile(CompileSynchronously = true)]
        public static void Prepare(ref Grid g, int first, int end, double seconds, ref Totals totals)
        {
            totals.LongestStep = double.MaxValue;
            for (int n = first; n < end; n++)
            {
                double k = g.Conductivity[n], flow = 0.0, wetFlow = 0.0;
                for (int i = g.FirstLink[n]; i < g.FirstLink[n + 1]; i++)
                {
                    int other = g.LinkTo[i];
                    double there = g.Conductivity[other];
                    // Heat passes half a cell of each, one after the other.
                    g.HeatFlow[i] = g.LinkSize[i] * 2.0 * k * there / (k + there);
                    flow += g.HeatFlow[i];
                    if (g.Drying == 0) continue;
                    g.WaterFlow[i] = g.LinkSize[i] * g.Model.DryDensity * 0.5 * (g.Movement[n] + g.Movement[other]);
                    wetFlow += g.WaterFlow[i];
                }

                double drained = 0.0, cooled = 0.0, settled = 0.0, holding = 0.0, busy = 0.0;
                g.Started[n] = g.Now[n];
                for (int i = g.FirstPatch[n]; i < g.FirstPatch[n + 1]; i++)
                {
                    Exposure outside = g.Exposures[i];
                    double area = g.PatchArea[i], inner = k / g.Patches[i].Depth * g.Patches[i].Area / area;
                    double transfer = outside.Transfer, around = outside.Temperature;
                    if (outside.Emissivity > 0.0) AddRadiation(g.Now[n], inner, outside, ref transfer, ref around);
                    g.PatchTransfer[i] = transfer;
                    g.PatchOutside[i] = around;
                    g.PatchFlow[i] = area / (1.0 / transfer + 1.0 / inner);
                    flow += g.PatchFlow[i];
                    if (outside.Vapour < 0.0 || g.Model.Cooks == 0) continue;
                    double activity = AtMoisture(g.Activity, g.Moisture[n], out _);
                    double leaving = area * Drying(g.Model, g.Pressure, g.Now[n], activity, inner, transfer, around, outside, g.Patches[i].Skin, out double heat);
                    // The surface loses this heat, and it is made up partly from inside and partly from outside.
                    double cooling = leaving * heat * inner / (inner + transfer), hold = area * inner;
                    drained += leaving;
                    cooled += cooling;
                    busy += Math.Abs(cooling);
                    holding += hold;
                    // With the cell at this temperature, water would neither leave this patch nor settle on it.
                    double still = Water.DewPoint(leaving > 0.0 ? outside.Vapour / Math.Max(activity, 1e-6) : outside.Vapour);
                    settled += hold * (still - transfer * (around - still) / inner);
                }
                double most = 0.5 * Math.Max(g.Moisture[n], 0.0) * g.Dry[n] / seconds;
                if (drained > most)
                {
                    cooled *= most / drained;
                    drained = most;
                }
                g.Drain[n] = drained;
                g.DrainHeat[n] = cooled;
                if (drained != 0.0)
                {
                    // The nearer the cell gets to that temperature, the slower water leaves or settles. It cannot change
                    // faster than heat reaches the surface.
                    double gap = Math.Max(Math.Abs(g.Now[n] - settled / holding), busy / holding);
                    g.Dew[n] = g.Now[n] - (drained > 0.0 ? gap : -gap);
                    flow += Math.Abs(cooled) / gap;
                }

                double capacity = g.Dry[n] * (g.Model.DryHeat + g.Moisture[n] * g.Model.WaterHeat);
                if (flow > 0.0) totals.LongestStep = Math.Min(totals.LongestStep, capacity / flow);
                if (wetFlow > 0.0) totals.LongestStep = Math.Min(totals.LongestStep, g.Dry[n] / wetFlow);
            }
        }

        /// <summary>Joins the heat radiated by the walls to the heat brought by the air, as one transfer from one temperature.</summary>
        static void AddRadiation(double inside, double inner, Exposure outside, ref double transfer, ref double around)
        {
            double walls = outside.Walls + 273.15, surface = inside, shining = 0.0;
            for (int i = 0; i < 2; i++)
            {
                double kelvin = surface + 273.15;
                shining = outside.Emissivity * StefanBoltzmann * (walls * walls + kelvin * kelvin) * (walls + kelvin);
                surface = (inner * inside + outside.Transfer * outside.Temperature + shining * outside.Walls) / (inner + outside.Transfer + shining);
            }
            transfer = outside.Transfer + shining;
            around = (outside.Transfer * outside.Temperature + shining * outside.Walls) / transfer;
        }

        /// <summary>
        /// Water leaving a wet surface into the air, in kg/m2s, or steam turning to water on it, which counts as negative.
        /// Losing water cools the surface, which slows the loss, so the two are solved together. The vapour has to push its
        /// way through the air at the surface, which gets easier as the vapour itself takes over (Stefan flow).
        /// </summary>
        static double Drying(in CookingModel.Fixed model, double pressure, double inside, double activity, double inner, double transfer, double around, Exposure outside, double skin, out double heat)
        {
            double wetting = outside.Convection * model.VapourPerHeat, most = MostVapour * pressure, surface = Math.Min(inside, Water.DewPoint(most)), leaving = 0.0;
            // Steam settles on skin as on flesh, but hardly any water gets out through it.
            double drying = (1.0 - skin) * wetting + skin * Math.Min(model.SkinLeak, wetting);
            double beyond = pressure - Math.Min(outside.Vapour, most), dew = Water.DewPoint(outside.Vapour);
            double coldest = Math.Min(Math.Min(inside, around), dew), hottest = Math.Max(Math.Max(inside, around), dew);
            heat = 0.0;
            for (int i = 0; i < 30; i++)
            {
                double full = Water.SteamPressure(surface), held = activity * full;
                // Steam turns to water at its full pressure, however dry the food under it is.
                if (held < outside.Vapour) held = Math.Min(full, outside.Vapour);
                double air = pressure - Math.Min(held, most);
                double rate = full < outside.Vapour ? wetting : drying;
                leaving = rate * Math.Log(beyond / air);
                heat = Water.EvaporationHeat(surface);
                double balance = inner * (inside - surface) + transfer * (around - surface) - heat * leaving;
                double steeper = held >= most ? 0.0 : rate * held / air * Water.SteamPressureSlope(surface);
                if (balance > 0.0) coldest = surface;
                else hottest = surface;
                double better = surface + balance / (inner + transfer + heat * steeper);
                // Near pure steam the plain step can jump far past the answer. Halving the gap always gets there.
                if (better < coldest || better > hottest) better = 0.5 * (coldest + hottest);
                double change = better - surface;
                surface = better;
                if (Math.Abs(change) < 0.01) break;
            }
            return leaving;
        }

        /// <summary>One time step for food that only warms or cools.</summary>
        [BurstCompile(CompileSynchronously = true)]
        public static void Warm(ref Grid g, int first, int end, double step, ref Totals totals)
        {
            double entered = 0.0;
            for (int n = first; n < end; n++)
            {
                double here = g.Now[n], flow = 0.0, through = 0.0;
                int endLink = g.FirstLink[n + 1], endPatch = g.FirstPatch[n + 1];
                for (int i = g.FirstLink[n]; i < endLink; i++) flow += g.HeatFlow[i] * (g.Now[g.LinkTo[i]] - here);
                for (int i = g.FirstPatch[n]; i < endPatch; i++) through += g.PatchFlow[i] * (g.PatchOutside[i] - here);
                through += g.Inside[n];
                entered += through * step;
                g.Next[n] = here + step * (flow + through) / (g.Dry[n] * (g.Model.DryHeat + g.Moisture[n] * g.Model.WaterHeat));
            }
            totals.Entered += entered;
        }

        /// <summary>One time step for food that also loses water.</summary>
        [BurstCompile(CompileSynchronously = true)]
        public static void Dry(ref Grid g, int first, int end, double step, ref Totals totals)
        {
            double entered = 0.0, steamHeat = 0.0, steamMass = 0.0, dripped = 0.0, waterHeat = g.Model.WaterHeat, latentHeat = g.LatentHeat;
            for (int n = first; n < end; n++)
            {
                double here = g.Now[n], wet = g.Moisture[n], dry = g.Dry[n], flow = 0.0, through = 0.0, arriving = 0.0;
                int endLink = g.FirstLink[n + 1], endPatch = g.FirstPatch[n + 1];
                for (int i = g.FirstLink[n]; i < endLink; i++)
                {
                    int other = g.LinkTo[i];
                    double warmer = g.Now[other] - here, water = g.WaterFlow[i] * (g.Moisture[other] - wet);
                    arriving += water;
                    // Water that moves in brings its own warmth.
                    flow += (g.HeatFlow[i] + Math.Max(water, 0.0) * waterHeat) * warmer;
                }
                for (int i = g.FirstPatch[n]; i < endPatch; i++) through += g.PatchFlow[i] * (g.PatchOutside[i] - here);
                through += g.Inside[n];
                entered += through * step;

                wet += step * arriving / dry;
                double capacity = dry * (g.Model.DryHeat + wet * waterHeat);
                double warmed = here + step * (flow + through) / capacity;

                double left = g.Drain[n] * step;
                if (left != 0.0)
                {
                    double cooled = g.DrainHeat[n] * step, heat = Water.EvaporationHeat(here), ranOff = 0.0, gap = g.Started[n] - g.Dew[n];
                    double share = gap * left > 0.0 ? Math.Max((here - g.Dew[n]) / gap, 0.0) : left > 0.0 ? 1.0 : 0.0;
                    if (left * share > 0.5 * wet * dry) share = 0.5 * wet * dry / left;
                    left *= share;
                    cooled *= share;
                    if (left < 0.0)
                    {
                        // Only a thin layer of water stays on wet food. The rest runs off.
                        double room = Math.Max((g.Model.RawMoisture - wet) * dry + g.Clinging[n], 0.0);
                        ranOff = Math.Max(-left - room, 0.0);
                    }
                    double net = left + ranOff;
                    entered += left * heat - cooled;
                    warmed -= cooled / capacity;
                    wet -= net / dry;
                    capacity -= net * waterHeat;
                    steamMass += net;
                    dripped += ranOff;
                    steamHeat += left * heat + net * waterHeat * warmed;
                }

                if (warmed > g.Boiling && wet > 0.0)
                {
                    double boiling = AtMoisture(g.BoilingAt, wet, out double slope);
                    if (warmed > boiling)
                    {
                        // Drying raises the boiling point, so this stops where the temperature and the new boiling point meet.
                        double boiled = Math.Min((warmed - boiling) / (latentHeat / capacity - slope / dry), wet * dry);
                        warmed -= boiled * latentHeat / capacity;
                        // Rounding must not leave a dried-out cell with less than no water.
                        wet = Math.Max(wet - boiled / dry, 0.0);
                        steamMass += boiled;
                        steamHeat += boiled * (latentHeat + waterHeat * warmed);
                    }
                }
                g.Next[n] = warmed;
                g.NextMoisture[n] = wet;
            }
            totals.Entered += entered;
            totals.SteamHeat += steamHeat;
            totals.SteamMass += steamMass;
            totals.Dripped += dripped;
        }

        /// <summary>Lets starch, firmness and colour change for this long at the present temperature, and adds up the volume left.</summary>
        [BurstCompile(CompileSynchronously = true)]
        public static void Cook(ref Grid g, int first, int end, double seconds, ref Totals totals)
        {
            double left = 0.0;
            for (int n = first; n < end; n++)
            {
                left += g.Dry[n] * g.Model.VolumeKept(g.Moisture[n]);
                double here = g.Now[n];
                if (here > CookingData.ColdestChange)
                {
                    double limit = AtTemperature(g.StarchLimit, here);
                    if (g.Starch[n] < limit) g.Starch[n] = (float)(limit - (limit - g.Starch[n]) * Math.Exp(-seconds * AtTemperature(g.StarchRate, here)));
                    double softest = g.Model.SoftestFirmness;
                    // Time spent warm but not hot changes the pectin that holds the cells together, and it then softens more slowly.
                    double firming = AtTemperature(g.FirmingRate, here);
                    if (firming > 0.0) g.Firmed[n] = (float)(1.0 - (1.0 - g.Firmed[n]) * Math.Exp(-seconds * firming));
                    limit = AtTemperature(g.FirmnessLimit, here);
                    if (g.Firmness[n] > limit)
                        g.Firmness[n] = (float)Math.Max(limit, softest + (g.Firmness[n] - softest) * Math.Exp(-seconds * AtTemperature(g.SofteningRate, here) * (1.0 - g.Model.FirmedSlows * g.Firmed[n])));
                }

                // Colour forms at the surface itself, which is hotter than the middle of the cell under it.
                double rate = 0.0, area = 0.0;
                for (int i = g.FirstPatch[n]; i < g.FirstPatch[n + 1]; i++)
                {
                    double patch = g.PatchArea[i], outside = g.PatchOutside[i];
                    double surface = outside - g.PatchFlow[i] * (outside - here) / (patch * g.PatchTransfer[i]);
                    if (surface > CookingData.ColdestBrowning) rate += patch * AtTemperature(g.BrowningRate, surface);
                    area += patch;
                }
                if (area > 0.0) rate /= area;
                else if (here > CookingData.ColdestBrowning) rate = AtTemperature(g.BrowningRate, here);
                g.Browning[n] += (float)(seconds * rate);
            }
            totals.KeptMass = left;
        }
    }
}
