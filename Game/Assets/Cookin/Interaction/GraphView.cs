using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Cookin.Interaction
{
    /// <summary>Lines against time, with a cross-hair that names every value under the mouse.</summary>
    public sealed class GraphView
    {
        public sealed class Line
        {
            public string Name;
            public Color Colour;
            public List<float> Seconds, Values;
        }

        const float Left = 68f, Right = 86f, Top = 12f, Bottom = 30f;
        static readonly Color Grid = new Color(0.15f, 0.13f, 0.12f, 0.12f), Cross = new Color(0.15f, 0.13f, 0.12f, 0.55f);
        static readonly float[] NiceSteps = { 1f, 2f, 5f, 10f };

        readonly VisualElement area;
        readonly Label note;
        readonly List<Label> labels = new List<Label>();
        readonly List<Line> lines = new List<Line>();
        string unit = "";
        float low, high = 100f, end = 60f, stepY = 20f, stepX = 10f;
        float? mouse;
        int used;

        public GraphView(VisualElement area, Label note)
        {
            this.area = area;
            this.note = note;
            area.generateVisualContent += Draw;
            area.RegisterCallback<PointerMoveEvent>(move => mouse = move.localPosition.x);
            area.RegisterCallback<PointerLeaveEvent>(_ => mouse = null);
        }

        float Width => area.contentRect.width - Left - Right;
        float Height => area.contentRect.height - Top - Bottom;
        float X(float seconds) => Left + Width * seconds / end;
        float Y(float value) => Top + Height * (1f - (value - low) / (high - low));

        public void Show(IEnumerable<Line> what, string unitOfValues, float smallest, float largest)
        {
            lines.Clear();
            unit = unitOfValues;
            end = 60f;
            low = smallest;
            high = largest;
            foreach (Line line in what)
            {
                if (line.Seconds.Count == 0) continue;
                lines.Add(line);
                end = Mathf.Max(end, line.Seconds[line.Seconds.Count - 1]);
                foreach (float value in line.Values)
                {
                    low = Mathf.Min(low, value);
                    high = Mathf.Max(high, value);
                }
            }
            stepY = Step(high - low, 5);
            low = Mathf.Floor(low / stepY) * stepY;
            high = Mathf.Ceil(high / stepY - 1e-4f) * stepY;
            stepX = end <= 120f ? 30f : end <= 600f ? 60f * Mathf.Ceil(end / 360f) : 60f * Step(end / 60f, 5);
            Write();
            area.MarkDirtyRepaint();
        }

        static float Step(float range, int parts)
        {
            float rough = Mathf.Max(range, 1e-3f) / parts, size = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(rough)));
            foreach (float nice in NiceSteps)
                if (nice * size >= rough) return nice * size;
            return 10f * size;
        }

        void Write()
        {
            used = 0;
            if (Width <= 0f) return;
            for (float y = low; y <= high + 0.01f * stepY; y += stepY)
                Put($"{y.ToString(stepY < 1f ? "F1" : "F0")}{(y + 0.99f * stepY > high ? " " + unit : "")}", 0f, Y(y) - 11f, Left - 8f, TextAnchor.MiddleRight);
            for (float x = 0f; x <= end; x += stepX)
                Put(Clock(x), X(x) - 35f, area.contentRect.height - 26f, 70f, TextAnchor.MiddleCenter);
            WriteNames();
            for (int i = used; i < labels.Count; i++) labels[i].style.display = DisplayStyle.None;
        }

        /// <summary>Names stand at the ends of their lines, pushed apart where they would overlap.</summary>
        void WriteNames()
        {
            var ends = new List<(float y, Line line)>();
            foreach (Line line in lines) ends.Add((Y(line.Values[line.Values.Count - 1]), line));
            ends.Sort((a, b) => a.y.CompareTo(b.y));
            float last = -100f;
            for (int i = 0; i < ends.Count; i++)
            {
                float y = Mathf.Max(ends[i].y, last + 21f);
                last = y;
                Put(ends[i].line.Name, X(End(ends[i].line)) + 8f, y - 11f, Right + 10f, TextAnchor.MiddleLeft);
            }
        }

        static float End(Line line) => line.Seconds[line.Seconds.Count - 1];

        void Put(string text, float x, float y, float width, TextAnchor side)
        {
            if (used == labels.Count)
            {
                var made = new Label { pickingMode = PickingMode.Ignore };
                made.AddToClassList("tick");
                area.Add(made);
                labels.Add(made);
            }
            Label label = labels[used++];
            label.style.display = DisplayStyle.Flex;
            label.text = text;
            label.style.left = x;
            label.style.top = y;
            label.style.width = width;
            label.style.unityTextAlign = side;
        }

        public static string Clock(double seconds)
        {
            int whole = (int)seconds;
            return whole >= 3600 ? $"{whole / 3600}:{whole / 60 % 60:00}:{whole % 60:00}" : $"{whole / 60}:{whole % 60:00}";
        }

        void Draw(MeshGenerationContext context)
        {
            if (Width <= 0f) return;
            Painter2D pen = context.painter2D;
            pen.lineWidth = 1f;
            pen.strokeColor = Grid;
            for (float y = low; y <= high + 0.01f * stepY; y += stepY) Stroke(pen, new Vector2(Left, Y(y)), new Vector2(Left + Width, Y(y)));

            pen.lineWidth = 2.5f;
            pen.lineJoin = LineJoin.Round;
            foreach (Line line in lines)
            {
                pen.strokeColor = line.Colour;
                pen.BeginPath();
                // More points than pixels only cost time.
                int stride = Mathf.Max(1, line.Seconds.Count / 400);
                for (int i = 0; i < line.Seconds.Count; i += stride)
                {
                    var at = new Vector2(X(line.Seconds[i]), Y(line.Values[i]));
                    if (i == 0) pen.MoveTo(at);
                    else pen.LineTo(at);
                }
                pen.LineTo(new Vector2(X(End(line)), Y(line.Values[line.Values.Count - 1])));
                pen.Stroke();
            }

            if (!(mouse is float x) || x < Left || x > Left + Width)
            {
                note.text = "";
                return;
            }
            pen.lineWidth = 1f;
            pen.strokeColor = Cross;
            Stroke(pen, new Vector2(x, Top), new Vector2(x, Top + Height));
            float seconds = (x - Left) / Width * end;
            foreach (Line line in lines)
            {
                if (seconds > End(line) || seconds < line.Seconds[0]) continue;
                pen.fillColor = line.Colour;
                pen.BeginPath();
                pen.Arc(new Vector2(x, Y(At(line, seconds))), 4.5f, 0f, 360f);
                pen.Fill();
            }
        }

        /// <summary>The values under the mouse in words, or empty.</summary>
        public string UnderMouse()
        {
            if (!(mouse is float x) || Width <= 0f || x < Left || x > Left + Width) return "";
            float seconds = (x - Left) / Width * end;
            var text = new List<string>();
            foreach (Line line in lines)
                if (seconds <= End(line) && seconds >= line.Seconds[0]) text.Add($"{line.Name} {At(line, seconds):F1}");
            return $"{Clock(seconds)}:  {string.Join(",  ", text)} {unit}";
        }

        static float At(Line line, float seconds)
        {
            int after = line.Seconds.BinarySearch(seconds);
            if (after >= 0) return line.Values[after];
            after = Mathf.Clamp(~after, 1, Mathf.Max(1, line.Seconds.Count - 1));
            if (line.Seconds.Count == 1) return line.Values[0];
            return Mathf.Lerp(line.Values[after - 1], line.Values[after], Mathf.InverseLerp(line.Seconds[after - 1], line.Seconds[after], seconds));
        }

        static void Stroke(Painter2D pen, Vector2 from, Vector2 to)
        {
            pen.BeginPath();
            pen.MoveTo(from);
            pen.LineTo(to);
            pen.Stroke();
        }
    }
}
