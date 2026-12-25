using System;
using System.Collections.Generic;

namespace Cookin.Simulation
{
    /// <summary>
    /// The outside of a piece as triangles, made by dual contouring. The grid decides what is food;
    /// the stored faces give the exact position and direction of each cut, which keeps edges sharp.
    /// </summary>
    public sealed class PieceSurface
    {
        public Double3[] Positions { get; private set; }
        public Double3[] Normals { get; private set; }
        public int[] SkinTriangles { get; private set; }
        public int[] FleshTriangles { get; private set; }
        public double SkinArea { get; private set; }
        public double FleshArea { get; private set; }
        public double Area => SkinArea + FleshArea;

        struct Crossing
        {
            public Double3 Point, Normal;
            public int Face, Edge;
        }

        const int RegionSize = 8;
        /// <summary>How far outside a face a vertex may lie before it counts as wrong, in metres.</summary>
        const double Tolerance = 0.00002;

        readonly FoodPiece piece;
        readonly int stride, start, mx, my, mz;
        /// <summary>For each block of cells, the faces that pass through it. Most cells are near only one or two.</summary>
        readonly int[][] regions;
        readonly int rx, ry;
        readonly bool[] inside;
        readonly int[] crossingOf;
        readonly int[] vertexOf;
        readonly List<Crossing>[] crossings;
        readonly List<Double3>[] vertices;

        public static PieceSurface Build(FoodPiece piece) => new PieceSurface(piece);

        PieceSurface(FoodPiece piece)
        {
            this.piece = piece;
            // Thin pieces need a finer mesh, or their two sides would fall between the points.
            stride = piece.Solidity > 0.6 ? 4 : piece.Solidity > 0.15 ? 2 : 1;
            start = -Math.Max(1, stride / 2);
            mx = PointsAlong(piece.SizeX);
            my = PointsAlong(piece.SizeY);
            mz = PointsAlong(piece.SizeZ);
            inside = new bool[mx * my * mz];
            crossingOf = new int[3 * inside.Length];
            vertexOf = new int[inside.Length];
            rx = mx / RegionSize + 1;
            ry = my / RegionSize + 1;
            regions = new int[rx * ry * (mz / RegionSize + 1)][];
            crossings = new List<Crossing>[mz];
            vertices = new List<Double3>[mz];

            Workers.For(0, regions.Length, FindFacesNear);
            Workers.For(0, mz, FindInside);
            Workers.For(0, mz, FindCrossings);
            Workers.For(0, mz - 1, PlaceVertices);
            Connect();
        }

        int PointsAlong(int cells) => (cells * 4 - start + stride - 1) / stride + 1;
        int Index(int i, int j, int k) => i + mx * (j + my * k);

        Double3 PointAt(int i, int j, int k) => FoodPiece.SamplePosition(
            piece.OffsetX * 4 + start + stride * i, piece.OffsetY * 4 + start + stride * j, piece.OffsetZ * 4 + start + stride * k);

        void FindFacesNear(int region)
        {
            int i = region % rx * RegionSize, j = region / rx % ry * RegionSize, k = region / (rx * ry) * RegionSize;
            var box = new Box(PointAt(i - 1, j - 1, k - 1), PointAt(i + RegionSize + 1, j + RegionSize + 1, k + RegionSize + 1));
            var near = new List<int>();
            for (int face = 0; face < piece.Faces.Count; face++)
                if (piece.Faces[face].Surface.MayCross(box)) near.Add(face);
            regions[region] = near.ToArray();
        }

        int[] FacesNear(int i, int j, int k) => regions[i / RegionSize + rx * (j / RegionSize + ry * (k / RegionSize))];

        void FindInside(int k)
        {
            for (int j = 0; j < my; j++)
                for (int i = 0; i < mx; i++)
                    inside[Index(i, j, k)] = piece.HasSample(start + stride * i, start + stride * j, start + stride * k);
        }

        void FindCrossings(int k)
        {
            var found = new List<Crossing>();
            for (int j = 0; j < my; j++)
            {
                for (int i = 0; i < mx; i++)
                {
                    int here = Index(i, j, k);
                    if (i + 1 < mx) TryCross(here, here + 1, 0, i, j, k, i + 1, j, k, found);
                    if (j + 1 < my) TryCross(here, here + mx, 1, i, j, k, i, j + 1, k, found);
                    if (k + 1 < mz) TryCross(here, here + mx * my, 2, i, j, k, i, j, k + 1, found);
                }
            }
            crossings[k] = found;
        }

        void TryCross(int a, int b, int axis, int i, int j, int k, int i2, int j2, int k2, List<Crossing> found)
        {
            if (inside[a] == inside[b]) return;
            Double3 from = PointAt(i, j, k), to = PointAt(i2, j2, k2);
            int[] near = FacesNear(i, j, k);
            int face = inside[a] ? piece.FindBoundary(from, to, near, out Double3 point) : piece.FindBoundary(to, from, near, out point);
            found.Add(new Crossing { Point = point, Normal = piece.Faces[face].OutwardNormal(point), Face = face, Edge = 3 * a + axis });
            crossingOf[3 * a + axis] = found.Count;
        }

        void PlaceVertices(int k)
        {
            var placed = new List<Double3>();
            for (int j = 0; j < my - 1; j++)
            {
                for (int i = 0; i < mx - 1; i++)
                {
                    int c = Index(i, j, k), up = mx, over = mx * my;
                    int filled = 0;
                    for (int corner = 0; corner < 8; corner++)
                        if (inside[c + (corner & 1) + (corner >> 1 & 1) * up + (corner >> 2) * over]) filled++;
                    if (filled == 0 || filled == 8) continue;

                    var fit = new PlaneFit();
                    for (int side = 0; side < 4; side++)
                    {
                        int a = side & 1, b = side >> 1;
                        Add(ref fit, k + b, 3 * (c + a * up + b * over));
                        Add(ref fit, k + b, 3 * (c + a + b * over) + 1);
                        Add(ref fit, k, 3 * (c + a + b * up) + 2);
                    }
                    placed.Add(OnTrueEdge(ref fit, FacesNear(i, j, k), PointAt(i, j, k), PointAt(i + 1, j + 1, k + 1)));
                    vertexOf[c] = placed.Count;
                }
            }
            vertices[k] = placed;
        }

        /// <summary>
        /// A cut can clip the corner of a cell without crossing any of its edges. The piece lies on the inner side
        /// of all its faces, so a vertex outside one of them reveals a missed cut, which then joins the fit.
        /// </summary>
        Double3 KeepInside(ref PlaneFit fit, int[] near, Double3 min, Double3 max)
        {
            Double3 vertex = Clamp(fit.Solve(), min, max);
            for (int attempt = 0; attempt < 3; attempt++)
            {
                double deepest = -Tolerance;
                Face missed = default;
                foreach (int index in near)
                {
                    Face face = piece.Faces[index];
                    double depth = face.Depth(vertex);
                    if (depth >= deepest) continue;
                    deepest = depth;
                    missed = face;
                }
                if (missed.Surface == null) break;
                Double3 normal = missed.OutwardNormal(vertex);
                fit.Add(vertex + normal * deepest, normal);
                vertex = Clamp(fit.Solve(), min, max);
            }
            return vertex;
        }

        /// <summary>
        /// Moves a vertex onto the line where two faces meet if that line passes close to its cell. Without this,
        /// triangles would cut across sharp edges and make them look toothed. The line may lie just outside the cell,
        /// because a sharp edge can poke into a cell whose corners are all empty and which has no vertex of its own.
        /// </summary>
        Double3 OnTrueEdge(ref PlaneFit fit, int[] near, Double3 min, Double3 max)
        {
            Double3 vertex = KeepInside(ref fit, near, min, max);
            double reach = max.X - min.X, margin = 0.7 * reach;
            foreach (int index in near)
            {
                Face face = piece.Faces[index];
                double depth = face.Depth(vertex);
                if (depth <= Tolerance || depth > reach) continue;
                Double3 normal = face.OutwardNormal(vertex);
                PlaneFit extended = fit;
                extended.Add(vertex + normal * depth, normal);
                Double3 candidate = extended.Solve();
                bool isClose = candidate.X >= min.X - margin && candidate.Y >= min.Y - margin && candidate.Z >= min.Z - margin
                    && candidate.X <= max.X + margin && candidate.Y <= max.Y + margin && candidate.Z <= max.Z + margin;
                if (!isClose || Math.Abs(face.Depth(candidate)) > 2.0 * Tolerance || !IsOnPiece(candidate, near)) continue;
                fit = extended;
                vertex = candidate;
            }
            return vertex;
        }

        bool IsOnPiece(Double3 point, int[] near)
        {
            foreach (int face in near)
                if (piece.Faces[face].Depth(point) < -2.0 * Tolerance) return false;
            return true;
        }

        static Double3 Clamp(Double3 p, Double3 min, Double3 max) => new Double3(
            Math.Clamp(p.X, min.X, max.X), Math.Clamp(p.Y, min.Y, max.Y), Math.Clamp(p.Z, min.Z, max.Z));

        void Add(ref PlaneFit fit, int layer, int edge)
        {
            int index = crossingOf[edge];
            if (index == 0) return;
            Crossing crossing = crossings[layer][index - 1];
            fit.Add(crossing.Point, crossing.Normal);
        }

        void Connect()
        {
            var firstVertex = new int[mz];
            for (int k = 1; k < mz; k++) firstVertex[k] = firstVertex[k - 1] + vertices[k - 1].Count;
            int total = firstVertex[mz - 1];
            var placed = new Double3[total];
            for (int k = 0; k < mz - 1; k++) vertices[k].CopyTo(placed, firstVertex[k]);

            // Where two faces meet, each gets its own copy of the vertex so shading stays crisp.
            var positions = new List<Double3>(total + total / 4);
            var faceOf = new List<int>(total + total / 4);
            var usual = new int[total];
            var others = new Dictionary<long, int>();
            var skin = new List<int>();
            var flesh = new List<int>();
            var corner = new int[4];

            for (int k = 0; k < mz; k++)
            {
                foreach (Crossing crossing in crossings[k])
                {
                    int axis = crossing.Edge % 3, point = crossing.Edge / 3, row = mx, layer = mx * my;
                    int back1 = axis == 0 ? row : axis == 1 ? layer : 1;
                    int back2 = axis == 0 ? layer : axis == 1 ? 1 : row;
                    corner[0] = point - back1 - back2;
                    corner[1] = point - back2;
                    corner[2] = point;
                    corner[3] = point - back1;
                    for (int n = 0; n < 4; n++)
                    {
                        int vertex = firstVertex[corner[n] / layer] + vertexOf[corner[n]] - 1;
                        corner[n] = CopyFor(vertex, crossing.Face);
                    }
                    if (!inside[point]) (corner[1], corner[3]) = (corner[3], corner[1]);
                    AddQuad(corner, piece.Faces[crossing.Face].IsSkin ? skin : flesh, positions);
                }
            }

            Positions = positions.ToArray();
            Normals = new Double3[Positions.Length];
            Workers.For(0, Positions.Length, i => Normals[i] = piece.Faces[faceOf[i]].OutwardNormal(Positions[i]));
            SkinTriangles = skin.ToArray();
            FleshTriangles = flesh.ToArray();
            SkinArea = AreaOf(SkinTriangles);
            FleshArea = AreaOf(FleshTriangles);

            int CopyFor(int vertex, int face)
            {
                int copy = usual[vertex] - 1;
                if (copy >= 0 && faceOf[copy] == face) return copy;
                long key = (long)vertex << 32 | (uint)face;
                if (copy >= 0 && others.TryGetValue(key, out int other)) return other;
                positions.Add(placed[vertex]);
                faceOf.Add(face);
                if (copy < 0) usual[vertex] = positions.Count;
                else others[key] = positions.Count - 1;
                return positions.Count - 1;
            }
        }

        static void AddQuad(int[] q, List<int> triangles, List<Double3> p)
        {
            // Splitting along the shorter diagonal avoids long thin triangles.
            bool swap = (p[q[0]] - p[q[2]]).Length > (p[q[1]] - p[q[3]]).Length;
            int a = swap ? 1 : 0;
            triangles.Add(q[a]);
            triangles.Add(q[a + 1]);
            triangles.Add(q[a + 2 & 3]);
            triangles.Add(q[a]);
            triangles.Add(q[a + 2 & 3]);
            triangles.Add(q[a + 3 & 3]);
        }

        double AreaOf(int[] t)
        {
            double sum = 0.0;
            for (int i = 0; i < t.Length; i += 3)
                sum += 0.5 * Double3.Cross(Positions[t[i + 1]] - Positions[t[i]], Positions[t[i + 2]] - Positions[t[i]]).Length;
            return sum;
        }

        /// <summary>Volume enclosed by the triangles. Only a check: the grid holds the real volume.</summary>
        public double EnclosedVolume() => SignedVolume(SkinTriangles) + SignedVolume(FleshTriangles);

        double SignedVolume(int[] t)
        {
            double sum = 0.0;
            for (int i = 0; i < t.Length; i += 3)
                sum += Double3.Dot(Positions[t[i]], Double3.Cross(Positions[t[i + 1]], Positions[t[i + 2]])) / 6.0;
            return sum;
        }

        /// <summary>Finds the point that best lies on several planes at once, which is the corner where cuts meet.</summary>
        struct PlaneFit
        {
            const double Pull = 0.01;
            double xx, yy, zz, xy, xz, yz, dx, dy, dz;
            Double3 sum;
            int count;

            public void Add(Double3 point, Double3 normal)
            {
                double distance = Double3.Dot(point, normal);
                xx += normal.X * normal.X;
                yy += normal.Y * normal.Y;
                zz += normal.Z * normal.Z;
                xy += normal.X * normal.Y;
                xz += normal.X * normal.Z;
                yz += normal.Y * normal.Z;
                dx += normal.X * distance;
                dy += normal.Y * distance;
                dz += normal.Z * distance;
                sum += point;
                count++;
            }

            public Double3 Solve()
            {
                Double3 mean = sum * (1.0 / count);
                double a = xx + Pull, b = yy + Pull, c = zz + Pull;
                double rx = dx - (xx * mean.X + xy * mean.Y + xz * mean.Z);
                double ry = dy - (xy * mean.X + yy * mean.Y + yz * mean.Z);
                double rz = dz - (xz * mean.X + yz * mean.Y + zz * mean.Z);
                double m00 = b * c - yz * yz, m01 = xz * yz - xy * c, m02 = xy * yz - xz * b;
                double m11 = a * c - xz * xz, m12 = xy * xz - a * yz, m22 = a * b - xy * xy;
                double scale = 1.0 / (a * m00 + xy * m01 + xz * m02);
                return new Double3(
                    mean.X + scale * (m00 * rx + m01 * ry + m02 * rz),
                    mean.Y + scale * (m01 * rx + m11 * ry + m12 * rz),
                    mean.Z + scale * (m02 * rx + m12 * ry + m22 * rz));
            }
        }
    }
}
