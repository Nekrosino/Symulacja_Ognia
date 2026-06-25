using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FireSimulation.Systems;
using FireSimulation.Managers;

namespace FireSimulation.UI
{
    public class SimulationUiController : MonoBehaviour
    {
        [Header("Backend References")]
        public SimulationTickManager TickManager;
        public SimulationEngine Engine;

        [Header("Playback Controls")]
        public Button PlayButton;
        public Button PauseButton;
        public Button StepButton;
        public Button ResetButton;

        [Header("Speed Control")]
        [Tooltip("Slider value maps directly to TickRate in seconds (left=fast, right=slow)")]
        public Slider SpeedSlider;
        public TextMeshProUGUI SpeedLabel;

        [Header("Wind Control")]
        [Tooltip("0-360 degrees clockwise from East, mapped to unit vector")]
        public Slider WindAngleSlider;
        [Tooltip("Wind speed in m/s")]
        public Slider WindSpeedSlider;
        public TextMeshProUGUI WindLabel;

        [Header("Live Metrics")]
        public TextMeshProUGUI TickLabel;
        public TextMeshProUGUI ActiveFireLabel;
        public TextMeshProUGUI DestroyedLabel;
        public TextMeshProUGUI MaxTempLabel;

        private int _totalCells;

        private void Start()
        {
            if (TickManager == null || Engine == null)
            {
                Debug.LogError("[SimulationUiController] Missing TickManager or Engine reference.");
                enabled = false;
                return;
            }

            _totalCells = Engine.CurrentGrid.Width * Engine.CurrentGrid.Height;

            SpeedSlider.minValue = 0.01f;
            SpeedSlider.maxValue = 2.0f;
            SpeedSlider.value = TickManager.TickRate;
            SpeedSlider.onValueChanged.AddListener(OnSpeedChanged);

            WindAngleSlider.minValue = 0f;
            WindAngleSlider.maxValue = 360f;
            float initialAngle = Mathf.Atan2(Engine.WindDirection.y, Engine.WindDirection.x) * Mathf.Rad2Deg;
            WindAngleSlider.value = initialAngle < 0 ? initialAngle + 360f : initialAngle;
            WindAngleSlider.onValueChanged.AddListener(OnWindAngleChanged);

            WindSpeedSlider.minValue = 0f;
            WindSpeedSlider.maxValue = 20f;
            WindSpeedSlider.value = Engine.WindSpeed;
            WindSpeedSlider.onValueChanged.AddListener(OnWindSpeedChanged);

            PlayButton.onClick.AddListener(OnPlayClicked);
            PauseButton.onClick.AddListener(OnPauseClicked);
            StepButton.onClick.AddListener(OnStepClicked);
            ResetButton.onClick.AddListener(OnResetClicked);

            TickManager.OnTickCompleted += HandleTickCompleted;

            RefreshButtonStates();
            RefreshMetrics(0);
        }

        private void OnDestroy()
        {
            if (TickManager != null)
                TickManager.OnTickCompleted -= HandleTickCompleted;
        }

        private void OnSpeedChanged(float value)
        {
            TickManager.TickRate = value;
            if (SpeedLabel != null)
                SpeedLabel.text = $"Tick: {value:F2}s";
        }

        private void OnWindAngleChanged(float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            Engine.WindDirection = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            UpdateWindLabel();
        }

        private void OnWindSpeedChanged(float speed)
        {
            Engine.WindSpeed = speed;
            UpdateWindLabel();
        }

        private void UpdateWindLabel()
        {
            if (WindLabel != null)
                WindLabel.text = $"Wind {WindAngleSlider.value:F0}° @ {Engine.WindSpeed:F1} m/s";
        }

        private void OnPlayClicked()
        {
            TickManager.Play();
            RefreshButtonStates();
        }

        private void OnPauseClicked()
        {
            TickManager.Pause();
            RefreshButtonStates();
        }

        private void OnStepClicked()
        {
            TickManager.Step();
            RefreshButtonStates();
        }

        private void OnResetClicked()
        {
            TickManager.ResetSimulation();
            RefreshButtonStates();
            RefreshMetrics(0);
        }

        private void HandleTickCompleted(int tick)
        {
            RefreshButtonStates();
            RefreshMetrics(tick);
        }

        private void RefreshButtonStates()
        {
            bool running = TickManager.CurrentState == SimulationState.Running;
            bool paused  = TickManager.CurrentState == SimulationState.Paused;
            bool stopped = TickManager.CurrentState == SimulationState.Stopped;

            if (PlayButton  != null) PlayButton.interactable  = !running;
            if (PauseButton != null) PauseButton.interactable = running;
            if (StepButton  != null) StepButton.interactable  = paused;
            if (ResetButton != null) ResetButton.interactable = !stopped;
        }

        private void RefreshMetrics(int tick)
        {
            var grid = Engine.CurrentGrid;
            int burning = 0, burnedOut = 0;
            float maxTemp = 0f;

            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var cell = grid.GetCell(x, y);
                    if (cell.State == SimulationEngine.STATE_BURNING
                        || cell.State == SimulationEngine.STATE_BURNING_CROWN)
                    {
                        burning++;
                        if (cell.Temperature > maxTemp) maxTemp = cell.Temperature;
                    }
                    else if (cell.State == SimulationEngine.STATE_BURNED_OUT)
                    {
                        burnedOut++;
                    }
                }
            }

            float destroyedPct = _totalCells > 0 ? burnedOut / (float)_totalCells * 100f : 0f;

            if (TickLabel      != null) TickLabel.text      = $"Tick: {tick}";
            if (ActiveFireLabel!= null) ActiveFireLabel.text = $"Active Fires: {burning}";
            if (DestroyedLabel != null) DestroyedLabel.text  = $"Destroyed: {destroyedPct:F1}%";
            if (MaxTempLabel   != null) MaxTempLabel.text    = $"Max Temp: {maxTemp:F0} K";
        }
    }
}
