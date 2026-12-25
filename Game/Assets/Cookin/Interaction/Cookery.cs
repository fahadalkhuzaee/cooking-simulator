using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Cookin.Rendering;
using Cookin.Simulation;
using UnityEngine;

namespace Cookin.Interaction
{
    /// <summary>
    /// The stove, the clock and the cooking itself. Time passes in short stretches worked out on background threads, so
    /// the picture never waits. If the computer cannot keep up, the clock runs slower instead of the physics getting worse.
    /// </summary>
    public sealed class Cookery : MonoBehaviour
    {
        /// <summary>Surroundings are brought up to date this often, in cooking seconds.</summary>
        const double Stretch = 1.0;
        /// <summary>With one thread, cooking and drawing share each frame, so cooking comes in small bites.</summary>
        static double ShortestWait => Workers.Alone ? 0.05 : 0.08;
        static double GoodDuration => Workers.Alone ? 0.02 : 0.05;
        const float CoolEnough = 21.5f;
        /// <summary>Shorter visits to the heat are left out of the recipe.</summary>
        const double ShortestVisit = 5.0;

        [SerializeField] Worktop worktop;
        [SerializeField] Vector3 potFloor, panFloor, ovenShelf, fryerShelf, steamerFloor, microwaveShelf, bathFloor;
        [SerializeField] float potRadius, potDepth, potFilling, panRadius, panDepth, panFilling;

        sealed class Job
        {
            public KitchenPiece Piece;
            public PieceModel Model;
            public PieceCooking Cooking;
            public Placement Place;
            /// <summary>Height of its middle, in metres.</summary>
            public double Height;
            public Spot Spot;
            public double Heat;
            /// <summary>Share of the heat in an oven or air fryer that goes to food above this piece.</summary>
            public double Above;
        }

        /// <summary>One piece's time in a pot or pan, for the recipe.</summary>
        sealed class Visit
        {
            public Step Step;
            public double MediumTimesSeconds;
        }

        readonly Dictionary<KitchenPiece, Visit> visits = new Dictionary<KitchenPiece, Visit>();
        readonly Queue<Action> orders = new Queue<Action>();
        List<Job> jobs = new List<Job>();
        Microwave.Item[] microwaved = Array.Empty<Microwave.Item>();
        Task batch;
        double batchSeconds, lastBatch, pending, longestBatch = 2.0, batchDuration;
        double measuredFrom, measuredClock;

        public Kitchen Kitchen { get; private set; }
        /// <summary>Cooking time since the start, in seconds.</summary>
        public double Clock { get; private set; }
        /// <summary>How much faster than real time cooking runs. 0 is paused.</summary>
        public int Speed { get; private set; } = 1;
        /// <summary>The speed really reached, which is lower when there is too much food to work out.</summary>
        public float ReachedSpeed { get; private set; }
        /// <summary>The clock time at which to stop and ring, or null.</summary>
        public double? Alarm { get; private set; }
        /// <summary>Raised after each stretch of cooking.</summary>
        public event Action Cooked;
        /// <summary>The state of food was worked out again without time passing, for example after an undo while paused.</summary>
        public event Action Recalled;
        /// <summary>Raised whenever nothing is being worked out, so the inside of the food can be looked at.</summary>
        public event Action Quiet;
        public event Action<string> Rang;

        /// <summary>The cooking being worked out right now, which must finish before the food can be changed.</summary>
        public Task Running => batch;

        void Awake() => Kitchen = new Kitchen(SceneScale.ToFood(potFloor), potRadius, potDepth, potFilling, SceneScale.ToFood(panFloor), panRadius, panDepth, panFilling,
            SceneScale.ToFood(ovenShelf), SceneScale.ToFood(fryerShelf), SceneScale.ToFood(steamerFloor),
            SceneScale.ToFood(microwaveShelf), SceneScale.ToFood(bathFloor));

        void OnDestroy() => batch?.Wait();

        public void SetSpeed(int speed)
        {
            Speed = speed;
            pending = 0.0;
            measuredFrom = Time.unscaledTimeAsDouble;
            measuredClock = Clock;
            ReachedSpeed = speed;
        }

        /// <param name="seconds">Cooking time from now, or null to cancel.</param>
        public void SetAlarm(double? seconds) => Alarm = Clock + seconds;

        public void Ring(string why)
        {
            SetSpeed(0);
            Alarm = null;
            Rang?.Invoke(why);
        }

        /// <summary>Changes the stove as soon as the cooking being worked out is done, so both never touch it at once.</summary>
        public void Order(Action change) => orders.Enqueue(change);

        /// <summary>Puts back a saved clock.</summary>
        public void SetClock(double seconds)
        {
            batch?.Wait();
            batch = null;
            Clock = seconds;
            Alarm = null;
            visits.Clear();
            SetSpeed(Speed);
        }

        void Update()
        {
            double now = Time.unscaledTimeAsDouble;
            // Real time beyond a quarter of a second is let go, so a pause in the program does not cause a burst of cooking.
            pending = Math.Min(pending + Math.Min(Time.unscaledDeltaTime, 0.1) * Speed, Math.Max(0.3 * Speed, longestBatch));
            if (batch != null)
            {
                if (!batch.IsCompleted) return;
                Finish();
            }
            if (now - measuredFrom > 1.0)
            {
                ReachedSpeed = (float)((Clock - measuredClock) / (now - measuredFrom));
                measuredFrom = now;
                measuredClock = Clock;
            }
            if (worktop.Busy) return;
            while (orders.Count > 0) orders.Dequeue()();
            Quiet?.Invoke();
            if (now - lastBatch >= ShortestWait) Begin(now);
        }

        void Begin(double now)
        {
            batchSeconds = Math.Min(pending, longestBatch);
            if (Alarm.HasValue) batchSeconds = Math.Max(0.0, Math.Min(batchSeconds, Alarm.Value - Clock));
            pending -= batchSeconds;
            lastBatch = now;

            jobs = new List<Job>();
            double sunk = 0.0;
            foreach (KitchenPiece piece in worktop.Pieces)
            {
                Placement place = piece.Placement;
                Spot spot = SpotOf(piece);
                Track(piece, spot);
                if (spot == Spot.Pot) sunk += piece.Reading.Volume * piece.Sunk;
                bool heating = spot != Spot.Air && (Kitchen.HeaterAt(spot).Temperature > CoolEnough || spot == Spot.Microwave && Kitchen.Microwave.IsOn);
                bool cooling = piece.Cooking != null && piece.Reading.Hottest > CoolEnough;
                bool unknown = piece.Cooking == null && !piece.Food.IsRaw;
                if (batchSeconds > 0.0 ? heating || cooling || unknown : unknown) jobs.Add(new Job { Piece = piece, Model = piece.Model, Cooking = piece.Cooking, Place = place, Height = place.ToKitchen(piece.Food.CentreOfMass).Y, Spot = spot });
            }

            if (batchSeconds == 0.0 && jobs.Count == 0) return;
            double seconds = batchSeconds, level = Kitchen.Pot.Level(sunk);
            List<Job> work = jobs;
            batch = Workers.Run(() =>
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                Work(work, seconds, level);
                batchDuration = timer.Elapsed.TotalSeconds;
            });
        }

        /// <summary>Runs on a background thread.</summary>
        void Work(List<Job> work, double seconds, double potLevel)
        {
            Workers.ForEach(work, job => job.Cooking ??= new PieceCooking(job.Model.Food, job.Model.Surface, job.Model.Hull));
            bool moved = FillMicrowave(work);
            int stretches = (int)Math.Ceiling(seconds / Stretch);
            for (int i = 0; i < stretches; i++)
            {
                double step = seconds / stretches;
                StackUp(work, Spot.Oven);
                StackUp(work, Spot.AirFryer);
                Kitchen.Microwave.Heat(microwaved, step, moved && i == 0);
                Workers.ForEach(work, job => job.Heat = job.Cooking.Advance(Kitchen, job.Place, step, potLevel, job.Above));
                double potHeat = 0.0, panHeat = 0.0, ovenHeat = 0.0, ovenSteam = 0.0, fryerHeat = 0.0, fryerSteam = 0.0, steamTaken = 0.0, bathHeat = 0.0, waveHeat = 0.0, waveSteam = 0.0;
                foreach (Job job in work)
                {
                    if (job.Spot == Spot.Pot) potHeat += job.Heat;
                    if (job.Spot == Spot.Pan) panHeat += job.Heat;
                    if (job.Spot == Spot.Oven) (ovenHeat, ovenSteam) = (ovenHeat + job.Heat, ovenSteam + job.Cooking.SteamGiven);
                    if (job.Spot == Spot.AirFryer) (fryerHeat, fryerSteam) = (fryerHeat + job.Heat, fryerSteam + job.Cooking.SteamGiven);
                    if (job.Spot == Spot.Bath) bathHeat += job.Heat;
                    // Only the heat that food swaps with the air counts here, not what the waves make inside it.
                    if (job.Spot == Spot.Microwave) (waveHeat, waveSteam) = (waveHeat + job.Heat - job.Cooking.Grid.MicrowavePower * step, waveSteam + job.Cooking.SteamGiven);
                    if (job.Spot == Spot.Steamer) steamTaken -= job.Cooking.SteamGiven;
                    if (job.Cooking.OilTaken != 0.0) job.Cooking.Fryer?.GiveOil(job.Cooking.OilTaken);
                }
                Kitchen.Pot.Advance(step, potHeat);
                Kitchen.Pan.Advance(step, panHeat);
                Kitchen.Oven.Advance(step, ovenHeat, ovenSteam);
                Kitchen.AirFryer.Advance(step, fryerHeat, fryerSteam);
                Kitchen.Steamer.Advance(step, steamTaken);
                Kitchen.Bath.Advance(step, bathHeat);
                Kitchen.Microwave.Advance(step, waveHeat, waveSteam);
            }
            Workers.ForEach(work, job => job.Cooking.Describe());
        }

        /// <summary>Notes which pieces are in the microwave oven. True when that has changed or something moved.</summary>
        bool FillMicrowave(List<Job> work)
        {
            Job[] inside = work.Where(job => job.Spot == Spot.Microwave).ToArray();
            foreach (Job job in work)
                if (job.Spot != Spot.Microwave) job.Cooking.Grid.StopMicrowaves();
            bool same = inside.Length == microwaved.Length;
            for (int i = 0; i < inside.Length && same; i++) same = inside[i].Cooking.Grid == microwaved[i].Grid && Near(inside[i].Place, microwaved[i].Place);
            if (!same) microwaved = inside.Select(job => new Microwave.Item(job.Cooking.Grid, job.Place)).ToArray();
            return !same;

            bool Near(Placement a, Placement b)
            {
                var corner = new Double3(0.03, 0.02, 0.01);
                return (a.Position - b.Position).Length + (a.ToKitchen(corner) - b.ToKitchen(corner)).Length < 0.001;
            }
        }

        /// <summary>Works out how much of the heat in an oven or air fryer is gone before its air gets to each piece.</summary>
        static void StackUp(List<Job> work, Spot spot)
        {
            Job[] inside = work.Where(job => job.Spot == spot).ToArray();
            double[] above = HotBox.HeatAbove(inside.Select(job => job.Height).ToArray(), inside.Select(job => job.Cooking.HeatRate).ToArray());
            for (int i = 0; i < inside.Length; i++) inside[i].Above = above[i];
        }

        void Finish()
        {
            Task done = batch;
            batch = null;
            done.GetAwaiter().GetResult();
            Clock += batchSeconds;
            // Keep each stretch short enough that a cut never has to wait long for it.
            if (batchSeconds > 0.0)
                longestBatch = Math.Clamp(longestBatch * Math.Clamp(GoodDuration / Math.Max(batchDuration, 0.001), 0.5, 1.5), 0.2, 20.0);

            foreach (Job job in jobs)
                if (job.Piece && job.Piece.Model == job.Model) job.Piece.Take(job.Cooking);
            foreach (KeyValuePair<KitchenPiece, Visit> visit in visits)
            {
                Step step = visit.Value.Step;
                visit.Value.MediumTimesSeconds += Strength(step.Spot) * batchSeconds;
                step.Special |= step.Spot == Spot.Oven && Kitchen.Oven.GrillOn && Kitchen.Oven.IsOn || step.Spot == Spot.Steamer && !Kitchen.Steamer.CanOpen;
            }
            if (batchSeconds > 0.0) Cooked?.Invoke();
            else Recalled?.Invoke();
            if (Alarm.HasValue && Clock >= Alarm.Value - 1e-6) Ring("Time is up.");
        }

        /// <summary>How hot it is at this spot, in C, or the power of the microwave oven, in W.</summary>
        double Strength(Spot spot) => spot != Spot.Microwave ? Kitchen.HeaterAt(spot).Temperature : Kitchen.Microwave.IsOn ? Kitchen.Microwave.Target : 0.0;

        public Vessel VesselAt(Spot spot) => spot == Spot.Pan ? Kitchen.Pan : Kitchen.Pot;

        public Spot SpotOf(KitchenPiece piece) => Kitchen.SpotOf(piece.Placement.ToKitchen(piece.Food.CentreOfMass));

        /// <summary>Notes when a piece goes into the heat and when it comes out.</summary>
        void Track(KitchenPiece piece, Spot spot)
        {
            if (visits.TryGetValue(piece, out Visit visit))
            {
                if (visit.Step.Spot == spot) return;
                Leave(piece);
            }
            if (spot == Spot.Air) return;
            IHeater heater = Kitchen.HeaterAt(spot);
            visits[piece] = new Visit
            {
                Step = new Step
                {
                    Kind = StepKind.Heat, Start = Clock, Spot = spot, Contents = heater is Vessel vessel ? vessel.Contents : Contents.Nothing, MediumAtStart = Strength(spot),
                    Pieces = new[] { Worktop.Note(piece) }
                }
            };
        }

        /// <summary>Closes a piece's time in the heat, because it was taken out, cut or cleared away.</summary>
        public void Leave(KitchenPiece piece)
        {
            if (!visits.TryGetValue(piece, out Visit visit)) return;
            visits.Remove(piece);
            Step step = Close(piece, visit);
            if (step != null) worktop.Story.Add(step);
        }

        Step Close(KitchenPiece piece, Visit visit)
        {
            double seconds = Clock - visit.Step.Start;
            if (seconds < ShortestVisit) return null;
            Step step = visit.Step;
            step.End = Clock;
            step.Medium = visit.MediumTimesSeconds / seconds;
            step.After = piece.Cooking?.LiftedOut ?? piece.Reading;
            return step.Medium < 45.0 ? null : step;
        }

        /// <summary>Whether a piece, as it is now, has been at this spot in the heat long enough to count.</summary>
        public bool HasBeenIn(KitchenPiece piece, Spot spot) =>
            visits.TryGetValue(piece, out Visit visit) && visit.Step.Spot == spot
            || worktop.Story.Steps.Any(step => step.Kind == StepKind.Heat && step.Spot == spot && step.Pieces[0].Id == piece.Food.Id);

        /// <summary>Everything done so far, counting food that is still in the heat as if it came out now.</summary>
        public Story StorySoFar()
        {
            Story story = worktop.Story.Copy();
            foreach (KeyValuePair<KitchenPiece, Visit> visit in visits)
            {
                if (!visit.Key) continue;
                Step step = Close(visit.Key, new Visit { Step = visit.Value.Step.Copy(), MediumTimesSeconds = visit.Value.MediumTimesSeconds });
                if (step != null) story.Add(step);
            }
            return story;
        }

        void FixedUpdate()
        {
            Vessel pot = Kitchen.Pot;
            bool liquid = pot.Contents != Contents.Nothing && pot.LiquidMass > 0.0;
            double sunk = 0.0;
            foreach (KitchenPiece piece in worktop.Pieces) sunk += piece.Reading.Volume * piece.Sunk;
            float surface = potFloor.y + (float)pot.Level(sunk) * SceneScale.UnitsPerMetre, churn = Churn;
            foreach (KitchenPiece piece in worktop.Pieces)
            {
                if (liquid && IsOverPot(piece)) piece.Float(surface, (float)pot.LiquidDensity, churn);
                else piece.LeaveLiquid();
            }
        }

        /// <summary>Middle of the floor or shelf that food lies on, in the scene.</summary>
        public Vector3 FloorOf(Spot spot)
        {
            switch (spot)
            {
                case Spot.Pan: return panFloor;
                case Spot.Oven: return ovenShelf;
                case Spot.AirFryer: return fryerShelf;
                case Spot.Microwave: return microwaveShelf;
                case Spot.Bath: return bathFloor;
                case Spot.Steamer: return steamerFloor + Vector3.up * ((float)Steamer.ShelfHeight * SceneScale.UnitsPerMetre);
                default: return potFloor;
            }
        }

        /// <summary>From that middle to the sides, in the scene. A round place has its radius twice.</summary>
        public Vector2 ReachOf(Spot spot)
        {
            HotBox box = Kitchen.BoxAt(spot);
            if (box != null) return new Vector2((float)box.HalfWidth, (float)box.HalfDepth) * SceneScale.UnitsPerMetre;
            if (spot == Spot.Microwave) return Vector2.one * ((float)Kitchen.MicrowaveHalfWidth * SceneScale.UnitsPerMetre);
            return Vector2.one * ((spot == Spot.Pan ? panRadius : spot == Spot.Bath ? (float)Kitchen.BathRadius : spot == Spot.Steamer ? (float)Kitchen.SteamerRadius : potRadius) * SceneScale.UnitsPerMetre);
        }

        bool IsOverPot(KitchenPiece piece)
        {
            Vector3 from = piece.CentreOfMass - potFloor;
            return new Vector2(from.x, from.z).magnitude < potRadius * SceneScale.UnitsPerMetre && from.y > -0.1f && from.y < potDepth * SceneScale.UnitsPerMetre;
        }

        /// <summary>How strongly the pot is stirring itself, 0 to 1.</summary>
        public float Churn => ChurnOf(Kitchen.Pot);
        public static float ChurnOf(Vessel vessel) => vessel.IsBoiling ? Mathf.Clamp01((float)(vessel.SteamRate * Water.LatentHeat.Value / KitchenData.BoilingPower.Value)) : 0f;
    }
}
