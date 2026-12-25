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
        /// <summary>Turns a heat transfer into a drying rate, for water vapour in air (Lewis relation), in m3K/J.</summary>
        const double DryingPerHeat = 1.0 / (1.0 * 1007.0 * 0.90);

        public struct Grid
        {
            public double* Now, Next, Moisture, NextMoisture, Dry, Conductivity, Movement, Drain, LinkSize, HeatFlow, WaterFlow, PatchFlow, PatchArea;
            public float* Starch, Firmness, Browning;
            public int* FirstLink, LinkTo, FirstPatch;
            public CookingGrid.Patch* Patches;
            public Exposure* Exposures;
            public double* StarchLimit, StarchRate, FirmnessLimit, SofteningRate, BrowningRate, WaterMovement, BoilingAt, Activity;
            public CookingModel.Fixed Model;
            public byte Drying;
            /// <summary>Volume of the whole piece as a share of its raw volume.</summary>
            public double Kept;
        }

        public struct Totals
        {
            public double LongestStep, Entered, SteamHeat, SteamMass, KeptMass;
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

                double drained = 0.0;
                for (int i = g.FirstPatch[n]; i < g.FirstPatch[n + 1]; i++)
                {
                    Exposure outside = g.Exposures[i];
                    double area = g.PatchArea[i], inner = k / g.Patches[i].Depth * g.Patches[i].Area / area;
                    g.PatchFlow[i] = area / (1.0 / outside.Transfer + 1.0 / inner);
                    flow += g.PatchFlow[i];
                    if (outside.Vapour >= 0.0 && g.Model.Cooks != 0)
                        drained += area * Drying(g.Now[n], AtMoisture(g.Activity, g.Moisture[n], out _), inner, outside);
                }
                g.Drain[n] = Math.Min(drained, 0.5 * g.Moisture[n] * g.Dry[n] / seconds);

                double capacity = g.Dry[n] * (g.Model.DryHeat + g.Moisture[n] * g.Model.WaterHeat);
                if (flow > 0.0) totals.LongestStep = Math.Min(totals.LongestStep, capacity / flow);
                if (wetFlow > 0.0) totals.LongestStep = Math.Min(totals.LongestStep, g.Dry[n] / wetFlow);
            }
        }

        /// <summary>
        /// Water leaving a wet surface into air below boiling, in kg/m2s. Losing it cools the surface, which slows the loss,
        /// so the two are solved together.
        /// </summary>
        static double Drying(double inside, double activity, double inner, Exposure outside)
        {
            double rate = outside.Convection * DryingPerHeat, surface = inside, leaving = 0.0;
            for (int i = 0; i < 4; i++)
            {
                double held = activity * Water.SaturatedVapour(surface), steeper = held * 4100.0 / ((surface + 235.0) * (surface + 235.0));
                leaving = Math.Max(rate * (held - outside.Vapour), 0.0);
                double heat = Water.EvaporationHeat(surface);
                double balance = inner * (inside - surface) + outside.Transfer * (outside.Temperature - surface) - heat * leaving;
                surface += balance / (inner + outside.Transfer + heat * rate * steeper);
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
                for (int i = g.FirstPatch[n]; i < endPatch; i++) through += g.PatchFlow[i] * (g.Exposures[i].Temperature - here);
                entered += through * step;
                g.Next[n] = here + step * (flow + through) / (g.Dry[n] * (g.Model.DryHeat + g.Moisture[n] * g.Model.WaterHeat));
            }
            totals.Entered += entered;
        }

        /// <summary>One time step for food that also loses water.</summary>
        [BurstCompile(CompileSynchronously = true)]
        public static void Dry(ref Grid g, int first, int end, double step, ref Totals totals)
        {
            double entered = 0.0, steamHeat = 0.0, steamMass = 0.0, waterHeat = g.Model.WaterHeat, latentHeat = g.Model.LatentHeat;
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
                for (int i = g.FirstPatch[n]; i < endPatch; i++) through += g.PatchFlow[i] * (g.Exposures[i].Temperature - here);
                entered += through * step;

                wet += step * arriving / dry;
                double capacity = dry * (g.Model.DryHeat + wet * waterHeat);
                double warmed = here + step * (flow + through) / capacity;

                double left = g.Drain[n] * step;
                if (left > 0.0)
                {
                    double heat = Water.EvaporationHeat(here);
                    warmed -= left * heat / capacity;
                    wet -= left / dry;
                    capacity -= left * waterHeat;
                    steamMass += left;
                    steamHeat += left * (heat + waterHeat * warmed);
                }

                if (warmed > g.Model.Boiling && wet > 0.0)
                {
                    double boiling = AtMoisture(g.BoilingAt, wet, out double slope);
                    if (warmed > boiling)
                    {
                        // Drying raises the boiling point, so this stops where the temperature and the new boiling point meet.
                        double boiled = Math.Min((warmed - boiling) / (latentHeat / capacity - slope / dry), wet * dry);
                        warmed -= boiled * latentHeat / capacity;
                        wet -= boiled / dry;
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
                    limit = AtTemperature(g.FirmnessLimit, here);
                    if (g.Firmness[n] > limit)
                        g.Firmness[n] = (float)Math.Max(limit, softest + (g.Firmness[n] - softest) * Math.Exp(-seconds * AtTemperature(g.SofteningRate, here)));
                }

                // Colour forms at the surface itself, which is hotter than the middle of the cell under it.
                double rate = 0.0, area = 0.0;
                for (int i = g.FirstPatch[n]; i < g.FirstPatch[n + 1]; i++)
                {
                    Exposure outside = g.Exposures[i];
                    double patch = g.PatchArea[i];
                    double surface = outside.Temperature - g.PatchFlow[i] * (outside.Temperature - here) / (patch * outside.Transfer);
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
