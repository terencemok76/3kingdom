"""Audit the paired five-year --mission-balance CSVs. Requires only Python 3."""
import csv
import sys
from collections import Counter, defaultdict
from pathlib import Path
from statistics import mean


def read(folder, name):
    with (folder / name).open(encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def key(row):
    return row["seed"], row["side"], row["mode"]


def longest(checks, loyalty=70, food=500):
    best = streak = 0
    for row in checks:
        if int(row["loyalty"]) >= loyalty and int(row["food"]) >= food:
            streak += 1
        else:
            streak = 0
        best = max(best, streak)
    return best


def analyze(folder):
    months = defaultdict(list)
    for row in read(folder, "months.csv"):
        months[key(row)].append(row)
    tasks = read(folder, "missions.csv")
    modes = ("early", "relief") if any(k[2] == "relief" for k in months) else ("control", "early", "relay")
    seeds = {k[0] for k in months}
    sides = [str(i) for i in range(1, 11)] + ["Court", "Yellow", "Neutral", "Independent"]
    if not seeds or set(months) != {(s, f, m) for s in seeds for f in sides for m in modes}:
        raise ValueError("Incomplete paired cohort")
    for k, series in months.items():
        if [int(r["step"]) for r in series] != list(range(1, 61)):
            raise ValueError(f"Missing month {k}")
    if len({(key(t), t["id"]) for t in tasks}) != len(tasks):
        raise ValueError("Duplicate mission")
    print("Runs", len(months), "months", len(months) * 60, "mission records", len(tasks))
    # All treatments begin after the first chapter. Compare goals already issued
    # before the first planned transfer, excluding the new ruler's own task.
    initial = defaultdict(dict)
    for t in tasks:
        if t["issued"] == "1" and t["id"] != "succession_stability":
            initial[key(t)][t["id"]] = tuple(t[x] for x in ("city", "baseline", "goal", "deadline"))
    for s in seeds:
        for f in sides:
            if not initial[s, f, "early"] or any(initial[s, f, m] != initial[s, f, "early"] for m in modes):
                raise ValueError(f"Initial mission mismatch {s} {f}")
    print("initial goals matched", len(seeds) * len(sides))
    stability = {}
    classified = []
    for task in tasks:
        k = key(task)
        seed, side, mode = k
        result = task["status"]
        if result == "Completed":
            if task["recipient"] != task["assigned"] or int(task["score"]) <= 0:
                raise ValueError(f"Incorrect recipient {task}")
        elif any(int(task[x]) for x in ("paid", "score", "prestige", "recipient")):
            raise ValueError(f"Unexpected payout {task}")
        if task["id"] != "succession_stability":
            continue
        # Original historical campaign starts in January 184. A succession can
        # happen before AdvanceMonth, so first observation can be a month late.
        start = int(task["deadline"]) - 184 * 12 - 6
        end = int(task["ended"]) or 60
        owner = side if side.isdigit() else "11"
        window = [r for r in months[k] if start < int(r["step"]) <= min(start + 6, 60)]
        before_end = [r for r in window if int(r["step"]) <= end]
        if result in ("Completed", "Failed"):
            if any(r["seat"] != task["city"] or r["owner"] != owner for r in before_end):
                raise ValueError(f"Unobserved city check {k}")
            streak = 0
            for r in before_end:
                streak = streak + 1 if int(r["loyalty"]) >= 70 and int(r["food"]) >= 500 else 0
                if streak != int(r["streak"]) or (streak >= 3) != (r["status"] == "Completed"):
                    raise ValueError(f"Streak disagreement {k} {r}")
            if (streak == 3) != (result == "Completed"):
                raise ValueError(f"Completion disagreement {k}")
            if result == "Failed" and end != start + 6:
                raise ValueError(f"Incorrect deadline {k}")
        reason = result
        if result == "Failed":
            loyalty = longest(window, food=0) >= 3
            food = longest(window, loyalty=0) >= 3
            reason = {(True, True): "timing", (False, True): "loyalty",
                      (True, False): "food", (False, False): "both"}[loyalty, food]
        stability[k] = (result, reason, window)
        classified.append([seed, side, mode, start, end, result, reason,
                           longest(before_end), task["transfers"], task["paid"]])

    def rate(items):
        return str(sum(t["status"] == "Completed" for t in items)) + "/" + str(len(items))

    for label in ("personal", "stability"):
        subset = [t for t in tasks if (t["id"] == "succession_stability") == (label == "stability")]
        print(label, "completed", rate(subset), "transfers", sum(int(t["transfers"]) for t in subset),
              "completed after transfer", rate([t for t in subset if int(t["transfers"])]),
              "gold", sum(int(t["paid"]) for t in subset))
    for mode in modes:
        runs = [v for k, v in months.items() if k[2] == mode]
        personal = [t for t in tasks if t["mode"] == mode and t["id"] != "succession_stability"]
        print(mode, "manual", dict(Counter(sum(int(r["manual"]) for r in v) for v in runs)),
              "other changes", sum(any(int(r["other"]) for r in v) for v in runs),
              "mean holdings", round(mean(int(v[-1]["holdings"]) for v in runs), 2))
        print(" personal", dict(Counter(t["status"] for t in personal)),
              "historical", rate([t for t in personal if t["side"].isdigit()]),
              "custom", rate([t for t in personal if not t["side"].isdigit()]),
              "reassigned", rate([t for t in personal if int(t["transfers"])]))
        print(" stability", dict(Counter(v[1] for k, v in stability.items() if k[2] == mode)))
    if "relief" in modes:
        print("max campaign reports", max(int(r["reports"]) for rows in months.values() for r in rows))
        results = Counter()
        for s in seeds:
            for f in sides:
                a, b = (months[s, f, m] for m in modes)
                cost = sum(int(r["reliefGold"]) for r in b)
                for x, y in zip(a, b):
                    if int(y["reliefGold"]):
                        break
                    if any(x[col] != y[col] for col in x if col != "mode"):
                        raise ValueError(f"Difference before relief {s} {f} {x['step']}")
                results[a[-1]["status"], b[-1]["status"]] += 1
                if cost % 100:
                    raise ValueError("Incorrect relief cost")
        print("paired outcomes", dict(results))
        for group in ("all", "historical", "custom"):
            pairs = [(s, f) for s in seeds for f in sides if group == "all" or (group == "historical") == f.isdigit()]
            costs = [sum(int(r["reliefGold"]) for r in months[s, f, "relief"]) for s, f in pairs]
            counts = [sum(months[s, f, m][-1]["status"] == "Completed" for s, f in pairs) for m in modes]
            print(group, "paired completions", counts, "/", len(pairs), "spending", dict(Counter(costs)),
                  "total", sum(costs), "incremental gold", (counts[1] - counts[0]) * 120 - sum(costs))
    for name in sorted({t["id"] for t in tasks}):
        print(name, *[rate([t for t in tasks if t["id"] == name and t["mode"] == m]) for m in modes])
    for side in sides:
        print("side", side, rate([t for t in tasks if t["side"] == side and t["id"] == "succession_stability"]))
    for group in ("all", "historical", "custom"):
        cases = [v for k, v in stability.items() if group == "all" or (group == "historical") == k[1].isdigit()]
        print(group, "stability", dict(Counter(v[1] for v in cases)))
        # Relaxations only. Stop at actual completion, never project later city
        # states from a different payout. Exclude lost cities and censored cases.
        eligible = [v for v in cases if v[0] in ("Completed", "Failed")]
        for loyalty, food, duration in [(70,500,3), (69,500,3), (68,500,3), (65,500,3), (70,400,3), (70,500,2)]:
            count = sum(status == "Completed" or longest(rows, loyalty, food) >= duration
                        for status, _, rows in eligible)
            print(" ", loyalty, food, duration, count, "/", len(eligible))
    with (folder / "stability.csv").open("w", encoding="utf-8", newline="") as f:
        writer = csv.writer(f)
        writer.writerow("seed side mode start end status reason longest transfers paid".split())
        writer.writerows(classified)


if __name__ == "__main__":
    analyze(Path(sys.argv[1]))
