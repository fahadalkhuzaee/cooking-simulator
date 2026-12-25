using System;
using Cookin.Simulation;
using UnityEngine.UIElements;

namespace Cookin.Interaction
{
    /// <summary>The knobs of the oven, the air fryer or the steamer.</summary>
    public sealed class OvenPanel
    {
        readonly Cookery cookery;
        readonly Spot spot;
        readonly Button power, extra;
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
            heat = root.Q<Slider>("heat");
            heat.focusable = false;
            Update();
            power.clicked += () => Order(() => Heater.Set(!Heater.IsOn, Heater.Target));
            if (extra != null) extra.clicked += () => Order(UseExtra);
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

        public void Update()
        {
            IHeater heater = Heater;
            HotBox box = cookery.Kitchen.BoxAt(spot);
            Steamer steamer = box == null ? cookery.Kitchen.Steamer : null;
            string doing = steamer != null && steamer.Water.LiquidMass <= 0.0 ? ", out of water" : steamer != null && steamer.Water.IsBoiling ? ", boiling" : !heater.IsOn ? "" : heater.Temperature < heater.Target - 3.0 ? ", heating up" : ", ready";
            double steam = box?.Steam ?? steamer.Steam;
            string air = $"{100.0 * steam:F0}% steam";
            if (spot == Spot.AirFryer && box.Drop > 3.0) air += $", {box.AirAt(1.0):F0} °C under the food";
            if (steamer != null) air = $"{steamer.Water.LiquidMass / steamer.Water.LiquidDensity * 1000.0:F1} l water, {air} above it";
            if (steamer == null && box.Drop <= 3.0) air += " in the air";
            state.text = $"{heater.Name}   {heater.Temperature:F0} °C{doing}\n{air}";
            power.text = heater.IsOn ? "On" : "Off";
            power.EnableInClassList("chosen", heater.IsOn);
            if (extra != null) extra.text = steamer != null ? "Fresh, cold water" : box.FanOn ? "Fan is on" : "Fan is off";
            if (extra != null && box != null) extra.EnableInClassList("chosen", box.FanOn);
            updating = true;
            heat.lowValue = 40f;
            heat.highValue = (float)heater.HighestTarget;
            heat.SetValueWithoutNotify((float)heater.Target);
            heat.label = $"{heater.Target:F0} °C";
            updating = false;
        }
    }
}
