using System.Collections.Generic;

namespace Cookin.Simulation
{
    /// <summary>Finds the parts of a grid that no longer touch each other, exact to a single sample.</summary>
    internal sealed class Separation
    {
        /// <summary>Digital dust thinner than the grid can describe. It stays with the largest part, so no mass is lost.</summary>
        const int DustSamples = 64;
        const int Mixed = -1;
        const ulong FaceX = 0x1111111111111111UL, FaceY = 0x000F000F000F000FUL, FaceZ = 0xFFFFUL;

        internal sealed class Part
        {
            public long Samples;
            public int MinX = int.MaxValue, MinY = int.MaxValue, MinZ = int.MaxValue, MaxX, MaxY, MaxZ;
            public ulong[] Cells;
            public int SizeX => MaxX - MinX + 1;
            public int SizeY => MaxY - MinY + 1;
            public int SizeZ => MaxZ - MinZ + 1;
        }

        readonly ulong[] cells;
        readonly int nx, ny, nz;
        readonly int[] labels;
        readonly List<int> links = new List<int> { 0 };
        readonly Dictionary<int, List<(ulong mask, int label)>> mixed = new Dictionary<int, List<(ulong, int)>>();

        Separation(ulong[] cells, int nx, int ny, int nz)
        {
            this.cells = cells;
            this.nx = nx;
            this.ny = ny;
            this.nz = nz;
            labels = new int[cells.Length];
        }

        /// <summary>The separate parts, largest first.</summary>
        public static List<Part> Find(ulong[] cells, int nx, int ny, int nz)
        {
            var search = new Separation(cells, nx, ny, nz);
            search.Label();
            return search.Collect();
        }

        void Label()
        {
            for (int z = 0, i = 0; z < nz; z++)
            {
                for (int y = 0; y < ny; y++)
                {
                    for (int x = 0; x < nx; x++, i++)
                    {
                        ulong mask = cells[i];
                        if (mask == 0) continue;
                        ulong first = mask == FoodPiece.Full ? mask : Flood(mask);
                        if (first == mask)
                        {
                            labels[i] = JoinNeighbours(mask, i, x, y, z);
                            continue;
                        }

                        var parts = new List<(ulong, int)>();
                        for (ulong rest = mask; rest != 0; rest &= ~first)
                        {
                            first = Flood(rest);
                            parts.Add((first, JoinNeighbours(first, i, x, y, z)));
                        }
                        labels[i] = Mixed;
                        mixed[i] = parts;
                    }
                }
            }
        }

        int JoinNeighbours(ulong mask, int i, int x, int y, int z)
        {
            int label = 0;
            if (x > 0) Join(i - 1, 3, FaceX & mask, ref label);
            if (y > 0) Join(i - nx, 12, FaceY & mask, ref label);
            if (z > 0) Join(i - nx * ny, 48, FaceZ & mask, ref label);
            if (label != 0) return label;
            links.Add(links.Count);
            return links.Count - 1;
        }

        void Join(int neighbour, int shift, ulong touching, ref int label)
        {
            if (((cells[neighbour] >> shift) & touching) == 0) return;
            if (labels[neighbour] != Mixed)
            {
                Merge(labels[neighbour], ref label);
                return;
            }
            foreach (var part in mixed[neighbour])
                if (((part.mask >> shift) & touching) != 0) Merge(part.label, ref label);
        }

        void Merge(int other, ref int label)
        {
            if (label == 0) label = other;
            if (label == other) return;
            int a = Root(label), b = Root(other);
            if (a != b) links[b] = a;
        }

        int Root(int label)
        {
            while (links[label] != label)
            {
                links[label] = links[links[label]];
                label = links[label];
            }
            return label;
        }

        List<Part> Collect()
        {
            var partOf = new Part[links.Count];
            for (int label = 1; label < links.Count; label++)
                if (Root(label) == label) partOf[label] = new Part();
            for (int label = 1; label < links.Count; label++)
                partOf[label] = partOf[Root(label)];

            VisitAll((part, mask, i, x, y, z) => partOf[part].Samples += Count(mask));

            var parts = new List<Part>();
            for (int label = 1; label < links.Count; label++)
                if (Root(label) == label) parts.Add(partOf[label]);
            parts.Sort((a, b) => b.Samples.CompareTo(a.Samples));
            if (parts.Count == 0) return parts;

            Part largest = parts[0];
            for (int label = 1; label < links.Count; label++)
                if (partOf[label].Samples < DustSamples) partOf[label] = largest;
            for (int i = parts.Count - 1; i > 0; i--)
            {
                if (parts[i].Samples >= DustSamples) break;
                largest.Samples += parts[i].Samples;
                parts.RemoveAt(i);
            }

            VisitAll((label, mask, i, x, y, z) =>
            {
                Part part = partOf[label];
                if (x < part.MinX) part.MinX = x;
                if (y < part.MinY) part.MinY = y;
                if (z < part.MinZ) part.MinZ = z;
                if (x > part.MaxX) part.MaxX = x;
                if (y > part.MaxY) part.MaxY = y;
                if (z > part.MaxZ) part.MaxZ = z;
            });
            foreach (Part part in parts) part.Cells = new ulong[part.SizeX * part.SizeY * part.SizeZ];
            VisitAll((label, mask, i, x, y, z) =>
            {
                Part part = partOf[label];
                part.Cells[x - part.MinX + part.SizeX * (y - part.MinY + part.SizeY * (z - part.MinZ))] |= mask;
            });
            return parts;
        }

        delegate void Visitor(int label, ulong mask, int i, int x, int y, int z);

        void VisitAll(Visitor visit)
        {
            for (int z = 0, i = 0; z < nz; z++)
            {
                for (int y = 0; y < ny; y++)
                {
                    for (int x = 0; x < nx; x++, i++)
                    {
                        int label = labels[i];
                        if (label == 0) continue;
                        if (label != Mixed)
                        {
                            visit(label, cells[i], i, x, y, z);
                            continue;
                        }
                        foreach (var part in mixed[i]) visit(part.label, part.mask, i, x, y, z);
                    }
                }
            }
        }

        /// <summary>The samples of a mask that connect, face to face, with its lowest one.</summary>
        static ulong Flood(ulong mask)
        {
            ulong reached = mask & (ulong)-(long)mask;
            while (true)
            {
                ulong next = reached
                    | (reached & ~(FaceX << 3)) << 1 | (reached & ~FaceX) >> 1
                    | (reached & ~(FaceY << 12)) << 4 | (reached & ~FaceY) >> 4
                    | reached << 16 | reached >> 16;
                next &= mask;
                if (next == reached) return reached;
                reached = next;
            }
        }

        internal static int Count(ulong mask)
        {
            if (mask == FoodPiece.Full) return 64;
            mask -= mask >> 1 & 0x5555555555555555UL;
            mask = (mask & 0x3333333333333333UL) + (mask >> 2 & 0x3333333333333333UL);
            mask = mask + (mask >> 4) & 0x0F0F0F0F0F0F0F0FUL;
            return (int)(mask * 0x0101010101010101UL >> 56);
        }
    }
}
