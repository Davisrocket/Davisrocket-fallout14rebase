#!/usr/bin/env python3
# #Cythisiax Added - converts the fork's saved map files to what Wizden's engine and content expect.
# Saved maps hold per-entity component data, which the prototype converter (convert.py) never sees.
#
# Rules:
#   - EE kept the common action fields (container, attachedEntity, toggled, ...) on InstantAction /
#     EntityTargetAction / WorldTargetAction; Wizden keeps them on ActionComponent (`- type: Action`).
#     A saved action whose `container` sits on the typed component leaves ActionComponent.Container null,
#     and HandheldLightSystem's EnsureAction asserts at map init.
#   - A Storage a mapper added on the map, to an entity whose prototype has no Storage, has no grid. Wizden's client
#     finds no room for the stored items when the container state arrives and ejects them mid-insert (a debug
#     assert crashes the client; release builds desync). Such a Storage gets the fork shelves' 10x4 grid.
#   - Saved storage layouts (storedItems positions) were packed at the fork's item sizes. Wizden grew some items
#     (tins, meat: Tiny -> Small), so a saved layout can overlap or leave the grid, and the client ejects what it
#     cannot place. Such a layout is re-packed at Wizden's shapes, first fit, in the saved order.
#
#   python Tools/f14port/mapfix.py            # fix Content.FT14 and F14Pending maps in place
#   python Tools/f14port/mapfix.py --dry      # report only
# Deterministic and idempotent: a fixed file is left unchanged on the next run.
import re
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MAP_ROOTS = [ROOT / "Content.FT14" / "Resources" / "Maps", ROOT / "F14Pending" / "Resources" / "Maps"]

EE_ACTION_TYPES = {"InstantAction", "EntityTargetAction", "WorldTargetAction", "EntityWorldTargetAction"}
# ActionComponent data fields (Content.Shared/Actions/Components/ActionComponent.cs) that saved maps carry
ACTION_FIELDS = {"container", "attachedEntity", "toggled", "enabled", "cooldown", "useDelay", "entIcon",
                 "temporary", "priority", "startDelay"}

RE_COMP = re.compile(r"^(\s*)- type: (\S+)\s*$")
PROTO_ROOTS = [ROOT / "Resources" / "Prototypes", ROOT / "Content.FT14" / "Resources" / "Prototypes"]
MAP_STORAGE_GRID = "0,0,9,3"  # the fork's N14ShelfWood1 / bookshelf grid


ITEM_SHAPES = {"Tiny": [(0, 0, 0, 0)], "Small": [(0, 0, 0, 1)], "Normal": [(0, 0, 1, 1)],
               "Large": [(0, 0, 3, 1)], "Huge": [(0, 0, 3, 3)], "Ginormous": [(0, 0, 5, 5)]}
PROTO_PARENTS: dict[str, list[str]] = {}
PROTO_FIELDS: dict[str, dict[tuple[str, str], str]] = {}  # (component, field) -> raw yaml value text


def _boxes(raw: str | None) -> list[tuple[int, int, int, int]]:
    return [tuple(int(v) for v in b.split(",")) for b in re.findall(r"-?\d+,-?\d+,-?\d+,-?\d+", raw or "")]


def proto_field(ent: str | None, comp: str, fld: str, seen: frozenset = frozenset()) -> str | None:
    if ent is None or ent in seen:
        return None
    own = PROTO_FIELDS.get(ent, {}).get((comp, fld))
    if own is not None:
        return own
    for par in PROTO_PARENTS.get(ent, ()):
        got = proto_field(par, comp, fld, seen | {ent})
        if got is not None:
            return got
    return None


def item_shape(ent: str | None) -> list[tuple[int, int, int, int]]:
    shape = _boxes(proto_field(ent, "Item", "shape"))
    if shape:
        return shape
    size = (proto_field(ent, "Item", "size") or "Small").split("#")[0].strip()
    return ITEM_SHAPES.get(size, ITEM_SHAPES["Small"])


def _cells(shape, pos, rot) -> set[tuple[int, int]]:
    out = set()
    for x0, y0, x1, y1 in shape:
        for x in range(x0, x1 + 1):
            for y in range(y0, y1 + 1):
                cx, cy = (y, x) if rot in ("East", "West") else (x, y)
                out.add((cx + pos[0], cy + pos[1]))
    return out


def storage_protos() -> set[str]:
    """Entity ids whose prototype chain has a Storage component."""
    parents = PROTO_PARENTS
    own: set[str] = set()
    for root in PROTO_ROOTS:
        for path in root.rglob("*.yml"):
            # one prototype document at a time: `parent:` may come before or after `id:`
            for doc in re.split(r"\n(?=- type: )", path.read_text(encoding="utf-8", errors="replace")):
                m = re.search(r"^  id: (\S+)", doc, re.M)
                if not m or not doc.startswith("- type: entity"):
                    continue
                ent = m.group(1)
                pm = re.search(r"^  parent: (.+)$", doc, re.M)
                if pm:
                    val = pm.group(1).split("#")[0].strip()
                    if val.startswith("["):
                        val = val.strip("[]")
                        parents[ent] = [x.strip() for x in val.split(",") if x.strip()]
                    else:
                        parents[ent] = [val]
                else:
                    lst = re.search(r"^  parent:\s*\n((?:  - \S+\s*\n)+)", doc, re.M)
                    parents[ent] = re.findall(r"^  - (\S+)", lst.group(1), re.M) if lst else []
                if re.search(r"^  - type: Storage\s*(?:#.*)?$", doc, re.M):
                    own.add(ent)
                fields = PROTO_FIELDS.setdefault(ent, {})
                for cm in re.finditer(r"^  - type: (Item|Storage)\s*(?:#.*)?\n((?:    .*\n?)*)", doc, re.M):
                    for fm in re.finditer(r"^    (\w+):(.*(?:\n    [ -].*)*)", cm.group(2), re.M):
                        fields.setdefault((cm.group(1), fm.group(1)), fm.group(2))

    memo: dict[str, bool] = {}

    def has(ent: str, seen: frozenset = frozenset()) -> bool:
        if ent in memo:
            return memo[ent]
        if ent in seen:
            return False
        res = ent in own or any(has(p, seen | {ent}) for p in parents.get(ent, ()))
        memo[ent] = res
        return res

    return {e for e in parents if has(e)}


def repack_storage(text: str, stats: Counter) -> str:
    """Re-pack saved storage layouts that no longer fit at Wizden's item shapes."""
    uid_proto: dict[str, str] = {}
    proto = None
    for line in text.split("\n"):
        m = re.match(r"^- proto: (\S+)", line)
        if m:
            proto = m.group(1)
        m = re.match(r"^  - uid: (\d+)$", line)
        if m and proto:
            uid_proto[m.group(1)] = proto

    def fix_block(m: re.Match) -> str:
        block = m.group(0)
        holder = uid_proto.get(m.group(1))
        sm = re.search(r"(\n    - type: Storage\n(?:      .*\n)*?      storedItems:\n)((?:        .*\n)+)", block)
        if not sm:
            return block
        items = re.findall(r"        (\d+):\n          position: (-?\d+),(-?\d+)\n          _rotation: (\w+)\n", sm.group(2))
        if not items:
            return block
        grid: set[tuple[int, int]] = set()
        for box in _boxes(re.search(r"\n      grid:\n((?:      - .*\n)+)", block).group(1)
                          if re.search(r"\n      grid:\n", block) else proto_field(holder, "Storage", "grid")):
            grid |= _cells([box], (0, 0), "South")
        if not grid:
            return block
        used: set[tuple[int, int]] = set()
        ok = True
        for uid, x, y, rot in items:
            c = _cells(item_shape(uid_proto.get(uid)), (int(x), int(y)), rot)
            if used & c or not c <= grid:
                ok = False
                break
            used |= c
        if ok:
            return block
        # first fit, row by row, at both rotations, in the saved order
        xs = sorted({c[0] for c in grid}); ys = sorted({c[1] for c in grid})
        used = set(); out = []
        for uid, x, y, rot in items:
            shape = item_shape(uid_proto.get(uid))
            placed = None
            for r in ("South", "East"):
                for cy in ys:
                    for cx in xs:
                        c = _cells(shape, (cx, cy), r)
                        if c <= grid and not used & c:
                            placed = (cx, cy, r, c)
                            break
                    if placed:
                        break
                if placed:
                    break
            if placed is None:  # cannot fit: keep the saved spot; the item still exists, the server keeps it
                out.append(f"        {uid}:\n          position: {x},{y}\n          _rotation: {rot}\n")
                stats[f"{holder}: stored item does not fit at Wizden size"] += 1
                continue
            used |= placed[3]
            out.append(f"        {uid}:\n          position: {placed[0]},{placed[1]}\n          _rotation: {placed[2]}\n")
        stats[f"{holder}: storage layout re-packed at Wizden item sizes"] += 1
        new_items = "".join(out)
        return block[:sm.start(2)] + new_items + block[sm.end(2):]

    return re.sub(r"(?ms)^  - uid: (\d+)\n.*?(?=^  - uid: |^- proto: |\Z)", fix_block, text)


def fix_map_storage(lines: list[str], stats: Counter, with_storage: set[str]) -> list[str]:
    out: list[str] = []
    proto = None
    i = 0
    while i < len(lines):
        line = lines[i]
        m = re.match(r"^- proto: (\S+)", line)
        if m:
            proto = m.group(1)
        m = RE_COMP.match(line)
        if m and m.group(2) == "Storage" and proto and proto not in with_storage:
            field_ind = m.group(1) + "  "
            j = i + 1
            while j < len(lines) and lines[j].startswith(field_ind) and not RE_COMP.match(lines[j]):
                j += 1
            body = lines[i + 1:j]
            out.append(line)
            if not any(b.startswith(field_ind + "grid:") for b in body):
                out.append(f"{field_ind}grid:  # #Cythisiax Added - mapfix.py: map-only Storage had no grid")
                out.append(f"{field_ind}- {MAP_STORAGE_GRID}")
                stats[f"{proto}: map-only Storage given a grid"] += 1
            out.extend(body)
            i = j
            continue
        out.append(line)
        i += 1
    return out


def fix_actions(lines: list[str], stats: Counter) -> list[str]:
    out: list[str] = []
    i = 0
    while i < len(lines):
        m = RE_COMP.match(lines[i])
        if not m or m.group(2) not in EE_ACTION_TYPES:
            out.append(lines[i])
            i += 1
            continue
        ind = m.group(1)
        field_ind = ind + "  "
        j = i + 1
        body: list[str] = []
        while j < len(lines) and lines[j].startswith(field_ind) and not RE_COMP.match(lines[j]):
            body.append(lines[j])
            j += 1
        moved, kept, k = [], [], 0
        while k < len(body):
            key = re.match(r"^\s*([A-Za-z]+):", body[k])
            # a field and its nested continuation lines (deeper indent) travel together
            chunk = [body[k]]
            k += 1
            while k < len(body) and len(body[k]) - len(body[k].lstrip()) > len(field_ind):
                chunk.append(body[k])
                k += 1
            (moved if key and key.group(1) in ACTION_FIELDS else kept).extend(chunk)
        if moved:
            stats[f"{m.group(2)}: action fields -> Action"] += 1
            if kept:
                out.append(lines[i])
                out.extend(kept)
            out.append(f"{ind}- type: Action")
            out.extend(moved)
        else:
            out.append(lines[i])
            out.extend(body)
        i = j
    return out


# #Cythisiax Added - saved component data the port has no component for. The map loader errors on an unknown component,
# and none of these carries state worth keeping: surgery tools (surgery is dropped), EE `Sharp` (the prototypes use
# Wizden's Tool Slicing quality, convert.py), PottedPlantHide (EE), and the EE map `Weather` block (Wizden keeps weather
# as status effects on the map; every saved EE entry had ended, endTime 0; MapWeatherPool drives it now).
DEAD_COMPONENTS = {"BoneSaw", "Scalpel", "Sharp", "PottedPlantHide", "Weather"}


def drop_dead_components(lines: list[str], stats: Counter) -> list[str]:
    out: list[str] = []
    i = 0
    while i < len(lines):
        m = RE_COMP.match(lines[i])
        if not m or m.group(2) not in DEAD_COMPONENTS:
            out.append(lines[i])
            i += 1
            continue
        field_ind = m.group(1) + "  "
        j = i + 1
        while j < len(lines) and lines[j].startswith(field_ind) and not RE_COMP.match(lines[j]):
            j += 1
        stats[f"{m.group(2)}: dead component dropped"] += 1
        i = j
    return out


# #Cythisiax Added - the fork's _MultiZ was never ported; its stacked maps ride on the CMU z-levels (CMUZLevel*).
#   - the `MZInteriorLevel` map component (a level of only upper floors) is `CMUZLevelInterior`;
#   - MZStairs* entities: the fork turned the exit with the stairs' rotation (exit = rot * (0,1)); the CMU stairs take a
#     cardinal `direction` instead: up stairs trigger walking off in the exit direction, down stairs walking against it,
#     so down stairs get the opposite of the exit direction. North (the default) is not written.
CARDINALS = ["North", "West", "South", "East"]  # exit direction of a rotation of 0, 90, 180, 270 degrees (counter-clockwise)
RE_STAIR_PROTO = re.compile(r"^- proto: MZStairs(Up|Down)\w*\s*$")
RE_ROT = re.compile(r"^      rot: (-?[\d.]+(?:E[-+]?\d+)?) rad\s*$")


def rename_map_components(lines: list[str], stats: Counter) -> list[str]:
    out = []
    for line in lines:
        if line == "    - type: MZInteriorLevel":
            line = "    - type: CMUZLevelInterior"
            stats["MZInteriorLevel: renamed to CMUZLevelInterior"] += 1
        out.append(line)
    return out


# #Cythisiax Added - the engine migrates the prototype of a placed entity, but not ids inside a saved RandomSpawner
# list, so those spawn a missing prototype at map init and the round fails to start. Rename them through the
# entity migration files; SPAWN_LIST_RENAMES covers fork ids with no migration entry.
SPAWN_LIST_RENAMES = {"AsteroidRockOreCrab": "AsteroidRockMining"}  # DeltaV ore-crab rock; nearest Wizden rock
RE_SPAWN_LIST_KEY = re.compile(r"^\s+(prototypes|rarePrototypes|offsetPrototypes):\s*$")
RE_SPAWN_LIST_ITEM = re.compile(r"^(\s+- )([A-Za-z][A-Za-z0-9_]*)(\s*)$")


def entity_migrations() -> dict[str, str]:
    mig: dict[str, str] = {}
    files = [ROOT / "Resources" / "migration.yml"]
    files += sorted((ROOT / "Content.FT14" / "Resources" / "Migrations").glob("*.yml"))
    for f in files:
        if not f.exists():
            continue
        for line in f.read_text(encoding="utf-8-sig").split("\n"):
            m = re.match(r"^([A-Za-z0-9_]+): *([A-Za-z0-9_]+)\s*(#.*)?$", line)
            if m and m.group(2) != "null":
                mig[m.group(1)] = m.group(2)
    mig.update(SPAWN_LIST_RENAMES)
    return mig


def fix_spawner_lists(lines: list[str], stats: Counter, mig: dict[str, str]) -> list[str]:
    out = []
    in_list = False
    for line in lines:
        if RE_SPAWN_LIST_KEY.match(line):
            in_list = True
            out.append(line)
            continue
        if in_list:
            m = RE_SPAWN_LIST_ITEM.match(line)
            if m:
                new = m.group(2)
                seen = set()
                while new in mig and new not in seen:  # follow chains, e.g. A -> B -> C
                    seen.add(new)
                    new = mig[new]
                if new != m.group(2):
                    stats[f"spawner list: {m.group(2)} -> {new}"] += 1
                    line = m.group(1) + new + m.group(3)
                out.append(line)
                continue
            in_list = False
        out.append(line)
    return out


def fix_mz_stairs(lines: list[str], stats: Counter) -> list[str]:
    import math
    out: list[str] = []
    up = None  # None outside an MZStairs* proto section
    i = 0
    while i < len(lines):
        line = lines[i]
        if line.startswith("- proto: "):
            m = RE_STAIR_PROTO.match(line)
            up = (m.group(1) == "Up") if m else None
        if up is None or not line.startswith("  - uid: "):
            out.append(line)
            i += 1
            continue
        j = i + 1  # the entity block runs to the next uid or proto
        while j < len(lines) and not lines[j].startswith("  - uid: ") and not lines[j].startswith("- proto: ") \
                and lines[j] != "...":
            j += 1
        block = lines[i:j]
        if any(b.startswith("    - type: CMUZLevelStairs") for b in block):
            out.extend(block)
            i = j
            continue
        rot = 0.0
        end = None  # index in block just after the Transform component
        for k, b in enumerate(block):
            if b == "    - type: Transform":
                end = k + 1
                while end < len(block) and not block[end].startswith("    - type: "):
                    rm = RE_ROT.match(block[end])
                    if rm:
                        rot = float(rm.group(1))
                    end += 1
        quarter = round(rot / (math.pi / 2)) % 4
        direction = CARDINALS[quarter if up else (quarter + 2) % 4]
        if end is None or direction == "North":
            out.extend(block)
        else:
            out.extend(block[:end])
            out.append("    - type: CMUZLevelStairs  # #Cythisiax Added - mapfix.py: the fork's stairs turn with the entity")
            out.append(f"      direction: {direction}")
            out.extend(block[end:])
            stats[f"MZStairs{'Up' if up else 'Down'}: direction {direction} written"] += 1
        i = j
    return out


def fix_empty_decal_nodes(lines: list[str], stats: Counter) -> list[str]:
    """mapio wrote a bare `nodes:` for a map with no decals; the loader cannot read it and throws the map away."""
    out = []
    for i, line in enumerate(lines):
        m = re.match(r"^(\s+)nodes:\s*$", line)
        if m:
            nxt = lines[i + 1] if i + 1 < len(lines) else ""
            ind = len(m.group(1))
            nxt_ind = len(nxt) - len(nxt.lstrip())
            if not nxt.strip() or nxt_ind < ind or (nxt_ind == ind and not nxt.lstrip().startswith("- ")):
                line = f"{m.group(1)}nodes: []"
                stats["DecalGrid: empty nodes written as []"] += 1
        out.append(line)
    return out


def main() -> int:
    dry = "--dry" in sys.argv[1:]
    stats: Counter = Counter()
    changed = 0
    with_storage = storage_protos()
    mig = entity_migrations()  # #Cythisiax Added - saved spawner lists
    for root in MAP_ROOTS:
        for path in sorted(root.rglob("*.yml")) if root.exists() else ():
            text = path.read_text(encoding="utf-8")
            lines = text.split("\n")
            lines = fix_empty_decal_nodes(fix_mz_stairs(rename_map_components(lines, stats), stats), stats)  # #Cythisiax Added - MZ -> CMU z-levels, mapio nodes guard
            lines = fix_spawner_lists(lines, stats, mig)  # #Cythisiax Added - migrate ids inside saved spawner lists
            new = repack_storage("\n".join(fix_map_storage(fix_actions(drop_dead_components(lines, stats), stats), stats, with_storage)), stats)
            if new != text:
                changed += 1
                if not dry:
                    path.write_text(new, encoding="utf-8", newline="")
    for k, v in sorted(stats.items()):
        print(f"  {v:6d}  {k}")
    print(f"{changed} map files {'would change' if dry else 'changed'}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
