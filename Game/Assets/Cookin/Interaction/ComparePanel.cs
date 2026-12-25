using System;
using System.Collections.Generic;
using System.Linq;
using Cookin.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Cookin.Interaction
{
    /// <summary>Pieces side by side: a table of how they are now and a graph of how they got there.</summary>
    public sealed class ComparePanel
    {
        const int MostRows = 6;
        static readonly (string name, string unit, float low, float high)[] Kinds =
        {
            ("Coldest", "°C", 0f, 100f), ("Average", "°C", 0f, 100f), ("Weight", "g", 0f, 10f),
            ("Water lost", "%", 0f, 10f), ("Firmness", "%", 0f, 100f), ("Browning", "%", 0f, 20f), ("Oil", "%", 0f, 5f), ("Volume", "%", 50f, 100f)
        };

        readonly Worktop worktop;
        readonly Cookery cookery;
        readonly Cook cook;
        readonly Notebook notebook;
        readonly VisualElement root, table;
        readonly GraphView graph;
        readonly Label note;
        readonly Button[] kinds;
        readonly List<Label[]> rows = new List<Label[]>();
        readonly List<VisualElement> chips = new List<VisualElement>();
        int shown = -1;
        float drawnAt;

        public ComparePanel(VisualElement root, Worktop worktop, Cookery cookery, Cook cook, Notebook notebook)
        {
            this.root = root;
            this.worktop = worktop;
            this.cookery = cookery;
            this.cook = cook;
            this.notebook = notebook;
            table = root.Q("table");
            note = root.Q<Label>("graph-note");
            graph = new GraphView(root.Q("graph"));
            VisualElement bar = root.Q("graph-kinds");
            kinds = new Button[Kinds.Length + 1];
            for (int i = -1; i < Kinds.Length; i++)
            {
                int kind = i;
                var button = new Button { text = i < 0 ? "Probes" : Kinds[i].name, focusable = false };
                button.clicked += () =>
                {
                    shown = kind;
                    drawnAt = 0f;
                };
                bar.Add(button);
                kinds[i + 1] = button;
            }
            string[] heads = { "", "Weight", "Coldest", "Average", "Water lost", "Oil", "Volume", "Inside", "Outside" };
            AddRow("table-head");
            for (int i = 0; i < heads.Length; i++) rows[0][i].text = heads[i];
            for (int i = 0; i < MostRows; i++) AddRow("table-row");
        }

        void AddRow(string look)
        {
            var row = new VisualElement();
            row.AddToClassList(look);
            var chip = new VisualElement();
            chip.AddToClassList("chip");
            row.Add(chip);
            chips.Add(chip);
            var cells = new Label[9];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = new Label();
                cells[i].AddToClassList(i == 0 ? "cell-name" : i < 7 ? "cell" : "cell-word");
                row.Add(cells[i]);
            }
            table.Add(row);
            rows.Add(cells);
        }

        /// <summary>The pieces to show: chosen ones if several are chosen, otherwise whatever has been cooked, then the rest.</summary>
        List<KitchenPiece> Interesting()
        {
            IEnumerable<KitchenPiece> pool = cook.Chosen.Count > 1 ? cook.Chosen : worktop.Pieces.Where(p => !worktop.IsInTray(p));
            return pool.OrderBy(p => p.Cooking == null).ThenByDescending(p => p == cook.Selected).ThenBy(p => p.Food.Id).Take(MostRows).OrderBy(p => p.Food.Id).ToList();
        }

        public void Update()
        {
            if (root.ClassListContains("hidden")) return;
            List<KitchenPiece> pieces = Interesting();
            notebook.GiveColours(pieces.Select(TrackOf).Where(t => t != null).ToList());
            for (int i = 0; i < MostRows; i++)
            {
                Label[] row = rows[i + 1];
                row[0].parent.EnableInClassList("hidden", i >= pieces.Count);
                if (i >= pieces.Count) continue;
                KitchenPiece piece = pieces[i];
                PieceReading now = piece.Reading;
                PieceTrack track = TrackOf(piece);
                chips[i + 1].style.backgroundColor = track != null ? notebook.ColourOf(track.Slot) : Color.clear;
                row[0].text = $"Piece {piece.Food.Id}";
                row[1].text = Worktop.Grams(now.Mass);
                row[2].text = $"{now.Coldest:F1} °C";
                row[3].text = $"{now.Mean:F1} °C";
                row[4].text = $"{now.SteamLost / now.RawMass * 100.0:F1} %";
                row[5].text = $"{now.Oil / now.Mass * 100.0:F1} %";
                row[6].text = $"{now.Volume / piece.Food.Volume * 100.0:F0} %";
                row[7].text = Doneness.Softness(now.Firmness);
                row[8].text = Doneness.Colour(now.Browning);
            }
            for (int i = 0; i < kinds.Length; i++) kinds[i].EnableInClassList("chosen", i - 1 == Kind);
            if (Time.unscaledTime - drawnAt > 0.25f)
            {
                drawnAt = Time.unscaledTime;
                Draw(pieces);
            }
            string under = graph.UnderMouse();
            note.text = under != "" ? under : Empty() ? (Kind < 0 ? "Take the thermometer (5) and click on food." : "Lines appear once food meets heat.") : "";
        }

        /// <summary>Until something else is picked, thermometers are shown when there are any.</summary>
        int Kind => shown >= 0 || notebook.Probes.Count > 0 ? shown : 0;

        bool Empty() => Kind < 0 ? notebook.Probes.All(p => p.Track.Seconds.Count == 0) : notebook.Pieces.Count == 0;

        PieceTrack TrackOf(KitchenPiece piece) => notebook.Pieces.FirstOrDefault(t => t.PieceId == piece.Food.Id);

        void Draw(List<KitchenPiece> pieces)
        {
            int kind = Kind;
            if (kind < 0)
            {
                graph.Show(notebook.Probes.Select(p => new GraphView.Line { Name = p.Name, Colour = notebook.ColourOf(p.Slot), Seconds = p.Track.Seconds, Values = p.Track.Values[0] }), "°C", 0f, 100f);
                return;
            }
            var lines = new List<GraphView.Line>();
            foreach (KitchenPiece piece in pieces)
            {
                PieceTrack track = TrackOf(piece);
                if (track == null) continue;
                lines.Add(new GraphView.Line { Name = $"Piece {piece.Food.Id}", Colour = notebook.ColourOf(track.Slot), Seconds = track.Track.Seconds, Values = track.Track.Values[kind] });
            }
            graph.Show(lines, Kinds[kind].unit, Kinds[kind].low, Kinds[kind].high);
        }
    }
}
