using Cookin.Rendering;
using Cookin.Simulation;
using UnityEngine;

namespace Cookin.Interaction
{
    /// <summary>Shows how hard the oven, air fryer, steamer, microwave or warm bath is heating, and the steam in it. It only displays; the simulation decides.</summary>
    public sealed class OvenView : MonoBehaviour
    {
        const float SteamAtFullBoil = 20f, PerGram = 60f;

        [SerializeField] Cookery cookery;
        [SerializeField] Worktop worktop;
        /// <summary>0 for the oven, 1 for the air fryer, 2 for the steamer, 3 for the microwave, 4 for the warm bath.</summary>
        [SerializeField] int which;
        /// <summary>The lid shows only while it is locked.</summary>
        [SerializeField] Renderer glow, liquid, lid;
        [SerializeField] ParticleSystem steam;
        [SerializeField] Color cold, hot;

        static readonly Spot[] Spots = { Spot.Oven, Spot.AirFryer, Spot.Steamer, Spot.Microwave, Spot.Bath };
        MaterialPropertyBlock look;
        static readonly int Tint = Shader.PropertyToID("_BaseColor");

        void Awake() => look = new MaterialPropertyBlock();

        void Update()
        {
            Spot spot = Spots[which];
            Kitchen kitchen = cookery.Kitchen;
            IHeater heater = kitchen.HeaterAt(spot);
            double most = (which == 0 ? KitchenData.OvenPower : which == 1 ? KitchenData.FryerPower : which == 3 ? KitchenData.MicrowavePower : KitchenData.BurnerPower).Value;
            look.SetColor(Tint, Color.Lerp(cold, hot, heater.IsOn ? 0.25f + 0.75f * (float)(heater.Power / most) : 0f));
            glow.SetPropertyBlock(look);

            double given = 0.0;
            foreach (KitchenPiece piece in worktop.Pieces)
                if (piece.Cooking != null && cookery.SpotOf(piece) == spot) given += piece.Count * piece.Cooking.SteamRate;
            float perSecond = Mathf.Max((float)given * 1000f * PerGram, 0f);
            if (liquid)
            {
                Vessel water = which == 4 ? kitchen.Bath : kitchen.Steamer.Water;
                liquid.enabled = water.LiquidMass > 0.0;
                liquid.transform.position = SceneScale.ToScene(water.Floor) + Vector3.up * ((float)water.Level() * SceneScale.UnitsPerMetre);
                perSecond += Cookery.ChurnOf(water) * SteamAtFullBoil;
            }
            if (lid) lid.enabled = !kitchen.Steamer.CanOpen;
            ParticleSystem.EmissionModule emission = steam.emission;
            emission.rateOverTime = cookery.Speed > 0 ? Mathf.Min(perSecond, 60f) : 0f;
        }
    }
}
