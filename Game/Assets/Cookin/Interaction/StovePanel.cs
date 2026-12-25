using Cookin.Simulation;
using UnityEngine.UIElements;

namespace Cookin.Interaction
{
    /// <summary>The knobs of one pot or pan.</summary>
    public sealed class StovePanel
    {
        readonly Cookery cookery;
        readonly Spot spot;
        readonly Button power, contents, refill;
        readonly Label state;
        readonly Slider heat;
        /// <summary>A slider also reports a change when its range moves. Only the player may change the heat.</summary>
        bool updating;

        public StovePanel(VisualElement root, Cookery cookery, Spot spot)
        {
            this.cookery = cookery;
            this.spot = spot;
            state = root.Q<Label>("state");
            power = root.Q<Button>("power");
            contents = root.Q<Button>("contents");
            refill = root.Q<Button>("refill");
            heat = root.Q<Slider>("heat");
            heat.focusable = false;
            Update();
            power.clicked += () => Order(v => v.Set(!v.IsOn, v.Target));
            contents.clicked += () => Order(v => v.Fill(Next(v.Contents), KitchenData.RoomTemperature.Value));
            refill.clicked += () => Order(v => v.Fill(v.Contents, KitchenData.RoomTemperature.Value));
            heat.RegisterValueChangedCallback(change =>
            {
                if (!updating) Order(v => v.Set(v.IsOn, change.newValue));
            });
        }

        void Order(System.Action<Vessel> change) => cookery.Order(() => change(cookery.VesselAt(spot)));

        Contents Next(Contents now)
        {
            if (spot == Spot.Pan) return now == Contents.Oil ? Contents.Nothing : Contents.Oil;
            return now == Contents.Water ? Contents.Oil : Contents.Water;
        }

        public void Update()
        {
            Vessel vessel = cookery.VesselAt(spot);
            string what = vessel.Contents == Contents.Nothing ? "dry" : vessel.Contents == Contents.Water ? $"{vessel.LiquidMass / vessel.LiquidDensity * 1000.0:F1} l water"
                : spot == Spot.Pan ? "a little oil" : $"{vessel.LiquidMass / vessel.LiquidDensity * 1000.0:F1} l oil";
            string doing = vessel.IsSmoking ? ", smoking" : vessel.IsBoiling ? ", boiling" : !vessel.IsOn ? "" : vessel.Temperature < vessel.Target - 3.0 ? ", heating up" : ", ready";
            state.text = $"{vessel.Name}   {vessel.Temperature:F0} °C{doing}\n{what}";
            power.text = vessel.IsOn ? "On" : "Off";
            power.EnableInClassList("chosen", vessel.IsOn);
            contents.text = spot == Spot.Pan ? (vessel.Contents == Contents.Oil ? "No oil" : "Add oil") : (vessel.Contents == Contents.Water ? "Use oil" : "Use water");
            refill.text = spot == Spot.Pan ? "Cool pan" : "Fresh, cold";
            updating = true;
            heat.lowValue = 40f;
            heat.highValue = (float)vessel.HighestTarget;
            heat.SetValueWithoutNotify((float)vessel.Target);
            heat.label = $"{vessel.Target:F0} °C";
            updating = false;
        }
    }
}
