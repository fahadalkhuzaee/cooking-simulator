using System.Collections.Generic;
using System.Linq;
using Cookin.Rendering;
using Cookin.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cookin.Interaction
{
    /// <summary>Chooses what the colour of the food shows, and opens food up to show its inside.</summary>
    public sealed class FoodViewer : MonoBehaviour
    {
        const int MostOpen = 60;
        const float CoolestScale = 100f;
        /// <summary>Just after glass and liquid, so that they cannot tint a colour that stands for a number.</summary>
        const int OverLiquid = (int)RenderQueue.Transparent + 1;

        [SerializeField] Worktop worktop;
        [SerializeField] Cookery cookery;
        [SerializeField] Camera eye;
        [SerializeField] Material slice, skin, inside;
        [SerializeField] Color flesh;

        readonly Dictionary<KitchenPiece, (Vector3 position, Quaternion turn)> drawn = new Dictionary<KitchenPiece, (Vector3, Quaternion)>();
        Vector3 drawnFrom;
        float drawnAlong;
        bool stale;
        KitchenPiece pointedAt;

        public FoodView View { get; private set; }
        public bool IsOpen { get; private set; }
        /// <summary>Where food is opened: -1 at the near side, 0 through the middle, 1 at the far side.</summary>
        public float Along { get; set; }
        /// <summary>Ends of the temperature scale, in C.</summary>
        public float Coldest => 0f;
        public float Hottest { get; private set; } = CoolestScale;
        /// <summary>What the food is like under the mouse, if the mouse is on food.</summary>
        public CellReading? UnderMouse { get; private set; }

        void OnEnable()
        {
            cookery.Cooked += MarkStale;
            cookery.Recalled += MarkStale;
            cookery.Quiet += Draw;
            Show(FoodView.Food);
        }

        void OnDisable()
        {
            cookery.Cooked -= MarkStale;
            cookery.Recalled -= MarkStale;
            cookery.Quiet -= Draw;
            DrawAt(-1);
        }

        void MarkStale() => stale = true;

        public void Show(FoodView view)
        {
            View = view;
            FoodPalette.Show(view, Coldest, Hottest);
            DrawAt(view == FoodView.Food ? -1 : OverLiquid);
        }

        /// <summary>-1 is the usual order of the shader.</summary>
        void DrawAt(int queue)
        {
            foreach (Material material in new[] { slice, skin, inside }) material.renderQueue = queue;
            stale = true;
        }

        public void Open(bool open)
        {
            IsOpen = open;
            stale = true;
            if (open) return;
            foreach (KitchenPiece piece in worktop.Pieces) piece.HideSlice();
            drawn.Clear();
        }

        /// <summary>Tells which spot of which piece the mouse is on. Null for none.</summary>
        public void PointAt(KitchenPiece piece, Double3 point, Double3 normal) => UnderMouse = piece ? piece.At(point, normal) : (CellReading?)null;

        void Update()
        {
            // The scale goes up in whole steps so that colours do not drift while cooking.
            float hottest = CoolestScale;
            foreach (KitchenPiece piece in worktop.Pieces)
                while (piece.Reading.Hottest > hottest + 2f && hottest < 250f) hottest += 50f;
            if (hottest == Hottest) return;
            Hottest = hottest;
            Show(View);
        }

        /// <summary>Redraws opened food when the food, its position or the view has changed.</summary>
        void Draw()
        {
            if (!IsOpen) return;
            Vector3 looking = eye.transform.forward;
            looking.y = 0f;
            looking = looking.sqrMagnitude < 1e-6f ? Vector3.forward : looking.normalized;
            bool all = stale || drawnAlong != Along || Vector3.Angle(looking, drawnFrom) > 0.5f;
            drawnAlong = Along;
            if (all) drawnFrom = looking;
            stale = false;
            foreach (KitchenPiece piece in worktop.Pieces.Where(p => !worktop.IsInTray(p)).Take(MostOpen))
            {
                (Vector3, Quaternion) now = (piece.transform.position, piece.transform.rotation);
                if (!all && drawn.TryGetValue(piece, out var before) && Vector3.Distance(before.position, now.Item1) < 0.002f && Quaternion.Angle(before.turn, now.Item2) < 0.1f) continue;
                drawn[piece] = now;
                piece.ShowSlice(slice, flesh, drawnFrom, Along);
            }
            foreach (KitchenPiece gone in drawn.Keys.Where(p => !p).ToArray()) drawn.Remove(gone);
        }
    }
}
