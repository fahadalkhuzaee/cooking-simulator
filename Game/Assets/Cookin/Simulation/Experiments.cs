using System;
using System.Collections.Generic;
using System.Linq;

namespace Cookin.Simulation
{
    /// <summary>Food cut exactly, ready to compare.</summary>
    public sealed class Experiment
    {
        public readonly string Name, Question, FirstStep;
        public readonly IReadOnlyList<Func<int, FoodPiece>> Pieces;

        Experiment(string name, string question, string firstStep, params Func<int, FoodPiece>[] pieces)
        {
            Name = name;
            Question = question;
            FirstStep = firstStep;
            Pieces = pieces;
        }

        static readonly PotatoKind Usual = PotatoKind.AllRound;

        static Func<int, FoodPiece> Cube(double millimetres, PotatoKind kind = null) =>
            id => Shapes.Block(id, kind ?? Usual, millimetres * 0.001, millimetres * 0.001, millimetres * 0.001);

        static Func<int, FoodPiece> Fry => id => Shapes.Block(id, Usual, 0.080, 0.010, 0.010);
        static Func<int, FoodPiece> Slice(double millimetres) => id => Shapes.Slice(id, Usual, millimetres * 0.001);

        public static readonly IReadOnlyList<Experiment> All = new[]
        {
            new Experiment("Same weight, three shapes", "A cube, a chip and a carved flower weigh the same. Which cooks first?",
                "Cut a 20 mm cube, a 10 × 10 × 80 mm chip and a carved flower, all 8.6 g.",
                Cube(20), Fry, id => Shapes.Flower(id, Usual, 8e-6 * Usual.Density.Value)),
            new Experiment("Four cube sizes", "Twice as wide takes how much longer?",
                "Cut cubes of 10, 20, 30 and 40 mm.", Cube(10), Cube(20), Cube(30), Cube(40)),
            new Experiment("Kitchen check", "The 40 mm and 20 mm cubes to boil in your own kitchen, with a thermometer in the middle.",
                "Cut a 40 mm cube and a 20 mm cube.", Cube(40), Cube(20)),
            new Experiment("A handful of chips", "Eight equal chips for the pan or the oil.",
                "Cut 8 chips of 10 × 10 × 80 mm.", Enumerable.Repeat(Fry, 8).ToArray()),
            new Experiment("Boil, steam, bake, air-fry", "Four equal chips, one for each way. Which dries, which browns, which gains weight?",
                "Cut 4 chips of 10 × 10 × 80 mm.", Fry, Fry, Fry, Fry),
            new Experiment("Four more ways to cook", "The same cube in the microwave, under the grill, under pressure and in the warm bath. Where does each one get hot first?",
                "Cut 4 cubes of 30 mm.", Cube(30), Cube(30), Cube(30), Cube(30)),
            new Experiment("Warm it first", "Keep one cube in the bath at 65 °C for 30 minutes, then boil both. Which one stays firmer?",
                "Cut 2 cubes of 20 mm.", Cube(20), Cube(20)),
            new Experiment("Thin and thick slices", "3, 6, 12 and 20 mm. Which gets a crust and still a soft middle?",
                "Cut slices of 3, 6, 12 and 20 mm.", Slice(3), Slice(6), Slice(12), Slice(20)),
            new Experiment("Three kinds of potato", "Equal 30 mm cubes of waxy, all-round and floury potato.",
                "Cut a 30 mm cube from each of three kinds of potato.", PotatoKind.All.Select(kind => Cube(30, kind)).ToArray())
        };
    }
}
