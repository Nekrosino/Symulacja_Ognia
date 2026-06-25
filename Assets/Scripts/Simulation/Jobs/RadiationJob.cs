using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using FireSimulation.Core;
using FireSimulation.Systems;

namespace FireSimulation.Jobs
{
    // Sequential IJob — radiation has multi-source additive writes to shared targets, not safe to parallelize
    [BurstCompile]
    public struct RadiationJob : IJob
    {
        [ReadOnly] public NativeArray<CellState> Current;
        public NativeArray<CellState> Next;

        public int Width;
        public int Height;
        public int RadiationRadius;
        public float Emissivity;
        public float RadiationScale;
        public float MaxCellTemperature;

        public void Execute()
        {
            const float sigma = 5.67e-8f;

            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    var src = Current[y * Width + x];
                    if (src.State != SimulationEngine.STATE_BURNING
                     && src.State != SimulationEngine.STATE_BURNING_CROWN)
                        continue;

                    float Q = Emissivity * sigma * math.pow(src.Temperature, 4f) * RadiationScale;

                    for (int ry = -RadiationRadius; ry <= RadiationRadius; ry++)
                    {
                        for (int rx = -RadiationRadius; rx <= RadiationRadius; rx++)
                        {
                            if (rx == 0 && ry == 0) continue;
                            int tx = x + rx;
                            int ty = y + ry;
                            if (tx < 0 || tx >= Width || ty < 0 || ty >= Height) continue;

                            int ti  = ty * Width + tx;
                            var tgt = Next[ti];
                            if (tgt.State == SimulationEngine.STATE_BURNED_OUT) continue;

                            float distSq    = rx * rx + ry * ry;
                            float moistDamp = 1f - math.clamp(tgt.Moisture, 0f, 1f);
                            tgt.Temperature += Q / distSq * moistDamp;
                            tgt.Temperature  = math.min(tgt.Temperature, MaxCellTemperature);
                            Next[ti] = tgt;
                        }
                    }
                }
            }
        }
    }
}
