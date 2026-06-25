namespace FireSimulation.Systems
{
    /// <summary>
    /// NFFL (National Forest Fire Laboratory) 13 standard fuel models.
    /// Source: Anderson, H.E. (1982). GTR INT-122. All values in SI units.
    /// Original customary values converted: 1 lb/ft²=4.882 kg/m², 1 ft=0.305 m,
    /// 1 ft⁻¹=3.281 m⁻¹, 1 BTU/lb=2.326 kJ/kg.
    /// </summary>
    public static class NfflFuelModels
    {
        // ── Grass ─────────────────────────────────────────────────────────────
        /// <summary>Short Grass (1 ft). Open grassland. Fast, low-intensity surface fire.</summary>
        public static readonly FuelParameters Model1 = FuelParameters.WithDefaults(
            "NFFL-1: Short Grass",
            ovendryFuelLoad:     0.166f,   // 0.034 lb/ft²
            fuelBedDepth:        0.305f,   // 1.0 ft
            surfaceAreaToVolume: 11481.5f, // 3500 ft⁻¹
            heatContent:         18608f,   // 8000 BTU/lb
            extinctionMoisture:  0.12f);

        /// <summary>Timber Grass and Understory. Mixed grassland-forest interface.</summary>
        public static readonly FuelParameters Model2 = FuelParameters.WithDefaults(
            "NFFL-2: Timber Grass and Understory",
            ovendryFuelLoad:     0.449f,   // 0.092 lb/ft²
            fuelBedDepth:        0.305f,
            surfaceAreaToVolume: 9843f,    // 3000 ft⁻¹
            heatContent:         18608f,
            extinctionMoisture:  0.15f);

        /// <summary>Tall Grass (2.5 ft). Prairie, marshland. Very fast spread.</summary>
        public static readonly FuelParameters Model3 = FuelParameters.WithDefaults(
            "NFFL-3: Tall Grass",
            ovendryFuelLoad:     0.674f,   // 0.138 lb/ft²
            fuelBedDepth:        0.762f,   // 2.5 ft
            surfaceAreaToVolume: 4921.5f,  // 1500 ft⁻¹
            heatContent:         18608f,
            extinctionMoisture:  0.25f);

        // ── Shrub / Chaparral ─────────────────────────────────────────────────
        /// <summary>Chaparral (6 ft). Dense California chaparral. High intensity.</summary>
        public static readonly FuelParameters Model4 = FuelParameters.WithDefaults(
            "NFFL-4: Chaparral",
            ovendryFuelLoad:     1.123f,   // 0.230 lb/ft²
            fuelBedDepth:        1.829f,   // 6.0 ft
            surfaceAreaToVolume: 6562f,    // 2000 ft⁻¹
            heatContent:         18608f,
            extinctionMoisture:  0.20f);

        /// <summary>Brush (2 ft). Young shrub fields. Moderate intensity.</summary>
        public static readonly FuelParameters Model5 = FuelParameters.WithDefaults(
            "NFFL-5: Brush",
            ovendryFuelLoad:     0.225f,   // 0.046 lb/ft²
            fuelBedDepth:        0.610f,   // 2.0 ft
            surfaceAreaToVolume: 8202f,    // 2500 ft⁻¹
            heatContent:         18608f,
            extinctionMoisture:  0.20f);

        /// <summary>Dormant Brush / Hardwood Slash. Dead shrubs and debris.</summary>
        public static readonly FuelParameters Model6 = FuelParameters.WithDefaults(
            "NFFL-6: Dormant Brush",
            ovendryFuelLoad:     0.547f,   // 0.112 lb/ft²
            fuelBedDepth:        0.762f,
            surfaceAreaToVolume: 5741f,    // 1750 ft⁻¹
            heatContent:         18608f,
            extinctionMoisture:  0.25f);

        /// <summary>Southern Rough (2.5 ft). Palmetto-gallberry understory.</summary>
        public static readonly FuelParameters Model7 = FuelParameters.WithDefaults(
            "NFFL-7: Southern Rough",
            ovendryFuelLoad:     0.898f,   // 0.184 lb/ft²
            fuelBedDepth:        0.762f,
            surfaceAreaToVolume: 5741f,
            heatContent:         18608f,
            extinctionMoisture:  0.40f);

        // ── Timber ────────────────────────────────────────────────────────────
        /// <summary>Closed Timber Litter (0.2 ft). Conifer forest floor. Slow, creeping.</summary>
        public static readonly FuelParameters Model8 = FuelParameters.WithDefaults(
            "NFFL-8: Closed Timber Litter",
            ovendryFuelLoad:     0.337f,   // 0.069 lb/ft²
            fuelBedDepth:        0.061f,   // 0.2 ft
            surfaceAreaToVolume: 6562f,
            heatContent:         18608f,
            extinctionMoisture:  0.30f);

        /// <summary>Hardwood Litter (0.2 ft). Deciduous forest floor. Moderate.</summary>
        public static readonly FuelParameters Model9 = FuelParameters.WithDefaults(
            "NFFL-9: Hardwood Litter",
            ovendryFuelLoad:     0.654f,   // 0.134 lb/ft²
            fuelBedDepth:        0.061f,
            surfaceAreaToVolume: 8202f,
            heatContent:         18608f,
            extinctionMoisture:  0.25f);

        /// <summary>Timber Litter and Understory (1 ft). Mixed conifer with shrub layer.</summary>
        public static readonly FuelParameters Model10 = FuelParameters.WithDefaults(
            "NFFL-10: Timber Litter and Understory",
            ovendryFuelLoad:     0.674f,
            fuelBedDepth:        0.305f,
            surfaceAreaToVolume: 6562f,
            heatContent:         18608f,
            extinctionMoisture:  0.25f);

        // ── Slash ─────────────────────────────────────────────────────────────
        /// <summary>Light Slash (1 ft). Light logging residue.</summary>
        public static readonly FuelParameters Model11 = FuelParameters.WithDefaults(
            "NFFL-11: Light Slash",
            ovendryFuelLoad:     0.337f,
            fuelBedDepth:        0.305f,
            surfaceAreaToVolume: 4921.5f,
            heatContent:         18608f,
            extinctionMoisture:  0.15f);

        /// <summary>Medium Slash (2.3 ft). Medium logging residue.</summary>
        public static readonly FuelParameters Model12 = FuelParameters.WithDefaults(
            "NFFL-12: Medium Slash",
            ovendryFuelLoad:     0.898f,
            fuelBedDepth:        0.701f,
            surfaceAreaToVolume: 4921.5f,
            heatContent:         18608f,
            extinctionMoisture:  0.20f);

        /// <summary>Heavy Slash (3 ft). Heavy logging residue. Very high intensity.</summary>
        public static readonly FuelParameters Model13 = FuelParameters.WithDefaults(
            "NFFL-13: Heavy Slash",
            ovendryFuelLoad:     1.572f,   // 0.322 lb/ft²
            fuelBedDepth:        0.914f,   // 3.0 ft
            surfaceAreaToVolume: 4921.5f,
            heatContent:         18608f,
            extinctionMoisture:  0.25f);

        public static FuelParameters[] All => new[]
        {
            Model1, Model2, Model3, Model4,  Model5,  Model6, Model7,
            Model8, Model9, Model10, Model11, Model12, Model13
        };
    }
}
