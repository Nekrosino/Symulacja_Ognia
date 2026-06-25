using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using FireSimulation.Managers;
using FireSimulation.Systems;
using FireSimulation.Core;

namespace FireSimulation.Tests.Managers
{
    public class TickManagerTests
    {
        private GameObject _managerObj;
        private SimulationTickManager _manager;

        [SetUp]
        public void Setup()
        {
            _managerObj = new GameObject("TickManager");
            _manager = _managerObj.AddComponent<SimulationTickManager>();
            
            var grid = new SimulationGrid(1, 1);
            grid.SetCell(0, 0, new CellState { State = SimulationEngine.STATE_NORMAL });
            _manager.Engine = new SimulationEngine(grid);
        }

        [TearDown]
        public void Teardown()
        {
            Object.DestroyImmediate(_managerObj);
        }

        [UnityTest]
        public IEnumerator Target1_TickRateAccuracy()
        {
            _manager.TickRate = 0.1f;
            _manager.Play();

            yield return new WaitForSeconds(1.0f);

            _manager.Pause(); 
            
            Assert.That(_manager.CurrentTick, Is.InRange(9, 11), "Tick accumulation should roughly match real time independent of framerate.");
        }

        [UnityTest]
        public IEnumerator Target2_PauseAndStepIntegrity()
        {
            _manager.TickRate = 0.1f;
            _manager.Pause();
            
            _manager.Step();
            _manager.Step();
            _manager.Step();

            yield return new WaitForSeconds(2.0f);

            Assert.AreEqual(3, _manager.CurrentTick, "CurrentTick should be exactly 3 after 3 manual steps.");
            Assert.AreEqual(SimulationState.Paused, _manager.CurrentState, "State should remain Paused.");
        }
    }
}
