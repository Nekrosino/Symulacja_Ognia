using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using FireSimulation.Managers;
using FireSimulation.Systems;
using FireSimulation.Core;

namespace FireSimulation.Telemetry
{
    [RequireComponent(typeof(SimulationTickManager))]
    public class CsvTelemetryExporter : MonoBehaviour
    {
        private SimulationTickManager _tickManager;
        private StreamWriter _streamWriter;
        private string _filePath;

        private void Awake()
        {
            // Rule 2: Gather Unity API data on the main thread.
            _tickManager = GetComponent<SimulationTickManager>();
            _filePath = Path.Combine(Application.persistentDataPath, $"SimLog_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
        }

        private void Start()
        {
            try
            {
                // Logic Hook 1: File Initialization
                _streamWriter = new StreamWriter(_filePath, false, Encoding.UTF8);
                _streamWriter.WriteLine(GetCsvHeader());
                Debug.Log($"[CsvTelemetryExporter] Logging simulation to: {_filePath}");

                // Logic Hook 3: Event Subscription
                _tickManager.OnTickCompleted += HandleTickCompleted;
            }
            catch (Exception e)
            {
                Debug.LogError($"[CsvTelemetryExporter] Failed to initialize file writer: {e.Message}");
                enabled = false; // Disable component if file can't be created.
            }
        }

        private void OnDestroy()
        {
            // Logic Hook 3: Safe Disposal
            if (_tickManager != null)
            {
                _tickManager.OnTickCompleted -= HandleTickCompleted;
            }

            if (_streamWriter != null)
            {
                Debug.Log("[CsvTelemetryExporter] Flushing and closing file stream.");
                _streamWriter.Flush();
                _streamWriter.Close();
                _streamWriter.Dispose();
                _streamWriter = null;
            }
        }

        private async void HandleTickCompleted(int currentTick)
        {
            if (_tickManager.Engine == null) return;

            // Domain 1: Data Aggregation
            var metrics = AggregateMetrics(_tickManager.Engine.CurrentGrid, currentTick * _tickManager.TickRate);
            
            // Logic Hook 2: Async Write
            await ExportMetricsAsync(metrics);
        }

        private SimulationMetricsDTO AggregateMetrics(SimulationGrid grid, float timeElapsed)
        {
            int activeFireCells = 0;
            int totalBurnedCells = 0;
            float maxTemperature = 0f;
            float totalTemperature = 0f;
            int cellCount = grid.Width * grid.Height;

            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var cell = grid.GetCell(x, y);
                    totalTemperature += cell.Temperature;

                    if (cell.Temperature > maxTemperature)
                    {
                        maxTemperature = cell.Temperature;
                    }

                    if (cell.State == SimulationEngine.STATE_BURNING
                        || cell.State == SimulationEngine.STATE_BURNING_CROWN)
                    {
                        activeFireCells++;
                    }
                    else if (cell.State == SimulationEngine.STATE_BURNED_OUT)
                    {
                        totalBurnedCells++;
                    }
                }
            }

            return new SimulationMetricsDTO
            {
                TimeElapsed = timeElapsed,
                ActiveFireCells = activeFireCells,
                TotalBurnedCells = totalBurnedCells,
                MaxTemperature = maxTemperature,
                AverageTemperature = cellCount > 0 ? totalTemperature / cellCount : 0
            };
        }

        public async Task ExportMetricsAsync(SimulationMetricsDTO metrics)
        {
            if (_streamWriter == null) return;

            string line = ConvertDtoToCsvLine(metrics);
            await _streamWriter.WriteLineAsync(line);
        }

        public static string GetCsvHeader()
        {
            return "TimeElapsed,ActiveFireCells,TotalBurnedCells,MaxTemperature,AverageTemperature";
        }

        public static string ConvertDtoToCsvLine(SimulationMetricsDTO dto)
        {
            // Rule 1: Invariant Culture Mandate
            return string.Join(",",
                dto.TimeElapsed.ToString(CultureInfo.InvariantCulture),
                dto.ActiveFireCells,
                dto.TotalBurnedCells,
                dto.MaxTemperature.ToString(CultureInfo.InvariantCulture),
                dto.AverageTemperature.ToString(CultureInfo.InvariantCulture)
            );
        }
    }
}