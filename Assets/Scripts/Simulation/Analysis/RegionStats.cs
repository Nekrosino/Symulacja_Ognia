using System;

namespace FireSimulation.Analysis
{
    /// <summary>
    /// Per-region burn statistics for one cell of the spatial summary grid:
    /// how many cells burned and the peak temperature within each map region.
    /// </summary>
    [Serializable]
    public struct RegionStats
    {
        public int RegionX;          // region column index
        public int RegionY;          // region row index
        public int TotalCells;
        public int BurnedCells;
        public float BurnedFraction; // 0..1
        public float PeakTemperature;
    }
}
