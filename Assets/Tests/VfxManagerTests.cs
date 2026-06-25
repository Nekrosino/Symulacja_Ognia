using NUnit.Framework;
using FireSimulation.Core;
using FireSimulation.Systems;
using FireSimulation.Visuals;
using UnityEngine;

namespace FireSimulation.Tests
{
    /// <summary>
    /// EditMode tests for VfxManager logic that does not require a running ParticleSystem.
    /// Full emission tests belong in PlayMode and require manual verification via Unity Profiler.
    /// </summary>
    public class VfxManagerTests
    {
        private VfxManager CreateManager(SimulationEngine engine, float cellWorldSize = 1f)
        {
            var go = new GameObject("VfxManager");
            var mgr = go.AddComponent<VfxManager>();
            mgr.Engine = engine;
            mgr.CellWorldSize = cellWorldSize;
            return mgr;
        }

        [Test]
        public void GetWorldPosition_Center_ReturnsOrigin()
        {
            int w = 10, h = 10;
            var grid = new SimulationGrid(w, h);
            // Populate grid so engine initialises without errors
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    grid.SetCell(x, y, new CellState { FuelAmount = 100f, Temperature = 293f });

            var engine = new SimulationEngine(grid);
            var mgr    = CreateManager(engine, 1f);

            // Center indices should map near world origin (small offset due to floor math)
            Vector3 pos = mgr.GetWorldPosition(w / 2, h / 2, 0f);
            Assert.AreEqual(0f, pos.y, 0.001f, "Height offset 0 must give Y=0.");
            Assert.AreEqual(0f, pos.x, 0.001f, $"Center X={w/2} should map to world X≈0. Got {pos.x}.");
            Assert.AreEqual(0f, pos.z, 0.001f, $"Center Y={h/2} should map to world Z≈0. Got {pos.z}.");
        }

        [Test]
        public void GetWorldPosition_HeightOffset_MapsToY()
        {
            var grid = new SimulationGrid(4, 4);
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                    grid.SetCell(x, y, new CellState { FuelAmount = 100f, Temperature = 293f });

            var engine = new SimulationEngine(grid);
            var mgr    = CreateManager(engine, 1f);

            Vector3 pos = mgr.GetWorldPosition(0, 0, 5.5f);
            Assert.AreEqual(5.5f, pos.y, 0.001f, "Cell height must map to world Y.");
        }

        [Test]
        public void GetWorldPosition_CellWorldSize_ScalesPositions()
        {
            var grid = new SimulationGrid(2, 2);
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++)
                    grid.SetCell(x, y, new CellState { FuelAmount = 100f, Temperature = 293f });

            var engine = new SimulationEngine(grid);
            var mgr2   = CreateManager(engine, 2f);
            var mgr1   = CreateManager(engine, 1f);

            Vector3 p2 = mgr2.GetWorldPosition(0, 0, 0f);
            Vector3 p1 = mgr1.GetWorldPosition(0, 0, 0f);

            Assert.AreEqual(p1.x * 2f, p2.x, 0.001f, "CellWorldSize=2 must double X offset.");
            Assert.AreEqual(p1.z * 2f, p2.z, 0.001f, "CellWorldSize=2 must double Z offset.");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in Object.FindObjectsOfType<GameObject>())
                Object.DestroyImmediate(go);
        }
    }
}
