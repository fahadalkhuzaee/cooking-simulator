using System.Collections.Generic;
using System.IO;

namespace Cookin.Simulation
{
    /// <summary>Saves a piece exactly: every sample and every cut face.</summary>
    public static class PieceFile
    {
        enum Kind : byte
        {
            Potato,
            Plane,
            Sphere,
            Peel,
            Peeled
        }

        public static void Write(BinaryWriter w, FoodPiece piece)
        {
            w.Write(piece.Id);
            w.Write(piece.ParentId);
            w.Write(piece.Kind.Index);
            w.Write(piece.Faces.Count);
            foreach (Face face in piece.Faces)
            {
                w.Write(face.InsideSurface);
                w.Write(face.IsSkin);
                WriteSurface(w, face.Surface);
            }
            w.Write(piece.OffsetX);
            w.Write(piece.OffsetY);
            w.Write(piece.OffsetZ);
            w.Write(piece.SizeX);
            w.Write(piece.SizeY);
            w.Write(piece.SizeZ);
            foreach (ulong cell in piece.Cells) w.Write(cell);
            Condition condition = piece.Condition;
            w.Write(condition.Length);
            foreach (double value in condition.Temperature) w.Write(value);
            foreach (double value in condition.Water) w.Write(value);
            foreach (float value in condition.Starch) w.Write(value);
            foreach (float value in condition.Firmness) w.Write(value);
            foreach (float value in condition.Browning) w.Write(value);
            foreach (float value in condition.Oil) w.Write(value);
            foreach (float value in condition.Film) w.Write(value);
            foreach (float value in condition.Firmed) w.Write(value);
        }

        /// <param name="withOil">False for files made before food could take up oil.</param>
        /// <param name="withFirming">False for files made before warmth could firm food.</param>
        public static FoodPiece Read(BinaryReader r, bool withOil = true, bool withFirming = true)
        {
            int id = r.ReadInt32(), parentId = r.ReadInt32();
            PotatoKind kind = PotatoKind.All[r.ReadInt32()];
            var faces = new List<Face>();
            for (int left = r.ReadInt32(); left > 0; left--)
            {
                bool insideSurface = r.ReadBoolean(), isSkin = r.ReadBoolean();
                faces.Add(new Face(ReadSurface(r), insideSurface, isSkin));
            }
            int ox = r.ReadInt32(), oy = r.ReadInt32(), oz = r.ReadInt32();
            int nx = r.ReadInt32(), ny = r.ReadInt32(), nz = r.ReadInt32();
            var cells = new ulong[nx * ny * nz];
            for (int i = 0; i < cells.Length; i++) cells[i] = r.ReadUInt64();
            int length = r.ReadInt32();
            if (length != 1 && length != cells.Length) throw new InvalidDataException("Wrong number of cells.");
            var condition = new Condition(ReadDoubles(r, length), ReadDoubles(r, length), ReadFloats(r, length), ReadFloats(r, length), ReadFloats(r, length),
                withOil ? ReadFloats(r, length) : new float[length], withOil ? ReadFloats(r, length) : new float[length],
                withFirming ? ReadFloats(r, length) : new float[length]);
            return new FoodPiece(id, parentId, kind, condition, faces, ox, oy, oz, nx, ny, nz, cells);
        }

        static double[] ReadDoubles(BinaryReader r, int length)
        {
            var values = new double[length];
            for (int i = 0; i < length; i++) values[i] = r.ReadDouble();
            return values;
        }

        static float[] ReadFloats(BinaryReader r, int length)
        {
            var values = new float[length];
            for (int i = 0; i < length; i++) values[i] = r.ReadSingle();
            return values;
        }

        static void WriteSurface(BinaryWriter w, Surface surface)
        {
            switch (surface)
            {
                case PotatoSurface potato:
                    w.Write((byte)Kind.Potato);
                    w.Write(potato.Shape.Seed);
                    w.Write(potato.Shape.Size);
                    break;
                case PeeledSurface peeled:
                    w.Write((byte)Kind.Peeled);
                    w.Write(peeled.Shape.Seed);
                    w.Write(peeled.Shape.Size);
                    w.Write(peeled.Depth);
                    break;
                case PlaneSurface plane:
                    w.Write((byte)Kind.Plane);
                    WritePoint(w, plane.Normal);
                    w.Write(plane.Offset);
                    break;
                case SphereSurface sphere:
                    w.Write((byte)Kind.Sphere);
                    WritePoint(w, sphere.Centre);
                    w.Write(sphere.Radius);
                    break;
                case PeelSurface peel:
                    w.Write((byte)Kind.Peel);
                    WritePoint(w, peel.Start);
                    WritePoint(w, peel.Along);
                    WritePoint(w, peel.Outward);
                    w.Write(peel.Length);
                    w.Write(peel.HalfWidth);
                    w.Write(peel.Heights.Length);
                    foreach (double height in peel.Heights) w.Write(height);
                    break;
                default:
                    throw new InvalidDataException($"Cannot save a {surface.GetType().Name}.");
            }
        }

        static Surface ReadSurface(BinaryReader r)
        {
            var kind = (Kind)r.ReadByte();
            switch (kind)
            {
                case Kind.Potato: return new PotatoSurface(new PotatoShape(r.ReadInt32(), r.ReadDouble()));
                case Kind.Peeled: return new PeeledSurface(new PotatoShape(r.ReadInt32(), r.ReadDouble()), r.ReadDouble());
                case Kind.Plane: return new PlaneSurface(ReadPoint(r), r.ReadDouble());
                case Kind.Sphere: return new SphereSurface(ReadPoint(r), r.ReadDouble());
                case Kind.Peel:
                    Double3 start = ReadPoint(r), along = ReadPoint(r), outward = ReadPoint(r);
                    double length = r.ReadDouble(), halfWidth = r.ReadDouble();
                    var heights = new double[r.ReadInt32()];
                    for (int i = 0; i < heights.Length; i++) heights[i] = r.ReadDouble();
                    return new PeelSurface(start, along, outward, length, halfWidth, heights);
                default: throw new InvalidDataException($"Unknown surface {kind}.");
            }
        }

        static void WritePoint(BinaryWriter w, Double3 p)
        {
            w.Write(p.X);
            w.Write(p.Y);
            w.Write(p.Z);
        }

        static Double3 ReadPoint(BinaryReader r) => new Double3(r.ReadDouble(), r.ReadDouble(), r.ReadDouble());
    }
}
