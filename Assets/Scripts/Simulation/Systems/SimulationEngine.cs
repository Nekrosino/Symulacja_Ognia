using System;
using UnityEngine;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using FireSimulation.Core;
using FireSimulation.Jobs;

namespace FireSimulation.Systems
{
    [System.Serializable]
    public class SimulationEngine : IDisposable
    {
        private SimulationGrid _currentGrid;
        private SimulationGrid _nextGrid;
        private SimulationGrid _initialGrid;

        // Persistent NativeArrays — allocated once, reused every tick
        private NativeArray<CellState> _nativeCurrent;
        private NativeArray<CellState> _nativeNext;

        [Header("Thermodynamic Constants")]
        public float IgnitionTemperature = 300.0f;
        public float HeatTransferRate = 0.15f;
        public float FuelConsumptionRate = 5.0f;
        [Tooltip("Upper bound on cell temperature [K]. Peak wildland flame ≈ 1473 K (1200 °C). " +
                 "Prevents unbounded heat accumulation overflowing to Infinity/NaN.")]
        public float MaxCellTemperature = 1473f;

        public const byte STATE_NORMAL        = 0;
        public const byte STATE_BURNING       = 1;
        public const byte STATE_BURNED_OUT    = 2;
        public const byte STATE_BURNING_CROWN = 3;

        [Header("Environmental Modifiers")]
        public Vector2 WindDirection = new Vector2(1, 0).normalized;
        public float WindSpeed = 0.0f;
        public float SlopeEffectMultiplier = 2.0f;

        [Header("Moisture")]
        [Tooltip("Cells at or above this fraction cannot ignite")]
        public float MoistureIgnitionThreshold = 0.8f;

        [Header("Thermal Equilibration")]
        [Tooltip("Ambient air temperature in Kelvin (293 K = 20 °C)")]
        public float AmbientTemperature = 293f;
        [Range(0f, 1f)]
        [Tooltip("Fraction toward ambient temperature per tick for non-burning cells")]
        public float CoolingRate = 0.03f;

        [Header("Fuel Moisture Dynamics")]
        public bool EnableMoistureDrying = true;
        [Tooltip("Moisture lost per (K above ambient) per tick from burning neighbor")]
        public float EvaporationRate = 0.0005f;
        [Tooltip("Physical lower bound for dead fuel moisture (~1% for bone-dry)")]
        public float MinEquilibriumMoisture = 0.01f;

        [Header("Radiation")]
        public bool EnableRadiation = false;
        [Range(0f, 1f)]
        public float Emissivity = 0.9f;
        [Tooltip("Cells within this radius receive radiant heat")]
        public int RadiationRadius = 2;
        [Tooltip("Scaling factor — tune so radiation is physically comparable to convection at your grid resolution")]
        public float RadiationScale = 2e-7f;

        [Header("Crown Fire")]
        public bool EnableCrownFire = false;
        [Tooltip("Temperature threshold (K) above which burning cell transitions to crown fire")]
        public float CrownTemperatureThreshold = 800f;
        [Tooltip("Crown fire spreads this many times faster than surface fire")]
        public float CrownRateOfSpreadMultiplier = 4f;

        [Header("Spotting")]
        public bool EnableSpotting = false;
        public SpottingModel Spotting = new SpottingModel();

        [Header("Performance")]
        public bool UseBurst = true;

        private static readonly Vector2[,] DirectionVectors;

        static SimulationEngine()
        {
            DirectionVectors = new Vector2[3, 3];
            for (int ny = -1; ny <= 1; ny++)
                for (int nx = -1; nx <= 1; nx++)
                {
                    if (nx == 0 && ny == 0) continue;
                    DirectionVectors[nx + 1, ny + 1] = new Vector2(-nx, -ny).normalized;
                }
        }

        public SimulationEngine(SimulationGrid initialGrid)
        {
            if (initialGrid == null) throw new ArgumentNullException(nameof(initialGrid));
            _currentGrid = initialGrid;
            _nextGrid    = new SimulationGrid(initialGrid.Width, initialGrid.Height);
            _initialGrid = new SimulationGrid(initialGrid.Width, initialGrid.Height);
            for (int y = 0; y < initialGrid.Height; y++)
                for (int x = 0; x < initialGrid.Width; x++)
                {
                    var cell = initialGrid.GetCell(x, y);
                    _nextGrid.SetCell(x, y, cell);
                    _initialGrid.SetCell(x, y, cell);
                }
        }

        public SimulationGrid CurrentGrid => _currentGrid;

        public void Tick()
        {
            if (UseBurst)
                TickBurst();
            else
                TickManaged();

            // Spotting always runs on managed path (uses System.Random — not Burst-compatible)
            if (EnableSpotting && Spotting != null)
                Spotting.Apply(_currentGrid, _nextGrid, WindDirection, WindSpeed,
                               MoistureIgnitionThreshold, AmbientTemperature);

            // Double-buffer swap
            var tmp      = _currentGrid;
            _currentGrid = _nextGrid;
            _nextGrid    = tmp;
        }

        // ── Burst path ────────────────────────────────────────────────────────

        private void TickBurst()
        {
            int cellCount = _currentGrid.Width * _currentGrid.Height;
            InitNativeBuffers(cellCount);

            CopyGridToNative(_currentGrid, _nativeCurrent);

            new TickJob
            {
                Current                   = _nativeCurrent,
                Next                      = _nativeNext,
                Width                     = _currentGrid.Width,
                Height                    = _currentGrid.Height,
                HeatTransferRate          = HeatTransferRate,
                FuelConsumptionRate       = FuelConsumptionRate,
                IgnitionTemperature       = IgnitionTemperature,
                MoistureIgnitionThreshold = MoistureIgnitionThreshold,
                AmbientTemperature        = AmbientTemperature,
                CoolingRate               = CoolingRate,
                SlopeEffectMultiplier     = SlopeEffectMultiplier,
                WindSpeed                 = WindSpeed,
                WindDirection             = new float2(WindDirection.x, WindDirection.y),
                CrownRateOfSpreadMultiplier = CrownRateOfSpreadMultiplier,
                CrownTemperatureThreshold = CrownTemperatureThreshold,
                EvaporationRate           = EvaporationRate,
                MinEquilibriumMoisture    = MinEquilibriumMoisture,
                MaxCellTemperature        = MaxCellTemperature,
                EnableMoistureDrying      = EnableMoistureDrying,
                EnableCrownFire           = EnableCrownFire,
            }.Schedule(cellCount, 64).Complete();

            if (EnableRadiation)
            {
                new RadiationJob
                {
                    Current         = _nativeCurrent,
                    Next            = _nativeNext,
                    Width           = _currentGrid.Width,
                    Height          = _currentGrid.Height,
                    RadiationRadius = RadiationRadius,
                    Emissivity      = Emissivity,
                    RadiationScale  = RadiationScale,
                    MaxCellTemperature = MaxCellTemperature,
                }.Schedule().Complete();
            }

            CopyNativeToGrid(_nativeNext, _nextGrid);
        }

        // ── Managed path (unchanged logic) ────────────────────────────────────

        private void TickManaged()
        {
            int width  = _currentGrid.Width;
            int height = _currentGrid.Height;
            Vector2 normalizedWindDir = WindDirection.normalized;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    var cur  = _currentGrid.GetCell(x, y);
                    var next = cur;

                    if (cur.State == STATE_BURNING || cur.State == STATE_BURNING_CROWN)
                    {
                        next.FuelAmount -= FuelConsumptionRate;
                        if (next.FuelAmount <= 0f)
                        {
                            next.FuelAmount = 0f;
                            next.State = STATE_BURNED_OUT;
                        }
                    }

                    float incomingHeat = 0f;

                    for (int ny = -1; ny <= 1; ny++)
                    {
                        for (int nx = -1; nx <= 1; nx++)
                        {
                            if (nx == 0 && ny == 0) continue;
                            int nx2 = x + nx, ny2 = y + ny;
                            if (!_currentGrid.IsInBounds(nx2, ny2)) continue;

                            var nb = _currentGrid.GetCell(nx2, ny2);
                            bool nbBurning = nb.State == STATE_BURNING || nb.State == STATE_BURNING_CROWN;
                            if (!nbBurning) continue;

                            Vector2 flowDir  = DirectionVectors[nx + 1, ny + 1];
                            float windDot    = Vector2.Dot(normalizedWindDir, flowDir);
                            float windMod    = 1.0f + windDot * WindSpeed;
                            float dh         = cur.Height - nb.Height;
                            float slopeMod   = 1.0f + dh * SlopeEffectMultiplier;
                            float composite  = Mathf.Max(0f, windMod * slopeMod);

                            float crownMult = nb.State == STATE_BURNING_CROWN ? CrownRateOfSpreadMultiplier : 1f;
                            incomingHeat += nb.Temperature * HeatTransferRate * composite * crownMult;

                            if (EnableMoistureDrying && cur.State == STATE_NORMAL)
                            {
                                float heatDelta = Mathf.Max(0f, nb.Temperature - AmbientTemperature);
                                float resistFactor = 1f - Mathf.Clamp01((cur.Moisture - 0.5f) * 2f);
                                next.Moisture -= EvaporationRate * heatDelta * resistFactor;
                                next.Moisture  = Mathf.Max(next.Moisture, MinEquilibriumMoisture);
                            }
                        }
                    }

                    if (cur.State != STATE_BURNED_OUT)
                    {
                        float moistDamp = 1f - Mathf.Clamp01(cur.Moisture);
                        next.Temperature += incomingHeat * moistDamp;
                        next.Temperature  = Mathf.Min(next.Temperature, MaxCellTemperature);
                    }

                    if (next.State == STATE_NORMAL
                        && next.Temperature >= IgnitionTemperature
                        && next.FuelAmount > 0f
                        && next.Moisture < MoistureIgnitionThreshold)
                    {
                        next.State = STATE_BURNING;
                    }

                    if (EnableCrownFire
                        && next.State == STATE_BURNING
                        && next.Temperature >= CrownTemperatureThreshold)
                    {
                        next.State = STATE_BURNING_CROWN;
                    }

                    if (next.State == STATE_NORMAL || next.State == STATE_BURNED_OUT)
                    {
                        next.Temperature = Mathf.Lerp(next.Temperature, AmbientTemperature, CoolingRate);
                    }

                    _nextGrid.SetCell(x, y, next);
                }
            }

            if (EnableRadiation)
                ApplyRadiation();
        }

        private void ApplyRadiation()
        {
            const float sigma = 5.67e-8f;
            int width  = _currentGrid.Width;
            int height = _currentGrid.Height;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    var src = _currentGrid.GetCell(x, y);
                    if (src.State != STATE_BURNING && src.State != STATE_BURNING_CROWN) continue;

                    float Q = Emissivity * sigma * Mathf.Pow(src.Temperature, 4f) * RadiationScale;

                    for (int ry = -RadiationRadius; ry <= RadiationRadius; ry++)
                    {
                        for (int rx = -RadiationRadius; rx <= RadiationRadius; rx++)
                        {
                            if (rx == 0 && ry == 0) continue;
                            int tx = x + rx, ty = y + ry;
                            if (!_currentGrid.IsInBounds(tx, ty)) continue;

                            var tgt = _nextGrid.GetCell(tx, ty);
                            if (tgt.State == STATE_BURNED_OUT) continue;

                            float distSq    = rx * rx + ry * ry;
                            float moistDamp = 1f - Mathf.Clamp01(tgt.Moisture);
                            tgt.Temperature += Q / distSq * moistDamp;
                            tgt.Temperature  = Mathf.Min(tgt.Temperature, MaxCellTemperature);
                            _nextGrid.SetCell(tx, ty, tgt);
                        }
                    }
                }
            }
        }

        // ── NativeArray helpers ───────────────────────────────────────────────

        private void InitNativeBuffers(int cellCount)
        {
            if (_nativeCurrent.IsCreated && _nativeCurrent.Length == cellCount) return;

            if (_nativeCurrent.IsCreated) _nativeCurrent.Dispose();
            if (_nativeNext.IsCreated)    _nativeNext.Dispose();

            _nativeCurrent = new NativeArray<CellState>(cellCount, Allocator.Persistent);
            _nativeNext    = new NativeArray<CellState>(cellCount, Allocator.Persistent);
        }

        private static void CopyGridToNative(SimulationGrid grid, NativeArray<CellState> native)
        {
            int w = grid.Width;
            int h = grid.Height;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    native[y * w + x] = grid.GetCell(x, y);
        }

        private static void CopyNativeToGrid(NativeArray<CellState> native, SimulationGrid grid)
        {
            int w = grid.Width;
            int h = grid.Height;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    grid.SetCell(x, y, native[y * w + x]);
        }

        // ── Lifecycle ─────────────────────────────────────────────────────────

        public void Reset()
        {
            for (int y = 0; y < _initialGrid.Height; y++)
                for (int x = 0; x < _initialGrid.Width; x++)
                {
                    var orig = _initialGrid.GetCell(x, y);
                    _currentGrid.SetCell(x, y, orig);
                    _nextGrid.SetCell(x, y, orig);
                }
        }

        public void Dispose()
        {
            if (_nativeCurrent.IsCreated) _nativeCurrent.Dispose();
            if (_nativeNext.IsCreated)    _nativeNext.Dispose();
        }
    }
}
