using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FireSimulation.Core;
using FireSimulation.Systems;
using FireSimulation.Managers;
using FireSimulation.Generation;
using FireSimulation.Telemetry;
using FireSimulation.UI;
using FireSimulation.Visuals;
using FireSimulation.Events;
using FireSimulation.Analysis;
using FireSimulation.Recording;

namespace FireSimulation
{
    /// <summary>
    /// Drop on any empty GameObject. Simulation, grid visualizer, full UI build automatically.
    /// No inspector wiring. No particles (add VfxManager manually after Play).
    /// </summary>
    public class SimulationAutoSetup : MonoBehaviour
    {
        [Header("Grid")]
        public int GridWidth  = 60;
        public int GridHeight = 60;

        [Header("Terrain Generation")]
        public float PerlinScale     = 0.08f;
        public float PerlinThreshold = 0.5f;
        public float PerlinOffsetX   = 42f;
        public float PerlinOffsetY   = 7f;

        [Header("River")]
        public bool PaintRiver  = true;
        public int  RiverStartY = 25;
        public int  RiverEndY   = 28;

        [Header("Ignition")]
        public int   IgniteX      = 5;
        public int   IgniteY      = 5;
        public float IgnitionTemp = 1200f;

        [Header("Simulation")]
        public float TickRate = 0.3f;
        public bool  AutoPlay = true;
        public bool  UseBurst = true;

        [Header("Thermodynamics")]
        public float IgnitionTemperature  = 300f;
        public float HeatTransferRate     = 0.15f;
        public float FuelConsumptionRate  = 5f;
        public float SlopeEffectMultiplier = 2f;
        [Tooltip("Upper bound on cell temperature [K] — peak wildland flame ≈ 1473 K. Prevents Infinity/NaN.")]
        public float MaxCellTemperature   = 1473f;

        [Header("Wind (initial)")]
        [Tooltip("Degrees clockwise from East (0=East, 90=South, 180=West, 270=North)")]
        [Range(0f, 360f)]
        public float InitialWindAngle = 90f;
        [Range(0f, 20f)]
        public float InitialWindSpeed = 0f;

        [Header("Moisture")]
        [Range(0.1f, 1f)]
        public float MoistureIgnitionThreshold = 0.8f;
        [Tooltip("Default fuel moisture of the forest biome (fraction)")]
        [Range(0.01f, 0.6f)]
        public float ForestMoisture = 0.10f;

        [Header("Thermal Equilibration")]
        [Tooltip("Kelvin — 293 K = 20 °C")]
        public float AmbientTemperature = 293f;
        [Range(0f, 0.2f)]
        public float CoolingRate = 0.03f;

        [Header("Fuel Moisture Dynamics")]
        public bool  EnableMoistureDrying    = true;
        public float EvaporationRate         = 0.0005f;
        public float MinEquilibriumMoisture  = 0.01f;

        [Header("Radiative Heat Transfer")]
        public bool  EnableRadiation  = false;
        [Range(0f, 1f)]
        public float Emissivity       = 0.9f;
        public int   RadiationRadius  = 2;
        public float RadiationScale   = 2e-7f;

        [Header("Crown Fire")]
        public bool  EnableCrownFire              = false;
        [Tooltip("Kelvin")]
        public float CrownTemperatureThreshold    = 800f;
        public float CrownRateOfSpreadMultiplier  = 4f;

        [Header("Spotting Fire")]
        public bool EnableSpotting = false;

        [Header("Randomize Parameters (single run)")]
        [Tooltip("Fill wind/moisture/slope with random values before the run — mirrors the reference project's randomize button")]
        public bool RandomizeParameters = false;
        [Tooltip("0 = time-based seed each run; non-zero = reproducible randomization")]
        public int RandomizeSeed = 0;

        [Header("Analytics & Events")]
        [Tooltip("Severity-tagged event timeline (ignition, crown, burnout, extinction)")]
        public bool EnableEventLog = true;
        [Tooltip("Echo every event log entry to the Unity console")]
        public bool LogEventsToConsole = false;
        [Tooltip("Collect per-tick metric series for the run-end aggregate report")]
        public bool EnableResultRecorder = true;
        [Tooltip("Grid divided into N×N regions for the spatial burn breakdown")]
        public int ResultRegionDivisions = 4;
        [Tooltip("Capture grid snapshots and allow JSON replay export")]
        public bool EnableReplayRecording = false;
        [Tooltip("Capture a snapshot every N ticks")]
        public int ReplaySnapshotInterval = 5;
        [Tooltip("Stochastic weather perturbations (gusts, shifts, rain) scheduled by MTBF")]
        public bool EnableWeatherEvents = false;
        [Tooltip("Mean number of ticks between weather events")]
        public float WeatherMeanTicksBetweenEvents = 40f;
        [Tooltip("0 = random seed each run")]
        public int WeatherSeed = 0;

        // ── Runtime refs ─────────────────────────────────────────────────────
        private SimulationTickManager _tickManager;
        private SimulationEngine      _engine;
        private SimulationEventLog        _eventLog;
        private SimulationResultRecorder  _resultRecorder;
        private SimulationRecorder        _recorder;
        private ReplayExporter            _replayExporter;

        // ─────────────────────────────────────────────────────────────────────

        private void Awake()
        {
            if (RandomizeParameters) RandomizeParams();

            BuildSimulation();
            BuildAnalytics();
            BuildGridVisualizer();
            SetupCamera();
            BuildUI();
        }

        /// <summary>
        /// Fill the key physical parameters with random values for one run — the systematic
        /// counterpart of manually tweaking sliders. Mirrors the reference project's
        /// "randomize settings" button (randomInt/randomFloat over sensible ranges).
        /// </summary>
        private void RandomizeParams()
        {
            var rng = RandomizeSeed == 0 ? new System.Random() : new System.Random(RandomizeSeed);
            float RandF(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            InitialWindSpeed   = RandF(0f, 12f);
            InitialWindAngle   = RandF(0f, 360f);
            ForestMoisture     = RandF(0.03f, 0.35f);
            SlopeEffectMultiplier = RandF(0.5f, 3.5f);
            IgnitionTemp       = RandF(900f, 1400f);

            Debug.Log($"[AutoSetup] Randomized — wind {InitialWindSpeed:0.0} m/s @ {InitialWindAngle:0}°, " +
                      $"forest moisture {ForestMoisture:0.00}, slope× {SlopeEffectMultiplier:0.0}");
        }

        // ── Simulation ────────────────────────────────────────────────────────

        private void BuildSimulation()
        {
            _tickManager          = gameObject.AddComponent<SimulationTickManager>();
            _tickManager.TickRate = TickRate;
            gameObject.AddComponent<CsvTelemetryExporter>();

            var grid = new SimulationGrid(GridWidth, GridHeight);
            var gen  = new ScenarioGenerator(grid);
            gen.GenerateForest(MakeForestBiome(), MakeClearingBiome(),
                               PerlinScale, PerlinThreshold, PerlinOffsetX, PerlinOffsetY);
            if (PaintRiver) gen.PaintRiverHorizontal(MakeRiverBiome(), RiverStartY, RiverEndY);
            gen.IgniteCell(IgniteX, IgniteY, IgnitionTemp);

            float rad = InitialWindAngle * Mathf.Deg2Rad;

            _engine = new SimulationEngine(grid)
            {
                UseBurst                    = UseBurst,
                IgnitionTemperature         = IgnitionTemperature,
                HeatTransferRate            = HeatTransferRate,
                FuelConsumptionRate         = FuelConsumptionRate,
                SlopeEffectMultiplier       = SlopeEffectMultiplier,
                MaxCellTemperature          = MaxCellTemperature,
                WindDirection               = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)),
                WindSpeed                   = InitialWindSpeed,
                MoistureIgnitionThreshold   = MoistureIgnitionThreshold,
                AmbientTemperature          = AmbientTemperature,
                CoolingRate                 = CoolingRate,
                EnableMoistureDrying        = EnableMoistureDrying,
                EvaporationRate             = EvaporationRate,
                MinEquilibriumMoisture      = MinEquilibriumMoisture,
                EnableRadiation             = EnableRadiation,
                Emissivity                  = Emissivity,
                RadiationRadius             = RadiationRadius,
                RadiationScale              = RadiationScale,
                EnableCrownFire             = EnableCrownFire,
                CrownTemperatureThreshold   = CrownTemperatureThreshold,
                CrownRateOfSpreadMultiplier = CrownRateOfSpreadMultiplier,
                EnableSpotting              = EnableSpotting,
            };

            _tickManager.Engine = _engine;
            if (AutoPlay) _tickManager.Play();
            Debug.Log($"[AutoSetup] {GridWidth}×{GridHeight} grid. Burst={UseBurst}");
        }

        // ── Analytics, events, recording ──────────────────────────────────────

        private void BuildAnalytics()
        {
            // All three tick-driven systems live on the same GameObject as the tick
            // manager; each self-finds it in Awake/OnEnable, so field order is safe.
            if (EnableEventLog)
            {
                _eventLog = gameObject.AddComponent<SimulationEventLog>();
                _eventLog.TickManager     = _tickManager;
                _eventLog.MirrorToConsole = LogEventsToConsole;
            }

            if (EnableResultRecorder)
            {
                _resultRecorder = gameObject.AddComponent<SimulationResultRecorder>();
                _resultRecorder.TickManager      = _tickManager;
                _resultRecorder.RegionDivisions  = ResultRegionDivisions;
            }

            if (EnableWeatherEvents)
            {
                var weather = gameObject.AddComponent<WeatherEventScheduler>();
                weather.TickManager            = _tickManager;
                weather.EventLog               = _eventLog; // null-safe; logs if present
                weather.MeanTicksBetweenEvents = WeatherMeanTicksBetweenEvents;
                weather.Seed                   = WeatherSeed;
            }

            if (EnableReplayRecording)
            {
                _recorder = gameObject.AddComponent<SimulationRecorder>();
                _recorder.TickManager      = _tickManager;
                _recorder.SnapshotInterval = ReplaySnapshotInterval;

                _replayExporter = gameObject.AddComponent<ReplayExporter>();
                _replayExporter.Recorder   = _recorder;
                _replayExporter.GridWidth  = GridWidth;
                _replayExporter.GridHeight = GridHeight;
            }
        }

        /// <summary>
        /// Build the aggregate report, write JSON, and log a summary.
        /// Call from code, or right-click the component → "Export Result Report".
        /// </summary>
        [ContextMenu("Export Result Report")]
        public void ExportResultReport()
        {
            if (_resultRecorder == null)
            {
                Debug.LogWarning("[AutoSetup] Result recorder disabled — enable EnableResultRecorder.");
                return;
            }
            _resultRecorder.BuildAndExport();
        }

        /// <summary>
        /// Export recorded snapshots to a JSON replay file.
        /// Call from code, or right-click the component → "Export Replay JSON".
        /// </summary>
        [ContextMenu("Export Replay JSON")]
        public void ExportReplay()
        {
            if (_replayExporter == null)
            {
                Debug.LogWarning("[AutoSetup] Replay recording disabled — enable EnableReplayRecording.");
                return;
            }
            _replayExporter.Export();
        }

        // ── Grid visualizer ───────────────────────────────────────────────────

        private void BuildGridVisualizer()
        {
            var go = new GameObject("GridVisualizer");
            go.transform.SetParent(transform);
            go.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(90f, 0f, 0f));
            go.transform.localScale = Vector3.one;

            var mf  = go.AddComponent<MeshFilter>();
            var mr  = go.AddComponent<MeshRenderer>();
            mf.mesh = BuildQuadMesh(GridWidth, GridHeight);

            var shader = Shader.Find("Unlit/Texture")
                      ?? Shader.Find("Universal Render Pipeline/Unlit");
            mr.material = new Material(shader);

            go.AddComponent<GridVisualizer>(); // finds TickManager via FindObjectOfType in Start()
        }

        private static Mesh BuildQuadMesh(int w, int h)
        {
            float hw = w * 0.5f, hh = h * 0.5f;
            return new Mesh
            {
                vertices  = new[] { new Vector3(-hw,-hh,0), new Vector3(hw,-hh,0),
                                    new Vector3(hw, hh,0),  new Vector3(-hw,hh,0) },
                uv        = new[] { new Vector2(0,0), new Vector2(1,0),
                                    new Vector2(1,1), new Vector2(0,1) },
                triangles = new[] { 0,3,1, 1,3,2 },
            };
        }

        // ── Camera ────────────────────────────────────────────────────────────

        private void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            cam.orthographic        = true;
            cam.orthographicSize    = Mathf.Max(GridWidth, GridHeight) * 0.55f;
            cam.transform.position  = new Vector3(0f, 80f, 0f);
            cam.transform.rotation  = Quaternion.Euler(90f, 0f, 0f);
            cam.clearFlags          = CameraClearFlags.SolidColor;
            cam.backgroundColor     = new Color(0.05f, 0.05f, 0.05f);
        }

        // ── UI ────────────────────────────────────────────────────────────────

        private void BuildUI()
        {
            var canvasGO = new GameObject("SimulationCanvas");
            var canvas   = canvasGO.AddComponent<Canvas>();
            canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode        = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight  = 0.5f;
            canvasGO.AddComponent<GraphicRaycaster>();

            var uiCtrl = canvasGO.AddComponent<SimulationUiController>();
            BuildLeftPanel(canvasGO.transform, uiCtrl);
        }

        // ── Left panel: playback + wind + metrics ─────────────────────────────

        private void BuildLeftPanel(Transform canvasRoot, SimulationUiController uiCtrl)
        {
            var panel = MakePanel(canvasRoot, anchorLeft: true, width: 290f);
            float y = -16f;

            MakeLabel(panel, "FIRE SIMULATION", ref y, 260f, 15f, FontStyles.Bold, TextAlignmentOptions.Center);
            Space(ref y, 10f);
            Divider(panel, ref y, 260f);

            // Playback
            SectionHeader(panel, "PLAYBACK", ref y);
            var playBtn  = MakeButton(panel, "▶ Play",  new Vector2(-82f, y), new Vector2(72f, 30f));
            var pauseBtn = MakeButton(panel, "⏸ Pause", new Vector2(-3f,  y), new Vector2(72f, 30f));
            var stepBtn  = MakeButton(panel, "⏭ Step",  new Vector2(75f,  y), new Vector2(64f, 30f));
            Space(ref y, 34f);
            var resetBtn = MakeButton(panel, "↺  Reset Simulation", new Vector2(0f, y), new Vector2(248f, 30f));
            Space(ref y, 38f);
            Divider(panel, ref y, 260f);

            // Tick rate
            SectionHeader(panel, "TICK RATE", ref y);
            var speedSlider = MakeSlider(panel, ref y, 248f, 0.01f, 2f, TickRate);
            var speedLabel  = MakeLabel(panel, $"Tick: {TickRate:F2}s", ref y, 248f, 12f);
            Space(ref y, 6f);
            Divider(panel, ref y, 260f);

            // Wind
            SectionHeader(panel, "WIND CONTROL", ref y);

            MakeLabel(panel, "Direction (° from East)", ref y, 248f, 11f, anchor: TextAlignmentOptions.Left);
            var windAngleSlider = MakeSlider(panel, ref y, 248f, 0f, 360f, 90f);

            MakeLabel(panel, "Speed (m/s)", ref y, 248f, 11f, anchor: TextAlignmentOptions.Left);
            var windSpeedSlider = MakeSlider(panel, ref y, 248f, 0f, 20f, 0f);
            Space(ref y, 4f);

            // Compass row: label + rotating arrow
            var windLabel   = MakeLabel(panel, "Wind E @ 0.0 m/s", ref y, 180f, 12f,
                                        anchor: TextAlignmentOptions.Left, xOffset: -34f);
            var compassArrow = MakeLabel(panel, "➤", new Vector2(108f, y + 11f), new Vector2(30f, 24f), 20f,
                                         anchor: TextAlignmentOptions.Center);
            Space(ref y, 4f);
            Divider(panel, ref y, 260f);

            // Live metrics
            SectionHeader(panel, "LIVE METRICS", ref y);
            var tickLabel       = MakeLabel(panel, "Tick: 0",         ref y, 248f, 13f);
            var activeFireLabel = MakeLabel(panel, "Active Fires: 0",  ref y, 248f, 13f);
            var destroyedLabel  = MakeLabel(panel, "Destroyed: 0.0%",  ref y, 248f, 13f);
            var maxTempLabel    = MakeLabel(panel, "Max Temp: 0 K",    ref y, 248f, 13f);

            // Compass rotates with wind angle
            windAngleSlider.onValueChanged.AddListener(deg =>
                compassArrow.transform.localEulerAngles = new Vector3(0f, 0f, -deg));

            // Wire SimulationUiController (pre-created in BuildUI, passed as param)
            uiCtrl.TickManager      = _tickManager;
            uiCtrl.Engine           = _engine;
            uiCtrl.PlayButton       = playBtn;
            uiCtrl.PauseButton      = pauseBtn;
            uiCtrl.StepButton       = stepBtn;
            uiCtrl.ResetButton      = resetBtn;
            uiCtrl.SpeedSlider      = speedSlider;
            uiCtrl.SpeedLabel       = speedLabel;
            uiCtrl.WindAngleSlider  = windAngleSlider;
            uiCtrl.WindSpeedSlider  = windSpeedSlider;
            uiCtrl.WindLabel        = windLabel;
            uiCtrl.TickLabel        = tickLabel;
            uiCtrl.ActiveFireLabel  = activeFireLabel;
            uiCtrl.DestroyedLabel   = destroyedLabel;
            uiCtrl.MaxTempLabel     = maxTempLabel;
        }

        // ── UI factory helpers ────────────────────────────────────────────────

        private static RectTransform MakePanel(Transform canvasParent, bool anchorLeft, float width)
        {
            var go = new GameObject("ControlPanel", typeof(RectTransform));
            go.transform.SetParent(canvasParent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin        = anchorLeft ? new Vector2(0, 0) : new Vector2(1, 0);
            rt.anchorMax        = anchorLeft ? new Vector2(0, 1) : new Vector2(1, 1);
            rt.pivot            = anchorLeft ? new Vector2(0, 0.5f) : new Vector2(1, 0.5f);
            rt.sizeDelta        = new Vector2(width, 0);
            rt.anchoredPosition = Vector2.zero;
            go.AddComponent<Image>().color = new Color(0.05f, 0.05f, 0.08f, 0.88f);
            return rt;
        }

        private static Button MakeButton(RectTransform panel, string label, Vector2 pos, Vector2 size)
        {
            var go = new GameObject($"Btn_{label}", typeof(RectTransform));
            go.transform.SetParent(panel, false);
            SetAnchorTopCenter(go.GetComponent<RectTransform>(), pos, size);

            var img = go.AddComponent<Image>();
            img.color = new Color(0.2f, 0.2f, 0.3f, 1f);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var c = btn.colors;
            c.normalColor      = new Color(0.2f, 0.2f, 0.3f);
            c.highlightedColor = new Color(0.32f, 0.32f, 0.48f);
            c.pressedColor     = new Color(0.1f, 0.1f, 0.18f);
            btn.colors = c;

            var txtGO = new GameObject("Text", typeof(RectTransform));
            txtGO.transform.SetParent(go.transform, false);
            var txtRt = txtGO.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero; txtRt.anchorMax = Vector2.one; txtRt.sizeDelta = Vector2.zero;
            var tmp = txtGO.AddComponent<TextMeshProUGUI>();
            tmp.text      = label;
            tmp.fontSize  = 12f;
            tmp.color     = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            return btn;
        }

        private static Slider MakeSlider(RectTransform panel, ref float y, float width,
                                         float min, float max, float val)
        {
            var go = new GameObject("Slider", typeof(RectTransform));
            go.transform.SetParent(panel, false);
            SetAnchorTopCenter(go.GetComponent<RectTransform>(), new Vector2(0, y), new Vector2(width, 24f));
            y -= 28f;

            var slider = go.AddComponent<Slider>();

            var bg = Child(go.transform, "Background");
            bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one; bg.sizeDelta = Vector2.zero;
            var bgImg = bg.gameObject.AddComponent<Image>();
            bgImg.color = new Color(0.15f, 0.15f, 0.2f);

            var fa = Child(go.transform, "Fill Area");
            fa.anchorMin = new Vector2(0, 0.25f); fa.anchorMax = new Vector2(1, 0.75f);
            fa.offsetMin = new Vector2(5, 0); fa.offsetMax = new Vector2(-15, 0);

            var fill = Child(fa, "Fill");
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0, 1); fill.sizeDelta = new Vector2(10, 0);
            var fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.color = new Color(0.2f, 0.55f, 1f);

            var ha = Child(go.transform, "Handle Slide Area");
            ha.anchorMin = Vector2.zero; ha.anchorMax = Vector2.one;
            ha.offsetMin = new Vector2(10, 0); ha.offsetMax = new Vector2(-10, 0);

            var handle = Child(ha, "Handle");
            handle.sizeDelta = new Vector2(20, 0);
            handle.anchorMin = Vector2.zero; handle.anchorMax = new Vector2(0, 1);
            var handleImg = handle.gameObject.AddComponent<Image>();
            handleImg.color = new Color(0.85f, 0.85f, 0.95f);

            slider.fillRect      = fill;
            slider.handleRect    = handle;
            slider.targetGraphic = handleImg;
            slider.direction     = Slider.Direction.LeftToRight;
            slider.minValue      = min;
            slider.maxValue      = max;
            slider.value         = val;
            return slider;
        }

        // ref-y overloads
        private static TextMeshProUGUI MakeLabel(RectTransform panel, string text, ref float y, float width,
                                                  float fontSize = 13f,
                                                  FontStyles style = FontStyles.Normal,
                                                  TextAlignmentOptions anchor = TextAlignmentOptions.Left,
                                                  float xOffset = 0f)
        {
            var tmp = MakeLabel(panel, text, new Vector2(xOffset, y), new Vector2(width, 22f), fontSize, style, anchor);
            y -= 24f;
            return tmp;
        }

        // absolute-position overload
        private static TextMeshProUGUI MakeLabel(RectTransform panel, string text, Vector2 pos, Vector2 size,
                                                  float fontSize = 13f,
                                                  FontStyles style = FontStyles.Normal,
                                                  TextAlignmentOptions anchor = TextAlignmentOptions.Left)
        {
            var go = new GameObject($"Lbl", typeof(RectTransform));
            go.transform.SetParent(panel, false);
            SetAnchorTopCenter(go.GetComponent<RectTransform>(), pos, size);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text; tmp.fontSize = fontSize; tmp.fontStyle = style;
            tmp.color = Color.white; tmp.alignment = anchor;
            return tmp;
        }

        private static void SectionHeader(RectTransform panel, string text, ref float y)
        {
            Space(ref y, 4f);
            MakeLabel(panel, text, ref y, 240f, 10f, FontStyles.Bold, TextAlignmentOptions.Left);
            Space(ref y, -2f);
        }

        private static void Divider(RectTransform panel, ref float y, float width)
        {
            var go = new GameObject("Divider", typeof(RectTransform));
            go.transform.SetParent(panel, false);
            SetAnchorTopCenter(go.GetComponent<RectTransform>(), new Vector2(0, y), new Vector2(width, 1f));
            var img = go.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.12f);
            y -= 8f;
        }

        private static void Space(ref float y, float amount) => y -= amount;

        // ── Low-level rect helpers ────────────────────────────────────────────

        private static void SetAnchorTopCenter(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin        = new Vector2(0.5f, 1f);
            rt.anchorMax        = new Vector2(0.5f, 1f);
            rt.pivot            = new Vector2(0.5f, 1f);
            rt.sizeDelta        = size;
            rt.anchoredPosition = pos;
        }

        private static RectTransform Child(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        // ── Biome factories ───────────────────────────────────────────────────

        private BiomeSettings MakeForestBiome()
        {
            var b = ScriptableObject.CreateInstance<BiomeSettings>();
            b.BiomeName = "Forest"; b.DefaultFuel = 100f; b.DefaultMoisture = ForestMoisture;
            b.DefaultHeight = 0f; b.AmbientTemperature = 293f;
            return b;
        }

        private static BiomeSettings MakeClearingBiome()
        {
            var b = ScriptableObject.CreateInstance<BiomeSettings>();
            b.BiomeName = "Clearing"; b.DefaultFuel = 60f; b.DefaultMoisture = 0.05f;
            b.DefaultHeight = 0f; b.AmbientTemperature = 293f;
            return b;
        }

        private static BiomeSettings MakeRiverBiome()
        {
            var b = ScriptableObject.CreateInstance<BiomeSettings>();
            b.BiomeName = "River"; b.DefaultFuel = 0f; b.DefaultMoisture = 0.95f;
            b.DefaultHeight = -1f; b.AmbientTemperature = 288f;
            return b;
        }
    }
}
