using System;

namespace Cookin.Simulation
{
    /// <summary>
    /// What cooking has done to a piece, cell by cell. Never changes once made. Each list has one value per cell,
    /// or a single value when the whole piece is still the same throughout.
    /// </summary>
    public sealed class Condition
    {
        /// <summary>In C.</summary>
        internal readonly double[] Temperature;
        /// <summary>Water left, as a share of the water it had when raw.</summary>
        internal readonly double[] Water;
        /// <summary>Share of the starch that has gelatinised, 0 to 1.</summary>
        internal readonly float[] Starch;
        /// <summary>Firmness compared with raw, 1 to 0.</summary>
        internal readonly float[] Firmness;
        /// <summary>Darkening of the surface, 0 for none. Lightness falls as exp(-darkening).</summary>
        internal readonly float[] Browning;
        /// <summary>Oil in the pores, and oil on the outside, in kg per kg of dry matter.</summary>
        internal readonly float[] Oil, Film;
        /// <summary>How far warmth has firmed it, 0 to 1. Firmed food softens more slowly.</summary>
        internal readonly float[] Firmed;

        internal Condition(double[] temperature, double[] water, float[] starch, float[] firmness, float[] browning, float[] oil, float[] film, float[] firmed)
        {
            int length = temperature.Length;
            if (water.Length != length || starch.Length != length || firmness.Length != length || browning.Length != length || oil.Length != length || film.Length != length || firmed.Length != length)
                throw new ArgumentException("Every list must have one value per cell.");
            Temperature = temperature;
            Water = water;
            Starch = starch;
            Firmness = firmness;
            Browning = browning;
            Oil = oil;
            Film = film;
            Firmed = firmed;
        }

        internal bool IsUniform => Temperature.Length == 1;
        internal int Length => Temperature.Length;

        internal static Condition Fresh(double temperature) =>
            new Condition(new[] { temperature }, new[] { 1.0 }, new[] { 0f }, new[] { 1f }, new[] { 0f }, new[] { 0f }, new[] { 0f }, new[] { 0f });

        /// <summary>The part of this that belongs to a piece cut out of the grid. Cutting changes nothing inside a cell.</summary>
        internal Condition Of(FoodPiece parent, Separation.Part part)
        {
            if (IsUniform) return this;
            return new Condition(Crop(Temperature), Crop(Water), Crop(Starch), Crop(Firmness), Crop(Browning), Crop(Oil), Crop(Film), Crop(Firmed));

            T[] Crop<T>(T[] all)
            {
                var cropped = new T[part.Cells.Length];
                for (int z = 0; z < part.SizeZ; z++)
                    for (int y = 0; y < part.SizeY; y++)
                        Array.Copy(all, part.MinX + parent.SizeX * (part.MinY + y + parent.SizeY * (part.MinZ + z)),
                            cropped, part.SizeX * (y + part.SizeY * z), part.SizeX);
                return cropped;
            }
        }
    }
}
