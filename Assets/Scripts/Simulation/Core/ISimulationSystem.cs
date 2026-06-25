namespace FireSimulation.Core
{
    /// <summary>
    /// Observer interface for systems that react to each simulation tick.
    /// Register with SimulationTickManager.RegisterSystem().
    /// Backward-compatible: existing OnTickCompleted event subscribers are unaffected.
    /// </summary>
    public interface ISimulationSystem
    {
        /// <summary>Called immediately after each tick completes, before the next frame.</summary>
        void OnSimulationTick(int tick, SimulationGrid grid);

        /// <summary>Called when the simulation is reset to its initial state.</summary>
        void OnSimulationReset();
    }
}
