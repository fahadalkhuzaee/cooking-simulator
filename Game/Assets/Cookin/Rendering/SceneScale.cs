using Cookin.Simulation;
using UnityEngine;

namespace Cookin.Rendering
{
    /// <summary>
    /// The simulation works in metres. Scenes are drawn ten times larger, because Unity's
    /// physics is unreliable for objects only a few millimetres across.
    /// </summary>
    public static class SceneScale
    {
        public const float UnitsPerMetre = 10f;
        public const float UnitsPerMillimetre = UnitsPerMetre / 1000f;

        public static Vector3 ToScene(Double3 p) => Direction(p) * UnitsPerMetre;
        public static Vector3 Direction(Double3 d) => new Vector3((float)d.X, (float)d.Y, (float)d.Z);
        /// <summary>Where a scene object puts its food, in metres.</summary>
        public static Placement PlacementOf(Vector3 position, Quaternion turn, Squeeze squeeze) => new Placement(ToFood(position), turn.x, turn.y, turn.z, turn.w, squeeze);

        public static Double3 ToFood(Vector3 p) => ToFoodDirection(p) * (1.0 / UnitsPerMetre);
        public static Double3 ToFoodDirection(Vector3 d) => new Double3(d.x, d.y, d.z);
    }
}
