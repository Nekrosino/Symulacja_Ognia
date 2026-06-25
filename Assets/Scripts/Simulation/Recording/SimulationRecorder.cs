using System.Collections.Generic;
using UnityEngine;
using FireSimulation.Core;
using FireSimulation.Managers;

namespace FireSimulation.Recording
{
    /// <summary>
    /// Captures periodic grid state snapshots into a fixed-size circular buffer.
    /// Snapshots store only the State byte per cell (1 byte/cell) to minimise memory.
    /// 512×512 grid × 200 snapshots ≈ 51 MB.
    /// </summary>
    public class SimulationRecorder : MonoBehaviour
    {
        [Header("References")]
        public SimulationTickManager TickManager;

        [Header("Recording")]
        [Tooltip("Capture a snapshot every N completed ticks")]
        public int SnapshotInterval = 5;
        [Tooltip("Maximum snapshots retained. Oldest discarded when full.")]
        public int MaxSnapshots = 200;

        private readonly Queue<byte[]>  _snapshots  = new Queue<byte[]>();
        private readonly Queue<int>     _tickStamps = new Queue<int>();
        private int _lastSnapshotTick = -1;

        public int SnapshotCount => _snapshots.Count;

        private void OnEnable()
        {
            if (TickManager == null)
                TickManager = GetComponent<SimulationTickManager>();
            if (TickManager != null)
                TickManager.OnTickCompleted += HandleTickCompleted;
        }

        private void OnDisable()
        {
            if (TickManager != null)
                TickManager.OnTickCompleted -= HandleTickCompleted;
        }

        private void HandleTickCompleted(int tick)
        {
            if (tick - _lastSnapshotTick < SnapshotInterval) return;
            if (TickManager?.Engine?.CurrentGrid == null) return;

            _lastSnapshotTick = tick;
            var snapshot = CompressState(TickManager.Engine.CurrentGrid, tick);

            while (_snapshots.Count >= MaxSnapshots)
            {
                _snapshots.Dequeue();
                _tickStamps.Dequeue();
            }

            _snapshots.Enqueue(snapshot);
            _tickStamps.Enqueue(tick);
        }

        /// <summary>
        /// Returns the state bytes at snapshot index (0 = oldest).
        /// </summary>
        public byte[] GetSnapshot(int index)
        {
            var arr = _snapshots.ToArray();
            if (index < 0 || index >= arr.Length) return null;
            return arr[index];
        }

        /// <summary>
        /// Returns the tick number corresponding to snapshot index.
        /// </summary>
        public int GetSnapshotTick(int index)
        {
            var arr = _tickStamps.ToArray();
            if (index < 0 || index >= arr.Length) return -1;
            return arr[index];
        }

        public void ClearSnapshots()
        {
            _snapshots.Clear();
            _tickStamps.Clear();
            _lastSnapshotTick = -1;
        }

        private static byte[] CompressState(SimulationGrid grid, int _tick)
        {
            var data = new byte[grid.Width * grid.Height];
            for (int y = 0; y < grid.Height; y++)
                for (int x = 0; x < grid.Width; x++)
                    data[y * grid.Width + x] = grid.GetCell(x, y).State;
            return data;
        }
    }
}
