using Cookin.Rendering;
using Cookin.Simulation;
using UnityEngine;

namespace Cookin.Interaction
{
    /// <summary>Shows how hard the oven, air fryer or steamer is heating, and the steam in it. It only displays; the simulation decides.</summary>
    public sealed class OvenView : MonoBehaviour
    {
        const float SteamAtFullBoil = 20f, PerGram = 60f;

        [SerializeField] Cookery cookery;
        [SerializeField] Worktop worktop;
        /// <summary>0 for the oven, 1 for the air fryer, 2 for the steamer.</summary>
        [SerializeField] int which;
        [SerializeField] Renderer glow, liquid;
        [SerializeField] ParticleSystem steam;
        [SerializeField] Color cold, hot;

        MaterialPropertyBlock look;
        static readonly int Tint = Shader.PropertyToID("_BaseColor");

        void Awake() => look = new MaterialPropertyBlock();

        void Update()
        {
            Spot spot = which == 0 ? Spot.Oven : which == 1 ? Spot.AirFryer : Spot.Steamer;
            Kitchen kitchen = cookery.Kitchen;
            IHeater heater = kitchen.HeaterAt(spot);
            double most = (which == 0 ? KitchenData.OvenPower : which == 1 ? KitchenData.FryerPower : KitchenData.BurnerPower).Value;
            look.SetColor(Tint, Color.Lerp(cold, hot, heater.IsOn ? 0.25f + 0.75f * (float)(heater.Power / most) : 0f));
            glow.SetPropertyBlock(look);

            double given = 0.0;
            foreach (KitchenPiece piece in worktop.Pieces)
                if (piece.Cooking != null && cookery.SpotOf(piece) == spot) given += piece.Cooking.SteamRate;
            float perSecond = Mathf.Max((float)given * 1000f * PerGram, 0f);
            if (liquid)
            {
                Vessel water = kitchen.Steamer.Water;
                liquid.enabled = water.LiquidMass > 0.0;
                liquid.transform.position = SceneScale.ToScene(water.Floor) + Vector3.up * ((float)water.Level() * SceneScale.UnitsPerMetre);
                perSecond += Cookery.ChurnOf(water) * SteamAtFullBoil;
            }
            ParticleSystem.EmissionModule emission = steam.emission;
            emission.rateOverTime = cookery.Speed > 0 ? Mathf.Min(perSecond, 60f) : 0f;
        }
    }
}
