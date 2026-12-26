"""Read-only Phase 7.2.1 inventory of Story 1 source data. Use AiHarness for runtime checks."""
import json
import re
import struct
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path):
    return json.loads((ROOT / "data" / path).read_text(encoding="utf-8-sig"))


def duplicates(values):
    return [k for k, n in Counter(values).items() if n > 1]


def roster():
    doc = read("person/officer_data.json")
    rows = doc["characters"]
    print("count/actual", doc["count"], len(rows))
    names = defaultdict(list)
    for key in ("id", "name_cn", "name"):
        repeated = duplicates(o[key] for o in rows)
        print("duplicates", key, [(o["id"], o["name_cn"], o[key]) for o in rows if o[key] in repeated])
    print("sex", Counter(o["sex"] for o in rows))
    print("review", [(o["id"], o["name_cn"], o["name"], o["sex"]) for o in rows
                     if o["id"] in (125, 126, 138, 145, 149, 150, 173, 174)])
    stats = "intelligence strength charm leadership politics combat ambition".split()
    print("invalid personalities", [o["id"] for o in rows if
          o.get("Temperament") not in {"Auto", "Balanced", "Grateful", "Vindictive", "Pragmatic"} or
          o.get("ActionPersonality") not in {"Balanced", "Reckless", "Bold", "Calm", "Cautious", "Conservative", "Cunning"}])
    print("invalid stats", [(o["id"], k) for o in rows for k in stats if not 1 <= o[k] <= 100])
    for o in rows:
        for key in ("name_cn", "name"):
            names[o[key].casefold()].append(o)
    for group in (rows[:212], rows[212:]):
        print("IDs", group[0]["id"], group[-1]["id"], "estimated",
              Counter(o.get("birth_year_estimated") for o in group),
              "death years", sum("death_year" in o for o in group),
              "relationships", sum(bool(o["relationship_type"]) for o in group),
              "profiles", [o["name_cn"] for o in group if o.get("advice_profile")])
    links = Counter()
    for o in rows:
        for name, kind in o["relationship_type"].items():
            targets = names[name.casefold()]
            if len(targets) != 1 or targets[0] is o:
                issue = "missing/ambiguous/self"
            else:
                back = targets[0]["relationship_type"]
                reverse = back.get(o["name_cn"], back.get(o["name"]))
                issue = "paired" if reverse == kind else "conflict" if reverse else "one-way"
            links[issue] += 1
            if issue != "paired":
                print(issue, o["id"], o["name_cn"], name, kind)
    print("directed links", links)
    return {o["id"]: o for o in rows}


def portraits(people):
    profiles = read("person/officer_portrait_profiles.json")
    print("portrait profiles", len(profiles), "missing", sorted(people.keys() - {p["charId"] for p in profiles}),
          "mismatched", [p["charId"] for p in profiles if people.get(p["charId"], {}).get("name_cn") != p["name"]])
    ids = []
    for sheet in [*range(1, 21), "9b"]:
        with (ROOT / f"assets/portrait/team{sheet}.png").open("rb") as file:
            w, h = struct.unpack(">II", file.read(24)[16:])
        for p in read(f"person/person_image_{sheet}.json"):
            ids.append(p["charId"])
            if not (0 <= p["x"] < p["x"] + p["width"] <= w and 0 <= p["y"] < p["y"] + p["height"] <= h):
                print("out of bounds", sheet, p["charId"])
    print("portrait IDs", len(set(ids)), "duplicates", duplicates(ids),
          "missing", sorted(people.keys() - set(ids)), "unknown", sorted(set(ids) - people.keys()))


def scenario(people):
    s = read("scenarios/story1_scenario.json")
    loyalty = s["initialOfficerLoyalty"]
    print("unmatched loyalty IDs", sorted(set(loyalty) ^ set(map(str, people))),
          "invalid loyalty", [k for k, v in loyalty.items() if type(v) is not int or not 0 <= v <= 100])
    cities = {c["id"]: c["nameChi"] for c in read("scenarios/map_locations.json")["locations"]}
    roads = read("scenarios/map_roads.json")["roads"]
    edges = [tuple(sorted((r["node1"], r["node2"]))) for r in roads]
    seen = {cities[1]}
    for _ in cities:
        for a, b in edges:
            if a in seen or b in seen:
                seen.update((a, b))
    print("cities/roads", len(cities), len(edges), "duplicates", duplicates(edges),
          "disconnected or unknown names", seen.symmetric_difference(cities.values()))
    owners, assigned, totals = {}, [], Counter()
    print("duplicate city starts", duplicates(c["cityId"] for c in s["cityStarts"]))
    for c in s["cityStarts"]:
        cid = c["cityId"]
        owners[cid] = c["ownerFactionId"]
        typed = sum(v for k, v in c.items() if k.endswith("Troops"))
        totals[owners[cid]] += typed or c["troops"]
        if typed and typed != c["troops"]:
            print("troops", cid, cities[cid], c["troops"], typed)
    rulers = {f["id"]: f["rulerOfficerId"] for f in s["factions"]}
    print("troops declared/effective", sum(c["troops"] for c in s["cityStarts"]), sum(totals.values()))
    print("ruler label differences", [f["id"] for f in s["factions"]
          if people[f["rulerOfficerId"]]["name_cn"] != f["nameZhHant"]
          or people[f["rulerOfficerId"]]["name"] != f["nameEn"]])
    eligible = {i for i, o in people.items() if s["year"] - o["birth_year"] >= 14}
    for f in s["factionStarts"]:
        fid = f["factionId"]
        ids = f["officerIds"]
        assigned.extend(ids)
        local = [i for c in s["cityStarts"] if c["ownerFactionId"] == fid for i in c["officerIds"]]
        print(fid, people[rulers[fid]]["name_cn"], [cities[i] for i in f["cityIds"]], len(ids), totals[fid],
              "excluded", set(ids) - eligible, "city mismatch", set(f["cityIds"]) ^ {i for i in owners if owners[i] == fid},
              "staff mismatch", Counter(local) != Counter(ids), "ruler listed", rulers[fid] in ids)
    print("assigned", len(assigned), "duplicates", duplicates(assigned), "eligible", len(eligible),
          "unassigned eligible", len(eligible - set(assigned)), "unborn", sum(o["birth_year"] > s["year"] for o in people.values()))
    for item in s["items"]:
        cid = item["ownerCityId"]
        if cid and item["ownerFactionId"] != owners.get(cid, 0):
            print("item", item["nameZhHant"], item["ownerFactionId"], cities[cid], owners.get(cid, 0))


def events():
    entries = read("events/events.json")
    locale = read("localization/11-event-presentation.locale.json")
    catalog = (ROOT / "scripts/core/EventPresentationCatalog.cs").read_text(encoding="utf-8-sig")
    types = [e["eventType"] for e in entries]
    print("events", len(types), "duplicates", duplicates(types), "parser difference",
          set(types) ^ set(re.findall(r'case "([^"]+)":', catalog)))
    for e in entries:
        key = "event.name." + re.sub("[A-Z]", lambda m: "_" + m[0].lower(), e["eventType"])
        for lang in ("en", "zhHant"):
            if not locale.get(key, {}).get(lang):
                print("missing", key, lang)
        for base, field in (("event", "picture"), ("sfx/events", "sound")):
            if not (ROOT / "assets" / base / e[field]).is_file():
                print("missing", e[field])


if __name__ == "__main__":
    officers = roster()
    portraits(officers)
    scenario(officers)
    events()
