#!/usr/bin/env python3
"""Download the poe2db.tw pages the data store is built from into one bundle (replaces the old in-browser export snippet).

Usage: poe2db_export.py [out.json]   (default: research/poe2db/poe2db_export_v3.json)
Bundle (same shape as the earlier browser exports, read by poe2db_parse.py, poe2db_items.py via raw_pages, poe2db_uniques.py):
  { "exportedAt": ISO time, "source": "https://poe2db.tw/us/",
    "modsview": { page: <argument of `new ModsView({...})` on that page> },
    "raw": { page: <html> },
    "calcPages": [ the attribute sub-pages of armour/shields and the jewel pages ] }
- every equipment page carries its modifier pool inline as `new ModsView({...})` (valid JSON)
- armour classes have one pool per defence combination (Gloves_str, ..., Body_Armours_str_dex_int); shields split into
  Tower_Shields_str/_str_dex/_str_int, Targes, Crest_Shields and Bucklers since 1.0
- relic, tablet and waystone pages are out of the simulator's scope and are not exported
The file is written to a temporary path first and moved into place only when the bundle is complete.
"""
import datetime
import json
import sys
import time
import urllib.error
import urllib.request
from pathlib import Path

BASE = "https://poe2db.tw/us/"
HEADERS = {"User-Agent": "POE2Crafting data export"}
PAUSE = 0.4

WEAPONS = ["Claws", "Daggers", "Wands", "One_Hand_Swords", "One_Hand_Axes", "One_Hand_Maces", "Sceptres", "Spears", "Flails",
           "Bows", "Staves", "Two_Hand_Swords", "Two_Hand_Axes", "Two_Hand_Maces", "Quarterstaves", "Crossbows", "Traps", "Talismans"]
OTHER = ["Quivers", "Bucklers", "Foci", "Targes", "Crest_Shields", "Amulets", "Rings", "Belts", "Life_Flasks", "Mana_Flasks", "Charms"]
ATTRIBUTES = ["str", "dex", "int", "str_dex", "str_int", "dex_int", "str_dex_int"]
ARMOUR = {"Gloves": ATTRIBUTES[:6], "Boots": ATTRIBUTES[:6], "Helmets": ATTRIBUTES[:6], "Body_Armours": ATTRIBUTES,
          "Tower_Shields": ["str", "str_dex", "str_int"]}
JEWELS = ["Ruby", "Emerald", "Sapphire", "Diamond", "Time-Lost_Ruby", "Time-Lost_Emerald", "Time-Lost_Sapphire", "Time-Lost_Diamond"]
CALC_PAGES = [f"{cls}_{attr}" for cls, attrs in ARMOUR.items() for attr in attrs] + JEWELS
MODSVIEW_PAGES = WEAPONS + OTHER + CALC_PAGES
# list pages parsed by poe2db_items.py (currencies, omens, essences, augments, ...), poe2db_uniques.py and the icon script
RAW_PAGES = ["Shields", "Tower_Shields", "Gloves", "Boots", "Body_Armours", "Helmets", "Jewels", "Crafting", "Modifiers",
             "Desecrated_Modifiers", "Omen", "Stackable_Currency", "Essence", "Augment", "Catalysts", "Reforging_Bench",
             "Liquid_Emotions", "Items", "Unique_item", "Cultivated", "Conquerors_of_Wraeclast"]


def fetch(page: str) -> str:
    request = urllib.request.Request(BASE + page, headers=HEADERS)
    for attempt in range(3):
        try:
            with urllib.request.urlopen(request, timeout=60) as resp:
                return resp.read().decode("utf-8", "replace")
        except urllib.error.HTTPError:
            raise
        except Exception:  # network hiccup: retry
            if attempt == 2:
                raise
            time.sleep(2 + attempt * 3)
    raise RuntimeError(page)


def modsview(html: str):
    """The JSON argument of `new ModsView({...})`, found by brace matching outside of strings; None for a page without a pool
    (no call, or `new ModsView([])` as on Crest_Shields)."""
    start = html.find("new ModsView(")
    if start < 0:
        return None
    i = start + len("new ModsView(")
    while html[i].isspace():
        i += 1
    if html[i] != "{":
        return None
    depth, in_string, escaped = 0, False, False
    for k in range(i, len(html)):
        c = html[k]
        if in_string:
            if escaped:
                escaped = False
            elif c == "\\":
                escaped = True
            elif c == '"':
                in_string = False
        elif c == '"':
            in_string = True
        elif c == "{":
            depth += 1
        elif c == "}":
            depth -= 1
            if depth == 0:
                return json.loads(html[i:k + 1])
    raise ValueError("unterminated ModsView argument")


def main(out: Path) -> None:
    bundle = {"exportedAt": datetime.datetime.now(datetime.timezone.utc).isoformat().replace("+00:00", "Z"),
              "source": BASE, "modsview": {}, "raw": {}, "calcPages": CALC_PAGES}
    missing = []
    for page in MODSVIEW_PAGES:
        mv = modsview(fetch(page))
        if mv is None:
            missing.append(page)
        else:
            bundle["modsview"][page] = mv
            print(f"modsview {page}: {sum(len(v) for v in mv.values() if isinstance(v, list))} entries")
        time.sleep(PAUSE)
    for page in RAW_PAGES:
        try:
            bundle["raw"][page] = fetch(page)
            print(f"raw {page}: {len(bundle['raw'][page])} chars")
        except urllib.error.HTTPError as e:
            missing.append(f"{page} ({e.code})")
        time.sleep(PAUSE)
    if missing:
        print("MISSING:", ", ".join(missing))
    if len(bundle["modsview"]) < len(MODSVIEW_PAGES) * 0.9:
        sys.exit("too many pages without a modifier pool - bundle not written")
    text = json.dumps(bundle, ensure_ascii=False)
    tmp = out.with_suffix(".tmp")
    out.parent.mkdir(parents=True, exist_ok=True)
    tmp.write_text(text, encoding="utf-8")
    tmp.replace(out)
    print(f"written {out} ({len(text) // 1024} KiB, {len(bundle['modsview'])} pools, {len(bundle['raw'])} raw pages)")


if __name__ == "__main__":
    default = Path(__file__).resolve().parent.parent / "research" / "poe2db" / "poe2db_export_v3.json"
    main(Path(sys.argv[1]) if len(sys.argv) > 1 else default)
