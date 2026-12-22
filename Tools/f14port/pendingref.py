#!/usr/bin/env python3
# #Cythisiax Added - keeps live fork prototypes from pointing at quarantined (F14Pending) ones.
"""Comment out live references to prototypes that only exist in F14Pending.

Wizden's prototype validation (and the integration tests built on it) fails on any
reference to an id that is not loaded. Live fork files still point at hundreds of
pending ids (lathe results, starting gear, entity tables, cargo products, spawners...).

This is a text pass, run on the live root only, after the other conversions:

  1. every earlier mark is undone, restoring the original text exactly;
  2. the "dead" ids are those defined in F14Pending and nowhere live;
  3. each line naming a dead id gets the smallest enclosing unit commented out:
       * a list item (`- X`, `- id: X ...`) or the component/list item holding the line,
       * a map entry (`pocket1: X`) nested inside a top-level field,
       * the whole prototype when one of its own top-level fields names a dead id
         (its id then becomes dead too, so the pass repeats until nothing changes);
     a key left with no live children becomes `key: []` / `key: {}`.

Commented lines start with PREFIX followed by the original line; added lines end
with NEW. Undoing the marks is therefore exact, and the pass is idempotent: content
comes back by itself once its target is promoted.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import ready  # noqa: E402

PREFIX = "# pending-ref: "
NEW = " # pending-ref-new"

# Keys whose values are never prototype ids (or are the prototype's own id).
SKIP_KEYS = {"name", "description", "suffix", "state", "sprite", "texture", "path", "rsi", "map", "type",
             "abstract", "shader", "color", "sound", "collection", "params", "layers", "categories"}
# A dead id under one of these keys means the prototype cannot do its job at all, so it is commented out whole.
ESSENTIAL_KEYS = {"parent", "prototype", "graph", "product", "result", "spawn", "oreEntity", "stackEntity",
                  "entity", "proto", "pack"}  # #Cythisiax Edited - VendingMachine.pack is required
# Optional top-level fields: only the line goes (a job keeps working without its starting gear or preview entity;
# killing the job would break the departments, maps and presets that name it).
OPTIONAL_TOP_KEYS = {"startingGear", "jobPreviewEntity", "icon"}
# Kinds whose every top-level reference is optional (jobs: tier, overwatchCategory, playTimeTracker...).
OPTIONAL_KINDS = {"job"}
# Kinds commented out whole for any dead reference.
WHOLE_KINDS = {"microwaveMealRecipe"}  # #Cythisiax Added


def block_kind(lines: list[str], i: int) -> str:
    s = i
    while s > 0 and not lines[s].startswith("- "):
        s -= 1
    m = re.match(r"^- type:\s*(\S+)", lines[s])
    return m.group(1) if m else ""
RE_ID = re.compile(r"^[A-Za-z][\w-]*$")  # #Cythisiax Fixed - ids such as N14WeaponSniper45-70BrushGun carry a dash
RE_LINE = re.compile(r"^(?P<ind>\s*)(?P<dash>-\s+)?(?:(?P<key>[^\s:#'\"\[\]{}][^:#]*?):(?=\s|$))?\s*(?P<val>.*?)\s*$")


def strip_marks(text: str) -> str:
    out = []
    for line in text.split("\n"):
        if line.endswith(NEW):
            continue
        if line.startswith(PREFIX):
            line = line[len(PREFIX):]
        out.append(line)
    return "\n".join(out)


def proto_ids(roots: list[Path], kind: str | None = None) -> set[str]:
    out: set[str] = set()
    for root in roots:
        for path in ready.walk_files(root, ".yml"):
            for item in ready.parse_prototype_file(strip_marks(ready.read_text(path))).items:
                if item.id and (kind is None or item.kind == kind):
                    out.add(item.id)
    return out


# Keys naming one prototype kind: checked against that kind only, so an entity sharing its id with its own
# (pending) construction graph still counts as a dead graph reference.
KEY_KINDS = {"graph": "constructionGraph",
             **{k: "entity" for k in ("id", "result", "product", "prototype", "spawn", "item", "proto", "entity",
                                      "oreEntity", "stackEntity")},
             # job ids are shared with play-time trackers, so only the job kind tells whether one is dead
             "job_id": "job", "job": "job", "species": "species",
             # #Cythisiax Added - a sound collection named under `sound: collection:`; checked by kind, since an id
             # can be live as another kind
             "collection": "soundCollection",
             # #Cythisiax Added - a Wizden loadout's lobby preview (Tools/f14port/loadouts.py)
             "dummyEntity": "entity",
             # #Cythisiax Added - a loadout kit slot that needs a trait (ExtraBackpack: MisfitsPackMule)
             "trait": "trait",
             # #Cythisiax Added - RoleTimeRequirement names a play-time tracker (SyntheticMrHandy is held pending)
             "role": "playTimeTracker",
             # #Cythisiax Added - factionRoster single-job fields
             "commandOnlyFrom": "job", "requires": "job"}
TYPED_DEAD: dict[str, set[str]] = {}


def indent(line: str) -> int:
    return len(line) - len(line.lstrip(" "))


def code(line: str) -> str:
    """The line without a trailing comment (quotes are rare in these files; keep it simple)."""
    return re.sub(r"\s+#.*$", "", line) if not line.lstrip().startswith("#") else ""


def tokens(val: str) -> list[str]:
    val = val.strip()
    if val.startswith("!"):
        return []
    if val.startswith("[") and val.endswith("]"):
        return [t.strip().strip("'\"") for t in val[1:-1].split(",") if t.strip()]
    val = val.strip("'\"")
    return [val] if RE_ID.match(val) else []


def flow_pairs(body: str) -> list[tuple[str, str]]:
    """#Cythisiax Added - `k: v` pairs of a one-line flow map (`- { id: X, slot: Primary, jobs: [A, B] }`)."""
    pairs, depth, cur = [], 0, ""
    for ch in body + ",":
        if ch == "," and depth == 0:
            if ":" in cur:
                k, v = cur.split(":", 1)
                pairs.append((k.strip(), v.strip()))
            cur = ""
            continue
        depth += ch in "[{"
        depth -= ch in "]}"
        cur += ch
    return pairs


def line_refs(line: str, dead: set[str]) -> bool:
    c = code(line)
    if not c.strip():
        return False
    # #Cythisiax Added - loadout kit entries are one-line flow maps; check each key like a block key
    flow = re.match(r"^\s*(?:-\s+|[^\s:#][^:#]*:\s+)?\{(.*)\}\s*$", c)
    if flow:
        for k, v in flow_pairs(flow.group(1)):
            kinds = KEY_KINDS.get(k) or LIST_KINDS.get(k)
            if kinds and any(tok in TYPED_DEAD.get(kinds, ()) or tok in dead for tok in tokens(v)):
                return True
        return False
    m = RE_LINE.match(c)
    if not m:
        return False
    key, val = m.group("key"), m.group("val") or ""
    ind = indent(c)
    if key is not None:
        key = key.strip()
        if key in KEY_KINDS:
            return any(t in TYPED_DEAD.get(KEY_KINDS[key], ()) or t in dead for t in tokens(val))
        if key in SKIP_KEYS or (key == "id" and ind <= 2 and not m.group("dash")):
            return False
        # a dead id used as a map key (e.g. `materials: {Bluespace: 5}` written block style)
        if ind > 2 and not m.group("dash") and key in dead:
            return True
    return any(t in dead for t in tokens(val))


# Lists naming one prototype kind (a blueprint's recipes share ids with the items they make).
LIST_KINDS = {"providedRecipes": "latheRecipe", "staticRecipes": "latheRecipe", "dynamicRecipes": "latheRecipe",
              "emagStaticRecipes": "latheRecipe", "emagDynamicRecipes": "latheRecipe",
              "overflowJobs": "job", "availableJobs": "job",
              # #Cythisiax Added - SpeciesRequirement lists: C27 / SuperMutant are live as metabolizer types, not species
              "species": "species",
              # #Cythisiax Added - factionRoster job lists (_ft14/FactionRoster): a pending job leaves the roster until live
              "ranks": "job", "specialties": "job", "protected": "job", "authorizedJobs": "job",
              "oathEditors": "job", "dischargers": "job", "recruitGrants": "job", "recruiters": "job",
              "rankManagers": "job", "managers": "job",
              # #Cythisiax Added - Wizden trait requirements and specials (Tools/f14port/charlayer.py output)
              "jobs": "job", "traits": "trait", "departments": "department", "prototypes": "entity",
              # #Cythisiax Added - Wizden loadouts written by Tools/f14port/loadouts.py
              "loadouts": "loadout", "groups": "loadoutGroup"}


def list_item_refs(lines: list[str], i: int) -> bool:
    """A plain `- Id` item of a typed list, checked against that kind's dead set."""
    c = code(lines[i])
    # `- Id` list items, or `Id: ...` keys of a typed map (availableJobs: {Survivor: [-1, -1]})
    dash = re.match(r"^(\s*)-\s+([^\s#:]+)\s*$", c)
    m = dash or re.match(r"^(\s*)([A-Za-z][\w-]*):\s*\S.*$", c)
    if not m:
        return False
    ind = len(m.group(1))
    for j in range(i - 1, -1, -1):
        prev = code(lines[j])
        if not prev.strip():
            continue
        pi = indent(prev)
        # #Cythisiax Fixed - a typed map's earlier entries (`Wastelander: [-1, -1]`) are siblings, not its key: skip
        # them, or every entry after the first missed its kind check and took the whole component down with it
        if not dash and pi == ind and re.match(r"^\s*[A-Za-z][\w-]*:\s*\S", prev):
            continue
        if pi < ind or (pi == ind and not prev.lstrip().startswith("-")):
            k = re.match(r"^\s*(?:-\s+)?([A-Za-z]\w*):\s*$", prev)
            kind = LIST_KINDS.get(k.group(1)) if k else None
            return bool(kind) and m.group(2) in TYPED_DEAD.get(kind, ())
    return False


def is_dash(line: str) -> bool:
    return line.lstrip().startswith("- ") or line.strip() == "-"


def dash_indent(line: str) -> int:
    return indent(line)


def extent(lines: list[str], start: int, base: int, dash: bool) -> int:
    """End (exclusive) of the unit starting at `start` whose own indent is `base`."""
    end = start + 1
    last = start + 1
    while end < len(lines):
        ln = lines[end]
        if not ln.strip() or ln.lstrip().startswith("#"):
            end += 1
            continue
        ind = indent(ln)
        if ind > base:
            end += 1
            last = end
            continue
        break
    return last


def block_bounds(lines: list[str], i: int) -> tuple[int, int]:
    s = i
    while s > 0 and not lines[s].lstrip("\ufeff").startswith("- "):
        s -= 1
    e = s + 1
    while e < len(lines) and not lines[e].startswith("- "):
        e += 1
    while e > s + 1 and (not lines[e - 1].strip() or lines[e - 1].startswith("#")):
        e -= 1
    return s, e


def unit_for(lines: list[str], i: int) -> tuple[int, int, bool]:
    """(start, end, whole_block) of what to comment out for a dead reference on line i."""
    line = lines[i]
    ind = indent(line)
    km = RE_LINE.match(code(line))
    if (ind == 2 and km and km.group("key") and not km.group("dash")
            and (km.group("key").strip() in OPTIONAL_TOP_KEYS
                 or (block_kind(lines, i) in OPTIONAL_KINDS and km.group("key").strip() != "parent"))):
        return i, extent(lines, i, ind, False), False
    # #Cythisiax Added - a dead job in a station's availableJobs map: only that slot goes, not the station's jobs
    j = i - 1
    while j >= 0 and (not lines[j].strip() or lines[j].lstrip().startswith("#") or indent(lines[j]) >= ind):
        j -= 1
    if j >= 0 and code(lines[j]).strip() in ("availableJobs:", "overflowJobs:"):
        return i, extent(lines, i, ind, is_dash(line)), False
    # #Cythisiax Added - an item whose Construction names a pending crafting graph still works as an item: only the
    # Construction component goes (crafting is folding into the Research system, so those graphs stay pending)
    if km and km.group("key") and km.group("key").strip() == "graph" and not km.group("dash"):
        j = i - 1  # the innermost list item holding the line (components may be indented 2 or 4)
        while j >= 0 and (not lines[j].strip() or lines[j].lstrip().startswith("#") or indent(lines[j]) >= ind):
            j -= 1
        if j >= 0 and re.match(r"^\s+- type: Construction\b", code(lines[j])):
            return j, extent(lines, j, indent(lines[j]), True), False
    # #Cythisiax Added - a recipe missing one ingredient is a different (or, with none left, a match-anything) recipe
    if ind == 0 or block_kind(lines, i) in WHOLE_KINDS or (km and km.group("key") and km.group("key").strip() in ESSENTIAL_KEYS and not km.group("dash")):
        s, e = block_bounds(lines, i)
        return s, e, True
    if is_dash(line):
        return i, extent(lines, i, ind, True), False
    # walk up to the innermost enclosing list item
    cur = ind
    j = i - 1
    while j >= 0:
        ln = lines[j]
        if ln.strip() and not ln.lstrip().startswith("#"):
            li = indent(ln)
            if li < cur:
                if is_dash(ln):
                    if li == 0:
                        break
                    return j, extent(lines, j, li, True), False
                cur = li
        j -= 1
    # inside a top-level prototype, not in any nested list item
    if ind <= 2:
        s, e = block_bounds(lines, i)
        return s, e, True
    return i, extent(lines, i, ind, False), False


def comment(lines: list[str], s: int, e: int) -> None:
    for k in range(s, e):
        if lines[k].strip() and not lines[k].startswith(PREFIX):
            lines[k] = PREFIX + lines[k]


def fix_empty_parents(lines: list[str]) -> list[str]:
    """`key:` whose children are now all commented out gets an explicit empty value."""
    out = list(lines)
    adds: list[tuple[int, str]] = []
    for i, ln in enumerate(lines):
        if ln.startswith(PREFIX) or not ln.strip() or ln.lstrip().startswith("#"):
            continue
        m = re.match(r"^(\s*)(-\s+)?([^\s:#][^:#]*):\s*(#.*)?$", ln)
        if not m:
            continue
        ind = indent(ln) + (len(m.group(2)) if m.group(2) else 0)
        had_marked = False
        live_child = False
        child_dash = False
        for k in range(i + 1, len(lines)):
            c = lines[k]
            if not c.strip():
                continue
            raw = c[len(PREFIX):] if c.startswith(PREFIX) else c
            if raw.lstrip().startswith("#"):
                continue
            ci = indent(raw)
            if ci < ind or (ci == ind and not is_dash(raw)):
                break
            if ci == ind and is_dash(raw) and m.group(2):
                break
            if c.startswith(PREFIX):
                had_marked = True
                child_dash = child_dash or is_dash(raw)
            else:
                live_child = True
                break
        if had_marked and not live_child:
            empty = "[]" if child_dash else "{}"
            out[i] = PREFIX + ln
            adds.append((i, f"{m.group(1)}{m.group(2) or ''}{m.group(3)}: {empty}{NEW}"))
    for i, new in reversed(adds):
        out.insert(i + 1, new)
    return out


def mark(text: str, dead: set[str]) -> tuple[str, set[str], int]:
    """Comment out dead references; returns new text, ids of prototypes commented out whole, units count."""
    lines = strip_marks(text).split("\n")
    killed: set[str] = set()
    units = 0
    i = 0
    while i < len(lines):
        ln = lines[i]
        if ln.startswith(PREFIX) or not (line_refs(ln, dead) or list_item_refs(lines, i)):
            i += 1
            continue
        # #Cythisiax Fixed - an entry of a typed map (`availableJobs: {TribalElder: [1, 1]}`) is its own unit; walking up
        # to the enclosing list item commented out the whole StationJobs component, leaving a map with no jobs
        if not is_dash(ln) and list_item_refs(lines, i):
            s, e, whole = i, extent(lines, i, indent(ln), False), False
        else:
            s, e, whole = unit_for(lines, i)
        if whole:
            for k in range(s, e):
                mm = re.match(r"^  id:\s*(\S+)", lines[k])
                if mm:
                    killed.add(mm.group(1).strip("'\""))
        comment(lines, s, e)
        units += 1
        i += 1
    if units:
        lines = fix_empty_parents(lines)
    return "\n".join(lines), killed, units


def run(live_root: Path, other_live: list[Path], pending_root: Path, dry: bool = False) -> dict[str, int]:
    files = list(ready.walk_files(live_root, ".yml"))
    texts = {p: p.read_text(encoding="utf-8") for p in files}
    base = {p: strip_marks(t) for p, t in texts.items()}
    other_ids = proto_ids(other_live)
    live_ids: set[str] = set(other_ids)
    file_ids: dict[Path, set[str]] = {}
    for p, t in base.items():
        file_ids[p] = {it.id for it in ready.parse_prototype_file(t.lstrip("\ufeff")).items if it.id}
        live_ids |= file_ids[p]
    dead = proto_ids([pending_root]) - live_ids
    for kind in set(KEY_KINDS.values()) | set(LIST_KINDS.values()):
        TYPED_DEAD[kind] = proto_ids([pending_root], kind) - proto_ids([live_root] + other_live, kind)
    typed = set(KEY_KINDS.values()) | set(LIST_KINDS.values())
    other_typed = {k: proto_ids(other_live, k) for k in typed}
    base_typed = {k: {it.id for t in base.values() for it in ready.parse_prototype_file(t.lstrip("\ufeff")).items
                      if it.id and it.kind == k} for k in typed}
    killed_all: set[str] = set()
    result: dict[Path, str] = {}
    units = 0
    while True:
        killed_now: set[str] = set()
        units = 0
        for p, t in base.items():
            new, killed, n = mark(t, dead | killed_all)
            result[p] = new
            killed_now |= killed
            units += n
        # an id is dead only if no live definition of it (in any kind) survives
        surviving: set[str] = set(other_ids)
        for p, new in result.items():
            surviving |= {it.id for it in ready.parse_prototype_file(_uncommented(new).lstrip("\ufeff")).items if it.id}
        newly = {k for k in killed_now if k not in surviving} - killed_all
        # a prototype commented out whole is dead in its own kind even when another kind shares its id
        # (a lathe recipe named like the board it prints): typed references to it must go as well
        newly_typed = False
        items = [it for new in result.values() for it in ready.parse_prototype_file(_uncommented(new).lstrip("\ufeff")).items]
        for k in typed:
            alive = other_typed[k] | {it.id for it in items if it.id and it.kind == k}
            gone = base_typed[k] - alive - TYPED_DEAD[k]
            if gone:
                TYPED_DEAD[k] |= gone
                newly_typed = True
        if not newly and not newly_typed:
            break
        killed_all |= newly
    changed = 0
    for p, new in result.items():
        if new != texts[p]:
            changed += 1
            if not dry:
                p.write_text(new, encoding="utf-8", newline="")
    return {"files changed": changed, "units commented": units, "prototypes commented out": len(killed_all)}


def _uncommented(text: str) -> str:
    return "\n".join(l for l in text.split("\n") if not l.startswith(PREFIX))


if __name__ == "__main__":
    import argparse
    ap = argparse.ArgumentParser()
    ap.add_argument("--dry-run", action="store_true")
    a = ap.parse_args()
    print(run(ready.REPO / "Content.FT14/Resources/Prototypes", [ready.REPO / "Resources/Prototypes"],
              ready.REPO / "F14Pending/Resources/Prototypes", a.dry_run))
