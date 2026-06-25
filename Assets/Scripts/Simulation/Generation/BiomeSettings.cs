using UnityEngine;
using FireSimulation.Systems;

namespace FireSimulation.Generation
{
    [CreateAssetMenu(fileName = "NewBiome", menuName = "Simulation/Biome")]
    public class BiomeSettings : ScriptableObject
    {
        public string BiomeName = "New Biome";

        [Tooltip("Dry biomass available for combustion (kg/m²). 0 = non-flammable.")]
        [Range(0f, 500f)]
        public float DefaultFuel = 100f;

        [Tooltip("Volumetric water content of fuel (0 = bone dry, 1 = saturated/river).")]
        [Range(0f, 1f)]
        public float DefaultMoisture = 0.1f;

        [Tooltip("Terrain elevation in meters. Affects slope-driven heat transfer.")]
        public float DefaultHeight = 0f;

        [Tooltip("Ambient temperature of this biome at simulation start (Kelvin).")]
        public float AmbientTemperature = 293f;

        public Color32 DebugColor = new Color32(34, 139, 34, 255);

        [Header("NFFL Fuel Model (optional — used by Rothermel ROS)")]
        [Tooltip("Structural fuel properties for Rothermel rate-of-spread computation. Leave at defaults for simple fuel model.")]
        public FuelParameters FuelModel = FuelParameters.WithDefaults(
            "Default",
            ovendryFuelLoad:     0.166f,
            fuelBedDepth:        0.305f,
            surfaceAreaToVolume: 11481.5f,
            heatContent:         18608f,
            extinctionMoisture:  0.12f);
    }
}
