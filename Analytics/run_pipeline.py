r"""One-command analytics pipeline.

Pulls the newest Unity telemetry CSV from the build's persistentDataPath
(LocalLow), copies it into data/raw/, processes it, and regenerates the
output plots. Removes the manual copy + manual notebook-run steps.

Usage:
    python run_pipeline.py                   # auto-pick newest SimLog_*.csv from LocalLow
    python run_pipeline.py path\to\file.csv  # use an explicit CSV
"""

import os
import sys
import glob
import json
import shutil

import matplotlib
matplotlib.use("Agg")  # no display — write files only
import matplotlib.pyplot as plt
import seaborn as sns

from data_processor import load_simulation_data, calculate_ros

# Unity Player settings → these define persistentDataPath on Windows.
COMPANY = "DefaultCompany"
PRODUCT = "Fire Simulation"

HERE = os.path.dirname(os.path.abspath(__file__))
RAW_DIR = os.path.join(HERE, "data", "raw")
OUT_DIR = os.path.join(HERE, "output")


def persistent_data_path() -> str:
    """Resolve Unity's Application.persistentDataPath on Windows."""
    return os.path.join(os.path.expanduser("~"), "AppData", "LocalLow", COMPANY, PRODUCT)


def newest_csv(folder: str) -> str | None:
    files = glob.glob(os.path.join(folder, "SimLog_*.csv"))
    return max(files, key=os.path.getmtime) if files else None


def newest_result_json(folder: str) -> str | None:
    files = glob.glob(os.path.join(folder, "FireResult_*.json"))
    return max(files, key=os.path.getmtime) if files else None


def resolve_source() -> str:
    # 1) explicit CLI arg
    if len(sys.argv) > 1:
        p = sys.argv[1]
        if not os.path.isfile(p):
            sys.exit(f"ERROR: file not found: {p}")
        return p
    # 2) newest in LocalLow
    pdp = persistent_data_path()
    src = newest_csv(pdp)
    if src:
        return src
    # 3) fall back to whatever is already in data/raw
    src = newest_csv(RAW_DIR)
    if src:
        print(f"NOTE: no CSV in LocalLow ({pdp}); using existing {os.path.basename(src)}")
        return src
    sys.exit(
        "ERROR: no SimLog_*.csv found.\n"
        f"  Looked in: {pdp}\n"
        f"        and: {RAW_DIR}\n"
        "  Run the Unity simulation first (CsvTelemetryExporter writes there)."
    )


def stage_into_raw(src: str) -> str:
    os.makedirs(RAW_DIR, exist_ok=True)
    dst = os.path.join(RAW_DIR, os.path.basename(src))
    if os.path.abspath(src) != os.path.abspath(dst):
        shutil.copy2(src, dst)
    # stable alias so notebooks/scripts can always point at one name
    shutil.copy2(dst, os.path.join(RAW_DIR, "SimLog_latest.csv"))
    return dst


def plot_fire_growth(data, output_path: str):
    sns.set_theme(style="whitegrid")
    fig, ax = plt.subplots(figsize=(10, 6))
    sns.lineplot(data=data, x="TimeElapsed", y="TotalBurnedCells",
                 color="#0072B2", linestyle="-", linewidth=2.5, ax=ax, label="Powierzchnia spalona")
    ax.set_title("Krzywa wzrostu pożaru (skumulowana powierzchnia spalona)", fontsize=14, pad=15, fontweight="bold")
    ax.set_xlabel("Czas (sekundy)", fontsize=12)
    ax.set_ylabel("Liczba spalonych komórek", fontsize=12)
    ax.set_ylim(bottom=0)
    ax.set_xlim(left=0, right=data["TimeElapsed"].max())
    plt.savefig(output_path, dpi=300, bbox_inches="tight")
    plt.close(fig)


def plot_intensity_metrics(data, output_path: str):
    sns.set_theme(style="whitegrid")
    fig, ax1 = plt.subplots(figsize=(10, 6))
    color_spread = "#009E73"
    color_temp = "#D55E00"

    ax1.set_xlabel("Czas (sekundy)", fontsize=12)
    ax1.set_ylabel("Tempo rozprzestrzeniania (komórki/s)", fontsize=12, color=color_spread)
    line1 = ax1.plot(data["TimeElapsed"], data["RateOfSpread"],
                     color=color_spread, linestyle="-", linewidth=2.5, label="Tempo rozprzestrzeniania")
    ax1.tick_params(axis="y", labelcolor=color_spread)

    ax2 = ax1.twinx()
    ax2.set_ylabel("Temperatura maksymalna (K)", fontsize=12, color=color_temp)
    line2 = ax2.plot(data["TimeElapsed"], data["MaxTemperature"],
                     color=color_temp, linestyle="--", linewidth=2.5, label="Temperatura maksymalna")
    ax2.tick_params(axis="y", labelcolor=color_temp)

    ax1.set_title("Intensywność pożaru a tempo rozprzestrzeniania", fontsize=14, pad=15, fontweight="bold")
    ax1.set_xlim(left=0, right=data["TimeElapsed"].max())

    lines = line1 + line2
    ax1.legend(lines, [l.get_label() for l in lines], loc="center right")
    plt.savefig(output_path, dpi=300, bbox_inches="tight")
    plt.close(fig)


# ── single-run statistics dashboard (from FireResult JSON) ───────────────────

def plot_temp_histogram(res: dict, out: str):
    hist = res.get("FinalTemperatureHistogram") or []
    sns.set_theme(style="whitegrid")
    fig, ax = plt.subplots(figsize=(10, 6))
    bucket_k = 100  # FireSimulationResult.TempBucketKelvin
    xs = [i * bucket_k for i in range(len(hist))]
    ax.bar(xs, hist, width=bucket_k * 0.9, color="#D55E00", align="edge")
    ax.set_title("Rozkład temperatury końcowej", fontsize=14, fontweight="bold", pad=12)
    ax.set_xlabel("Przedział temperatury (K)", fontsize=12)
    ax.set_ylabel("Liczba komórek", fontsize=12)
    ax.set_yscale("log")  # background-ambient cells dominate
    plt.savefig(out, dpi=300, bbox_inches="tight"); plt.close(fig)


def plot_burned_per_segment(res: dict, out: str):
    seg = res.get("BurnedAreaPerSegment") or []
    sns.set_theme(style="whitegrid")
    fig, ax = plt.subplots(figsize=(10, 6))
    xs = list(range(len(seg)))
    ax.plot(xs, seg, color="#0072B2", linewidth=2.5, marker="o")
    ax.set_title("Powierzchnia spalona na segment czasu (przepustowość)", fontsize=14, fontweight="bold", pad=12)
    ax.set_xlabel("Segment (po 30 s)", fontsize=12)
    ax.set_ylabel("Nowo spalone komórki", fontsize=12)
    ax.set_ylim(bottom=0)
    plt.savefig(out, dpi=300, bbox_inches="tight"); plt.close(fig)


def plot_state_doughnut(res: dict, out: str):
    total = res.get("TotalCells", 0) or 0
    burned = res.get("BurnedCells", 0) or 0
    active = res.get("ActiveCellsFinal", 0) or 0
    unburned = res.get("UnburnedFuelCells", 0) or 0
    other = max(0, total - burned - active - unburned)  # river / no-fuel cells
    vals = [burned, active, unburned, other]
    labels = ["Wypalone", "Wciąż się palą", "Niespalone paliwo", "Brak paliwa / woda"]
    colors = ["#333333", "#D55E00", "#009E73", "#56B4E9"]
    keep = [(v, l, c) for v, l, c in zip(vals, labels, colors) if v > 0]
    vals, labels, colors = [list(t) for t in zip(*keep)] if keep else ([1], ["brak"], ["#999"])
    sns.set_theme(style="white")
    fig, ax = plt.subplots(figsize=(7, 7))
    ax.pie(vals, labels=labels, colors=colors, autopct="%1.1f%%", startangle=90,
           wedgeprops=dict(width=0.42, edgecolor="white"))
    ax.set_title("Rozkład stanów komórek (końcowy)", fontsize=14, fontweight="bold", pad=12)
    plt.savefig(out, dpi=300, bbox_inches="tight"); plt.close(fig)


def plot_region_utilization(res: dict, out: str):
    regions = res.get("Regions") or []
    if not regions:
        return False
    labels = [f"({r.get('RegionX')},{r.get('RegionY')})" for r in regions]
    fracs = [100.0 * (r.get("BurnedFraction") or 0) for r in regions]
    sns.set_theme(style="whitegrid")
    fig, ax = plt.subplots(figsize=(8, max(4, len(regions) * 0.3)))
    ax.barh(labels, fracs, color="#CC79A7")
    ax.set_title("Udział spalenia wg regionu", fontsize=14, fontweight="bold", pad=12)
    ax.set_xlabel("Spalono (%)", fontsize=12); ax.set_ylabel("Region (x,y)", fontsize=12)
    ax.set_xlim(0, 100)
    plt.savefig(out, dpi=300, bbox_inches="tight"); plt.close(fig)
    return True


PL_COLS = {
    "TimeElapsed": "Czas",
    "ActiveFireCells": "Aktywny ogień",
    "TotalBurnedCells": "Spalone",
    "MaxTemperature": "Temp. maks.",
    "AverageTemperature": "Temp. średnia",
    "RateOfSpread": "Tempo rozprz.",
}


def plot_correlation_matrix(df, out: str):
    """Macierz korelacji Pearsona między zmiennymi telemetrii przebiegu."""
    cols = [c for c in PL_COLS if c in df.columns]
    corr = df[cols].corr()
    corr_pl = corr.rename(index=PL_COLS, columns=PL_COLS)
    sns.set_theme(style="white")
    fig, ax = plt.subplots(figsize=(8, 7))
    sns.heatmap(corr_pl, annot=True, fmt=".2f", cmap="coolwarm", vmin=-1, vmax=1,
                square=True, cbar_kws={"label": "Korelacja Pearsona (r)"}, ax=ax)
    ax.set_title("Macierz korelacji zmiennych przebiegu", fontsize=14, fontweight="bold", pad=12)
    plt.savefig(out, dpi=300, bbox_inches="tight"); plt.close(fig)
    return corr


def top_correlations(corr, k: int = 4):
    """Najsilniejsze pary korelacji (górny trójkąt, bez przekątnej)."""
    pairs = []
    cols = list(corr.columns)
    for i in range(len(cols)):
        for j in range(i + 1, len(cols)):
            r = corr.iloc[i, j]
            if r == r:  # not NaN
                pairs.append((abs(r), r, cols[i], cols[j]))
    pairs.sort(reverse=True)
    return pairs[:k]


def intro_section() -> list[str]:
    return [
        "## O symulacji — co bada\n",
        "Naukowy model rozprzestrzeniania pożaru lasu (automat komórkowy z podwójnym buforowaniem). "
        "Każda komórka (1 m²) ma temperaturę, paliwo, wilgotność, wysokość i stan "
        "(NORMAL → BURNING → BURNED_OUT, opcjonalnie BURNING_CROWN).\n",
        "**Modele fizyczne:** Rothermel (1972, ROS), Anderson (1982, paliwa NFFL), "
        "Van Wagner (1977, pożar koron), Albini (1983, przerzuty ognia), promieniowanie Stefana-Boltzmanna.\n",
        "**Bada wpływ** wiatru (prędkość/kierunek), wilgotności paliwa, nachylenia terenu i typu paliwa "
        "na **zasięg, prędkość i intensywność** frontu pożaru.\n",
    ]


def write_single_report(res: dict, plots: list[str], out: str, corr=None):
    lines = ["# Symulacja pożaru — raport pojedynczego przebiegu\n"]
    lines += intro_section()
    lines.append("## Podsumowanie\n")
    fields = [
        ("Procent spalenia", f"{res.get('PercentBurned', 0):.1f}%"),
        ("Komórki spalone", f"{res.get('BurnedCells', 0)} / {res.get('TotalCells', 0)}"),
        ("Szczyt aktywnego ognia", f"{res.get('PeakActiveCells', 0)} @ {res.get('TimeToPeakSec', 0):.1f} s"),
        ("Średnie tempo rozprzestrzeniania", f"{res.get('AvgSpreadRate', 0):.2f} komórek/s"),
        ("Maks. tempo rozprzestrzeniania", f"{res.get('MaxSpreadRate', 0):.2f} komórek/s"),
        ("Odchylenie tempa (σ)", f"{res.get('StdDevSpreadRate', 0):.2f} komórek/s"),
        ("Temperatura szczytowa (cały przebieg)", f"{res.get('PeakTemperature', 0):.0f} K"),
        ("Temperatura końcowa (maks.)", f"{res.get('MaxTemperature', 0):.0f} K"),
        ("Czas trwania", f"{res.get('TotalDurationSec', 0):.1f} s"),
        ("Korelacja (czas vs spalone)", f"{res.get('CorrElapsedVsBurned', 0):.3f}"),
    ]
    lines.append("| Metryka | Wartość |")
    lines.append("| --- | --- |")
    for k, v in fields:
        lines.append(f"| {k} | {v} |")
    lines.append("")
    if corr is not None:
        lines.append("## Korelacje\n")
        lines.append("Najsilniejsze zależności między zmiennymi przebiegu (r Pearsona):\n")
        for _, r, a, b in top_correlations(corr):
            kind = "dodatnia" if r > 0 else "ujemna"
            lines.append(f"- **{PL_COLS.get(a, a)} ↔ {PL_COLS.get(b, b)}**: r = {r:.2f} ({kind})")
        lines.append("")

    lines.append("## Rekomendacje\n")
    for r in res.get("Recommendations") or ["(brak)"]:
        lines.append(f"- {r}")
    lines.append("\n## Wykresy\n")
    for p in plots:
        rel = os.path.relpath(p, os.path.dirname(out)).replace("\\", "/")
        lines.append(f"![{os.path.basename(p)}]({rel})\n")
    with open(out, "w", encoding="utf-8") as f:
        f.write("\n".join(lines))


def build_dashboard(src_folder: str, df):
    """Render the per-run statistics dashboard from the newest FireResult JSON."""
    # Correlation matrix is built from the CSV telemetry — available even without a result JSON.
    cm = os.path.join(OUT_DIR, "stat_correlation_matrix.png")
    corr = plot_correlation_matrix(df, cm)

    jf = newest_result_json(src_folder) or newest_result_json(RAW_DIR)
    if not jf:
        print("Dashboard  : no FireResult_*.json found (enable EnableResultRecorder in Unity) — skipped.")
        print(f"  {cm}")
        return
    res = json.load(open(jf, encoding="utf-8-sig"))  # Unity writes a UTF-8 BOM
    print(f"Result JSON: {jf}")

    th = os.path.join(OUT_DIR, "stat_temp_histogram.png");   plot_temp_histogram(res, th)
    bs = os.path.join(OUT_DIR, "stat_burned_segments.png");  plot_burned_per_segment(res, bs)
    sd = os.path.join(OUT_DIR, "stat_state_doughnut.png");   plot_state_doughnut(res, sd)
    plots = [cm, th, bs, sd]
    ru = os.path.join(OUT_DIR, "stat_region_burn.png")
    if plot_region_utilization(res, ru):
        plots.append(ru)

    report = os.path.join(OUT_DIR, "report.md")
    write_single_report(res, plots, report, corr=corr)
    print("Dashboard  :")
    for p in plots + [report]:
        print(f"  {p}")


def main():
    src = resolve_source()
    print(f"Source CSV : {src}")
    staged = stage_into_raw(src)
    print(f"Staged to  : {staged}")

    df = load_simulation_data(staged)
    df = calculate_ros(df)
    print(f"Loaded     : {df.shape[0]} rows, {df.shape[1]} cols")

    os.makedirs(OUT_DIR, exist_ok=True)
    growth = os.path.join(OUT_DIR, "fire_growth_curve.png")
    intensity = os.path.join(OUT_DIR, "intensity_correlation.png")
    plot_fire_growth(df, growth)
    plot_intensity_metrics(df, intensity)
    print("Plots      :")
    print(f"  {growth}")
    print(f"  {intensity}")

    # Statistics dashboard (+ correlation matrix from this CSV) and FireResult JSON next to the CSV.
    build_dashboard(os.path.dirname(src), df)
    print("Done.")


if __name__ == "__main__":
    main()
