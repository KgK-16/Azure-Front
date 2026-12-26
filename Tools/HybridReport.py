"""Validate repeated -afHybrid runs and write one summary row per trial."""
import argparse
import csv
from itertools import product
from pathlib import Path
from statistics import mean, median
import sys


def load(path):
    trials = {}
    with path.open(encoding="utf-8-sig", newline="") as stream:
        for row in csv.DictReader(stream):
            key = row["mode"], row["scenario"], int(row["width_m"]), int(row["seed"])
            trial = trials.setdefault(key, [])
            if int(row["tick"]) != len(trial):
                raise ValueError(f"{path} missing or duplicate tick in {key}")
            trial.append((float(row["step_ms"]) * 1000, *(int(row[name]) for name in
                          ("impacts", "segments", "rays", "sphere_tests", "surface_tests"))))
    expected = set(product(("Direct", "Grid", "Hybrid"), ("air4", "air16", "mixed16"),
                           (8000, 3000, 900), range(3)))
    if set(trials) != expected or any(len(v) != 240 for v in trials.values()):
        raise ValueError(f"{path} incomplete benchmark")
    for (_, *layout), samples in trials.items():
        control = trials[("Direct", *layout)]
        if any(a[1:3] != b[1:3] or b[2] != b[3] for a, b in zip(samples, control)):
            raise ValueError(f"{path} control mismatch in {layout}")
    return trials


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("files", nargs="+", type=Path)
    parser.add_argument("--out", type=Path, help="Summary CSV, defaults to stdout")
    args = parser.parse_args()
    runs = [load(path) for path in args.files]
    rows = []
    for i, trials in enumerate(runs, 1):
        for key, samples in trials.items():
            if any(a[1:] != b[1:] for a, b in zip(samples, runs[0][key])):
                raise ValueError(f"Different non-timing measurements in run {i}, {key}")
            times = sorted(x[0] for x in samples)
            rows.append([i, *key, round(median(times), 3), round(times[227], 3),
                         sum(x[1] for x in samples),
                         *(round(mean(x[j] for x in samples), 3) for j in range(2, 6))])
    stream = args.out.open("w", newline="", encoding="utf-8") if args.out else sys.stdout
    try:
        out = csv.writer(stream, lineterminator="\n")
        out.writerow(("run", "mode", "scenario", "width_m", "seed", "median_us", "p95_us",
                      "hits", "avg_segments", "avg_rays", "avg_spheres", "avg_surfaces"))
        out.writerows(rows)
    finally:
        if args.out:
            stream.close()


if __name__ == "__main__":
    main()
