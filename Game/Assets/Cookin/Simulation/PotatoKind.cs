using System;
using System.Collections.Generic;

namespace Cookin.Simulation
{
    /// <summary>A type of potato. Types differ in how much of them is water, and so in how heavy they are for their size.</summary>
    public sealed class PotatoKind
    {
        public readonly string Name, Description;
        public readonly PhysicalValue Water, Density;

        public PotatoKind(string name, string description, PhysicalValue water, PhysicalValue density)
        {
            Name = name;
            Description = description;
            Water = water;
            Density = density;
        }

        /// <summary>The potato the brief's heat values refer to.</summary>
        public static readonly PotatoKind AllRound = new PotatoKind("All-round", "76% water", RawPotato.WaterFraction, RawPotato.Density);

        const string Varieties = "Dry matter of 20 UK varieties, Food Chem 2015, doi 10.1016/j.foodchem.2015.02.103, Table 1";
        const string Gravity = "US rule 7 CFR 51.3417, table of specific gravity and solids";

        public static readonly PotatoKind Waxy = new PotatoKind("Waxy", "82% water, for boiling and salads",
            new PhysicalValue(1.0 - 0.177, "share of mass", Varieties, "Harmony, a boiling variety", DataStatus.Literature),
            new PhysicalValue(1066.0, "kg/m3", Gravity, "17.7% solids", DataStatus.Literature));

        public static readonly PotatoKind Floury = new PotatoKind("Floury", "76% water, for chips and mash",
            new PhysicalValue(1.0 - 0.241, "share of mass", Varieties, "Maris Piper and King Edward", DataStatus.Literature),
            new PhysicalValue(1095.0, "kg/m3", Gravity, "24.1% solids", DataStatus.Literature));

        public static readonly IReadOnlyList<PotatoKind> All = new[] { AllRound, Waxy, Floury };

        public int Index
        {
            get
            {
                for (int i = 0; i < All.Count; i++)
                    if (All[i] == this) return i;
                throw new InvalidOperationException("Only the kinds in the list can be saved.");
            }
        }
    }
}
