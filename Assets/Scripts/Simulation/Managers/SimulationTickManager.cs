using System;
using System.Collections.Generic;
using UnityEngine;
using FireSimulation.Systems;
using FireSimulation.Core;

namespace FireSimulation.Managers
{
    public class SimulationTickManager : MonoBehaviour
    {
        [Header("Engine Reference")]
        public SimulationEngine Engine;

        [Header("Time Settings")]
        [Tooltip("How many real-time seconds equal one simulation tick")]
        public float TickRate = 0.5f;

        public SimulationState CurrentState { get; private set; } = SimulationState.Stopped;
        public int CurrentTick { get; private set; } = 0;

        /// <summary>Legacy event — kept for backward compatibility with existing subscribers.</summary>
        public event Action<int> OnTickCompleted;

        private float _timeTimer = 0f;
        private readonly List<ISimulationSystem> _systems = new List<ISimulationSystem>();

        // ── ISimulationSystem registration ────────────────────────────────────

        public void RegisterSystem(ISimulationSystem system)
        {
            if (system == null || _systems.Contains(system)) return;
            _systems.Add(system);
        }

        public void UnregisterSystem(ISimulationSystem system)
        {
            _systems.Remove(system);
        }

        // ── Unity update loop ─────────────────────────────────────────────────

        private void Update()
        {
            if (CurrentState != SimulationState.Running) return;
            if (Engine == null)
            {
                Debug.LogError("[SimulationTickManager] Engine is null! Stopping simulation.");
                CurrentState = SimulationState.Stopped;
                return;
            }

            _timeTimer += Time.deltaTime;
            while (_timeTimer >= TickRate)
            {
                Engine.Tick();
                _timeTimer -= TickRate;
                CurrentTick++;
                FireTickEvent();
            }
        }

        // ── Playback controls ─────────────────────────────────────────────────

        public void Play()  => CurrentState = SimulationState.Running;
        public void Pause() => CurrentState = SimulationState.Paused;

        public void Step()
        {
            if (CurrentState != SimulationState.Paused || Engine == null) return;
            Engine.Tick();
            CurrentTick++;
            FireTickEvent();
        }

        public void ResetSimulation()
        {
            CurrentState = SimulationState.Stopped;
            CurrentTick  = 0;
            _timeTimer   = 0f;
            Engine?.Reset();

            for (int i = 0; i < _systems.Count; i++)
                _systems[i].OnSimulationReset();
        }

        private void OnDestroy()
        {
            Engine?.Dispose();
        }

        // ── Internal ──────────────────────────────────────────────────────────

        private void FireTickEvent()
        {
            OnTickCompleted?.Invoke(CurrentTick);

            if (Engine?.CurrentGrid == null) return;
            for (int i = 0; i < _systems.Count; i++)
                _systems[i].OnSimulationTick(CurrentTick, Engine.CurrentGrid);
        }
    }
}
