namespace Cookin.Simulation
{
    public enum DataStatus
    {
        Measured,
        Literature,
        Estimated
    }

    /// <summary>A physical number that cannot be separated from where it came from. SI units.</summary>
    public readonly struct PhysicalValue
    {
        public double Value { get; }
        public string Unit { get; }
        public string Source { get; }
        public string Conditions { get; }
        public DataStatus Status { get; }

        public PhysicalValue(double value, string unit, string source, string conditions, DataStatus status)
        {
            Value = value;
            Unit = unit;
            Source = source;
            Conditions = conditions;
            Status = status;
        }
    }
}
