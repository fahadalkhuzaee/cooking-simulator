using System;
using System.Collections.Generic;

namespace Cookin.Simulation
{
    public sealed class CutResult
    {
        /// <summary>Why nothing was cut, in words for the player. Null when the cut was made.</summary>
        public string Refusal { get; private set; }
        /// <summary>What stays outside the tool, largest first.</summary>
        public List<FoodPiece> Kept { get; } = new List<FoodPiece>();
        /// <summary>What the tool took away, largest first.</summary>
        public List<FoodPiece> Removed { get; } = new List<FoodPiece>();
        public bool Succeeded => Refusal == null;
        /// <summary>True when the tool passed the piece by, which is not a refusal worth explaining if other food was cut.</summary>
        public bool Missed { get; private set; }

        internal static CutResult Refused(string reason, bool missed = false) => new CutResult { Refusal = reason, Missed = missed };
    }

    /// <summary>Applies any tool to a piece. Every tool is the same operation: food inside its shape is separated from the rest.</summary>
    public static class Cutter
    {
        public const double SmallestPieceKilograms = 0.00005;
        const double CellHalfDiagonal = 0.8661 * FoodPiece.CellSize;

        /// <param name="keepIdentity">True when the largest kept part is still the same piece, as after carving.</param>
        public static CutResult Apply(FoodPiece piece, Surface tool, ref int nextId, bool keepIdentity = false,
            double smallestPiece = SmallestPieceKilograms)
        {
            var kept = new ulong[piece.Cells.Length];
            var removed = new ulong[piece.Cells.Length];
            Workers.For(0, piece.SizeZ, z => SplitLayer(piece, tool, z, kept, removed));

            List<Separation.Part> removedParts = null;
            List<Separation.Part> keptParts = null;
            Workers.Both(
                () => keptParts = Separation.Find(kept, piece.SizeX, piece.SizeY, piece.SizeZ),
                () => removedParts = Separation.Find(removed, piece.SizeX, piece.SizeY, piece.SizeZ));

            if (removedParts.Count == 0) return CutResult.Refused("The tool does not touch this piece.", true);
            if (keptParts.Count == 0) return CutResult.Refused("The tool would take the whole piece.", true);
            double lightest = Math.Min(LightestOf(keptParts), LightestOf(removedParts)) * piece.Density;
            if (lightest < smallestPiece)
                return CutResult.Refused($"That would leave a crumb of {lightest * 1000.0:F3} g. The smallest piece allowed is {smallestPiece * 1000.0:F2} g.");

            var result = new CutResult();
            int firstId = nextId;
            nextId += keptParts.Count + removedParts.Count;
            AddPieces(piece, keptParts, new Face(tool, false, false), firstId, keepIdentity, result.Kept);
            AddPieces(piece, removedParts, new Face(tool, true, false), firstId + keptParts.Count, false, result.Removed);
            return result;
        }

        static void SplitLayer(FoodPiece piece, Surface tool, int z, ulong[] kept, ulong[] removed)
        {
            int i = piece.SizeX * piece.SizeY * z;
            for (int y = 0; y < piece.SizeY; y++)
            {
                for (int x = 0; x < piece.SizeX; x++, i++)
                {
                    ulong food = piece.Cells[i];
                    if (food == 0) continue;
                    int cx = piece.OffsetX + x, cy = piece.OffsetY + y, cz = piece.OffsetZ + z;
                    double depth = tool.Value(new Double3(cx + 0.5, cy + 0.5, cz + 0.5) * FoodPiece.CellSize);
                    ulong taken = depth > CellHalfDiagonal ? food
                        : depth < -CellHalfDiagonal ? 0UL
                        : food & FoodPiece.SamplesInside(tool, cx, cy, cz);

                    // What is kept is whatever was not taken, so nothing can be lost or counted twice.
                    removed[i] = taken;
                    kept[i] = food ^ taken;
                }
            }
        }

        static double LightestOf(List<Separation.Part> parts) => parts[parts.Count - 1].Samples * FoodPiece.SampleVolume;

        static void AddPieces(FoodPiece parent, List<Separation.Part> parts, Face cut, int firstId, bool keepIdentity, List<FoodPiece> pieces)
        {
            var faces = new List<Face>(parent.Faces) { cut };
            var made = new FoodPiece[parts.Count];
            Workers.For(0, parts.Count, i =>
            {
                Separation.Part part = parts[i];
                bool same = keepIdentity && i == 0;
                made[i] = new FoodPiece(same ? parent.Id : firstId + i, same ? parent.ParentId : parent.Id,
                    parent.Kind, parent.Condition.Of(parent, part), faces,
                    parent.OffsetX + part.MinX, parent.OffsetY + part.MinY, parent.OffsetZ + part.MinZ,
                    part.SizeX, part.SizeY, part.SizeZ, part.Cells);
            });
            pieces.AddRange(made);
        }
    }
}
