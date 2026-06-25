using UnityEngine;
using FireSimulation.Core;

namespace FireSimulation.Generation
{
    /// <summary>
    /// Applies a grayscale PNG heightmap (DEM) to a SimulationGrid.
    /// Pixel luminance 0→MinElevation, 255→MaxElevation.
    /// DEM and grid resolutions may differ — bilinear resampling applied automatically.
    ///
    /// IMPORTANT: The Texture2D must have Read/Write Enabled in Import Settings.
    /// </summary>
    [CreateAssetMenu(fileName = "NewDEM", menuName = "Simulation/DEM Importer")]
    public class DemImporter : ScriptableObject
    {
        [Tooltip("Grayscale heightmap. Must have Read/Write Enabled in import settings.")]
        public Texture2D HeightmapTexture;

        [Tooltip("Elevation (m) corresponding to black pixels (luminance 0)")]
        public float MinElevationMeters = 0f;

        [Tooltip("Elevation (m) corresponding to white pixels (luminance 1)")]
        public float MaxElevationMeters = 500f;

        /// <summary>
        /// Overwrites CellState.Height for every cell. Does not touch Fuel, Moisture, or State.
        /// </summary>
        public void ApplyToGrid(SimulationGrid grid)
        {
            if (HeightmapTexture == null)
            {
                Debug.LogError("[DemImporter] No heightmap texture assigned.");
                return;
            }
            if (!HeightmapTexture.isReadable)
            {
                Debug.LogError($"[DemImporter] Texture '{HeightmapTexture.name}' is not readable. Enable Read/Write in Import Settings.");
                return;
            }

            int texW = HeightmapTexture.width;
            int texH = HeightmapTexture.height;

            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    // Bilinear sample — map grid cell to texture UV
                    float u = (x + 0.5f) / grid.Width;
                    float v = (y + 0.5f) / grid.Height;

                    Color sample = HeightmapTexture.GetPixelBilinear(u, v);
                    float luminance = sample.grayscale;
                    float elevation = Mathf.Lerp(MinElevationMeters, MaxElevationMeters, luminance);

                    var cell  = grid.GetCell(x, y);
                    cell.Height = elevation;
                    grid.SetCell(x, y, cell);
                }
            }

            Debug.Log($"[DemImporter] Applied '{HeightmapTexture.name}' to {grid.Width}×{grid.Height} grid. " +
                      $"Elevation range: {MinElevationMeters}–{MaxElevationMeters} m.");
        }
    }
}
