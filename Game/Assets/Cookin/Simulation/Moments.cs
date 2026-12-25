namespace Cookin.Simulation
{
    /// <summary>Mass properties summed over every sample of a piece.</summary>
    internal readonly struct Moments
    {
        public readonly long Count;
        public readonly double Solidity;
        readonly double x, y, z, xx, yy, zz, xy, xz, yz;

        public Moments(FoodPiece piece)
        {
            long count = 0;
            int occupied = 0, full = 0;
            x = y = z = xx = yy = zz = xy = xz = yz = 0.0;
            for (int cz = 0, i = 0; cz < piece.SizeZ; cz++)
            {
                for (int cy = 0; cy < piece.SizeY; cy++)
                {
                    for (int cx = 0; cx < piece.SizeX; cx++, i++)
                    {
                        ulong mask = piece.Cells[i];
                        if (mask == 0) continue;
                        occupied++;
                        double px = 4 * (piece.OffsetX + cx), py = 4 * (piece.OffsetY + cy), pz = 4 * (piece.OffsetZ + cz);
                        if (mask == FoodPiece.Full)
                        {
                            full++;
                            count += 64;
                            px += 2.0;
                            py += 2.0;
                            pz += 2.0;
                            x += 64.0 * px;
                            y += 64.0 * py;
                            z += 64.0 * pz;
                            // Four samples one apart have a variance of 1.25 about their middle.
                            xx += 64.0 * (px * px + 1.25);
                            yy += 64.0 * (py * py + 1.25);
                            zz += 64.0 * (pz * pz + 1.25);
                            xy += 64.0 * px * py;
                            xz += 64.0 * px * pz;
                            yz += 64.0 * py * pz;
                            continue;
                        }
                        for (int bit = 0; bit < 64; bit++)
                        {
                            if ((mask >> bit & 1UL) == 0) continue;
                            double sx = px + (bit & 3) + 0.5, sy = py + ((bit >> 2) & 3) + 0.5, sz = pz + (bit >> 4) + 0.5;
                            count++;
                            x += sx;
                            y += sy;
                            z += sz;
                            xx += sx * sx;
                            yy += sy * sy;
                            zz += sz * sz;
                            xy += sx * sy;
                            xz += sx * sz;
                            yz += sy * sz;
                        }
                    }
                }
            }
            Count = count;
            Solidity = occupied == 0 ? 0.0 : full / (double)occupied;
        }

        public Double3 Centre => new Double3(x, y, z) * (FoodPiece.SampleSize / Count);

        public double[] Inertia(double density)
        {
            // Each sample is itself a small cube, which adds 1/12 to its own spread.
            double own = Count / 12.0;
            double varX = xx - x * x / Count + own, varY = yy - y * y / Count + own, varZ = zz - z * z / Count + own;
            double scale = density * FoodPiece.SampleVolume * FoodPiece.SampleSize * FoodPiece.SampleSize;
            return new[]
            {
                scale * (varY + varZ), scale * (varX + varZ), scale * (varX + varY),
                -scale * (xy - x * y / Count), -scale * (xz - x * z / Count), -scale * (yz - y * z / Count)
            };
        }
    }
}
