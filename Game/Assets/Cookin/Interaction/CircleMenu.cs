using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Cookin.Interaction
{
    /// <summary>One thing the circular menu offers.</summary>
    public sealed class Choice
    {
        public readonly string Name;
        /// <summary>More about it, shown while pointing at it.</summary>
        public readonly string Detail;
        /// <summary>Why it cannot be done, or null when it can.</summary>
        public readonly string Why;
        public readonly Action Do;
        /// <summary>The choices this one leads to, or null when it is done at once.</summary>
        public readonly Func<List<Choice>> Next;

        public Choice(string name, string detail, string why, Action act)
        {
            Name = name;
            Detail = detail;
            Why = why;
            Do = act;
        }

        public Choice(string name, string detail, string why, Func<List<Choice>> next)
        {
            Name = name;
            Detail = detail;
            Why = why;
            Next = next;
        }
    }

    /// <summary>A ring of choices around the spot that was clicked. What cannot be done is grey and says why.</summary>
    public sealed class CircleMenu
    {
        const float Inner = 88f, FewOuter = 205f, ManyOuter = 268f, NoteRoom = 84f, Margin = 8f;
        const int Few = 10;
        static readonly Color Paper = new Color32(250, 247, 240, 247), Off = new Color32(222, 217, 208, 240), Ink = new Color32(38, 34, 30, 255), Quiet = new Color32(130, 122, 112, 255);

        sealed class Level
        {
            public string Title;
            public List<Choice> Choices;
        }

        readonly VisualElement screen, circle;
        readonly Label middle, note;
        readonly List<Label> names = new List<Label>();
        readonly Stack<Level> before = new Stack<Level>();
        Level level;
        Vector2 centre;
        int pointed = -1, openedAt;

        public bool IsOpen => level != null;
        float Outer => level.Choices.Count > Few ? ManyOuter : FewOuter;
        float Each => 360f / level.Choices.Count;

        public CircleMenu(VisualElement root)
        {
            screen = root;
            circle = root.Q("circle");
            middle = root.Q<Label>("circle-middle");
            note = root.Q<Label>("circle-note");
            circle.generateVisualContent += Draw;
            circle.RegisterCallback<PointerMoveEvent>(move => Point(At(move.localPosition)));
            circle.RegisterCallback<PointerLeaveEvent>(_ => Point(-1));
            circle.RegisterCallback<PointerDownEvent>(Press);
            // A press on any other panel puts the menu away. Presses on the kitchen itself arrive elsewhere.
            root.RegisterCallback<PointerDownEvent>(press =>
            {
                if (IsOpen && !(press.target is VisualElement hit && (hit == circle || circle.Contains(hit)))) Close();
            }, TrickleDown.TrickleDown);
        }

        /// <param name="at">Where it was clicked, in the units of the panel.</param>
        public void Open(Vector2 at, string title, List<Choice> choices)
        {
            before.Clear();
            centre = at;
            openedAt = Time.frameCount;
            Show(new Level { Title = title, Choices = choices });
        }

        public void Close()
        {
            level = null;
            circle.AddToClassList("hidden");
            note.AddToClassList("hidden");
        }

        /// <summary>One step back, or shut when there is nothing before.</summary>
        public void Back()
        {
            if (before.Count > 0) Show(before.Pop());
            else Close();
        }

        void Show(Level now)
        {
            level = now;
            float outer = Outer;
            // Near an edge the ring moves in so that all of it can be seen.
            Rect room = screen.contentRect;
            var middleAt = new Vector2(Mathf.Clamp(centre.x, outer + Margin, room.width - outer - Margin), Mathf.Clamp(centre.y, outer + Margin, room.height - outer - NoteRoom));
            circle.style.left = middleAt.x - outer;
            circle.style.top = middleAt.y - outer;
            circle.style.width = circle.style.height = 2f * outer;
            note.style.left = middleAt.x - 260f;
            note.style.top = middleAt.y + outer + 6f;
            circle.RemoveFromClassList("hidden");
            while (names.Count < level.Choices.Count)
            {
                var name = new Label { pickingMode = PickingMode.Ignore };
                name.AddToClassList("circle-name");
                circle.Add(name);
                names.Add(name);
            }
            const float width = 96f, height = 46f;
            for (int i = 0; i < names.Count; i++)
            {
                names[i].EnableInClassList("hidden", i >= level.Choices.Count);
                if (i >= level.Choices.Count) continue;
                float angle = i * Each * Mathf.Deg2Rad, away = 0.5f * (Inner + outer) + (level.Choices.Count > Few ? 14f : 2f);
                names[i].text = level.Choices[i].Name.Replace(' ', '\n');
                names[i].style.left = outer + away * Mathf.Sin(angle) - 0.5f * width;
                names[i].style.top = outer - away * Mathf.Cos(angle) - 0.5f * height;
            }
            pointed = -2;
            Point(-1);
        }

        /// <summary>Which choice is at a spot in the ring, or -1. The first one is at the top and the rest go round clockwise.</summary>
        int At(Vector2 spot)
        {
            Vector2 from = spot - Vector2.one * Outer;
            if (from.magnitude < Inner || from.magnitude > Outer) return -1;
            float angle = Mathf.Atan2(from.x, -from.y) * Mathf.Rad2Deg + 0.5f * Each;
            return (int)(Mathf.Repeat(angle, 360f) / Each) % level.Choices.Count;
        }

        void Point(int at)
        {
            if (!IsOpen || at == pointed) return;
            pointed = at;
            for (int i = 0; i < level.Choices.Count; i++)
                names[i].style.color = level.Choices[i].Why != null ? Quiet : i == pointed ? (Color)new Color32(250, 247, 240, 255) : Ink;
            Choice choice = at < 0 ? null : level.Choices[at];
            string text = choice?.Why ?? choice?.Detail;
            middle.text = before.Count > 0 ? $"{level.Title}\n\nBack" : level.Title;
            note.text = text ?? "";
            note.EnableInClassList("hidden", string.IsNullOrEmpty(text));
            circle.MarkDirtyRepaint();
        }

        void Press(PointerDownEvent press)
        {
            press.StopPropagation();
            // The click that opened the menu may arrive here as well.
            if (!IsOpen || Time.frameCount <= openedAt + 1 || press.button != 0) return;
            Vector2 from = (Vector2)press.localPosition - Vector2.one * Outer;
            if (from.magnitude < Inner)
            {
                Back();
                return;
            }
            int at = At(press.localPosition);
            if (at < 0)
            {
                Close();
                return;
            }
            // On a touch screen nothing was pointed at before, so this shows the reason.
            Point(at);
            Choice choice = level.Choices[at];
            if (choice.Why != null) return;
            if (choice.Next != null)
            {
                before.Push(level);
                Show(new Level { Title = choice.Name, Choices = choice.Next() });
                return;
            }
            Close();
            choice.Do();
        }

        void Draw(MeshGenerationContext context)
        {
            if (!IsOpen || circle.contentRect.width <= 0f) return;
            Painter2D pen = context.painter2D;
            Vector2 middleAt = circle.contentRect.center;
            float half = 0.5f * Each, outer = Outer;
            for (int i = 0; i < level.Choices.Count; i++)
            {
                // Gaps of the same width at the inside and the outside.
                float gapIn = 1.5f / Inner * Mathf.Rad2Deg, gapOut = 1.5f / outer * Mathf.Rad2Deg, turn = i * Each - 90f;
                pen.fillColor = level.Choices[i].Why != null ? Off : i == pointed ? Ink : Paper;
                pen.BeginPath();
                pen.Arc(middleAt, outer, turn - half + gapOut, turn + half - gapOut);
                pen.Arc(middleAt, Inner, turn + half - gapIn, turn - half + gapIn, ArcDirection.CounterClockwise);
                pen.ClosePath();
                pen.Fill();
            }
            pen.fillColor = Paper;
            pen.BeginPath();
            pen.Arc(middleAt, Inner - 3f, 0f, 360f);
            pen.ClosePath();
            pen.Fill();
        }
    }
}
