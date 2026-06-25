using System;
using System.Collections.Generic;
using UnityEngine;
using FireSimulation.Core;
using FireSimulation.Managers;
using FireSimulation.Systems;

namespace FireSimulation.Events
{
    /// <summary>
    /// Builds a severity-tagged timeline of significant wildfire events by diffing the grid
    /// state between consecutive ticks — ignitions, crown transitions, burnouts, peak intensity,
    /// and extinction are derived from cellular-automaton state changes.
    ///
    /// Other systems (e.g. <c>WeatherEventScheduler</c>) push entries directly via <see cref="Log"/>.
    /// </summary>
    [RequireComponent(typeof(SimulationTickManager))]
    public class SimulationEventLog : MonoBehaviour
    {
        [Header("References")]
        public SimulationTickManager TickManager;

        [Header("Options")]
        [Tooltip("Also echo every entry to the Unity console")]
        public bool MirrorToConsole = false;
        [Tooltip("Hard cap on retained entries; oldest dropped when exceeded")]
        public int MaxEntries = 10000;

        private readonly List<EventLogEntry> _entries = new List<EventLogEntry>();
        private byte[] _prevStates;

        private bool _firstIgnitionSeen;
        private int _peakActiveCells;
        private bool _hadFire;

        /// <summary>Raised for each new entry — wire UI panels here.</summary>
        public event Action<EventLogEntry> OnEntryLogged;

        public IReadOnlyList<EventLogEntry> Entries => _entries;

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

        public void Clear()
        {
            _entries.Clear();
            _prevStates = null;
            _firstIgnitionSeen = false;
            _peakActiveCells = 0;
            _hadFire = false;
        }

        /// <summary>Append a pre-built entry (used by external systems and internal detection).</summary>
        public void Log(EventLogEntry entry)
        {
            _entries.Add(entry);
            if (_entries.Count > MaxEntries) _entries.RemoveAt(0);
            if (MirrorToConsole) Debug.Log("[EventLog] " + entry);
            OnEntryLogged?.Invoke(entry);
        }

        private void HandleTick(int tick)
        {
            var grid = TickManager?.Engine?.CurrentGrid;
            if (grid == null) return;

            float simTime = tick * TickManager.TickRate;
            int cellCount = grid.Width * grid.Height;

            if (_prevStates == null || _prevStates.Length != cellCount)
            {
                _prevStates = new byte[cellCount];
                CaptureStates(grid, _prevStates);
                return; // need a baseline before diffing
            }

            int ignitions = 0, crownings = 0, burnouts = 0, activeCells = 0;

            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    int i = y * grid.Width + x;
                    byte prev = _prevStates[i];
                    byte now  = grid.GetCell(x, y).State;

                    if (now == SimulationEngine.STATE_BURNING || now == SimulationEngine.STATE_BURNING_CROWN)
                        activeCells++;

                    if (prev != now)
                    {
                        if (prev == SimulationEngine.STATE_NORMAL && now == SimulationEngine.STATE_BURNING)
                            ignitions++;
                        else if (prev == SimulationEngine.STATE_BURNING && now == SimulationEngine.STATE_BURNING_CROWN)
                            crownings++;
                        else if ((prev == SimulationEngine.STATE_BURNING || prev == SimulationEngine.STATE_BURNING_CROWN)
                                 && now == SimulationEngine.STATE_BURNED_OUT)
                            burnouts++;
                    }

                    _prevStates[i] = now;
                }
            }

            if (ignitions > 0)
            {
                if (!_firstIgnitionSeen)
                {
                    _firstIgnitionSeen = true;
                    Log(EventLogEntry.Warn(tick, simTime, SimulationEventType.FirstIgnition,
                        $"First ignition — {ignitions} cell(s) caught fire"));
                }
                else
                {
                    Log(EventLogEntry.Info(tick, simTime, SimulationEventType.Ignition,
                        $"{ignitions} cell(s) ignited"));
                }
            }

            if (crownings > 0)
                Log(EventLogEntry.Error(tick, simTime, SimulationEventType.CrownTransition,
                    $"{crownings} cell(s) transitioned to crown fire"));

            if (burnouts > 0)
                Log(EventLogEntry.Info(tick, simTime, SimulationEventType.BurnedOut,
                    $"{burnouts} cell(s) burned out"));

            if (activeCells > _peakActiveCells)
            {
                _peakActiveCells = activeCells;
                Log(EventLogEntry.Info(tick, simTime, SimulationEventType.PeakIntensity,
                    $"New peak active fire — {activeCells} cells"));
            }

            if (activeCells > 0) _hadFire = true;
            else if (_hadFire)
            {
                _hadFire = false;
                Log(EventLogEntry.Warn(tick, simTime, SimulationEventType.Extinguished,
                    "Fire extinguished — no active cells remain"));
            }
        }

        private static void CaptureStates(SimulationGrid grid, byte[] dst)
        {
            for (int y = 0; y < grid.Height; y++)
                for (int x = 0; x < grid.Width; x++)
                    dst[y * grid.Width + x] = grid.GetCell(x, y).State;
        }
    }
}
