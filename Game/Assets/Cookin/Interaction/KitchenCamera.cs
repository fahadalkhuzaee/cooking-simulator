using Cookin.Rendering;
using UnityEngine;

namespace Cookin.Interaction
{
    public enum Station
    {
        Board,
        Stove,
        Oven,
        Microwave
    }

    /// <summary>Circles, slides and zooms around a point on the worktop.</summary>
    public sealed class KitchenCamera : MonoBehaviour
    {
        const float Nearest = 90f * SceneScale.UnitsPerMillimetre;
        const float Furthest = 1100f * SceneScale.UnitsPerMillimetre;

        [SerializeField] Vector3 focus;
        [SerializeField] float turn;
        [SerializeField] float tilt = 42f;
        [SerializeField] float distance = 6.4f;
        [SerializeField] Vector3 board, stove, oven, microwave;
        /// <summary>Seen at the start: the whole kitchen.</summary>
        [SerializeField] float wholeKitchen = 11f;

        Vector3 glideFrom, glideTo;
        float distanceFrom, distanceTo, glided = 1f;

        /// <summary>Where the view was last sent.</summary>
        public Station At { get; private set; }
        public Station Next => (Station)(((int)At + 1) % 4);

        public void GoTo(Station station)
        {
            At = station;
            if (station == Station.Oven) Glide(oven, 10.5f);
            else if (station == Station.Microwave) Glide(microwave, 7.5f);
            else if (station == Station.Stove) Glide(stove, 6.0f);
            else Glide(board, 6.4f);
        }

        void Awake()
        {
            focus = Vector3.Lerp(board, stove, 0.36f);
            distance = wholeKitchen;
        }

        void Glide(Vector3 to, float away)
        {
            glideFrom = focus;
            glideTo = to;
            distanceFrom = distance;
            distanceTo = away;
            glided = 0f;
        }

        void Update()
        {
            if (glided >= 1f) return;
            glided = Mathf.Min(1f, glided + Time.unscaledDeltaTime / 0.45f);
            float eased = Mathf.SmoothStep(0f, 1f, glided);
            focus = Vector3.Lerp(glideFrom, glideTo, eased);
            distance = Mathf.Lerp(distanceFrom, distanceTo, eased);
        }

        void LateUpdate()
        {
            Quaternion view = Quaternion.Euler(tilt, turn, 0f);
            transform.SetPositionAndRotation(focus - view * Vector3.forward * distance, view);
        }

        public void Orbit(Vector2 pixels)
        {
            turn += pixels.x * 0.25f;
            tilt = Mathf.Clamp(tilt - pixels.y * 0.25f, 5f, 89f);
        }

        public void Slide(Vector2 pixels)
        {
            glided = 1f;
            float perPixel = distance * 0.7f / Screen.height;
            Vector3 forward = Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
            focus -= (transform.right * pixels.x + forward * pixels.y) * perPixel;
            focus.x = Mathf.Clamp(focus.x, -5f, 23f);
            focus.z = Mathf.Clamp(focus.z, -4f, 7f);
        }

        public void Zoom(float steps)
        {
            glided = 1f;
            distance = Mathf.Clamp(distance * Mathf.Pow(0.88f, steps), Nearest, Furthest);
        }

        public void LookAt(Vector3 point) => Glide(point, Mathf.Min(distance, 3.5f));
    }
}
