using System;
using NUnit.Framework;
using FireSimulation.Core;
using FireSimulation.Systems;

namespace FireSimulation.Tests
{
    public class SimulationEngineTests
    {
        [Test]
        public void Tick_DoubleBufferingIntegrity_DoesNotAlterCurrentGridDuringTick()
        {
            // Target 1: Double Buffering Integrity 
            // Assert that modifying _nextGrid prevents immediate same-tick propagation
            var grid = new SimulationGrid(3, 1);
            
            grid.SetCell(0, 0, new CellState { State = SimulationEngine.STATE_BURNING, FuelAmount = 10f, Temperature = 3000f });
            grid.SetCell(1, 0, new CellState { State = SimulationEngine.STATE_NORMAL, FuelAmount = 10f, Temperature = 20f });
            grid.SetCell(2, 0, new CellState { State = SimulationEngine.STATE_NORMAL, FuelAmount = 10f, Temperature = 20f });

            var engine = new SimulationEngine(grid);
            
            // In a single-buffered logic, cell 0 would ignite cell 1, and cell 1 would immediately ignite cell 2 during the same loop.
            engine.Tick();

            var current = engine.CurrentGrid;
            
            Assert.AreEqual(SimulationEngine.STATE_BURNING, current.GetCell(1, 0).State, "Cell 1 should have caught fire.");
            Assert.AreEqual(SimulationEngine.STATE_NORMAL, current.GetCell(2, 0).State, "Cell 2 should remain normal, proving double buffering prevented same-tick propagation.");
        }

        [Test]
        public void Tick_IgnitionThreshold_IgnoresJustBelowThreshold()
        {
            // Target 2: Ignition Threshold limits check
            var grid = new SimulationGrid(1, 1);
            
            // Test exactly below threshold
            grid.SetCell(0, 0, new CellState { State = SimulationEngine.STATE_NORMAL, FuelAmount = 10f, Temperature = 299.9f });
            var engine = new SimulationEngine(grid);
            engine.Tick();
            
            Assert.AreEqual(SimulationEngine.STATE_NORMAL, engine.CurrentGrid.GetCell(0, 0).State, "Cell should not catch fire below threshold.");
            
            // Test exactly at threshold
            grid.SetCell(0, 0, new CellState { State = SimulationEngine.STATE_NORMAL, FuelAmount = 10f, Temperature = 300.0f });
            engine = new SimulationEngine(grid);
            engine.Tick();
            
            Assert.AreEqual(SimulationEngine.STATE_BURNING, engine.CurrentGrid.GetCell(0, 0).State, "Cell must catch fire when it reaches ignition temperature.");
        }

        [Test]
        public void Tick_FireSpreadSimulation_SpreadsToNeighborsAccurately()
        {
            // Target 3: Fire Spread Simulation verification
            var grid = new SimulationGrid(5, 5);
            for (int x = 0; x < 5; x++)
            {
                for (int y = 0; y < 5; y++)
                {
                    grid.SetCell(x, y, new CellState { State = SimulationEngine.STATE_NORMAL, FuelAmount = 200f, Temperature = 20f });
                }
            }

            // Place burning cell in the center
            grid.SetCell(2, 2, new CellState { State = SimulationEngine.STATE_BURNING, FuelAmount = 500f, Temperature = 3000f });

            var engine = new SimulationEngine(grid);

            // Tick 10 times to give the fire time to transfer heat over the threshold threshold
            for (int i = 0; i < 10; i++)
            {
                engine.Tick();
            }

            var current = engine.CurrentGrid;

            // Verify that all orthogonal and diagonal neighbors have caught fire
            Assert.AreEqual(SimulationEngine.STATE_BURNING, current.GetCell(2, 3).State, "North cell didn't ignite.");
            Assert.AreEqual(SimulationEngine.STATE_BURNING, current.GetCell(2, 1).State, "South cell didn't ignite.");
            Assert.AreEqual(SimulationEngine.STATE_BURNING, current.GetCell(1, 2).State, "West cell didn't ignite.");
            Assert.AreEqual(SimulationEngine.STATE_BURNING, current.GetCell(3, 2).State, "East cell didn't ignite.");
            Assert.AreEqual(SimulationEngine.STATE_BURNING, current.GetCell(1, 1).State, "South-West cell didn't ignite.");
            Assert.AreEqual(SimulationEngine.STATE_BURNING, current.GetCell(3, 3).State, "North-East cell didn't ignite.");
        }

        [Test]
        public void Tick_FuelConsumption_TransitionsToBurnedOutWhenEmpty()
        {
            // Target 4: Fuel Consumption and Burn Out state transition
            var grid = new SimulationGrid(1, 1);
            grid.SetCell(0, 0, new CellState { State = SimulationEngine.STATE_BURNING, FuelAmount = 10f, Temperature = 500f });
            
            var engine = new SimulationEngine(grid);
            engine.FuelConsumptionRate = 6f; // Set a rate that takes exactly 2 ticks to deplete

            engine.Tick(); // Tick 1: Fuel drops to 4
            Assert.AreEqual(SimulationEngine.STATE_BURNING, engine.CurrentGrid.GetCell(0, 0).State, "Cell should still be burning.");
            Assert.AreEqual(4f, engine.CurrentGrid.GetCell(0, 0).FuelAmount, "Fuel should be reduced by the consumption rate.");

            engine.Tick(); // Tick 2: Fuel drops below 0
            Assert.AreEqual(SimulationEngine.STATE_BURNED_OUT, engine.CurrentGrid.GetCell(0, 0).State, "Cell should transition to burned out when fuel is depleted.");
            Assert.AreEqual(0f, engine.CurrentGrid.GetCell(0, 0).FuelAmount, "Fuel should be clamped to 0.");
        }
    }
}