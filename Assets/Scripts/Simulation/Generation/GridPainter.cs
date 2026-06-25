using UnityEngine;
using FireSimulation.Core;
using FireSimulation.Systems;
using FireSimulation.Managers;

namespace FireSimulation.Generation
{
    /// <summary>
    /// Mouse-driven terrain painter. Raycasts onto the simulation ground plane and overwrites
    /// cell biomes. Only active when simulation is Stopped or Paused.
    /// Attach to the Camera GameObject or any active MonoBehaviour in the scene.
    /// </summary>
    public class GridPainter : MonoBehaviour
    {
        [Header("Simulation References")]
        public SimulationTickManager TickManager;
        public SimulationEngine Engine;

        [Header("Painting")]
        public BiomeSettings ActiveBiome;
        [Tooltip("Size of one grid cell in world units")]
        public float CellWorldSize = 1.0f;
        [Tooltip("Radius in cells — 0 = single cell, 1 = 3x3 brush")]
        [Range(0, 5)]
        public int BrushRadius = 0;

        [Header("Camera")]
        [Tooltip("Leave null to use Camera.main")]
        public Camera PaintCamera;

        private Camera _cam;

        private void Awake()
        {
            _cam = PaintCamera != null ? PaintCamera : Camera.main;
        }

        private void Update()
        {
            if (!CanPaint()) return;
            if (!Input.GetMouseButton(0)) return;

            Paint();
        }

        private void Paint()
        {
            if (_cam == null || ActiveBiome == null) return;

            Ray ray = _cam.ScreenPointToRay(Input.mousePosition);
            // Grid lives on the XZ plane at Y=0
            Plane groundPlane = new Plane(Vector3.up, Vector3.zero);

            if (!groundPlane.Raycast(ray, out float distance)) return;

            Vector3 hit = ray.GetPoint(distance);
            var grid = Engine.CurrentGrid;

            // Grid is centered at world origin
            int centerX = Mathf.FloorToInt(hit.x / CellWorldSize + grid.Width  * 0.5f);
            int centerY = Mathf.FloorToInt(hit.z / CellWorldSize + grid.Height * 0.5f);

            for (int dy = -BrushRadius; dy <= BrushRadius; dy++)
            {
                for (int dx = -BrushRadius; dx <= BrushRadius; dx++)
                {
                    int cx = centerX + dx;
                    int cy = centerY + dy;
                    if (!grid.IsInBounds(cx, cy)) continue;

                    grid.SetCell(cx, cy, new CellState
                    {
                        State       = SimulationEngine.STATE_NORMAL,
                        FuelAmount  = ActiveBiome.DefaultFuel,
                        Moisture    = ActiveBiome.DefaultMoisture,
                        Height      = ActiveBiome.DefaultHeight,
                        Temperature = ActiveBiome.AmbientTemperature,
                    });
                }
            }
        }

        private bool CanPaint()
        {
            if (TickManager == null || Engine == null || ActiveBiome == null) return false;
            return TickManager.CurrentState == SimulationState.Stopped
                || TickManager.CurrentState == SimulationState.Paused;
        }
    }
}
