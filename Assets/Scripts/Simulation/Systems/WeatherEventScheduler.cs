using System;
using UnityEngine;
using FireSimulation.Core;
using FireSimulation.Events;
using FireSimulation.Managers;

namespace FireSimulation.Systems
{
    /// <summary>
    /// Schedules and applies stochastic <see cref="WeatherEventType"/> perturbations during a run.
    /// Events fire on a memoryless (Poisson) basis derived from a mean-time-between-events, run for
    /// a sampled duration, then (for transient types) revert. Effects mutate the live engine wind
    /// and grid fuel-moisture only.
    ///
    /// Uses <see cref="System.Random"/> — like <see cref="SpottingModel"/>, seedable but not
    /// Burst-compatible; runs on the managed tick callback after the engine step completes.
    /// </summary>
    [RequireComponent(typeof(SimulationTickManager))]
    public class WeatherEventScheduler : MonoBehaviour
    {
        [Header("References")]
        public SimulationTickManager TickManager;
        [Tooltip("Optional — weather events are narrated here if assigned")]
        public SimulationEventLog EventLog;

        [Header("Scheduling")]
        public bool Enabled = true;
        [Tooltip("Mean number of ticks between weather events (memoryless)")]
        public float MeanTicksBetweenEvents = 40f;
        [Tooltip("0 = random seed each run")]
        public int Seed = 0;

        [Header("Effect magnitudes")]
        [Tooltip("Gust multiplies baseline wind speed by 1..(1+this)")]
        public float MaxGustFactor = 1.5f;
        [Tooltip("Max wind-bearing rotation per shift, degrees")]
        public float MaxShiftDegrees = 60f;
        [Tooltip("Moisture added per rain shower (fraction 0..1)")]
        public float RainMoisture = 0.25f;
        [Tooltip("Moisture added per humidity bump")]
        public float SpikeMoisture = 0.10f;
        [Tooltip("Moisture removed per drying spell")]
        public float DryingMoisture = 0.08f;

        private System.Random _rng;
        private float _baselineWindSpeed;
        private bool _baselineCaptured;

        private bool _transientActive;
        private int _transientEndTick;

        private static readonly WeatherEventType[] AllTypes = (WeatherEventType[])Enum.GetValues(typeof(WeatherEventType));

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

        private void HandleTick(int tick)
        {
            if (!Enabled) return;
            var engine = TickManager?.Engine;
            if (engine == null) return;

            // Lazy RNG init so a Seed assigned after AddComponent (e.g. by SimulationAutoSetup) is honoured.
            if (_rng == null)
                _rng = Seed == 0 ? new System.Random() : new System.Random(Seed);

            if (!_baselineCaptured)
            {
                _baselineWindSpeed = engine.WindSpeed;
                _baselineCaptured = true;
            }

            // End an in-flight transient effect.
            if (_transientActive && tick >= _transientEndTick)
            {
                engine.WindSpeed = _baselineWindSpeed;
                _transientActive = false;
            }

            // Memoryless arrival: per-tick probability ≈ 1/mean.
            float perTickProb = MeanTicksBetweenEvents > 0f ? 1f / MeanTicksBetweenEvents : 0f;
            if (_rng.NextDouble() >= perTickProb) return;

            var type = PickWeighted();
            var info = WeatherEventInfo.Of(type);
            int duration = info.MinDurationTicks +
                           _rng.Next(0, Mathf.Max(1, info.MaxDurationTicks - info.MinDurationTicks + 1));

            Apply(engine, type, info, duration, tick);
        }

        private WeatherEventType PickWeighted()
        {
            float total = 0f;
            foreach (var t in AllTypes) total += WeatherEventInfo.Of(t).Weight;
            double roll = _rng.NextDouble() * total;
            foreach (var t in AllTypes)
            {
                roll -= WeatherEventInfo.Of(t).Weight;
                if (roll <= 0) return t;
            }
            return WeatherEventType.WindGust;
        }

        private void Apply(SimulationEngine engine, WeatherEventType type, WeatherEventInfo info,
                           int duration, int tick)
        {
            string detail;
            switch (type)
            {
                case WeatherEventType.WindGust:
                {
                    if (_transientActive) return; // one transient at a time
                    float factor = 1f + (float)_rng.NextDouble() * (MaxGustFactor - 1f);
                    engine.WindSpeed = _baselineWindSpeed * factor;
                    StartTransient(tick, duration);
                    detail = $"wind ×{factor:0.00} for {duration} ticks";
                    break;
                }
                case WeatherEventType.Lull:
                {
                    if (_transientActive) return;
                    engine.WindSpeed = _baselineWindSpeed * 0.1f;
                    StartTransient(tick, duration);
                    detail = $"wind near-calm for {duration} ticks";
                    break;
                }
                case WeatherEventType.WindShift:
                {
                    float deg = (float)(_rng.NextDouble() * 2 - 1) * MaxShiftDegrees;
                    engine.WindDirection = Rotate(engine.WindDirection, deg);
                    detail = $"bearing rotated {deg:0}°";
                    break;
                }
                case WeatherEventType.RainShower:
                    AddMoisture(engine, RainMoisture);
                    detail = $"+{RainMoisture:0.00} fuel moisture domain-wide";
                    break;
                case WeatherEventType.MoistureSpike:
                    AddMoisture(engine, SpikeMoisture);
                    detail = $"+{SpikeMoisture:0.00} fuel moisture domain-wide";
                    break;
                case WeatherEventType.DryingSpell:
                    AddMoisture(engine, -DryingMoisture);
                    detail = $"-{DryingMoisture:0.00} fuel moisture domain-wide";
                    break;
                default:
                    return;
            }

            if (EventLog != null)
            {
                float simTime = tick * TickManager.TickRate;
                var severity = type == WeatherEventType.RainShower ? EventSeverity.Warn : EventSeverity.Info;
                EventLog.Log(new EventLogEntry
                {
                    Tick = tick,
                    SimTime = simTime,
                    Severity = severity,
                    Type = SimulationEventType.WeatherEvent,
                    Message = $"{info.Label} — {detail}"
                });
            }
        }

        private void StartTransient(int tick, int duration)
        {
            _transientActive = true;
            _transientEndTick = tick + duration;
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(r), sin = Mathf.Sin(r);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos).normalized;
        }

        private static void AddMoisture(SimulationEngine engine, float delta)
        {
            var grid = engine.CurrentGrid;
            if (grid == null) return;
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var c = grid.GetCell(x, y);
                    c.Moisture = Mathf.Clamp01(c.Moisture + delta);
                    grid.SetCell(x, y, c);
                }
            }
        }
    }
}
