using NUnit.Framework;
using FireSimulation.Core;
using FireSimulation.Systems;

namespace FireSimulation.Tests
{
    /// <summary>
    /// Verifies that the Burst job path and managed path produce identical simulation output.
    /// Spotting disabled (System.Random is non-deterministic). Radiation disabled to keep scope focused.
    /// </summary>
    public class BurstDeterminismTests
    {
        private const int Width  = 20;
        private const int Height = 20;
        private const int Ticks  = 10;

        private static SimulationEngine BuildEngine(float perlinOffsetX, float perlinOffsetY, bool useBurst)
        {
            var grid = new SimulationGrid(Width, Height);

            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    float moisture = UnityEngine.Mathf.PerlinNoise(
                        x * 0.15f + perlinOffsetX,
                        y * 0.15f + perlinOffsetY) * 0.4f + 0.05f;

                    grid.SetCell(x, y, new CellState
                    {
                        State       = SimulationEngine.STATE_NORMAL,
                        FuelAmount  = 100f,
                        Temperature = 293f,
                        Moisture    = moisture,
                    });
                }
            }

            // Ignite center cell
            int cx = Width / 2, cy = Height / 2;
            grid.SetCell(cx, cy, new CellState
            {
                State       = SimulationEngine.STATE_BURNING,
                FuelAmount  = 100f,
                Temperature = 1200f,
                Moisture    = 0.05f,
            });

            var engine = new SimulationEngine(grid)
            {
                UseBurst         = useBurst,
                EnableSpotting   = false,
                EnableRadiation  = false,
                EnableCrownFire  = false,
            };

            return engine;
        }

        [Test]
        public void BurstPath_MatchesManagedPath_States()
        {
            using var managed = BuildEngine(42f, 7f, useBurst: false);
            using var burst   = BuildEngine(42f, 7f, useBurst: true);

            for (int t = 0; t < Ticks; t++)
            {
                managed.Tick();
                burst.Tick();
            }

            var mgrid = managed.CurrentGrid;
            var bgrid = burst.CurrentGrid;

            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    byte mState = mgrid.GetCell(x, y).State;
                    byte bState = bgrid.GetCell(x, y).State;
                    Assert.AreEqual(mState, bState,
                        $"State mismatch at ({x},{y}): managed={mState}, burst={bState}");
                }
            }
        }

        [Test]
        public void BurstPath_MatchesManagedPath_Temperatures()
        {
            using var managed = BuildEngine(42f, 7f, useBurst: false);
            using var burst   = BuildEngine(42f, 7f, useBurst: true);

            for (int t = 0; t < Ticks; t++)
            {
                managed.Tick();
                burst.Tick();
            }

            var mgrid = managed.CurrentGrid;
            var bgrid = burst.CurrentGrid;

            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    float mTemp = mgrid.GetCell(x, y).Temperature;
                    float bTemp = bgrid.GetCell(x, y).Temperature;
                    Assert.AreEqual(mTemp, bTemp, 1e-3f,
                        $"Temperature mismatch at ({x},{y}): managed={mTemp:F4}, burst={bTemp:F4}");
                }
            }
        }
    }
}
