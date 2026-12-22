#!/usr/bin/env python3
# #Cythisiax Added - resolve prototype ids the fork defines that Wizden already defines.
"""Wizden does not allow redefining a prototype id. Einstein Engines did, and the fork used that to
override Wizden content. A duplicate id stops prototype loading, so every integration test fails.

For each duplicate this script does one of two things in the fork trees (Content.FT14 and F14Pending):
  REMOVE  Wizden's version is the same thing or better: drop the fork's copy, so references get Wizden's.
  RENAME  The fork's version is its own content: give it an N14 id and point fork references at it.
          Where Wizden picks the id from a CVar, Content.FT14/Shared/_ft14/CCVar/FT14ConfigDefaultsSystem.cs
          points the CVar at the new id.

Text edits only, so comments and layout survive. Safe to re-run: a second run changes nothing.
Run after convert.py on a re-sync:  python -I Tools/f14port/dedupe.py [--dry-run]
"""
import argparse
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
TREES = [REPO / "Content.FT14" / "Resources" / "Prototypes", REPO / "F14Pending" / "Resources" / "Prototypes"]

# (kind, id, why)
REMOVE = [
    ("entity", "ActionToggleNightVision", "Wizden's action drives its NightVision system; the fork copy used EE ToggleActionEvent"),
    ("entity", "DrinkJuiceLemonCarton", "same carton as Wizden's"),
    ("entity", "DrinkJuicePineappleCarton", "same carton as Wizden's"),
    ("flavor", "mayojito", "identical to Wizden's"),
    # #Cythisiax Added - batch 2026-12-14
    ("reaction", "Mayojito", "identical to Wizden's"),
    ("reagent", "Mayojito", "Wizden's uses current metabolites; the fork copy is the old EE layout"),
    ("inventoryTemplate", "mannequin", "identical to Wizden's"),
    ("constructionGraph", "MeatSpike", "Wizden's meat spike graph and recipe (15 steel) replace the fork's 5-steel copy"),
    ("construction", "MeatSpikeConstruction", "its graph is Wizden's MeatSpike now, which has no MeatSpikeEnd node"),
    ("latheRecipe", "HydroponicsToolSpade", "no fork lathe lists it; Wizden's recipe stays"),
]

# (kind, old id, new id, reference patterns in fork YAML: regex with one group for the text before the id)
RENAME = [
    # #Cythisiax Added - the fork's own electrolysis recipe (8 ammonia + 3 oxygen); nothing references it by id
    ("reaction", "AmmoniaBreakdown", "N14AmmoniaBreakdown", []),
    ("entity", "BulletLaser", "N14BulletLaser",
     [r"(\b(?:parent|proto|prototype):\s*)", r"(\bparent:\s*\[[^\]]*?)"]),
    ("weightedRandomOre", "RandomOreDistributionStandard", "N14RandomOreDistributionStandard",
     [r"(\boreRarityPrototypeId:\s*)"]),
    ("soundCollection", "LobbyMusic", "N14LobbyMusic", []),           # CVar audio.lobby_music_collection
    ("soundCollection", "RoundEnd", "N14RoundEnd", []),               # CVar game.round_end_sound_collection
    ("guideEntry", "DefaultRuleset", "N14Ruleset", []),               # CVar server.rules_file
    ("guideEntry", "NewPlayer", "N14NewPlayer", []),                  # CVar server.default_guide
    ("guideEntry", "Species", "N14Species", []),                      # Wizden's character editor links "Species" (hard-coded)
    ("soundCollection", "BulletMiss", "N14BulletMiss", []),           # Wizden's FlyBySound default stays BulletMiss
    ("roundAnnouncement", "Welcome", "N14Welcome", []),               # Wizden's Welcome is commented out (round_announcements.yml)
]

ITEM_START = re.compile(r"^- ")


def items(lines: list[str]) -> list[tuple[int, int]]:
    """Top-level list items as (start, end) line ranges; leading comment lines stay with the previous item."""
    starts = [i for i, l in enumerate(lines) if ITEM_START.match(l.lstrip("﻿"))]
    return [(s, starts[n + 1] if n + 1 < len(starts) else len(lines)) for n, s in enumerate(starts)]


def kind_and_id(block: list[str]) -> tuple[str | None, str | None]:
    kind = pid = None
    for l in block:
        m = re.match(r"^(?:- |  )type:\s*([A-Za-z]+)", l.lstrip("﻿"))
        if m and kind is None:
            kind = m.group(1)
        m = re.match(r"^(?:- |  )id:\s*(\S+)", l.lstrip("﻿"))
        if m and pid is None:
            pid = m.group(1)
    return kind, pid


def process(path: Path, changes: list[str], dry: bool) -> None:
    text = path.read_text(encoding="utf-8-sig")
    lines = text.split("\n")
    out = list(lines)
    removed_any = False

    # Removals, bottom-up so ranges stay valid.
    for s, e in reversed(items(lines)):
        kind, pid = kind_and_id(lines[s:e])
        for rk, rid, why in REMOVE:
            if kind == rk and pid == rid:
                # Keep trailing comment lines that introduce the next item.
                end = e
                while end > s + 1 and (lines[end - 1].startswith("#") or not lines[end - 1].strip()):
                    end -= 1
                del out[s:end]
                changes.append(f"{path.relative_to(REPO)}: removed {kind} {pid} ({why})")
                removed_any = True
    lines = out

    # Renames: the definition, then references.
    for s, e in items(lines):
        kind, pid = kind_and_id(lines[s:e])
        for rk, old, new, _ in RENAME:
            if kind == rk and pid == old:
                for i in range(s, e):
                    if re.match(rf"^(?:- |  )id:\s*{re.escape(old)}\b", lines[i]):
                        lines[i] = re.sub(rf"\bid:(\s*){re.escape(old)}\b", rf"id:\g<1>{new}", lines[i], count=1)
                        changes.append(f"{path.relative_to(REPO)}: renamed {kind} {old} -> {new}")
    joined = "\n".join(lines)
    for _, old, new, patterns in RENAME:
        for pat in patterns:
            joined, n = re.subn(pat + rf"\b{re.escape(old)}\b", lambda m: m.group(1) + new, joined)
            if n:
                changes.append(f"{path.relative_to(REPO)}: {n} reference(s) {old} -> {new}")

    if joined == text:
        return
    if not dry:
        if removed_any and not any(ITEM_START.match(l.lstrip("﻿")) for l in joined.split("\n")):
            path.unlink()
            changes.append(f"{path.relative_to(REPO)}: deleted (no prototypes left)")
        else:
            path.write_text(joined, encoding="utf-8", newline="\n")


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()
    changes: list[str] = []
    for tree in TREES:
        for path in sorted(tree.rglob("*.yml")):
            process(path, changes, args.dry_run)
    for c in changes:
        print(c)
    print(f"{len(changes)} changes{' (dry run)' if args.dry_run else ''}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
