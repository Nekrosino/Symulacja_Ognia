using UnityEngine;
using FireSimulation.Core;
using FireSimulation.Systems;
using FireSimulation.Managers;

namespace FireSimulation.Visuals
{
    /// <summary>
    /// Centralized VFX manager. Implements ISimulationSystem — register via SimulationTickManager.RegisterSystem().
    /// Emits fire and smoke particles at burning cell world positions each tick.
    /// Crown fire cells (STATE_BURNING_CROWN) get larger, brighter particles.
    ///
    /// INSPECTOR: disable Emission module on both ParticleSystems,
    ///            set Simulation Space = World, Max Particles ≥ 100,000.
    /// </summary>
    public class VfxManager : MonoBehaviour, ISimulationSystem
    {
        [Header("Simulation References")]
        public SimulationTickManager TickManager;
        public SimulationEngine Engine;

        [Header("Particle Systems")]
        public ParticleSystem FireSystem;
        public ParticleSystem SmokeSystem;

        [Header("Emission Parameters")]
        public int   FireParticlesPerTick  = 2;
        public int   SmokeParticlesPerTick = 1;
        public float BaseFireSize          = 0.8f;
        public float BaseSmokeSize         = 1.2f;
        [Tooltip("Temperature (K) at which size scaling reaches 100%")]
        public float ReferenceTemperature  = 1200f;
        public float CellWorldSize         = 1.0f;

        // Reuse across loop iterations — zero heap allocation
        private ParticleSystem.EmitParams _fireParams;
        private ParticleSystem.EmitParams _smokeParams;

        private void OnEnable()
        {
            if (TickManager != null) TickManager.RegisterSystem(this);
        }

        private void OnDisable()
        {
            if (TickManager != null) TickManager.UnregisterSystem(this);
        }

        // ── ISimulationSystem ─────────────────────────────────────────────────

        void ISimulationSystem.OnSimulationTick(int tick, SimulationGrid grid)
        {
            if (Engine == null) return;
            EmitParticles(grid);
        }

        void ISimulationSystem.OnSimulationReset()
        {
            FireSystem?.Clear();
            SmokeSystem?.Clear();
        }

        // ── Emission ──────────────────────────────────────────────────────────

        private void EmitParticles(SimulationGrid grid)
        {
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var cell = grid.GetCell(x, y);
                    bool burning = cell.State == SimulationEngine.STATE_BURNING
                                || cell.State == SimulationEngine.STATE_BURNING_CROWN;
                    if (!burning) continue;

                    float normalizedTemp = Mathf.Clamp01(cell.Temperature / ReferenceTemperature);
                    bool  isCrown        = cell.State == SimulationEngine.STATE_BURNING_CROWN;
                    float crownScale     = isCrown ? 1.8f : 1f;

                    Vector3 worldPos = GetWorldPosition(x, y, cell.Height);

                    if (FireSystem != null)
                    {
                        _fireParams.position      = worldPos;
                        _fireParams.startSize     = BaseFireSize  * (0.4f + normalizedTemp * 0.6f) * crownScale;
                        _fireParams.startLifetime = 1.0f + normalizedTemp * 0.8f;
                        FireSystem.Emit(_fireParams, FireParticlesPerTick * (isCrown ? 2 : 1));
                    }

                    if (SmokeSystem != null)
                    {
                        _smokeParams.position     = worldPos + Vector3.up * (cell.Height + BaseFireSize * 2f * crownScale);
                        _smokeParams.startSize    = BaseSmokeSize * (0.5f + normalizedTemp * 0.5f) * crownScale;
                        _smokeParams.startLifetime = 2.5f + normalizedTemp;
                        SmokeSystem.Emit(_smokeParams, SmokeParticlesPerTick);
                    }
                }
            }
        }

        /// <summary>Converts grid indices to world space. Grid centered at origin on XZ plane.</summary>
        public Vector3 GetWorldPosition(int gridX, int gridY, float heightOffset)
        {
            var grid = Engine.CurrentGrid;
            float wx = (gridX - grid.Width  * 0.5f) * CellWorldSize;
            float wz = (gridY - grid.Height * 0.5f) * CellWorldSize;
            return new Vector3(wx, heightOffset, wz);
        }
    }
}
