using System;
using UnityEngine;
using FireSimulation.Core;

namespace FireSimulation.Systems
{
    /// <summary>
    /// Probabilistic ember lofting and spotting fire model.
    /// Reference: Albini, F.A. (1983). USDA Forest Service Research Paper INT-309.
    /// Called each tick by SimulationEngine when EnableSpotting = true.
    /// </summary>
    [System.Serializable]
    public class SpottingModel
    {
        [Tooltip("Probability of an ember launch per burning cell per tick")]
        public float SpottingProbabilityPerCell = 0.002f;

        [Tooltip("Minimum wind speed (m/s) required for spotting to occur")]
        public float MinWindSpeedForSpotting = 5f;

        [Tooltip("Maximum landing distance in grid cells (scales with wind speed)")]
        public float MaxSpotDistanceCells = 10f;

        [Tooltip("Angular spread of ember trajectory in degrees (Gaussian σ)")]
        public float DirectionSpreadDegrees = 25f;

        [Tooltip("Random seed. 0 = non-deterministic; >0 = reproducible runs")]
        public int RandomSeed = 0;

        private System.Random _rng;

        public void Initialise()
        {
            _rng = RandomSeed == 0 ? new System.Random() : new System.Random(RandomSeed);
        }

        /// <summary>
        /// Called by SimulationEngine.Tick() before buffer swap.
        /// Reads _current, writes spot ignitions into _next.
        /// </summary>
        public void Apply(
            SimulationGrid current,
            SimulationGrid next,
            Vector2 windDirection,
            float windSpeedMps,
            float moistureIgnitionThreshold,
            float ambientTemperature)
        {
            if (windSpeedMps < MinWindSpeedForSpotting) return;
            if (_rng == null) Initialise();

            float distScale = Mathf.Clamp01(windSpeedMps / 20f);

            for (int y = 0; y < current.Height; y++)
            {
                for (int x = 0; x < current.Width; x++)
                {
                    var src = current.GetCell(x, y);
                    if (src.State != SimulationEngine.STATE_BURNING
                        && src.State != SimulationEngine.STATE_BURNING_CROWN) continue;

                    // Emission probability scales with temperature (hotter = more embers)
                    float tempFactor = Mathf.Clamp01((src.Temperature - ambientTemperature) / 1000f);
                    float prob       = SpottingProbabilityPerCell * tempFactor;

                    if (_rng.NextDouble() > prob) continue;

                    // Sample landing distance: lognormal approximation via uniform → log transform
                    float normDist  = (float)SampleLogNormal(1.5, 0.5);
                    float landCells = normDist * MaxSpotDistanceCells * distScale;
                    landCells       = Mathf.Clamp(landCells, 1f, MaxSpotDistanceCells);

                    // Direction: wind direction + Gaussian angular noise
                    float windAngle  = Mathf.Atan2(windDirection.y, windDirection.x);
                    float noise      = (float)SampleGaussian(0, DirectionSpreadDegrees * Mathf.Deg2Rad);
                    float finalAngle = windAngle + noise;

                    int landX = x + Mathf.RoundToInt(Mathf.Cos(finalAngle) * landCells);
                    int landY = y + Mathf.RoundToInt(Mathf.Sin(finalAngle) * landCells);

                    if (!current.IsInBounds(landX, landY)) continue;

                    var target = current.GetCell(landX, landY);
                    if (target.State != SimulationEngine.STATE_NORMAL) continue;
                    if (target.FuelAmount <= 0f) continue;
                    if (target.Moisture >= moistureIgnitionThreshold) continue;

                    var landing = next.GetCell(landX, landY);
                    landing.State       = SimulationEngine.STATE_BURNING;
                    landing.Temperature = Mathf.Max(landing.Temperature, 800f);
                    next.SetCell(landX, landY, landing);
                }
            }
        }

        private double SampleLogNormal(double mu, double sigma)
        {
            double u1 = 1.0 - _rng.NextDouble();
            double u2 = 1.0 - _rng.NextDouble();
            double z  = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
            return Math.Exp(mu + sigma * z);
        }

        private double SampleGaussian(double mu, double sigma)
        {
            double u1 = 1.0 - _rng.NextDouble();
            double u2 = 1.0 - _rng.NextDouble();
            double z  = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
            return mu + sigma * z;
        }
    }
}
