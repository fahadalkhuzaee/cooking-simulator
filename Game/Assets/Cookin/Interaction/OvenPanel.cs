using System;
using Cookin.Simulation;
using UnityEngine.UIElements;

namespace Cookin.Interaction
{
    /// <summary>The knobs of the oven, the air fryer, the steamer, the microwave or the warm bath.</summary>
    public sealed class OvenPanel
    {
        readonly Cookery cookery;
        readonly Spot spot;
        readonly Button power, extra, second;
        readonly Label state;
        readonly Slider heat;
        /// <summary>A slider also reports a change when its range moves. Only the player may change the heat.</summary>
        bool updating;

        IHeater Heater => cookery.Kitchen.HeaterAt(spot);

        public OvenPanel(VisualElement root, Cookery cookery, Spot spot)
        {
            this.cookery = cookery;
            this.spot = spot;
            state = root.Q<Label>("state");
            power = root.Q<Button>("power");
            extra = root.Q<Button>("extra");
            second = root.Q<Button>("second");
            heat = root.Q<Slider>("heat");
            heat.focusable = false;
            Update();
            power.clicked += () => Order(() => Heater.Set(!Heater.IsOn, Heater.Target));
            if (extra != null) extra.clicked += () => Order(UseExtra);
            if (second != null) second.clicked += () => Order(UseSecond);
            heat.RegisterValueChangedCallback(change =>
            {
                if (!updating) Order(() => Heater.Set(Heater.IsOn, change.newValue));
            });
        }

        void Order(Action change) => cookery.Order(change);

        void UseExtra()
        {
            Kitchen kitchen = cookery.Kitchen;
            if (spot == Spot.Oven) kitchen.Oven.SetFan(!kitchen.Oven.FanOn);
            else kitchen.Steamer.Water.Fill(Contents.Water, KitchenData.RoomTemperature.Value);
        }

        void UseSecond()
        {
            Kitchen kitchen = cookery.Kitchen;
            if (spot == Spot.Oven) kitchen.Oven.SetGrill(!kitchen.Oven.GrillOn);
            else kitchen.Steamer.Lock(!kitchen.Steamer.LidLocked);
        }

        public void Update()
        {
            IHeater heater = Heater;
            state.text = Describe();
            power.text = heater.IsOn ? "On" : "Off";
            power.EnableInClassList("chosen", heater.IsOn);
            Kitchen kitchen = cookery.Kitchen;
            if (spot == Spot.Oven)
            {
                Label(extra, kitchen.Oven.FanOn ? "Fan is on" : "Fan is off", kitchen.Oven.FanOn);
                Label(second, kitchen.Oven.GrillOn ? "Grill is on" : "Grill is off", kitchen.Oven.GrillOn);
            }
            else if (spot == Spot.Steamer)
            {
                Steamer steamer = kitchen.Steamer;
                Label(extra, "Fresh water", false);
                extra.SetEnabled(steamer.CanOpen);
                Label(second, steamer.LidLocked ? "Let steam out" : steamer.CanOpen ? "Lock the lid" : "Letting it out", steamer.LidLocked);
            }
            updating = true;
            bool waves = spot == Spot.Microwave;
            heat.lowValue = waves ? 100f : 40f;
            heat.highValue = (float)heater.HighestTarget;
            heat.SetValueWithoutNotify((float)heater.Target);
            heat.label = waves ? $"{heater.Target:F0} W" : $"{heater.Target:F0} °C";
            updating = false;
        }

        static void Label(Button button, string text, bool chosen)
        {
            button.text = text;
            button.EnableInClassList("chosen", chosen);
        }

        string Describe()
        {
            Kitchen kitchen = cookery.Kitchen;
            IHeater heater = Heater;
            string warming = !heater.IsOn ? "" : heater.Temperature < heater.Target - 3.0 ? ", heating up" : ", ready", name = $"{heater.Name}   {heater.Temperature:F0} °C";
            switch (spot)
            {
                case Spot.Microwave:
                    return $"{heater.Name}{(heater.IsOn ? "   running" : "")}\n{(heater.Power > 0.0 ? $"The food takes in {heater.Power:F0} W" : heater.IsOn ? "Nothing inside to heat" : "Heats the inside of the food")}";
                case Spot.Bath:
                    return $"{name}{warming}\nFood goes in sealed in a bag";
                case Spot.Steamer:
                    Steamer steamer = kitchen.Steamer;
                    string doing = steamer.Water.LiquidMass <= 0.0 ? ", out of water" : steamer.Water.IsBoiling ? ", boiling" : warming;
                    string litres = $"{steamer.Water.LiquidMass / steamer.Water.LiquidDensity * 1000.0:F1} l water, ";
                    return $"{name}{doing}\n{litres}{(steamer.CanOpen ? $"{100.0 * steamer.Steam:F0}% steam above it" : $"pressure {steamer.Pressure / Water.NormalPressure:F1} × normal")}";
                default:
                    HotBox box = kitchen.BoxAt(spot);
                    if (box.GrillOn && box.IsOn) warming = ", grilling from above";
                    return $"{name}{warming}\n{100.0 * box.Steam:F0}% steam{(spot == Spot.AirFryer && box.Drop > 3.0 ? $", {box.AirAt(1.0):F0} °C under the food" : " in the air")}";
            }
        }
    }
}
