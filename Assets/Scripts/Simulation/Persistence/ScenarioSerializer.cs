using System;
using System.IO;
using UnityEngine;
using FireSimulation.Core;
using FireSimulation.Systems;

namespace FireSimulation.Persistence
{
    [Serializable]
    public class CellStateData
    {
        public float Temperature;
        public float FuelAmount;
        public float Moisture;
        public float Height;
        public byte  State;
    }

    [Serializable]
    public class EngineParametersData
    {
        public float IgnitionTemperature;
        public float HeatTransferRate;
        public float FuelConsumptionRate;
        public float WindDirectionX;
        public float WindDirectionY;
        public float WindSpeed;
        public float SlopeEffectMultiplier;
        public float MoistureIgnitionThreshold;
        public float AmbientTemperature;
        public float CoolingRate;
        public float EvaporationRate;
        public float MinEquilibriumMoisture;
    }

    [Serializable]
    public class ScenarioData
    {
        public int    Version = 1;
        public string ScenarioName;
        public string CreatedUtc;
        public int    GridWidth;
        public int    GridHeight;
        public CellStateData[]    Cells;
        public EngineParametersData Engine;
    }

    /// <summary>
    /// Saves and loads simulation scenarios as human-readable JSON.
    /// Files written to Application.persistentDataPath/Scenarios/.
    /// </summary>
    public static class ScenarioSerializer
    {
        public static string ScenariosDirectory =>
            Path.Combine(Application.persistentDataPath, "Scenarios");

        public static string Save(SimulationGrid grid, SimulationEngine engine, string scenarioName)
        {
            Directory.CreateDirectory(ScenariosDirectory);

            var data = new ScenarioData
            {
                ScenarioName = scenarioName,
                CreatedUtc   = DateTime.UtcNow.ToString("o"),
                GridWidth    = grid.Width,
                GridHeight   = grid.Height,
                Cells        = ExtractCells(grid),
                Engine       = ExtractEngineParams(engine),
            };

            string filename = $"{scenarioName}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.json";
            string path     = Path.Combine(ScenariosDirectory, filename);
            File.WriteAllText(path, JsonUtility.ToJson(data, prettyPrint: true));
            Debug.Log($"[ScenarioSerializer] Saved: {path}");
            return path;
        }

        public static (SimulationGrid grid, EngineParametersData engineParams) Load(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException("Scenario file not found", path);

            var data = JsonUtility.FromJson<ScenarioData>(File.ReadAllText(path));

            if (data.Cells == null || data.Cells.Length != data.GridWidth * data.GridHeight)
                throw new InvalidDataException(
                    $"[ScenarioSerializer] Cell count mismatch: expected {data.GridWidth * data.GridHeight}, got {data.Cells?.Length ?? 0}");

            var grid = new SimulationGrid(data.GridWidth, data.GridHeight);
            for (int y = 0; y < data.GridHeight; y++)
                for (int x = 0; x < data.GridWidth; x++)
                {
                    var cd = data.Cells[y * data.GridWidth + x];
                    grid.SetCell(x, y, new CellState
                    {
                        Temperature = cd.Temperature,
                        FuelAmount  = cd.FuelAmount,
                        Moisture    = cd.Moisture,
                        Height      = cd.Height,
                        State       = cd.State,
                    });
                }

            return (grid, data.Engine);
        }

        public static void ApplyEngineParams(SimulationEngine engine, EngineParametersData p)
        {
            engine.IgnitionTemperature       = p.IgnitionTemperature;
            engine.HeatTransferRate          = p.HeatTransferRate;
            engine.FuelConsumptionRate       = p.FuelConsumptionRate;
            engine.WindDirection             = new Vector2(p.WindDirectionX, p.WindDirectionY);
            engine.WindSpeed                 = p.WindSpeed;
            engine.SlopeEffectMultiplier     = p.SlopeEffectMultiplier;
            engine.MoistureIgnitionThreshold = p.MoistureIgnitionThreshold;
            engine.AmbientTemperature        = p.AmbientTemperature;
            engine.CoolingRate               = p.CoolingRate;
            engine.EvaporationRate           = p.EvaporationRate;
            engine.MinEquilibriumMoisture    = p.MinEquilibriumMoisture;
        }

        private static CellStateData[] ExtractCells(SimulationGrid grid)
        {
            var cells = new CellStateData[grid.Width * grid.Height];
            for (int y = 0; y < grid.Height; y++)
                for (int x = 0; x < grid.Width; x++)
                {
                    var c = grid.GetCell(x, y);
                    cells[y * grid.Width + x] = new CellStateData
                    {
                        Temperature = c.Temperature,
                        FuelAmount  = c.FuelAmount,
                        Moisture    = c.Moisture,
                        Height      = c.Height,
                        State       = c.State,
                    };
                }
            return cells;
        }

        private static EngineParametersData ExtractEngineParams(SimulationEngine e) =>
            new EngineParametersData
            {
                IgnitionTemperature       = e.IgnitionTemperature,
                HeatTransferRate          = e.HeatTransferRate,
                FuelConsumptionRate       = e.FuelConsumptionRate,
                WindDirectionX            = e.WindDirection.x,
                WindDirectionY            = e.WindDirection.y,
                WindSpeed                 = e.WindSpeed,
                SlopeEffectMultiplier     = e.SlopeEffectMultiplier,
                MoistureIgnitionThreshold = e.MoistureIgnitionThreshold,
                AmbientTemperature        = e.AmbientTemperature,
                CoolingRate               = e.CoolingRate,
                EvaporationRate           = e.EvaporationRate,
                MinEquilibriumMoisture    = e.MinEquilibriumMoisture,
            };
    }
}
