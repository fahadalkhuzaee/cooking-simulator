using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cookin.Rendering;
using Cookin.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Cookin.Interaction
{
    public enum Tool
    {
        Hand,
        Knife,
        Scoop,
        Peeler,
        Thermometer
    }

    /// <summary>Turns mouse and keyboard into work on the food.</summary>
    public sealed class Cook : MonoBehaviour
    {
        public const float SmallestScoop = 3f, LargestScoop = 20f;

        const float Millimetre = SceneScale.UnitsPerMillimetre;
        const float WorkingHeight = 60f * Millimetre;
        const float DragClearance = 4f * Millimetre;
        /// <summary>Sine of the angle below which the view counts as from the side.</summary>
        const float SideView = 0.35f;
        const float TurnSpeed = 110f;
        const float ShortestStroke = 12f;
        const int StrokeSamples = 80;
        const float DoubleClick = 0.35f;

        [SerializeField] Worktop worktop;
        [SerializeField] KitchenCamera view;
        [SerializeField] KitchenHud hud;
        [SerializeField] Cookery cookery;
        [SerializeField] Notebook notebook;
        [SerializeField] FoodViewer viewer;
        [SerializeField] Transform scoopPreview;

        readonly List<KitchenPiece> chosen = new List<KitchenPiece>();
        Camera eye;
        float lastClick;
        KitchenPiece lastClicked;
        Vector2 pressedAt;
        bool pressing;
        KitchenPiece dragged;
        Vector3 grabOffset;
        Vector3 grabbedAt;
        bool wasHeld;
        Vector2 lastScoopAt;
        KitchenPiece peeled;
        Double3 peelFrom, peelFromNormal, peelTo, peelToNormal;

        public Tool Tool { get; private set; }
        /// <summary>The piece last picked. It is always one of the chosen ones.</summary>
        public KitchenPiece Selected { get; private set; }
        /// <summary>Every picked piece.</summary>
        public IReadOnlyList<KitchenPiece> Chosen => chosen;
        /// <summary>Radius of the scoop in millimetres.</summary>
        public float ScoopRadius { get; private set; } = 8f;

        public static string SavePath => Path.Combine(Application.persistentDataPath, "kitchen.cookin");

        void Awake()
        {
            eye = view.GetComponent<Camera>();
            // Shown only while the scoop is over food, so it must be hidden before the first frame.
            scoopPreview.gameObject.SetActive(false);
        }

        void OnEnable() => worktop.Changed += Select;
        void OnDisable() => worktop.Changed -= Select;

        void Update()
        {
            Mouse mouse = Mouse.current;
            Keyboard keys = Keyboard.current;
            if (keys == null) return;

            chosen.RemoveAll(piece => !piece);
            if (hud.WindowOpen)
            {
                if (keys.escapeKey.wasPressedThisFrame) hud.CloseWindow();
                viewer.PointAt(null, default, default);
                scoopPreview.gameObject.SetActive(false);
                return;
            }
            UseKeys(keys);
            // A browser reports no mouse until it first moves; the keys work before that.
            if (mouse == null) return;
            Vector2 pointer = mouse.position.ReadValue();
            bool overFood = !hud.IsOver(pointer);
            MoveView(mouse, keys, overFood);

            if (mouse.leftButton.wasPressedThisFrame && overFood) Press(pointer, keys.ctrlKey.isPressed);
            if (pressing && mouse.leftButton.isPressed) Drag(pointer, mouse.delta.ReadValue(), keys.shiftKey.isPressed);
            if (pressing && mouse.leftButton.wasReleasedThisFrame) Release(pointer, keys.shiftKey.isPressed);
            ShowScoop(pointer, overFood);
            Measure(pointer, overFood);
        }

        void MoveView(Mouse mouse, Keyboard keys, bool overFood)
        {
            Vector2 moved = mouse.delta.ReadValue();
            if (mouse.rightButton.isPressed) view.Orbit(moved);
            if (mouse.middleButton.isPressed) view.Slide(moved);
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel == 0f || !overFood) return;
            if (keys.shiftKey.isPressed) SetScoop(ScoopRadius + Mathf.Sign(wheel));
            else view.Zoom(Mathf.Sign(wheel));
        }

        void UseKeys(Keyboard keys)
        {
            if (keys.digit1Key.wasPressedThisFrame) Take(Tool.Hand);
            if (keys.digit2Key.wasPressedThisFrame) Take(Tool.Knife);
            if (keys.digit3Key.wasPressedThisFrame) Take(Tool.Scoop);
            if (keys.digit4Key.wasPressedThisFrame) Take(Tool.Peeler);
            if (keys.digit5Key.wasPressedThisFrame) Take(Tool.Thermometer);
            if (keys.escapeKey.wasPressedThisFrame) hud.OpenMenu();
            if (keys.vKey.wasPressedThisFrame) view.GoTo(view.Next);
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
            if (keys.backspaceKey.wasPressedThisFrame) worktop.Undo();
            if (keys.cKey.wasPressedThisFrame) Copy();
            if (keys.f5Key.wasPressedThisFrame) worktop.Save(SavePath);
            if (keys.f9Key.wasPressedThisFrame) worktop.Load(SavePath);
            if (keys.spaceKey.wasPressedThisFrame) HoldOrLetGo();
            if (keys.deleteKey.wasPressedThisFrame) Send(Place.Tray);
            if (keys.fKey.wasPressedThisFrame && Selected) view.LookAt(Selected.CentreOfMass);

            // Escape opens the menu; it must not also act on the food below.
            if (hud.WindowOpen) return;
            var turn = new Vector3(Axis(keys.wKey, keys.sKey), Axis(keys.aKey, keys.dKey), Axis(keys.qKey, keys.eKey));
            if (turn == Vector3.zero || !Selected) return;
            TurnSelected(Quaternion.AngleAxis(TurnSpeed * Time.deltaTime, eye.transform.rotation * turn));
        }

        static float Axis(UnityEngine.InputSystem.Controls.KeyControl plus, UnityEngine.InputSystem.Controls.KeyControl minus) =>
            (plus.isPressed ? 1f : 0f) - (minus.isPressed ? 1f : 0f);

        static readonly int[] Speeds = { 0, 1, 10, 60 };

        void ChangeSpeed(int by) =>
            cookery.SetSpeed(Speeds[Mathf.Clamp(System.Array.IndexOf(Speeds, cookery.Speed) + by, 0, Speeds.Length - 1)]);

        public void Take(Tool tool)
        {
            CancelStroke();
            Tool = tool;
        }

        public void SetScoop(float millimetres) => ScoopRadius = Mathf.Clamp(millimetres, SmallestScoop, LargestScoop);

        public void Copy()
        {
            if (Selected) worktop.Duplicate(Selected);
        }

        /// <summary>Lifts the selected piece and holds it still in the air, or lets it fall.</summary>
        public void HoldOrLetGo()
        {
            if (!Selected || dragged || UnderLid(false)) return;
            if (Selected.Held) Selected.Hold(false);
            else PickUp(Selected);
        }

        /// <summary>Food cannot go in or out of the steamer while there is pressure in it.</summary>
        bool UnderLid(bool goingIn)
        {
            if (cookery.Kitchen.Steamer.CanOpen || !goingIn && !chosen.Any(piece => worktop.PlaceOf(piece) == Place.Steamer)) return false;
            SayShut();
            return true;
        }

        void SayShut() => hud.Say("The lid is shut. Let the steam out first, then wait for the pressure to drop.");

        static void PickUp(KitchenPiece piece)
        {
            piece.Hold(true);
            piece.Place(piece.transform.position + Vector3.up * WorkingHeight, piece.transform.rotation);
        }

        public void TurnSelected(Quaternion turn)
        {
            if (UnderLid(false)) return;
            if (!Selected.Held) PickUp(Selected);
            Selected.Turn(turn);
        }

        void Select(KitchenPiece piece) => Choose(piece ? new[] { piece } : System.Array.Empty<KitchenPiece>());

        public void Choose(IEnumerable<KitchenPiece> pieces)
        {
            foreach (KitchenPiece piece in chosen)
                if (piece) piece.Highlight(false);
            KitchenPiece[] now = pieces.ToArray();
            chosen.Clear();
            chosen.AddRange(now);
            foreach (KitchenPiece piece in chosen) piece.Highlight(true);
            Selected = chosen.Count == 0 ? null : chosen[chosen.Count - 1];
        }

        void AddOrDrop(KitchenPiece piece) =>
            Choose(chosen.Contains(piece) ? chosen.Where(p => p != piece) : chosen.Append(piece));

        /// <summary>Picks every piece in the same place as the selected one, or on the board.</summary>
        public void ChooseAllHere()
        {
            Place here = Selected ? worktop.PlaceOf(Selected) : Place.Board;
            Choose(worktop.Pieces.Where(piece => worktop.PlaceOf(piece) == here));
        }

        /// <summary>Puts the chosen pieces in the pot, in the pan, on the scale and so on.</summary>
        public void Send(Place to)
        {
            if (chosen.Count == 0 || worktop.Busy || UnderLid(to == Place.Steamer)) return;
            LetGo();
            worktop.Send(chosen, to);
            IHeater heater = cookery.Kitchen.HeaterAt(Worktop.SpotFor(to));
            if (heater != null && !heater.IsOn && heater.Temperature < 40.0) hud.Say($"In the {heater.Name.ToLowerInvariant()}. It is still off{(to == Place.Microwave ? "" : " and cold")}.");
            if (to == Place.Tray) return;
            view.GoTo(heater == null ? Station.Board : to == Place.Pot || to == Place.Pan ? Station.Stove : to == Place.Microwave || to == Place.Bath ? Station.Microwave : Station.Oven);
        }

        public void TurnOver(bool quarter)
        {
            if (worktop.Busy || dragged || UnderLid(false)) return;
            Vector3 right = eye.transform.right;
            right.y = 0f;
            foreach (KitchenPiece piece in chosen) worktop.TurnOver(piece, Quaternion.AngleAxis(quarter ? 90f : 180f, right.normalized));
        }

        /// <summary>The nearest food under a point on the screen.</summary>
        /// <param name="intoSlices">Hit the cut face of food that is opened up.</param>
        public KitchenPiece PieceAt(Vector2 screen, out Double3 point, out Double3 normal, bool intoSlices = false)
        {
            Ray ray = eye.ScreenPointToRay(screen);
            KitchenPiece nearest = null;
            float nearestDistance = float.MaxValue;
            point = normal = default;
            foreach (KitchenPiece piece in worktop.Pieces)
            {
                if (!piece.Bounds.IntersectRay(ray, out float enter) || enter >= nearestDistance) continue;
                if (!piece.Raycast(ray, intoSlices, out Double3 hit, out Double3 hitNormal)) continue;
                float distance = Vector3.Distance(ray.origin, piece.ToWorld(hit));
                if (distance >= nearestDistance) continue;
                nearest = piece;
                nearestDistance = distance;
                point = hit;
                normal = hitNormal;
            }
            return nearest;
        }

        void Press(Vector2 pointer, bool adding)
        {
            pressing = true;
            pressedAt = pointer;
            KitchenPiece piece = PieceAt(pointer, out Double3 point, out Double3 normal);
            switch (Tool)
            {
                case Tool.Hand:
                    PickWithHand(piece, piece ? piece.ToWorld(point) : default, adding);
                    break;
                case Tool.Thermometer:
                    PushThermometer(pointer);
                    break;
                case Tool.Scoop:
                    if (piece) Scoop(piece, point, pointer);
                    break;
                case Tool.Peeler:
                    peeled = piece;
                    peelFrom = peelTo = point;
                    peelFromNormal = peelToNormal = normal;
                    break;
            }
        }

        void PickWithHand(KitchenPiece piece, Vector3 at, bool adding)
        {
            bool twice = piece && piece == lastClicked && Time.unscaledTime - lastClick < DoubleClick;
            lastClicked = piece;
            lastClick = Time.unscaledTime;
            if (adding)
            {
                if (piece) AddOrDrop(piece);
                return;
            }
            if (twice)
            {
                ChooseAllHere();
                return;
            }
            Select(piece);
            if (piece) Grab(piece, at);
        }

        /// <summary>On whole food the tip goes to the middle of the food along the line of sight. On opened food it goes where you click.</summary>
        void PushThermometer(Vector2 pointer)
        {
            KitchenPiece piece = PieceAt(pointer, out Double3 point, out Double3 normal, true);
            if (!piece)
            {
                hud.Say("Click on food to push a thermometer in.");
                return;
            }
            if (!piece.IsOpen)
            {
                Double3 along = piece.AlongInFood(eye.ScreenPointToRay(pointer).direction);
                double depth = 0.0;
                while (depth < 0.2 && piece.Food.Contains(point + along * (depth + 0.0005))) depth += 0.00025;
                point += along * (0.5 * depth);
            }
            Select(piece);
            Probe probe = notebook.PushIn(piece, point);
            hud.Say($"Thermometer {probe.Name} is in piece {piece.Food.Id}, {1000.0 * piece.Food.DepthOf(point) * piece.Scale:F1} mm below the nearest surface.");
        }

        void Measure(Vector2 pointer, bool overFood)
        {
            Double3 point = default, normal = default;
            KitchenPiece piece = overFood && viewer.View != FoodView.Food && !pressing ? PieceAt(pointer, out point, out normal, true) : null;
            viewer.PointAt(piece, point, normal);
        }

        void Drag(Vector2 pointer, Vector2 moved, bool shift)
        {
            switch (Tool)
            {
                case Tool.Hand:
                    if (!dragged) break;
                    if (shift) TurnByMouse(moved);
                    else CarryTo(pointer);
                    break;
                case Tool.Knife:
                    hud.ShowStroke(pressedAt, pointer);
                    break;
                case Tool.Scoop:
                    DragScoop(pointer);
                    break;
                case Tool.Peeler:
                    if (!peeled || PieceAt(pointer, out Double3 point, out Double3 normal) != peeled) break;
                    peelTo = point;
                    peelToNormal = normal;
                    hud.ShowStroke(pressedAt, pointer);
                    break;
            }
        }

        void Release(Vector2 pointer, bool shift)
        {
            pressing = false;
            hud.HideStroke();
            if (Tool == Tool.Hand) LetGo();
            if (Tool == Tool.Knife) CutAcross(pressedAt, pointer, shift);
            if (Tool == Tool.Peeler) Peel();
        }

        void CancelStroke()
        {
            pressing = false;
            peeled = null;
            hud.HideStroke();
            LetGo();
        }

        void Grab(KitchenPiece piece, Vector3 at)
        {
            if (!cookery.Kitchen.Steamer.CanOpen && worktop.PlaceOf(piece) == Place.Steamer)
            {
                SayShut();
                return;
            }
            dragged = piece;
            wasHeld = piece.Held;
            piece.Hold(true);
            grabbedAt = at;
            grabOffset = piece.transform.position - at;
        }

        void CarryTo(Vector2 pointer)
        {
            // Seen from above, food slides across the worktop. Seen from the side, it moves in the plane facing the cook.
            Vector3 forward = eye.transform.forward;
            bool fromSide = forward.y > -SideView;
            var plane = new Plane(fromSide ? new Vector3(forward.x, 0f, forward.z) : Vector3.up, grabbedAt);
            Ray ray = eye.ScreenPointToRay(pointer);
            if (!plane.Raycast(ray, out float reach)) return;
            Vector3 target = ray.GetPoint(reach) + grabOffset;
            float height = dragged.transform.position.y;

            // Look down from well above so the piece climbs over whatever is in the way.
            float above = height + 200f * Millimetre;
            dragged.Place(new Vector3(target.x, above, target.z), dragged.transform.rotation);
            float lowest = above - dragged.RoomBelow(1000f * Millimetre) + DragClearance;
            float wanted = !wasHeld ? lowest : Mathf.Max(lowest, fromSide ? target.y : height);
            float eased = wanted > height ? wanted : Mathf.Lerp(height, wanted, 1f - Mathf.Exp(-14f * Time.deltaTime));
            dragged.Place(new Vector3(target.x, eased, target.z), dragged.transform.rotation);
        }

        void TurnByMouse(Vector2 moved)
        {
            if (!wasHeld)
            {
                PickUp(dragged);
                wasHeld = true;
            }
            dragged.Turn(Quaternion.AngleAxis(-moved.x * 0.4f, eye.transform.up) * Quaternion.AngleAxis(moved.y * 0.4f, eye.transform.right));
        }

        void LetGo()
        {
            if (dragged) dragged.Hold(wasHeld);
            dragged = null;
        }

        /// <summary>Cuts all food under a line drawn on the screen, along the line of sight or straight down.</summary>
        public void CutAcross(Vector2 from, Vector2 to, bool straightDown)
        {
            if ((to - from).magnitude < ShortestStroke) return;
            var crossed = new List<KitchenPiece>();
            Vector3 first = default, last = default;
            for (int i = 0; i < StrokeSamples; i++)
            {
                KitchenPiece piece = PieceAt(Vector2.Lerp(from, to, i / (StrokeSamples - 1f)), out Double3 point, out _);
                if (!piece) continue;
                last = piece.ToWorld(point);
                if (crossed.Count == 0) first = last;
                if (!crossed.Contains(piece)) crossed.Add(piece);
            }
            if (crossed.Count == 0)
            {
                hud.Say("The knife did not cross any food.");
                return;
            }

            Vector3 through = eye.transform.position;
            Vector3 normal = Vector3.Cross(eye.ScreenPointToRay(from).direction, eye.ScreenPointToRay(to).direction);
            if (straightDown)
            {
                through = first;
                normal = Vector3.Cross(last - first, Vector3.up);
                if (normal.magnitude < Millimetre)
                {
                    hud.Say("Draw a longer line across the food.");
                    return;
                }
            }
            normal.Normalize();
            worktop.Cut(crossed.Select(piece => (piece, piece.BladeAt(through, normal))).ToList());
        }

        void Scoop(KitchenPiece piece, Double3 point, Vector2 pointer)
        {
            if (worktop.Busy) return;
            lastScoopAt = pointer;
            worktop.Carve(piece, new SphereSurface(point, ScoopRadius * 0.001 / piece.Scale));
        }

        void DragScoop(Vector2 pointer)
        {
            KitchenPiece piece = PieceAt(pointer, out Double3 point, out _);
            if (!piece) return;
            // A new scoop needs sideways movement; otherwise the tool would bore straight through on its own.
            Vector3 centre = piece.ToWorld(point);
            Vector2 edge = eye.WorldToScreenPoint(centre + eye.transform.right * (ScoopRadius * Millimetre));
            Vector2 middle = eye.WorldToScreenPoint(centre);
            if ((pointer - lastScoopAt).magnitude > 0.6f * (edge - middle).magnitude) Scoop(piece, point, pointer);
        }

        void ShowScoop(Vector2 pointer, bool overFood)
        {
            Double3 point = default;
            KitchenPiece piece = Tool == Tool.Scoop && overFood ? PieceAt(pointer, out point, out _) : null;
            scoopPreview.gameObject.SetActive(piece);
            if (!piece) return;
            scoopPreview.position = piece.ToWorld(point);
            scoopPreview.localScale = Vector3.one * (2f * ScoopRadius * Millimetre);
        }

        void Peel()
        {
            KitchenPiece piece = peeled;
            peeled = null;
            if (!piece || worktop.Busy) return;
            PeelSurface blade = PeelStroke.Follow(piece.Food, peelFrom, peelFromNormal, peelTo, peelToNormal, out string refusal, PeelStroke.Depth / piece.Scale);
            if (blade == null) hud.Say(refusal);
            else worktop.Carve(piece, blade);
        }
    }
}
