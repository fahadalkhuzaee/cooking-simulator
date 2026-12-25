using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Cookin.Rendering;
using Cookin.Simulation;
using UnityEngine;

namespace Cookin.Interaction
{
    /// <summary>Something that can be drawn against time.</summary>
    public enum Quantity
    {
        Coldest,
        Mean,
        Weight,
        WaterLost,
        Softness,
        Browning,
        Oil,
        Volume
    }

    /// <summary>A thermometer pushed into the food. It stays at its spot until the food is cut.</summary>
    public sealed class Probe
    {
        public string Name;
        public int Slot;
        public KitchenPiece Piece;
        /// <summary>Which of the equal pieces.</summary>
        public int Copy;
        public Double3 Point;
        /// <summary>The piece it was in, to find it again after a change.</summary>
        public int PieceId;
        /// <summary>Every piece it has been in, to find it again after an undo.</summary>
        public readonly HashSet<int> Homes = new HashSet<int>();
        public Transform Marker;
        public double Temperature;
        public readonly Track Track = new Track(1);
    }

    /// <summary>One portion's story in numbers, recorded while it cooks.</summary>
    public sealed class BatchTrack
    {
        public int Number;
        public string Name;
        /// <summary>Its colour on the graph, or -1 while it has none.</summary>
        public int Slot = -1;
        public readonly Track Track = new Track(Enum.GetValues(typeof(Quantity)).Length);
    }

    /// <summary>Numbers against time. When it gets long, every second one is dropped, so it never grows without limit.</summary>
    public sealed class Track
    {
        const int Limit = 1200;
        public readonly List<float> Seconds = new List<float>();
        public readonly List<float>[] Values;
        double interval = 1.0;

        public Track(int channels)
        {
            Values = new List<float>[channels];
            for (int i = 0; i < channels; i++) Values[i] = new List<float>();
        }

        /// <summary>True when the last note is old enough for a new one.</summary>
        public bool Wants(double clock) => Seconds.Count == 0 || clock - Seconds[Seconds.Count - 1] >= interval;

        public void Add(double clock, params double[] values)
        {
            Seconds.Add((float)clock);
            for (int i = 0; i < Values.Length; i++) Values[i].Add((float)values[i]);
            if (Seconds.Count < Limit) return;
            interval *= 2.0;
            Thin(Seconds);
            foreach (List<float> list in Values) Thin(list);
        }

        static void Thin(List<float> list)
        {
            for (int i = 0; 2 * i < list.Count; i++) list[i] = list[2 * i];
            list.RemoveRange((list.Count + 1) / 2, list.Count / 2);
        }
    }

    /// <summary>Holds the thermometers and writes down how all food changes while it cooks.</summary>
    public sealed class Notebook : MonoBehaviour
    {
        public const int MostProbes = 4;

        [SerializeField] Worktop worktop;
        [SerializeField] Cookery cookery;
        [SerializeField] GameObject markerModel;
        [SerializeField] Color[] slotColours;

        readonly List<Probe> probes = new List<Probe>();
        readonly List<BatchTrack> batches = new List<BatchTrack>();
        readonly List<Probe> loose = new List<Probe>();
        double lastClock;

        public IReadOnlyList<Probe> Probes => probes;
        public IReadOnlyList<BatchTrack> Batches => batches;
        /// <summary>Pause and ring once a thermometer passes this temperature, in C. Null for never.</summary>
        public double? RingAt { get; set; }
        public Color ColourOf(int slot) => slotColours[slot % slotColours.Length];
        public int Colours => slotColours.Length;

        /// <summary>Gives each of these its own colour. A portion keeps its colour for as long as it stays on the graph.</summary>
        public void GiveColours(IReadOnlyList<BatchTrack> shown)
        {
            var taken = new HashSet<int>();
            foreach (BatchTrack track in shown)
                if (track.Slot >= 0 && !taken.Add(track.Slot)) track.Slot = -1;
            foreach (BatchTrack track in shown.Where(t => t.Slot < 0))
                track.Slot = Enumerable.Range(0, slotColours.Length).First(taken.Add);
        }

        void OnEnable()
        {
            cookery.Cooked += Write;
            cookery.Recalled += Read;
            worktop.Left += Loosen;
            worktop.Changed += FindAgain;
        }

        void OnDisable()
        {
            cookery.Cooked -= Write;
            cookery.Recalled -= Read;
            worktop.Left -= Loosen;
            worktop.Changed -= FindAgain;
        }

        /// <summary>Pushes a thermometer in, or moves the oldest one when all are in use.</summary>
        public Probe PushIn(KitchenPiece piece, int copy, Double3 point)
        {
            Probe probe;
            if (probes.Count < MostProbes)
            {
                int slot = Enumerable.Range(0, MostProbes).First(i => probes.All(p => p.Slot != i));
                probe = new Probe { Slot = slot, Name = ((char)('A' + slot)).ToString() };
            }
            else
            {
                probe = new Probe { Slot = probes[0].Slot, Name = probes[0].Name };
                Remove(probes[0]);
            }
            probe.Marker = Instantiate(markerModel).transform;
            probe.Marker.gameObject.SetActive(true);
            var look = new MaterialPropertyBlock();
            look.SetColor("_BaseColor", ColourOf(probe.Slot));
            foreach (Renderer part in probe.Marker.GetComponentsInChildren<Renderer>()) part.SetPropertyBlock(look);
            probes.Add(probe);
            Put(probe, piece, copy, point);
            return probe;
        }

        public void Remove(Probe probe)
        {
            probes.Remove(probe);
            if (probe.Marker) Destroy(probe.Marker.gameObject);
        }

        public void RemoveAllProbes()
        {
            foreach (Probe probe in probes.ToArray()) Remove(probe);
        }

        void Put(Probe probe, KitchenPiece piece, int copy, Double3 point)
        {
            probe.Piece = piece;
            probe.Copy = Mathf.Min(copy, piece.Count - 1);
            probe.PieceId = piece.Food.Id;
            probe.Homes.Add(piece.Food.Id);
            probe.Point = point;
            probe.Temperature = Measure(probe);
        }

        static double Measure(Probe probe) => probe.Piece.Cooking?.Grid.ReadingAt(probe.Point).Temperature ?? probe.Piece.Reading.Mean;

        void Loosen(KitchenPiece piece)
        {
            foreach (Probe probe in probes)
                if (probe.Piece == piece && !loose.Contains(probe)) loose.Add(probe);
        }

        /// <summary>After an undo or when a portion was divided, the thermometer is still at the same spot of the same food.</summary>
        void FindAgain(Batch _)
        {
            foreach (Probe probe in loose)
            {
                KitchenPiece home = worktop.Pieces.Where(p => p.Food.Contains(probe.Point) && (p.Food.ParentId == probe.PieceId || probe.Homes.Contains(p.Food.Id)))
                    .OrderBy(p => p.Food.Id == probe.PieceId ? 0 : 1).FirstOrDefault();
                if (home != null) Put(probe, home, probe.Copy, probe.Point);
                else Remove(probe);
            }
            loose.Clear();
        }

        void LateUpdate()
        {
            if (cookery.Clock < lastClock) StartOver();
            lastClock = cookery.Clock;
            foreach (Probe probe in probes)
            {
                if (probe.Piece.Gone) continue;
                probe.Marker.gameObject.SetActive(probe.Piece.IsShown);
                if (probe.Piece.IsShown) probe.Marker.position = probe.Piece.ToWorld(probe.Point, probe.Copy);
            }
        }

        void StartOver()
        {
            batches.Clear();
            foreach (Probe probe in probes)
                foreach (List<float> list in probe.Track.Values.Append(probe.Track.Seconds)) list.Clear();
        }

        void Read()
        {
            foreach (Probe probe in probes)
                if (!probe.Piece.Gone) probe.Temperature = Measure(probe);
        }

        void Write()
        {
            double clock = cookery.Clock;
            foreach (Batch batch in worktop.Batches)
            {
                if (batch.Place == Place.Drawer || batch.Pieces.All(piece => piece.Cooking == null)) continue;
                BatchTrack track = batches.Find(b => b.Number == batch.Number);
                if (track == null) batches.Add(track = new BatchTrack { Number = batch.Number, Name = batch.Name });
                if (!track.Track.Wants(clock)) continue;
                PieceReading now = batch.Reading;
                track.Track.Add(clock, now.Coldest, now.Mean, now.Mass * 1000.0, now.SteamLost / now.RawMass * 100.0, now.Firmness * 100.0, 100.0 * Doneness.Darkness(now.Browning),
                    100.0 * now.Oil / now.Mass, 100.0 * now.Volume / batch.Pieces.Sum(piece => piece.Count * piece.Food.Volume));
            }
            foreach (Probe probe in probes)
            {
                if (probe.Piece.Gone) continue;
                double before = probe.Temperature;
                probe.Temperature = Measure(probe);
                if (probe.Track.Wants(clock)) probe.Track.Add(clock, probe.Temperature);
                if (RingAt is double limit && before < limit && probe.Temperature >= limit)
                    cookery.Ring($"Thermometer {probe.Name} has reached {limit:F0} °C.");
            }
        }

        /// <summary>Everything recorded, as a table for a spreadsheet.</summary>
        public void WriteTable(string path)
        {
            var text = new StringBuilder();
            text.AppendLine("source,seconds,temperature_C,coldest_C,mean_C,mass_g,water_lost_percent_of_raw_mass,firmness_percent_of_raw,lightness_lost_percent,oil_percent_of_mass,volume_percent_of_raw");
            foreach (Probe probe in probes)
                for (int i = 0; i < probe.Track.Seconds.Count; i++)
                    text.AppendLine($"thermometer {probe.Name} in {probe.Piece.Batch.Name},{Number(probe.Track.Seconds[i])},{Number(probe.Track.Values[0][i])},,,,,,,,");
            foreach (BatchTrack batch in batches)
                for (int i = 0; i < batch.Track.Seconds.Count; i++)
                    text.AppendLine($"{batch.Name},{Number(batch.Track.Seconds[i])},,{string.Join(",", batch.Track.Values.Select(v => Number(v[i])))}");
            File.WriteAllText(path, text.ToString());
        }

        static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
