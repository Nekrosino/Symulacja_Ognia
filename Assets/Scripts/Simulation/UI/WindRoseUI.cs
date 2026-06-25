using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using FireSimulation.Systems;

namespace FireSimulation.UI
{
    /// <summary>
    /// Compass wind rose widget. Drag handle to set wind direction and speed.
    /// Direction = angle from center to handle. Speed = distance from center / radius * MaxWindSpeed.
    /// Wires directly into SimulationEngine — replaces WindAngleSlider + WindSpeedSlider in SimulationUiController.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class WindRoseUI : MonoBehaviour, IDragHandler, IPointerClickHandler
    {
        [Header("References")]
        public SimulationEngine Engine;

        [Header("Settings")]
        public float MaxWindSpeed = 20f;

        [Header("Visual")]
        [Tooltip("Draggable handle RectTransform (child of this widget)")]
        public RectTransform Handle;
        public TextMeshProUGUI WindLabel;

        /// <summary>Fires when user changes wind: (normalizedDirection, speedMps)</summary>
        public event Action<Vector2, float> OnWindChanged;

        private RectTransform _rect;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
        }

        public void OnPointerClick(PointerEventData eventData) => HandleInput(eventData);
        public void OnDrag(PointerEventData eventData)         => HandleInput(eventData);

        private void HandleInput(PointerEventData eventData)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _rect, eventData.position, eventData.pressEventCamera, out Vector2 local))
                return;

            float radius    = _rect.rect.width * 0.5f;
            float magnitude = local.magnitude;

            // Clamp handle to circle boundary
            if (magnitude > radius)
                local = local.normalized * radius;

            float speed = (magnitude / radius) * MaxWindSpeed;
            Vector2 dir = magnitude > 0.01f ? local.normalized : Vector2.right;

            // Update handle visual
            if (Handle != null)
                Handle.anchoredPosition = local;

            // Apply to engine
            if (Engine != null)
            {
                Engine.WindDirection = dir;
                Engine.WindSpeed     = speed;
            }

            // Update label
            float degrees = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            if (degrees < 0f) degrees += 360f;
            if (WindLabel != null)
                WindLabel.text = $"Wind {degrees:F0}° @ {speed:F1} m/s";

            OnWindChanged?.Invoke(dir, speed);
        }
    }
}
