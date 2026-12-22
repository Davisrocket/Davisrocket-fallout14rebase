#!/usr/bin/env python3
# #Cythisiax Added - map readiness checker: what a saved map needs before Wizden can load it with no errors.
"""For each map file, list what it names that the live port does not define.

  entity   `- proto: X` entries: live, migrated (Resources/migration.yml, Content.FT14 Migrations), pending
           (defined only in F14Pending) or missing (defined nowhere in the port)
  tile     tilemap ids: live tile / tileAlias, pending, or missing
  comp     component types saved on map entities that no live C# component has

    python -I Tools/f14port/mapready.py F14Pending/Resources/Maps/_ft14/Wendover.yml ...
    python -I Tools/f14port/mapready.py --all              # every map under F14Pending/Resources/Maps
    python -I Tools/f14port/mapready.py --all --json out.json --md out.md

Read only. Exit status 0 when every map named is ready (nothing pending or missing).
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from collections import Counter
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import ready  # noqa: E402
import pendingref  # noqa: E402

REPO = ready.REPO
PENDING_MAPS = REPO / "F14Pending" / "Resources" / "Maps"
MIGRATIONS = [REPO / "Resources" / "migration.yml", *sorted((REPO / "Content.FT14" / "Resources" / "Migrations").glob("*.yml")),
              *sorted((REPO / "Resources" / "Migrations").glob("*.yml"))]

RE_PROTO = re.compile(r"^- proto: (.*)$")
RE_TILEMAP_ENTRY = re.compile(r"^  -?\s*(\d+):\s*(\S+)\s*$")
RE_COMP = re.compile(r"^\s+- type: (\w+)\s*$")
RE_SECTION = re.compile(r"^(meta|maps|grids|orphans|nullspace|tilemap|entities):")
RE_MIG =re.compile(r"^([A-Za-z0-9_\-]+):\s*(\S*)")


def migrations() -> dict[str, str]:
    out: dict[str, str] = {}
    for path in MIGRATIONS:
        if not path.is_file():
            continue
        for line in ready.read_text(path).splitlines():
            m = RE_MIG.match(line.split("#", 1)[0])  # an inline comment is not the target
            if m and not line.startswith("#"):
                out[m.group(1)] = m.group(2).strip("'\"")
    return out


def scan_map(path: Path) -> tuple[Counter, set[str], Counter]:
    protos: Counter = Counter()
    tiles: set[str] = set()
    comps: Counter = Counter()
    section = None
    current = None
    with path.open(encoding="utf-8", errors="ignore") as fh:
        for line in fh:
            # only the save format's own top-level keys open a section: multi-line strings can start at column 0
            m = RE_SECTION.match(line)
            if m:
                section = m.group(1)
                continue
            if section == "tilemap":
                m = RE_TILEMAP_ENTRY.match(line)
                if m:
                    tiles.add(m.group(2))
            elif section == "entities":
                m = RE_PROTO.match(line)
                if m:
                    current = m.group(1).strip().strip("'\"")
                    continue
                if current is not None and line.startswith("  - uid:"):
                    protos[current] += 1
                    continue
                m = RE_COMP.match(line)
                if m:
                    comps[m.group(1)] += 1
    protos.pop("", None)
    return protos, tiles, comps


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("maps", nargs="*")
    ap.add_argument("--all", action="store_true")
    ap.add_argument("--live", action="store_true")  # #Cythisiax Added - every map under Content.FT14/Resources/Maps
    ap.add_argument("--json")
    ap.add_argument("--md")
    args = ap.parse_args()

    paths = [Path(p) if Path(p).is_absolute() else REPO / p for p in args.maps]
    if args.all:
        paths += sorted(PENDING_MAPS.rglob("*.yml"))
    if args.live:
        paths += sorted((REPO / "Content.FT14" / "Resources" / "Maps").rglob("*.yml"))
    if not paths:
        ap.error("name maps or pass --all")

    reg, _, _ = ready.build_live_registry()
    live_ents = {i for k, i in reg.ids if k == "entity"}
    live_tiles = {i for k, i in reg.ids if k in ("tile", "tileAlias")}
    pend_ents = pendingref.proto_ids([ready.PENDING_ROOT], "entity")
    pend_tiles = pendingref.proto_ids([ready.PENDING_ROOT], "tile")
    mig = migrations()

    report = {}
    for path in paths:
        protos, tiles, comps = scan_map(path)
        r = {"entities": sum(protos.values()), "pending": {}, "missing": {}, "migrated_dead": {},
             "tiles_pending": [], "tiles_missing": [], "comps_missing": {}}
        for pid, n in protos.items():
            if pid in live_ents:
                continue
            if pid in mig:
                tgt = mig[pid]
                if tgt in ("", "null") or tgt in live_ents:
                    continue
                r["migrated_dead"][f"{pid}->{tgt}"] = n
                continue
            (r["pending"] if pid in pend_ents else r["missing"])[pid] = n
        for t in sorted(tiles):
            if t in live_tiles or t == "Space":
                continue
            (r["tiles_pending"] if t in pend_tiles else r["tiles_missing"]).append(t)
        for c, n in comps.items():
            if c not in reg.components:
                r["comps_missing"][c] = n
        rel = path.resolve().relative_to(REPO).as_posix()
        report[rel] = r
        bad = len(r["pending"]) + len(r["missing"]) + len(r["migrated_dead"]) + len(r["tiles_pending"]) \
            + len(r["tiles_missing"]) + len(r["comps_missing"])
        print(f"{rel}: {r['entities']} ents | pending ids {len(r['pending'])} ({sum(r['pending'].values())}) "
              f"missing ids {len(r['missing'])} ({sum(r['missing'].values())}) migrated-dead {len(r['migrated_dead'])} "
              f"| tiles pending {len(r['tiles_pending'])} missing {len(r['tiles_missing'])} "
              f"| comps missing {len(r['comps_missing'])}{'  READY' if not bad else ''}")

    if args.json:
        Path(args.json).write_text(json.dumps(report, indent=1, sort_keys=True), encoding="utf-8", newline="\n")
    if args.md:
        agg: dict[str, Counter] = {k: Counter() for k in ("pending", "missing", "migrated_dead", "comps_missing")}
        tiles_p, tiles_m = Counter(), Counter()
        for r in report.values():
            for k in agg:
                for i, n in r[k].items():
                    agg[k][i] += n
            tiles_p.update(r["tiles_pending"])
            tiles_m.update(r["tiles_missing"])
        lines = ["# Map readiness (Tools/f14port/mapready.py)", "",
                 f"{len(report)} maps.", ""]
        for k, title in (("pending", "Entity ids defined only in F14Pending"), ("missing", "Entity ids defined nowhere"),
                         ("migrated_dead", "Migrations to a dead id"), ("comps_missing", "Components with no live C#")):
            lines += [f"## {title} ({len(agg[k])})", ""]
            lines += [f"- `{i}` x{n}" for i, n in agg[k].most_common()] + [""]
        lines += [f"## Tiles pending ({len(tiles_p)})", ""] + [f"- `{t}` ({n} maps)" for t, n in tiles_p.most_common()] + [""]
        lines += [f"## Tiles missing ({len(tiles_m)})", ""] + [f"- `{t}` ({n} maps)" for t, n in tiles_m.most_common()] + [""]
        Path(args.md).write_text("\n".join(lines), encoding="utf-8", newline="\n")
    return 0 if all(not (r["pending"] or r["missing"] or r["migrated_dead"] or r["tiles_pending"] or r["tiles_missing"]
                         or r["comps_missing"]) for r in report.values()) else 1


if __name__ == "__main__":
    sys.exit(main())
