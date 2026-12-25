using Cookin.Rendering;
using Cookin.Simulation;
using UnityEngine;

namespace Cookin.Interaction
{
    /// <summary>A piece of food in the kitchen. Its transform places the food's own frame in the scene. Points in the food are given as they were when it was raw; ToWorld and ToFood allow for shrinking.</summary>
    [RequireComponent(typeof(Rigidbody), typeof(MeshCollider), typeof(MeshRenderer))]
    public sealed class KitchenPiece : MonoBehaviour
    {
        // Physics runs in grams. The motion is the same, and very light crumbs stay well above rounding error.
        const float PhysicsMassPerKilogram = 1000f;
        const float AirTurning = 4f;
        const int FloatPoints = 40;
        static readonly int Glow = Shader.PropertyToID("_Glow"), SlicePlane = Shader.PropertyToID("_Slice");

        Rigidbody body;
        MeshRenderer view;
        MaterialPropertyBlock look;
        PieceSlice slice;
        Vector3[] floatPoints;
        Double3[] spread;
        Vector3 rawInertia;
        Vector4 slicePlane;

        public PieceModel Model { get; private set; }
        public FoodPiece Food => Model.Food;
        /// <summary>Null until the piece meets something hot.</summary>
        public PieceCooking Cooking { get; private set; }
        /// <summary>What the piece is like right now.</summary>
        public PieceReading Reading => Model.Reading;
        public bool Held { get; private set; }
        public Bounds Bounds => view.bounds;
        public Vector3 CentreOfMass => transform.TransformPoint(SceneScale.ToScene(Food.CentreOfMass));
        public Pose Pose => new Pose(transform.position, transform.rotation);
        public Placement Placement => SceneScale.PlacementOf(transform.position, transform.rotation, Model.Shape);
        /// <summary>Share of the piece under the surface of a liquid.</summary>
        public float Sunk { get; private set; }
        /// <summary>Speed at which it last hit something, in real metres per second. Reading it clears it.</summary>
        public float Knock { get; set; }

        public static KitchenPiece Create(PieceModel model, Pose pose, bool held, Material[] materials, PhysicsMaterial surface, Transform parent)
        {
            var piece = new GameObject($"Piece {model.Food.Id}", typeof(MeshFilter), typeof(MeshRenderer), typeof(Rigidbody), typeof(MeshCollider), typeof(KitchenPiece))
                .GetComponent<KitchenPiece>();
            piece.transform.SetParent(parent, false);
            piece.Show(model, pose, held, materials, surface);
            return piece;
        }

        void Show(PieceModel model, Pose pose, bool held, Material[] materials, PhysicsMaterial surface)
        {
            Model = model;
            // The physics body must know the position before anything else, or it drags the piece back to where it was created.
            body = GetComponent<Rigidbody>();
            Place(pose.position, pose.rotation);
            GetComponent<MeshFilter>().sharedMesh = model.Display;
            view = GetComponent<MeshRenderer>();
            view.sharedMaterials = materials;
            look = new MaterialPropertyBlock();

            var hull = GetComponent<MeshCollider>();
            hull.convex = true;
            hull.sharedMesh = model.Collision;
            hull.sharedMaterial = surface;

            body.automaticCenterOfMass = false;
            body.automaticInertiaTensor = false;
            body.centerOfMass = SceneScale.ToScene(Food.CentreOfMass);
            var axes = new PrincipalAxes(Food.Inertia);
            rawInertia = new Vector3((float)axes.MomentX, (float)axes.MomentY, (float)axes.MomentZ) * (float)(1.0 / Food.Mass);
            body.inertiaTensorRotation = Quaternion.LookRotation(SceneScale.Direction(axes.Z), SceneScale.Direction(axes.Y));
            Weigh(Food.Mass);
            // Stands in for the rolling resistance of soft food, which rigid bodies do not have.
            body.angularDamping = AirTurning;
            body.maxDepenetrationVelocity = 2f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            FindFloatPoints();
            Hold(held);
        }

        void Weigh(double kilograms)
        {
            body.mass = (float)kilograms * PhysicsMassPerKilogram;
            body.inertiaTensor = rawInertia * ((float)(Model.Shape.Scale * Model.Shape.Scale) * (float)kilograms * PhysicsMassPerKilogram * SceneScale.UnitsPerMetre * SceneScale.UnitsPerMetre);
        }

        /// <summary>Spreads a few points evenly through the food. Each stands for an equal share of its volume when it floats.</summary>
        void FindFloatPoints()
        {
            floatPoints = new Vector3[FloatPoints];
            spread = Food.SpreadPoints(FloatPoints);
            PlaceFloatPoints();
        }

        void PlaceFloatPoints()
        {
            for (int i = 0; i < FloatPoints; i++) floatPoints[i] = SceneScale.ToScene(Model.Shape.Apply(spread[i]));
        }

        /// <summary>A held piece stays where it is put, as if in the cook's other hand.</summary>
        public void Hold(bool held)
        {
            Held = held;
            body.interpolation = held ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
            body.isKinematic = held;
            if (!held) body.WakeUp();
        }

        public void Place(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
        }

        public void Turn(Quaternion turn)
        {
            Vector3 centre = CentreOfMass;
            Place(centre + turn * (transform.position - centre), turn * transform.rotation);
        }

        /// <summary>How far the piece could move straight down before touching something.</summary>
        public float RoomBelow(float limit)
        {
            Physics.SyncTransforms();
            return body.SweepTest(Vector3.down, out RaycastHit hit, limit) ? hit.distance : limit;
        }

        /// <param name="intoSlice">If the piece is opened up, hit its cut face instead of the hidden part in front of it.</param>
        public bool Raycast(Ray ray, bool intoSlice, out Double3 point, out Double3 normal)
        {
            Vector3 start = ray.origin;
            if (intoSlice && slice != null)
            {
                var facing = new Vector3(slicePlane.x, slicePlane.y, slicePlane.z);
                float above = Vector3.Dot(facing, start) - slicePlane.w, fall = -Vector3.Dot(facing, ray.direction);
                if (above > 0f && fall > 1e-4f)
                {
                    start = ray.GetPoint(above / fall);
                    point = ToFood(start);
                    normal = ToFoodDirection(facing);
                    if (Food.Contains(point)) return true;
                }
            }
            return Food.Raycast(ToFood(start), AlongInFood(ray.direction), out point, out normal);
        }

        /// <summary>The state of the food at a point on or just under its surface.</summary>
        public CellReading At(Double3 point, Double3 normal)
        {
            if (Cooking == null) return new CellReading(Reading.Mean, 1.0 - Reading.SteamLost / Reading.RawMass, Reading.Starch, Reading.Firmness, Reading.Browning);
            return slice != null ? Cooking.Grid.ReadingAt(point) : Cooking.Grid.ReadingOf(Cooking.Grid.NodeUnder(point, normal));
        }

        public bool IsOpen => slice != null;

        public Vector3 ToWorld(Double3 point) => transform.TransformPoint(SceneScale.ToScene(Model.Shape.Apply(point)));
        /// <summary>The spot in the raw food that is now at this place in the scene.</summary>
        public Double3 ToFood(Vector3 world) => Model.Shape.Undo(SceneScale.ToFood(transform.InverseTransformPoint(world)));
        /// <summary>A direction in the scene as a line through the raw food would follow it.</summary>
        public Double3 AlongInFood(Vector3 direction) => Model.Shape.UndoDirection(ToFoodDirection(direction)).Normalized;
        /// <summary>A flat cut through the scene, as the raw food sees it.</summary>
        public PlaneSurface BladeAt(Vector3 through, Vector3 normal) => PlaneSurface.Through(ToFood(through), Model.Shape.ApplyDirection(ToFoodDirection(normal)).Normalized);
        /// <summary>How much smaller than raw any one length is now, as a share.</summary>
        public double Scale => Model.Shape.Scale;
        Double3 ToFoodDirection(Vector3 direction) => SceneScale.ToFoodDirection(transform.InverseTransformDirection(direction));

        public void Highlight(bool on)
        {
            look.SetFloat(Glow, on ? 1f : 0f);
            view.SetPropertyBlock(look);
        }

        /// <summary>Takes on the results of the last stretch of cooking.</summary>
        public void Take(PieceCooking cooking)
        {
            Cooking = cooking;
            Model.Reading = cooking.Reading;
            Model.Paint(cooking.Look);
            if (Model.Reshape(cooking.Grid.Shape))
            {
                var hull = GetComponent<MeshCollider>();
                hull.sharedMesh = null;
                hull.sharedMesh = Model.Collision;
                PlaceFloatPoints();
            }
            Weigh(Reading.Mass);
        }

        /// <summary>Writes the live state into the food itself, before it is cut, copied or saved. Safe on another thread while nothing cooks.</summary>
        public FoodPiece Settle()
        {
            if (Cooking != null) Model.Record(Cooking.Grid.Snapshot());
            return Food;
        }

        /// <summary>Opens the piece to show its inside, cut by an upright plane facing the viewer.</summary>
        /// <param name="along">Where to cut: -1 at the near side, 0 in the middle, 1 at the far side.</param>
        public void ShowSlice(Material material, Color flesh, Vector3 viewDirection, float along)
        {
            var away = new Vector3(viewDirection.x, 0f, viewDirection.z);
            away = away.sqrMagnitude < 1e-4f ? Vector3.forward : away.normalized;
            Double3 inward = ToFoodDirection(away), up = ToFoodDirection(Vector3.up), right = ToFoodDirection(Vector3.Cross(Vector3.up, away));
            double near = double.MaxValue, far = double.MinValue;
            foreach (Double3 corner in Model.Hull.Corners)
            {
                double at = Double3.Dot(Model.Shape.Apply(corner) - Food.CentreOfMass, inward);
                near = System.Math.Min(near, at);
                far = System.Math.Max(far, at);
            }
            Double3 through = Food.CentreOfMass + inward * (along < 0f ? -along * near : along * far);
            slice ??= new PieceSlice(transform, material, flesh);
            slice.Draw(Model, Cooking?.Grid, through, right, up);

            // The shader hides what lies on the viewer's side of the plane.
            Vector3 facing = -away;
            slicePlane = new Vector4(facing.x, facing.y, facing.z, Vector3.Dot(facing, transform.TransformPoint(SceneScale.ToScene(through))));
            look.SetVector(SlicePlane, slicePlane);
            view.SetPropertyBlock(look);
        }

        public void HideSlice()
        {
            if (slice == null) return;
            slice.Dispose();
            slice = null;
            look.SetVector(SlicePlane, Vector4.zero);
            view.SetPropertyBlock(look);
        }

        /// <summary>Pushes the piece up by the weight of the liquid it displaces, and lets the liquid slow it.</summary>
        /// <param name="surface">Height of the liquid's surface in the scene.</param>
        /// <param name="density">Of the liquid, in kg/m3.</param>
        /// <param name="churn">0 for a calm liquid, 1 for a rolling boil.</param>
        public void Float(float surface, float density, float churn)
        {
            if (Held)
            {
                Sunk = 0f;
                return;
            }
            Vector3 middle = Vector3.zero;
            int under = 0;
            foreach (Vector3 point in floatPoints)
            {
                Vector3 at = transform.TransformPoint(point);
                if (at.y > surface) continue;
                middle += at;
                under++;
            }
            Sunk = under / (float)FloatPoints;
            body.linearDamping = 3.5f * Sunk;
            body.angularDamping = AirTurning + 3f * Sunk;
            if (under == 0) return;
            float displaced = (float)Reading.Volume * density * PhysicsMassPerKilogram * Sunk;
            Vector3 push = -Physics.gravity * displaced;
            if (churn > 0f) push += Random.insideUnitSphere * (body.mass * Physics.gravity.magnitude * 0.35f * churn);
            body.AddForceAtPosition(push, middle / under);
        }

        public void LeaveLiquid()
        {
            if (Sunk == 0f) return;
            Sunk = 0f;
            body.linearDamping = 0f;
            body.angularDamping = AirTurning;
        }

        void OnCollisionEnter(Collision hit) => Knock = Mathf.Max(Knock, hit.relativeVelocity.magnitude / SceneScale.UnitsPerMetre);

        void OnDestroy() => slice?.Dispose();
    }
}
