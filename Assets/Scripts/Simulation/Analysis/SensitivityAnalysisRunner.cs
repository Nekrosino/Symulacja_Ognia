using System;
using System.IO;
using System.Text;
using UnityEngine;
using FireSimulation.Core;
using FireSimulation.Systems;
using FireSimulation.Generation;

namespace FireSimulation.Analysis
{
    /// <summary>
    /// Headless parameter sensitivity analysis.
    /// Sweeps WindSpeed × HeatTransferRate × MoistureIgnitionThreshold in a grid search.
    /// Runs synchronously in EditMode (no coroutines, no MonoBehaviour).
    /// Output CSV consumed by the existing Python telemetry pipeline.
    /// </summary>
    public static class SensitivityAnalysisRunner
    {
        public struct SweepParameter
        {
            public string Name;
            public float Min, Max;
            public int Steps;

            public float ValueAt(int step) =>
                Steps <= 1 ? Min : Min + (Max - Min) * step / (Steps - 1);
        }

        public struct RunMetrics
        {
            public float WindSpeed;
            public float HeatTransferRate;
            public float MoistureIgnitionThreshold;
            public int   TicksToEdge;       // ticks until fire reaches grid boundary; -1 if never
            public int   BurningAt50;       // active fire cells at tick 50
            public float MaxTemperature;    // peak temperature reached across all ticks
        }

        // Reference scenario parameters (fixed Perlin offset = deterministic grid)
        private const float ReferencePerlinOffsetX = 42f;
        private const float ReferencePerlinOffsetY =  7f;
        private const float ReferencePerlinScale   = 0.08f;
        private const float ReferenceThreshold     = 0.5f;
        private const int   GridSize               = 32;
        private const int   TicksPerRun            = 100;
        private const int   IgniteX                = 2;
        private const int   IgniteY                = 2;

        public static void Run(
            SweepParameter windSweep,
            SweepParameter htrSweep,
            SweepParameter moistSweep,
            string outputPath = null)
        {
            if (outputPath == null)
            {
                string dir = Path.Combine(Application.persistentDataPath, "Analysis");
                Directory.CreateDirectory(dir);
                outputPath = Path.Combine(dir, $"sensitivity_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv");
            }

            var sb = new StringBuilder();
            sb.AppendLine("WindSpeed,HeatTransferRate,MoistureIgnitionThreshold,TicksToEdge,BurningAt50,MaxTemperature");

            int totalRuns = windSweep.Steps * htrSweep.Steps * moistSweep.Steps;
            int run = 0;

            for (int wi = 0; wi < windSweep.Steps; wi++)
            for (int hi = 0; hi < htrSweep.Steps; hi++)
            for (int mi = 0; mi < moistSweep.Steps; mi++)
            {
                float windSpeed = windSweep.ValueAt(wi);
                float htr       = htrSweep.ValueAt(hi);
                float moist     = moistSweep.ValueAt(mi);

                var metrics = RunScenario(windSpeed, htr, moist);
                sb.AppendLine(
                    $"{windSpeed:F2},{htr:F4},{moist:F3}," +
                    $"{metrics.TicksToEdge},{metrics.BurningAt50},{metrics.MaxTemperature:F1}");

                run++;
                if (run % 25 == 0)
                    Debug.Log($"[SensitivityAnalysis] {run}/{totalRuns} runs complete.");
            }

            File.WriteAllText(outputPath, sb.ToString());
            Debug.Log($"[SensitivityAnalysis] Done. {totalRuns} runs → {outputPath}");
        }

        /// <summary>Default sweep: WindSpeed 0–20, HeatTransferRate 0.05–0.5, MoistureIgnitionThreshold 0.5–0.95.</summary>
        public static void RunDefault(string outputPath = null)
        {
            Run(
                windSweep:  new SweepParameter { Name = "WindSpeed",               Min = 0f,    Max = 20f,   Steps = 5 },
                htrSweep:   new SweepParameter { Name = "HeatTransferRate",        Min = 0.05f, Max = 0.5f,  Steps = 5 },
                moistSweep: new SweepParameter { Name = "MoistureIgnitionThreshold", Min = 0.5f, Max = 0.95f, Steps = 5 },
                outputPath: outputPath);
        }

        private static RunMetrics RunScenario(float windSpeed, float heatTransferRate, float moistureThreshold)
        {
            // Build deterministic reference grid
            var grid    = new SimulationGrid(GridSize, GridSize);
            var forest  = CreateForestBiome();
            var gen     = new ScenarioGenerator(grid);
            gen.GenerateForest(forest, forest,
                ReferencePerlinScale, ReferenceThreshold,
                ReferencePerlinOffsetX, ReferencePerlinOffsetY);

            // Ignite corner cell
            if (grid.IsInBounds(IgniteX, IgniteY))
            {
                var igniteCell = grid.GetCell(IgniteX, IgniteY);
                igniteCell.State       = SimulationEngine.STATE_BURNING;
                igniteCell.Temperature = 1200f;
                grid.SetCell(IgniteX, IgniteY, igniteCell);
            }

            var engine = new SimulationEngine(grid)
            {
                WindSpeed                 = windSpeed,
                WindDirection             = Vector2.right,
                HeatTransferRate          = heatTransferRate,
                MoistureIgnitionThreshold = moistureThreshold,
            };

            var metrics = new RunMetrics
            {
                WindSpeed                = windSpeed,
                HeatTransferRate         = heatTransferRate,
                MoistureIgnitionThreshold = moistureThreshold,
                TicksToEdge              = -1,
            };

            for (int t = 1; t <= TicksPerRun; t++)
            {
                engine.Tick();
                var g = engine.CurrentGrid;

                int burning = 0;
                for (int y = 0; y < g.Height; y++)
                for (int x = 0; x < g.Width; x++)
                {
                    var cell = g.GetCell(x, y);
                    if (cell.State == SimulationEngine.STATE_BURNING || cell.State == SimulationEngine.STATE_BURNING_CROWN)
                        burning++;
                    if (cell.Temperature > metrics.MaxTemperature)
                        metrics.MaxTemperature = cell.Temperature;
                }

                if (t == 50) metrics.BurningAt50 = burning;

                // Check boundary reach
                if (metrics.TicksToEdge == -1 && FireReachedBoundary(g))
                    metrics.TicksToEdge = t;
            }

            return metrics;
        }

        private static bool FireReachedBoundary(SimulationGrid g)
        {
            for (int i = 0; i < g.Width; i++)
            {
                if (g.GetCell(i, 0).State == SimulationEngine.STATE_BURNING) return true;
                if (g.GetCell(i, g.Height - 1).State == SimulationEngine.STATE_BURNING) return true;
            }
            for (int j = 0; j < g.Height; j++)
            {
                if (g.GetCell(0, j).State == SimulationEngine.STATE_BURNING) return true;
                if (g.GetCell(g.Width - 1, j).State == SimulationEngine.STATE_BURNING) return true;
            }
            return false;
        }

        // Creates a forest BiomeSettings at runtime (no AssetDatabase needed)
        private static BiomeSettings CreateForestBiome()
        {
            var b = UnityEngine.ScriptableObject.CreateInstance<BiomeSettings>();
            b.DefaultFuel        = 100f;
            b.DefaultMoisture    = 0.1f;
            b.DefaultHeight      = 0f;
            b.AmbientTemperature = 293f;
            return b;
        }
    }
}
