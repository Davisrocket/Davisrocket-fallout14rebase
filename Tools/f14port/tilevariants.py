#!/usr/bin/env python3
# #Cythisiax Added - clamps saved tile variants to what the port's tile definitions have.
# Some tile IDs exist in both the fork and Wizden (FloorCave, FloorConcrete, FloorWoodLarge, ...). The port uses
# Wizden's definition, which can have fewer variants than the fork's (FloorCave: 7 -> 1). A saved map keeps the
# fork's variant byte, and a variant past the tile's count draws the missing-texture checker in game.
# A variant out of range becomes variant % count, so the floor keeps some of its spread where the tile still has it.
#
#   python Tools/f14port/tilevariants.py         # fix Content.FT14 and F14Pending maps in place
#   python Tools/f14port/tilevariants.py --dry   # report only
# Deterministic and idempotent: a fixed file is left unchanged on the next run.
import base64
import re
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MAP_ROOTS = [ROOT / "Content.FT14" / "Resources" / "Maps", ROOT / "F14Pending" / "Resources" / "Maps"]
PROTO_ROOTS = [ROOT / "Resources" / "Prototypes", ROOT / "Content.FT14" / "Resources" / "Prototypes"]


def tile_variants():
    """Tile ID -> variant count, from every `type: tile` prototype the port loads."""
    counts = {}
    for root in PROTO_ROOTS:
        for path in root.rglob("*.yml"):
            text = path.read_text(encoding="utf-8", errors="ignore")
            if "type: tile" not in text:
                continue
            for block in re.split(r"\n- ", "\n" + text):
                if not re.search(r"^\s*type:\s*tile\s*$", block, re.M):
                    continue
                m = re.search(r"^\s*id:\s*(\S+)", block, re.M)
                if not m:
                    continue
                v = re.search(r"^\s*variants:\s*(\d+)", block, re.M)
                counts[m.group(1)] = int(v.group(1)) if v else 1
    counts.pop("Space", None)  # never drawn, so its variant does not matter
    return counts


def fix_map(path, counts, dry, report):
    raw = path.read_bytes()
    text = raw.decode("utf-8-sig")
    m = re.search(r"^tilemap:\n((?:[ \t]+.*\n)+)", text, re.M)
    if not m:
        return False
    tilemap = {int(k): v for k, v in re.findall(r"^\s+(\d+):\s*(\S+)\s*$", m.group(1), re.M)}

    def fix_chunk(cm):
        tiles, version = cm.group(2), int(cm.group(4))
        data = bytearray(base64.b64decode(tiles))
        size = 6 if version >= 6 else 4
        changed = False
        for i in range(0, len(data) - size + 1, size):
            tid = int.from_bytes(data[i:i + (4 if version >= 6 else 2)], "little")
            vi = i + size - 1
            name = tilemap.get(tid)
            count = counts.get(name, 0)
            if count and data[vi] >= count:
                data[vi] = data[vi] % count
                report[name] += 1
                changed = True
        if not changed:
            return cm.group(0)
        return cm.group(1) + base64.b64encode(bytes(data)).decode("ascii") + cm.group(3) + cm.group(4)

    new = re.sub(r"(tiles: )([A-Za-z0-9+/=]+)(\s*\n\s*version: )(\d+)", fix_chunk, text)
    if new == text:
        return False
    if not dry:
        nl = "\r\n" if b"\r\n" in raw else "\n"
        out = new.replace("\r\n", "\n").replace("\n", nl)
        path.write_bytes(("﻿" if raw.startswith(b"\xef\xbb\xbf") else "").encode("utf-8") + out.encode("utf-8"))
    return True


def main():
    dry = "--dry" in sys.argv
    counts = tile_variants()
    total = Counter()
    for root in MAP_ROOTS:
        for path in sorted(root.rglob("*.yml")):
            report = Counter()
            if fix_map(path, counts, dry, report):
                total.update(report)
                print(f"{'would fix' if dry else 'fixed'} {path.relative_to(ROOT)}: "
                      + ", ".join(f"{k} {v}" for k, v in report.most_common()))
    print("tiles clamped:", dict(total.most_common()) or "none")


if __name__ == "__main__":
    main()
