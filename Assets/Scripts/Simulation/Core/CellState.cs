namespace FireSimulation.Core
{
    /// <summary>
    /// Represents the physical state of one square meter of terrain.
    /// Must remain a struct to guarantee contiguous memory allocation in the simulation grid.
    /// </summary>
    public struct CellState 
    {
        public float Temperature;   // Current temperature
        public float FuelAmount;    // Amount of available biomass to burn
        public float Moisture;      // Moisture level (from 0.0 to 1.0)
        public float Height;        //Elevation of this cell in meters
        public byte State;          // 0 = Normal, 1 = Burning, 2 = Burned Out
    }
}