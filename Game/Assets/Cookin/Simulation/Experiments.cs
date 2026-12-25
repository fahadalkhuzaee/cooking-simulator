using System;
using System.Collections.Generic;
using System.Linq;

namespace Cookin.Simulation
{
    /// <summary>Food cut exactly, ready to compare.</summary>
    public sealed class Experiment
    {
        /// <summary>Food that belongs together, and how to make it. The number is the one for its first piece.</summary>
        public readonly struct Item
        {
            public readonly string Name;
            public readonly Func<int, List<Share>> Make;

            public Item(string name, Func<int, List<Share>> make)
            {
                Name = name;
                Make = make;
            }
        }

        public readonly string Name, Question, FirstStep;
        public readonly IReadOnlyList<Item> Items;

        Experiment(string name, string question, string firstStep, params Item[] items)
        {
            Name = name;
            Question = question;
            FirstStep = firstStep;
            Items = items;
        }

        static Item One(string name, Func<int, FoodPiece> make) => new Item(name, id => new List<Share> { new Share(make(id), 1) });

        static readonly PotatoKind Usual = PotatoKind.AllRound;

        static Item Cube(double millimetres, PotatoKind kind = null) =>
            One(kind == null ? $"{millimetres:F0} mm cube" : $"{kind.Name} cube", id => Shapes.Block(id, kind ?? Usual, millimetres * 0.001, millimetres * 0.001, millimetres * 0.001));

        static Item Chip => One("Chip", id => Shapes.Block(id, Usual, 0.080, 0.010, 0.010));
        static Item Slice(double millimetres) => One($"{millimetres:F0} mm slice", id => Shapes.Slice(id, Usual, millimetres * 0.001));
        static Item Weighed(string cut, double kilograms) => new Item(cut, id => Portion.Spread(Portion.Make(Usual, NamedCut.Called(cut), kilograms, ref id), ref id));

        public static readonly IReadOnlyList<Experiment> All = new[]
        {
            new Experiment("Same weight, three cuts", "A large cube, a chip and a little heap of small dice weigh the same. Which cooks first?",
                "Cut a 20 mm cube, a 10 × 10 × 80 mm chip and small dice, 8.6 g of each.",
                Cube(20), Chip, Weighed("Small dice", 8e-6 * Usual.Density.Value)),
            new Experiment("Four cube sizes", "Twice as wide takes how much longer?",
                "Cut cubes of 10, 20, 30 and 40 mm.", Cube(10), Cube(20), Cube(30), Cube(40)),
            new Experiment("Kitchen check", "The 40 mm and 20 mm cubes to boil in your own kitchen, with a thermometer in the middle.",
                "Cut a 40 mm cube and a 20 mm cube.", Cube(40), Cube(20)),
            new Experiment("A handful of chips", "Eight equal chips for the pan or the oil.",
                "Cut 8 chips of 10 × 10 × 80 mm.", Enumerable.Repeat(Chip, 8).ToArray()),
            new Experiment("Boil, steam, bake, air-fry", "Four equal chips, one for each way. Which dries, which browns, which gains weight?",
                "Cut 4 chips of 10 × 10 × 80 mm.", Chip, Chip, Chip, Chip),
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
