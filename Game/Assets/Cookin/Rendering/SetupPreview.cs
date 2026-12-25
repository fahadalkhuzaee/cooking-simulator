using Cookin.Simulation;
using UnityEngine;

namespace Cookin.Rendering
{
    /// <summary>M0 only: a turning potato-shaped placeholder that proves the project runs. Not simulated.</summary>
    public sealed class SetupPreview : MonoBehaviour
    {
        [SerializeField] float degreesPerSecond = 30f;

        Transform potato;

        void Start()
        {
            potato = CreateShape(PrimitiveType.Sphere, new Vector3(0f, 0.55f, 0f), new Vector3(1.6f, 1f, 1.1f), new Color(0.72f, 0.55f, 0.33f));
            CreateShape(PrimitiveType.Cube, new Vector3(0f, -0.05f, 0f), new Vector3(3.2f, 0.1f, 2f), new Color(0.45f, 0.29f, 0.16f));
        }

        void Update()
        {
            potato.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.World);
        }

        void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(14, Screen.height / 36) };
            double diffusivity = RawPotato.DiffusivityAt(42.5) * 1e6;
            GUI.Label(new Rect(20, 20, Screen.width - 40, Screen.height / 4f),
                "Cooking Simulator: setup check (placeholder shape, not simulated)\n" +
                $"Potato heat diffusivity at 42.5 °C: {diffusivity:F4} mm²/s (estimated)\n" +
                $"Frame {Time.frameCount}   Time {Time.time:F1} s", style);
        }

        Transform CreateShape(PrimitiveType type, Vector3 position, Vector3 scale, Color color)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            shape.transform.SetParent(transform, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().material.color = color;
            return shape.transform;
        }
    }
}
