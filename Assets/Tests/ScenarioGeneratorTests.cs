using NUnit.Framework;
using FireSimulation.Core;
using FireSimulation.Systems;
using FireSimulation.Generation;
using UnityEngine;

namespace FireSimulation.Tests
{
    public class ScenarioGeneratorTests
    {
        private static BiomeSettings MakeBiome(float fuel, float moisture, float height = 0f)
        {
            var b = ScriptableObject.CreateInstance<BiomeSettings>();
            b.DefaultFuel      = fuel;
            b.DefaultMoisture  = moisture;
            b.DefaultHeight    = height;
            b.AmbientTemperature = 293f;
            return b;
        }

        [Test]
        public void GenerateForest_SameOffset_ProducesIdenticalFuelSum()
        {
            var forest   = MakeBiome(100f, 0.1f);
            var clearing = MakeBiome(20f,  0.05f);

            var grid1 = new SimulationGrid(32, 32);
            new ScenarioGenerator(grid1).GenerateForest(forest, clearing, 0.08f, 0.5f, 42f, 7f);

            var grid2 = new SimulationGrid(32, 32);
            new ScenarioGenerator(grid2).GenerateForest(forest, clearing, 0.08f, 0.5f, 42f, 7f);

            float sum1 = 0f, sum2 = 0f;
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    sum1 += grid1.GetCell(x, y).FuelAmount;
                    sum2 += grid2.GetCell(x, y).FuelAmount;
                }

            Assert.AreEqual(sum1, sum2, 0.001f, "Same Perlin offset must produce identical fuel distribution.");
        }

        [Test]
        public void PaintCell_SetsCorrectBiomeValues()
        {
            var grid  = new SimulationGrid(10, 10);
            var river = MakeBiome(0f, 1.0f);
            var gen   = new ScenarioGenerator(grid);

            gen.PaintCell(5, 5, river);
            var cell = grid.GetCell(5, 5);

            Assert.AreEqual(0f,   cell.FuelAmount, 0.001f, "River cell must have 0 fuel.");
            Assert.AreEqual(1.0f, cell.Moisture,   0.001f, "River cell must have full moisture.");
        }

        [Test]
        public void PaintCell_OutOfBounds_DoesNotThrow()
        {
            var grid  = new SimulationGrid(10, 10);
            var river = MakeBiome(0f, 1.0f);
            var gen   = new ScenarioGenerator(grid);

            Assert.DoesNotThrow(() => gen.PaintCell(-1, 99, river), "Out-of-bounds paint must not throw.");
        }

        [Test]
        public void IgniteCell_ZeroFuel_DoesNotIgnite()
        {
            var grid  = new SimulationGrid(5, 5);
            var river = MakeBiome(0f, 1.0f);
            var gen   = new ScenarioGenerator(grid);
            gen.PaintCell(2, 2, river);
            gen.IgniteCell(2, 2);

            Assert.AreNotEqual(SimulationEngine.STATE_BURNING, grid.GetCell(2, 2).State,
                "Zero-fuel river cell must not ignite.");
        }

        [Test]
        public void MoistureBlocking_RiverPreventsFireCrossing()
        {
            // 3-column grid: left burns, center = river (Moisture=1, Fuel=0), right stays cold
            var grid   = new SimulationGrid(3, 1);
            var river  = MakeBiome(0f, 1.0f);
            var forest = MakeBiome(200f, 0.05f);
            var gen    = new ScenarioGenerator(grid);

            gen.PaintCell(0, 0, forest);
            gen.PaintCell(1, 0, river);
            gen.PaintCell(2, 0, forest);
            gen.IgniteCell(0, 0, 3000f);

            var engine = new SimulationEngine(grid);

            for (int i = 0; i < 200; i++)
                engine.Tick();

            Assert.AreEqual(SimulationEngine.STATE_NORMAL,
                engine.CurrentGrid.GetCell(2, 0).State,
                "Fire must not cross the river due to moisture blocking.");
        }
    }
}
