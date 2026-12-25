using System;
using Cookin.Simulation;
using UnityEngine;

namespace Cookin.Interaction
{
    /// <summary>
    /// Makes every sound from numbers instead of recordings. Sizzling follows the steam really leaving the food,
    /// and bubbling follows the steam really leaving the pot, so the ear hears what the simulation is doing.
    /// </summary>
    [RequireComponent(typeof(AudioListener))]
    public sealed class KitchenSound : MonoBehaviour
    {
        const string VolumeKey = "volume";

        [SerializeField] Worktop worktop;
        [SerializeField] Cookery cookery;
        [SerializeField] StoveView pot, pan;

        // Written by the game, read by the audio thread. Single floats are always read whole.
        volatile float sizzle, boil, fan, volume;
        volatile int knocks, cuts, bells;
        volatile float knockStrength;

        float rate = 48000f;
        float sizzleNow, boilNow, fanNow, crackle, low1, low2, high, bubble, bubbleTone, bubblePhase, knockLevel, knockPhase, cutLevel, bellLevel;
        double bellTime;
        int knocksHeard, cutsHeard, bellsHeard;
        uint noise = 2463534242;

        public float Volume
        {
            get => volume;
            set
            {
                volume = value;
                PlayerPrefs.SetFloat(VolumeKey, value);
            }
        }

        void Awake()
        {
            volume = PlayerPrefs.GetFloat(VolumeKey, 0.6f);
            rate = AudioSettings.outputSampleRate;
        }

        void OnEnable()
        {
            worktop.Worked += OnWorked;
            cookery.Rang += OnRang;
        }

        void OnDisable()
        {
            worktop.Worked -= OnWorked;
            cookery.Rang -= OnRang;
        }

        void OnWorked(bool carving) => cuts++;
        void OnRang(string why) => bells++;

        void Update()
        {
            // 0.05 g of steam a second is a lively pan. Loudness follows the square root, as hearing does.
            double food = pan.FoodSteam + (cookery.Kitchen.Pot.Contents == Contents.Oil ? pot.FoodSteam : 0.0);
            sizzle = Mathf.Clamp01(Mathf.Sqrt((float)(food * 1000.0 / 0.05)) * 0.5f);
            Kitchen kitchen = cookery.Kitchen;
            boil = cookery.Speed > 0 ? Mathf.Max(cookery.Churn, 0.6f * Cookery.ChurnOf(kitchen.Steamer.Water)) : 0f;
            fan = cookery.Speed == 0 ? 0f : kitchen.AirFryer.IsOn ? 1f : kitchen.Microwave.IsOn ? 0.5f : kitchen.Oven.IsOn && kitchen.Oven.FanOn ? 0.4f : 0f;
            foreach (KitchenPiece piece in worktop.Pieces)
            {
                if (piece.Knock > 0.15f)
                {
                    knockStrength = Mathf.Clamp01(piece.Knock * Mathf.Pow((float)piece.Food.Mass / 0.1f, 0.3f));
                    knocks++;
                }
                piece.Knock = 0f;
            }
        }

        float Noise()
        {
            noise ^= noise << 13;
            noise ^= noise >> 17;
            noise ^= noise << 5;
            return noise * (2f / uint.MaxValue) - 1f;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (knocksHeard != knocks) (knocksHeard, knockLevel, knockPhase) = (knocks, knockStrength, 0f);
            if (cutsHeard != cuts) (cutsHeard, cutLevel) = (cuts, 1f);
            if (bellsHeard != bells) (bellsHeard, bellLevel, bellTime) = (bells, 1f, 0.0);
            for (int i = 0; i < data.Length; i += channels)
            {
                sizzleNow += (sizzle - sizzleNow) * 0.0002f;
                boilNow += (boil - boilNow) * 0.0002f;
                fanNow += (fan - fanNow) * 0.0001f;
                float white = Noise();
                high += (white - high) * 0.35f;
                float hiss = white - high;
                if (Noise() > 0.9992f - 0.0010f * sizzleNow) crackle = 1f;
                crackle *= 0.992f;
                float sound = sizzleNow * hiss * (0.10f + 0.35f * crackle);

                low1 += (white - low1) * 0.03f;
                low2 += (low1 - low2) * 0.03f;
                if (bubble < 0.02f && Noise() > 0.998f)
                {
                    bubble = 0.4f + 0.6f * Mathf.Abs(Noise());
                    bubbleTone = 180f + 260f * Mathf.Abs(Noise());
                }
                bubble *= 0.9990f;
                bubbleTone *= 1.00004f;
                bubblePhase += bubbleTone / rate;
                if (bubblePhase > 1f) bubblePhase -= 1f;
                sound += 0.5f * fanNow * low2;
                sound += boilNow * (1.1f * low2 + 0.10f * bubble * Mathf.Sin(2f * Mathf.PI * bubblePhase));

                knockLevel *= 0.9985f;
                knockPhase += 130f / rate;
                sound += 0.30f * knockLevel * Mathf.Sin(2f * Mathf.PI * knockPhase) + 0.5f * knockLevel * low1;
                cutLevel *= 0.9992f;
                sound += 0.10f * cutLevel * (white - low1) * (0.4f + 0.6f * cutLevel);

                if (bellLevel > 0.001f)
                {
                    bellTime += 1.0 / rate;
                    bellLevel *= 0.99997f;
                    sound += bellLevel * 0.10f * (float)(Math.Sin(2.0 * Math.PI * 1046.5 * bellTime) + 0.5 * Math.Sin(2.0 * Math.PI * 2637.0 * bellTime));
                }

                sound *= volume;
                for (int c = 0; c < channels; c++) data[i + c] += sound;
            }
        }
    }
}
