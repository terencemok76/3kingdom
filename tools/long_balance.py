"""Summarize completed 50-year --long-balance folders as Markdown (Python 3.10+)."""
import csv
import json
import sys
from collections import defaultdict
from pathlib import Path
from statistics import mean


def rows(path):
    with path.open(encoding="utf-8-sig", newline="") as src:
        for row in csv.DictReader(src):
            yield {k: int(v) if v and v.isdecimal() else v for k, v in row.items()}


def check(ok, seed, reason):
    if not ok:
        raise ValueError(f"seed {seed}: {reason}")


def load(folders, names):
    games, sizes, totals = {}, {}, {}
    opening = None
    for folder in folders:
        monthly = defaultdict(list)
        by_side = defaultdict(lambda: defaultdict(dict))
        for r in rows(folder / "fronts.csv"):
            monthly[r["seed"]].append(r)
        for r in rows(folder / "months.csv"):
            path = by_side[r["seed"]][r["side"]]
            check(r["month"] not in path, r["seed"], "duplicate faction month")
            path[r["month"]] = r["cities"]
            if r["month"] == 0:
                if opening is None:
                    opening = {}
                initial = tuple(r[key] for key in ("cities", "troops", "gold", "food"))
                check(opening.setdefault(r["side"], initial) == initial, r["seed"], "different opening")
        annual = {r["seed"]: r for r in rows(folder / "annual.csv")}
        check(monthly and monthly.keys() == annual.keys() == by_side.keys(), folder, "missing series")
        for seed, game in monthly.items():
            check(seed not in games, seed, "duplicate")
            end = game[-1]
            check(end["month"] == (end["unified"] or 600) <= 600, seed, "incomplete run")
            check(end["month"] == annual[seed]["month"], seed, "missing final annual row")
            check(len(game) == end["month"] + 1, seed, "missing months")
            check(by_side[seed].keys() == names.keys() and
                  all(path.keys() == set(range(len(game))) for path in by_side[seed].values()),
                  seed, "missing faction months")
            for m, r in enumerate(game):
                cities = [by_side[seed][side][m] for side in names]
                check(r["month"] == m and sum(cities) + r["neutral"] == 48 and
                      max(cities) == r["largest"] and sum(x > 0 for x in cities) == r["alive"] and
                      (max(cities) == 48) == bool(r["unified"]), seed, f"city ledger {m}")
                check(sum(r[k] for k in ("pacts", "hidden", "noStaff", "lowTroops", "lowFunds", "ready")) ==
                      r["edges"], seed, f"border ledger {m}")
            for key, total in (("contested", "contested"), ("captured", "enemyCaptures"),
                               ("joint", "jointBattles"), ("jointWon", "jointCaptures")):
                check(sum(r[key] for r in game) == annual[seed][total], seed, key)
            games[seed], sizes[seed], totals[seed] = game, by_side[seed], annual[seed]
    return games, sizes, totals


def table(header, data):
    print("| " + " | ".join(header) + " |")
    print("|" + "---|" * len(header))
    for line in data:
        print("| " + " | ".join(map(str, line)) + " |")
    print()


def drought(game):
    longest = current = 0
    for r in game[1:]:
        current = 0 if r["changes"] else current + 1
        longest = max(longest, current)
    return longest, current


def report(games, sizes, totals, names):
    print("## 每十年進度\n")
    decades = []
    for m in range(120, 601, 120):
        ends = [g[min(m, len(g)-1)] for g in games.values()]
        active = [r for g in games.values() for r in g[m-119:m+1]]
        def count(key):
            return sum(r[key] for r in active)
        rate = f"{12 * count('contested') / len(active):.2f}" if active else "—"
        decades.append([m//12, sum(bool(r["unified"]) for r in ends),
                        f"{mean(r['alive'] for r in ends):.2f}", f"{mean(r['largest'] for r in ends):.2f}",
                        len(active), rate, f"{count('captured')} / {count('contested')}",
                        f"{count('jointWon')} / {count('joint')}"])
    table("年末 累計統一 平均勢力 平均最大城數 本期世界月 年均交戰 攻陷／交戰 聯攻攻陷／聯攻".split(), decades)
    print("## 各局終點\n")
    results = []
    for seed, g in sorted(games.items()):
        final = g[-1]
        last = g[1:][-60:]
        results.append([seed, *[g[min(m, len(g)-1)]["alive"] for m in (360, 480, 600)],
                        names[final["leader"]], final["largest"], final["unified"] or "—",
                        *drought(g), sum(r["contested"] for r in last), sum(r["captured"] for r in last)])
    table("種子 30年勢力 40年勢力 50年勢力 期末最大 城數 統一月 最長停滯月 期末停滯月 末五年交戰 末五年攻陷".split(), results)
    print("## 開局勢力興衰\n")
    factions = []
    for side, name in names.items():
        paths = [sizes[s][side] for s in games]
        def alive(m):
            return sum(path[min(m, max(path))] > 0 for path in paths)
        peaks = [max(path.values()) for path in paths]
        factions.append([name, paths[0][0], *map(alive, (120, 360, 480, 600)),
                         f"{mean(peaks):.1f}", sum(p >= 10 for p in peaks), peaks.count(48)])
    table("勢力 初始城數 10年存續 30年存續 40年存續 50年存續 平均峰值 曾達十城 統一".split(), factions)
    print("## 未統一局最後五年的前線\n")
    keys = "edges pacts hidden noStaff lowTroops lowFunds ready".split()
    table("種子 前線路線月 盟約或停戰 缺情報 缺將 兵少 金糧不足 通過初篩".split(),
          [[seed, *[sum(r[k] for r in g[-60:]) for k in keys]]
           for seed, g in sorted(games.items()) if not g[-1]["unified"]])
    print("## 累計檢查\n")
    metrics = "cityMonths emptyFood emptyGold blindRetries contested enemyCaptures jointBattles jointCaptures".split()
    table("有主城月 缺糧城月 缺金城月 敗後盲攻 有主城交戰 攻陷 聯攻 聯攻攻陷".split(),
          [[sum(t[k] for t in totals.values()) for k in metrics]])


if __name__ == "__main__":
    if len(sys.argv) < 2:
        sys.exit("python tools/long_balance.py <strategy-folder> [...]")
    scenario = Path(__file__).resolve().parents[1] / "data/scenarios/story1_scenario.json"
    names = {f["id"]: f["nameZhHant"] for f in json.loads(scenario.read_text(encoding="utf-8-sig"))["factions"]}
    sys.stdout.reconfigure(encoding="utf-8")
    report(*load(map(Path, sys.argv[1:]), names), names)
