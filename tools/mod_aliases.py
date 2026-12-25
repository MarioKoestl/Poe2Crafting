#!/usr/bin/env python3
"""Map the modifier ids of the previous data store to the ids of a new one, so saved projects and guides keep their mods.

Usage: mod_aliases.py <old mods.json> <new mods.json> <aliases.json> <retired_mods.json>
- poe2db's ids are not stable across its updates (hover hashes, content keys whose text changed with a rebalance): every old
  id missing from the new store is matched by content, from the strictest key to the loosest one that is still unique, always
  within the same category and affix type (a modifier that moved from suffix to prefix is a different modifier):
    1. name + level + text                 (same modifier, new id)
    2. name + level + text without numbers (values rebalanced)
    3. family + name + level
    4. family + level + text without numbers
    5. family + name                       (level moved)
- an old modifier without a match no longer rolls (removed or changed in kind, e.g. "increased" -> "more" Spell Damage): its
  definition goes to retired_mods.json, so items that still carry it (saved projects, legacy items) keep showing it
- existing aliases are kept and re-pointed when their target id disappeared as well (chains collapse to the newest id);
  retired modifiers accumulate across updates
- results are written to temporary files first and then moved into place
"""
import json
import re
import sys
from collections import defaultdict
from pathlib import Path

NUMBER = re.compile(r"[-+]?\d+(?:\.\d+)?")


KEY_COUNT = 5


def keys(m):
    shape = NUMBER.sub("#", m["text"])
    kind = (m["category"], m["gen"])
    return [
        kind + (m["name"], m["level"], m["text"]),
        kind + (m["name"], m["level"], shape),
        kind + (m["family"], m["name"], m["level"]),
        kind + (m["family"], m["level"], shape),
        kind + (m["family"], m["name"]),
    ]


def write(path, data):
    text = json.dumps(data, ensure_ascii=False, indent=1)
    tmp = path.with_suffix(".tmp")
    tmp.write_text(text, encoding="utf-8")
    tmp.replace(path)


def main(old_path, new_path, out_path, retired_path):
    old = json.loads(Path(old_path).read_text(encoding="utf-8"))
    new = json.loads(Path(new_path).read_text(encoding="utf-8"))
    out, retired_out = Path(out_path), Path(retired_path)
    aliases = json.loads(out.read_text(encoding="utf-8")) if out.exists() else {}
    retired = {m["id"]: m for m in json.loads(retired_out.read_text(encoding="utf-8"))} if retired_out.exists() else {}
    new_ids = {m["id"] for m in new}
    index = [defaultdict(list) for _ in range(KEY_COUNT)]
    for m in new:
        for level, key in enumerate(keys(m)):
            index[level][key].append(m["id"])

    def match(m):
        for level, key in enumerate(keys(m)):
            hits = index[level].get(key, [])
            if len(hits) == 1:
                return hits[0], level
        return None, None

    old_by_id = {m["id"]: m for m in old}
    stats = defaultdict(int)
    for m in old:
        if m["id"] in new_ids:
            continue
        target, level = match(m)
        if target:
            aliases[m["id"]] = target
            stats[f"key{level + 1}"] += 1
        else:
            retired[m["id"]] = m
            stats["retired"] += 1
    # earlier aliases whose target vanished now: follow the target's own new alias
    for source, target in list(aliases.items()):
        if target not in new_ids:
            if target in aliases and aliases[target] in new_ids:
                aliases[source] = aliases[target]
            elif target in old_by_id:
                hit, _ = match(old_by_id[target])
                if hit:
                    aliases[source] = hit
                # else: the target is retired now and the alias leads there
            elif target not in retired:
                del aliases[source]
    aliases = {k: v for k, v in sorted(aliases.items()) if k not in new_ids}
    # a modifier that rolls again (same id back in the store) is no longer retired
    retired = [m for k, m in sorted(retired.items()) if k not in new_ids and k not in aliases]
    retired_ids = {m["id"] for m in retired}
    aliases = {k: v for k, v in aliases.items() if v in new_ids or v in retired_ids}
    write(out, aliases)
    write(retired_out, retired)
    print(f"aliases: {len(aliases)}, retired: {len(retired)} ({dict(stats)})")


if __name__ == "__main__":
    main(*sys.argv[1:5])
