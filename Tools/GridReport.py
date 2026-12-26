"""Validate matched GridBench runs and print a summary CSV. Python 3, standard library only."""
import argparse
import csv
import math
import statistics as stats
import sys
from pathlib import Path

SIZES = (16, 32, 64, 128, 256, 0)
SCENARIOS = ("air4", "air16", "mixed16")
WIDTHS = (8000, 3000, 900)


def read_run(path):
    rows = {}
    with path.open(encoding="utf-8-sig", newline="") as stream:
        for row in csv.DictReader(stream):
            key = (row["scenario"], int(row["width_m"]), int(row["cell_m"]),
                   int(row["seed"]), int(row["tick"]))
            if key in rows:
                raise ValueError(f"{path}: duplicate {key}")
            rows[key] = (float(row["step_ms"]), int(row["segments"]), int(row["rays"]),
                         int(row["impacts"]), float(row["final_grid_fraction"]))
    if len(rows) != len(SIZES) * len(SCENARIOS) * len(WIDTHS) * 3 * 240:
        raise ValueError(f"{path}: incomplete run")
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("files", nargs="+", type=Path)
    args = parser.parse_args()
    runs = [read_run(path) for path in args.files]
    out = csv.writer(sys.stdout, lineterminator="\n")
    out.writerow(("scenario", "width_m", "cell_m", "samples", "median_ms", "p95_ms",
                  "mean_segments", "mean_rays", "hits_per_run", "final_grid_pct",
                  "median_vs_64_pct", "wins_vs_64_blocks"))
    for mode in SCENARIOS:
        for width in WIDTHS:
            def blocks(size):
                return [[run[mode, width, size, seed, tick] for tick in range(240)]
                        for run in runs for seed in range(3)]

            reference = [r for block in blocks(0) for r in block]
            if any(r[1] != r[2] for r in reference):
                raise ValueError("Direct did not cast once per segment")
            baseline = [stats.median(r[0] for r in b) for b in blocks(64)]
            base = stats.median(r[0] for b in blocks(64) for r in b)
            for size in SIZES:
                groups = blocks(size)
                values = [r for block in groups for r in block]
                if any((r[1], r[3]) != (ref[1], ref[3]) for r, ref in zip(values, reference)):
                    raise ValueError(f"Unmatched workload: {mode}, {width}, {size}")
                times, segments, rays, impacts, fill = zip(*values)
                if any(t <= 0 or not math.isfinite(t) for t in times):
                    raise ValueError("Invalid step duration")
                median = stats.median(times)
                p95 = sorted(times)[math.ceil(len(times)*0.95)-1]
                wins = sum(stats.median(r[0] for r in b) < prev for b, prev in zip(groups, baseline))
                out.writerow((mode, width, size, len(values), f"{median:.5f}", f"{p95:.5f}",
                              f"{stats.mean(segments):.2f}", f"{stats.mean(rays):.2f}",
                              f"{sum(impacts)/len(runs):.1f}", f"{100*stats.mean(fill):.2f}",
                              f"{100*(median/base-1):.2f}", f"{wins}/{len(groups)}"))


if __name__ == "__main__":
    main()
