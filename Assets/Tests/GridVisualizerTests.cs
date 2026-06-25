using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using FireSimulation.Core;
using FireSimulation.Systems;
using FireSimulation.Managers;
using FireSimulation.Visuals;

namespace FireSimulation.Tests.Visuals
{
    public class GridVisualizerTests
    {
        private GameObject _managerObj;
        private SimulationTickManager _tickManager;
        private GridVisualizer _visualizer;

        [SetUp]
        public void Setup()
        {
            _managerObj = new GameObject("TestManager");
            _tickManager = _managerObj.AddComponent<SimulationTickManager>();
            
            var meshRenderer = _managerObj.AddComponent<MeshRenderer>();
            meshRenderer.material = new Material(Shader.Find("Unlit/Texture"));
            
            _visualizer = _managerObj.AddComponent<GridVisualizer>();
        }

        [TearDown]
        public void Teardown()
        {
            Object.Destroy(_managerObj);
        }

        [UnityTest]
        public IEnumerator Target1_DimensionIntegrity()
        {
            // Arrange
            _tickManager.Engine = new SimulationEngine(new SimulationGrid(256, 256));
            
            // Act - Let the Start method execute
            yield return null;
            
            var material = _managerObj.GetComponent<MeshRenderer>().material;
            var texture = material.mainTexture as Texture2D;

            // Assert
            Assert.IsNotNull(texture, "Texture was not created or assigned to material.");
            Assert.AreEqual(256, texture.width, "Texture width does not match grid width.");
            Assert.AreEqual(256, texture.height, "Texture height does not match grid height.");
        }

        [UnityTest]
        public IEnumerator Target2_StateColorMapping()
        {
            // Arrange
            var grid = new SimulationGrid(10, 10);
            grid.SetCell(0, 0, new CellState { State = SimulationEngine.STATE_BURNING, FuelAmount = 100f });
            _tickManager.Engine = new SimulationEngine(grid);
            
            // Act
            yield return null;

            // Assert visually by grabbing pixel 0 (bottom-left coordinate)
            Assert.AreEqual(_visualizer.Theme.BurningColor, (_managerObj.GetComponent<MeshRenderer>().material.mainTexture as Texture2D).GetPixelData<Color32>(0)[0]);
        }
    }
}