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
        double steamFlux;
        Vessel fryer;

        /// <summary>The state at every vertex, for the food shader.</summary>
        public readonly Vector4[] Look;
        public PieceReading Reading { get; private set; }
        /// <summary>The same, counting the oil that would cling to it if it came out of the oil now.</summary>
        public PieceReading LiftedOut { get; private set; }
        /// <summary>Oil still on the outside, in kg.</summary>
        public double OilOutside { get; private set; }
        /// <summary>Steam leaving right now, in kg/s.</summary>
        public double SteamRate { get; private set; }
        /// <summary>The pot or pan whose oil it last touched, and what it took from there in the last stretch, in kg.</summary>
        public Vessel Fryer => fryer;
        public double OilTaken { get; private set; }

        public PieceCooking(FoodPiece food, PieceSurface surface, PieceHull hull)
        {
            Grid = new CookingGrid(food, surface, hull);
            touching = new Exposure[Grid.Patches.Count];
            nodeOfVertex = new int[surface.Positions.Length];
            for (int i = 0; i < nodeOfVertex.Length; i++) nodeOfVertex[i] = Grid.NodeUnder(surface.Positions[i], surface.Normals[i]);
            Look = new Vector4[nodeOfVertex.Length];
            Describe();
        }

        /// <summary>Cooks for a short time where it lies. Returns the heat it took in, in joules.</summary>
        public double Advance(Kitchen kitchen, Placement place, double seconds, double potLevel)
        {
            kitchen.Expose(Grid.Patches, place, steamFlux, potLevel, touching);
            foreach (Exposure spot in touching)
            {
                if (!spot.IsOil) continue;
                fryer = kitchen.SpotOf(place.ToKitchen(Grid.Piece.CentreOfMass)) == Spot.Pan ? kitchen.Pan : kitchen.Pot;
                break;
            }
            double heat = Grid.HeatIn, steam = Grid.SteamMass, oil = Grid.OilTaken;
            Grid.Advance(seconds, touching);
            OilTaken = Grid.OilTaken - oil;
            SteamRate = (Grid.SteamMass - steam) / seconds;
            // Smoothed, because the bubbles from the last moment are still stirring the oil in this one.
            steamFlux += (SteamRate / Grid.Area - steamFlux) * (1.0 - Math.Exp(-seconds / 2.0));
            return Grid.HeatIn - heat;
        }

        /// <summary>Works out what to show.</summary>
        public void Describe()
        {
            Reading = Grid.Summary();
            OilOutside = Grid.OilOutside;
            LiftedOut = Reading.WithMoreOil(Grid.OilAboutToCling);
            for (int i = 0; i < Look.Length; i++) Look[i] = FoodPalette.Pack(Grid.ReadingOf(nodeOfVertex[i]));
        }
    }
}
