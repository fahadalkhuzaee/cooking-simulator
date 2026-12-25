using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cookin.Rendering;
using Cookin.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Cookin.Interaction
{
    /// <summary>Turns mouse and keyboard into work on the food. Clicking food opens a circular menu with everything that can be done with it.</summary>
    public sealed class Cook : MonoBehaviour
    {
        [SerializeField] Worktop worktop;
        [SerializeField] KitchenCamera view;
        [SerializeField] KitchenHud hud;
        [SerializeField] Cookery cookery;
        [SerializeField] Notebook notebook;
        [SerializeField] FoodViewer viewer;

        readonly List<Batch> chosen = new List<Batch>();
        Camera eye;

        /// <summary>The food last picked. It is always one of the chosen ones.</summary>
        public Batch Selected { get; private set; }
        /// <summary>All picked food.</summary>
        public IReadOnlyList<Batch> Chosen => chosen;

        public static string SavePath => Path.Combine(Application.persistentDataPath, "kitchen.cookin");

        void Awake() => eye = view.GetComponent<Camera>();
        void OnEnable() => worktop.Changed += Select;
        void OnDisable() => worktop.Changed -= Select;

        void Update()
        {
            Mouse mouse = Mouse.current;
            Keyboard keys = Keyboard.current;
            if (keys == null) return;

            if (hud.WindowOpen)
            {
                if (keys.escapeKey.wasPressedThisFrame) hud.CloseWindow();
                viewer.PointAt(null, default, default);
                return;
            }
            if (!hud.IsTyping) UseKeys(keys);
            // A browser reports no mouse until it first moves; the keys work before that.
            if (mouse == null) return;
            Vector2 pointer = mouse.position.ReadValue();
            bool overKitchen = !hud.IsOver(pointer);
            MoveView(mouse, overKitchen);
            if (mouse.leftButton.wasPressedThisFrame && overKitchen) Press(pointer, keys.ctrlKey.isPressed);
            Measure(pointer, overKitchen);
        }

        void MoveView(Mouse mouse, bool overKitchen)
        {
            Vector2 moved = mouse.delta.ReadValue();
            bool moving = mouse.rightButton.isPressed || mouse.middleButton.isPressed;
            if (mouse.rightButton.isPressed) view.Orbit(moved);
            if (mouse.middleButton.isPressed) view.Slide(moved);
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f && overKitchen) view.Zoom(Mathf.Sign(wheel));
            // The menu stands where the food was clicked, so it goes when the food moves away from there.
            if (moving && moved != Vector2.zero || wheel != 0f && overKitchen) hud.CloseMenu();
        }

        void UseKeys(Keyboard keys)
        {
            if (keys.escapeKey.wasPressedThisFrame) hud.Escape();
            if (keys.vKey.wasPressedThisFrame) view.GoTo(view.Next);
            if (keys.dKey.wasPressedThisFrame) hud.ToggleDrawer();
            if (keys.tKey.wasPressedThisFrame) viewer.Show(viewer.View == FoodView.Temperature ? FoodView.Food : FoodView.Temperature);
            if (keys.xKey.wasPressedThisFrame) viewer.Open(!viewer.IsOpen);
            if (keys.gKey.wasPressedThisFrame) hud.ToggleCompare();
            if (keys.rKey.wasPressedThisFrame) TurnOver(keys.shiftKey.isPressed);
            if (keys.pKey.wasPressedThisFrame) cookery.SetSpeed(cookery.Speed == 0 ? 1 : 0);
            if (keys.leftBracketKey.wasPressedThisFrame) ChangeSpeed(-1);
            if (keys.rightBracketKey.wasPressedThisFrame) ChangeSpeed(1);
            if (keys.ctrlKey.isPressed)
            {
                if (keys.aKey.wasPressedThisFrame) ChooseAllHere();
                return;
            }
            if (keys.tabKey.wasPressedThisFrame) hud.ToggleDetails();
            if (keys.backspaceKey.wasPressedThisFrame) Undo();
            if (keys.cKey.wasPressedThisFrame) Copy();
            if (keys.f5Key.wasPressedThisFrame) worktop.Save(SavePath);
            if (keys.f9Key.wasPressedThisFrame) worktop.Load(SavePath);
            if (keys.deleteKey.wasPressedThisFrame) Send(Place.Drawer);
            if (keys.fKey.wasPressedThisFrame && Selected != null && Selected.Place != Place.Drawer) view.LookAt(Selected.Pieces[0].Middle());
        }

        static readonly int[] Speeds = { 0, 1, 10, 60 };

        void ChangeSpeed(int by) =>
            cookery.SetSpeed(Speeds[Mathf.Clamp(System.Array.IndexOf(Speeds, cookery.Speed) + by, 0, Speeds.Length - 1)]);

        public void Undo()
        {
            hud.CloseMenu();
            worktop.Undo();
        }

        public void Copy()
        {
            if (Selected != null) worktop.Duplicate(Selected);
        }

        void Select(Batch batch) => Choose(batch == null ? System.Array.Empty<Batch>() : new[] { batch });

        public void Choose(IEnumerable<Batch> batches)
        {
            Light(false);
            Batch[] now = batches.ToArray();
            chosen.Clear();
            chosen.AddRange(now);
            Light(true);
            Selected = chosen.Count == 0 ? null : chosen[chosen.Count - 1];
        }

        void Light(bool on)
        {
            foreach (KitchenPiece piece in chosen.SelectMany(batch => batch.Pieces)) piece.Highlight(on);
        }

        /// <summary>Picks all food in the same place as the selected food, or on the board.</summary>
        public void ChooseAllHere()
        {
            Place here = Selected?.Place ?? Place.Board;
            Choose(worktop.Batches.Where(batch => batch.Place == here));
        }

        /// <summary>Puts the chosen food in the pot, in the pan, on the scale and so on.</summary>
        public void Send(Place to)
        {
            if (chosen.Count == 0 || worktop.Busy) return;
            if (!worktop.Send(chosen, to) || to == Place.Drawer) return;
            IHeater heater = cookery.Kitchen.HeaterAt(Worktop.SpotFor(to));
            if (heater != null && !heater.IsOn && heater.Temperature < 40.0) hud.Say($"In the {heater.Name.ToLowerInvariant()}. It is still off{(to == Place.Microwave ? "" : " and cold")}.");
            view.GoTo(heater == null ? Station.Board : to == Place.Pot || to == Place.Pan ? Station.Stove : to == Place.Microwave || to == Place.Bath ? Station.Microwave : Station.Oven);
        }

        /// <summary>Brings raw food out of the drawer onto the board, and shows it.</summary>
        public void BringOut(PotatoKind kind, NamedCut cut, double kilograms)
        {
            if (worktop.Busy) return;
            if (view.At != Station.Board) view.GoTo(Station.Board);
            worktop.BringOut(kind, cut, kilograms);
        }

        public void TurnOver(bool quarter)
        {
            if (worktop.Busy) return;
            foreach (Batch batch in chosen) worktop.Turn(batch, quarter);
        }

        /// <summary>The nearest food under a point on the screen.</summary>
        /// <param name="intoSlices">Hit the cut face of food that is opened up.</param>
        /// <param name="copy">Which of the equal pieces it is.</param>
        public KitchenPiece PieceAt(Vector2 screen, out int copy, out Double3 point, out Double3 normal, bool intoSlices = false)
        {
            Ray ray = eye.ScreenPointToRay(screen);
            KitchenPiece nearest = null;
            float distance = float.MaxValue;
            copy = -1;
            point = normal = default;
            foreach (KitchenPiece piece in worktop.Pieces)
            {
                if (!piece.Raycast(ray, intoSlices, ref distance, out int which, out Double3 hit, out Double3 hitNormal)) continue;
                (nearest, copy, point, normal) = (piece, which, hit, hitNormal);
            }
            return nearest;
        }

        void Press(Vector2 pointer, bool adding)
        {
            hud.CloseMenu();
            KitchenPiece piece = PieceAt(pointer, out int copy, out Double3 point, out Double3 normal, viewer.IsOpen);
            Batch batch = piece?.Batch;
            if (adding)
            {
                if (batch != null) Choose(chosen.Contains(batch) ? chosen.Where(other => other != batch) : chosen.Append(batch));
                return;
            }
            if (batch == null)
            {
                Select(null);
                return;
            }
            Vector3 along = eye.ScreenPointToRay(pointer).direction;
            OpenMenu(batch, hud.ToPanel(pointer), () => PushThermometer(piece, copy, point, along));
        }

        /// <summary>Opens the circular menu for this food, and for all chosen food if it is one of those.</summary>
        /// <param name="at">In the units of the panel.</param>
        /// <param name="probe">Pushes a thermometer in at the spot that was clicked. Null when no spot was.</param>
        public void OpenMenu(Batch batch, Vector2 at, System.Action probe = null)
        {
            if (worktop.Busy) return;
            if (chosen.Contains(batch)) Choose(chosen.Where(other => other != batch).Append(batch));
            else Select(batch);
            string title = chosen.Count == 1 ? $"{batch.Name}\n{batch.Weight}" : $"{chosen.Count} portions\n{Story.Grams(chosen.Sum(one => one.Reading.Mass))}";
            hud.OpenCircle(at, title, Choices(probe));
        }

        /// <summary>The reason that holds for all chosen food, or null when it can be done with some of it.</summary>
        string WhyNot(System.Func<Batch, string> ask)
        {
            string why = null;
            foreach (Batch batch in chosen)
            {
                string one = ask(batch);
                if (one == null) return null;
                why ??= one;
            }
            return why;
        }

        List<Choice> Choices(System.Action probe)
        {
            var choices = new List<Choice>();
            List<Choice> cuts = Cuts();
            // If nothing can be cut, the menu says why at once.
            string noCut = cuts.All(cut => cut.Why != null) ? cuts[0].Why : null;
            choices.Add(new Choice("Cut", "Julienne, dice, slices, wedges and more", noCut, () => cuts));
            choices.Add(new Choice("Peel", "Take the skin off. The peelings go into the drawer.", WhyNot(worktop.WhyNotPeel), () => worktop.Peel(chosen.ToArray())));
            choices.Add(new Choice("Move", "To the pot, the pan, the oven, the drawer and so on", WhyNot(batch => Rules.WhyNotMove(batch.Place, batch.Place == Place.Board ? Place.Drawer : Place.Board, !cookery.Kitchen.Steamer.CanOpen)), Places));
            choices.Add(new Choice("Turn", "Which side faces the heat", WhyNot(batch => worktop.WhyNotTurn(batch, false)), Turns));
            choices.Add(new Choice("Divide", "Set some of it apart", Rules.WhyNotDivide(Selected.Count), Shares));
            choices.Add(new Choice("Probe", "Push a thermometer in here", probe == null ? "Take it out of the drawer first." : null, probe));
            choices.Add(new Choice("Same again", "Add the same food in the same state", null, Copy));
            choices.Add(new Choice("Throw away", "Take it out of the kitchen. Undo brings it back.", chosen.Count > 1 ? "One portion at a time." : WhyNotOut(Selected), () => worktop.Discard(Selected)));
            return choices;
        }

        string WhyNotOut(Batch batch) => batch.Place == Place.Steamer ? worktop.WhyNotMove(batch, Place.Drawer) : null;

        List<Choice> Cuts() => NamedCut.All.Select(cut => new Choice(cut.Name, $"{cut.Name}: {cut.SizeText}", WhyNot(batch => worktop.WhyNotCut(batch, cut)), () => worktop.Cut(chosen.ToArray(), cut))).ToList();

        static readonly (string name, Place place)[] Everywhere =
        {
            ("Board", Place.Board), ("Pot", Place.Pot), ("Pan", Place.Pan), ("Oven", Place.Oven), ("Air fryer", Place.AirFryer), ("Steamer", Place.Steamer),
            ("Microwave", Place.Microwave), ("Warm bath", Place.Bath), ("Scale", Place.Scale), ("Drawer", Place.Drawer)
        };

        List<Choice> Places() => Everywhere.Select(to => new Choice(to.name, Tell(to.name, to.place), WhyNot(batch => worktop.WhyNotMove(batch, to.place)), () => Send(to.place))).ToList();

        string Tell(string name, Place place)
        {
            IHeater heater = cookery.Kitchen.HeaterAt(Worktop.SpotFor(place));
            if (heater == null) return place == Place.Drawer ? "Put it away for later" : $"On the {name.ToLowerInvariant()}";
            return place == Place.Microwave ? $"{name}, {(heater.IsOn ? "on" : "off")}" : $"{name}, {heater.Temperature:F0} °C, {(heater.IsOn ? "on" : "off")}";
        }

        List<Choice> Turns() => new List<Choice>
        {
            new Choice("Over", "Upside down. In a heap, the bottom comes to the top.", WhyNot(batch => worktop.WhyNotTurn(batch, false)), () => TurnOver(false)),
            new Choice("Quarter", "On to the next side", WhyNot(batch => worktop.WhyNotTurn(batch, true)), () => TurnOver(true))
        };

        List<Choice> Shares()
        {
            Batch batch = Selected;
            int all = batch.Count;
            return new[] { ("One piece", 1), ("A quarter", all / 4), ("A third", all / 3), ("Half", all / 2) }
                .Select(part => new Choice(part.Item1, $"{Story.Count(part.Item2, "piece")} of {all}", part.Item2 < 1 ? "There are too few pieces." : null, () => worktop.Divide(batch, part.Item2))).ToList();
        }

        /// <summary>On whole food the tip goes to the middle of the food along the line of sight. On opened food it goes where you click.</summary>
        void PushThermometer(KitchenPiece piece, int copy, Double3 point, Vector3 lineOfSight)
        {
            if (piece.Gone) return;
            if (!piece.IsOpen)
            {
                Double3 along = piece.AlongInFood(lineOfSight);
                double depth = 0.0;
                while (depth < 0.2 && piece.Food.Contains(point + along * (depth + 0.0005))) depth += 0.00025;
                point += along * (0.5 * depth);
            }
            Probe probe = notebook.PushIn(piece, copy, point);
            hud.Say($"Thermometer {probe.Name} is in {piece.Batch.Name}, {1000.0 * piece.Food.DepthOf(point) * piece.Scale:F1} mm below the nearest surface.");
        }

        void Measure(Vector2 pointer, bool overKitchen)
        {
            Double3 point = default, normal = default;
            KitchenPiece piece = overKitchen && viewer.View != FoodView.Food ? PieceAt(pointer, out _, out point, out normal, true) : null;
            viewer.PointAt(piece, point, normal);
        }
    }
}
