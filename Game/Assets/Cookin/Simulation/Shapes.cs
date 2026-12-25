using System;

namespace Cookin.Simulation
{
    /// <summary>Exact shapes, cut out of a potato with the same tools the player has.</summary>
    public static class Shapes
    {
        /// <summary>Middle of the first potato, on a cell boundary so that whole-millimetre blocks come out exact.</summary>
        static readonly Double3 Middle = new Double3(0.0, 0.003, 0.0);
        static readonly Double3 Along = new Double3(1, 0, 0), Up = new Double3(0, 1, 0), Across = new Double3(0, 0, 1);

        /// <summary>A block of pure flesh. Sizes in metres; it must fit inside a potato of 100 x 68 x 60 mm.</summary>
        public static FoodPiece Block(int id, PotatoKind kind, double length, double height, double width)
        {
            FoodPiece piece = Slab(id, kind, Along, length);
            piece = Trim(piece, Up, height);
            return Renamed(Trim(piece, Across, width), id);
        }

        /// <summary>A slice across the potato, with skin around the edge.</summary>
        public static FoodPiece Slice(int id, PotatoKind kind, double thickness) => Renamed(Slab(id, kind, Along, thickness), id);

        /// <summary>A six-petalled flower with a hollow centre, carved to weigh what is asked.</summary>
        /// <param name="kilograms">About 0.006 to 0.0105 works.</param>
        public static FoodPiece Flower(int id, PotatoKind kind, double kilograms)
        {
            const double thickness = 0.008, reach = 0.019;
            FoodPiece plate = Slab(id, kind, Up, thickness);
            for (int side = 0; side < 6; side++)
            {
                Double3 outward = Spoke(side);
                int next = id + 1;
                plate = Kept(plate, PlaneSurface.Through(Middle + outward * reach, outward), ref next);
            }
            int spare = id + 1;
            plate = Kept(plate, new SphereSurface(Middle + Up * (0.5 * thickness + 0.007), 0.010), ref spare);

            // Deeper cuts between the petals leave less food, so the right depth can be closed in on.
            FoodPiece flower = plate;
            double low = 0.002, high = 0.010;
            for (int i = 0; i < 14; i++)
            {
                double radius = 0.5 * (low + high);
                flower = plate;
                for (int side = 0; side < 6; side++)
                {
                    int next = id + 1;
                    flower = Kept(flower, new SphereSurface(Middle + Spoke(side) * (reach + 0.001), radius), ref next);
                }
                if (flower.Mass > kilograms) low = radius;
                else high = radius;
            }
            return Renamed(flower, id);
        }

        static Double3 Spoke(int side)
        {
            double angle = side * Math.PI / 3.0;
            return Along * Math.Cos(angle) + Across * Math.Sin(angle);
        }

        static FoodPiece Slab(int id, PotatoKind kind, Double3 axis, double thickness) =>
            Trim(FoodPiece.CreatePotato(id, new PotatoShape(), kind), axis, thickness);

        static FoodPiece Trim(FoodPiece piece, Double3 axis, double thickness)
        {
            int next = piece.Id + 1;
            piece = Kept(piece, PlaneSurface.Through(Middle + axis * (0.5 * thickness), axis), ref next);
            return Kept(piece, PlaneSurface.Through(Middle - axis * (0.5 * thickness), axis * -1.0), ref next);
        }

        static FoodPiece Kept(FoodPiece piece, Surface tool, ref int next) => Cutter.Apply(piece, tool, ref next, true, 0.0).Kept[0];

        static FoodPiece Renamed(FoodPiece piece, int id) => new FoodPiece(id, 0, piece.Kind, piece.Condition, piece.Faces,
            piece.OffsetX, piece.OffsetY, piece.OffsetZ, piece.SizeX, piece.SizeY, piece.SizeZ, piece.Cells);
    }
}
