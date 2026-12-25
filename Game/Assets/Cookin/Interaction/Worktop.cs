using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cookin.Rendering;
using Cookin.Simulation;
using UnityEngine;
using Room = Cookin.Simulation.Room;

namespace Cookin.Interaction
{
    /// <summary>Owns all the food in the kitchen and every change to it, so each change can be undone. Asks the rules before it does anything.</summary>
    public sealed class Worktop : MonoBehaviour
    {
        const int UndoLimit = 100;
        const string SaveMark = "Cookin kitchen 6", MarkBeforePortions = "Cookin kitchen 5", MarkBeforeMicrowave = "Cookin kitchen 4", MarkBeforeOven = "Cookin kitchen 3", MarkBeforeOil = "Cookin kitchen 2";
        const double HeapOnBoard = 0.08;

        [SerializeField] Cookery cookery;
        [SerializeField] Material skin, flesh;
        /// <summary>Middle of the board and of the scale's plate, in the scene. The reach is from there to the sides.</summary>
        [SerializeField] Vector3 boardCentre, scaleCentre;
        [SerializeField] Vector2 boardReach, scaleReach;

        /// <summary>Food with its shape and, if it has been cooked, its cooking state. Made on another thread.</summary>
        sealed class Made
        {
            public readonly PieceGeometry Geometry;
            public readonly PieceCooking Cooking;
            public readonly int Count;
            public FoodPiece Food => Geometry.Food;

            public Made(Share share, PieceGeometry same = null)
            {
                Count = share.Count;
                Geometry = same == null ? new PieceGeometry(share.Piece) : new PieceGeometry(share.Piece, same);
                if (!share.Piece.IsRaw) Cooking = new PieceCooking(share.Piece, Geometry.Surface, Geometry.Hull);
            }

            /// <summary>Works out the shape of equal pieces only once.</summary>
            public static Made[] From(IReadOnlyList<Share> shares)
            {
                var made = new Made[shares.Count];
                int First(int i) => Enumerable.Range(0, i + 1).First(j => shares[j].Piece.HasShapeOf(shares[i].Piece));
                int[] first = Enumerable.Range(0, made.Length).Select(First).ToArray();
                Workers.For(0, made.Length, i =>
                {
                    if (first[i] == i) made[i] = new Made(shares[i]);
                });
                Workers.For(0, made.Length, i => made[i] ??= new Made(shares[i], made[first[i]].Geometry));
                return made;
            }
        }

        sealed class Change
        {
            public readonly List<Batch> Before = new List<Batch>(), After = new List<Batch>();
            public double PutInBefore;
            /// <summary>The recipe step this change added, or 0.</summary>
            public int Step;
            /// <summary>The whole recipe before a fresh start, or null.</summary>
            public Story StoryBefore;
            /// <summary>The clock before a fresh start.</summary>
            public double ClockBefore;
        }

        readonly List<Batch> batches = new List<Batch>();
        readonly List<KitchenPiece> pieces = new List<KitchenPiece>();
        readonly List<Change> changes = new List<Change>();
        Task running;
        Action finish;
        int nextId = 1, nextBatch = 1;

        public IReadOnlyList<Batch> Batches => batches;
        /// <summary>One for each group that shares a state.</summary>
        public IReadOnlyList<KitchenPiece> Pieces => pieces;
        public bool Busy => running != null;
        /// <summary>True once anything has been done to the food.</summary>
        public bool HasWork => changes.Count > 0 || pieces.Any(piece => piece.Cooking != null);
        public bool CanUndo => changes.Count > 0 && !Busy;
        public double TotalMass => pieces.Sum(piece => piece.Count * piece.Reading.Mass);
        /// <summary>Water that has left the food here as steam. The food plus this, less its oil, adds up to what was put in.</summary>
        public double SteamLost => pieces.Sum(piece => piece.Count * piece.Reading.SteamLost);
        /// <summary>Oil the food here has taken up while frying.</summary>
        public double OilTaken => pieces.Sum(piece => piece.Count * piece.Reading.Oil);
        public Story Story { get; private set; } = new Story();
        /// <summary>Raw weight of all the food here, which everything must always add up to.</summary>
        public double PutInMass { get; private set; }
        /// <summary>How long the last piece of work took from start to visible result.</summary>
        public double LastWorkMilliseconds { get; private set; }

        public event Action<string> Said;
        /// <summary>Raised with the food that should now be selected, or null.</summary>
        public event Action<Batch> Changed;
        /// <summary>Raised when food has been cut or peeled.</summary>
        public event Action Worked;
        /// <summary>Raised with the weight of food that was just put down somewhere, in kg.</summary>
        public event Action<double> PutDown;
        /// <summary>Raised when food leaves the kitchen, before anything takes its place.</summary>
        public event Action<KitchenPiece> Left;

        void Start() => StartAgain();

        void OnDestroy()
        {
            running?.Wait();
            foreach (KitchenPiece piece in pieces) piece.Destroy();
            foreach (Change change in changes) Forget(change);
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

        void LateUpdate()
        {
            foreach (KitchenPiece piece in pieces) piece.Draw(skin, flesh);
        }

        bool LidShut => !cookery.Kitchen.Steamer.CanOpen;

        /// <summary>Why this food cannot be cut like this now, or null when it can.</summary>
        public string WhyNotCut(Batch batch, NamedCut cut)
        {
            return Rules.WhyNotCut(batch.Place, batch.Pieces.Select(piece => piece.Food).ToList(), batch.Pieces.Select(piece => piece.Scale).ToList(), batch.Reading.Firmness, cut);
        }

        public string WhyNotPeel(Batch batch)
        {
            double skinArea = batch.Pieces.Sum(piece => piece.Count * piece.Model.Surface.SkinArea), area = batch.Pieces.Sum(piece => piece.Count * piece.Model.Surface.Area);
            return Rules.WhyNotPeel(batch.Place, skinArea / area, batch.Pieces.Max(piece => piece.Model.Thickness));
        }

        public string WhyNotMove(Batch batch, Place to)
        {
            string why = Rules.WhyNotMove(batch.Place, to, LidShut);
            if (why != null) return why;
            Spot spot = SpotFor(to);
            double there = batches.Where(other => other.Place == to).Sum(Volume);
            return cookery.Kitchen.RunsOver(spot, there + Volume(batch)) ? Rules.Overflow(to) : null;
        }

        static double Volume(Batch batch) => batch.Pieces.Sum(piece => piece.Count * piece.Reading.Volume);

        public string WhyNotTurn(Batch batch, bool quarter)
        {
            string why = Rules.WhyNotTurnOver(batch.Place, LidShut);
            if (why != null || !quarter) return why;
            // Turned by a quarter, what was the width becomes the height.
            return Rules.WhyNotStandOn(batch.Pieces.Max(piece => piece.HeightNow), batch.Pieces.Max(piece => piece.Width));
        }

        /// <summary>Brings a chosen weight of raw food out of the drawer.</summary>
        /// <param name="cut">Null for whole potatoes.</param>
        public void BringOut(PotatoKind kind, NamedCut cut, double kilograms)
        {
            if (Busy) return;
            int id = nextId, seed = UnityEngine.Random.Range(1, int.MaxValue);
            Made[] made = null;
            string refusal = null;
            Run(() =>
            {
                refusal = Portion.WhyNot(kind, cut, kilograms);
                if (refusal == null) made = Made.From(Portion.Spread(Portion.Make(kind, cut, kilograms, ref id, seed), ref id));
            }, () =>
            {
                if (refusal != null)
                {
                    Said?.Invoke(refusal);
                    return;
                }
                nextId = id;
                var change = new Change { PutInBefore = PutInMass };
                Batch batch = Add(cut == null ? "Potato" : cut.Name, made, Place.Board, change);
                double raw = made.Sum(m => m.Count * m.Food.RawMass);
                PutInMass += raw;
                string what = $"{Story.Grams(raw)} of {kind.Name.ToLowerInvariant()} potato", pieces = Story.Count(batch.Count, cut == null ? "whole potato" : cut.Piece);
                change.Step = Story.Add(new Step { Kind = StepKind.Start, Start = cookery.Clock, Text = $"Take {what}, {(cut == null ? pieces.Replace("potatos", "potatoes") : $"cut into {cut.Name.ToLowerInvariant()} ({cut.SizeText}): {pieces}")}." });
                Record(change);
                Said?.Invoke($"{batch.Name}: {pieces.Replace("potatos", "potatoes")}, {Story.Grams(raw)}{(batch.Place == Place.Board ? "" : ". The board is full, so it is in the drawer")}.");
                Changed?.Invoke(batch);
            });
        }

        /// <summary>Cuts food up. What does not make full pieces goes into the drawer.</summary>
        public void Cut(IReadOnlyList<Batch> which, NamedCut cut) =>
            WorkOn(which, batch => WhyNotCut(batch, cut), StepKind.Cut, (Batch batch, ref int id) => Preparation.Cut(Shares(batch), batch.Pieces.Select(piece => piece.Scale).ToList(), cut, ref id),
                cut.Name, "Offcuts", (batch, made, rest) => $"Cut the {batch.Name.ToLowerInvariant()} into {cut.Name.ToLowerInvariant()} ({cut.SizeText}): {Story.Count(made.Sum(m => m.Count), cut.Piece)}, {Weigh(made)}.{(rest.Length == 0 ? "" : $" {Weigh(rest)} is left over.")}");

        /// <summary>Takes the skin off. The peelings go into the drawer.</summary>
        public void Peel(IReadOnlyList<Batch> which) =>
            WorkOn(which, WhyNotPeel, StepKind.Peel, (Batch batch, ref int id) => Preparation.Peel(Shares(batch), batch.Pieces.Select(piece => piece.Scale).ToList(), ref id),
                null, "Peelings", (batch, made, rest) => $"Peel the {batch.Name.ToLowerInvariant()}. {Weigh(rest)} comes off and {Weigh(made)} is left.");

        delegate Prepared Preparing(Batch batch, ref int id);

        static string Weigh(Made[] food) => Story.Grams(food.Sum(m => m.Count * m.Food.Mass));

        /// <summary>The food as it is this moment. Only while nothing cooks.</summary>
        static List<Share> Shares(Batch batch) => batch.Pieces.Select(piece => new Share(piece.Settle(), piece.Count)).ToList();

        void WorkOn(IReadOnlyList<Batch> which, Func<Batch, string> whyNot, StepKind kind, Preparing prepare, string name, string restName, Func<Batch, Made[], Made[], string> tell)
        {
            if (Busy) return;
            string refusal = null;
            var work = new List<Batch>();
            foreach (Batch batch in which)
            {
                string why = whyNot(batch);
                if (why == null) work.Add(batch);
                else refusal = why;
            }
            if (work.Count == 0)
            {
                Said?.Invoke(refusal);
                return;
            }
            float started = Time.realtimeSinceStartup;
            int id = nextId;
            var results = new List<(Batch batch, Made[] made, Made[] rest)>();
            Run(() =>
            {
                foreach (Batch batch in work)
                {
                    Prepared prepared = prepare(batch, ref id);
                    if (prepared.Refusal != null) refusal = prepared.Refusal;
                    else results.Add((batch, Made.From(Portion.Spread(prepared.Pieces, ref id)), Made.From(prepared.Rest)));
                }
            }, () =>
            {
                nextId = id;
                if (results.Count == 0)
                {
                    Said?.Invoke(refusal);
                    return;
                }
                var change = new Change { PutInBefore = PutInMass };
                Batch last = null;
                var told = new List<string>();
                foreach ((Batch batch, Made[] made, Made[] rest) in results)
                {
                    told.Add(tell(batch, made, rest));
                    Remove(batch, change);
                    last = Add(name ?? batch.Name, made, Place.Board, change);
                    if (rest.Length > 0) Add(restName, rest, Place.Drawer, change);
                }
                change.Step = Story.Add(new Step { Kind = kind, Start = cookery.Clock, Text = string.Join(" ", told), Pieces = pieces.Where(piece => piece.Batch.Place != Place.Drawer).Select(Note).ToArray() });
                Record(change);
                Said?.Invoke(told[told.Count - 1] + (refusal == null ? "" : $" Some was left as it was: {refusal}"));
                LastWorkMilliseconds = (Time.realtimeSinceStartup - started) * 1000.0;
                Worked?.Invoke();
                Changed?.Invoke(last);
            });
        }

        /// <summary>Sets some pieces of a portion apart, taken evenly from all of it.</summary>
        public void Divide(Batch batch, int apart)
        {
            string refusal = Rules.WhyNotDivide(batch.Count);
            if (Busy || refusal != null)
            {
                if (refusal != null) Said?.Invoke(refusal);
                return;
            }
            int id = nextId;
            Made[] taken = null, left = null;
            Run(() =>
            {
                List<Share> gone = new List<Share>(), stay = new List<Share>();
                long all = batch.Count, before = 0;
                foreach (Share share in Shares(batch))
                {
                    int going = (int)((before + share.Count) * apart / all - before * apart / all);
                    before += share.Count;
                    if (going > 0) gone.Add(new Share(share.Piece.Renamed(id++), going));
                    if (share.Count > going) stay.Add(new Share(share.Piece, share.Count - going));
                }
                taken = Made.From(gone);
                left = Made.From(stay);
            }, () =>
            {
                nextId = id;
                var change = new Change { PutInBefore = PutInMass };
                Remove(batch, change);
                Batch first = Add(batch.Name, left, batch.Place, change, batch.Quarters), second = Add(batch.Name, taken, batch.Place, change, batch.Quarters);
                Record(change);
                Said?.Invoke($"{Story.Count(second.Count, "piece")}, {second.Weight}, set apart as {second.Name}. {first.Weight} stays together.");
                Changed?.Invoke(second);
            });
        }

        /// <summary>Adds the same again, in the same state.</summary>
        public void Duplicate(Batch batch)
        {
            if (Busy) return;
            int id = nextId;
            Made[] copy = null;
            Run(() => copy = Made.From(Shares(batch).Select(share => new Share(share.Piece.Duplicate(id++), share.Count)).ToList()), () =>
            {
                nextId = id;
                var change = new Change { PutInBefore = PutInMass };
                Batch added = Add(batch.Name, copy, WhyNotMove(batch, batch.Place) == Rules.WhyNotMove(batch.Place, batch.Place, LidShut) ? batch.Place : Place.Drawer, change, batch.Quarters);
                PutInMass += copy.Sum(m => m.Count * m.Food.RawMass);
                change.Step = Story.Add(new Step { Kind = StepKind.Start, Start = cookery.Clock, Text = $"Take the same again: {batch.Name.ToLowerInvariant()}, {added.Weight}." });
                Record(change);
                Said?.Invoke($"The same again: {added.Name}, {added.Weight}.");
                Changed?.Invoke(added);
            });
        }

        /// <summary>Takes food out of the kitchen for good. Undo brings it back.</summary>
        public void Discard(Batch batch)
        {
            if (Busy) return;
            cookery.Running?.Wait();
            var change = new Change { PutInBefore = PutInMass };
            PutInMass -= batch.Pieces.Sum(piece => piece.Count * piece.Food.RawMass);
            string text = $"Threw away {batch.Weight} of {batch.Name.ToLowerInvariant()}.";
            Remove(batch, change);
            Record(change);
            Said?.Invoke(text);
            Changed?.Invoke(null);
        }

        /// <summary>Clears the kitchen and takes one ordinary potato.</summary>
        public void StartAgain() => StartWith(new[] { new Experiment.Item("Potato", id => new List<Share> { new Share(FoodPiece.CreatePotato(id), 1) }) }, "Take 1 all-round potato, 244 g.");

        /// <summary>Clears everything away and sets out new food, side by side.</summary>
        /// <param name="description">First line of the recipe.</param>
        public void StartWith(IReadOnlyList<Experiment.Item> items, string description)
        {
            if (Busy) return;
            int id = nextId;
            var made = new Made[items.Count][];
            Run(() =>
            {
                for (int i = 0; i < made.Length; i++)
                {
                    List<Share> shares = items[i].Make(id);
                    id += shares.Count;
                    made[i] = Made.From(shares);
                }
            }, () =>
            {
                nextId = id;
                var change = new Change { PutInBefore = PutInMass, StoryBefore = Story, ClockBefore = cookery.Clock };
                bool first = batches.Count == 0 && changes.Count == 0;
                RemoveAll(change);
                Story = new Story();
                cookery.SetClock(0.0);
                Batch last = null;
                for (int i = 0; i < made.Length; i++) last = Add(items[i].Name, made[i], Place.Board, change);
                PutInMass = made.Sum(some => some.Sum(m => m.Count * m.Food.RawMass));
                if (description != null) Story.Add(new Step { Kind = StepKind.Start, Text = description });
                if (!first) Record(change);
                Changed?.Invoke(last);
            });
        }

        public void Undo()
        {
            if (!CanUndo) return;
            cookery.Running?.Wait();
            Change change = changes[changes.Count - 1];
            changes.RemoveAt(changes.Count - 1);
            // Nothing may go in or out of a locked steamer, not even like this.
            foreach (Batch batch in change.After)
            {
                TakeOut(batch);
                foreach (KitchenPiece piece in batch.Pieces) piece.Destroy();
            }
            foreach (Batch batch in change.Before) Return(batch, batch.Place == Place.Steamer && LidShut ? Place.Drawer : batch.Place);
            PutInMass = change.PutInBefore;
            if (change.StoryBefore != null)
            {
                Story = change.StoryBefore;
                cookery.SetClock(change.ClockBefore);
            }
            else Story.TakeBack(change.Step, change.After.SelectMany(batch => batch.Pieces).Select(piece => piece.Food.Id).ToArray());
            Said?.Invoke("Undone. The food is as it was before that step.");
            Changed?.Invoke(change.Before.LastOrDefault());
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
                writer.Write(batches.Count);
                foreach (Batch batch in batches)
                {
                    writer.Write(batch.Name);
                    writer.Write((byte)batch.Place);
                    writer.Write(batch.Quarters);
                    writer.Write(batch.Pieces.Count);
                    foreach (KitchenPiece piece in batch.Pieces)
                    {
                        PieceFile.Write(writer, piece.Settle());
                        writer.Write(piece.Count);
                    }
                }
            }
            // Only a complete file ever replaces the previous save.
            if (File.Exists(path)) File.Delete(path);
            File.Move(unfinished, path);
            if (!quietly) Said?.Invoke($"Saved. {Story.Count(batches.Count, "portion")} of food.");
        }

        public void Load(string path)
        {
            if (Busy) return;
            if (!File.Exists(path))
            {
                Said?.Invoke("There is no saved kitchen yet.");
                return;
            }

            var loaded = new List<(string name, Made[] made, Place place, int quarters)>();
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
                        if (mark != SaveMark && mark != MarkBeforePortions && mark != MarkBeforeMicrowave && mark != MarkBeforeOven && mark != MarkBeforeOil) return;
                        bool withOil = mark != MarkBeforeOil, portions = mark == SaveMark, newest = portions || mark == MarkBeforePortions;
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
                        story = Story.Read(reader, withOil, newest, portions);
                        if (portions)
                        {
                            for (int left = reader.ReadInt32(); left > 0; left--)
                            {
                                string name = reader.ReadString();
                                var place = (Place)reader.ReadByte();
                                int quarters = reader.ReadInt32();
                                var shares = new Share[reader.ReadInt32()];
                                for (int i = 0; i < shares.Length; i++) shares[i] = new Share(PieceFile.Read(reader, withOil, newest), reader.ReadInt32());
                                loaded.Add((name, Made.From(shares), place, quarters));
                            }
                        }
                        else loaded.AddRange(ReadLoosePieces(reader, withOil, newest));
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
                Batch last = null;
                foreach (var one in loaded) last = Add(one.name, one.made, one.place, change, one.quarters, true);
                PutInMass = putIn;
                Story = story;
                restoreStove();
                cookery.SetClock(clock);
                Record(change);
                Said?.Invoke($"Loaded. {Story.Count(loaded.Count, "portion")} of food.");
                Changed?.Invoke(last);
            });
        }

        /// <summary>
        /// Older kitchens had single pieces lying in any way. Each becomes a portion of its own where it was, the same way up.
        /// What was in the scrap tray goes into the drawer together.
        /// </summary>
        List<(string, Made[], Place, int)> ReadLoosePieces(BinaryReader reader, bool withOil, bool withPeel)
        {
            const float trayX = -290f, reachX = 85f, reachZ = 120f;
            var loose = new List<(string, Made[], Place, int)>();
            var scraps = new List<Share>();
            for (int left = reader.ReadInt32(); left > 0; left--)
            {
                var share = new Share(PieceFile.Read(reader, withOil, withPeel), 1);
                var position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                var rotation = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                reader.ReadBoolean();
                Vector3 middle = (position + rotation * SceneScale.ToScene(share.Piece.CentreOfMass)) / SceneScale.UnitsPerMillimetre;
                if (Mathf.Abs(middle.x - trayX) < reachX && Mathf.Abs(middle.z) < reachZ)
                {
                    scraps.Add(share);
                    continue;
                }
                var made = new Made(share);
                Double3 down = new Resting(share.Piece, made.Geometry.Surface, made.Geometry.Hull).Down;
                bool over = (rotation * SceneScale.Direction(down)).y > 0f;
                Spot spot = cookery.Kitchen.SpotOf(SceneScale.ToFood(middle * SceneScale.UnitsPerMillimetre));
                loose.Add((share.Piece.Faces.All(face => face.IsSkin) ? "Potato" : "Piece", new[] { made }, PlaceFor(spot), over ? 2 : 0));
            }
            if (scraps.Count > 0) loose.Insert(0, ("Offcuts", Made.From(scraps), Place.Drawer, 0));
            return loose;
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

        /// <summary>Puts food in the kitchen. If there is no room for it there, it goes into the drawer.</summary>
        /// <param name="ownName">The name is already its own, as in a saved kitchen.</param>
        Batch Add(string name, Made[] made, Place place, Change change, int quarters = 0, bool ownName = false)
        {
            var batch = new Batch(nextBatch++, ownName ? name : NameFor(name), made.Select(m => new KitchenPiece(new PieceModel(m.Geometry), m.Count)), place, quarters);
            for (int i = 0; i < made.Length; i++)
                if (made[i].Cooking != null) batch.Pieces[i].Take(made[i].Cooking);
            change?.After.Add(batch);
            Return(batch, place);
            return batch;
        }

        /// <summary>The second lot of small dice is called small dice 2, and so on.</summary>
        string NameFor(string name)
        {
            int last = name.LastIndexOf(' ');
            if (last > 0 && int.TryParse(name.Substring(last + 1), out _)) name = name.Substring(0, last);
            string free = name;
            for (int i = 2; batches.Any(batch => batch.Name == free); i++) free = $"{name} {i}";
            return free;
        }

        void Return(Batch batch, Place place)
        {
            batches.Add(batch);
            pieces.AddRange(batch.Pieces);
            foreach (KitchenPiece piece in batch.Pieces) piece.Gone = false;
            if (!Lay(batch, place)) Lay(batch, Place.Drawer);
        }

        void Remove(Batch batch, Change change)
        {
            TakeOut(batch);
            foreach (KitchenPiece piece in batch.Pieces) piece.Rest();
            change.Before.Add(batch);
        }

        void TakeOut(Batch batch)
        {
            foreach (KitchenPiece piece in batch.Pieces)
            {
                Left?.Invoke(piece);
                cookery.Leave(piece);
                piece.Gone = true;
                pieces.Remove(piece);
            }
            batches.Remove(batch);
        }

        void RemoveAll(Change change)
        {
            foreach (Batch batch in batches.ToArray()) Remove(batch, change);
        }

        void Record(Change change)
        {
            changes.Add(change);
            if (changes.Count <= UndoLimit) return;
            Forget(changes[0]);
            changes.RemoveAt(0);
        }

        static void Forget(Change change)
        {
            foreach (Batch batch in change.Before)
                foreach (KitchenPiece piece in batch.Pieces) piece.Destroy();
        }

        /// <summary>Lays food out in rows and layers. False when there is no room, and then nothing has moved.</summary>
        bool Lay(Batch batch, Place place)
        {
            if (place == Place.Drawer)
            {
                foreach (KitchenPiece piece in batch.Pieces) piece.Lay(null, 0.0);
                batch.Place = place;
                return true;
            }
            Room room = RoomAt(place);
            Lying[][] others = batches.Where(other => other != batch && other.Place == place).Select(other => other.Pieces.SelectMany(piece => piece.Taken()).ToArray()).Where(lying => lying.Length > 0).ToArray();
            var heights = new List<double>();
            foreach (KitchenPiece piece in batch.Pieces) heights.AddRange(Enumerable.Repeat(piece.Height, piece.Count));
            Double3[] spots = Arrangement.LayApart(room, others.Select(Arrangement.Around).ToList(), others.SelectMany(lying => lying).ToList(), batch.Pieces.Max(piece => piece.Length), batch.Pieces.Max(piece => piece.Width), heights);
            if (spots == null) return false;
            batch.Place = place;
            int next = 0;
            foreach (KitchenPiece piece in batch.Pieces)
            {
                piece.Lay(spots.AsSpan(next, piece.Count).ToArray(), room.Centre.Y);
                next += piece.Count;
            }
            return true;
        }

        /// <summary>Puts food somewhere else.</summary>
        /// <returns>True when all of it went there.</returns>
        public bool Send(IReadOnlyList<Batch> which, Place to)
        {
            string refusal = null;
            double moved = 0.0;
            foreach (Batch batch in which)
            {
                string why = WhyNotMove(batch, to);
                if (why == null && !Lay(batch, to)) why = Rules.NoRoom(to);
                if (why == null) moved += batch.Reading.Mass;
                else refusal = why;
            }
            if (refusal != null) Said?.Invoke(refusal);
            if (moved > 0.0 && to != Place.Drawer) PutDown?.Invoke(moved);
            return refusal == null;
        }

        /// <summary>Turns every piece over where it lies. In a heap, what was at the bottom comes to the top.</summary>
        public void Turn(Batch batch, bool quarter)
        {
            string why = WhyNotTurn(batch, quarter);
            if (why != null)
            {
                Said?.Invoke(why);
                return;
            }
            int before = batch.Quarters;
            batch.Quarters = (before + (quarter ? 1 : 2)) % 4;
            bool heap = batch.Pieces.SelectMany(piece => piece.Spots).Select(spot => spot.Y).Distinct().Count() > 1;
            if (heap) batch.Pieces.Reverse();
            if (Lay(batch, batch.Place)) return;
            batch.Quarters = before;
            if (heap) batch.Pieces.Reverse();
            Lay(batch, batch.Place);
            Said?.Invoke(Rules.NoRoom(batch.Place));
        }

        Room RoomAt(Place place)
        {
            if (place == Place.Board) return new Room(SceneScale.ToFood(boardCentre), boardReach.x / SceneScale.UnitsPerMetre, boardReach.y / SceneScale.UnitsPerMetre, HeapOnBoard, false);
            if (place == Place.Scale) return new Room(SceneScale.ToFood(scaleCentre), scaleReach.x / SceneScale.UnitsPerMetre, scaleReach.y / SceneScale.UnitsPerMetre, HeapOnBoard, false);
            return cookery.Kitchen.RoomAt(SpotFor(place));
        }

        static readonly Dictionary<Place, Spot> Heating = new Dictionary<Place, Spot>
        {
            [Place.Pot] = Spot.Pot, [Place.Pan] = Spot.Pan, [Place.Oven] = Spot.Oven, [Place.AirFryer] = Spot.AirFryer,
            [Place.Steamer] = Spot.Steamer, [Place.Microwave] = Spot.Microwave, [Place.Bath] = Spot.Bath
        };

        /// <summary>What heats food at this place, or Air where nothing does.</summary>
        public static Spot SpotFor(Place place) => Heating.TryGetValue(place, out Spot spot) ? spot : Spot.Air;
        static Place PlaceFor(Spot spot) => Heating.FirstOrDefault(pair => pair.Value == spot).Key;

        public static PieceNote Note(KitchenPiece piece)
        {
            PieceModel model = piece.Model;
            return new PieceNote { Id = piece.Food.Id, Mass = piece.Reading.Mass, Length = model.Length, Width = model.Width, Thickness = model.Thickness, Oil = piece.Reading.Oil, Count = piece.Count };
        }

        public static string Grams(double kilograms) => $"{kilograms * 1000.0:F2} g";
    }
}
