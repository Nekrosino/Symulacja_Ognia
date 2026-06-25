using System;

namespace FireSimulation.Telemetry
{
    [Serializable]
    public struct SimulationMetricsDTO 
    {
        public float TimeElapsed;
        public int ActiveFireCells;
        public int TotalBurnedCells;
        public float MaxTemperature;
        public float AverageTemperature;
    }
}