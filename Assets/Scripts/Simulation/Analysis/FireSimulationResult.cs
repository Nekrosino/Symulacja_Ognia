using System;
using System.Collections.Generic;
using UnityEngine;
using FireSimulation.Core;
using FireSimulation.Systems;
using FireSimulation.Telemetry;

namespace FireSimulation.Analysis
{
    /// <summary>
    /// Run-end aggregate report: summary statistics, histograms, a correlation coefficient,
    /// a per-segment burned-area series, and auto-generated plain-language recommendations.
    ///
    /// Inputs are the per-tick <see cref="SimulationMetricsDTO"/> time-series collected during the run
    /// plus the final <see cref="SimulationGrid"/>.
    /// </summary>
    [Serializable]
    public class FireSimulationResult
    {
        // ── Coverage ──────────────────────────────────────────────────────────
        public int TotalCells;
        public int BurnedCells;
        public int ActiveCellsFinal;
        public int UnburnedFuelCells;
        public float PercentBurned;          // 0..100

        // ── Intensity ─────────────────────────────────────────────────────────
        public float MaxTemperature;      // max temperature in the FINAL grid (after cooling)
        public float PeakTemperature;     // max temperature reached at ANY point during the run
        public float AvgTemperatureFinal;
        public int PeakActiveCells;
        public float TimeToPeakSec;

        // ── Spread rate (cells newly burned per second, from the burned series) ─
        public float AvgSpreadRate;
        public float MaxSpreadRate;
        public float StdDevSpreadRate;

        // ── Duration ──────────────────────────────────────────────────────────
        public float TotalDurationSec;

        // ── Distributions ─────────────────────────────────────────────────────
        public int[] FinalTemperatureHistogram; // 30 buckets, bucket = TempBucketKelvin
        public int[] BurnedAreaPerSegment;       // cells burned per time segment, one bucket per SegmentSec

        // ── Relationships ─────────────────────────────────────────────────────
        public float CorrElapsedVsBurned;        // Pearson r(time, cumulative burned) — steadiness of spread

        // ── Spatial breakdown + guidance ──────────────────────────────────────
        public RegionStats[] Regions;
        public List<string> Recommendations = new List<string>();

        private const int TempBuckets = 30;
        private const float TempBucketKelvin = 100f;  // 0..3000 K
        private const float SegmentSec = 30f;

        public static FireSimulationResult Compute(
            IReadOnlyList<SimulationMetricsDTO> series,
            SimulationGrid finalGrid,
            int regionDivisions = 4)
        {
            var r = new FireSimulationResult();
            if (finalGrid == null) return r;

            r.ScanFinalGrid(finalGrid, regionDivisions);
            r.TotalDurationSec = series != null && series.Count > 0 ? series[series.Count - 1].TimeElapsed : 0f;

            if (series != null && series.Count > 0)
            {
                r.ComputePeak(series);
                r.ComputeSpreadStats(series);
                r.BurnedAreaPerSegment = BuildSegments(series);
                r.CorrElapsedVsBurned = Correlation(series);
            }

            r.Recommendations = BuildRecommendations(r);
            return r;
        }

        private void ScanFinalGrid(SimulationGrid grid, int divisions)
        {
            TotalCells = grid.Width * grid.Height;
            FinalTemperatureHistogram = new int[TempBuckets];

            divisions = Mathf.Max(1, divisions);
            var regions = new RegionStats[divisions * divisions];
            for (int ry = 0; ry < divisions; ry++)
                for (int rx = 0; rx < divisions; rx++)
                    regions[ry * divisions + rx] = new RegionStats { RegionX = rx, RegionY = ry };

            float totalTemp = 0f;
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var c = grid.GetCell(x, y);
                    totalTemp += c.Temperature;
                    if (c.Temperature > MaxTemperature) MaxTemperature = c.Temperature;

                    int tb = Mathf.Clamp((int)(c.Temperature / TempBucketKelvin), 0, TempBuckets - 1);
                    FinalTemperatureHistogram[tb]++;

                    bool burned  = c.State == SimulationEngine.STATE_BURNED_OUT;
                    bool active  = c.State == SimulationEngine.STATE_BURNING || c.State == SimulationEngine.STATE_BURNING_CROWN;
                    if (burned)  BurnedCells++;
                    if (active)  ActiveCellsFinal++;
                    if (c.State == SimulationEngine.STATE_NORMAL && c.FuelAmount > 0f) UnburnedFuelCells++;

                    int rx = Mathf.Min(divisions - 1, x * divisions / grid.Width);
                    int ry = Mathf.Min(divisions - 1, y * divisions / grid.Height);
                    ref RegionStats reg = ref regions[ry * divisions + rx];
                    reg.TotalCells++;
                    if (burned) reg.BurnedCells++;
                    if (c.Temperature > reg.PeakTemperature) reg.PeakTemperature = c.Temperature;
                }
            }

            for (int i = 0; i < regions.Length; i++)
                regions[i].BurnedFraction = regions[i].TotalCells > 0
                    ? (float)regions[i].BurnedCells / regions[i].TotalCells : 0f;

            Regions = regions;
            AvgTemperatureFinal = TotalCells > 0 ? totalTemp / TotalCells : 0f;
            PercentBurned = TotalCells > 0 ? 100f * BurnedCells / TotalCells : 0f;
        }

        private void ComputePeak(IReadOnlyList<SimulationMetricsDTO> series)
        {
            foreach (var s in series)
            {
                if (s.ActiveFireCells > PeakActiveCells)
                {
                    PeakActiveCells = s.ActiveFireCells;
                    TimeToPeakSec = s.TimeElapsed;
                }
                if (s.MaxTemperature > PeakTemperature)
                    PeakTemperature = s.MaxTemperature;
            }
        }

        private void ComputeSpreadStats(IReadOnlyList<SimulationMetricsDTO> series)
        {
            var rates = new List<float>(series.Count);
            for (int i = 1; i < series.Count; i++)
            {
                float dt = series[i].TimeElapsed - series[i - 1].TimeElapsed;
                if (dt <= 0f) continue;
                float dBurned = series[i].TotalBurnedCells - series[i - 1].TotalBurnedCells;
                rates.Add(dBurned / dt);
            }
            if (rates.Count == 0) return;

            float sum = 0f, max = 0f;
            foreach (var v in rates) { sum += v; if (v > max) max = v; }
            AvgSpreadRate = sum / rates.Count;
            MaxSpreadRate = max;

            float varSum = 0f;
            foreach (var v in rates) varSum += (v - AvgSpreadRate) * (v - AvgSpreadRate);
            StdDevSpreadRate = Mathf.Sqrt(varSum / rates.Count);
        }

        private static int[] BuildSegments(IReadOnlyList<SimulationMetricsDTO> series)
        {
            float duration = series[series.Count - 1].TimeElapsed;
            int segments = Mathf.Max(1, Mathf.CeilToInt(duration / SegmentSec));
            var burnedAtSeg = new int[segments];
            // record max cumulative burned observed within each segment window
            foreach (var s in series)
            {
                int seg = Mathf.Min(segments - 1, (int)(s.TimeElapsed / SegmentSec));
                if (s.TotalBurnedCells > burnedAtSeg[seg]) burnedAtSeg[seg] = s.TotalBurnedCells;
            }
            // convert cumulative to per-segment delta
            var perSeg = new int[segments];
            int prev = 0;
            for (int i = 0; i < segments; i++)
            {
                perSeg[i] = Mathf.Max(0, burnedAtSeg[i] - prev);
                prev = Mathf.Max(prev, burnedAtSeg[i]);
            }
            return perSeg;
        }

        private static float Correlation(IReadOnlyList<SimulationMetricsDTO> series)
        {
            int n = series.Count;
            if (n < 2) return 0f;
            double sx = 0, sy = 0, sxy = 0, sx2 = 0, sy2 = 0;
            foreach (var s in series)
            {
                double x = s.TimeElapsed;
                double y = s.TotalBurnedCells;
                sx += x; sy += y; sxy += x * y; sx2 += x * x; sy2 += y * y;
            }
            double num = n * sxy - sx * sy;
            double den = Math.Sqrt((n * sx2 - sx * sx) * (n * sy2 - sy * sy));
            return den == 0 ? 0f : (float)(num / den);
        }

        private static List<string> BuildRecommendations(FireSimulationResult r)
        {
            var recs = new List<string>();

            if (r.PercentBurned > 60f)
                recs.Add($"Spalono {r.PercentBurned:0.0}% obszaru — ekstremalne rozprzestrzenianie; sprawdź ciągłość paliwa i rozmieszczenie pasów przeciwpożarowych.");
            if (r.PeakTemperature >= 800f)
                recs.Add($"Temperatura szczytowa {r.PeakTemperature:0} K w zakresie pożaru koron — możliwe pochodnie/przerzuty ognia.");
            if (r.MaxSpreadRate > 0f && r.StdDevSpreadRate > r.AvgSpreadRate)
                recs.Add("Tempo rozprzestrzeniania silnie zmienne (σ > średnia) — prawdopodobnie porywisty wiatr lub wpływ terenu.");
            if (r.CorrElapsedVsBurned > 0.97f)
                recs.Add($"Niemal liniowy skumulowany przyrost spalenia (r={r.CorrElapsedVsBurned:0.00}) — stabilny front ograniczony paliwem, bez przyspieszania.");
            if (r.ActiveCellsFinal > 0)
                recs.Add($"{r.ActiveCellsFinal} komórek wciąż się pali na końcu — symulacja zakończona przed całkowitym wypaleniem; wydłuż czas.");
            if (r.UnburnedFuelCells > 0 && r.PercentBurned < 5f)
                recs.Add("Spalono bardzo mało przy obecnym paliwie — sprawdź źródło zapłonu, wilgotność lub próg wilgotności wygaśnięcia.");

            if (recs.Count == 0)
                recs.Add("Przebieg zakończony bez istotnych anomalii.");
            return recs;
        }
    }
}
