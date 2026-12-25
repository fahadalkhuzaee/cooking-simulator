using UnityEngine;

namespace Cookin.Interaction
{
    /// <summary>Quietly keeps a copy of the kitchen, so closing the game loses nothing.</summary>
    public sealed class Autosave : MonoBehaviour
    {
        const float Every = 120f;

        [SerializeField] Worktop worktop;
        [SerializeField] KitchenHud hud;

        float next = Every;
        bool greeted;

        public static string Path => System.IO.Path.Combine(Application.persistentDataPath, "last time.cookin");

        void Update()
        {
            if (!greeted && hud.Root != null)
            {
                greeted = true;
                hud.OpenMenu();
            }
            // Nothing done yet is not worth keeping, and must not replace what was there before.
            if (Time.unscaledTime < next || worktop.Busy || !worktop.HasWork) return;
            next = Time.unscaledTime + Every;
            worktop.Save(Path, true);
        }

        void OnApplicationQuit() => Keep();

        /// <summary>A browser does not say when its tab closes, so there the work is kept each time the person looks away.</summary>
        void OnApplicationFocus(bool looking)
        {
            if (!looking && Application.platform == RuntimePlatform.WebGLPlayer) Keep();
        }

        void Keep()
        {
            if (worktop.HasWork) worktop.Save(Path, true);
        }
    }
}
