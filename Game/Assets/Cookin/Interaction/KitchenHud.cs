using System.Collections.Generic;
using System.Linq;
using Cookin.Rendering;
using Cookin.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Cookin.Interaction
{
    /// <summary>Everything drawn over the kitchen: the circular menu, the drawer, clock, stove knobs, views, numbers and messages.</summary>
    [RequireComponent(typeof(PanelRenderer))]
    public sealed class KitchenHud : MonoBehaviour
    {
        const float MessageSeconds = 6f;
        static readonly int[] Speeds = { 0, 1, 10, 60 };

        [SerializeField] Worktop worktop;
        [SerializeField] Cook cook;
        [SerializeField] Cookery cookery;
        [SerializeField] FoodViewer viewer;
        [SerializeField] Notebook notebook;
        [SerializeField] KitchenSound sound;
        [SerializeField] KitchenCamera view;

        int uiVersion = -1;
        Button[] speeds, views;
        Button undo, go, open, details, compare, drawer, ring, timerClear;
        VisualElement panel, legend, ramp, depth, comparePanel, drawerPanel, tags;
        Slider depthSlider, ringSlider;
        Label hint, message, title, clock, timer, slow, underMouse, legendLow, legendMid, legendHigh;
        Label mass, volume, density, area, size, temperature, coldest, hottest, water, softness, softnessStatus, browning, count, total, steam, fat, putIn, oil, oilStatus, massStatus, waterStatus, volumeStatus;
        StovePanel[] stove;
        OvenPanel[] oven;
        VisualElement stoves, ovens, counter;
        ComparePanel comparison;
        DrawerPanel store;
        CircleMenu circle;
        Windows windows;
        readonly List<(VisualElement box, VisualElement chip, Label text)> probeTags = new List<(VisualElement, VisualElement, Label)>();
        FoodView rampShown;
        float messageUntil;

        public VisualElement Root { get; private set; }
        public bool WindowOpen => windows != null && windows.IsOpen;
        public bool IsTyping => store != null && store.IsTyping;

        void OnEnable()
        {
            worktop.Said += Say;
            cookery.Rang += Say;
            GetComponent<PanelRenderer>().RegisterUIReloadCallback(Connect);
        }

        void OnDisable()
        {
            worktop.Said -= Say;
            cookery.Rang -= Say;
            GetComponent<PanelRenderer>().UnregisterUIReloadCallback(Connect);
        }

        void Connect(PanelRenderer source, VisualElement root, int version)
        {
            if (version == uiVersion) return;
            uiVersion = version;
            Root = root;

            speeds = new Button[Speeds.Length];
            for (int i = 0; i < Speeds.Length; i++)
            {
                int speed = Speeds[i];
                speeds[i] = Click($"speed-{speed}", () => cookery.SetSpeed(speed));
            }
            views = new Button[5];
            for (int i = 0; i < views.Length; i++)
            {
                var shown = (FoodView)i;
                views[i] = Click($"view-{i}", () => viewer.Show(shown));
            }
            undo = Click("undo", cook.Undo);
            drawer = Click("drawer-button", ToggleDrawer);
            go = Click("go", () => view.GoTo(view.Next));
            open = Click("open", () => viewer.Open(!viewer.IsOpen));
            details = Click("details", ToggleDetails);
            compare = Click("compare", ToggleCompare);
            Click("timer-add", () => cookery.SetAlarm((cookery.Alarm ?? cookery.Clock) - cookery.Clock + 60.0));
            timerClear = Click("timer-clear", () => cookery.SetAlarm(null));
            ring = Click("ring", () => notebook.RingAt = notebook.RingAt.HasValue ? (double?)null : ringSlider.value);
            Click("no-probes", notebook.RemoveAllProbes);

            depth = root.Q("depth");
            depthSlider = Slide("depth-slider", value => viewer.Along = value);
            ringSlider = Slide("ring-slider", value =>
            {
                if (notebook.RingAt.HasValue) notebook.RingAt = value;
            });
            ringSlider.SetValueWithoutNotify(95f);

            hint = root.Q<Label>("hint");
            message = root.Q<Label>("message");
            clock = root.Q<Label>("clock");
            timer = root.Q<Label>("timer");
            slow = root.Q<Label>("slow");
            legend = root.Q("legend");
            ramp = root.Q("ramp");
            ramp.generateVisualContent += DrawRamp;
            legendLow = root.Q<Label>("legend-low");
            legendMid = root.Q<Label>("legend-mid");
            legendHigh = root.Q<Label>("legend-high");
            underMouse = root.Q<Label>("under-mouse");
            tags = root.Q("tags");
            probeTags.Clear();

            panel = root.Q("panel");
            title = root.Q<Label>("title");
            mass = root.Q<Label>("mass");
            massStatus = root.Q<Label>("mass-status");
            volume = root.Q<Label>("volume");
            volumeStatus = root.Q<Label>("volume-status");
            density = root.Q<Label>("density");
            area = root.Q<Label>("area");
            size = root.Q<Label>("size");
            temperature = root.Q<Label>("temperature");
            coldest = root.Q<Label>("coldest");
            hottest = root.Q<Label>("hottest");
            water = root.Q<Label>("water");
            waterStatus = root.Q<Label>("water-status");
            softness = root.Q<Label>("softness");
            softnessStatus = root.Q<Label>("softness-status");
            browning = root.Q<Label>("browning");
            root.Q<Label>("browning-status").text = "simulated";
            count = root.Q<Label>("count");
            total = root.Q<Label>("total");
            steam = root.Q<Label>("steam");
            fat = root.Q<Label>("oil-taken");
            oil = root.Q<Label>("oil");
            oilStatus = root.Q<Label>("oil-status");
            putIn = root.Q<Label>("put-in");

            stove = new[] { new StovePanel(root.Q("pot"), cookery, Spot.Pot), new StovePanel(root.Q("pan"), cookery, Spot.Pan) };
            oven = new[] { new OvenPanel(root.Q("oven"), cookery, Spot.Oven), new OvenPanel(root.Q("air-fryer"), cookery, Spot.AirFryer), new OvenPanel(root.Q("steamer"), cookery, Spot.Steamer),
                new OvenPanel(root.Q("microwave"), cookery, Spot.Microwave), new OvenPanel(root.Q("bath"), cookery, Spot.Bath) };
            stoves = root.Q("stove");
            ovens = root.Q("ovens");
            counter = root.Q("counter");
            comparePanel = root.Q("compare-panel");
            comparison = new ComparePanel(comparePanel, worktop, cookery, cook, notebook);
            drawerPanel = root.Q("drawer");
            store = new DrawerPanel(drawerPanel, worktop, cook);
            circle = new CircleMenu(root.Q("screen"));
            windows = new Windows(root, worktop, cookery, notebook, sound);
            Click("recipe", windows.ShowRecipe);
            Click("menu", windows.ShowMenu);
            // The arrow keys and W A S D would otherwise jump into the amount field. It is entered by clicking it.
            (root.panel?.visualTree ?? root).RegisterCallback<NavigationMoveEvent>(move =>
            {
                move.StopPropagation();
                ((VisualElement)move.currentTarget).panel.focusController.IgnoreEvent(move);
            }, TrickleDown.TrickleDown);
            // Otherwise the last button clicked would also react to the space bar.
            root.Query<Button>().ForEach(button => button.focusable = false);

            Button Click(string name, System.Action action)
            {
                var button = root.Q<Button>(name);
                button.clicked += action;
                return button;
            }

            Slider Slide(string name, System.Action<float> action)
            {
                var slider = root.Q<Slider>(name);
                slider.focusable = false;
                slider.RegisterValueChangedCallback(change => action(change.newValue));
                return slider;
            }
        }

        void Update()
        {
            if (Root == null) return;
            for (int i = 0; i < speeds.Length; i++) speeds[i].EnableInClassList("chosen", cookery.Speed == Speeds[i]);
            for (int i = 0; i < views.Length; i++) views[i].EnableInClassList("chosen", (int)viewer.View == i);
            undo.SetEnabled(worktop.CanUndo);
            go.text = view.Next.ToString();
            Show(ovens, view.At == Station.Oven);
            Show(counter, view.At == Station.Microwave);
            Show(stoves, view.At == Station.Board || view.At == Station.Stove);
            open.EnableInClassList("chosen", viewer.IsOpen);
            Show(depth, viewer.IsOpen);
            depthSlider.SetValueWithoutNotify(viewer.Along);
            hint.text = Hint();
            message.EnableInClassList("gone", Time.unscaledTime > messageUntil);

            clock.text = GraphView.Clock(cookery.Clock);
            timer.text = cookery.Alarm is double at ? $"Rings in {GraphView.Clock(System.Math.Ceiling(at - cookery.Clock))}" : "No timer";
            timerClear.SetEnabled(cookery.Alarm.HasValue);
            bool behind = cookery.Speed > 1 && cookery.ReachedSpeed < 0.8f * cookery.Speed;
            Show(slow, behind);
            if (behind) slow.text = $"A lot of food at once: running at {cookery.ReachedSpeed:F0}×";

            ShowLegend();
            ShowProbes();
            foreach (StovePanel knobs in stove) knobs.Update();
            foreach (OvenPanel knobs in oven) knobs.Update();
            comparison.Update();
            store.Update();
            ring.text = notebook.RingAt is double limit ? $"Rings at {limit:F0} °C" : $"Ring a probe at {ringSlider.value:F0} °C";
            ring.EnableInClassList("chosen", notebook.RingAt.HasValue);
            if (!panel.ClassListContains("hidden")) FillDetails();
        }

        string Hint()
        {
            Batch batch = cook.Selected;
            if (batch == null) return "Click food to see what you can do with it. The drawer has more food. The right mouse button turns the view.";
            if (cook.Chosen.Count > 1) return $"{cook.Chosen.Count} portions chosen. Click one of them for the menu.";
            return $"{batch.Name}: {(batch.Count == 1 ? "" : Story.Count(batch.Count, "piece") + ", ")}{batch.Weight}, {Rules.Where(batch.Place)}. {(batch.Place == Place.Drawer ? "" : "Click it for the menu.")}";
        }

        void ShowLegend()
        {
            FoodView shown = viewer.View;
            Show(legend, shown != FoodView.Food);
            if (shown == FoodView.Food) return;
            if (rampShown != shown)
            {
                rampShown = shown;
                ramp.MarkDirtyRepaint();
            }
            CellReading? here = viewer.UnderMouse;
            switch (shown)
            {
                case FoodView.Temperature:
                    Ends($"{viewer.Coldest:F0} °C", $"{0.5f * (viewer.Coldest + viewer.Hottest):F0} °C", $"{viewer.Hottest:F0} °C");
                    underMouse.text = here is CellReading t ? $"Under the mouse: {t.Temperature:F1} °C" : "Point at food to measure it.";
                    break;
                case FoodView.Water:
                    Ends("dry", "half", "all its water");
                    underMouse.text = here is CellReading w ? $"Under the mouse: {100.0 * w.Water:F0}% of its raw water" : "Point at food to measure it.";
                    break;
                case FoodView.Softness:
                    Ends("raw, hard", "", "fully soft");
                    underMouse.text = here is CellReading s ? $"Under the mouse: {Doneness.Softness(s.Firmness)}, {100.0 * s.Firmness:F0}% of raw firmness" : "Point at food to measure it.";
                    break;
                default:
                    Ends("pale", "golden       brown", "nearly burnt");
                    underMouse.text = here is CellReading b ? $"Under the mouse: {Doneness.Colour(b.Browning)}" : "Point at food to measure it.";
                    break;
            }
        }

        void Ends(string low, string mid, string high)
        {
            legendLow.text = low;
            legendMid.text = mid;
            legendHigh.text = high;
        }

        void DrawRamp(MeshGenerationContext context)
        {
            const int strips = 96;
            Rect space = ramp.contentRect;
            Painter2D pen = context.painter2D;
            for (int i = 0; i < strips; i++)
            {
                // Each strip runs on to the end under the next ones, so no seams show between them.
                float left = space.width * i / strips, right = space.width;
                pen.fillColor = FoodPalette.Legend(rampShown, (i + 0.5f) / strips);
                pen.BeginPath();
                pen.MoveTo(new Vector2(left, 0f));
                pen.LineTo(new Vector2(right, 0f));
                pen.LineTo(new Vector2(right, space.height));
                pen.LineTo(new Vector2(left, space.height));
                pen.ClosePath();
                pen.Fill();
            }
        }

        const float TagWidth = 150f, TagHeight = 42f;

        void ShowProbes()
        {
            while (probeTags.Count < Notebook.MostProbes)
            {
                var box = new VisualElement { pickingMode = PickingMode.Ignore };
                box.AddToClassList("tag");
                var chip = new VisualElement { pickingMode = PickingMode.Ignore };
                chip.AddToClassList("chip");
                var text = new Label { pickingMode = PickingMode.Ignore };
                box.Add(chip);
                box.Add(text);
                tags.Add(box);
                probeTags.Add((box, chip, text));
            }
            Camera eye = view.GetComponent<Camera>();
            var taken = new List<Vector2>();
            for (int i = 0; i < probeTags.Count; i++)
            {
                (VisualElement box, VisualElement chip, Label text) = probeTags[i];
                bool used = i < notebook.Probes.Count && notebook.Probes[i].Piece.IsShown;
                Vector3 screen = used ? eye.WorldToScreenPoint(notebook.Probes[i].Marker.position) : Vector3.back;
                Show(box, used && screen.z > 0f);
                if (!used || screen.z <= 0f) continue;
                Probe probe = notebook.Probes[i];
                Vector2 at = ToPanel(screen);
                at += new Vector2(16f, -46f);
                // Labels that would cover each other are stacked instead.
                for (int other = 0; other < taken.Count; other++)
                {
                    if (Mathf.Abs(taken[other].x - at.x) >= TagWidth || Mathf.Abs(taken[other].y - at.y) >= TagHeight) continue;
                    at.y = taken[other].y + TagHeight;
                    other = -1;
                }
                taken.Add(at);
                box.style.left = at.x;
                box.style.top = at.y;
                chip.style.backgroundColor = notebook.ColourOf(probe.Slot);
                text.text = $"{probe.Name}  {probe.Temperature:F1} °C";
            }
        }

        void FillDetails()
        {
            total.text = $"{Worktop.Grams(worktop.TotalMass)} in {Story.Count(worktop.Batches.Count, "portion")}";
            steam.text = worktop.SteamLost < -5e-6 ? $"{Worktop.Grams(-worktop.SteamLost)} gained" : Worktop.Grams(worktop.SteamLost);
            fat.text = Worktop.Grams(worktop.OilTaken);
            putIn.text = Worktop.Grams(worktop.PutInMass);
            Batch batch = cook.Selected;
            title.text = batch == null ? "Nothing selected" : $"{batch.Name}, {batch.Kind.Name.ToLowerInvariant()}";
            if (batch == null)
            {
                foreach (Label label in new[] { count, mass, volume, density, area, size, temperature, coldest, hottest, water, oil, softness, browning }) label.text = "–";
                return;
            }
            PieceReading now = batch.Reading;
            PieceModel model = batch.Pieces[0].Model;
            double raw = batch.Pieces.Sum(piece => piece.Count * piece.Food.Volume), left = now.Mass - now.Oil - batch.Pieces.Sum(piece => piece.Count * piece.Food.DryMass);
            count.text = batch.Count.ToString();
            mass.text = Worktop.Grams(now.Mass);
            massStatus.text = $"{Status(batch.Kind.Density)} density";
            volume.text = $"{now.Volume * 1e6:F2} cm³";
            volumeStatus.text = now.Volume > 0.9995 * raw ? "from its shape" : $"{100.0 * now.Volume / raw:F0}% of raw";
            density.text = $"{now.Mass / now.Volume / 1000.0:F2} g/cm³";
            area.text = $"{batch.Pieces.Sum(piece => piece.Count * (piece.Cooking?.Grid.Area ?? piece.Model.SurfaceArea)) * 1e4:F1} cm²";
            size.text = $"{model.Length * 1000.0:F1} × {model.Width * 1000.0:F1} × {model.Thickness * 1000.0:F1} mm";
            temperature.text = $"{now.Mean:F1} °C";
            coldest.text = $"{now.Coldest:F1} °C";
            hottest.text = $"{now.Hottest:F1} °C";
            water.text = $"{left / now.Mass * 100.0:F0} % ({Worktop.Grams(left)})";
            waterStatus.text = Status(batch.Kind.Water);
            oil.text = now.Oil > 0.0 ? $"{now.Oil / now.Mass * 100.0:F1} % ({Worktop.Grams(now.Oil)})" : "none";
            oilStatus.text = now.Oil > 0.0 ? OutsideOil(batch.Pieces.Sum(piece => piece.Count * (piece.Cooking?.OilOutside ?? 0.0)) / now.Oil) : "";
            softness.text = Doneness.Softness(now.Firmness);
            softnessStatus.text = $"{100.0 * now.Firmness:F0}% as firm as raw";
            browning.text = Doneness.Colour(now.Browning);
        }

        static string OutsideOil(double share) => share < 0.005 ? "soaked in" : $"{100.0 * share:F0}% still outside";

        static string Status(PhysicalValue value) => value.Status.ToString().ToLowerInvariant();

        static void Show(VisualElement element, bool visible) => element.EnableInClassList("hidden", !visible);

        public void ToggleDetails() => Toggle(panel, details);

        public void ToggleCompare()
        {
            Toggle(comparePanel, compare);
            // Both need the right side of the screen.
            if (Root != null && !comparePanel.ClassListContains("hidden") && store.IsOpen) Toggle(drawerPanel, drawer);
        }

        public void ToggleDrawer()
        {
            Toggle(drawerPanel, drawer);
            if (Root != null && store.IsOpen && !comparePanel.ClassListContains("hidden")) Toggle(comparePanel, compare);
        }

        void Toggle(VisualElement what, Button button)
        {
            if (Root == null) return;
            what.ToggleInClassList("hidden");
            button.EnableInClassList("chosen", !what.ClassListContains("hidden"));
        }

        /// <summary>Opens the circular menu around a spot, given in the units of the panel.</summary>
        public void OpenCircle(Vector2 at, string heading, List<Choice> choices) => circle?.Open(at, heading, choices);
        public void CloseMenu() => circle?.Close();

        /// <summary>Goes back one step in the circular menu, or opens the main menu when that is shut.</summary>
        public void Escape()
        {
            if (circle != null && circle.IsOpen) circle.Back();
            else windows?.ShowMenu();
        }

        public void CloseWindow() => windows?.Close();

        public void Say(string text)
        {
            if (Root == null) return;
            message.text = text;
            messageUntil = Time.unscaledTime + MessageSeconds;
        }

        public bool IsOver(Vector2 screen) => Root?.panel != null && Root.panel.Pick(ToPanel(screen)) != null;

        public Vector2 ToPanel(Vector2 screen) =>
            RuntimePanelUtils.ScreenToPanel(Root.panel, new Vector2(screen.x, Screen.height - screen.y));
    }
}
