using NUnit.Framework;
using FireSimulation.Systems;

namespace FireSimulation.Tests
{
    /// <summary>
    /// Validates RothermelModel against published test cases from:
    ///   Rothermel, R.C. (1972). USDA Forest Service Research Paper INT-115, Table 2.
    ///   Fuel Model 1 (Short Grass): σ=3500 ft⁻¹, w₀=0.034 lb/ft², δ=1.0 ft, M_x=0.12
    /// Tolerance ±15% is the accepted standard for semi-empirical fire behavior models.
    /// </summary>
    public class RothermelModelTests
    {
        // INT-115 Table 2: Fuel Model 1 at M_f = 0.05 (5% moisture), slope = 0
        // Published ROS values in ft/min, converted to m/s for assertions.
        private const float ToleranceFraction = 0.15f;
        private const float FtMinToMps = 0.00508f;

        private static FuelParameters ForestModel1 => NfflFuelModels.Model1;

        [Test]
        public void Model1_NoWind_NoSlope_RosMatchesPublished()
        {
            // INT-115 Table 2: U=0, slope=0° → R ≈ 1.5 ft/min
            float published = 1.5f * FtMinToMps;
            float computed  = RothermelModel.ComputeRateOfSpread(ForestModel1, 0.05f, 0f, 0f);

            Assert.AreEqual(published, computed, published * ToleranceFraction,
                $"No-wind ROS: expected ≈{published:F4} m/s, got {computed:F4} m/s");
        }

        [Test]
        public void Model1_Wind200FtMin_NoSlope_RosMatchesPublished()
        {
            // INT-115 Table 2: U=200 ft/min, slope=0° → R ≈ 6.0 ft/min
            float windMps   = 200f * FtMinToMps;
            float published = 6.0f * FtMinToMps;
            float computed  = RothermelModel.ComputeRateOfSpread(ForestModel1, 0.05f, windMps, 0f);

            Assert.AreEqual(published, computed, published * ToleranceFraction,
                $"Wind 200 ft/min ROS: expected ≈{published:F4} m/s, got {computed:F4} m/s");
        }

        [Test]
        public void Model1_Wind400FtMin_NoSlope_RosMatchesPublished()
        {
            // INT-115 Table 2: U=400 ft/min, slope=0° → R ≈ 14.0 ft/min
            float windMps   = 400f * FtMinToMps;
            float published = 14.0f * FtMinToMps;
            float computed  = RothermelModel.ComputeRateOfSpread(ForestModel1, 0.05f, windMps, 0f);

            Assert.AreEqual(published, computed, published * ToleranceFraction,
                $"Wind 400 ft/min ROS: expected ≈{published:F4} m/s, got {computed:F4} m/s");
        }

        [Test]
        public void Model1_Wind200FtMin_Slope15Deg_RosMatchesPublished()
        {
            // INT-115 Table 2: U=200 ft/min, slope=15° → R ≈ 12.0 ft/min
            // tan(15°) ≈ 0.2679
            float windMps   = 200f * FtMinToMps;
            float slope     = 0.2679f;
            float published = 12.0f * FtMinToMps;
            float computed  = RothermelModel.ComputeRateOfSpread(ForestModel1, 0.05f, windMps, slope);

            Assert.AreEqual(published, computed, published * ToleranceFraction,
                $"Wind+slope ROS: expected ≈{published:F4} m/s, got {computed:F4} m/s");
        }

        [Test]
        public void AboveExtinctionMoisture_ReturnsZero()
        {
            float ros = RothermelModel.ComputeRateOfSpread(ForestModel1, ForestModel1.ExtinctionMoisture, 5f, 0f);
            Assert.AreEqual(0f, ros, 1e-6f, "ROS must be 0 at or above extinction moisture.");
        }

        [Test]
        public void WetterFuel_LowerROS()
        {
            float rosDry = RothermelModel.ComputeRateOfSpread(ForestModel1, 0.03f, 2f, 0f);
            float rosWet = RothermelModel.ComputeRateOfSpread(ForestModel1, 0.10f, 2f, 0f);
            Assert.Greater(rosDry, rosWet, "Drier fuel must produce higher ROS than wetter fuel.");
        }

        [Test]
        public void HigherWind_HigherROS()
        {
            float rosLow  = RothermelModel.ComputeRateOfSpread(ForestModel1, 0.05f, 1f,  0f);
            float rosHigh = RothermelModel.ComputeRateOfSpread(ForestModel1, 0.05f, 5f,  0f);
            Assert.Greater(rosHigh, rosLow, "Higher wind speed must increase ROS.");
        }

        [Test]
        public void Model8_SlowerThanModel1_SameConditions()
        {
            // Closed Timber Litter should spread slower than Short Grass
            float rosGrass  = RothermelModel.ComputeRateOfSpread(NfflFuelModels.Model1, 0.05f, 2f, 0f);
            float rosTimber = RothermelModel.ComputeRateOfSpread(NfflFuelModels.Model8, 0.05f, 2f, 0f);
            Assert.Greater(rosGrass, rosTimber, "Short Grass (Model1) must spread faster than Closed Timber Litter (Model8).");
        }

        [Test]
        public void AllNfflModels_ProducePositiveROS_AtStandardConditions()
        {
            foreach (var model in NfflFuelModels.All)
            {
                float ros = RothermelModel.ComputeRateOfSpread(model, 0.05f, 1f, 0f);
                Assert.Greater(ros, 0f, $"Model '{model.Name}' must produce ROS > 0 at 5% moisture and 1 m/s wind.");
            }
        }
    }
}
