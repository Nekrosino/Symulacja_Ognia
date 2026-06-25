namespace FireSimulation.Systems
{
    /// <summary>
    /// Static fuel bed properties used by the Rothermel (1972) rate-of-spread model.
    /// All values in SI units. Stored per BiomeSettings; moisture comes from live CellState.
    /// Reference: Rothermel (1972) USDA Forest Service Research Paper INT-115.
    /// </summary>
    [System.Serializable]
    public struct FuelParameters
    {
        public string Name;

        /// <summary>Ovendry fuel load w₀ (kg/m²)</summary>
        public float OvendryFuelLoad;

        /// <summary>Fuel bed depth δ (m)</summary>
        public float FuelBedDepth;

        /// <summary>Surface-area-to-volume ratio σ (m⁻¹)</summary>
        public float SurfaceAreaToVolume;

        /// <summary>Net heat content h (kJ/kg). Dry vegetation ≈ 18,600.</summary>
        public float HeatContent;

        /// <summary>Extinction moisture M_x (fraction). Above this, fire will not spread.</summary>
        public float ExtinctionMoisture;

        /// <summary>Total mineral content S_T (fraction). Anderson default: 0.0555</summary>
        public float TotalMineralContent;

        /// <summary>Effective mineral content S_e (fraction). Anderson default: 0.010</summary>
        public float EffectiveMineralContent;

        /// <summary>Ovendry particle density ρ_p (kg/m³). Wood ≈ 513.</summary>
        public float ParticleDensity;

        public static FuelParameters WithDefaults(
            string name,
            float ovendryFuelLoad,
            float fuelBedDepth,
            float surfaceAreaToVolume,
            float heatContent,
            float extinctionMoisture) => new FuelParameters
        {
            Name                    = name,
            OvendryFuelLoad         = ovendryFuelLoad,
            FuelBedDepth            = fuelBedDepth,
            SurfaceAreaToVolume     = surfaceAreaToVolume,
            HeatContent             = heatContent,
            ExtinctionMoisture      = extinctionMoisture,
            TotalMineralContent     = 0.0555f,
            EffectiveMineralContent = 0.010f,
            ParticleDensity         = 513f,
        };
    }
}
