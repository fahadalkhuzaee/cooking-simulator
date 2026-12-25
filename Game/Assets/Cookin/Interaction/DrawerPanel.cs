using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Cookin.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Cookin.Interaction
{
    /// <summary>The drawer: raw potato by weight, whole or ready cut, and everything that was put away.</summary>
    public sealed class DrawerPanel
    {
        /// <summary>In kg. The ounce and the pound are exact by definition.</summary>
        static readonly (string name, double kilograms)[] Units = { ("g", 0.001), ("kg", 1.0), ("oz", 0.028349523125), ("lb", 0.45359237) };

        readonly VisualElement root;
        readonly Worktop worktop;
        readonly Cook cook;
        readonly List<Button> kinds = new List<Button>(), cuts = new List<Button>(), units = new List<Button>();
        readonly Label size, note, empty;
        readonly TextField amount;
        readonly Button bring;
        readonly ScrollView kept;
        PotatoKind kind = PotatoKind.AllRound;
        /// <summary>Null for whole potatoes.</summary>
        NamedCut cut;
        int unit;
        string listed;
        float listedAt;
        bool told;

        public bool IsOpen => !root.ClassListContains("hidden");
        public bool IsTyping => amount.panel?.focusController.focusedElement is VisualElement focused && (focused == amount || amount.Contains(focused));

        public DrawerPanel(VisualElement root, Worktop worktop, Cook cook)
        {
            this.root = root;
            this.worktop = worktop;
            this.cook = cook;
            size = root.Q<Label>("cut-size");
            note = root.Q<Label>("amount-note");
            empty = root.Q<Label>("kept-empty");
            kept = root.Q<ScrollView>("kept");
            amount = root.Q<TextField>("amount");
            amount.SetValueWithoutNotify("250");
            amount.RegisterValueChangedCallback(_ => told = false);
            foreach (PotatoKind one in PotatoKind.All) kinds.Add(Add("drawer-kinds", one.Name, () => kind = one));
            cuts.Add(Add("drawer-cuts", "Whole", () => cut = null));
            foreach (NamedCut one in NamedCut.All) cuts.Add(Add("drawer-cuts", one.Name, () => cut = one));
            for (int i = 0; i < Units.Length; i++)
            {
                int which = i;
                units.Add(Add("drawer-units", Units[i].name, () => Measure(which)));
            }
            bring = root.Q<Button>("bring-out");
            bring.clicked += Bring;
            amount.RegisterCallback<KeyDownEvent>(key =>
            {
                if (key.keyCode == KeyCode.Return || key.keyCode == KeyCode.KeypadEnter) Bring();
                if (key.keyCode == KeyCode.Escape) amount.Blur();
            }, TrickleDown.TrickleDown);

            Button Add(string row, string text, Action action)
            {
                var button = new Button { text = text, focusable = false };
                button.clicked += () =>
                {
                    action();
                    told = false;
                };
                root.Q(row).Add(button);
                return button;
            }
        }

        void Bring()
        {
            amount.Blur();
            cook.BringOut(kind, cut, Amount());
        }

        /// <summary>The same amount in another unit.</summary>
        void Measure(int which)
        {
            double kilograms = Amount();
            unit = which;
            if (kilograms > 0.0) amount.SetValueWithoutNotify((kilograms / Units[unit].kilograms).ToString("0.###", CultureInfo.InvariantCulture));
        }

        /// <summary>In kg, or 0 when what was typed is not a number.</summary>
        double Amount() =>
            double.TryParse(amount.value.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double number) ? number * Units[unit].kilograms : 0.0;

        public void Update()
        {
            if (!IsOpen) return;
            if (!told) Tell();
            bring.SetEnabled(!worktop.Busy && Portion.WhyNot(kind, cut, Amount()) == null);
            List();
        }

        void Tell()
        {
            told = true;
            for (int i = 0; i < kinds.Count; i++) kinds[i].EnableInClassList("chosen", PotatoKind.All[i] == kind);
            for (int i = 0; i < cuts.Count; i++) cuts[i].EnableInClassList("chosen", (i == 0 ? null : NamedCut.All[i - 1]) == cut);
            for (int i = 0; i < units.Count; i++) units[i].EnableInClassList("chosen", i == unit);
            size.text = cut == null ? "Whole, with skin" : cut.Form == CutForm.Lengthwise ? $"A potato {cut.SizeText}, with skin" : cut.SizeText;
            double kilograms = Amount();
            string why = Portion.WhyNot(kind, cut, kilograms);
            note.text = why ?? Pieces(kilograms);
            note.EnableInClassList("refused", why != null);
        }

        string Pieces(double kilograms)
        {
            if (cut == null)
            {
                double potatoes = Math.Ceiling(kilograms / Portion.HeaviestPotato - 1e-9);
                return potatoes == 1.0 ? "1 potato" : $"{potatoes:F0} potatoes of {Story.Grams(kilograms / potatoes)}";
            }
            double one = Portion.Full(kind, cut).Mass;
            return $"About {Story.Count((int)Math.Round(kilograms / one), cut.Piece)}, {(one * 1000.0).ToString(one < 0.001 ? "F2" : "F1", CultureInfo.InvariantCulture)} g each";
        }

        void List()
        {
            Batch[] stored = worktop.Batches.Where(batch => batch.Place == Place.Drawer).ToArray();
            string now = string.Join(",", stored.Select(batch => batch.Number)) + (cook.Selected == null ? "" : $" {cook.Selected.Number}");
            if (now == listed && Time.unscaledTime < listedAt + 1f) return;
            bool same = now == listed;
            listed = now;
            listedAt = Time.unscaledTime;
            empty.EnableInClassList("hidden", stored.Length > 0);
            if (!same)
            {
                kept.Clear();
                foreach (Batch batch in stored)
                {
                    var item = new Button { focusable = false };
                    item.AddToClassList("kept");
                    item.EnableInClassList("chosen", cook.Chosen.Contains(batch));
                    item.RegisterCallback<ClickEvent>(click => cook.OpenMenu(batch, click.position));
                    kept.Add(item);
                }
            }
            for (int i = 0; i < stored.Length; i++)
            {
                PieceReading state = stored[i].Reading;
                ((Button)kept[i]).text = $"{stored[i].Name}\n{Story.Count(stored[i].Count, "piece")}, {stored[i].Weight}, {Doneness.Softness(state.Firmness)}, {state.Mean:F0} °C";
            }
        }
    }
}
