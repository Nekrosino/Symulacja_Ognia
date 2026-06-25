using System;
using NUnit.Framework;
using FireSimulation.Core;

namespace FireSimulation.Tests
{
    public class SimulationGridTests
    {
        [Test]
        public void GetIndex_Origin_ReturnsZero()
        {
            var grid = new SimulationGrid(10, 10);
            Assert.AreEqual(0, grid.GetIndex(0, 0));
        }

        [Test]
        public void GetIndex_MaxBounds_ReturnsLastIndex()
        {
            var grid = new SimulationGrid(10, 10);
            Assert.AreEqual(99, grid.GetIndex(9, 9));
        }

        [Test]
        public void GetIndex_ArbitraryCoordinates_ReturnsCorrectIndex()
        {
            var grid = new SimulationGrid(10, 10);
            Assert.AreEqual(25, grid.GetIndex(5, 2)); // 2 * 10 + 5 = 25
        }

        [Test]
        public void GetCell_NegativeCoordinates_ThrowsException()
        {
            var grid = new SimulationGrid(10, 10);
            Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetCell(-1, 5));
        }

        [Test]
        public void GetCell_OutOfBoundsCoordinates_ThrowsException()
        {
            var grid = new SimulationGrid(10, 10);
            Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetCell(10, 5));
        }

        [Test]
        public void SetCellAndGetCell_ValidData_StoresAndRetrievesCorrectly()
        {
            var grid = new SimulationGrid(10, 10);
            grid.SetCell(3, 3, new CellState { Temperature = 500f });
            
            var retrievedCell = grid.GetCell(3, 3);
            Assert.AreEqual(500f, retrievedCell.Temperature);
        }
    }
}