using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cookin.Rendering;
using Cookin.Simulation;
using UnityEngine;

namespace Cookin.Interaction
{
    public enum Place
    {
        Board,
        Pot,
        Pan,
        Scale,
        Tray,
        Oven,
        AirFryer,
        Steamer,
        Microwave,
        Bath
    }

    /// <summary>Owns every piece in the kitchen and every change to them, so each change can be undone.</summary>
    public sealed class Worktop : MonoBehaviour
    {
        const int UndoLimit = 100;
        const float KnifeGap = 0.7f * SceneScale.UnitsPerMillimetre;
        const float LostBelow = -150f * SceneScale.UnitsPerMillimetre;
        const string SaveMark = "Cookin kitchen 5", MarkBeforeMicrowave = "Cookin kitchen 4", MarkBeforeOven = "Cookin kitchen 3", MarkBeforeOil = "Cookin kitchen 2";

        [SerializeField] Cookery cookery;
        [SerializeField] Material skin;
        [SerializeField] Material flesh;
        [SerializeField] Vector3 startPosition;
        [SerializeField] Vector3 trayCentre;
        [SerializeField] Vector2 trayReach;
        [SerializeField] Vector3 scaleCentre;
        [SerializeField] Vector2 boardReach, scaleReach;

        /// <summary>A piece with its shape and, if it has been cooked, its cooking state. Made on another thread.</summary>
        sealed class Made
        {
            public readonly PieceGeometry Geometry;
            public readonly PieceCooking Cooking;
            public FoodPiece Food => Geometry.Food;

            public Made(FoodPiece food)
            {
                Geometry = new PieceGeometry(food);
                if (!food.IsRaw) Cooking = new PieceCooking(food, Geometry.Surface, Geometry.Hull);
            }
        }

        sealed class Placed
        {
            public PieceModel Model;
            public Pose Pose;
            public bool Held;
        }

        sealed class Change
        {
            public readonly List<Placed> Before = new List<Placed>();
            public readonly List<PieceModel> After = new List<PieceModel>();
            /// <summary>The piece that carries on as the original after carving, if any. Undo puts the original where it is now.</summary>
            public PieceModel Continues;
            public double PutInBefore;
            /// <summary>The recipe step this change added, or 0.</summary>
            public int Step;
            /// <summary>The whole recipe before a fresh start, or null.</summary>
            public Story StoryBefore;
            /// <summary>The clock before a fresh start.</summary>
            public double ClockBefore;
        }

        sealed class Split
        {
            public KitchenPiece Piece;
            public FoodPiece Food;
            public CutResult Cut;
            public Made[] Kept, Removed;
        }

        readonly List<KitchenPiece> pieces = new List<KitchenPiece>();
        readonly List<Change> changes = new List<Change>();
        PhysicsMaterial surface;
        Task running;
        Action finish;
        int nextId = 1;
        int scraps;

        public IReadOnlyList<KitchenPiece> Pieces => pieces;
        public bool Busy => running != null;
        /// <summary>True once anything has been done to the food.</summary>
        public bool HasWork => changes.Count > 0 || pieces.Any(piece => piece.Cooking != null);
        public bool CanUndo => changes.Count > 0 && !Busy;
        public double TotalMass => pieces.Sum(piece => piece.Reading.Mass);
        /// <summary>Water that has left the food here as steam. The pieces plus this, less their oil, add up to what was put in.</summary>
        public double SteamLost => pieces.Sum(piece => piece.Reading.SteamLost);
        /// <summary>Oil the food here has taken up while frying.</summary>
        public double OilTaken => pieces.Sum(piece => piece.Reading.Oil);
        public Story Story { get; private set; } = new Story();
        /// <summary>Mass of all the food ever brought in, which the pieces must always add up to.</summary>
        public double PutInMass { get; private set; }
        /// <summary>How long the last cut took from start to visible result.</summary>
        public double LastCutMilliseconds { get; private set; }

        public event Action<string> Said;
        /// <summary>Raised with the piece that should now be selected, or null.</summary>
        public event Action<KitchenPiece> Changed;

        /// <summary>Raised when a tool has gone through food. True for peeling and scooping.</summary>
        public event Action<bool> Worked;
        /// <summary>Raised when a piece leaves the kitchen, before anything takes its place.</summary>
        public event Action<KitchenPiece> Left;

        void Awake()
        {
            Physics.gravity = Vector3.down * (9.81f * SceneScale.UnitsPerMetre);
            Physics.defaultSolverIterations = 12;
            Time.fixedDeltaTime = 1f / 120f;
            surface = new PhysicsMaterial("Food") { staticFriction = 0.6f, dynamicFriction = 0.5f, bounciness = 0f, bounceCombine = PhysicsMaterialCombine.Minimum };
        }

        void Start() => AddFirstPotato();

        void OnDestroy()
        {
            running?.Wait();
            foreach (KitchenPiece piece in pieces) piece.Model.Destroy();
            foreach (Change change in changes)
                foreach (Placed placed in change.Before) placed.Model.Destroy();
            Destroy(surface);
        }

        void Update()
        {
            if (running == null || !running.IsCompleted) return;
            Task done = running;
            Action then = finish;
            running = null;
            finish = null;
            done.GetAwaiter().GetResult();
            then();
        }

        void FixedUpdate()
        {
            foreach (KitchenPiece piece in pieces)
                if (piece.CentreOfMass.y < LostBelow) PutInTray(piece);
        }

        /// <summary>Splits pieces along one stroke of a knife. Each blade is the same plane, seen from its own piece.</summary>
        public void Cut(IEnumerable<(KitchenPiece piece, PlaneSurface blade)> strokes) =>
            Apply(strokes.Select(stroke => (stroke.piece, (Surface)stroke.blade)), false);

        /// <summary>Takes material off a piece. The rest is still the same piece; what comes off goes to the tray.</summary>
        public void Carve(KitchenPiece piece, Surface tool) => Apply(new[] { (piece, tool) }, true);

        void Apply(IEnumerable<(KitchenPiece piece, Surface tool)> strokes, bool carving)
        {
            if (Busy) return;
            (Split split, Surface tool)[] work = strokes.Select(s => (new Split { Piece = s.piece }, s.tool)).ToArray();
            float started = Time.realtimeSinceStartup;
            int id = nextId;
            Run(() =>
            {
                foreach ((Split split, Surface tool) in work)
                {
                    split.Food = split.Piece.Settle();
                    split.Cut = Cutter.Apply(split.Food, tool, ref id, carving);
                }
                Workers.ForEach(work.Where(w => w.split.Cut.Succeeded), w =>
                {
                    w.split.Kept = Shape(w.split.Cut.Kept);
                    w.split.Removed = Shape(w.split.Cut.Removed);
                });
            }, () =>
            {
                nextId = id;
                Finish(work, carving);
                LastCutMilliseconds = (Time.realtimeSinceStartup - started) * 1000.0;
            });
        }

        /// <summary>One piece at a time: each already uses every processor core, and doing two at once was measured to be slower.</summary>
        static Made[] Shape(List<FoodPiece> pieces) => pieces.Select(piece => new Made(piece)).ToArray();

        void Finish((Split split, Surface tool)[] work, bool carving)
        {
            var change = new Change { PutInBefore = PutInMass };
            string refusal = null, miss = null;
            KitchenPiece selected = null;
            foreach ((Split split, Surface tool) in work)
            {
                if (split.Cut.Succeeded) selected = Replace(split, tool, carving, change);
                else if (split.Cut.Missed) miss = split.Cut.Refusal;
                else refusal = split.Cut.Refusal;
            }

            if (selected == null)
            {
                Said?.Invoke(refusal ?? miss ?? "The knife did not cross any food.");
                return;
            }
            double removed = carving ? work.Sum(w => w.split.Removed.Sum(p => p.Food.Mass)) : 0.0;
            change.Step = Story.Add(new Step
            {
                Kind = !carving ? StepKind.Cut : work[0].tool is PeelSurface ? StepKind.Peel : StepKind.Scoop,
                Start = cookery.Clock, Removed = removed, Pieces = carving ? Array.Empty<PieceNote>() : pieces.Where(p => !IsInTray(p)).Select(Note).ToArray()
            });
            Record(change);
            if (carving) Said?.Invoke($"Took off {Grams(removed)}. It is in the tray.");
            else Said?.Invoke($"{change.Before.Count} cut into {change.After.Count}: {string.Join(", ", change.After.Take(5).Select(m => Grams(m.Food.Mass)))}{(change.After.Count > 5 ? "…" : "")}"
                + (refusal == null ? "" : $" Some food was left whole. {refusal}"));
            Worked?.Invoke(carving);
            Changed?.Invoke(selected);
        }

        KitchenPiece Replace(Split split, Surface tool, bool carving, Change change)
        {
            Pose pose = split.Piece.Pose;
            bool held = split.Piece.Held;
            // Each new piece shrinks about its own middle, so it is put where that middle was in the piece it came from.
            var middles = split.Kept.Concat(split.Removed).ToDictionary(made => made, made => split.Piece.ToWorld(made.Food.CentreOfMass));
            Remove(split.Piece, change);

            Vector3 apart = tool is PlaneSurface plane ? pose.rotation * SceneScale.Direction(plane.Normal) * KnifeGap : Vector3.zero;
            // The larger side stays in the hand; everything else is let go.
            Made main = carving || split.Kept[0].Food.Mass >= split.Removed[0].Food.Mass ? split.Kept[0] : split.Removed[0];
            KitchenPiece mainPiece = null;
            foreach (Made made in split.Kept.Concat(split.Removed))
            {
                bool taken = Array.IndexOf(split.Removed, made) >= 0;
                var place = new Pose(taken ? pose.position + apart : pose.position - apart, pose.rotation);
                KitchenPiece placed = Add(made, place, held && made == main, change);
                placed.Place(place.position + middles[made] - pose.position - pose.rotation * SceneScale.ToScene(made.Food.CentreOfMass), place.rotation);
                if (made == main) mainPiece = placed;
                if (carving && taken) PutInTray(placed);
            }
            if (carving) change.Continues = mainPiece.Model;
            return mainPiece;
        }

        public void Duplicate(KitchenPiece piece)
        {
            if (Busy) return;
            int id = nextId;
            Made copy = null;
            Run(() => copy = new Made(piece.Settle().Duplicate(id)), () =>
            {
                nextId = id + 1;
                var change = new Change { PutInBefore = PutInMass };
                Pose pose = piece.Pose;
                pose.position += Vector3.right * (piece.Bounds.size.x + 5f * SceneScale.UnitsPerMillimetre);
                KitchenPiece placed = Add(copy, pose, true, change);
                PutInMass += copy.Food.RawMass;
                change.Step = Story.Add(new Step { Kind = StepKind.Start, Start = cookery.Clock, Text = $"Take one more piece just like it, {Grams(copy.Food.Mass)}." });
                Record(change);
                LiftClear(placed);
                Said?.Invoke($"Copied piece {piece.Food.Id}. That adds {Grams(copy.Food.Mass)} of food.");
                Changed?.Invoke(placed);
            });
        }

        /// <summary>Clears everything away and brings in a fresh potato of its own shape.</summary>
        /// <param name="size">1 is about 100 mm long.</param>
        public void StartAgain(PotatoKind kind, double size)
        {
            int seed = UnityEngine.Random.Range(1, int.MaxValue);
            StartWith(new Func<int, FoodPiece>[] { id => FoodPiece.CreatePotato(id, new PotatoShape(seed, size), kind) }, null);
        }

        void AddFirstPotato() => StartWith(new Func<int, FoodPiece>[] { FoodPiece.CreatePotato }, null);

        /// <summary>Clears everything away and sets out new food, side by side.</summary>
        /// <param name="makers">Each makes one piece with the number it is given.</param>
        /// <param name="description">First line of the recipe, or null to describe the potato.</param>
        public void StartWith(IReadOnlyList<Func<int, FoodPiece>> makers, string description)
        {
            if (Busy) return;
            int id = nextId;
            var made = new Made[makers.Count];
            Run(() => Workers.For(0, made.Length, i => made[i] = new Made(makers[i](id + i))), () =>
            {
                nextId = id + made.Length;
                var change = new Change { PutInBefore = PutInMass, StoryBefore = Story, ClockBefore = cookery.Clock };
                bool first = pieces.Count == 0 && changes.Count == 0;
                RemoveAll(change);
                Story = new Story();
                cookery.SetClock(0.0);
                float across = -0.5f * made.Sum(m => Room(m));
                KitchenPiece last = null;
                foreach (Made one in made)
                {
                    float x = made.Length == 1 ? 0f : across + 0.5f * Room(one);
                    across += Room(one);
                    Quaternion turn = made.Length == 1 ? Quaternion.Euler(0f, 20f, 0f) : Quaternion.Euler(0f, 90f, 0f);
                    // A slice is thin along the potato, so it would stand on its edge.
                    Double3 half = one.Food.Bounds.HalfSize;
                    if (made.Length > 1 && half.X < half.Y - 1e-6) turn *= Quaternion.Euler(0f, 0f, 90f);
                    last = Add(one, new Pose(startPosition + Vector3.right * x, turn), true, change);
                    Settle(last);
                }
                PutInMass = made.Sum(m => m.Food.RawMass);
                Story.Add(new Step { Kind = StepKind.Start, Text = description ?? $"Take 1 {made[0].Food.Kind.Name.ToLowerInvariant()} potato, {Story.Grams(PutInMass)}." });
                if (!first) Record(change);
                Changed?.Invoke(last);
            });

            // Each piece lies with its long side pointing away from the cook, so its depth is its room.
            float Room(Made one)
            {
                Box box = one.Food.Bounds;
                return (float)(2.0 * box.HalfSize.Z + 0.014) * SceneScale.UnitsPerMetre;
            }
        }

        public void Undo()
        {
            if (!CanUndo) return;
            Change change = changes[changes.Count - 1];
            changes.RemoveAt(changes.Count - 1);

            Placed followed = null;
            foreach (PieceModel model in change.After)
            {
                KitchenPiece piece = pieces.Find(p => p.Model == model);
                Left?.Invoke(piece);
                cookery.Leave(piece);
                if (model == change.Continues) followed = new Placed { Pose = piece.Pose, Held = piece.Held };
                pieces.Remove(piece);
                Remove(piece.gameObject);
                model.Destroy();
            }

            KitchenPiece selected = null;
            foreach (Placed placed in change.Before)
            {
                Placed where = followed ?? placed;
                selected = Add(placed.Model, where.Pose, true, null);
                if (where.Held) continue;
                LiftClear(selected);
            }
            PutInMass = change.PutInBefore;
            if (change.StoryBefore != null)
            {
                Story = change.StoryBefore;
                cookery.SetClock(change.ClockBefore);
            }
            else Story.TakeBack(change.Step, change.After.Select(model => model.Food.Id).ToArray());
            Said?.Invoke("Undone. The food is as it was before that step.");
            Changed?.Invoke(selected);
        }

        public void Save(string path, bool quietly = false)
        {
            if (Busy) return;
            cookery.Running?.Wait();
            string unfinished = path + ".new";
            using (var writer = new BinaryWriter(File.Create(unfinished)))
            {
                writer.Write(SaveMark);
                writer.Write(nextId);
                writer.Write(PutInMass);
                writer.Write(cookery.Clock);
                foreach (Vessel vessel in new[] { cookery.Kitchen.Pot, cookery.Kitchen.Pan })
                {
                    writer.Write((byte)vessel.Contents);
                    writer.Write(vessel.LiquidMass);
                    writer.Write(vessel.Temperature);
                    writer.Write(vessel.Target);
                    writer.Write(vessel.IsOn);
                }
                foreach (HotBox box in new[] { cookery.Kitchen.Oven, cookery.Kitchen.AirFryer })
                {
                    writer.Write(box.Temperature);
                    writer.Write(box.Vapour);
                    writer.Write(box.Target);
                    writer.Write(box.IsOn);
                    writer.Write(box.FanOn);
                    writer.Write(box.GrillOn);
                }
                Steamer steamer = cookery.Kitchen.Steamer;
                writer.Write(steamer.Water.LiquidMass);
                writer.Write(steamer.Temperature);
                writer.Write(steamer.Target);
                writer.Write(steamer.IsOn);
                writer.Write(steamer.Vapour);
                writer.Write(steamer.LidLocked);
                writer.Write(steamer.Pressure);
                Microwave microwave = cookery.Kitchen.Microwave;
                writer.Write(microwave.Temperature);
                writer.Write(microwave.Vapour);
                writer.Write(microwave.Target);
                writer.Write(microwave.IsOn);
                Vessel bath = cookery.Kitchen.Bath;
                writer.Write(bath.LiquidMass);
                writer.Write(bath.Temperature);
                writer.Write(bath.Target);
                writer.Write(bath.IsOn);
                cookery.StorySoFar().Write(writer);
                writer.Write(pieces.Count);
                foreach (KitchenPiece piece in pieces)
                {
                    PieceFile.Write(writer, piece.Settle());
                    Pose pose = piece.Pose;
                    for (int i = 0; i < 3; i++) writer.Write(pose.position[i]);
                    for (int i = 0; i < 4; i++) writer.Write(pose.rotation[i]);
                    writer.Write(piece.Held);
                }
            }
            // Only a complete file ever replaces the previous save.
            if (File.Exists(path)) File.Delete(path);
            File.Move(unfinished, path);
            if (!quietly) Said?.Invoke($"Saved {pieces.Count} {(pieces.Count == 1 ? "piece" : "pieces")}.");
        }

        public void Load(string path)
        {
            if (Busy) return;
            if (!File.Exists(path))
            {
                Said?.Invoke("There is no saved kitchen yet.");
                return;
            }

            var loaded = new List<(Made made, Pose pose, bool held)>();
            int id = 0;
            double putIn = 0.0, clock = 0.0;
            Story story = null;
            Action restoreStove = null;
            bool readable = false;
            Run(() =>
            {
                try
                {
                    using (var reader = new BinaryReader(File.OpenRead(path)))
                    {
                        string mark = reader.ReadString();
                        if (mark != SaveMark && mark != MarkBeforeMicrowave && mark != MarkBeforeOven && mark != MarkBeforeOil) return;
                        bool withOil = mark != MarkBeforeOil, newest = mark == SaveMark;
                        id = reader.ReadInt32();
                        putIn = reader.ReadDouble();
                        clock = reader.ReadDouble();
                        foreach (Vessel vessel in new[] { cookery.Kitchen.Pot, cookery.Kitchen.Pan })
                        {
                            var contents = (Contents)reader.ReadByte();
                            double liquid = reader.ReadDouble(), temperature = reader.ReadDouble(), target = reader.ReadDouble();
                            bool on = reader.ReadBoolean();
                            restoreStove += () => vessel.Restore(contents, liquid, temperature, target, on);
                        }
                        if (newest || mark == MarkBeforeMicrowave)
                        {
                            foreach (HotBox box in new[] { cookery.Kitchen.Oven, cookery.Kitchen.AirFryer })
                            {
                                double temperature = reader.ReadDouble(), vapour = reader.ReadDouble(), target = reader.ReadDouble();
                                bool on = reader.ReadBoolean(), fan = reader.ReadBoolean(), grill = newest && reader.ReadBoolean();
                                restoreStove += () => box.Restore(temperature, vapour, target, on, fan, grill);
                            }
                            double water = reader.ReadDouble(), hot = reader.ReadDouble(), chosen = reader.ReadDouble();
                            bool lit = reader.ReadBoolean();
                            double steam = reader.ReadDouble();
                            bool locked = newest && reader.ReadBoolean();
                            double pressure = newest ? reader.ReadDouble() : Water.NormalPressure;
                            restoreStove += () => cookery.Kitchen.Steamer.Restore(water, hot, chosen, lit, steam, locked, pressure);
                        }
                        if (newest)
                        {
                            double warmth = reader.ReadDouble(), vapour = reader.ReadDouble(), power = reader.ReadDouble();
                            bool waves = reader.ReadBoolean();
                            restoreStove += () => cookery.Kitchen.Microwave.Restore(warmth, vapour, power, waves);
                            double liquid = reader.ReadDouble(), temperature = reader.ReadDouble(), target = reader.ReadDouble();
                            bool on = reader.ReadBoolean();
                            restoreStove += () => cookery.Kitchen.Bath.Restore(Contents.Water, liquid, temperature, target, on);
                        }
                        story = Story.Read(reader, withOil, newest);
                        for (int left = reader.ReadInt32(); left > 0; left--)
                        {
                            var made = new Made(PieceFile.Read(reader, withOil, newest));
                            var position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                            var rotation = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                            loaded.Add((made, new Pose(position, rotation), reader.ReadBoolean()));
                        }
                    }
                    readable = true;
                }
                catch (Exception)
                {
                    // A damaged file can fail in many ways. All of them leave the kitchen as it was, reported below.
                }
            }, () =>
            {
                if (!readable)
                {
                    Said?.Invoke("The saved kitchen could not be read. Nothing was changed.");
                    return;
                }
                var change = new Change { PutInBefore = PutInMass, StoryBefore = Story, ClockBefore = cookery.Clock };
                RemoveAll(change);
                nextId = Math.Max(nextId, id);
                KitchenPiece last = null;
                foreach (var piece in loaded) last = Add(piece.made, piece.pose, piece.held, change);
                PutInMass = putIn;
                Story = story;
                restoreStove();
                cookery.SetClock(clock);
                Record(change);
                Said?.Invoke($"Loaded {loaded.Count} {(loaded.Count == 1 ? "piece" : "pieces")}.");
                Changed?.Invoke(last);
            });
        }

        void Run(Action work, Action then)
        {
            finish = then;
            // No new cooking starts while this is set, but what is already being worked out must finish first.
            Task cooking = cookery.Running;
            running = Workers.Run(() =>
            {
                cooking?.Wait();
                work();
            });
        }

        KitchenPiece Add(Made made, Pose pose, bool held, Change change)
        {
            KitchenPiece piece = Add(new PieceModel(made.Geometry), pose, held, change);
            if (made.Cooking != null) piece.Take(made.Cooking);
            return piece;
        }

        KitchenPiece Add(PieceModel model, Pose pose, bool held, Change change)
        {
            KitchenPiece piece = KitchenPiece.Create(model, pose, held, new[] { skin, flesh }, surface, transform);
            pieces.Add(piece);
            change?.After.Add(model);
            return piece;
        }

        void Remove(KitchenPiece piece, Change change)
        {
            Left?.Invoke(piece);
            cookery.Leave(piece);
            piece.Settle();
            change.Before.Add(new Placed { Model = piece.Model, Pose = piece.Pose, Held = piece.Held });
            pieces.Remove(piece);
            Remove(piece.gameObject);
        }

        static void Remove(GameObject piece)
        {
            // Destruction waits until the end of the frame, so stop it colliding with its replacement now.
            piece.SetActive(false);
            Destroy(piece);
        }

        void RemoveAll(Change change)
        {
            foreach (KitchenPiece piece in pieces.ToArray()) Remove(piece, change);
        }

        void Record(Change change)
        {
            changes.Add(change);
            if (changes.Count <= UndoLimit) return;
            foreach (Placed placed in changes[0].Before) placed.Model.Destroy();
            changes.RemoveAt(0);
        }

        /// <summary>Raises a piece until nothing is inside it, then sets it down on whatever is below.</summary>
        void LiftClear(KitchenPiece piece)
        {
            piece.Place(piece.transform.position + Vector3.up * (150f * SceneScale.UnitsPerMillimetre), piece.transform.rotation);
            Settle(piece);
        }

        static void Settle(KitchenPiece piece)
        {
            float room = piece.RoomBelow(400f * SceneScale.UnitsPerMillimetre) - 0.5f * SceneScale.UnitsPerMillimetre;
            piece.Place(piece.transform.position + Vector3.down * room, piece.transform.rotation);
            piece.Hold(false);
        }

        public void PutInTray(KitchenPiece piece)
        {
            // Successive scraps go to different spots so they pile up instead of overlapping.
            float across = Mathf.Repeat(scraps * 0.618f, 1f) - 0.5f, along = Mathf.Repeat(scraps * 0.414f, 1f) - 0.5f;
            scraps++;
            SetDown(piece, trayCentre + new Vector3(across * trayReach.x, 0f, along * trayReach.y));
        }

        /// <summary>Puts pieces somewhere, each on the lowest free spot there, so they spread out before they pile up.</summary>
        public void Send(IReadOnlyList<KitchenPiece> which, Place to)
        {
            // Large pieces first; small ones fit in between.
            foreach (KitchenPiece piece in which.OrderByDescending(p => p.Food.Volume))
            {
                Vector2 half = new Vector2(piece.Bounds.extents.x, piece.Bounds.extents.z);
                (Vector3 centre, Vector2 reach) = Room(to);
                bool round = to == Place.Pot || to == Place.Pan || to == Place.Steamer || to == Place.Bath;
                reach = round ? Vector2.one * Mathf.Max(0f, reach.x - half.magnitude) : Vector2.Max(reach - half, Vector2.zero);

                piece.Hold(true);
                Vector3 best = centre;
                float lowest = float.MaxValue;
                for (int i = 0; i < SpotsTried; i++)
                {
                    // A sunflower's seeds: evenly spread, starting from the middle.
                    float away = Mathf.Sqrt(i / (float)SpotsTried), angle = i * 2.39996f;
                    Vector3 spot = centre + new Vector3(away * Mathf.Cos(angle) * reach.x, 0f, away * Mathf.Sin(angle) * reach.y);
                    piece.Place(piece.transform.position + spot + Vector3.up * DropHeight - piece.CentreOfMass, piece.transform.rotation);
                    float height = -piece.RoomBelow(2f * DropHeight);
                    if (height > lowest - 0.5f * SceneScale.UnitsPerMillimetre) continue;
                    lowest = height;
                    best = spot;
                }
                SetDown(piece, best);
            }
        }

        const int SpotsTried = 48;
        const float DropHeight = 200f * SceneScale.UnitsPerMillimetre;

        (Vector3 centre, Vector2 reach) Room(Place place)
        {
            Spot spot = SpotFor(place);
            if (spot != Spot.Air) return (cookery.FloorOf(spot), cookery.ReachOf(spot));
            switch (place)
            {
                case Place.Scale: return (scaleCentre, scaleReach);
                case Place.Tray: return (trayCentre, 0.5f * trayReach);
                default: return (new Vector3(startPosition.x, 0f, startPosition.z), boardReach);
            }
        }

        /// <summary>What heats food at this place, or Air where nothing does.</summary>
        public static Spot SpotFor(Place place)
        {
            switch (place)
            {
                case Place.Pot: return Spot.Pot;
                case Place.Pan: return Spot.Pan;
                case Place.Oven: return Spot.Oven;
                case Place.AirFryer: return Spot.AirFryer;
                case Place.Steamer: return Spot.Steamer;
                case Place.Microwave: return Spot.Microwave;
                case Place.Bath: return Spot.Bath;
                default: return Spot.Air;
            }
        }

        /// <summary>Where a piece is now.</summary>
        public Place PlaceOf(KitchenPiece piece)
        {
            Spot spot = cookery.SpotOf(piece);
            foreach (Place place in new[] { Place.Pot, Place.Pan, Place.Oven, Place.AirFryer, Place.Steamer, Place.Microwave, Place.Bath })
                if (spot == SpotFor(place)) return place;
            if (IsInTray(piece)) return Place.Tray;
            Vector3 from = piece.CentreOfMass - scaleCentre;
            return Mathf.Abs(from.x) < scaleReach.x && Mathf.Abs(from.z) < scaleReach.y ? Place.Scale : Place.Board;
        }

        /// <summary>Turns a piece over where it lies.</summary>
        public void TurnOver(KitchenPiece piece, Quaternion turn)
        {
            piece.Hold(true);
            piece.Turn(turn);
            LiftClear(piece);
        }

        /// <summary>Lowers a piece from above onto whatever is at that place.</summary>
        public void SetDown(KitchenPiece piece, Vector3 spot)
        {
            piece.Hold(true);
            piece.Place(piece.transform.position + spot - piece.CentreOfMass, piece.transform.rotation);
            LiftClear(piece);
        }

        public bool IsInTray(KitchenPiece piece)
        {
            Vector3 from = piece.CentreOfMass - trayCentre;
            return Mathf.Abs(from.x) < 0.9f * trayReach.x && Mathf.Abs(from.z) < 0.8f * trayReach.y;
        }

        public static PieceNote Note(KitchenPiece piece)
        {
            PieceModel model = piece.Model;
            return new PieceNote { Id = piece.Food.Id, Mass = piece.Reading.Mass, Length = model.Length, Width = model.Width, Thickness = model.Thickness, Oil = piece.Reading.Oil };
        }

        public static string Grams(double kilograms) => $"{kilograms * 1000.0:F2} g";
    }
}
