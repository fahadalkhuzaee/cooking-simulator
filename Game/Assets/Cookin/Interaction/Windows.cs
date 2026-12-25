using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cookin.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Cookin.Interaction
{
    /// <summary>The menu and its pages: new food, recipe, challenges and help.</summary>
    public sealed class Windows
    {
        const string Help =
            "LOOKING\n" +
            "Right mouse button turns the view, middle button slides it, the wheel zooms. V jumps between board, stove and oven, F looks at the picked piece.\n\n" +
            "CUTTING\n" +
            "1 hand, 2 knife, 3 scoop, 4 peeler, 5 thermometer. The knife cuts along your line of sight; hold Shift to cut straight down. Everything you take off lands in the tray, so nothing is ever lost.\n\n" +
            "PICKING\n" +
            "Click a piece with the hand. Ctrl + click adds more. A double click, or Ctrl + A, picks every piece in the same place. W A S D Q E turn food, R turns it over, Shift + R gives a quarter turn, Space holds it in the air or lets it go, Delete sends it to the tray, C copies it.\n\n" +
            "COOKING\n" +
            "Switch on the pot or the pan and choose a temperature. Water stops at 100 °C however high you set it. Put food in with the buttons or drop it in by hand. Cold food cools the pot, just as in a real kitchen.\n\n" +
            "OVEN, AIR FRYER, STEAMER\n" +
            "They stand to the right of the stove. Let them heat up first. Hot air comes from the top of the air fryer, so a full basket browns on top and stays pale below unless you turn the food. In the steamer, steam turns to water on cold food, which heats it fast and keeps it from drying." +
            "TIME\n" +
            "P pauses. [ and ] slow down and speed up. The timer pauses the clock and rings.\n\n" +
            "SEEING\n" +
            "T shows heat. X opens food up to show its inside; the food itself stays whole. The other view buttons show water, softness and browning. G opens the comparison table and graph. Tab shows all numbers.\n\n" +
            "KEEPING\n" +
            "Backspace undoes the last change to the food, but the clock runs on. F5 saves, F9 loads.\n\n" +
            "WHAT IS REAL\n" +
            "Heat, water, softness and browning are calculated in every cubic millimetre. Numbers marked literature come from published measurements; numbers marked estimated are our best judgement and may be off. The simulator describes texture, colour and temperature. It never judges whether food is safe.";

        readonly VisualElement root, shade;
        readonly Dictionary<string, VisualElement> pages = new Dictionary<string, VisualElement>();
        readonly Label title, recipe, savedWhere;
        readonly Worktop worktop;
        readonly Cookery cookery;
        readonly Notebook notebook;
        readonly Challenges challenges;
        readonly List<Button> kinds = new List<Button>();
        readonly List<Label> progress = new List<Label>();
        readonly Slider size;
        readonly Button lastTime;
        PotatoKind kind = PotatoKind.AllRound;

        public bool IsOpen => !shade.ClassListContains("hidden");

        public Windows(VisualElement root, Worktop worktop, Cookery cookery, Notebook notebook, Challenges challenges, KitchenSound sound)
        {
            this.root = root;
            this.worktop = worktop;
            this.cookery = cookery;
            this.notebook = notebook;
            this.challenges = challenges;
            shade = root.Q("shade");
            title = root.Q<Label>("window-title");
            foreach (string page in new[] { "menu", "food", "recipe", "challenges", "help" }) pages[page] = root.Q("page-" + page);

            Click("close", Close);
            Click("resume", Close);
            lastTime = Click("last-time", () => Then(() => worktop.Load(Autosave.Path)));
            Click("open-food", () => Show("food", "New food"));
            Click("open-challenges", () => Show("challenges", "Challenges"));
            Click("open-help", () => Show("help", "Help"));
            Click("save", () => Then(() => worktop.Save(Cook.SavePath)));
            Click("load", () => Then(() => worktop.Load(Cook.SavePath)));
            Click("fullscreen", () => Screen.fullScreenMode = Screen.fullScreen ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow);
            // A browser tab is closed, not quit.
            Click("quit", Application.Quit).EnableInClassList("hidden", Application.platform == RuntimePlatform.WebGLPlayer);
            var volume = root.Q<Slider>("volume");
            volume.focusable = false;
            volume.SetValueWithoutNotify(sound.Volume);
            volume.RegisterValueChangedCallback(change => sound.Volume = change.newValue);

            root.Q<Label>("help-text").text = Help;
            recipe = root.Q<Label>("recipe-text");
            savedWhere = root.Q<Label>("saved-where");
            Click("save-recipe", () => SaveText("Recipe", ".txt", path => File.WriteAllText(path, cookery.StorySoFar().Recipe())));
            Click("save-table", () => SaveText("Graphs", ".csv", notebook.WriteTable));

            size = root.Q<Slider>("potato-size");
            size.focusable = false;
            size.value = 1f;
            foreach (PotatoKind one in PotatoKind.All)
            {
                var button = new Button { text = $"{one.Name}\n{one.Description}" };
                button.AddToClassList("kind");
                button.clicked += () => kind = one;
                root.Q("kinds").Add(button);
                kinds.Add(button);
            }
            Click("bring", () => Then(() => worktop.StartAgain(kind, size.value)));
            foreach (Experiment experiment in Experiment.All)
            {
                VisualElement entry = Entry(experiment.Name, experiment.Question);
                var button = new Button { text = "Set out" };
                button.clicked += () => Then(() => worktop.StartWith(experiment.Pieces, experiment.FirstStep));
                entry.Add(button);
                root.Q<ScrollView>("experiments").Add(entry);
            }
            foreach (Challenges.Challenge challenge in challenges.All)
            {
                VisualElement entry = Entry(challenge.Name, challenge.Goal);
                var side = new Label();
                side.AddToClassList("entry-side");
                entry.Add(side);
                progress.Add(side);
                root.Q<ScrollView>("challenges").Add(entry);
            }
            Click("forget", challenges.Forget);
        }

        Button Click(string name, Action action)
        {
            var button = root.Q<Button>(name);
            button.clicked += action;
            return button;
        }

        void Then(Action action)
        {
            Close();
            action();
        }

        static VisualElement Entry(string name, string text)
        {
            var entry = new VisualElement();
            entry.AddToClassList("entry");
            var words = new VisualElement();
            words.AddToClassList("entry-text");
            var head = new Label(name);
            head.AddToClassList("entry-title");
            words.Add(head);
            var body = new Label(text);
            body.AddToClassList("entry-text");
            words.Add(body);
            entry.Add(words);
            return entry;
        }

        void Show(string page, string heading)
        {
            shade.RemoveFromClassList("hidden");
            title.text = heading;
            foreach (KeyValuePair<string, VisualElement> one in pages) one.Value.EnableInClassList("hidden", one.Key != page);
        }

        public void ShowMenu()
        {
            Show("menu", "Cooking Simulator");
            lastTime.EnableInClassList("hidden", !File.Exists(Autosave.Path));
        }

        public void ShowRecipe()
        {
            Show("recipe", "Recipe so far");
            string text = cookery.StorySoFar().Recipe();
            recipe.text = text == "" ? "Nothing has been done yet." : text;
            savedWhere.text = "";
        }

        public void Close() => shade.AddToClassList("hidden");

        public void Update()
        {
            if (!IsOpen) return;
            for (int i = 0; i < kinds.Count; i++) kinds[i].EnableInClassList("chosen", PotatoKind.All[i] == kind);
            size.label = $"About {100f * size.value:F0} mm long";
            for (int i = 0; i < progress.Count; i++) progress[i].text = challenges.All[i].Done ? "Done" : challenges.All[i].Progress;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern void CookinDownload(string name, string text);
#endif

        void SaveText(string name, string ending, Action<string> write)
        {
            string folder = Path.Combine(Application.persistentDataPath, "Notes");
            try
            {
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, $"{name} {DateTime.Now:yyyy-MM-dd HH.mm.ss}{ending}");
                write(path);
#if UNITY_WEBGL && !UNITY_EDITOR
                CookinDownload(Path.GetFileName(path), File.ReadAllText(path));
                File.Delete(path);
                savedWhere.text = "Sent to your downloads.";
#else
                savedWhere.text = $"Saved as {path}";
#endif
            }
            catch (IOException problem)
            {
                savedWhere.text = $"Could not be saved: {problem.Message}";
            }
        }
    }
}
