using UnityEngine;
using FireSimulation.Core;
using FireSimulation.Systems;

namespace FireSimulation.Generation
{
    /// <summary>
    /// Populates a SimulationGrid with initial conditions using Perlin noise and manual biome painting.
    /// Deterministic: same (offsetX, offsetY, scale, threshold) always produces the same map.
    /// </summary>
    public class ScenarioGenerator
    {
        private readonly SimulationGrid _grid;

        public ScenarioGenerator(SimulationGrid grid)
        {
            _grid = grid ?? throw new System.ArgumentNullException(nameof(grid));
        }

        /// <summary>
        /// Generates heterogeneous terrain via Perlin noise.
        /// offsetX/offsetY act as a pseudo-seed — same values reproduce the exact same map.
        /// scale controls spatial frequency; threshold splits forest from clearing.
        /// </summary>
        public void GenerateForest(
            BiomeSettings forest,
            BiomeSettings clearing,
            float scale     = 0.08f,
            float threshold = 0.5f,
            float offsetX   = 0f,
            float offsetY   = 0f)
        {
            for (int y = 0; y < _grid.Height; y++)
            {
                for (int x = 0; x < _grid.Width; x++)
                {
                    // Coordinates are offset so identical x==0,y==0 corner doesn't always get
                    // the same Perlin value regardless of offsetX/offsetY
                    float noise = Mathf.PerlinNoise(
                        (x + offsetX) * scale,
                        (y + offsetY) * scale
                    );

                    var biome = noise > threshold ? forest : clearing;
                    _grid.SetCell(x, y, MakeCellState(biome));
                }
            }
        }

        /// <summary>
        /// Multi-octave Perlin (fBm) for more realistic, fractal terrain variation.
        /// </summary>
        public void GenerateForestFractal(
            BiomeSettings forest,
            BiomeSettings clearing,
            float scale     = 0.08f,
            float threshold = 0.5f,
            float offsetX   = 0f,
            float offsetY   = 0f,
            int   octaves   = 4,
            float lacunarity = 2f,
            float persistence = 0.5f)
        {
            for (int y = 0; y < _grid.Height; y++)
            {
                for (int x = 0; x < _grid.Width; x++)
                {
                    float noise     = 0f;
                    float amplitude = 1f;
                    float frequency = scale;
                    float maxAmp    = 0f;

                    for (int o = 0; o < octaves; o++)
                    {
                        noise   += Mathf.PerlinNoise((x + offsetX) * frequency, (y + offsetY) * frequency) * amplitude;
                        maxAmp  += amplitude;
                        amplitude *= persistence;
                        frequency *= lacunarity;
                    }

                    noise /= maxAmp; // normalize to [0,1]

                    var biome = noise > threshold ? forest : clearing;
                    _grid.SetCell(x, y, MakeCellState(biome));
                }
            }
        }

        /// <summary>
        /// Paints a horizontal band as a river (or any biome) spanning the full grid width.
        /// </summary>
        public void PaintRiverHorizontal(BiomeSettings biome, int startY, int endY)
        {
            for (int y = startY; y <= endY; y++)
            {
                for (int x = 0; x < _grid.Width; x++)
                {
                    if (_grid.IsInBounds(x, y))
                        _grid.SetCell(x, y, MakeCellState(biome));
                }
            }
        }

        /// <summary>
        /// Paints a vertical band (road / firebreak) spanning the full grid height.
        /// </summary>
        public void PaintRiverVertical(BiomeSettings biome, int startX, int endX)
        {
            for (int x = startX; x <= endX; x++)
            {
                for (int y = 0; y < _grid.Height; y++)
                {
                    if (_grid.IsInBounds(x, y))
                        _grid.SetCell(x, y, MakeCellState(biome));
                }
            }
        }

        /// <summary>
        /// Paints a single cell with given biome. Safe — silently ignores out-of-bounds.
        /// </summary>
        public void PaintCell(int x, int y, BiomeSettings biome)
        {
            if (!_grid.IsInBounds(x, y)) return;
            _grid.SetCell(x, y, MakeCellState(biome));
        }

        /// <summary>
        /// Sets a cell to STATE_BURNING to start the simulation.
        /// </summary>
        public void IgniteCell(int x, int y, float initialTemperature = 1200f)
        {
            if (!_grid.IsInBounds(x, y)) return;
            var cell = _grid.GetCell(x, y);
            // Can't ignite high-moisture or zero-fuel cells (threshold matches engine default)
            if (cell.FuelAmount <= 0f || cell.Moisture >= 0.8f)
            {
                Debug.LogWarning($"[ScenarioGenerator] Cannot ignite cell ({x},{y}): no fuel or too wet.");
                return;
            }
            cell.State       = SimulationEngine.STATE_BURNING;
            cell.Temperature = initialTemperature;
            _grid.SetCell(x, y, cell);
        }

        private static CellState MakeCellState(BiomeSettings biome) => new CellState
        {
            State       = SimulationEngine.STATE_NORMAL,
            FuelAmount  = biome.DefaultFuel,
            Moisture    = biome.DefaultMoisture,
            Height      = biome.DefaultHeight,
            Temperature = biome.AmbientTemperature,
        };
    }
}
