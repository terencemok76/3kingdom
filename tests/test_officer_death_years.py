"""Check the Story 1 historical year index against the game roster."""
import json
import re
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


class OfficerDeathYears(unittest.TestCase):
    def test_index_matches_roster(self):
        roster = json.loads((ROOT / "data/person/officer_data.json").read_text(encoding="utf-8-sig"))
        index = (ROOT / "docs/PHASE7_2_3_OFFICER_DEATH_YEARS_ZH.md").read_text(encoding="utf-8-sig")
        entries = {}
        for line in index.splitlines():
            if not re.match(r"^\|\s*\d+\s*\|", line):
                continue
            number, name, year, note, sources = (cell.strip() for cell in line.strip("|").split("|"))
            officer_id = int(number)
            self.assertNotIn(officer_id, entries, name)
            self.assertTrue(note, name)
            if year:
                self.assertRegex(sources, r"\]\(https?://[^)]+\)", name)
            entries[officer_id] = (name, year)

        officers = roster["characters"]
        self.assertEqual(len(officers), roster["count"])
        self.assertEqual(len(entries), len(officers))
        self.assertEqual(set(entries), {o["id"] for o in officers})
        for officer in officers:
            with self.subTest(id=officer["id"]):
                if "death_year" in officer:
                    self.assertIs(type(officer["death_year"]), int)
                    self.assertGreater(officer["death_year"], officer["birth_year"])
                self.assertEqual(entries[officer["id"]],
                                 (officer["name_cn"], str(officer.get("death_year", ""))))
        filled = sum("death_year" in o for o in officers)
        self.assertIn(f"共 {len(officers)} 人，採錄 {filled} 人，留空 {len(officers) - filled} 人", index)


if __name__ == "__main__":
    unittest.main()
