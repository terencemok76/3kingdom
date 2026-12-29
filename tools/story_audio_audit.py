"""Check the bundled story's links and write its localized recording sheet to stdout."""
from pathlib import Path
import argparse
import csv
import json
import sys


ROOT = Path(__file__).resolve().parents[1]


def read(path):
    return json.loads((ROOT / path).read_text(encoding="utf-8-sig"))


def check(ok, label):
    if not ok:
        raise ValueError(label)


def index(rows):
    result = {r["id"]: r for r in rows}
    check(len(result) == len(rows), "duplicate ID")
    return result


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--csv", action="store_true", help="Refresh docs/story-voice-map.csv for Excel")
    parser.add_argument("--story", type=int, choices=(1, 2, 3, 4, 5, 6, 7), default=1)
    args = parser.parse_args()
    pack = read(f"data/story/story{args.story}/story.json")
    texts = (read("data/localization/story-dialogue.locale.json") if args.story == 1 else {}) | pack["translations"]
    chapters, events, quests = (index(pack[name]) for name in ("chapters", "events", "quests"))
    history = index(pack.get("historicalEvents", []))
    check(len(chapters) <= 10 and not chapters.keys() & history.keys(), "chapter budget or duplicate history ID")
    calendar = chapters | history
    check(not calendar.keys() & events.keys(), "event shares a calendar ID")
    if args.story >= 3:
        main_months = {(c["year"], c["month"]) for c in chapters.values()}
        slots = {}
        for e in events.values():
            date = e["year"], e["month"]
            check(date not in main_months, "decision during main chapter " + e["id"])
            slot = e["faction"], date
            # Only mutually exclusive branches of the same decision can share a month.
            siblings = slots.setdefault(slot, [])
            check(all(e.get("parent") and e["parent"] == other.get("parent") and
                      e.get("path") != other.get("path") for other in siblings), "overlap " + e["id"])
            siblings.append(e)
    missions = index([m["task"] for m in pack["missions"]])
    people = index(read("data/person/officer_data.json")["characters"])
    titles = {}
    for file in sorted((ROOT / "data/localization").glob("*.locale.json")):
        titles.update(read(file))
    titles.update(pack["translations"])
    officer_slots = set()
    for m in pack["missions"]:
        check(m["chapter"] in chapters, m["task"]["id"])
    for q in quests.values():
        if q.get("requires"):
            check(q["requires"] in quests, q["id"])
    for e in events.values():
        check(e["chapter"] in chapters, e["id"])
        for suffix in ("", ".body", ".accept", ".effect"):
            key = "story." + e["id"] + suffix
            check(all(titles[key][lang].strip() for lang in ("zhHant", "en")), key)
        target = e.get("targets", {})
        if target.get("officer") == "Named":
            actor = target["namedOfficerId"]
            check(actor == e["adviser"] and actor in people and actor != e["ruler"], e["id"])
            slot = e["faction"], e["year"], e["month"]
            check(slot not in officer_slots and not any((c["year"], c["month"]) == slot[1:]
                                                       for c in chapters.values()), e["id"])
            officer_slots.add(slot)
        for field in ("quest", "requiredQuest"):
            if e.get(field):
                check(e[field] in quests, e["id"])
        if e.get("parent"):
            parent = events[e["parent"]]
            check((parent["year"], parent["month"]) < (e["year"], e["month"]), e["id"])
            if e.get("requiredQuest"):
                check(parent.get("quest") == e["requiredQuest"], e["id"])
    sheet = {}
    rows = []
    scripts = dict(calendar)
    for caption in texts:
        if caption.startswith("chapter.") and caption.endswith(".intro") and caption.count(".") == 3:
            key = caption[len("chapter."):-len(".intro")]
            check(key.split(".")[0] in calendar, caption)
            scripts[key] = calendar[key.split(".")[0]]
    for kind, group in (("chapter", scripts), ("event", events)):
        for key, scene in group.items():
            bgm = scene.get("bgm", "")
            if bgm not in ("", "silent"):
                check((ROOT / "assets/bgm" / bgm).is_file(), bgm)
            check(not scene.get("performance"), f"{key} needs scripted cue extraction")
            prefix, fields = ("chapter", ("intro", "speech")) if kind == "chapter" else (
                "dialogue", ("intro", "report", "reply"))
            lines = []
            for field in fields:
                pair = texts[f"{prefix}.{key}.{field}"]
                zh, en = (pair[lang].split("\n") for lang in ("zhHant", "en"))
                check(kind == "chapter" or len(zh) == len(en) == 1, key)
                for left, right in zip(zh, en, strict=True):
                    check(left.strip() and right.strip(), key)
                    lines.append((field, left.strip(), right.strip()))
            for i, (field, zh, en) in enumerate(lines, 1):
                stem = f"{kind}.{key}.{i:03}"
                caption = f"{prefix}.{key}.{field}"
                paths = {lang: f"assets/story/voice/{lang}/{caption}.{lang}.ogg" for lang in ("can", "chi", "en")}
                present = [lang for lang, path in paths.items() if (ROOT / path).is_file()]
                sheet[stem] = dict(yue=zh, en=en, bgm=bgm, dynamic="{" in zh or "{" in en,
                                   caption=caption, voice=paths, present=present)
                if args.csv:
                    chapter = kind == "chapter"
                    title = titles[("chapter." if chapter else "story.") + key]["zhHant"]
                    actor = scene.get({"speech": "speaker", "report": "adviser", "reply": "ruler"}.get(field))
                    role = {"intro": "旁白", "speech": "演說", "report": "武將報告", "reply": "君主回應"}[field]
                    name = people[actor]["name_cn"] if actor else ""
                    if ("." in key or key == "turban_reckoning") and field == "speech":
                        name = "依戰局決定"
                    filename = stem + ".ogg"
                    category = "歷史事件" if key.split(".")[0] in history else "章節" if chapter else "事件"
                    if scene.get("targets", {}).get("officer") == "Named":
                        category = "武將事件"
                    rows.append([category, title, role, name,
                                 caption, *paths.values(), " / ".join(present) or "未收錄", zh, en, filename])
    print(f"{len(chapters)} chapters, {len(history)} historical events, {len(scripts)-len(calendar)} variants, {len(events)} events, {len(quests)} quests, "
          f"{len(missions)} missions, {len(sheet)} bilingual lines", file=sys.stderr)
    if args.csv:
        filename = "story-voice-map.csv" if args.story == 1 else f"story{args.story}-voice-map.csv"
        with (ROOT / "docs" / filename).open("w", encoding="utf-8-sig", newline="") as out:
            writer = csv.writer(out)
            writer.writerow(["類型", "劇情", "發言角色", "預設人物（可能變動）", "台詞鍵", "粵語路徑",
                             "普通話路徑", "英語路徑", "已收錄", "繁中原文", "英文原文", "MOD 編號檔名"])
            writer.writerows(rows)
        return
    sys.stdout.reconfigure(encoding="utf-8")
    print(json.dumps(sheet, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
