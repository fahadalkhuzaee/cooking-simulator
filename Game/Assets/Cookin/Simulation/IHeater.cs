namespace Cookin.Simulation
{
    /// <summary>Something with a switch and a temperature to choose: a ring, an oven or an air fryer.</summary>
    public interface IHeater
    {
        string Name { get; }
        /// <summary>How hot it is now, chosen, and at most, in C.</summary>
        double Temperature { get; }
        double Target { get; }
        double HighestTarget { get; }
        bool IsOn { get; }
        /// <summary>What it is giving right now, in W.</summary>
        double Power { get; }
        void Set(bool on, double target);
    }
}
