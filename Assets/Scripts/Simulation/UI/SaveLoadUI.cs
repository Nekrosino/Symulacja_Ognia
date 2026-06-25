using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FireSimulation.Systems;
using FireSimulation.Managers;
using FireSimulation.Persistence;

namespace FireSimulation.UI
{
    /// <summary>
    /// HUD component for saving and loading scenarios.
    /// Save is only allowed when simulation is Stopped or Paused.
    /// </summary>
    public class SaveLoadUI : MonoBehaviour
    {
        [Header("References")]
        public SimulationTickManager TickManager;
        public SimulationEngine Engine;

        [Header("UI")]
        public Button SaveButton;
        public Button LoadButton;
        public TMP_InputField ScenarioNameInput;
        public TMP_InputField LoadPathInput;
        public TextMeshProUGUI StatusLabel;

        private void Start()
        {
            if (SaveButton != null) SaveButton.onClick.AddListener(OnSave);
            if (LoadButton != null) LoadButton.onClick.AddListener(OnLoad);
        }

        private void OnSave()
        {
            if (TickManager == null || Engine == null || Engine.CurrentGrid == null)
            {
                SetStatus("Missing references.");
                return;
            }
            if (TickManager.CurrentState == SimulationState.Running)
            {
                SetStatus("Pause before saving.");
                return;
            }

            string name = (ScenarioNameInput != null && !string.IsNullOrWhiteSpace(ScenarioNameInput.text))
                ? ScenarioNameInput.text.Trim()
                : "Scenario";

            string path = ScenarioSerializer.Save(Engine.CurrentGrid, Engine, name);
            SetStatus($"Saved: {System.IO.Path.GetFileName(path)}");
        }

        private void OnLoad()
        {
            if (LoadPathInput == null || string.IsNullOrWhiteSpace(LoadPathInput.text))
            {
                SetStatus("Enter file path to load.");
                return;
            }

            try
            {
                TickManager?.ResetSimulation();
                var (grid, engineParams) = ScenarioSerializer.Load(LoadPathInput.text.Trim());
                var newEngine = new SimulationEngine(grid);
                ScenarioSerializer.ApplyEngineParams(newEngine, engineParams);
                TickManager.Engine = newEngine;
                Engine = newEngine;
                SetStatus($"Loaded: {System.IO.Path.GetFileName(LoadPathInput.text)}");
            }
            catch (System.Exception e)
            {
                SetStatus($"Load failed: {e.Message}");
                Debug.LogError($"[SaveLoadUI] {e}");
            }
        }

        private void SetStatus(string msg)
        {
            if (StatusLabel != null) StatusLabel.text = msg;
        }
    }
}
