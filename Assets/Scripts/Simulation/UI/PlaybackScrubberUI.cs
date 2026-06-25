using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FireSimulation.Core;
using FireSimulation.Managers;
using FireSimulation.Recording;

namespace FireSimulation.UI
{
    /// <summary>
    /// Slider that seeks backward through SimulationRecorder snapshots.
    /// Automatically pauses simulation when user begins scrubbing.
    /// </summary>
    public class PlaybackScrubberUI : MonoBehaviour
    {
        [Header("References")]
        public SimulationTickManager TickManager;
        public SimulationRecorder Recorder;

        [Header("UI")]
        public Slider ScrubSlider;
        public TextMeshProUGUI ScrubLabel;

        private bool _ignoreSliderCallback;

        private void Start()
        {
            if (ScrubSlider != null)
                ScrubSlider.onValueChanged.AddListener(OnScrub);

            if (TickManager != null)
                TickManager.OnTickCompleted += HandleTickCompleted;
        }

        private void OnDestroy()
        {
            if (TickManager != null)
                TickManager.OnTickCompleted -= HandleTickCompleted;
        }

        private void HandleTickCompleted(int tick)
        {
            RefreshSliderRange();
        }

        private void OnScrub(float value)
        {
            if (_ignoreSliderCallback || Recorder == null || TickManager == null) return;
            if (Recorder.SnapshotCount == 0) return;

            // Pause before seeking
            if (TickManager.CurrentState == SimulationState.Running)
                TickManager.Pause();

            int index    = Mathf.RoundToInt(value);
            var snapshot = Recorder.GetSnapshot(index);
            int tick     = Recorder.GetSnapshotTick(index);

            if (snapshot == null) return;

            // Restore state bytes into current grid
            var grid = TickManager.Engine?.CurrentGrid;
            if (grid == null) return;

            for (int y = 0; y < grid.Height; y++)
                for (int x = 0; x < grid.Width; x++)
                {
                    var cell  = grid.GetCell(x, y);
                    cell.State = snapshot[y * grid.Width + x];
                    grid.SetCell(x, y, cell);
                }

            if (ScrubLabel != null)
                ScrubLabel.text = $"Tick: {tick} (snapshot {index + 1}/{Recorder.SnapshotCount})";
        }

        private void RefreshSliderRange()
        {
            if (ScrubSlider == null || Recorder == null) return;
            _ignoreSliderCallback = true;
            ScrubSlider.minValue = 0;
            ScrubSlider.maxValue = Mathf.Max(0, Recorder.SnapshotCount - 1);
            ScrubSlider.value    = Recorder.SnapshotCount - 1;
            _ignoreSliderCallback = false;
        }
    }
}
