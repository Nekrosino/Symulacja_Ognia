using NUnit.Framework;
using UnityEngine;
using FireSimulation.Core;
using FireSimulation.Systems;

namespace FireSimulation.Tests
{
    public class EnvironmentalModifiersTests
    {
        [Test]
        public void Tick_WindBiasIntegrity_SpreadsFasterDownwind()
        {
            // Target 1: Wind Bias Integrity
            var grid = new SimulationGrid(5, 5);
            for (int x = 0; x < 5; x++)
            {
                for (int y = 0; y < 5; y++)
                {
                    grid.SetCell(x, y, new CellState { State = SimulationEngine.STATE_NORMAL, FuelAmount = 200f, Temperature = 20f });
                }
            }
            
            grid.SetCell(2, 2, new CellState { State = SimulationEngine.STATE_BURNING, FuelAmount = 1000f, Temperature = 3000f });
            
            var engine = new SimulationEngine(grid)
            {
                WindDirection = new Vector2(1, 0).normalized,
                WindSpeed = 2.0f,
                HeatTransferRate = 0.2f // Adjusted so downwind ignites quickly, upwind gets 0 heat
            };

            for (int i = 0; i < 5; i++)
            {
                engine.Tick();
            }

            var current = engine.CurrentGrid;
            
            // Assert downwind (4,2) caught fire, upwind (0,2) did not
            Assert.AreEqual(SimulationEngine.STATE_BURNING, current.GetCell(4, 2).State, "Downwind cell should catch fire due to wind pushing heat.");
            Assert.AreEqual(SimulationEngine.STATE_NORMAL, current.GetCell(0, 2).State, "Upwind cell should remain normal due to wind penalty.");
        }

        [Test]
        public void Tick_SlopeBiasIntegrity_HeatRisesFasterUphill()
        {
            // Target 2: Slope Bias Integrity
            var grid = new SimulationGrid(3, 1);
            
            grid.SetCell(0, 0, new CellState { State = SimulationEngine.STATE_NORMAL, FuelAmount = 100f, Temperature = 20f, Height = -10f }); // Downhill
            grid.SetCell(1, 0, new CellState { State = SimulationEngine.STATE_BURNING, FuelAmount = 500f, Temperature = 1000f, Height = 0f }); // Burning Center
            grid.SetCell(2, 0, new CellState { State = SimulationEngine.STATE_NORMAL, FuelAmount = 100f, Temperature = 20f, Height = 10f }); // Uphill

            var engine = new SimulationEngine(grid)
            {
                WindSpeed = 0f, // Isolate slope effect
                SlopeEffectMultiplier = 0.5f,
                HeatTransferRate = 0.1f
            };

            engine.Tick();
            
            var current = engine.CurrentGrid;
            
            float downhillTemp = current.GetCell(0, 0).Temperature;
            float uphillTemp = current.GetCell(2, 0).Temperature;
            
            Assert.Greater(uphillTemp, downhillTemp, "Uphill cell should receive significantly more heat than downhill cell.");
        }
    }
}