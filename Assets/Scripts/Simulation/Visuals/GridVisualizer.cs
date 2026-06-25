using UnityEngine;
using FireSimulation.Systems;
using FireSimulation.Managers;

namespace FireSimulation.Visuals
{
    [RequireComponent(typeof(MeshRenderer))]
    public class GridVisualizer : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SimulationTickManager _tickManager;
        
        [Header("Theme")]
        public VisualTheme Theme = new VisualTheme
        {
            UnburnedColor    = new Color32(34, 139, 34, 255),  // Forest Green
            BurningColor     = new Color32(255, 69,  0, 255),  // Red-Orange
            BurnedColor      = new Color32(50,  50, 50, 255),  // Charcoal
            HighMoistureTint = new Color32(30, 100,200, 255),  // River Blue
            CrownFireColor   = new Color32(255,220,  0, 255),  // Bright Yellow
        };

        [Tooltip("Moisture threshold above which cells render with HighMoistureTint (river/water)")]
        public float WaterDisplayThreshold = 0.8f;

        private Texture2D _texture;
        private Color32[] _pixelData;
        private MeshRenderer _meshRenderer;

        private void Start()
        {
            if (_tickManager == null)
            {
                _tickManager = GetComponent<SimulationTickManager>();
                if (_tickManager == null)
                    _tickManager = FindObjectOfType<SimulationTickManager>();
            }

            _meshRenderer = GetComponent<MeshRenderer>();

            if (_tickManager != null)
            {
                // Logic Hook 3: Event Subscription
                _tickManager.OnTickCompleted += HandleTickCompleted;

                if (_tickManager.Engine != null && _tickManager.Engine.CurrentGrid != null)
                {
                    // Logic Hook 1: Initialization
                    InitializeTexture(_tickManager.Engine.CurrentGrid.Width, _tickManager.Engine.CurrentGrid.Height);
                    HandleTickCompleted(0); // Render the initial state immediately
                }
            }
        }

        private void Update()
        {
            if (_texture == null && _tickManager != null && _tickManager.Engine != null && _tickManager.Engine.CurrentGrid != null)
            {
                HandleTickCompleted(0); // Catch up if engine was assigned after Start
            }
        }

        private void InitializeTexture(int width, int height)
        {
            _texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, // Point filtering prevents blurry gradients between cells
                wrapMode = TextureWrapMode.Clamp
            };

            // Logic Hook 2: Color Mapping Array
            _pixelData = new Color32[width * height];

            if (_meshRenderer != null && _meshRenderer.material != null)
            {
                _meshRenderer.material.mainTexture = _texture;
            }
        }

        private void HandleTickCompleted(int tick)
        {
            if (_tickManager == null || _tickManager.Engine == null || _tickManager.Engine.CurrentGrid == null) return;

            var grid = _tickManager.Engine.CurrentGrid;
            
            // Lazy Initialization (Handles execution order & runtime grid changes safely)
            if (_texture == null || _pixelData == null || _texture.width != grid.Width || _texture.height != grid.Height)
            {
                InitializeTexture(grid.Width, grid.Height);
            }

            // Logic Hook 3: The Render Loop
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var cell = grid.GetCell(x, y);
                    int index = y * grid.Width + x;

                    Color32 color;
                    if (cell.State == SimulationEngine.STATE_BURNING_CROWN)
                    {
                        color = Theme.CrownFireColor;
                    }
                    else if (cell.State == SimulationEngine.STATE_BURNING)
                    {
                        color = Theme.BurningColor;
                    }
                    else if (cell.State == SimulationEngine.STATE_BURNED_OUT)
                    {
                        color = Theme.BurnedColor;
                    }
                    else if (cell.Moisture >= WaterDisplayThreshold)
                    {
                        color = Theme.HighMoistureTint;
                    }
                    else
                    {
                        color = Color32.Lerp(Theme.UnburnedColor, Theme.HighMoistureTint, cell.Moisture);
                    }
                    _pixelData[index] = color;
                }
            }

            // Rule 1: SetPixels32 Push to GPU
            _texture.SetPixels32(_pixelData);
            _texture.Apply();
        }

        private void OnDestroy()
        {
            if (_tickManager != null) _tickManager.OnTickCompleted -= HandleTickCompleted;
            
            // Rule 2: Memory Leaks Cleanup
            if (_texture != null) Destroy(_texture);
        }
    }
}