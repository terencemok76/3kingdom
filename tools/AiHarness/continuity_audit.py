"""Audit --continuity outputs, one row per observed campaign, without assuming a particular RNG stream."""
import argparse
import csv
from collections import defaultdict
from pathlib import Path


def read(path):
    with path.open(encoding="utf-8-sig", newline="") as source:
        yield from csv.DictReader(source)


def audit(folder):
    campaigns = defaultdict(list)
    census = defaultdict(list)
    def key(row):
        return row["seed"], row["side"], row["mode"]

    for row in read(folder / "months.csv"):
        campaigns[key(row)].append(row)
    for row in read(folder / "continuity.csv"):
        census[key(row)].append(row)
    if not campaigns or campaigns.keys() != census.keys():
        raise ValueError(f"{folder} incomplete campaigns")
    for case, months in campaigns.items():
        end = len(months) - 1
        if end < 1 or [int(r["step"]) for r in months] != list(range(end + 1)):
            raise ValueError(f"{case} incomplete calendar")
        rows = census[case]
        factions = {r["faction"] for r in rows}
        frames = {(int(r["step"]), r["faction"]) for r in rows}
        if len(frames) != len(rows) or len(rows) != (end + 1) * len(factions) or any(
                not 0 <= step <= end for step, _ in frames):
            raise ValueError(f"{case} missing or duplicated faction-month")
        active = [r for r in rows if r["step"] != "0" and int(r["cities"]) > 0]
        last = [r for r in active if int(r["step"]) == end]
        for r in active:
            if not 0 <= int(r["heirs"]) <= int(r["staff"]) or not 0 <= int(r["under40"]) <= int(r["staff"]):
                raise ValueError(f"{case} invalid roster counts")
        yield dict(seed=case[0], side=case[1], mode=case[2], months=end, starting=len(factions),
                   surviving=len(last), staff=sum(int(r["staff"]) for r in last),
                   under40=sum(int(r["under40"]) for r in last),
                   activeMonths=len(active), noHeirMonths=sum(r["heirs"] == "0" for r in active),
                   vacancyMonths=sum(r["ruler"] == "0" for r in active),
                   neutralLosses=sum(r["loss"] == "neutral" for r in rows),
                   transferLosses=sum(r["loss"] == "transferred" for r in rows),
                   playerCities=months[-1]["cities"],
                   firstLandless=next((r["step"] for r in months if r["cities"] == "0"), ""),
                   chapters=months[-1]["chapters"], history=months[-1]["history"])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folders", type=Path, nargs="+")
    args = parser.parse_args()
    for directory in args.folders:
        for result in audit(directory):
            print(directory.name, result)

