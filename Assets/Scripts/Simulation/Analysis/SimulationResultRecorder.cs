using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using FireSimulation.Core;
using FireSimulation.Managers;
using FireSimulation.Systems;
using FireSimulation.Telemetry;

namespace FireSimulation.Analysis
{
    /// <summary>
    /// Accumulates the per-tick metric time-series during a run and, on demand, produces a
    /// <see cref="FireSimulationResult"/> aggregate report.
    /// </summary>
    [RequireComponent(typeof(SimulationTickManager))]
    public class SimulationResultRecorder : MonoBehaviour
    {
        [Header("References")]
        public SimulationTickManager TickManager;

        [Header("Options")]
        [Tooltip("Grid is divided into N×N regions for the spatial breakdown")]
        public int RegionDivisions = 4;
        [Tooltip("Sample at most every N ticks (1 = every tick)")]
        public int SampleInterval = 1;
        [Tooltip("Write the FireResult JSON automatically when play stops")]
        public bool AutoExportOnQuit = true;

        private readonly List<SimulationMetricsDTO> _series = new List<SimulationMetricsDTO>();
        private bool _exported;

        public IReadOnlyList<SimulationMetricsDTO> Series => _series;

        private void Awake()
        {
            if (TickManager == null) TickManager = GetComponent<SimulationTickManager>();
        }

        private void OnEnable()
        {
            if (TickManager != null) TickManager.OnTickCompleted += HandleTick;
        }

        private void OnDisable()
        {
            if (TickManager != null) TickManager.OnTickCompleted -= HandleTick;
        }

        private void OnApplicationQuit()
        {
            if (AutoExportOnQuit && !_exported && _series.Count > 0)
            {
                _exported = true;
                BuildAndExport();
            }
        }

        public void Clear() { _series.Clear(); _exported = false; }

        private void HandleTick(int tick)
        {
            if (SampleInterval > 1 && tick % SampleInterval != 0) return;
            var grid = TickManager?.Engine?.CurrentGrid;
            if (grid == null) return;
            _series.Add(Aggregate(grid, tick * TickManager.TickRate));
        }

        /// <summary>Build the aggregate report from the collected series and current grid.</summary>
        public FireSimulationResult BuildResult()
        {
            var grid = TickManager?.Engine?.CurrentGrid;
            return FireSimulationResult.Compute(_series, grid, RegionDivisions);
        }

        /// <summary>Build the report, write it as JSON, and log a human-readable summary.</summary>
        public FireSimulationResult BuildAndExport()
        {
            var result = BuildResult();
            string path = Path.Combine(Application.persistentDataPath,
                $"FireResult_{System.DateTime.Now:yyyyMMdd_HHmmss}.json");
            try
            {
                File.WriteAllText(path, JsonUtility.ToJson(result, true), Encoding.UTF8);
                Debug.Log($"[ResultRecorder] Report written to {path}\n{Summarize(result)}");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[ResultRecorder] Failed to write report: {e.Message}");
            }
            return result;
        }

        public static string Summarize(FireSimulationResult r)
        {
            var sb = new StringBuilder();
            sb.AppendLine("── Fire Simulation Result ──");
            sb.AppendLine($"Burned: {r.BurnedCells}/{r.TotalCells} ({r.PercentBurned:0.0}%)");
            sb.AppendLine($"Peak active: {r.PeakActiveCells} cells @ {r.TimeToPeakSec:0.0}s");
            sb.AppendLine($"Spread rate: avg {r.AvgSpreadRate:0.00}, max {r.MaxSpreadRate:0.00}, σ {r.StdDevSpreadRate:0.00} cells/s");
            sb.AppendLine($"Peak temp: {r.PeakTemperature:0} K (final {r.MaxTemperature:0} K)   Duration: {r.TotalDurationSec:0.0}s");
            sb.AppendLine("Recommendations:");
            foreach (var rec in r.Recommendations) sb.AppendLine("  • " + rec);
            return sb.ToString();
        }

        private static SimulationMetricsDTO Aggregate(SimulationGrid grid, float timeElapsed)
        {
            int active = 0, burned = 0;
            float maxTemp = 0f, totalTemp = 0f;
            int cellCount = grid.Width * grid.Height;

            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var c = grid.GetCell(x, y);
                    totalTemp += c.Temperature;
                    if (c.Temperature > maxTemp) maxTemp = c.Temperature;
                    if (c.State == SimulationEngine.STATE_BURNING || c.State == SimulationEngine.STATE_BURNING_CROWN)
                        active++;
                    else if (c.State == SimulationEngine.STATE_BURNED_OUT)
                        burned++;
                }
            }

            return new SimulationMetricsDTO
            {
                TimeElapsed = timeElapsed,
                ActiveFireCells = active,
                TotalBurnedCells = burned,
                MaxTemperature = maxTemp,
                AverageTemperature = cellCount > 0 ? totalTemp / cellCount : 0f
            };
        }
    }
}
