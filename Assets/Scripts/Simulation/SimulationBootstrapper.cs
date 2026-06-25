using UnityEngine;
using FireSimulation.Core;
using FireSimulation.Systems;
using FireSimulation.Managers;
using FireSimulation.Telemetry;
using FireSimulation.Generation;

namespace FireSimulation
{
    [RequireComponent(typeof(SimulationTickManager))]
    [RequireComponent(typeof(CsvTelemetryExporter))]
    public class SimulationBootstrapper : MonoBehaviour
    {
        [Header("Grid")]
        [SerializeField] private int _gridWidth  = 50;
        [SerializeField] private int _gridHeight = 50;

        [Header("Scenario Generator")]
        [Tooltip("Assign BiomeSettings assets (Create → Simulation → Biome). Leave null to use hardcoded defaults.")]
        [SerializeField] private BiomeSettings _forestBiome;
        [SerializeField] private BiomeSettings _clearingBiome;
        [SerializeField] private BiomeSettings _riverBiome;

        [Header("Perlin Noise")]
        [SerializeField] private float _perlinScale     = 0.08f;
        [SerializeField] private float _perlinThreshold = 0.5f;
        [SerializeField] private float _perlinOffsetX   = 42f;
        [SerializeField] private float _perlinOffsetY   = 7f;

        [Header("River")]
        [SerializeField] private bool _paintRiver   = true;
        [SerializeField] private int  _riverStartY  = 20;
        [SerializeField] private int  _riverEndY    = 23;

        [Header("Ignition")]
        [SerializeField] private int   _igniteX           = 5;
        [SerializeField] private int   _igniteY           = 5;
        [SerializeField] private float _ignitionTemp      = 1200f;
        [SerializeField] private bool  _autoPlay          = true;

        private void Start()
        {
            var grid = new SimulationGrid(_gridWidth, _gridHeight);

            if (_forestBiome != null)
            {
                var gen = new ScenarioGenerator(grid);
                gen.GenerateForest(
                    _forestBiome,
                    _clearingBiome ?? _forestBiome,
                    _perlinScale, _perlinThreshold,
                    _perlinOffsetX, _perlinOffsetY);

                if (_paintRiver && _riverBiome != null)
                    gen.PaintRiverHorizontal(_riverBiome, _riverStartY, _riverEndY);

                gen.IgniteCell(_igniteX, _igniteY, _ignitionTemp);
            }
            else
            {
                // Legacy fallback — uniform 50×50 grass grid
                Debug.LogWarning("[Bootstrapper] No BiomeSettings assigned — using hardcoded defaults.");
                for (int y = 0; y < _gridHeight; y++)
                    for (int x = 0; x < _gridWidth; x++)
                        grid.SetCell(x, y, new CellState
                        {
                            State       = SimulationEngine.STATE_NORMAL,
                            FuelAmount  = 100f,
                            Temperature = 293f,
                            Moisture    = 0.1f,
                        });

                if (grid.IsInBounds(_igniteX, _igniteY))
                    grid.SetCell(_igniteX, _igniteY, new CellState
                    {
                        State       = SimulationEngine.STATE_BURNING,
                        FuelAmount  = 100f,
                        Temperature = _ignitionTemp,
                        Moisture    = 0.1f,
                    });
            }

            var engine     = new SimulationEngine(grid);
            var tickManager = GetComponent<SimulationTickManager>();
            tickManager.Engine = engine;

            if (_autoPlay)
                tickManager.Play();

            Debug.Log($"[Bootstrapper] Grid {_gridWidth}×{_gridHeight}. CSV → {Application.persistentDataPath}");
        }
    }
}
