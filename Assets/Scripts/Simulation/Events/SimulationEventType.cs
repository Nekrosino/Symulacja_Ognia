namespace FireSimulation.Events
{
    /// <summary>
    /// Categories of significant simulation events recorded by <see cref="SimulationEventLog"/>.
    /// </summary>
    public enum SimulationEventType
    {
        /// <summary>First cell ignites in the run.</summary>
        FirstIgnition,
        /// <summary>One or more cells transitioned NORMAL → BURNING this tick.</summary>
        Ignition,
        /// <summary>One or more cells transitioned BURNING → BURNING_CROWN this tick.</summary>
        CrownTransition,
        /// <summary>One or more cells transitioned BURNING → BURNED_OUT this tick.</summary>
        BurnedOut,
        /// <summary>Active fire-cell count reached a new maximum (fire peak).</summary>
        PeakIntensity,
        /// <summary>Active fire fell to zero after having burned — fire is out.</summary>
        Extinguished,
        /// <summary>A stochastic weather event started or ended.</summary>
        WeatherEvent,
        /// <summary>Run terminated (manual stop or no remaining fuel/fire).</summary>
        SimulationEnd
    }
}
