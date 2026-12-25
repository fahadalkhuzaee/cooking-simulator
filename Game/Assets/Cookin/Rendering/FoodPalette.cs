using Cookin.Simulation;
using UnityEngine;

namespace Cookin.Rendering
{
    /// <summary>What the colour of the food shows.</summary>
    public enum FoodView
    {
        Food,
        Temperature,
        Water,
        Softness,
        Browning
    }

    /// <summary>Sets what the food shader shows, and gives the same colours to the legend. Matches FoodLook.hlsl.</summary>
    public static class FoodPalette
    {
        static readonly int View = Shader.PropertyToID("_FoodView"), HeatRange = Shader.PropertyToID("_HeatRange");

        public static void Show(FoodView view, float coldest, float hottest)
        {
            Shader.SetGlobalFloat(View, (float)view);
            Shader.SetGlobalVector(HeatRange, new Vector4(coldest, hottest));
        }

        public static Vector4 Pack(CellReading state) =>
            new Vector4((float)state.Temperature, (float)state.Water, (float)state.Firmness, (float)state.Browning);

        /// <summary>Colour at a share of the way along a view's scale.</summary>
        public static Color Legend(FoodView view, float t)
        {
            switch (view)
            {
                case FoodView.Temperature: return Heat(t);
                case FoodView.Water: return Color.Lerp(new Color(0.96f, 0.93f, 0.86f), new Color(0.03f, 0.29f, 0.56f), t);
                case FoodView.Softness: return Color.Lerp(new Color(0.95f, 0.94f, 0.88f), new Color(0.05f, 0.38f, 0.27f), t);
                default: return Brown((float)Doneness.Burnt * t);
            }
        }

        static Color Heat(float t)
        {
            var c = new[]
            {
                new Vector3(0.000219f, 0.001651f, -0.019481f), new Vector3(0.106513f, 0.563956f, 3.932712f),
                new Vector3(11.602493f, -3.972854f, -15.942394f), new Vector3(-41.703996f, 17.436399f, 44.354145f),
                new Vector3(77.162936f, -33.402359f, -81.807309f), new Vector3(-71.319428f, 32.626064f, 73.209520f),
                new Vector3(25.131126f, -12.242669f, -23.070325f)
            };
            Vector3 sum = c[6];
            for (int i = 5; i >= 0; i--) sum = sum * t + c[i];
            return new Color(Mathf.Clamp01(sum.x), Mathf.Clamp01(sum.y), Mathf.Clamp01(sum.z));
        }

        static readonly float[] DarkeningAt = { 0f, 0.149f, 0.270f, 0.351f, 0.859f, 1.453f };
        static readonly Vector3[] ShareOfPale =
        {
            Vector3.one, new Vector3(0.779f, 0.668f, 0.481f), new Vector3(0.629f, 0.481f, 0.371f),
            new Vector3(0.520f, 0.397f, 0.323f), new Vector3(0.166f, 0.134f, 0.173f), new Vector3(0.0585f, 0.0465f, 0.0704f)
        };

        static Color Brown(float darkening)
        {
            Color pale = new Color(0.97f, 0.94f, 0.84f).linear;
            Vector3 share = ShareOfPale[ShareOfPale.Length - 1];
            for (int i = 1; i < DarkeningAt.Length; i++)
            {
                if (darkening >= DarkeningAt[i]) continue;
                share = Vector3.Lerp(ShareOfPale[i - 1], ShareOfPale[i], Mathf.InverseLerp(DarkeningAt[i - 1], DarkeningAt[i], darkening));
                break;
            }
            return new Color(pale.r * share.x, pale.g * share.y, pale.b * share.z).gamma;
        }
    }
}
