using System.Collections.Generic;
using System.Globalization;

namespace Cookin.Simulation
{
    public enum CutForm
    {
        /// <summary>Straight blocks of one exact size: sticks, dice and tiles.</summary>
        Block,
        /// <summary>Slices across the length, as wide as the food is there.</summary>
        Slice,
        /// <summary>A whole potato shared out along its length, like an orange.</summary>
        Lengthwise
    }

    /// <summary>A cut as cooks know it, with its published size.</summary>
    public sealed class NamedCut
    {
        public readonly string Name, Family;
        public readonly CutForm Form;
        /// <summary>In metres. For slices only the thickness counts; for lengthwise cuts none do.</summary>
        public readonly PhysicalValue Thickness, Width, Longest, Shortest;
        /// <summary>For lengthwise cuts, how many pieces one potato gives.</summary>
        public readonly int Parts;

        NamedCut(string name, string family, CutForm form, PhysicalValue thickness, PhysicalValue width, PhysicalValue longest, PhysicalValue shortest, int parts = 0)
        {
            Name = name;
            Family = family;
            Form = form;
            Thickness = thickness;
            Width = width;
            Longest = longest;
            Shortest = shortest;
            Parts = parts;
        }

        const string Trade = "Culinary Institute of America, The Professional Chef, 9th ed. 2011, pp. 622-4, as listed by Wikipedia, List of culinary knife cuts, opened 2026-12-25";
        const string FriesSource = "Pont-neuf in Wikipedia, List of culinary knife cuts, opened 2026-12-25";

        static PhysicalValue Size(double millimetres, string source, string conditions = "raw", DataStatus status = DataStatus.Literature) =>
            new PhysicalValue(millimetres * 0.001, "m", source, conditions, status);

        static NamedCut Stick(string name, double side, double longest, double shortest, string source, string conditions = "raw") =>
            new NamedCut(name, "Sticks", CutForm.Block, Size(side, source, conditions), Size(side, source, conditions), Size(longest, source, "the longest it is cut"), Size(shortest, source, "the shortest it is cut"));

        static NamedCut Dice(string name, double side, string conditions = "raw") =>
            new NamedCut(name, "Dice", CutForm.Block, Size(side, Trade, conditions), Size(side, Trade, conditions), Size(side, Trade, conditions), Size(side, Trade, conditions));

        static NamedCut Slices(string name, double thickness, string source, string conditions, DataStatus status = DataStatus.Literature) =>
            new NamedCut(name, "Slices", CutForm.Slice, Size(thickness, source, conditions, status), default, default, default);

        static NamedCut Shared(string name, int parts) => new NamedCut(name, "Large pieces", CutForm.Lengthwise, default, default, default, default, parts);

        /// <summary>The order is used in saved kitchens, so new cuts go at the end.</summary>
        public static readonly IReadOnlyList<NamedCut> All = new[]
        {
            Stick("Julienne", 3, 50, 30, Trade),
            Stick("Batonnet", 6, 60, 50, Trade),
            Stick("Chips", 10, 60, 60, FriesSource, "its smallest size"),
            Dice("Brunoise", 3),
            Dice("Small dice", 6, "a quarter inch; the list rounds it to 5 mm"),
            Dice("Medium dice", 13),
            Dice("Large dice", 20),
            new NamedCut("Paysanne", "Dice", CutForm.Block, Size(3, Trade), Size(10, Trade), Size(10, Trade), Size(10, Trade)),
            Slices("Crisps", 1.5, "Our choice, near the 1.35 mm average of 20 brands reported in the press for the University of Sarajevo", "raw", DataStatus.Estimated),
            Slices("Thin slices", 3, Trade, "the thinnest rondelle"),
            Slices("Medium slices", 6, Trade, "between the thinnest and thickest rondelle"),
            Slices("Thick slices", 10, Trade, "the thickest rondelle"),
            Shared("Halves", 2),
            Shared("Quarters", 4),
            Shared("Wedges", 8)
        };

        public static NamedCut Called(string name)
        {
            foreach (NamedCut cut in All)
                if (cut.Name == name) return cut;
            throw new KeyNotFoundException(name);
        }

        public int Index
        {
            get
            {
                for (int i = 0; i < All.Count; i++)
                    if (All[i] == this) return i;
                return -1;
            }
        }

        /// <summary>One piece of it, in a word a sentence can use.</summary>
        public string Piece => Family == "Dice" ? "piece" : Family == "Sticks" ? "stick" : Family == "Slices" ? "slice" : Parts == 2 ? "half" : Parts == 4 ? "quarter" : "wedge";

        public string SizeText
        {
            get
            {
                if (Form == CutForm.Lengthwise) return Parts == 2 ? "in two" : Parts == 4 ? "in four" : "in eight";
                string thin = Millimetres(Thickness.Value);
                if (Form == CutForm.Slice) return thin + " mm";
                if (Longest.Value == Thickness.Value) return thin + " mm";
                string length = Longest.Value == Shortest.Value ? Millimetres(Longest.Value) : $"{Millimetres(Shortest.Value)} to {Millimetres(Longest.Value)}";
                return $"{thin} × {Millimetres(Width.Value)} × {length} mm";
            }
        }

        static string Millimetres(double metres) => (metres * 1000.0).ToString("0.#", CultureInfo.InvariantCulture);
    }
}
