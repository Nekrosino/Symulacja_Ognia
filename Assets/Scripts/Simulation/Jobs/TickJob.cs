using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using FireSimulation.Core;
using FireSimulation.Systems;

namespace FireSimulation.Jobs
{
    [BurstCompile]
    public struct TickJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<CellState> Current;
        public NativeArray<CellState> Next;

        public int Width;
        public int Height;

        public float HeatTransferRate;
        public float FuelConsumptionRate;
        public float IgnitionTemperature;
        public float MoistureIgnitionThreshold;
        public float AmbientTemperature;
        public float CoolingRate;
        public float SlopeEffectMultiplier;
        public float WindSpeed;
        public float2 WindDirection;
        public float CrownRateOfSpreadMultiplier;
        public float CrownTemperatureThreshold;
        public float EvaporationRate;
        public float MinEquilibriumMoisture;
        public float MaxCellTemperature;

        public bool EnableMoistureDrying;
        public bool EnableCrownFire;

        public void Execute(int i)
        {
            int x = i % Width;
            int y = i / Width;

            var cur  = Current[i];
            var next = cur;

            // Combustion and fuel depletion
            if (cur.State == SimulationEngine.STATE_BURNING || cur.State == SimulationEngine.STATE_BURNING_CROWN)
            {
                next.FuelAmount -= FuelConsumptionRate;
                if (next.FuelAmount <= 0f)
                {
                    next.FuelAmount = 0f;
                    next.State = SimulationEngine.STATE_BURNED_OUT;
                }
            }

            float incomingHeat = 0f;
            float2 normWind = math.normalizesafe(WindDirection);

            // 8-directional neighbor scan — direction vectors computed inline (no static arrays, Burst-safe)
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;

                    int nx = x + dx;
                    int ny = y + dy;
                    if (nx < 0 || nx >= Width || ny < 0 || ny >= Height) continue;

                    var nb = Current[ny * Width + nx];
                    bool nbBurning = nb.State == SimulationEngine.STATE_BURNING
                                  || nb.State == SimulationEngine.STATE_BURNING_CROWN;
                    if (!nbBurning) continue;

                    // Heat flows from neighbor toward current cell: direction = (-dx, -dy)
                    float2 flowDir  = math.normalizesafe(new float2(-dx, -dy));
                    float  windDot  = math.dot(normWind, flowDir);
                    float  windMod  = 1f + windDot * WindSpeed;
                    float  dh       = cur.Height - nb.Height;
                    float  slopeMod = 1f + dh * SlopeEffectMultiplier;
                    float  composite = math.max(0f, windMod * slopeMod);

                    float crownMult = nb.State == SimulationEngine.STATE_BURNING_CROWN
                        ? CrownRateOfSpreadMultiplier : 1f;
                    incomingHeat += nb.Temperature * HeatTransferRate * composite * crownMult;

                    if (EnableMoistureDrying && cur.State == SimulationEngine.STATE_NORMAL)
                    {
                        float heatDelta    = math.max(0f, nb.Temperature - AmbientTemperature);
                        float resistFactor = 1f - math.clamp((cur.Moisture - 0.5f) * 2f, 0f, 1f);
                        next.Moisture -= EvaporationRate * heatDelta * resistFactor;
                        next.Moisture  = math.max(next.Moisture, MinEquilibriumMoisture);
                    }
                }
            }

            if (cur.State != SimulationEngine.STATE_BURNED_OUT)
            {
                float moistDamp = 1f - math.clamp(cur.Moisture, 0f, 1f);
                next.Temperature += incomingHeat * moistDamp;
                next.Temperature  = math.min(next.Temperature, MaxCellTemperature);
            }

            if (next.State == SimulationEngine.STATE_NORMAL
                && next.Temperature >= IgnitionTemperature
                && next.FuelAmount > 0f
                && next.Moisture < MoistureIgnitionThreshold)
            {
                next.State = SimulationEngine.STATE_BURNING;
            }

            if (EnableCrownFire
                && next.State == SimulationEngine.STATE_BURNING
                && next.Temperature >= CrownTemperatureThreshold)
            {
                next.State = SimulationEngine.STATE_BURNING_CROWN;
            }

            if (next.State == SimulationEngine.STATE_NORMAL || next.State == SimulationEngine.STATE_BURNED_OUT)
            {
                next.Temperature = math.lerp(next.Temperature, AmbientTemperature, CoolingRate);
            }

            Next[i] = next;
        }
    }
}
