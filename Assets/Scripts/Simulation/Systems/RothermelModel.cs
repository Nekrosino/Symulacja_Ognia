using UnityEngine;

namespace FireSimulation.Systems
{
    /// <summary>
    /// Rothermel (1972) semi-empirical rate-of-spread model.
    /// Equations computed in US customary units (ft, lb, BTU, ft/min) then converted to SI.
    ///
    /// Primary reference:
    ///   Rothermel, R.C. (1972). A Mathematical Model for Predicting Fire Spread in
    ///   Wildland Fuels. USDA Forest Service Research Paper INT-115.
    ///
    /// Validation reference:
    ///   Anderson, H.E. (1982). Aids to Determining Fuel Models for Estimating Fire
    ///   Behavior. USDA Forest Service GTR INT-122.
    /// </summary>
    public static class RothermelModel
    {
        // ── SI → US customary conversion constants ───────────────────────────
        private const float KgM2ToLbFt2   = 0.20482f;  // kg/m² → lb/ft²
        private const float MToFt         = 3.28084f;  // m → ft
        private const float M1ToFt1       = 0.30480f;  // m⁻¹ → ft⁻¹  (divide by 3.281)
        private const float KjKgToBtuLb   = 0.42992f;  // kJ/kg → BTU/lb
        private const float KgM3ToLbFt3   = 0.06243f;  // kg/m³ → lb/ft³
        private const float MpsToFtMin    = 196.850f;  // m/s → ft/min
        private const float FtMinToMps    = 0.00508f;  // ft/min → m/s

        /// <summary>
        /// Computes rate of spread using Rothermel (1972) equations.
        /// </summary>
        /// <param name="fuel">Static fuel bed properties.</param>
        /// <param name="fuelMoistureContent">Live fuel moisture fraction (from CellState.Moisture).</param>
        /// <param name="windSpeedMps">Wind speed at midflame height (m/s).</param>
        /// <param name="slopeTangent">Tangent of the slope angle (tan θ). Positive = uphill spread.</param>
        /// <returns>Rate of spread in m/s. Returns 0 when moisture ≥ extinction moisture.</returns>
        public static float ComputeRateOfSpread(
            FuelParameters fuel,
            float fuelMoistureContent,
            float windSpeedMps,
            float slopeTangent)
        {
            float Mf = fuelMoistureContent;
            float Mx = fuel.ExtinctionMoisture;

            // Fire cannot spread above extinction moisture
            if (Mf >= Mx || fuel.FuelBedDepth <= 0f || fuel.SurfaceAreaToVolume <= 0f)
                return 0f;

            // Convert to US customary
            float w0    = fuel.OvendryFuelLoad     * KgM2ToLbFt2;
            float delta = fuel.FuelBedDepth        * MToFt;
            float sigma = fuel.SurfaceAreaToVolume * M1ToFt1;
            float h     = fuel.HeatContent         * KjKgToBtuLb;
            float rhoP  = fuel.ParticleDensity     * KgM3ToLbFt3;
            float ST    = fuel.TotalMineralContent;
            float Se    = fuel.EffectiveMineralContent;
            float U     = Mathf.Max(0f, windSpeedMps) * MpsToFtMin;

            // Bulk density (lb/ft³)
            float rhoB = w0 / delta;

            // Packing ratio β and optimum packing ratio β_opt
            float beta    = rhoB / rhoP;
            float betaOpt = 3.348f * Mathf.Pow(sigma, -0.8189f);
            float betaRatio = beta / betaOpt;

            // Optimum reaction velocity Γ'
            float GammaMax = Mathf.Pow(sigma, 1.5f) / (495f + 0.0594f * Mathf.Pow(sigma, 1.5f));
            float A        = 133f / Mathf.Pow(sigma, 0.7913f);
            float Gamma    = GammaMax * Mathf.Pow(betaRatio, A) * Mathf.Exp(A * (1f - betaRatio));

            // Propagating flux ratio ξ
            float xi = Mathf.Exp((0.792f + 0.681f * Mathf.Sqrt(sigma)) * (beta + 0.1f))
                     / (192f + 0.2595f * sigma);

            // Net fuel load w_n
            float wn = w0 * (1f - ST);

            // Moisture damping coefficient η_M
            float rM  = Mathf.Clamp01(Mf / Mx);
            float etaM = Mathf.Max(0f, 1f - 2.59f * rM + 5.11f * rM * rM - 3.52f * rM * rM * rM);

            // Mineral damping coefficient η_s
            float etaS = Mathf.Min(1f, 0.174f * Mathf.Pow(Se, -0.19f));

            // Reaction intensity I_R (BTU/ft²/min)
            float IR = Gamma * wn * h * etaM * etaS;

            // Effective heating number ε
            float epsilon = Mathf.Exp(-138f / sigma);

            // Heat of pre-ignition Q_ig (BTU/lb)
            float Qig = 250f + 1116f * Mf;

            // Wind factor φ_w
            float phiW = 0f;
            if (U > 0f)
            {
                float C  = 7.47f  * Mathf.Exp(-0.133f * Mathf.Pow(sigma, 0.55f));
                float B  = 0.02526f * Mathf.Pow(sigma, 0.54f);
                float E  = 0.715f * Mathf.Exp(-3.59e-4f * sigma);
                phiW = C * Mathf.Pow(U, B) * Mathf.Pow(betaRatio, -E);
            }

            // Slope factor φ_s
            float phiS = 5.275f * Mathf.Pow(beta, -0.3f) * slopeTangent * slopeTangent;

            // Guard: denominator must be positive
            float denom = rhoB * epsilon * Qig;
            if (denom <= 0f) return 0f;

            // Rate of spread R (ft/min)
            float R_ft_per_min = (IR * xi * (1f + phiW + phiS)) / denom;

            // Convert to m/s
            return Mathf.Max(0f, R_ft_per_min * FtMinToMps);
        }

        /// <summary>
        /// Convenience overload using CellState moisture for live integration with engine.
        /// windDir and neighborDir used to compute effective wind component along spread direction.
        /// </summary>
        public static float ComputeRateOfSpread(
            FuelParameters fuel,
            float fuelMoistureContent,
            UnityEngine.Vector2 windDirection,
            float windSpeedMps,
            UnityEngine.Vector2 spreadDirection,
            float slopeTangent)
        {
            float windDot      = UnityEngine.Vector2.Dot(windDirection.normalized, spreadDirection.normalized);
            float effectiveWind = Mathf.Max(0f, windSpeedMps * windDot);
            return ComputeRateOfSpread(fuel, fuelMoistureContent, effectiveWind, slopeTangent);
        }
    }
}
