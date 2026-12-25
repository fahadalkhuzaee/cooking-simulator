using System;
using System.Collections.Generic;

namespace Cookin.Simulation
{
    /// <summary>What a spot on the surface is touching.</summary>
    public readonly struct Exposure
    {
        /// <summary>How hot it is, in C, and how easily heat crosses by touch, in W/m2K. Radiated heat comes on top.</summary>
        public readonly double Temperature, Transfer;
        /// <summary>Pressure of the water vapour in the air there, in Pa. Negative where no vapour can come or go.</summary>
        public readonly double Vapour;
        /// <summary>The part of the transfer that comes from moving air, which also carries vapour.</summary>
        public readonly double Convection;
        /// <summary>Temperature of the walls that the surface faces, in C, and the share of their radiated heat that it takes in. A share of 0 means no radiation.</summary>
        public readonly double Walls, Emissivity;
        /// <summary>1 where the surface is wet with cooking oil.</summary>
        internal readonly byte InOil;
        public bool IsOil => InOil != 0;

        public Exposure(double temperature, double transfer) : this(temperature, transfer, -1.0, 0.0, temperature, 0.0, 0) { }

        /// <summary>Touching hot oil.</summary>
        public static Exposure Oil(double temperature, double transfer) => new Exposure(temperature, transfer, -1.0, 0.0, temperature, 0.0, 1);

        /// <summary>In air, facing walls that may be hotter or colder than that air.</summary>
        /// <param name="vapour">Pressure of the water vapour in the air, in Pa.</param>
        public static Exposure Air(double temperature, double convection, double vapour, double walls) =>
            new Exposure(temperature, convection, vapour, convection, walls, KitchenData.FoodEmissivity.Value, 0);

        /// <summary>In air, with the heat transfer of a published experiment, radiation included.</summary>
        public static Exposure Measured(double temperature, double transfer, double vapour, double convection) =>
            new Exposure(temperature, transfer, vapour, convection, temperature, 0.0, 0);

        Exposure(double temperature, double transfer, double vapour, double convection, double walls, double emissivity, byte inOil)
        {
            Temperature = temperature;
            Transfer = transfer;
            Vapour = vapour;
            Convection = convection;
            Walls = walls;
            Emissivity = emissivity;
            InOil = inOil;
        }
    }

    /// <summary>
    /// One piece of food cooking. Every cell holds heat and water in proportion to the food really in it. Heat enters
    /// through the piece's true surface area, over the true distance from that surface.
    /// </summary>
    public sealed class CookingGrid
    {
        const double H = FoodPiece.CellSize;
        /// <summary>Cells less full than this are joined to a fuller neighbour. Alone, they would need tiny time steps.</summary>
        const int SmallestNode = 32;
        const double SafetyFactor = 0.8;
        const int ChunkSize = 4096;
        /// <summary>Part of the surface belonging to one node, facing roughly one way.</summary>
        public struct Patch
        {
            public int Node;
            public double Area, Depth;
            /// <summary>Share of it that is skin.</summary>
            public double Skin;
            public Double3 Point, Normal;
        }

        readonly FoodPiece piece;
        readonly CookingModel model;
        readonly CookingModel.Fixed values;
        readonly int[] nodeOf;
        readonly double[] volume, dry;
        readonly Double3[] centre;
        int[] firstLink, linkTo;
        double[] linkSize;
        Patch[] patches;
        int[] firstPatch;

        double[] now, next, moisture, nextMoisture;
        readonly float[] starch, firmness, browning, firmed;
        /// <summary>Oil in each node's pores, in kg.</summary>
        readonly double[] oil;
        /// <summary>Oil on the outside of each patch, in kg. Zero while it is under oil, where nothing is on it that is not everywhere.</summary>
        double[] film;
        /// <summary>The same added up for each node, for reading and writing.</summary>
        readonly double[] filmOf;
        bool[] wasInOil;
        bool oily;
        readonly PieceHull hull;
        // Refreshed at the start of every Advance.
        readonly double[] conductivity, movement, drain, drainHeat, dew, started, clinging, heatFlow, waterFlow, patchFlow, patchTransfer, patchOutside;
        /// <summary>Area of each patch as it is now that the food has shrunk.</summary>
        readonly double[] patchArea;
        /// <summary>Heat made inside each node by microwaves, in W.</summary>
        readonly double[] inside, shone;
        double[] boilingAt;
        double pressure = Water.NormalPressure;
        double kept = 1.0;
        bool drying;

        public FoodPiece Piece => piece;
        public IReadOnlyList<Patch> Patches => patches;
        public int NodeCount => volume.Length;
        /// <summary>The last time step used, in seconds.</summary>
        public double TimeStep { get; private set; }
        /// <summary>Heat taken in through the surface or from microwaves since the start, in joules.</summary>
        public double HeatIn { get; private set; }
        /// <summary>Part of that heat which left again with steam and vapour, in joules.</summary>
        public double SteamHeat { get; private set; }
        /// <summary>Water that has left since the start, less what steam has added, in kg.</summary>
        public double SteamMass { get; private set; }
        /// <summary>Steam that turned to water on the food and ran off, in kg.</summary>
        public double Dripped { get; private set; }
        /// <summary>Oil taken from the pot or pan since the start, in kg.</summary>
        public double OilTaken { get; private set; }
        /// <summary>How the piece has shrunk by now.</summary>
        public Squeeze Shape { get; private set; }
        /// <summary>Surface area as it is now, in m2.</summary>
        public double Area { get; private set; }
        /// <summary>How thick the piece is to air flowing past, in metres. For a long piece this is its width.</summary>
        public double Width => 4.0 * kept * piece.Volume / Area;

        /// <param name="hull">The piece's hull if it is already known, to save working it out again.</param>
        public CookingGrid(FoodPiece piece, PieceSurface surface, CookingModel model, PieceHull hull = null)
        {
            this.hull = hull ?? new PieceHull(piece, surface);
            this.piece = piece;
            this.model = model;
            values = model.Values;
            nodeOf = JoinSmallCells(out int count);
            volume = new double[count];
            dry = new double[count];
            centre = new Double3[count];
            now = new double[count];
            next = new double[count];
            moisture = new double[count];
            nextMoisture = new double[count];
            starch = new float[count];
            firmness = new float[count];
            browning = new float[count];
            firmed = new float[count];
            inside = new double[count];
            shone = new double[count];
            oil = new double[count];
            filmOf = new double[count];
            conductivity = new double[count];
            movement = new double[count];
            drain = new double[count];
            drainHeat = new double[count];
            dew = new double[count];
            started = new double[count];
            clinging = new double[count];
            FillNodes();
            LinkNodes();
            heatFlow = new double[linkTo.Length];
            waterFlow = new double[linkTo.Length];
            AttachSurface(surface);
            patchFlow = new double[patches.Length];
            patchTransfer = new double[patches.Length];
            patchOutside = new double[patches.Length];
            patchArea = new double[patches.Length];
            SpreadFilm();
            for (int n = 1; n < count && !drying; n++) drying = moisture[n] != moisture[0];
            double left = 0.0;
            for (int n = 0; n < count; n++) left += dry[n] * values.VolumeKept(moisture[n]);
            Shrink(left);
        }

        public CookingGrid(FoodPiece piece, PieceSurface surface, PieceHull hull = null) : this(piece, surface, CookingModel.For(piece.Kind), hull) { }

        /// <summary>Draws the outside in to match the volume that is left.</summary>
        /// <param name="keptMass">Dry matter of every node times the share of its volume it has kept.</param>
        void Shrink(double keptMass)
        {
            kept = Math.Min(keptMass / piece.DryMass, 1.0);
            Shape = new Squeeze(hull, piece.CentreOfMass, kept);
            Area = 0.0;
            Array.Clear(clinging, 0, clinging.Length);
            for (int p = 0; p < patches.Length; p++)
            {
                patchArea[p] = patches[p].Area * Shape.AreaLeft(patches[p].Normal);
                clinging[patches[p].Node] += CookingData.ClingingWater.Value * patchArea[p];
                Area += patchArea[p];
            }
        }

        /// <summary>Shares the oil on the outside of each cell between the patches that lie on it.</summary>
        void SpreadFilm()
        {
            film = new double[patches.Length];
            wasInOil = new bool[patches.Length];
            for (int n = 0; n < NodeCount; n++)
            {
                if (oil[n] > 0.0 || filmOf[n] > 0.0) oily = true;
                double area = 0.0;
                for (int p = firstPatch[n]; p < firstPatch[n + 1]; p++) area += patches[p].Area;
                if (area == 0.0) oil[n] += filmOf[n];
                else for (int p = firstPatch[n]; p < firstPatch[n + 1]; p++) film[p] = filmOf[n] * patches[p].Area / area;
            }
        }

        int CellIndex(int x, int y, int z) => x + piece.SizeX * (y + piece.SizeY * z);

        /// <summary>Gives every occupied cell a node number, plus one. Zero means no food.</summary>
        int[] JoinSmallCells(out int count)
        {
            ulong[] cells = piece.Cells;
            var joined = new int[cells.Length];
            Workers.For(0, piece.SizeZ, z =>
            {
                for (int y = 0; y < piece.SizeY; y++)
                {
                    for (int x = 0; x < piece.SizeX; x++)
                    {
                        int i = CellIndex(x, y, z), size = Separation.Count(cells[i]);
                        joined[i] = i;
                        if (size == 0 || size >= SmallestNode) continue;
                        int bestSize = size, bestCell = i, bestTouch = 0;
                        for (int side = 0; side < 6; side++)
                        {
                            int other = Neighbour(x, y, z, side);
                            if (other < 0) continue;
                            int otherSize = Separation.Count(cells[other]), touch = Touch(cells[i], cells[other], side);
                            // Only ever join a fuller cell, so that joining can never go round in a circle.
                            if (touch == 0 || otherSize <= size) continue;
                            if (touch < bestTouch || touch == bestTouch && otherSize <= bestSize) continue;
                            bestTouch = touch;
                            bestSize = otherSize;
                            bestCell = other;
                        }
                        joined[i] = bestCell;
                    }
                }
            });

            var node = new int[cells.Length];
            count = 0;
            for (int i = 0; i < cells.Length; i++)
                if (cells[i] != 0 && joined[i] == i) node[i] = ++count;
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i] == 0 || joined[i] == i) continue;
                int root = joined[i];
                while (joined[root] != root) root = joined[root];
                node[i] = node[root];
            }
            return node;
        }

        /// <summary>Sides 0 to 5 are -x, +x, -y, +y, -z, +z. Returns -1 outside the grid.</summary>
        int Neighbour(int x, int y, int z, int side)
        {
            switch (side)
            {
                case 0: return x > 0 ? CellIndex(x - 1, y, z) : -1;
                case 1: return x + 1 < piece.SizeX ? CellIndex(x + 1, y, z) : -1;
                case 2: return y > 0 ? CellIndex(x, y - 1, z) : -1;
                case 3: return y + 1 < piece.SizeY ? CellIndex(x, y + 1, z) : -1;
                case 4: return z > 0 ? CellIndex(x, y, z - 1) : -1;
                default: return z + 1 < piece.SizeZ ? CellIndex(x, y, z + 1) : -1;
            }
        }

        /// <summary>How many of the 16 sample pairs across a cell side are food on both sides.</summary>
        static int Touch(ulong cell, ulong other, int side)
        {
            const ulong x = 0x1111111111111111UL, y = 0x000F000F000F000FUL, z = 0xFFFFUL;
            switch (side)
            {
                case 0: return Separation.Count(cell & (other >> 3) & x);
                case 1: return Separation.Count((cell >> 3) & other & x);
                case 2: return Separation.Count(cell & (other >> 12) & y);
                case 3: return Separation.Count((cell >> 12) & other & y);
                case 4: return Separation.Count(cell & (other >> 48) & z);
                default: return Separation.Count((cell >> 48) & other & z);
            }
        }

        void FillNodes()
        {
            Condition condition = piece.Condition;
            var heatHeld = new double[volume.Length];
            for (int z = 0, i = 0; z < piece.SizeZ; z++)
            {
                for (int y = 0; y < piece.SizeY; y++)
                {
                    for (int x = 0; x < piece.SizeX; x++, i++)
                    {
                        ulong mask = piece.Cells[i];
                        if (mask == 0) continue;
                        double sx = 128.0, sy = 128.0, sz = 128.0;
                        int size = 64;
                        if (mask != FoodPiece.Full)
                        {
                            size = 0;
                            sx = sy = sz = 0.0;
                            for (int bit = 0; bit < 64; bit++)
                            {
                                if ((mask >> bit & 1UL) == 0) continue;
                                size++;
                                sx += (bit & 3) + 0.5;
                                sy += (bit >> 2 & 3) + 0.5;
                                sz += (bit >> 4) + 0.5;
                            }
                        }
                        int node = nodeOf[i] - 1, c = condition.IsUniform ? 0 : i;
                        double corner = 4.0 * size, wet = condition.Water[c] * values.RawMoisture;
                        volume[node] += size;
                        centre[node] += new Double3(
                            corner * (piece.OffsetX + x) + sx, corner * (piece.OffsetY + y) + sy, corner * (piece.OffsetZ + z) + sz);
                        // Joined cells share their heat, not their temperature, or drier cells would gain some from nowhere.
                        double capacity = size * (values.DryHeat + wet * values.WaterHeat);
                        heatHeld[node] += capacity * condition.Temperature[c];
                        now[node] += capacity;
                        moisture[node] += size * wet;
                        starch[node] += size * condition.Starch[c];
                        firmness[node] += size * condition.Firmness[c];
                        browning[node] += size * condition.Browning[c];
                        firmed[node] += size * condition.Firmed[c];
                        oil[node] += size * (double)condition.Oil[c];
                        filmOf[node] += size * (double)condition.Film[c];
                    }
                }
            }
            for (int n = 0; n < volume.Length; n++)
            {
                double size = volume[n];
                centre[n] *= FoodPiece.SampleSize / size;
                now[n] = heatHeld[n] / now[n];
                moisture[n] /= size;
                starch[n] /= (float)size;
                firmness[n] /= (float)size;
                browning[n] /= (float)size;
                firmed[n] /= (float)size;
                volume[n] *= FoodPiece.SampleVolume;
                dry[n] = volume[n] * values.DryDensity;
                oil[n] *= dry[n] / size;
                filmOf[n] *= dry[n] / size;
            }
        }

        void LinkNodes()
        {
            var from = new List<int>(3 * volume.Length);
            var to = new List<int>(3 * volume.Length);
            var size = new List<double>(3 * volume.Length);
            for (int z = 0, i = 0; z < piece.SizeZ; z++)
            {
                for (int y = 0; y < piece.SizeY; y++)
                {
                    for (int x = 0; x < piece.SizeX; x++, i++)
                    {
                        if (piece.Cells[i] == 0) continue;
                        for (int side = 1; side < 6; side += 2)
                        {
                            int other = Neighbour(x, y, z, side);
                            if (other < 0 || piece.Cells[other] == 0 || nodeOf[other] == nodeOf[i]) continue;
                            int touch = Touch(piece.Cells[i], piece.Cells[other], side);
                            if (touch == 0) continue;
                            int a = nodeOf[i] - 1, b = nodeOf[other] - 1;
                            Double3 apart = centre[b] - centre[a];
                            double along = Math.Abs(side == 1 ? apart.X : side == 3 ? apart.Y : apart.Z);
                            from.Add(a);
                            to.Add(b);
                            size.Add(touch / 16.0 * H * H / Math.Max(along, 0.5 * H));
                        }
                    }
                }
            }

            firstLink = new int[volume.Length + 1];
            for (int i = 0; i < from.Count; i++)
            {
                firstLink[from[i] + 1]++;
                firstLink[to[i] + 1]++;
            }
            for (int n = 0; n < volume.Length; n++) firstLink[n + 1] += firstLink[n];
            var used = new int[volume.Length];
            linkTo = new int[2 * from.Count];
            linkSize = new double[2 * from.Count];
            for (int i = 0; i < from.Count; i++)
            {
                int a = firstLink[from[i]] + used[from[i]]++, b = firstLink[to[i]] + used[to[i]]++;
                linkTo[a] = to[i];
                linkTo[b] = from[i];
                linkSize[a] = linkSize[b] = size[i];
            }
        }

        void AttachSurface(PieceSurface surface)
        {
            var gathered = new Dictionary<long, Patch>();
            foreach (int[] triangles in new[] { surface.SkinTriangles, surface.FleshTriangles })
            {
                double skin = triangles == surface.SkinTriangles ? 1.0 : 0.0;
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    Double3 a = surface.Positions[triangles[t]], b = surface.Positions[triangles[t + 1]], c = surface.Positions[triangles[t + 2]];
                    Double3 cross = Double3.Cross(b - a, c - a);
                    double area = 0.5 * cross.Length;
                    if (area < 1e-14) continue;
                    Double3 normal = cross.Normalized, point = (a + b + c) * (1.0 / 3.0);
                    int node = NodeUnder(point, normal);
                    double depth = Math.Max(Double3.Dot(point - centre[node], normal), 0.1 * H);

                    long key = 6L * node + Facing(normal);
                    gathered.TryGetValue(key, out Patch patch);
                    patch.Node = node;
                    patch.Area += area;
                    patch.Skin += skin * area;
                    patch.Depth += area / depth;
                    patch.Point += point * area;
                    patch.Normal += normal * area;
                    gathered[key] = patch;
                }
            }

            patches = new Patch[gathered.Count];
            gathered.Values.CopyTo(patches, 0);
            Array.Sort(patches, (a, b) => a.Node != b.Node ? a.Node.CompareTo(b.Node) : a.Area.CompareTo(b.Area));
            firstPatch = new int[volume.Length + 1];
            for (int i = 0; i < patches.Length; i++)
            {
                patches[i].Depth = patches[i].Area / patches[i].Depth;
                patches[i].Point *= 1.0 / patches[i].Area;
                patches[i].Skin /= patches[i].Area;
                patches[i].Normal = patches[i].Normal.Normalized;
                firstPatch[patches[i].Node + 1]++;
            }
            for (int n = 0; n < volume.Length; n++) firstPatch[n + 1] += firstPatch[n];
        }

        static int Facing(Double3 n)
        {
            double x = Math.Abs(n.X), y = Math.Abs(n.Y), z = Math.Abs(n.Z);
            if (x >= y && x >= z) return n.X > 0.0 ? 1 : 0;
            if (y >= z) return n.Y > 0.0 ? 3 : 2;
            return n.Z > 0.0 ? 5 : 4;
        }

        /// <summary>The node just below a point on the surface.</summary>
        public int NodeUnder(Double3 point, Double3 normal)
        {
            for (double depth = 0.1; depth < 1.3; depth += 0.2)
            {
                Double3 p = (point - normal * (depth * H)) * (1.0 / H);
                int node = NodeAt((int)Math.Floor(p.X) - piece.OffsetX, (int)Math.Floor(p.Y) - piece.OffsetY, (int)Math.Floor(p.Z) - piece.OffsetZ);
                if (node >= 0) return node;
            }
            return NearestNode(point);
        }

        int NodeAt(int x, int y, int z) =>
            x < 0 || y < 0 || z < 0 || x >= piece.SizeX || y >= piece.SizeY || z >= piece.SizeZ ? -1 : nodeOf[CellIndex(x, y, z)] - 1;

        int NearestNode(Double3 point)
        {
            int cx = (int)Math.Floor(point.X / H) - piece.OffsetX, cy = (int)Math.Floor(point.Y / H) - piece.OffsetY, cz = (int)Math.Floor(point.Z / H) - piece.OffsetZ;
            int furthest = 2 + Math.Max(piece.SizeX, Math.Max(piece.SizeY, piece.SizeZ))
                + Math.Max(Outside(cx, piece.SizeX), Math.Max(Outside(cy, piece.SizeY), Outside(cz, piece.SizeZ)));
            for (int reach = 1; reach <= furthest; reach++)
            {
                int nearest = -1;
                double best = double.MaxValue;
                for (int z = cz - reach; z <= cz + reach; z++)
                {
                    for (int y = cy - reach; y <= cy + reach; y++)
                    {
                        for (int x = cx - reach; x <= cx + reach; x++)
                        {
                            int node = NodeAt(x, y, z);
                            if (node < 0) continue;
                            double distance = (centre[node] - point).Length;
                            if (distance >= best) continue;
                            best = distance;
                            nearest = node;
                        }
                    }
                }
                if (nearest >= 0) return nearest;
            }
            return 0;
        }

        static int Outside(int at, int size) => at < 0 ? -at : Math.Max(at - size + 1, 0);

        /// <summary>Moves time forward with the surroundings held fixed. Keep it to a second or two so that they stay up to date.</summary>
        /// <param name="exposures">What each patch is touching, in the order of Patches.</param>
        /// <param name="around">Pressure around the food, in Pa. In a pressure cooker it is higher, and water boils later.</param>
        public unsafe void Advance(double seconds, Exposure[] exposures, double around = Water.NormalPressure)
        {
            if (seconds <= 0.0) return;
            SetPressure(around);
            if (exposures.Length != patches.Length) throw new ArgumentException("There must be one exposure for each patch.");
            for (int p = 0; p < exposures.Length && !drying; p++)
                drying = values.Cooks != 0 && (exposures[p].Vapour >= 0.0 || Math.Max(exposures[p].Temperature, exposures[p].Walls) > Water.BoilingPoint.Value);
            drying |= MicrowavePower > 0.0 && values.Cooks != 0;

            int chunks = (NodeCount + ChunkSize - 1) / ChunkSize;
            var totals = new CookingKernel.Totals[chunks];
            fixed (double* t = now, t2 = next, w = moisture, w2 = nextMoisture, dryMass = dry, k = conductivity, moves = movement, areas = patchArea, drained = drain, drainedHeat = drainHeat, dews = dew, starts = started, clings = clinging,
                patchMoves = patchTransfer, patchOut = patchOutside,
                firming = model.FirmingRate, made = inside, sizes = linkSize, heat = heatFlow, water = waterFlow, patch = patchFlow, starchRate = model.StarchRate, starchLimit = model.StarchLimit, firmnessLimit = model.FirmnessLimit,
                softeningRate = model.SofteningRate, browningRate = model.BrowningRate, waterMovement = model.WaterMovement,
                boiling = boilingAt, activity = model.Activity)
            fixed (float* s = starch, f = firmness, b = browning, fd = firmed)
            fixed (int* links = firstLink, to = linkTo, firstOf = firstPatch)
            fixed (Patch* outside = patches)
            fixed (Exposure* touching = exposures)
            {
                var g = new CookingKernel.Grid
                {
                    Now = t, Next = t2, Moisture = w, NextMoisture = w2, Dry = dryMass, Conductivity = k, Movement = moves, PatchArea = areas, Kept = kept, Drain = drained, DrainHeat = drainedHeat, Dew = dews, Started = starts, Clinging = clings,
                    PatchTransfer = patchMoves, PatchOutside = patchOut,
                    LinkSize = sizes, HeatFlow = heat, WaterFlow = water, PatchFlow = patch, Starch = s, Firmness = f, Browning = b, Firmed = fd, Inside = made, FirmingRate = firming, Pressure = pressure, Boiling = Water.BoilingAt(pressure), LatentHeat = Water.EvaporationHeat(Water.BoilingAt(pressure)),
                    FirstLink = links, LinkTo = to, FirstPatch = firstOf, Patches = outside, Exposures = touching,
                    StarchRate = starchRate, StarchLimit = starchLimit, FirmnessLimit = firmnessLimit, SofteningRate = softeningRate, BrowningRate = browningRate, WaterMovement = waterMovement,
                    BoilingAt = boiling, Activity = activity, Model = values, Drying = (byte)(drying ? 1 : 0)
                };

                ForChunks(chunks, c => CookingKernel.Conduct(ref g, First(c), End(c)));
                ForChunks(chunks, c => CookingKernel.Prepare(ref g, First(c), End(c), seconds, ref totals[c]));
                double longest = double.MaxValue;
                foreach (CookingKernel.Totals total in totals) longest = Math.Min(longest, total.LongestStep);
                int steps = Math.Max(1, (int)Math.Ceiling(seconds / (SafetyFactor * longest)));
                double step = TimeStep = seconds / steps;

                for (int i = 0; i < steps; i++)
                {
                    if (drying) ForChunks(chunks, c => CookingKernel.Dry(ref g, First(c), End(c), step, ref totals[c]));
                    else ForChunks(chunks, c => CookingKernel.Warm(ref g, First(c), End(c), step, ref totals[c]));
                    double* spare = g.Now;
                    g.Now = g.Next;
                    g.Next = spare;
                    (now, next) = (next, now);
                    if (!drying) continue;
                    spare = g.Moisture;
                    g.Moisture = g.NextMoisture;
                    g.NextMoisture = spare;
                    (moisture, nextMoisture) = (nextMoisture, moisture);
                }
                if (values.Cooks != 0) ForChunks(chunks, c => CookingKernel.Cook(ref g, First(c), End(c), seconds, ref totals[c]));
            }
            double left = 0.0;
            foreach (CookingKernel.Totals total in totals)
            {
                left += total.KeptMass;
                HeatIn += total.Entered;
                SteamHeat += total.SteamHeat;
                SteamMass += total.SteamMass;
                Dripped += total.Dripped;
            }
            if (values.Cooks == 0) return;
            if (drying) Shrink(left);
            TakeUpOil(exposures);
        }

        /// <summary>Water, and food that has dried, boil at another temperature when the pressure around them changes.</summary>
        void SetPressure(double around)
        {
            if (boilingAt != null && around == pressure) return;
            pressure = around;
            boilingAt = model.BoilingAt;
            if (around == Water.NormalPressure) return;
            boilingAt = new double[model.BoilingAt.Length];
            for (int i = 0; i < boilingAt.Length; i++) boilingAt[i] = Water.BoilingAt(around, model.BoilingAt[i]);
        }

        /// <summary>What the food soaks up of waves of 1 W/m2, before what its surface throws back, in W.</summary>
        internal double Soaked { get; private set; }
        /// <summary>Volume it would have if it were all as wet as raw food, in m3. Dry food hardly takes up microwaves.</summary>
        internal double WetVolume { get; private set; }
        /// <summary>Heat that microwaves are making inside it, in W.</summary>
        public double MicrowavePower { get; private set; }
        internal PieceHull Hull => hull;
        internal double Volume => kept * piece.Volume;

        const int MostSpots = 60;
        int[] lightSpots, spotOf;

        /// <summary>Patches spread over the surface at which the waves from outside are worked out.</summary>
        internal int[] LightSpots
        {
            get
            {
                if (lightSpots != null) return lightSpots;
                lightSpots = new int[Math.Min(MostSpots, patches.Length)];
                for (int s = 0; s < lightSpots.Length; s++) lightSpots[s] = (int)((s + 0.5) * patches.Length / lightSpots.Length);
                spotOf = new int[patches.Length];
                double size = 0.5 * hull.Length;
                Workers.For(0, patches.Length, p =>
                {
                    double best = double.MaxValue;
                    for (int s = 0; s < lightSpots.Length; s++)
                    {
                        ref Patch spot = ref patches[lightSpots[s]];
                        double apart = (spot.Point - patches[p].Point).Length + size * (1.0 - Double3.Dot(spot.Normal, patches[p].Normal));
                        if (apart >= best) continue;
                        best = apart;
                        spotOf[p] = s;
                    }
                });
                return lightSpots;
            }
        }

        /// <summary>
        /// Works out where waves end up. They bend to go almost straight in, fade on the way, and are partly thrown back at
        /// the far side, again and again. Then the heat is evened out over the size of a ripple, since waves cannot make finer patterns.
        /// </summary>
        /// <param name="light">Strength of the waves at each light spot, against those in the empty oven.</param>
        internal void SoakUp(double[] light)
        {
            const double pace = 0.5 * H;
            const int parts = 8;
            int[] spots = LightSpots;
            double shrunk = Math.Pow(kept, 1.0 / 3.0), back = CookingData.WavesHeldIn.Value;
            var fading = new double[NodeCount];
            WetVolume = 0.0;
            for (int n = 0; n < NodeCount; n++)
            {
                double wet = moisture[n] / values.RawMoisture;
                fading[n] = CookingData.MicrowaveFading(wet / values.VolumeKept(moisture[n]));
                WetVolume += volume[n] * wet;
            }

            int longest = (int)(1.05 * (hull.Length + hull.Width + hull.Thickness) / pace) + 2;
            var sums = new double[parts][];
            Workers.For(0, parts, part =>
            {
                double[] sum = sums[part] = new double[NodeCount], depth = new double[longest + 1];
                var path = new int[longest];
                for (int p = (int)((long)patches.Length * part / parts); p < (int)((long)patches.Length * (part + 1) / parts); p++)
                {
                    ref Patch patch = ref patches[p];
                    int count = 0;
                    Double3 at = (patch.Point - patch.Normal * (0.5 * pace)) * (1.0 / H), move = patch.Normal * (pace / H);
                    for (; count < longest; at -= move)
                    {
                        int node = NodeAt((int)Math.Floor(at.X) - piece.OffsetX, (int)Math.Floor(at.Y) - piece.OffsetY, (int)Math.Floor(at.Z) - piece.OffsetZ);
                        if (node < 0 && count == 0) node = patch.Node;
                        if (node < 0) break;
                        path[count] = node;
                        depth[count + 1] = depth[count] + fading[node] * pace * shrunk;
                        count++;
                    }
                    double all = depth[count], strength = light[spotOf[p]] * patchArea[p] / (1.0 - back * back * Math.Exp(-2.0 * all));
                    double going = 1.0, coming = back * Math.Exp(-2.0 * all);
                    for (int i = 0; i < count; i++)
                    {
                        double onward = Math.Exp(-depth[i + 1]), returning = back * Math.Exp(depth[i + 1] - 2.0 * all);
                        sum[path[i]] += strength * (going - onward + returning - coming);
                        going = onward;
                        coming = returning;
                    }
                }
            });
            Array.Clear(shone, 0, shone.Length);
            foreach (double[] sum in sums)
                for (int n = 0; n < shone.Length; n++) shone[n] += sum[n];
            EvenOut(CookingData.MicrowaveRipple.Value);
            Soaked = 0.0;
            foreach (double heat in shone) Soaked += heat;
        }

        /// <summary>Spreads the heat over about this distance without losing any.</summary>
        void EvenOut(double distance)
        {
            const double share = 0.1;
            int rounds = (int)Math.Round(0.5 * distance * distance / (share * H * H));
            var change = new double[shone.Length];
            for (int round = 0; round < rounds; round++)
            {
                Workers.For(0, (NodeCount + ChunkSize - 1) / ChunkSize, c =>
                {
                    for (int n = First(c); n < End(c); n++)
                    {
                        double sum = 0.0, here = shone[n] / volume[n];
                        for (int l = firstLink[n]; l < firstLink[n + 1]; l++)
                        {
                            int other = linkTo[l];
                            double moves = Math.Min(share * H * H * linkSize[l], share * Math.Min(volume[n], volume[other]));
                            sum += moves * (shone[other] / volume[other] - here);
                        }
                        change[n] = sum;
                    }
                });
                for (int n = 0; n < shone.Length; n++) shone[n] += change[n];
            }
        }

        /// <summary>Heats the food with waves of this strength, in W/m2, until told otherwise. 0 stops them.</summary>
        internal void TakeMicrowaves(double strength)
        {
            if (strength == 0.0 && MicrowavePower == 0.0) return;
            for (int n = 0; n < inside.Length; n++) inside[n] = strength * shone[n];
            MicrowavePower = strength * Soaked;
        }

        /// <summary>For food that is not in a microwave oven any more.</summary>
        public void StopMicrowaves() => TakeMicrowaves(0.0);

        /// <summary>
        /// Oil goes three ways. A little enters the pores while the food fries. A film stays on the outside when it comes out.
        /// Then, as the crust cools, steam in the pores turns to water and the film is drawn in behind it.
        /// </summary>
        void TakeUpOil(Exposure[] exposures)
        {
            for (int p = 0; p < exposures.Length && !oily; p++) oily = exposures[p].InOil != 0;
            if (!oily) return;
            for (int n = 0; n < NodeCount; n++)
            {
                int first = firstPatch[n], end = firstPatch[n + 1];
                double room = double.NaN;
                for (int p = first; p < end; p++)
                {
                    if (double.IsNaN(room)) room = OilRoom(n, CookingData.PoresOpenToOil(now[n])) - oil[n];
                    if (exposures[p].InOil != 0)
                    {
                        // Back under oil, the film is part of the bath again. The bath fills what the steam leaves open.
                        double entering = Math.Max(room, 0.0);
                        OilTaken += entering - film[p];
                        oil[n] += entering;
                        room -= entering;
                        film[p] = 0.0;
                        wasInOil[p] = true;
                        continue;
                    }
                    if (wasInOil[p])
                    {
                        wasInOil[p] = false;
                        film[p] = CookingData.ClingingOil.Value * patchArea[p];
                        OilTaken += film[p];
                    }
                    if (film[p] <= 0.0 || room <= 0.0) continue;
                    double drawn = Math.Min(film[p], room);
                    film[p] -= drawn;
                    oil[n] += drawn;
                    room -= drawn;
                }
                if (oil[n] <= 0.0) continue;

                // Oil spreads inward until neighbouring pores are equally full, as far as their steam lets it.
                double holds = OilRoom(n, 1.0);
                for (int i = firstLink[n]; i < firstLink[n + 1]; i++)
                {
                    int other = linkTo[i];
                    double otherHolds = OilRoom(other, 1.0);
                    if (otherHolds <= 0.0) continue;
                    double even = (oil[n] + oil[other]) / (holds + otherHolds) * otherHolds;
                    double passed = Math.Min(even, OilRoom(other, CookingData.PoresOpenToOil(now[other]))) - oil[other];
                    if (passed > 0.0) passed = Math.Min(0.5 * passed, oil[n]);
                    else continue;
                    oil[n] -= passed;
                    oil[other] += passed;
                }
            }
        }

        /// <summary>Oil that fits in a node's pores when this share of them is open to it, in kg.</summary>
        double OilRoom(int node, double open)
        {
            double pores = values.Pores(moisture[node]);
            return pores <= 0.0 ? 0.0 : volume[node] * pores * open * KitchenData.OilDensity(100.0);
        }

        /// <summary>Oil in the food and on it, in kg.</summary>
        public double OilMass => oily ? Sum(oil) + Sum(film) : 0.0;
        /// <summary>The part still on the outside, in kg.</summary>
        public double OilOutside => oily ? Sum(film) : 0.0;

        /// <summary>Oil that will stay on the parts now under oil once they come out, in kg.</summary>
        public double OilAboutToCling
        {
            get
            {
                double area = 0.0;
                for (int p = 0; p < patches.Length; p++)
                    if (wasInOil[p]) area += patchArea[p];
                return CookingData.ClingingOil.Value * area;
            }
        }

        static double Sum(double[] list)
        {
            double sum = 0.0;
            foreach (double value in list) sum += value;
            return sum;
        }

        static void ForChunks(int chunks, Action<int> work)
        {
            if (chunks == 1) work(0);
            else Workers.For(0, chunks, work);
        }

        static int First(int chunk) => chunk * ChunkSize;
        int End(int chunk) => Math.Min((chunk + 1) * ChunkSize, NodeCount);

        /// <summary>Heat held by the food, measured from 0 C, in joules.</summary>
        public double HeatHeld
        {
            get
            {
                double sum = 0.0;
                for (int n = 0; n < now.Length; n++) sum += dry[n] * (values.DryHeat + moisture[n] * values.WaterHeat) * now[n];
                return sum;
            }
        }

        /// <summary>Average over the volume, in C.</summary>
        public double MeanTemperature
        {
            get
            {
                double sum = 0.0, total = 0.0;
                for (int n = 0; n < now.Length; n++)
                {
                    sum += volume[n] * now[n];
                    total += volume[n];
                }
                return sum / total;
            }
        }

        public void Extremes(out double coldest, out double hottest)
        {
            coldest = double.MaxValue;
            hottest = double.MinValue;
            foreach (double t in now)
            {
                coldest = Math.Min(coldest, t);
                hottest = Math.Max(hottest, t);
            }
        }

        /// <summary>Temperature of the outermost layer, averaged over the whole surface, during the last Advance.</summary>
        public double SurfaceTemperature()
        {
            double sum = 0.0, area = 0.0;
            for (int p = 0; p < patches.Length; p++)
            {
                double inside = now[patches[p].Node], outside = patchOutside[p];
                sum += patchArea[p] * outside - patchFlow[p] * (outside - inside) / patchTransfer[p];
                area += patchArea[p];
            }
            return sum / area;
        }

        public double WaterMass
        {
            get
            {
                double sum = 0.0;
                for (int n = 0; n < now.Length; n++) sum += dry[n] * moisture[n];
                return sum;
            }
        }

        /// <summary>Temperature inside the food, blended smoothly between cells.</summary>
        public double TemperatureAt(Double3 point) => ReadingAt(point).Temperature;

        /// <summary>The state at a point inside the food, blended smoothly between cells.</summary>
        public CellReading ReadingAt(Double3 point) => TryReadingAt(point, out CellReading reading) ? reading : ReadingOf(NearestNode(point));

        /// <summary>Like ReadingAt, but gives up when there is no food within a cell of the point.</summary>
        public bool TryReadingAt(Double3 point, out CellReading reading)
        {
            double fx = point.X / H - piece.OffsetX - 0.5, fy = point.Y / H - piece.OffsetY - 0.5, fz = point.Z / H - piece.OffsetZ - 0.5;
            int x = (int)Math.Floor(fx), y = (int)Math.Floor(fy), z = (int)Math.Floor(fz);
            double sum = 0.0, t = 0.0, w = 0.0, s = 0.0, f = 0.0, b = 0.0;
            for (int corner = 0; corner < 8; corner++)
            {
                int dx = corner & 1, dy = corner >> 1 & 1, dz = corner >> 2;
                int node = NodeAt(x + dx, y + dy, z + dz);
                if (node < 0) continue;
                double weight = Share(fx - x, dx) * Share(fy - y, dy) * Share(fz - z, dz) + 1e-9;
                sum += weight;
                t += weight * now[node];
                w += weight * moisture[node];
                s += weight * starch[node];
                f += weight * firmness[node];
                b += weight * browning[node];
            }
            reading = sum == 0.0 ? default : new CellReading(t / sum, w / sum / values.RawMoisture, s / sum, f / sum, b / sum);
            return sum > 0.0;
        }

        static double Share(double along, int far) => far == 1 ? along : 1.0 - along;

        public CellReading ReadingOf(int node) =>
            new CellReading(now[node], moisture[node] / values.RawMoisture, starch[node], firmness[node], browning[node]);

        /// <summary>The whole piece at a glance.</summary>
        public PieceReading Summary()
        {
            double total = 0.0, t = 0.0, s = 0.0, f = 0.0, brown = 0.0, area = 0.0, coldest = double.MaxValue, hottest = double.MinValue, firmest = 0.0;
            int coldestNode = 0;
            for (int n = 0; n < now.Length; n++)
            {
                double size = volume[n];
                total += size;
                t += size * now[n];
                s += size * starch[n];
                f += size * firmness[n];
                if (firmness[n] > firmest) firmest = firmness[n];
                if (now[n] > hottest) hottest = now[n];
                if (now[n] >= coldest) continue;
                coldest = now[n];
                coldestNode = n;
            }
            foreach (Patch patch in patches)
            {
                brown += patch.Area * browning[patch.Node];
                area += patch.Area;
            }
            double fat = OilMass;
            return new PieceReading(piece.DryMass + WaterMass + fat, piece.RawMass, t / total, coldest, hottest, centre[coldestNode], s / total, f / total, firmest, brown / area, fat, kept * piece.Volume);
        }

        /// <summary>The piece as it is now, for cutting, copying or saving.</summary>
        public FoodPiece Snapshot()
        {
            int cells = piece.Cells.Length;
            var t = new double[cells];
            var w = new double[cells];
            var s = new float[cells];
            var f = new float[cells];
            var b = new float[cells];
            var o = new float[cells];
            var outside = new float[cells];
            var held = new float[cells];
            Array.Clear(filmOf, 0, filmOf.Length);
            for (int p = 0; p < patches.Length; p++) filmOf[patches[p].Node] += film[p];
            for (int i = 0; i < cells; i++)
            {
                int n = nodeOf[i] - 1;
                if (n < 0) continue;
                t[i] = now[n];
                w[i] = moisture[n] / values.RawMoisture;
                s[i] = starch[n];
                f[i] = firmness[n];
                b[i] = browning[n];
                o[i] = (float)(oil[n] / dry[n]);
                outside[i] = (float)(filmOf[n] / dry[n]);
                held[i] = firmed[n];
            }
            return new FoodPiece(piece, new Condition(t, w, s, f, b, o, outside, held));
        }
    }
}
