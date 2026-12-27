"""Summarize a completed --story-balance run using only the Python standard library."""
import csv
from collections import Counter
from pathlib import Path
from statistics import mean
import sys


def summarize(folder):
    def read(name):
        with (folder / name).open(encoding="utf-8-sig", newline="") as f:
            return list(csv.DictReader(f))

    months = read("months.csv")
    events = read("events.csv")
    seeds = sorted({r["seed"] for r in months})
    keys = {(r["profile"], r["seed"], r["mode"], int(r["step"]), r["city"]): r for r in months}
    profiles = ("shortage", "watch") if any(r["profile"] == "shortage" for r in months) else ("natural", "ye", "luoyang")
    if not seeds or len(keys) != len(months) or len(keys) != len(seeds) * len(profiles) * 2 * 61 * 2:
        raise ValueError("Incomplete or duplicate city-month data")

    for profile in profiles:
        def row(seed, mode, step, city):
            return keys[profile, seed, mode, step, city]

        def decisions(seed, mode):
            return [(r["event"], r["status"], r.get("choice")) for r in events
                    if (r["profile"], r["seed"], r["mode"]) == (profile, seed, mode)]

        changed = [s for s in seeds if decisions(s, "base") != decisions(s, "active")]
        print(profile, "changed paths", len(changed), "/", len(seeds), changed)
        for seed in seeds:
            for step in range(61):
                for city in ("5", "9"):
                    a, b = (row(seed, mode, step, city) for mode in ("base", "active"))
                    if step == 0 or seed not in changed:
                        if any(a[k] != b[k] for k in a if k != "mode"):
                            raise ValueError(f"Unexplained difference {profile} {seed} {city} {step}")
        for mode in ("base", "active"):
            records = [r for r in events if r["profile"] == profile and r["mode"] == mode]
            print("limited", Counter(r["event"] for r in records if r.get("choice") == "@limited"))
            print(mode, dict(sorted(Counter((r["event"], r["status"]) for r in records).items())))
            print("spent", *(sum(int(r[k]) for r in records) for k in ("foodSpent", "goldSpent")))
            print("March Luoyang rulers", Counter(row(s, mode, 2, "9")["ruler"] for s in seeds))
            for city, owner in (("5", "4"), ("9", "2")):
                end = [row(s, mode, 60, city) for s in seeds]
                owned = [row(s, mode, t, city) for s in seeds for t in range(1, 61)
                         if row(s, mode, t, city)["owner"] == owner]
                print("city", city, "retained", sum(r["owner"] == owner for r in end),
                      "mean holdings", round(mean(int(r["holdings"]) for r in end), 2),
                      "food<500", sum(int(r["food"]) < 500 for r in owned), "/", len(owned),
                      "gold<300", sum(int(r["gold"]) < 300 for r in owned), "/", len(owned))
        if changed:
            for city in ("5", "9"):
                delta = [int(row(s, "active", 60, city)["holdings"]) -
                         int(row(s, "base", 60, city)["holdings"]) for s in changed]
                print("city", city, "holdings deltas for changed paths", delta)


if __name__ == "__main__":
    summarize(Path(sys.argv[1]))
