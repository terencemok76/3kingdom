"""Audit --experience-balance output. Run with Python 3 and the output directory."""
import csv
import json
import sys
from collections import Counter, defaultdict
from pathlib import Path
from statistics import mean, median


def read(folder, name):
    groups = defaultdict(list)
    with (folder / (name + ".csv")).open(encoding="utf-8-sig", newline="") as stream:
        for row in csv.DictReader(stream):
            key = (int(row.pop("seed")), row.pop("side"), row.pop("mode"))
            if None in row or None in row.values():
                raise ValueError(f"Incomplete {name} row {key}")
            groups[key].append(row)
    return groups


def check(ok, detail):
    if not ok:
        raise ValueError(detail)


def audit(folder, samples):
    number = {"tk": 7, "cb": 6, "lz": 5, "gd": 4, "rw": 3, "dz": 2}.get(folder.name.split("-")[0], 1)
    duration = {7: 732, 6: 144, 5: 12, 4: 84, 3: 72}.get(number, 60)
    pack = Path(__file__).resolve().parents[2] / f"data/story/story{number}/story.json"
    story = json.loads(pack.read_text(encoding="utf-8-sig"))
    catalog = story["events"]
    outcomes = {(e["parent"], e["path"]): e["id"] for e in catalog
                if e.get("requiredQuest") and e.get("path") in ("Success", "Setback")}
    months, tasks, events = (read(folder, name) for name in ("months", "tasks", "events"))
    modes = ("full", "free", "strategy")
    sides = [str(i) for i in range(1, 14 if number > 1 else 11)] + ["Neutral"]
    pairs = [(seed, side) for seed in range(16101, 16101 + samples) for side in sides]
    keys = {(s, f, m) for s, f in pairs for m in modes}
    check(keys and keys == months.keys() and tasks.keys() <= keys and events.keys() <= keys, "missing/extra campaigns")
    runs = {}
    for k in sorted(keys):
        rows = months[k]
        check([int(r["step"]) for r in rows] == list(range(duration + 1)), (k, "month sequence"))
        final = rows[-1]
        if "history" in final:
            check(all(0 <= int(r["chapters"]) <= len(story["chapters"]) and
                      0 <= int(r["history"]) <= len(story["historicalEvents"]) for r in rows),
                  (k, "invalid chapter or historical report count"))
        check(len(events[k]) == int(final["events"]), (k, "event ledger"))
        check(len({q["id"] for q in tasks[k]}) == len(tasks[k]), (k, "duplicate quest"))
        check(sum(int(q["score"]) for q in tasks[k]) == int(final["score"]), (k, "score ledger"))
        check(all(q["status"] == "Completed" or not any(int(q[x]) for x in ("reward", "score", "prestige"))
                  for q in tasks[k]), (k, "unearned reward"))
        if k[2] != "full":
            check(not tasks[k] and all(r[x] == "0" for r in rows for x in ("active", "edicts", "score")),
                  (k, "disabled quest"))
        for e in events[k]:
            check(e["status"] != "Pending", (k, "unresolved event"))
            if e["parent"]:
                check(any(p["event"] == e["parent"] for p in events[k]), (k, "orphan branch"))
            if e["development"] in ("True", "False"):
                good, bad = (outcomes[e["event"], path] for path in ("Success", "Setback"))
                children = [c["event"] for c in events[k] if c["parent"] == e["event"]]
                check(children == [good if e["development"] == "True" else bad], (k, "wrong branch"))
        runs[k] = dict(zip(("seed", "side", "mode"), k))
        if "history" in final:
            runs[k]["history"] = int(final["history"])
        runs[k].update({x: int(final[x]) for x in ("cities", "gold", "food", "troops", "chapters", "events",
                                                   "edicts", "score", "favor", "merit")})
        runs[k].update(alive=int(int(final["cities"]) > 0), activeMonths=sum(int(r["active"]) > 0 for r in rows[:-1]),
                       peak=max(int(r["active"]) for r in rows), reward=sum(int(q["reward"]) for q in tasks[k]),
                       completed=sum(q["status"] == "Completed" for q in tasks[k]),
                       failed=sum(q["status"] == "Failed" for q in tasks[k]),
                       branches=sum(bool(e["parent"]) for e in events[k]),
                       storyGold=sum(int(e["gold"]) for e in events[k]), storyFood=sum(int(e["food"]) for e in events[k]))
    with (folder / "runs.csv").open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=next(iter(runs.values())).keys())
        writer.writeheader()
        writer.writerows(runs.values())
    for mode in modes:
        group = [runs[s, f, mode] for s, f in pairs]
        rows = [r for s, f in pairs for r in months[s, f, mode][1:]]
        jobs = [q for s, f in pairs for q in tasks[s, f, mode]]
        decisions = [e for s, f in pairs for e in events[s, f, mode]]
        print(mode, "averages", {x: round(mean(r[x] for r in group), 2) for x in list(group[0])[3:]})
        print("totals", {x: sum(r[x] for r in group) for x in ("alive", "chapters", "events", "branches", "reward",
                                                               "completed", "failed", "edicts", "storyGold", "storyFood")})
        print("city-months", {x: sum(int(r[x]) for r in rows) for x in ("cities", "lowFood", "lowLoyalty")})
        print("events", Counter((e["event"], e["status"]) for e in decisions))
        print("developments", Counter(e["development"] for e in decisions if e["development"]))
        print("tasks", Counter((q["kind"], q["status"]) for q in jobs))
    for mode in ("strategy", "full"):
        print(mode, "minus free")
        print("identical months", sum(months[s, f, mode] == months[s, f, "free"] for s, f in pairs),
              "identical events", sum(events[s, f, mode] == events[s, f, "free"] for s, f in pairs))
        for x in ("cities", "gold", "food", "troops", "favor"):
            delta = [runs[s, f, mode][x] - runs[s, f, "free"][x] for s, f in pairs]
            print(x, "mean/median", round(mean(delta), 2), median(delta), "win/tie/loss",
                  sum(d > 0 for d in delta), delta.count(0), sum(d < 0 for d in delta))
    print("EXPERIENCE AUDIT PASS", len(keys), "runs", len(keys) * duration, "months")


def audit_focus(folder, samples):
    trials = read(folder, "focus")
    modes = ("full", "free", "strategy")
    routes = {"2": ("luoyang_watch", "luoyang_repairs"), "4": ("ye_settlement", "ye_shortage")}
    pairs = [(seed, side, mode) for seed in range(16101, 16101 + samples) for side in routes for mode in modes]
    check(pairs and set(trials) == {(s, f, m + suffix) for s, f, m in pairs for suffix in ("", "-invest")},
          "incomplete focus pairs")
    counts = Counter()
    for k, records in trials.items():
        check(len(records) == 1, (k, "duplicate trial"))
        r = records[0]
        seed, side, mode = k
        base = trials[seed, side, mode.removesuffix("-invest")][0]
        check((r["baseline"], r["target"]) == (base["baseline"], base["target"]), (k, "different starts"))
        check(mode.endswith("-invest") or r["orders"] == "0", (k, "control intervention"))
        if r["target"] == "-1" or not r["branch"]:
            counts[side, mode, "unavailable"] += 1
            continue
        # Full quests lock on the first passing check. Free story inspects the city when the follow-up fires.
        goal = int(r["target"])
        passed = int(r["peakCheck"] if mode.startswith("full") else r["atEvent"]) >= goal
        check(r["branch"] == routes[side][0 if passed else 1], (k, "branch mismatch", r))
        counts[side, mode, "success" if passed else "setback"] += 1
        counts[side, mode, "orders"] += int(r["orders"])
        if int(r["peakCheck"]) >= goal > int(r["atEvent"]):
            counts[side, mode, "lost"] += 1
    for side in routes:
        for mode in modes:
            for suffix in ("", "-invest"):
                print(side, mode + suffix, *(counts[side, mode + suffix, x]
                      for x in ("success", "setback", "unavailable", "orders", "lost")))
    print("FOCUS AUDIT PASS", len(trials), "runs")


def audit_planning(folder, samples):
    duration = next((n for n in (732, 144, 84, 72, 60) if f"planning-{n}-" in folder.name), 12)
    months, tasks, events, planning = (read(folder, name) for name in ("months", "tasks", "events", "planning"))
    sides = [str(i) for i in range(1, 14 if folder.name.startswith(("tk-", "cb-", "lz-", "gd-", "rw-", "dz-")) else 11)] + ["Neutral"]
    pairs = [(s, f, m) for s in range(16101, 16101 + samples) for f in sides
             for m in ("full", "free", "strategy") if m == "full" or f in ("2", "4")]
    keys = {(s, f, m + suffix) for s, f, m in pairs for suffix in ("", "-ai")}
    check(keys and keys == months.keys() == planning.keys() and events.keys() <= keys and tasks.keys() <= keys,
          "incomplete planning experiment")
    for k in keys:
        check([int(r["step"]) for r in months[k]] == list(range(duration + 1)) and
              [int(r["step"]) for r in planning[k]] == list(range(1, duration + 1)), (k, "monthly ledger"))
        check(all(int(r["offering"]) in (0, 200, 400, 600) for r in planning[k]), (k, "invalid offering"))
        if not k[2].endswith("-ai"):
            check(all(int(r["actions"]) == 0 for r in planning[k]), (k, "unrequested action"))
        if not k[2].startswith("full"):
            check(not tasks[k] and all(int(r["offering"]) == 0 for r in planning[k]), (k, "disabled edict"))
    for mode in sorted({k[2] for k in keys}):
        group = [k for k in keys if k[2] == mode]
        orders = [r for k in group for r in planning[k]]
        court = [q for k in group for q in tasks[k] if q["kind"] == "court"]
        branches = Counter(e["event"] for k in group for e in events[k] if e["parent"])
        print(mode, len(group), "actions", sum(int(x["actions"]) for x in orders),
              "grain queued", sum(int(x["offering"]) for x in orders), "branches", branches)
        if court:
            print("story tasks", Counter(q["status"] for k in group for q in tasks[k] if q["kind"] == "story"))
            print("court", Counter(q["status"] for q in court),
                  "grain", Counter(q["status"] for q in court if q["id"] == "imperial_grain"))
    print("PLANNING AUDIT PASS", len(keys), "runs")


if __name__ == "__main__":
    path = Path(sys.argv[1])
    run = audit_planning if (path / "planning.csv").exists() else audit_focus if (path / "focus.csv").exists() else audit
    run(path, int(sys.argv[2]) if len(sys.argv) > 2 else 5)
