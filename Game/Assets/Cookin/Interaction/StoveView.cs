using Cookin.Rendering;
using Cookin.Simulation;
using UnityEngine;

namespace Cookin.Interaction
{
    /// <summary>Shows what is in one pot or pan: the liquid, its bubbles and its steam. It only displays; the simulation decides.</summary>
    public sealed class StoveView : MonoBehaviour
    {
        const float SteamAtFullBoil = 26f, BubblesAtFullBoil = 220f, BubblesPerGram = 900f;

        [SerializeField] Cookery cookery;
        [SerializeField] Worktop worktop;
        [SerializeField] bool isPan;
        [SerializeField] Renderer liquid, ring;
        [SerializeField] ParticleSystem bubbles, steam;
        [SerializeField] Color water, oil, cold, hot;

        MaterialPropertyBlock look;
        static readonly int Tint = Shader.PropertyToID("_BaseColor");

        /// <summary>Steam from the food here, in kg/s. The sound follows it.</summary>
        public double FoodSteam { get; private set; }

        void Awake() => look = new MaterialPropertyBlock();

        void Update()
        {
            Spot spot = isPan ? Spot.Pan : Spot.Pot;
            Vessel vessel = cookery.VesselAt(spot);
            double sunk = 0.0, foodSteam = 0.0;
            foreach (KitchenPiece piece in worktop.Pieces)
            {
                if (cookery.SpotOf(piece) != spot) continue;
                if (!isPan) sunk += piece.Reading.Volume * piece.Sunk;
                if (piece.Cooking != null) foodSteam += piece.Cooking.SteamRate;
            }
            bool running = cookery.Speed > 0;
            FoodSteam = running ? foodSteam : 0.0;

            liquid.enabled = vessel.Contents != Contents.Nothing && vessel.LiquidMass > 0.0;
            float level = Mathf.Max((float)vessel.Level(sunk) * SceneScale.UnitsPerMetre, 0.006f);
            Vector3 floor = cookery.FloorOf(spot);
            liquid.transform.position = floor + Vector3.up * level;
            Colour(liquid, vessel.Contents == Contents.Oil ? oil : water);
            Colour(ring, Color.Lerp(cold, hot, vessel.IsOn ? 0.25f + 0.75f * (float)(vessel.Power / KitchenData.BurnerPower.Value) : 0f));

            float boil = isPan ? 0f : cookery.Churn;
            bool oily = vessel.Contents == Contents.Oil;
            Emit(bubbles, running && liquid.enabled ? boil * BubblesAtFullBoil + (oily ? (float)foodSteam * 1000f * BubblesPerGram : 0f) : 0f, floor + Vector3.up * level);
            Emit(steam, running ? Mathf.Min(boil * SteamAtFullBoil + (float)foodSteam * 1000f * 60f, 60f) : 0f, floor + Vector3.up * (level + 0.1f));
        }

        void Colour(Renderer target, Color colour)
        {
            look.SetColor(Tint, colour);
            target.SetPropertyBlock(look);
        }

        static void Emit(ParticleSystem particles, float perSecond, Vector3 from)
        {
            particles.transform.position = from;
            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = Mathf.Min(perSecond, 400f);
        }
    }
}
