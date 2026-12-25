using System;
using Cookin.Rendering;
using Cookin.Simulation;
using UnityEngine;

namespace Cookin.Interaction
{
    /// <summary>The live cooking state of one piece in the kitchen. Built and moved forward on background threads.</summary>
    public sealed class PieceCooking
    {
        public readonly CookingGrid Grid;
        readonly Exposure[] touching;
        readonly int[] nodeOfVertex;
        readonly double area;
        double steamFlux;

        /// <summary>The state at every vertex, for the food shader.</summary>
        public readonly Vector4[] Look;
        public PieceReading Reading { get; private set; }
        /// <summary>Steam leaving right now, in kg/s.</summary>
        public double SteamRate { get; private set; }

        public PieceCooking(FoodPiece food, PieceSurface surface)
        {
            Grid = new CookingGrid(food, surface);
            touching = new Exposure[Grid.Patches.Count];
            area = surface.Area;
            nodeOfVertex = new int[surface.Positions.Length];
            for (int i = 0; i < nodeOfVertex.Length; i++) nodeOfVertex[i] = Grid.NodeUnder(surface.Positions[i], surface.Normals[i]);
            Look = new Vector4[nodeOfVertex.Length];
            Describe();
        }

        /// <summary>Cooks for a short time where it lies. Returns the heat it took in, in joules.</summary>
        public double Advance(Kitchen kitchen, Placement place, double seconds, double potLevel)
        {
            kitchen.Expose(Grid.Patches, place, steamFlux, potLevel, touching);
            double heat = Grid.HeatIn, steam = Grid.SteamMass;
            Grid.Advance(seconds, touching);
            SteamRate = (Grid.SteamMass - steam) / seconds;
            // Smoothed, because the bubbles from the last moment are still stirring the oil in this one.
            steamFlux += (SteamRate / area - steamFlux) * (1.0 - Math.Exp(-seconds / 2.0));
            return Grid.HeatIn - heat;
        }

        /// <summary>Works out what to show.</summary>
        public void Describe()
        {
            Reading = Grid.Summary();
            for (int i = 0; i < Look.Length; i++) Look[i] = FoodPalette.Pack(Grid.ReadingOf(nodeOfVertex[i]));
        }
    }
}
