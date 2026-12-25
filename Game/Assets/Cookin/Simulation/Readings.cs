namespace Cookin.Simulation
{
    /// <summary>The state of the food at one spot.</summary>
    public readonly struct CellReading
    {
        /// <summary>Temperature in C. Water is the share left of what was there when raw. Browning is darkening of the surface: lightness falls as exp(-browning).</summary>
        public readonly double Temperature, Water, Starch, Firmness, Browning;

        public CellReading(double temperature, double water, double starch, double firmness, double browning)
        {
            Temperature = temperature;
            Water = water;
            Starch = starch;
            Firmness = firmness;
            Browning = browning;
        }
    }

    /// <summary>A whole piece at a glance.</summary>
    public readonly struct PieceReading
    {
        /// <summary>In kg.</summary>
        public readonly double Mass, RawMass, Oil;
        /// <summary>As it is now, in m3.</summary>
        public readonly double Volume;
        /// <summary>In C.</summary>
        public readonly double Mean, Coldest, Hottest;
        public readonly Double3 ColdestPoint;
        /// <summary>Averages over the volume, 0 to 1. Firmest is the hardest spot anywhere inside.</summary>
        public readonly double Starch, Firmness, Firmest;
        /// <summary>Average over the outside.</summary>
        public readonly double Browning;

        /// <summary>Water that has left as steam. Oil taken up does not hide it.</summary>
        public double SteamLost => RawMass + Oil - Mass;

        public PieceReading(double mass, double rawMass, double mean, double coldest, double hottest, Double3 coldestPoint,
            double starch, double firmness, double firmest, double browning, double oil, double volume)
        {
            Oil = oil;
            Volume = volume;
            Mass = mass;
            RawMass = rawMass;
            Mean = mean;
            Coldest = coldest;
            Hottest = hottest;
            ColdestPoint = coldestPoint;
            Starch = starch;
            Firmness = firmness;
            Firmest = firmest;
            Browning = browning;
        }

        public PieceReading WithMoreOil(double more) =>
            new PieceReading(Mass + more, RawMass, Mean, Coldest, Hottest, ColdestPoint, Starch, Firmness, Firmest, Browning, Oil + more, Volume);

        /// <summary>A piece that cooking has not touched.</summary>
        public static PieceReading Untouched(FoodPiece piece)
        {
            Condition condition = piece.Condition;
            double t = piece.MeanTemperature;
            return new PieceReading(piece.Mass, piece.RawMass, t, t, t, piece.CentreOfMass, condition.Starch[0], condition.Firmness[0], condition.Firmness[0], condition.Browning[0], 0.0, piece.Volume);
        }
    }
}
