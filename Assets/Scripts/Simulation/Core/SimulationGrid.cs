using System;

namespace FireSimulation.Core
{
    public class SimulationGrid
    {
        private readonly int _width;
        private readonly int _height;
        private readonly CellState[] _cells;

        public int Width => _width;
        public int Height => _height;

        public SimulationGrid(int width, int height)
        {
            if (width <= 0 || height <= 0)
                throw new ArgumentException("Grid dimensions must be greater than zero.");

            _width = width;
            _height = height;
            _cells = new CellState[width * height];
        }

        public bool IsInBounds(int x, int y)
        {
            return x >= 0 && x < _width && y >= 0 && y < _height;
        }

        public int GetIndex(int x, int y)
        {
            return y * _width + x;
        }

        public CellState GetCell(int x, int y)
        {
            if (!IsInBounds(x, y))
                throw new ArgumentOutOfRangeException($"Coordinates ({x}, {y}) are outside the grid bounds.");
            return _cells[GetIndex(x, y)];
        }

        public void SetCell(int x, int y, CellState newState)
        {
            if (!IsInBounds(x, y))
                throw new ArgumentOutOfRangeException($"Coordinates ({x}, {y}) are outside the grid bounds.");
            _cells[GetIndex(x, y)] = newState;
        }
    }
}