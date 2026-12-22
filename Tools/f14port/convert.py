#!/usr/bin/env python3
"""Mechanical EE -> Wizden conversion for quarantined Fallout14 prototypes.

Rewrites YAML under F14Pending/Resources/Prototypes (or --root) in place.
Each rule is a faithful translation of the fork's behaviour onto the Wizden
equivalent; anything that cannot be translated exactly is left alone or
logged to docs/f14-port/convert-log.md.

fallout14-private is still in development, so this script is meant to be
re-run on fresh copies of the source: it is idempotent and only rewrites a
file when a rule actually fired.

Usage:
    python -I Tools/f14port/convert.py [--root DIR] [--dry-run]
"""

from __future__ import annotations

import argparse
import io
import os
import re
import shutil
import sys
from collections import Counter, defaultdict
from pathlib import Path

from ruamel.yaml import YAML
from ruamel.yaml.comments import CommentedMap, CommentedSeq, TaggedScalar
from ruamel.yaml.tag import Tag

sys.path.insert(0, str(Path(__file__).resolve().parent))
import ready  # noqa: E402  (shared parsing helpers)
import pendingref  # noqa: E402  #Cythisiax Added - comments out live references to pending-only prototypes

REPO = ready.REPO
DEFAULT_ROOT = ready.PENDING_ROOT
LOG_PATH = REPO / "docs" / "f14-port" / "convert-log.md"

# Container id used by each storage kind on Wizden.
ENTITY_STORAGE_CONTAINER = "entity_storage"
STORAGE_CONTAINER = "storagebase"
# The fork never spawns this id in an orGroup; it stands for "nothing".
EMPTY_SLOT_IDS = {"N14EmptySlot"}

stats: Counter[str] = Counter()
notes: dict[str, list[str]] = defaultdict(list)


def note(rule: str, where: str, msg: str) -> None:
    notes[rule].append(f"`{where}`: {msg}")


# ---------------------------------------------------------------------------
# YAML helpers (ruamel round-trip keeps comments and key order)
# ---------------------------------------------------------------------------


RE_SEQ_UNDER_KEY = re.compile(r"^( *)[\w.-]+:[ \t]*\r?\n( *)- ", re.M)


def indented_lists(text: str) -> bool:
    """True when the file mostly writes `key:\n  - item` rather than `key:\n- item`."""
    flush = indented = 0
    for m in RE_SEQ_UNDER_KEY.finditer(text):
        if len(m.group(2)) > len(m.group(1)):
            indented += 1
        else:
            flush += 1
    return indented > flush


def make_yaml(indented: bool) -> YAML:
    y = YAML(typ="rt")
    y.preserve_quotes = True
    y.width = 4096
    if indented:
        y.indent(mapping=2, sequence=4, offset=2)
    else:
        y.indent(mapping=2, sequence=2, offset=0)
    return y


def dump(doc, indented: bool) -> str:
    buf = io.StringIO()
    make_yaml(indented).dump(doc, buf)
    out = buf.getvalue()
    if indented:
        # The root list is also offset by 2; prototype files keep it at column 0.
        out = "".join(line[2:] if line.startswith("  ") else line for line in out.splitlines(keepends=True))
    # ruamel sometimes emits `- !type:X key: ...` on one line, which tags the
    # key instead of the mapping. Put the first key on its own line.
    return RE_TAG_THEN_KEY.sub(lambda m: f"{m.group(1)}- {m.group(2)}\n{m.group(1)}  {m.group(3)}", out)


RE_TAG_THEN_KEY = re.compile(r"^( *)- (!type:\w+) ([\w.-]+:.*)$", re.M)


RE_TAG_LINE_COMMENT = re.compile(r"- !type:\w+[ \t]+(#.*?)\s*$", re.M)


def reattach_tag_comments(out: str, original: str) -> str:
    """ruamel moves `- !type:X # note` comments onto their own line; put them back."""
    tag_comments = {m.group(1) for m in RE_TAG_LINE_COMMENT.finditer(original)}
    if not tag_comments:
        return out
    lines = out.split("\n")
    result: list[str] = []
    i = 0
    while i < len(lines):
        line = lines[i]
        stripped = line.strip()
        if (stripped in tag_comments and i + 1 < len(lines)
                and lines[i + 1].lstrip().startswith("- !type:") and "#" not in lines[i + 1]):
            result.append(f"{lines[i + 1]} {stripped}")
            i += 2
            continue
        result.append(line)
        i += 1
    return "\n".join(result)


# a prototype's head: `- type:` then its own keys (indent 2) down to `id:`
RE_SPACED_DOC = re.compile(r"\n[ \t]*\r?\n- type: [\w.-]+\r?\n(?:  (?!id:)\S.*\r?\n)*?  id: ([\w.-]+)")
RE_TIGHT_DOC = re.compile(r"(?<=[^\n])\n(?=- type: [\w.-]+\n(?:  (?!id:)\S.*\n)*?  id: ([\w.-]+))")


def keep_blank_before_docs(out: str, original: str) -> str:
    """Blank lines between prototypes ride on the last node of the one before; when a rule deletes that node
    the blank line goes with it. Put it back before every prototype the source set apart with one."""
    spaced = set(RE_SPACED_DOC.findall(original))
    return RE_TIGHT_DOC.sub(lambda m: "\n\n" if m.group(1) in spaced else "\n", out)


def plain_data(x):
    """YAML data with tags and scalar types flattened to text, for comparing two renderings."""
    tag = tag_of(x) if isinstance(x, dict) else None
    if isinstance(x, dict):
        return (tag, {str(k): plain_data(v) for k, v in x.items()})
    if isinstance(x, list):
        return [plain_data(v) for v in x]
    return str(x)


def keep_original_lines(out: str, original: str) -> str:
    """Puts back any source line that ruamel only re-spaced (e.g. `[ "x" ]` -> `["x"]`), so diffs show real changes."""
    import difflib
    src = original.splitlines()
    dst = out.splitlines()
    norm = lambda s: re.sub(r"\s+", "", s)
    sm = difflib.SequenceMatcher(None, [norm(s) for s in src], [norm(s) for s in dst], autojunk=False)
    result: list[str] = []
    for op, i1, i2, j1, j2 in sm.get_opcodes():
        result.extend(src[i1:i2] if op == "equal" else dst[j1:j2])
    merged = "\n".join(result) + ("\n" if out.endswith("\n") else "")
    # Only keep the merge if it reads back as exactly the same data; otherwise use ruamel's output.
    try:
        same = plain_data(make_yaml(False).load(merged)) == plain_data(make_yaml(False).load(out)) and \
            merged.count("!type:") == out.count("!type:")
    except Exception:  # noqa: BLE001
        same = False
    return merged if same else out


def tag_of(node) -> str | None:
    tag = getattr(node, "tag", None)
    value = getattr(tag, "value", None) if tag is not None else None
    if value and value.startswith("!type:"):
        return value[len("!type:"):]
    return None


def set_tag(node: CommentedMap, name: str) -> None:
    node.yaml_set_ctag(Tag(suffix=f"!type:{name}"))


def tagged(name: str, items: list[tuple[str, object]]) -> CommentedMap:
    m = CommentedMap(items)
    set_tag(m, name)
    return m


def rename_key(m: CommentedMap, old: str, new: str) -> None:
    if old not in m:
        return
    items = [(new if k == old else k, v) for k, v in m.items()]
    m.clear()
    m.update(items)


def seconds_to_span(value) -> str:
    """Fork stores playtime as bare seconds; Wizden reads TimeSpan strings."""
    secs = float(value)
    for unit, size in (("h", 3600), ("m", 60)):
        if secs >= size and secs % size == 0:
            return f"{int(secs // size)}{unit}"
    return f"{int(secs) if secs == int(secs) else secs}s"


# ---------------------------------------------------------------------------
# Entity index: which entities are EntityStorage (lockers, crates)
# ---------------------------------------------------------------------------


class EntityIndex:
    def __init__(self, roots: list[Path]):
        self.parents: dict[str, list[str]] = {}
        self.comps: dict[str, set[str]] = {}
        for root in roots:
            for path in ready.walk_files(root, ".yml"):
                try:
                    parsed = ready.parse_prototype_file(ready.read_text(path))
                except Exception:  # noqa: BLE001 - index is best effort
                    continue
                for item in parsed.items:
                    if item.kind == "entity" and item.id:
                        self.parents.setdefault(item.id, item.parents)
                        self.comps.setdefault(item.id, set(item.components))

    def has_comp(self, ent: str, comp: str, _seen: set[str] | None = None) -> bool:
        seen = _seen if _seen is not None else set()
        if ent in seen:
            return False
        seen.add(ent)
        if comp in self.comps.get(ent, ()):
            return True
        return any(self.has_comp(p, comp, seen) for p in self.parents.get(ent, ()))

    # #Cythisiax Added - fill mixins (N14ClosetFridgeFill) carry no storage themselves; the closet that inherits
    # them does. True when some entity inheriting `ent` (directly or further down) has `comp`.
    def child_has_comp(self, ent: str, comp: str) -> bool:
        if not hasattr(self, "_children"):
            self._children: dict[str, list[str]] = {}
            for child, parents in self.parents.items():
                for par in parents:
                    self._children.setdefault(par, []).append(child)
        seen, todo = set(), list(self._children.get(ent, ()))
        while todo:
            c = todo.pop()
            if c in seen:
                continue
            seen.add(c)
            if self.has_comp(c, comp):
                return True
            todo.extend(self._children.get(c, ()))
        return False



# ---------------------------------------------------------------------------
# IconSmooth: key/base/mode/shader -> Wizden's states list (Wizden #45310)
# ---------------------------------------------------------------------------
SMOOTH_TYPES = {
    "Corners": "CornerSpriteSmoothing",
    "Diagonal": "DiagonalSpriteSmoothing",
    "CardinalFlags": "DirectionSpriteSmoothing",
}
OLD_SMOOTH_FIELDS = ("base", "mode", "shader")


class SmoothIndex:
    """Each entity's own IconSmooth data, read once before anything is converted, so children see their parents' original fields."""

    def __init__(self, roots: list[Path]):
        self.data: dict[str, dict] = {}
        self.parents: dict[str, list[str]] = {}
        loader = make_yaml(False)
        for root in roots:
            for path in ready.walk_files(root, ".yml"):
                text = ready.read_text(path)
                if "IconSmooth" not in text:
                    continue
                try:
                    doc = loader.load(text)
                except Exception:  # noqa: BLE001 - index is best effort
                    continue
                for item in doc if isinstance(doc, list) else ():
                    if not isinstance(item, dict) or item.get("type") != "entity" or not item.get("id"):
                        continue
                    par = item.get("parent")
                    self.parents.setdefault(item["id"], [par] if isinstance(par, str) else list(par or []))
                    for comp in item.get("components") or ():
                        if isinstance(comp, dict) and comp.get("type") == "IconSmooth":
                            self.data.setdefault(item["id"], simple(comp))

    def resolve(self, ent: str) -> dict:
        """Old-style fields merged up the first-parent chain; stops at a parent already in Wizden's format."""
        out: dict = {}
        seen: set[str] = set()
        cur: str | None = ent
        while cur and cur not in seen:
            seen.add(cur)
            own = self.data.get(cur, {})
            for k in ("key",) + OLD_SMOOTH_FIELDS:
                if k in own and k not in out:
                    out[k] = own[k]
            if "states" in own and isinstance(own["states"], list) and own["states"]:
                out.setdefault("_state", own["states"][0])
                break
            parents = self.parents.get(cur) or []
            cur = parents[0] if parents else None
        return out


def simple(x):
    """Plain dicts/lists/strings; a dict's `!type:` tag is kept under `_type`."""
    if isinstance(x, dict):
        out = {str(k): simple(v) for k, v in x.items()}
        if tag_of(x):
            out["_type"] = tag_of(x)
        return out
    if isinstance(x, list):
        return [simple(v) for v in x]
    return str(x)


def convert_icon_smooth(comp: CommentedMap, ent: str | None, smooth: SmoothIndex, where: str) -> None:
    """A component that sets any old field gets a full states list: in Wizden a child's `states` replaces its parent's whole list."""
    if "states" in comp or not any(k in comp for k in ("key",) + OLD_SMOOTH_FIELDS):
        return
    eff = smooth.resolve(ent) if ent else {}
    for k in ("key",) + OLD_SMOOTH_FIELDS:
        if k in comp:
            eff[k] = simple(comp[k])
    parent_state = eff.get("_state") or {}
    for k in OLD_SMOOTH_FIELDS:
        if k in comp:
            del comp[k]
    mode = eff.get("mode")
    if mode == "NoSprite":
        stats["IconSmooth NoSprite -> key only"] += 1
        return
    state_type = SMOOTH_TYPES.get(mode) if mode else parent_state.get("_type")
    state_type = state_type or "CornerSpriteSmoothing"
    base = eff.get("base", parent_state.get("base"))
    if base is None:
        note("IconSmooth", where, f"`{ent}` has no smoothing base anywhere in its parents; left without states")
        return
    # Old smoothing joined only entities with the same key, so the mask is that key; a child that keeps a
    # Wizden-format parent's key keeps that parent's wider mask.
    if "key" not in comp and parent_state.get("mask"):
        mask = list(parent_state["mask"])
    else:
        mask = [eff["key"]] if eff.get("key") else []
    seq = CommentedSeq(mask)
    seq.fa.set_flow_style()
    items: list[tuple[str, object]] = [("mask", seq), ("base", base)]
    shader = eff.get("shader", parent_state.get("shader"))
    if shader:
        items.append(("shader", shader))
    comp["states"] = CommentedSeq([tagged(state_type, items)])
    stats[f"IconSmooth -> {state_type}"] += 1


# ---------------------------------------------------------------------------
# EE components Wizden replaced with its own (batch 8)
# ---------------------------------------------------------------------------
BUTCHER_MIXIN = "BaseSlicingRefinableButchering"   # Wizden: knife butchering is ToolRefinable with Slicing
SLICE_MIXIN = "BaseSlicingRefinableFood"           # Wizden: food slicing is ToolRefinable + ToolRefinableSolution


_PARSE_CACHE: dict[Path, "ready.ParsedFile"] = {}


def _parsed(path: Path, text: str):
    got = _PARSE_CACHE.get(path)
    if got is None:
        got = _PARSE_CACHE[path] = ready.parse_prototype_file(text)
    return got


# #Cythisiax Added - every CompDataIndex used to re-parse the same Wizden + fork YAML with the round-trip loader
# (11 indexes, ~80% of a run). The files are now parsed once, in parallel worker processes (they inherit the
# 0-15 core pinning), and each index reads this cache. Same loader and simple(), so the data is unchanged.
INDEXED_COMPONENTS = {"DamageOtherOnHit", "MeleeWeapon", "Physics", "SliceableFood", "Solution",
                      "SolutionContainerVisuals", "Sprite", "Stack", "ToggleableVisuals", "Transform", "VisualOrgan"}
# path -> [(entity id, parents, {component type: simple(component)})], or None when the file does not load
_COMP_CACHE: dict[str, list | None] = {}


def _index_file(path_str: str):
    text = ready.read_text(Path(path_str))
    if not any(f"type: {c}" in text for c in INDEXED_COMPONENTS):
        return path_str, []
    try:
        doc = make_yaml(False).load(text)
    except Exception:  # noqa: BLE001 - index is best effort
        return path_str, None
    out = []
    for item in doc if isinstance(doc, list) else ():
        if not isinstance(item, dict) or item.get("type") != "entity" or not isinstance(item.get("id"), str):
            continue
        par = item.get("parent")
        comps: dict[str, dict] = {}
        for comp in item.get("components") or ():
            if isinstance(comp, dict) and comp.get("type") in INDEXED_COMPONENTS:
                comps.setdefault(comp["type"], simple(comp))
        out.append((item["id"], [par] if isinstance(par, str) else [str(x) for x in (par or [])], comps))
    return path_str, out


def prewarm_comp_index(roots: list[Path]) -> None:
    from concurrent.futures import ProcessPoolExecutor
    paths = [str(p) for root in roots for p in ready.walk_files(root, ".yml") if str(p) not in _COMP_CACHE]
    workers = max(1, min(14, (os.cpu_count() or 2) - 2))
    with ProcessPoolExecutor(max_workers=workers) as pool:
        for path_str, out in pool.map(_index_file, paths, chunksize=16):
            _COMP_CACHE[path_str] = out


class CompDataIndex:
    """One component's own data per entity, read before conversion, to resolve fields a child inherits."""

    def __init__(self, roots: list[Path], ctype: str):
        self.data: dict[str, dict] = {}
        self.parents: dict[str, list[str]] = {}
        for root in roots:
            for path in ready.walk_files(root, ".yml"):
                text = ready.read_text(path)
                # Parents of every entity (cheap regex parse), so has() can walk chains through entities without the component.
                for it in _parsed(path, text).items:
                    if it.kind == "entity" and it.id:
                        self.parents.setdefault(it.id, list(it.parents))
                if f"type: {ctype}" not in text:
                    continue
                key = str(path)
                if key not in _COMP_CACHE:
                    _COMP_CACHE[key] = _index_file(key)[1]
                for ent, parents, comps in _COMP_CACHE[key] or ():
                    self.parents.setdefault(ent, parents)
                    if ctype in comps:
                        self.data.setdefault(ent, comps[ctype])

    def has(self, ent: str, _seen: set[str] | None = None) -> bool:
        """Whether the entity or an ancestor has the component."""
        seen = _seen if _seen is not None else set()
        if ent in seen:
            return False
        seen.add(ent)
        return ent in self.data or any(self.has(par, seen) for par in self.parents.get(ent, ()))

    def field(self, ent: str, name: str, _seen: set[str] | None = None):
        seen = _seen if _seen is not None else set()
        if ent in seen:
            return None
        seen.add(ent)
        own = self.data.get(ent, {})
        if name in own:
            return own[name]
        for par in self.parents.get(ent, ()):
            got = self.field(par, name, seen)
            if got is not None:
                return got
        return None



# #Cythisiax Added - fork fields Wizden silently ignores (docs/f14-port/dropped-fields.md), moved to the Wizden field
# or component that does the same. Every move is idempotent: the fork key is gone after the first run.
BLOOD_INDEX = None
DAMAGE_GROUPS: dict[str, list[str]] = {}


def damage_groups() -> dict[str, list[str]]:
    groups: dict[str, list[str]] = {}
    for root in ready.LIVE_PROTO_ROOTS:
        for path in ready.walk_files(root, ".yml"):
            text = ready.read_text(path)
            if "type: damageGroup" not in text:
                continue
            for doc in (YAML(typ="safe").load(text) or []):
                if isinstance(doc, dict) and doc.get("type") == "damageGroup" and doc.get("id"):
                    groups[doc["id"]] = list(doc.get("damageTypes") or [])
    return groups


def expand_damage_groups(item: CommentedMap, where: str) -> None:
    """DamageSpecifier `groups:` (fork serializer) -> `types:`, each group split evenly over its member types."""
    for m in walk_maps(item):
        g = m.get("groups")
        if "groups" in m and not g and isinstance(m.get("types"), dict):  # empty `groups:` next to types
            m.pop("groups")
            stats["DamageSpecifier empty groups dropped"] += 1
            continue
        if not isinstance(g, dict) or not g or not all(k in DAMAGE_GROUPS and DAMAGE_GROUPS[k] for k in g):
            continue
        if not all(isinstance(v, (int, float)) for v in g.values()):
            continue
        types = m.get("types")
        if not isinstance(types, dict):
            types = CommentedMap()
        for grp, val in g.items():
            members = DAMAGE_GROUPS[grp]
            share = round(float(val) / len(members), 2)
            for ty in members:
                types[ty] = round(float(types.get(ty, 0)) + share, 2)
        keys = list(m.keys())
        pos = keys.index("groups")
        m.pop("groups")
        if "types" in m:
            m["types"] = types
        else:
            m.insert(pos, "types", types)
        stats["DamageSpecifier groups -> types (even split)"] += 1


def _comp(comps: list, ctype: str):
    return next((c for c in comps if isinstance(c, dict) and c.get("type") == ctype), None)


def wizden_field_moves(item: CommentedMap, where: str) -> None:
    comps = item.get("components")
    if not isinstance(comps, list):
        return
    ent = item.get("id")
    for c in list(comps):
        if not isinstance(c, dict):
            continue
        ty = c.get("type")
        if ty == "Stamina" and "critThreshold" in c:
            rename_key(c, "critThreshold", "baseCritThreshold")
            stats["Stamina critThreshold -> baseCritThreshold"] += 1
        elif ty == "Wieldable" and "wieldedSpeedModifier" in c:
            mod = c.pop("wieldedSpeedModifier")
            if _comp(comps, "SpeedModifiedOnWield") is None:
                comps.insert(comps.index(c) + 1, CommentedMap([("type", "SpeedModifiedOnWield"),
                                                               ("walkModifier", mod), ("sprintModifier", mod)]))
            stats["Wieldable wieldedSpeedModifier -> SpeedModifiedOnWield"] += 1
        elif ty == "Slippery" and ("launchForwardsMultiplier" in c or "paralyzeTime" in c):
            data = c.get("slipData")
            if not isinstance(data, dict):
                data = CommentedMap()
            if "launchForwardsMultiplier" in c:
                data["launchForwardsMultiplier"] = c.pop("launchForwardsMultiplier")
            if "paralyzeTime" in c:
                secs = c.pop("paralyzeTime")  # EE paralyze = stun + knockdown for the time
                data["stunTime"] = secs
                data["knockdownTime"] = secs
            c["slipData"] = data
            stats["Slippery fields -> slipData"] += 1
        elif ty == "BatterySelfRecharger" and ("autoRecharge" in c or "autoRechargePause" in c):
            if c.pop("autoRecharge", True) is False:
                c["autoRechargeRate"] = 0
            c.pop("autoRechargePause", None)
            stats["BatterySelfRecharger autoRecharge -> rate"] += 1
        elif ty == "PowerCellDraw" and "useRate" in c:
            rename_key(c, "useRate", "useCharge")
            stats["PowerCellDraw useRate -> useCharge"] += 1
        elif ty == "SecretStash" and "secretPartName" in c:
            rename_key(c, "secretPartName", "secretStashName")
            stats["SecretStash secretPartName -> secretStashName"] += 1
        elif ty == "Vocal" and isinstance(c.get("sounds"), dict):
            snd = c.pop("sounds")
            pick = snd.get("Unsexed") or next(iter(snd.values()), None)
            if pick and "emoteSounds" not in c:
                c["emoteSounds"] = pick
            stats["Vocal sounds -> emoteSounds"] += 1
        elif ty == "Temperature" and any(k in c for k in ("currentTemperature", "heatDamageThreshold", "coldDamageThreshold")):
            if "currentTemperature" in c:
                c["temperature"] = c.pop("currentTemperature")
            moved = [(k, c.pop(k)) for k in ("heatDamageThreshold", "coldDamageThreshold") if k in c]
            if moved:
                td = _comp(comps, "TemperatureDamage")
                if td is None:
                    td = CommentedMap([("type", "TemperatureDamage")])
                    comps.insert(comps.index(c) + 1, td)
                for k, v in moved:
                    td[k] = v
            stats["Temperature fields -> temperature / TemperatureDamage"] += 1
        elif ty == "VendingMachine" and any(k.endswith("State") or k.startswith("dispenseOnHit") for k in c):
            states = [(k, c.pop(k)) for k in ("offState", "screenState", "normalState", "ejectState", "denyState",
                                              "brokenState") if k in c]
            if states:
                vis = _comp(comps, "VendingMachineVisuals")
                if vis is None:
                    vis = CommentedMap([("type", "VendingMachineVisuals")])
                    comps.insert(comps.index(c) + 1, vis)
                for k, v in states:
                    vis.setdefault(k, v)
            hit = [(n, c.pop(k)) for k, n in (("dispenseOnHitChance", "chance"), ("dispenseOnHitThreshold", "threshold"))
                   if k in c]
            if hit:
                d = _comp(comps, "VendingMachineDispenseOnHit")
                if d is None:
                    d = CommentedMap([("type", "VendingMachineDispenseOnHit")])
                    comps.insert(comps.index(c) + 1, d)
                for k, v in hit:
                    d.setdefault(k, v)
            stats["VendingMachine states/dispenseOnHit -> Wizden components"] += 1
        elif ty == "Bloodstream" and ("bloodMaxVolume" in c or "bloodReagent" in c):
            # Wizden replaces the whole reference solution: resolve what the child does not set from its parents
            vol = c.pop("bloodMaxVolume", None)
            reagent = c.pop("bloodReagent", None)
            inherited = None
            for par in (BLOOD_INDEX.parents.get(ent, ()) if BLOOD_INDEX and ent else ()):
                inherited = inherited or BLOOD_INDEX.field(par, "bloodReferenceSolution")
            inh = (inherited or {}).get("reagents") or [] if isinstance(inherited, dict) else []
            if vol is None:
                vol = (BLOOD_INDEX.field(ent, "bloodMaxVolume") if BLOOD_INDEX and ent else None) \
                    or (inh[0].get("Quantity") if inh else None) or 600
            if reagent is None:
                reagent = (BLOOD_INDEX.field(ent, "bloodReagent") if BLOOD_INDEX and ent else None) \
                    or (inh[0].get("ReagentId") if inh else None) or "Blood"
            c["bloodReferenceSolution"] = CommentedMap([("reagents", [CommentedMap([("ReagentId", reagent),
                                                                                    ("Quantity", vol)])])])
            stats["Bloodstream bloodMaxVolume/bloodReagent -> bloodReferenceSolution"] += 1


# #Cythisiax Added - fork marking fields. EE markingCategory duplicated bodyPart (dropped); EE speciesRestriction
# becomes Wizden's groupWhitelist through the markings group each species' organs use (Body/Organs, Body/Parts).
MARKING_SPECIES_GROUP = {"Human": "Human", "Ghoul": "Human", "GhoulGlowing": "Human", "C27": "C27"}


def marking_fields(item: CommentedMap, where: str) -> None:
    if item.get("type") != "marking":
        return
    if "markingCategory" in item:
        item.pop("markingCategory")
        stats["marking markingCategory dropped (bodyPart)"] += 1
    if "speciesRestriction" in item:
        species = item.get("speciesRestriction") or []
        groups = []
        for s in species:
            g = MARKING_SPECIES_GROUP.get(str(s))
            if g and g not in groups:
                groups.append(g)
        if groups and len(groups) == len({MARKING_SPECIES_GROUP.get(str(s)) for s in species}):
            keys = list(item.keys())
            pos = keys.index("speciesRestriction")
            item.pop("speciesRestriction")
            item.insert(pos, "groupWhitelist", CommentedSeq(groups))
            stats["marking speciesRestriction -> groupWhitelist"] += 1
        else:
            note("marking-species", where, f"speciesRestriction {species}: no markings group known for every species")

SPIKE_MARK = "kitchen spike (EE butcheringType: Spike)"


def spike_comment(comp: CommentedMap) -> str:
    tok = comp.ca.items.get("type") if hasattr(comp, "ca") else None
    return " ".join(str(getattr(t, "value", t)) for t in (tok or []) if t is not None)


def add_parent(item: CommentedMap, mixin: str) -> None:
    par = item.get("parent")
    if par is None:
        item["parent"] = mixin
    elif isinstance(par, str):
        if par != mixin:
            seq = CommentedSeq([par, mixin])
            seq.fa.set_flow_style()
            item["parent"] = seq
    elif mixin not in par:
        par.append(mixin)


# EE appearance enums with no Wizden counterpart (no Wizden system sets them).
EE_ONLY_VISUAL_ENUMS = {"PowerCellSlotVisuals", "StashVisuals"}
TOGGLE_INDEX: "CompDataIndex | None" = None
STACK_INDEX: "CompDataIndex | None" = None
# Indexes for fields a child inherits (set in main).
MELEE_INDEX: "CompDataIndex | None" = None
DOH_INDEX: "CompDataIndex | None" = None


def to_yaml(x):
    """simple() output back to ruamel nodes."""
    if isinstance(x, dict):
        return CommentedMap((k, to_yaml(v)) for k, v in x.items() if k != "_type")
    if isinstance(x, list):
        return CommentedSeq(to_yaml(v) for v in x)
    if isinstance(x, str):  # simple() keeps scalars as text; give numbers back their type
        for cast in (int, float):
            try:
                return cast(x)
            except ValueError:
                pass
    return x


def parents_of(item) -> list[str]:
    par = item.get("parent")
    return [par] if isinstance(par, str) else [str(p) for p in (par or [])]


# Body part ids -> Wizden organ base; checked in order, so Hand/Foot come before Arm/Leg.
PART_BASE_BY_NAME = [
    ("LeftHand", "OrganBaseHandLeft"), ("RightHand", "OrganBaseHandRight"),
    ("LeftFoot", "OrganBaseFootLeft"), ("RightFoot", "OrganBaseFootRight"),
    ("LeftArm", "OrganBaseArmLeft"), ("RightArm", "OrganBaseArmRight"),
    ("LeftLeg", "OrganBaseLegLeft"), ("RightLeg", "OrganBaseLegRight"),
    ("Torso", "OrganBaseTorso"), ("Head", "OrganBaseHead"),
]
VISUAL_ORGAN_INDEX: "CompDataIndex | None" = None


def convert_part_layer(item: CommentedMap, where: str) -> None:
    """A fork body part with a VisualOrgan but no layer (its base is not a Wizden organ base) gets the Wizden base its id names."""
    comps = item.get("components")
    if item.get("abstract") or not isinstance(comps, list):
        return
    vis = next((c for c in comps if isinstance(c, dict) and c.get("type") == "VisualOrgan"), None)
    pid = str(item.get("id"))
    if vis is None or "layer" in vis or (VISUAL_ORGAN_INDEX and VISUAL_ORGAN_INDEX.field(pid, "layer")):
        return
    base = next((b for name, b in PART_BASE_BY_NAME if name in pid), None)
    if base is None:
        note("VisualOrgan", f"{where} {pid}", "no layer and no body part name in the id: set one by hand")
        return
    add_parent(item, base)
    stats["body part without layer -> Wizden organ base by name"] += 1


# EE let a severed head with a brain move as its own mob; on a Wizden body part these break physics
# (a mover on a Dynamic body). Wizden moves the brain, not the part.
PART_MOVER_COMPONENTS = {"Input", "InputMover", "MovementSpeedModifier", "GhostOnMove"}


def drop_part_movers(item: CommentedMap, where: str) -> None:
    if not set(parents_of(item)) & {b for _, b in PART_BASE_BY_NAME}:
        return
    comps = item.get("components")
    if not isinstance(comps, list):
        return
    for n in range(len(comps) - 1, -1, -1):
        ctype = comps[n].get("type") if isinstance(comps[n], dict) else None
        if ctype in PART_MOVER_COMPONENTS:
            note("body part movers", f"{where} {item.get('id')}", f"removed {ctype} (EE moving head)")
            del comps[n]
            stats["body part: EE mover component removed"] += 1


ORGAN_MIXINS: set[str] = set()


def organ_mixins(roots: list[Path]) -> set[str]:
    """Fork bases mixed into an entity that also has a Wizden organ base, and their own ancestors."""
    parents: dict[str, list[str]] = {}
    for root in roots:
        for path in ready.walk_files(root, ".yml"):
            text = ready.read_text(path)
            if "parent:" not in text:
                continue
            for block in re.split(r"\n(?=- type: )", text):
                if not block.lstrip().startswith("- type: entity"):
                    continue
                mid = re.search(r"^\s+id:\s*(\S+)", block, re.M)
                mpar = re.search(r"^\s+parent:\s*(\[[^\]]*\]|\S+)", block, re.M)
                if mid and mpar:
                    parents[mid.group(1)] = [x.strip() for x in mpar.group(1).strip("[]").split(",") if x.strip()]
    todo = [par for pars in parents.values() if any(x.startswith("OrganBase") for x in pars)
            for par in pars if not par.startswith("OrganBase")]
    seen: set[str] = set()
    while todo:
        x = todo.pop()
        if x in seen or x.startswith("Organ") or x.startswith("Base"):
            continue  # Wizden bases (BaseItem, OrganHuman...) are not ours to change
        seen.add(x)
        todo.extend(parents.get(x, ()))
    return seen


def drop_organ_solution_containers(item: CommentedMap, where: str) -> None:
    """Wizden organ bases give the organ its solutions (Solution / SolutionManager). An EE SolutionContainerManager on top
    adds a second solution with the same id, which Wizden asserts against; drop it."""
    if not any(str(par).startswith("OrganBase") for par in parents_of(item)) and item.get("id") not in ORGAN_MIXINS:
        return
    comps = item.get("components")
    if not isinstance(comps, list):
        return
    for n in range(len(comps) - 1, -1, -1):
        c = comps[n]
        if isinstance(c, dict) and c.get("type") == "SolutionContainerManager":
            names = ", ".join(str(k) for k in (c.get("solutions") or {}))
            note("organ solutions", f"{where} {item.get('id')}", f"removed SolutionContainerManager ({names}); the Wizden organ base supplies them")
            del comps[n]
            stats["organ: EE SolutionContainerManager removed (Wizden base supplies solutions)"] += 1
    # Edible adds a `food` solution; on a Wizden brain (itself a solution, not edible in Wizden) that asserts, and
    # Wizden's other organs are already edible through OrganBaseOrganic. So fork organ mixins and brains drop it.
    if item.get("id") in ORGAN_MIXINS or "OrganBaseBrain" in parents_of(item):
        for n in range(len(comps) - 1, -1, -1):
            c = comps[n]
            if isinstance(c, dict) and c.get("type") == "Edible":
                note("organ solutions", f"{where} {item.get('id')}", "removed Edible (Wizden brains are not edible; other organs get it from OrganBaseOrganic)")
                del comps[n]
                stats["organ: Edible removed from brain / organ mixin"] += 1


# Department roles that name jobs still in F14Pending. Wizden's lobby looks every role up and crashes on a
# missing job, so on the live root such a role is commented out as `# pending-job: - <job>` (text pass, so the
# fork's own comments survive) and uncommented once the job is live.
PENDING_JOB = "# pending-job: "


def live_job_ids() -> set[str]:
    ids: set[str] = set()
    for root in ready.LIVE_PROTO_ROOTS:
        for path in ready.walk_files(root, ".yml"):
            text = ready.read_text(path)
            if "type: job" not in text:
                continue
            for block in re.split(r"\n(?=- type: )", text):
                if block.lstrip().startswith("- type: job"):
                    m = re.search(r"^\s+id:\s*(\S+)", block, re.M)
                    if m:
                        ids.add(m.group(1))
    return ids


def sync_department_roles_text(text: str, live: set[str]) -> tuple[str, int, int]:
    out, held, back = [], 0, 0
    in_dept = in_roles = False
    roles_line = -1
    live_items = 0

    def close():
        # A roles list left with no live item reads as null; make it an empty list (and undo that once one is back).
        if roles_line < 0:
            return
        line = out[roles_line]
        if live_items == 0 and not line.rstrip().endswith("[] " + PENDING_JOB.strip()):
            out[roles_line] = re.sub(r"roles:.*$", "roles: [] " + PENDING_JOB.strip(), line)
        elif live_items and line.rstrip().endswith("[] " + PENDING_JOB.strip()):
            out[roles_line] = re.sub(r"roles:.*$", "roles:", line)

    for line in text.split("\n"):
        if line.startswith("- type: "):
            if in_roles:
                close()
            in_dept, in_roles, roles_line, live_items = line.split("#", 1)[0].strip() == "- type: department", False, -1, 0
        elif in_dept and re.match(r"^  roles:", line):
            in_roles, roles_line, live_items = True, len(out), 0
        elif in_roles and re.match(r"^  [A-Za-z]", line):
            close()
            in_roles, roles_line = False, -1
        elif in_roles:
            m = re.match(r"^(\s*)- (\w+)(.*)$", line)
            if m and m.group(2) not in live:
                line = f"{m.group(1)}{PENDING_JOB}- {m.group(2)}{m.group(3)}"
                held += 1
            elif m:
                live_items += 1
            else:
                m = re.match(r"^(\s*)" + re.escape(PENDING_JOB) + r"- (\w+)(.*)$", line)
                if m and m.group(2) in live:
                    line = f"{m.group(1)}- {m.group(2)}{m.group(3)}"
                    back += 1
                    live_items += 1
        out.append(line)
    if in_roles:
        close()
    return "\n".join(out), held, back


def sync_live_department_roles(root: Path, dry: bool) -> None:
    live = live_job_ids()
    for path in ready.walk_files(root, ".yml"):
        text = path.read_text(encoding="utf-8")
        if "type: department" not in text:
            continue
        new, held, back = sync_department_roles_text(text, live)
        if held:
            stats["department role commented out (job pending)"] += held
        if back:
            stats["department role restored (job now live)"] += back
        if new != text and not dry:
            path.write_text(new, encoding="utf-8", newline="")


# EE actions kept every field on the action-type component; Wizden splits them over Action, TargetAction,
# LimitedCharges and the Sprite (icons are layers mapped to ActionVisuals).
ACTION_TYPE_FIELDS = {
    "InstantAction": {"event"},
    "EntityTargetAction": {"event", "whitelist", "blacklist", "canTargetSelf", "rotateOnUse"},
    "WorldTargetAction": {"event", "rotateOnUse"},
}
ACTION_FIELDS = {"useDelay", "checkCanInteract", "checkConsciousness", "clientExclusive", "priority", "raiseOnUser",
                 "autoPopulate", "temporary", "itemIconStyle", "sound", "keywords", "enabled", "toggled", "startDelay"}
TARGET_FIELDS = {"repeat", "deselectOnMiss", "checkCanAccess", "checkCanSee", "range", "interactOnMiss", "targetingIndicator"}


def icon_layer(icon, mapping: str, visible: bool = True):
    lay = CommentedMap()
    if isinstance(icon, dict):
        if "sprite" in icon:
            lay["sprite"] = icon["sprite"]
        if "state" in icon:
            lay["state"] = icon["state"]
    else:
        lay["texture"] = str(icon)
    seq = CommentedSeq([f"enum.ActionVisuals.{mapping}"])
    seq.fa.set_flow_style()
    lay["map"] = seq
    if not visible:
        lay["visible"] = False
    return lay


ACTION_ROOTS: set[str] = set()


def action_roots(roots: list[Path]) -> set[str]:
    """Parentless ancestors of action entities: they need Wizden's BaseAction."""
    parents: dict[str, list[str]] = {}
    actions: list[str] = []
    for root in roots:
        for path in ready.walk_files(root, ".yml"):
            text = ready.read_text(path)
            for block in re.split(r"\n(?=- type: )", text):
                if not block.lstrip().startswith("- type: entity"):
                    continue
                mid = re.search(r"^\s+id:\s*(\S+)", block, re.M)
                if not mid:
                    continue
                mpar = re.search(r"^\s+parent:\s*(\[[^\]]*\]|\S+)", block, re.M)
                parents[mid.group(1)] = [x.strip() for x in mpar.group(1).strip("[]").split(",") if x.strip()] if mpar else []
                if re.search(r"type: (Instant|EntityTarget|WorldTarget)Action\b", block):
                    actions.append(mid.group(1))
    out: set[str] = set()
    seen: set[str] = set()
    todo = [par for a in actions for par in parents.get(a, ())]
    while todo:
        x = todo.pop()
        if x in seen or x not in parents:
            continue
        seen.add(x)
        if not parents[x]:
            out.add(x)
        todo.extend(parents[x])
    out.discard("BaseAction")
    return out


def convert_ee_action(item: CommentedMap, where: str) -> None:
    if item.get("id") in ACTION_ROOTS and item.get("parent") is None:
        item["parent"] = "BaseAction"
        stats["action base: BaseAction parent added"] += 1
    comps = item.get("components")
    if not isinstance(comps, list):
        return
    here = f"{where} {item.get('id')}"
    by_type = {c.get("type"): c for c in comps if isinstance(c, dict)}
    for atype, own in ACTION_TYPE_FIELDS.items():
        comp = by_type.get(atype)
        if comp is None or not any(k != "type" and k not in own for k in comp):
            continue
        action = by_type.get("Action")
        if action is None:
            action = CommentedMap([("type", "Action")])
            comps.insert(comps.index(comp), action)
            by_type["Action"] = action
        for k in [k for k in comp if k != "type" and k not in own]:
            v = comp.pop(k)
            if k in ACTION_FIELDS:
                action[k] = v
            elif k in TARGET_FIELDS and atype != "InstantAction":
                tgt = by_type.get("TargetAction")
                if tgt is None:
                    tgt = CommentedMap([("type", "TargetAction")])
                    comps.insert(comps.index(comp) + 1, tgt)
                    by_type["TargetAction"] = tgt
                tgt[k] = v
            elif k in ("icon", "iconOn"):
                spr = by_type.get("Sprite")
                if spr is None:
                    spr = CommentedMap([("type", "Sprite"), ("layers", CommentedSeq())])
                    comps.insert(comps.index(action) + 1, spr)
                    by_type["Sprite"] = spr
                spr.setdefault("layers", CommentedSeq()).append(
                    icon_layer(v, "Icon") if k == "icon" else icon_layer(v, "IconToggled", visible=False))
            elif k == "charges":
                comps.insert(0, CommentedMap([("type", "LimitedCharges"), ("maxCharges", v)]))
            else:
                note("action", here, f"dropped `{k}: {v}` from {atype} (no Wizden field)")
                continue
            stats[f"action: {atype} {k} moved"] += 1
        if atype != "InstantAction" and "TargetAction" not in by_type:
            comps.insert(comps.index(comp) + 1, CommentedMap([("type", "TargetAction")]))
            by_type["TargetAction"] = comps[comps.index(comp) + 1]
        if item.get("parent") is None:
            item["parent"] = "BaseAction"
            stats["action: BaseAction parent added"] += 1


# EE ItemCabinet held its slot, door sound and open state itself; Wizden puts them on ItemSlots and Openable
# (BaseItemCabinet supplies both, plus the visualizer for the open/closed and has-item layers).
EE_CABINET_FIELDS = {"cabinetSlot", "doorSound", "openState", "closedState", "opened"}
CABINET_LAYER_MAPS = {"enum.ItemCabinetVisualLayers.Door": "enum.OpenableVisuals.Layer",
                      "enum.ItemCabinetVisualLayers.ContainsItem": "enum.ItemCabinetVisuals.Layer"}


def convert_ee_cabinet(item: CommentedMap, where: str) -> None:
    comps = item.get("components")
    if not isinstance(comps, list):
        return
    here = f"{where} {item.get('id')}"
    by_type = {c.get("type"): c for c in comps if isinstance(c, dict)}
    spr = by_type.get("Sprite")
    for lay in (spr.get("layers") or []) if isinstance(spr, dict) else ():
        maps = lay.get("map") if isinstance(lay, dict) else None
        if isinstance(maps, list):
            for n, m in enumerate(maps):
                if str(m) in CABINET_LAYER_MAPS:
                    maps[n] = CABINET_LAYER_MAPS[str(m)]
                    stats["cabinet: EE sprite layer map renamed"] += 1
    cab = by_type.get("ItemCabinet")
    if cab is None or not any(k in cab for k in EE_CABINET_FIELDS):
        return
    def openable():
        if "Openable" not in by_type:
            by_type["Openable"] = CommentedMap([("type", "Openable")])
            comps.insert(comps.index(cab), by_type["Openable"])
        return by_type["Openable"]
    if "cabinetSlot" in cab:
        add_parent(item, "BaseItemCabinet")
        slots = by_type.get("ItemSlots")
        if slots is None:
            slots = by_type["ItemSlots"] = CommentedMap([("type", "ItemSlots")])
            comps.insert(comps.index(cab) + 1, slots)
        slots.setdefault("slots", CommentedMap())["ItemCabinet"] = cab.pop("cabinetSlot")
        stats["cabinet: cabinetSlot -> ItemSlots (BaseItemCabinet parent)"] += 1
    if "doorSound" in cab:
        snd = cab.pop("doorSound")
        openable()["sound"] = snd
        openable()["closeSound"] = to_yaml(simple(snd))
        stats["cabinet: doorSound -> Openable sound"] += 1
    if "opened" in cab:
        openable()["opened"] = cab.pop("opened")
        stats["cabinet: opened -> Openable"] += 1
    for k in ("openState", "closedState"):
        if k in cab:
            v = cab.pop(k)
            if str(v) not in ("open", "closed"):
                note("ItemCabinet", here, f"dropped `{k}: {v}` (Wizden's visualizer uses states open/closed)")


# Overlay RSIs (Textures/_ft14/Overlay/<Wizden path>, built by extract.py): Wizden's RSI plus the states the
# fork had added to its copy. A fork sprite is pointed at the overlay only when it uses one of those states.
OVERLAY_REL = "_ft14/Overlay/"
OVERLAY_EXTRA: dict[str, set[str]] = {}
SPRITE_INDEX: "CompDataIndex | None" = None
FILL_PREFIX_KEYS = ("fillBaseName", "inHandsFillBaseName", "equippedFillBaseName")


def overlay_extras() -> dict[str, set[str]]:
    import json
    out: dict[str, set[str]] = {}
    base = ready.REPO / "Content.FT14/Resources/Textures" / OVERLAY_REL
    for meta in base.rglob("meta.json") if base.exists() else ():
        rel = meta.parent.relative_to(base).as_posix()
        try:
            ov = {st["name"] for st in json.loads(meta.read_text(encoding="utf-8-sig"))["states"]}
            wz = {st["name"] for st in json.loads((ready.REPO / "Resources/Textures" / rel / "meta.json").read_text(encoding="utf-8-sig"))["states"]}
        except (OSError, ValueError, KeyError):
            continue
        out[rel] = ov - wz
    return out


def _rsi_rel(v) -> str:
    return re.sub(r"^/?Textures/", "", str(v or "").strip())


def rsi_states(sprite) -> set[str] | None:
    import json
    rel = _rsi_rel(sprite)
    for root in (ready.REPO / "Content.FT14/Resources/Textures", ready.REPO / "Resources/Textures"):
        meta = root / rel / "meta.json"
        if meta.exists():
            try:
                return {st["name"] for st in json.loads(meta.read_text(encoding="utf-8-sig"))["states"]}
            except (ValueError, KeyError):
                return None
    return None


PHYSICS_INDEX: "CompDataIndex | None" = None
TRANSFORM_INDEX: "CompDataIndex | None" = None


SCV_INDEX: "CompDataIndex | None" = None


def fill_levels_for_own_rsi(item: CommentedMap, where: str) -> None:
    """A fork entity that swaps in its own RSI but inherits in-hand/equipped fill visuals (Wizden Spear...) whose
    states that RSI lacks: turn those fill levels off rather than show missing states."""
    comps = item.get("components")
    if not isinstance(comps, list) or not SCV_INDEX or not SPRITE_INDEX:
        return
    eid = str(item.get("id"))
    spr = next((c for c in comps if isinstance(c, dict) and c.get("type") == "Sprite"), None)
    if not isinstance(spr, dict) or not spr.get("sprite") or not SCV_INDEX.has(eid):
        return
    have = rsi_states(spr["sprite"])
    if have is None:
        return
    checks = (("inHandsFillBaseName", "inHandsMaxFillLevels", lambda b, i: [f"inhand-left{b}{i}", f"inhand-right{b}{i}"]),
              ("equippedFillBaseName", "equippedMaxFillLevels", lambda b, i: [f"equipped-BACKPACK{b}{i}"]))
    scv = next((c for c in comps if isinstance(c, dict) and c.get("type") == "SolutionContainerVisuals"), None)
    for base_key, max_key, states in checks:
        base = SCV_INDEX.field(eid, base_key) if scv is None or base_key not in scv else scv[base_key]
        top = SCV_INDEX.field(eid, max_key) if scv is None or max_key not in scv else scv[max_key]
        try:
            top = int(top or 0)
        except (TypeError, ValueError):
            continue
        if not base or top <= 0 or all(st in have for st in states(base, 1)):
            continue
        if scv is None:
            scv = CommentedMap([("type", "SolutionContainerVisuals")])
            comps.append(scv)
        scv[max_key] = 0
        stats[f"fill visuals: {max_key} -> 0 (own RSI lacks the states)"] += 1


SOLUTION_INDEX: "CompDataIndex | None" = None


def _descends(item: CommentedMap, base: str) -> bool:
    par = item.get("parent")
    todo = [str(x) for x in ([par] if isinstance(par, str) else list(par or []))]
    seen: set[str] = set()
    while todo:
        x = todo.pop()
        if x == base:
            return True
        if x in seen:
            continue
        seen.add(x)
        todo += SOLUTION_INDEX.parents.get(x, [])
    return False


def scm_to_inherited_solution(item: CommentedMap, where: str) -> None:
    """Wizden food and drink bases carry a `Solution` component (SolutionTiny...) and children override its
    `solution:`. A fork child still declaring `SolutionContainerManager: {solutions: {food|drink: ...}}` makes the
    same solution twice (Wizden warns, and its tests count warnings)."""
    # #Cythisiax Edited - Wizden has no SolutionContainerManager left in its prototypes at all; every
    # single-solution SCM becomes a Solution component (the client otherwise warns it ports a solution twice).
    comps = item.get("components")
    if not isinstance(comps, list) or SOLUTION_INDEX is None:
        return
    par = item.get("parent")
    parents = [str(x) for x in ([par] if isinstance(par, str) else list(par or []))]
    for i, c in enumerate(comps):
        if not (isinstance(c, dict) and c.get("type") == "SolutionContainerManager" and set(c) == {"type", "solutions"}):
            continue
        sols = c.get("solutions")
        if not (isinstance(sols, dict) and len(sols) == 1):
            note("Solution", f"{where} {item.get('id')}", "SolutionContainerManager with several solutions left as is")
            return
        if any(isinstance(x, dict) and x.get("type") == "Solution" for x in comps):
            return
        name = str(next(iter(sols)))
        if _descends(item, "OrganBase"):
            # Wizden organs keep their solutions in solution entities their base container-fills (SolutionStomach...)
            del comps[i]
            note("Solution", f"{where} {item.get('id')}", f"organ SolutionContainerManager `{name}` dropped: the Wizden base fills a solution entity")
            stats["organ SolutionContainerManager dropped (Wizden solution entities)"] += 1
            return
        # the id a Solution inherited from a base has (Wizden's default is "solution"); write ours only if it differs
        inherited = next((v for v in (SOLUTION_INDEX.field(x, "id") for x in parents) if v is not None), None) or "solution"
        new = CommentedMap([("type", "Solution")])
        if name != str(inherited):
            new["id"] = name
        new["solution"] = next(iter(sols.values()))
        comps[i] = new
        stats["SolutionContainerManager (one solution) -> Solution"] += 1
        return


def toggleable_container_slot(item: CommentedMap, where: str) -> None:
    """EE let toggleable clothing hold several pieces in a Container; Wizden's holds one, in a ContainerSlot."""
    comps = item.get("components")
    if not isinstance(comps, list):
        return
    tog = next((c for c in comps if isinstance(c, dict) and c.get("type") == "ToggleableClothing"), None)
    cc = next((c for c in comps if isinstance(c, dict) and c.get("type") == "ContainerContainer"), None)
    if tog is None or cc is None or not isinstance(cc.get("containers"), dict):
        return
    cid = str(tog.get("containerId") or "toggleable-clothing")
    cur = cc["containers"].get(cid)
    if cur is not None and tag_of(cur) == "Container":
        slot = tagged("ContainerSlot", [])
        slot.fa.set_flow_style()
        cc["containers"][cid] = slot
        stats["ToggleableClothing container: Container -> ContainerSlot"] += 1


GRAPH_NODES: dict[str, set[str]] = {}


def graph_nodes(roots: list[Path]) -> dict[str, set[str]]:
    out: dict[str, set[str]] = {}
    for root in roots:
        for path in ready.walk_files(root, ".yml"):
            text = ready.read_text(path)
            if "constructionGraph" not in text:
                continue
            for block in re.split(r"\n(?=- type: )", text):
                if not block.lstrip("\ufeff").startswith("- type: constructionGraph"):
                    continue
                m = re.search(r"^\s+id:\s*(\S+)", block, re.M)
                if m:
                    out.setdefault(m.group(1), set()).update(re.findall(r"^\s*-\s*node:\s*(\S+)", block, re.M))
    return out


def drop_construction_missing_node(item: CommentedMap, where: str) -> None:
    """Wizden reworked some graphs (its Egg graph has no `boiled` node any more): a Construction pointing at a
    node its graph lacks crashes the construction system, so it goes."""
    comps = item.get("components")
    if not isinstance(comps, list):
        return
    for i, c in enumerate(comps):
        if isinstance(c, dict) and c.get("type") == "Construction" and c.get("graph") and c.get("node"):
            nodes = GRAPH_NODES.get(str(c["graph"]))
            if nodes is not None and str(c["node"]) not in nodes:
                del comps[i]
                note("Construction", f"{where} {item.get('id')}", f"dropped: graph `{c['graph']}` has no node `{c['node']}`")
                stats["Construction dropped (graph has no such node)"] += 1
            return


OLD_COMPUTER_LAYERS = {"computerLayerBody": "stateFrame", "computerLayerKeyboard": "stateKeyboard",
                       "computerLayerScreen": "stateScreen", "computerLayerKeys": "stateKeys",
                       "enum.WiresVisualLayers.MaintenancePanel": "statePanel"}


def convert_computer_layers(item: CommentedMap, where: str) -> None:
    """Old computers overrode the base's mapped layers; Wizden's BaseComputer keys them by
    enum.ComputerVisualLayers and takes the states from ComputerVisuals."""
    comps = item.get("components")
    if not isinstance(comps, list):
        return
    # #Cythisiax Fixed - only Wizden BaseComputer children have the enum-keyed layers ComputerVisuals sets; the fork's
    # own terminals (N14ComputerTerminalBase) keep their mapped layers, which their GenericVisualizer drives
    if SOLUTION_INDEX is not None and not _descends(item, "BaseComputer"):
        return
    spr = next((c for c in comps if isinstance(c, dict) and c.get("type") == "Sprite"), None)
    lays = spr.get("layers") if isinstance(spr, dict) else None
    if not isinstance(lays, list) or not lays:
        return
    states: dict[str, object] = {}
    for lay in lays:
        maps = lay.get("map") if isinstance(lay, dict) else None
        key = str(maps[0]) if isinstance(maps, list) and len(maps) == 1 else None
        if key not in OLD_COMPUTER_LAYERS or lay.get("state") is None or set(lay) - {"map", "state"}:
            return  # anything else in the layer list: leave it alone
        states[OLD_COMPUTER_LAYERS[key]] = lay["state"]
    if "stateFrame" not in states:
        return
    del spr["layers"]
    if len(spr) == 1:
        comps.remove(spr)
    vis = next((c for c in comps if isinstance(c, dict) and c.get("type") == "ComputerVisuals"), None)
    if vis is None:
        vis = CommentedMap([("type", "ComputerVisuals")])
        comps.append(vis)
    for k, v in states.items():
        vis.setdefault(k, v)
    stats["computer: old mapped layers -> ComputerVisuals states"] += 1


def destructible_f14_thresholds(item: CommentedMap, where: str) -> None:
    """#Cythisiax Added - a fork Destructible's thresholds REPLACED its parent's; Wizden's `thresholds` always push
    inheritance (every ancestor's threshold stays). Fork data uses DestructibleComponent's `f14Thresholds`, a plain
    field that keeps the fork's replace semantics."""
    comps = item.get("components")
    if not isinstance(comps, list):
        return
    for c in comps:
        if not isinstance(c, dict) or c.get("type") != "Destructible" or "thresholds" not in c:
            continue
        keys = list(c.keys())
        pos = keys.index("thresholds")
        c.insert(pos, "f14Thresholds", c.pop("thresholds"))
        stats["Destructible thresholds -> f14Thresholds (replace semantics)"] += 1


def pda_sprite_layers(item: CommentedMap, where: str) -> None:
    """A PDA on its own RSI with a Sprite `state:` but no layers still inherits BasePDA's layers, whose Base
    layer names state `pda`, which the fork RSIs lack. Spell out the PDA layers on the fork RSI."""
    comps = item.get("components")
    if not isinstance(comps, list) or not any(isinstance(c, dict) and c.get("type") == "Pda" for c in comps):
        return
    spr = next((c for c in comps if isinstance(c, dict) and c.get("type") == "Sprite"), None)
    if not isinstance(spr, dict) or "layers" in spr or not spr.get("sprite") or not spr.get("state"):
        return
    have = rsi_states(str(spr["sprite"]))
    layers = CommentedSeq([CommentedMap([("map", CommentedSeq(["enum.PdaVisualLayers.Base"])), ("state", spr.pop("state"))])])
    for st, key in (("light_overlay", "Flashlight"), ("id_overlay", "IdLight")):
        if have is None or st in have:
            layers.append(CommentedMap([("state", st), ("map", CommentedSeq([f"enum.PdaVisualLayers.{key}"])),
                                        ("shader", "unshaded"), ("visible", False)]))
    for l in layers:
        l["map"].fa.set_flow_style()
    spr["layers"] = layers
    stats["PDA on its own RSI: Sprite state -> PDA layers"] += 1


DAMAGE_CONTAINERS: set[str] = set()


def drop_unknown_injurable_container(item: CommentedMap, where: str) -> None:
    comps = item.get("components")
    if not isinstance(comps, list) or not DAMAGE_CONTAINERS:
        return
    for i, c in enumerate(comps):
        if isinstance(c, dict) and c.get("type") == "Injurable" and c.get("damageContainer") is not None \
                and str(c["damageContainer"]) not in DAMAGE_CONTAINERS:
            note("Injurable", f"{where} {item.get('id')}", f"damage container `{c['damageContainer']}` no prototype defines; dropped")
            del c["damageContainer"]
            if set(c) == {"type"}:
                del comps[i]
            stats["damage container nobody defines dropped"] += 1
            return


def damage_container_to_injurable(item: CommentedMap, where: str) -> None:
    """Wizden moved `damageContainer` off Damageable onto Injurable (damage visuals, health icons and
    pain read it there; without Injurable the client never sets damage overlays up and crashes)."""
    comps = item.get("components")
    if not isinstance(comps, list):
        return
    dmg = next((c for c in comps if isinstance(c, dict) and c.get("type") == "Damageable"), None)
    if dmg is None or "damageContainer" not in dmg:
        return
    container = dmg.pop("damageContainer")
    if DAMAGE_CONTAINERS and str(container) not in DAMAGE_CONTAINERS:
        # Shitmed's OrganicPart and the like: surgery is dropped, the part takes Wizden's defaults
        note("Injurable", f"{where} {item.get('id')}", f"damage container `{container}` no prototype defines; dropped")
        stats["damage container nobody defines dropped"] += 1
        return
    inj = next((c for c in comps if isinstance(c, dict) and c.get("type") == "Injurable"), None)
    if inj is None:
        inj = CommentedMap([("type", "Injurable")])
        comps.insert(comps.index(dmg) + 1, inj)
    inj.setdefault("damageContainer", container)
    stats["Damageable.damageContainer -> Injurable"] += 1


def convert_pda_state(item: CommentedMap, where: str) -> None:
    """EE's Pda carried the sprite state (`Pda.state`); Wizden sets it through the PdaType appearance
    data (and the Base layer then needs no state of its own)."""
    comps = item.get("components")
    if not isinstance(comps, list):
        return
    pda = next((c for c in comps if isinstance(c, dict) and c.get("type") == "Pda"), None)
    if pda is None or pda.get("state") is None:
        return
    state = str(pda.pop("state"))
    app = next((c for c in comps if isinstance(c, dict) and c.get("type") == "Appearance"), None)
    if app is None:
        app = CommentedMap([("type", "Appearance")])
        comps.insert(comps.index(pda) + 1, app)
    init = app.setdefault("appearanceDataInit", CommentedMap())
    if "enum.PdaVisuals.PdaType" not in init:
        val = TaggedScalar(value=state)
        val.yaml_set_ctag(Tag(suffix="!type:String"))
        init["enum.PdaVisuals.PdaType"] = val
    spr = next((c for c in comps if isinstance(c, dict) and c.get("type") == "Sprite"), None)
    for lay in (spr or {}).get("layers") or ():
        if isinstance(lay, dict) and lay.get("map") == ["enum.PdaVisualLayers.Base"] and lay.get("state") is None:
            lay["state"] = state  # a stateless Base layer on the PDA's own RSI leaves the item without an icon
    stats["Pda.state -> Appearance PdaType"] += 1


def static_when_anchored(item: CommentedMap, where: str) -> None:
    """Wizden requires a prototype anchored by default to have static physics (EE let it be dynamic)."""
    comps = item.get("components")
    if not isinstance(comps, list) or item.get("abstract") or not PHYSICS_INDEX or not TRANSFORM_INDEX:
        return
    eid = str(item.get("id"))
    if str(TRANSFORM_INDEX.field(eid, "anchored")).lower() != "true" or not PHYSICS_INDEX.has(eid):
        return
    if str(PHYSICS_INDEX.field(eid, "bodyType") or "Static") == "Static":
        return
    phys = next((c for c in comps if isinstance(c, dict) and c.get("type") == "Physics"), None)
    if phys is None:
        phys = CommentedMap([("type", "Physics")])
        comps.append(phys)
    phys["bodyType"] = "Static"
    stats["anchored by default: Physics bodyType -> Static"] += 1


def prune_overlays() -> None:
    """Drop overlay RSIs no prototype (live or pending) points at; extract.py builds a generous set."""
    base = ready.REPO / "Content.FT14/Resources/Textures" / OVERLAY_REL
    if not base.exists():
        return
    used: set[str] = set()
    for root in ready.LIVE_PROTO_ROOTS[1:] + [ready.REPO / "F14Pending/Resources/Prototypes"]:
        for path in ready.walk_files(root, ".yml"):
            used |= set(re.findall(re.escape(OVERLAY_REL) + r"([\w./-]+?\.rsi)", ready.read_text(path)))
    for meta in list(base.rglob("meta.json")):
        rel = meta.parent.relative_to(base).as_posix()
        if rel not in used:
            shutil.rmtree(meta.parent)
            stats["overlay: unused overlay RSI removed"] += 1
    for d in sorted((x for x in base.rglob("*") if x.is_dir()), key=lambda x: -len(x.parts)):
        if not any(d.iterdir()):
            d.rmdir()


def drop_organ_sprite_without_state(item: CommentedMap, where: str) -> None:
    """A species organ that only swaps the RSI keeps the inherited item state (`l_arm`...); when the species RSI
    lacks it (Zetan limbs are `blank`), keep Wizden's own organ item sprite instead."""
    comps = item.get("components")
    par = item.get("parent")
    if not isinstance(comps, list) or not (isinstance(par, str) and par.startswith("OrganHuman")):
        return
    for i, c in enumerate(comps):
        if isinstance(c, dict) and c.get("type") == "Sprite" and set(c) == {"type", "sprite"}:
            st = SPRITE_INDEX.field(par, "state") if SPRITE_INDEX else None
            have = rsi_states(c["sprite"])
            if st and have is not None and str(st) not in have:
                del comps[i]
                stats["organ: Sprite override dropped (RSI lacks the inherited item state)"] += 1
            return


def convert_overlay_sprite(item: CommentedMap, where: str) -> None:
    comps = item.get("components")
    if not OVERLAY_EXTRA or not isinstance(comps, list):
        return
    by_type = {c.get("type"): c for c in comps if isinstance(c, dict)}
    spr = by_type.get("Sprite")
    if not isinstance(spr, dict):
        return
    eid = str(item.get("id"))
    path = _rsi_rel(spr.get("sprite") or (SPRITE_INDEX.field(eid, "sprite") if SPRITE_INDEX else None))
    extra = OVERLAY_EXTRA.get(path, set())
    used: set[str] = set()
    if spr.get("state") is not None:
        used.add(str(spr["state"]))
    for lay in spr.get("layers") or ():
        if not isinstance(lay, dict) or lay.get("state") is None:
            continue
        lpath = _rsi_rel(lay.get("sprite"))
        if lpath:
            if str(lay["state"]) in OVERLAY_EXTRA.get(lpath, ()):
                lay["sprite"] = OVERLAY_REL + lpath
                stats["overlay: sprite layer -> fork-state overlay RSI"] += 1
        else:
            used.add(str(lay["state"]))
    scv = by_type.get("SolutionContainerVisuals") or {}
    prefixes = [str(scv[k]) for k in FILL_PREFIX_KEYS if isinstance(scv, dict) and scv.get(k)]
    hit = bool(used & extra) or any(x.startswith(pf) for pf in prefixes for x in extra)
    if not extra or not hit:
        return
    spr["sprite"] = OVERLAY_REL + path
    stats["overlay: Sprite -> fork-state overlay RSI"] += 1
    for t in ("Item", "Clothing"):
        c = by_type.get(t)
        if isinstance(c, dict) and _rsi_rel(c.get("sprite")) == path:
            c["sprite"] = OVERLAY_REL + path
            stats[f"overlay: {t} -> fork-state overlay RSI"] += 1


# Species dolls whose species has no body of its own (EE BaseSpeciesDummy children).
def convert_bodyless_doll(item: CommentedMap, where: str) -> None:
    if parents_of(item) != ["BaseSpeciesAppearance"] or item.get("abstract"):
        return
    comps = item.get("components") or []
    body = next((c for c in comps if isinstance(c, dict) and c.get("type") == "InitialBody"), None)
    if body is not None and body.get("organs"):
        return
    item["parent"] = "AppearanceHuman"
    note("species doll", f"{where} {item.get('id')}", "no body of its own: parented to AppearanceHuman (human body)")
    stats["bodyless species doll -> AppearanceHuman"] += 1


def convert_eye_marking_group(item: CommentedMap, where: str) -> None:
    """Fork eyes built on Wizden's OrganBaseEyes miss the marking group Wizden species set; use Human's."""
    if "OrganBaseEyes" not in parents_of(item):
        return
    comps = item.get("components")
    if not isinstance(comps, list):
        comps = item["components"] = CommentedSeq()
    if any(isinstance(c, dict) and c.get("type") == "VisualOrganMarkings" for c in comps):
        return
    comps.append(CommentedMap([("type", "VisualOrganMarkings"),
                               ("markingData", CommentedMap([("group", "Human")]))]))
    stats["eye organ marking group Human added"] += 1


# EE species name formats Wizden does not have -> its nearest.
NAMING = {"FirstDashLast": "FirstDashFirst", "LastNoFirst": "First", "FirstRoman": "First"}
# EE inventory slot flags Wizden does not have; a slot left with none of Wizden's is dropped.
# #Cythisiax Edited - WALLET is a real flag now (Content.Shared/Inventory/SlotFlags.cs), its slot ported
EE_SLOT_FLAGS = {"BANDAGE"}


def walk_maps(node):
    if isinstance(node, dict):
        yield node
        for v in node.values():
            yield from walk_maps(v)
    elif isinstance(node, list):
        for v in node:
            yield from walk_maps(v)


# EE keyed reagent metabolisms by metabolism group; nubody keys them by stage (Resources/Prototypes/Chemistry/
# metabolism_stages.yml). This is how Wizden itself moved its reagents.
METABOLISM_STAGE = {"Medicine": "Bloodstream", "Poison": "Bloodstream", "Narcotic": "Bloodstream",
                    "Food": "Digestion", "Drink": "Digestion", "Alcohol": "Digestion", "Gas": "Respiration"}


def convert_metabolism_stages(item: CommentedMap, here: str) -> None:
    old = item["metabolisms"]
    if not any(k in METABOLISM_STAGE for k in old):
        return
    new = CommentedMap()
    for key, entry in old.items():
        stage = METABOLISM_STAGE.get(str(key), str(key))
        if stage not in new:
            new[stage] = entry
            continue
        # two EE groups on one stage: keep the first rate, append the effects
        have = new[stage]
        if isinstance(have, dict) and isinstance(entry, dict):
            effects = have.setdefault("effects", CommentedSeq())
            effects.extend(entry.get("effects") or [])
            if entry.get("metabolismRate") is not None and entry.get("metabolismRate") != have.get("metabolismRate"):
                note("reagent", here, f"`{key}` merged into `{stage}`; kept rate {have.get('metabolismRate')}, dropped {entry.get('metabolismRate')}")
        stats["reagent: metabolism groups merged onto one stage"] += 1
    item["metabolisms"] = new
    stats["reagent: metabolisms re-keyed by stage (nubody)"] += 1


# EE RandomMetadata segments named plain datasets of loc keys; Wizden's take a localizedDataset (prefix + 1..count).
LOC_DATASET_USERS: set[str] = set()


def loc_dataset_users(roots: list[Path]) -> set[str]:
    out: set[str] = set()
    for root in roots:
        for path in ready.walk_files(root, ".yml"):
            text = ready.read_text(path)
            if "Segments" not in text:
                continue
            for m in re.finditer(r"^(\s*)(?:nameSegments|descriptionSegments|storySegments):\s*(\[[^\]]*\])?\s*\n((?:\1\s*-\s*[^\n]*\n)*)", text, re.M):
                if m.group(2):
                    out |= {x.strip().strip("'\"") for x in m.group(2)[1:-1].split(",") if x.strip()}
                out |= set(re.findall(r"^\s*-\s*([A-Za-z_][\w-]*)\s*$", m.group(3), re.M))
    return out


def convert_loc_dataset(item: CommentedMap, here: str) -> None:
    vals = item.get("values")
    if item.get("id") not in LOC_DATASET_USERS or not isinstance(vals, list) or not vals:
        return
    ms = [re.match(r"^(.*?)(\d+)$", str(v)) for v in vals]
    if not all(ms) or len({m.group(1) for m in ms}) != 1 or [int(m.group(2)) for m in ms] != list(range(1, len(ms) + 1)):
        # plain names (cat shopkeepers, military surnames...): each becomes a generated loc key
        slug = re.sub(r"[^a-z0-9]+", "-", str(item.get("id")).lower()).strip("-")
        prefix = f"f14-dataset-{slug}-"
        for n, v in enumerate(vals, 1):
            v = str(v).replace("\n", " ").strip()
            # a value that is already a loc key (mixed prefixes) is referenced, not copied as text
            TEXT_KEYS[f"{prefix}{n}"] = f"{{ {v} }}" if v in FTL_KEYS else v
        item["type"] = "localizedDataset"
        item["values"] = CommentedMap([("prefix", prefix), ("count", len(vals))])
        stats["dataset of plain names -> localizedDataset (generated loc keys)"] += 1
        return
    item["type"] = "localizedDataset"
    item["values"] = CommentedMap([("prefix", ms[0].group(1)), ("count", len(ms))])
    stats["dataset -> localizedDataset (RandomMetadata segments)"] += 1


def convert_kind_fields(item: CommentedMap, kind, where: str) -> None:
    here = f"{where} {item.get('id')}"
    for node in walk_maps(item):
        if node.get("type") == "Sericulture" and "minHungerThreshold" not in node:
            node["minHungerThreshold"] = "Peckish"  # required in Wizden; Peckish is what its arachnids use
            stats["Sericulture minHungerThreshold added (Peckish)"] += 1
    if kind == "dataset":
        convert_loc_dataset(item, here)
    if kind == "messagePack":  # #Cythisiax Added - only packs an Advertise reads (see convert_advert_pack)
        convert_advert_pack(item, here)
    if kind in LOC_FIELDS:
        convert_loc_text(item, kind, here)
    if kind != "entity" and OVERLAY_EXTRA:
        # icons of materials, stacks, recipes... on a Wizden RSI, naming a state only the fork's copy has
        for node in walk_maps(item):
            if "sprite" in node and node.get("state") is not None:
                rel = _rsi_rel(node["sprite"])
                if str(node["state"]) in OVERLAY_EXTRA.get(rel, ()):
                    node["sprite"] = OVERLAY_REL + rel
                    stats["overlay: icon -> fork-state overlay RSI"] += 1
    if kind == "reagent" and isinstance(item.get("metabolisms"), dict):
        convert_metabolism_stages(item, here)
    if kind == "department":
        # Wizden requires name and description; EE derived them from the id. The fork's FTL uses the same keys.
        pid = item.get("id")
        for field, key in (("name", f"department-{pid}"), ("description", f"department-{pid}-description")):
            if field not in item:
                item[field] = key
                stats[f"department {field} added (department-<id> loc key)"] += 1
    elif kind == "explosion" and isinstance(item.get("damagePerIntensity"), dict):
        # A 0 entry adds no damage, but Wizden's explosion tolerance divides a flat armor reduction by it.
        types = item["damagePerIntensity"].get("types")
        for t in [t for t, v in (types.items() if isinstance(types, dict) else ()) if str(v).strip() in ("0", "0.0")]:
            del types[t]
            note("explosion", here, f"dropped `{t}: 0` from damagePerIntensity (divides by zero in Wizden)")
            stats["explosion zero damage entry dropped"] += 1
    elif kind == "marking" and item.get("bodyPart") == "Face":
        item["bodyPart"] = "Head"  # Wizden has no Face layer; face paint sits on the head
        stats["marking bodyPart Face -> Head"] += 1
    elif kind == "species" and item.get("naming") in NAMING:
        old = item["naming"]
        item["naming"] = NAMING[old]
        note("species naming", here, f"`{old}` -> `{item['naming']}` (Wizden has no `{old}`)")
        stats["species naming -> Wizden format"] += 1
    elif kind == "inventoryTemplate" and isinstance(item.get("slots"), list):
        slots = item["slots"]
        for n in range(len(slots) - 1, -1, -1):
            flags = slots[n].get("slotFlags") if isinstance(slots[n], dict) else None
            parts = [f.strip() for f in str(flags).split("|")] if flags else []
            if parts and all(f in EE_SLOT_FLAGS for f in parts):
                note("inventoryTemplate", here, f"dropped slot `{slots[n].get('name')}` ({flags}: no Wizden slot flag)")
                del slots[n]
                stats["inventory slot with EE-only flag dropped"] += 1
    elif kind == "vendingMachineInventory" and "categories" not in item and "startingInventory" in item:
        # Wizden groups stock into categories; one "All" category keeps the fork's list as it was.
        stock = item["startingInventory"]
        first = next(iter(stock), None) if isinstance(stock, dict) else None
        cat = CommentedMap([("name", "vending-machine-category-all")])
        cat["icon"] = CommentedMap([("entity", first)])
        cat.fa.set_block_style()
        for field in ("startingInventory", "emaggedInventory", "contrabandInventory"):
            if field in item:
                cat["emaggedInventory" if field == "contrabandInventory" else field] = item.pop(field)
        item["categories"] = CommentedSeq([cat])
        stats["vendingMachineInventory -> one category"] += 1


# EE-only components with no Wizden counterpart: stripped, and every strip goes to stripped.md, the worklist
# for native rewrites (PLAN.md section 2). Value: why it is not mapped.
STRIP_COMPONENTS = {
    "CPRTraining": "EE CPR; Wizden has no CPR",
    "Carriable": "EE fireman carry; Wizden has no carrying",
    "EmbedPassiveDamage": "EE damage from an embedded projectile over time; Wizden's PassiveDamage acts on its own entity",
    "IgniteFromGasImmunity": "EE fire-suit ignition immunity; no Wizden field",
    "ExtendDescription": "EE trait examine text",
    "WieldDelay": "EE delay before a wielded gun can fire",
    # #Cythisiax Added - EE/SS14 leftovers with no Fallout gameplay and no Wizden home
    "PlantHolderVisuals": "empty EE client marker; Wizden's PlantVisuals draws trays",
    "PottedPlantHide": "EE rustle sound only; the entity's SecretStash does the hiding",
    "NanoChatCard": "DeltaV PDA messaging card",
    "Repulse": "blood-cult airlock knockback",
    "RepulseOnTouch": "blood-cult airlock knockback",
    "RunedDoor": "blood-cult door marker",
    "Pylon": "blood-cult pylon",
    "TimedFactory": "blood-cult forge",
    "MachinePart": "station machine stock-part tiers; Wizden machines take plain parts",
    "ReverseEngineering": "Nyanotrasen reverse engineering; recipes are moving to the Research system",
    "GeneralConstructs": "EE construction speed modifier",
    "MailTeleporter": "EE mail system; Wizden has none",
    "PowerCellVisuals": "EE cell charge sprite; Wizden uses BatteryVisuals with different layers",
    "SmoothEdge": "EE edge smoothing; Wizden folded it into IconSmooth EdgeSpriteSmoothing (needs a state per entity)",
    "BlockNetworkConfigurator": "EE network-configurator block",
    "InteractionVerbs": "EE interaction verbs (hug, pet...); Wizden has no system for them",
    "Clumsy": "EE clumsy component; Wizden made clumsiness a status effect",
}
# EE heavy-attack tuning on MeleeWeapon; Wizden's heavy attack has no such fields.
EE_MELEE_FIELDS = ("heavyDamageBaseModifier", "heavyRateModifier", "heavyStaminaCost", "maxTargets", "heavyRangeModifier", "heavyPartDamageMultiplier")
STRIP_LOG = REPO / "docs" / "f14-port" / "stripped.md"
STRIPPED: set[tuple[str, str, str, str]] = set()   # (component, file, entity, data)


def strip_data(comp: CommentedMap) -> str:
    items = [f"{k}: {simple(v)}" for k, v in comp.items() if k != "type"]
    text = "; ".join(items)
    return (text[:160] + "...") if len(text) > 160 else text


def write_strip_log() -> None:
    """Merge this run's strips into stripped.md: rows already there stay."""
    rows = set(STRIPPED)
    if STRIP_LOG.exists():
        for line in STRIP_LOG.read_text(encoding="utf-8").splitlines():
            cells = [c.strip() for c in line.strip().strip("|").split("|")]
            if line.startswith("| `") and len(cells) == 4:
                rows.add((cells[0].strip("`"), cells[1].strip("`"), cells[2].strip("`"), cells[3]))
    out = ["# Stripped EE components", "",
           "Written by `Tools/f14port/convert.py`. EE-only components with no Wizden counterpart are removed from prototypes",
           "and listed here, so nothing goes silently: this is the worklist for native rewrites.", ""]
    for comp in sorted({r[0] for r in rows}):
        out += [f"## {comp}", "", f"Why: {STRIP_COMPONENTS.get(comp, '')}", "", "| component | file | entity | data |", "|---|---|---|---|"]
        out += [f"| `{c}` | `{f}` | `{e}` | {d.replace('|', '/')} |" for c, f, e, d in sorted(r for r in rows if r[0] == comp)]
        out.append("")
    STRIP_LOG.write_text("\n".join(out), encoding="utf-8", newline="\n")


def convert_ee_replaced(item: CommentedMap, index: EntityIndex, slices: "CompDataIndex | None", where: str) -> None:
    comps = item.get("components")
    if not isinstance(comps, list):
        return
    ent = item.get("id")
    here = f"{where} {ent}"
    i = 0
    while i < len(comps):
        comp = comps[i]
        ctype = comp.get("type") if isinstance(comp, dict) else None
        if ctype in STRIP_COMPONENTS:
            STRIPPED.add((ctype, where, str(ent), strip_data(comp)))
            del comps[i]
            stats[f"{ctype} stripped (stripped.md)"] += 1
            continue
        if ctype == "MeleeWeapon" and any(k in comp for k in EE_MELEE_FIELDS):
            drop_keys(comp, EE_MELEE_FIELDS, "MeleeWeapon", here)
            stats["MeleeWeapon EE heavy-attack fields dropped"] += 1
        elif ctype == "Sprite" and "size" in comp:
            drop_keys(comp, ("size",), "Sprite", here)  # neither EE nor Wizden reads Sprite.size: dead data
            stats["Sprite size dropped"] += 1
        if ctype == "StaticPrice" and STACK_INDEX and STACK_INDEX.has(str(ent)):
            # Wizden prices stacks per unit with StackPrice; a StaticPrice on a stack fails its cargo test.
            price = comp.get("price")
            if str(price).strip() not in ("0", "0.0", "None"):
                comps[i] = CommentedMap([("type", "StackPrice"), ("price", price)])
                stats["stack: StaticPrice -> StackPrice"] += 1
            else:
                del comps[i]
                stats["stack: zero StaticPrice dropped"] += 1
                continue
        if ctype == "Sprite" and isinstance(comp.get("layers"), list):
            layers = comp["layers"]
            for n in range(len(layers) - 1, -1, -1):
                lay = layers[n]
                maps = lay.get("map") if isinstance(lay, dict) else None
                if isinstance(maps, list) and any(str(m).startswith("enum.EdgeLayer.") for m in maps):
                    # EE edge smoothing; Wizden has no EdgeLayer and an unknown enum breaks client startup.
                    note("Sprite", here, f"dropped edge layer `{lay.get('state')}` (EE enum.EdgeLayer)")
                    del layers[n]
                    stats["Sprite EE EdgeLayer layer dropped"] += 1
                # #Cythisiax Added - EE humanoid layers Wizden's HumanoidVisualLayers lacks (Face, Wings); an unknown
                # enum breaks the client's sprite preload. Only a bare map-only layer is dropped.
                elif (isinstance(maps, list) and len(lay) == 1
                      and all(str(m) in ("enum.HumanoidVisualLayers.Face", "enum.HumanoidVisualLayers.Wings") for m in maps)):
                    note("Sprite", here, f"dropped humanoid layer {maps[0]} (not in Wizden's HumanoidVisualLayers)")
                    del layers[n]
                    stats["Sprite EE humanoid layer (Face/Wings) dropped"] += 1
        # #Cythisiax Fixed - also before the ToggleableLightVisuals rename, so one run is enough (idempotence)
        if ctype in ("ToggleableVisuals", "ToggleableLightVisuals") and "spriteLayer" not in comp and not (TOGGLE_INDEX and TOGGLE_INDEX.field(str(ent), "spriteLayer")):
            comp.insert(1, "spriteLayer", "light")  # EE ToggleableLightVisuals defaulted to "light"; Wizden requires it
            stats["ToggleableVisuals spriteLayer light added (EE default)"] += 1
        elif ctype == "GenericVisualizer" and isinstance(comp.get("visuals"), dict):
            for key in [k for k in comp["visuals"] if str(k).split(".")[1:2] and str(k).split(".")[1] in EE_ONLY_VISUAL_ENUMS]:
                note("GenericVisualizer", here, f"dropped `{key}` (EE appearance key nothing sets on Wizden)")
                del comp["visuals"][key]
                stats["GenericVisualizer EE-only enum key dropped"] += 1
            if not comp["visuals"]:
                del comps[i]
                continue
        if ctype == "Blueprint" and "recipes" in comp and "providedRecipes" not in comp:
            # Wizden renamed the field; the old one leaves the required providedRecipes unset.
            pos = list(comp.keys()).index("recipes")
            comp.insert(pos, "providedRecipes", comp.pop("recipes"))
            stats["Blueprint recipes -> providedRecipes"] += 1
        elif ctype == "ItemBorgModule" and "items" in comp and "hands" not in comp:
            # Wizden: each module item is a hand entry.
            hands = CommentedSeq(CommentedMap([("item", it)]) for it in comp.pop("items") or [])
            comp["hands"] = hands
            stats["ItemBorgModule items -> hands"] += 1
        elif ctype == "MachineBoard":
            for field in ("tagRequirements", "componentRequirements"):
                reqs = comp.get(field)
                for info in (reqs.values() if isinstance(reqs, dict) else ()):
                    if isinstance(info, dict) and any(k[:1].isupper() for k in info):
                        for k in [k for k in info if k[:1].isupper()]:
                            info.insert(list(info.keys()).index(k), k[:1].lower() + k[1:], info.pop(k))
                        stats["MachineBoard part info keys -> camelCase"] += 1
        elif ctype == "DamageOtherOnHit" and "damage" not in comp and not (DOH_INDEX and DOH_INDEX.field(str(ent), "damage")):
            # EE fell back to the melee damage; Wizden requires its own.
            melee = MELEE_INDEX.field(str(ent), "damage") if MELEE_INDEX else None
            if melee:
                comp["damage"] = to_yaml(melee)
                stats["DamageOtherOnHit damage copied from MeleeWeapon"] += 1
            else:
                note("DamageOtherOnHit", here, "dropped: no damage and no melee damage to copy")
                del comps[i]
                stats["DamageOtherOnHit without damage dropped"] += 1
                continue
        # #Cythisiax Added - the fork's NightVision is a switchable goggle overlay; Wizden's NightVision is another
        # component with the same name, so the fork's moves to the ported SwitchableNightVision (_ft14/Overlays/Switchable)
        if ctype == "NightVision" and set(comp) & {"isEquipment", "toggleAction", "pulseTime", "activateSound",
                                                     "deactivateSound", "isActive", "color", "tint", "strength", "noise"}:
            comp["type"] = "SwitchableNightVision"
            if comp.get("toggleAction") == "ToggleNightVision":
                comp["toggleAction"] = "ToggleSwitchableNightVision"
            stats["NightVision (switchable goggles) -> SwitchableNightVision"] += 1
        if ctype == "StepTriggerImmune":
            # Wizden: ProtectedFromStepTriggers. It only stops preventable triggers (shards, traps), not every step trigger.
            comps[i] = CommentedMap([("type", "ProtectedFromStepTriggers")])
            stats["StepTriggerImmune -> ProtectedFromStepTriggers"] += 1
        elif ctype == "DamageUserOnTrigger":
            # Wizden: DamageOnTrigger aimed at the user; nubody has no body-part targeting, so targetPart goes.
            new = CommentedMap([("type", "DamageOnTrigger"), ("targetUser", True)])
            for k in ("damage", "ignoreResistances"):
                if k in comp:
                    new[k] = comp[k]
            comps[i] = new
            stats["DamageUserOnTrigger -> DamageOnTrigger targetUser"] += 1
        elif ctype == "LayingDown":
            # Wizden: Crawler lets a downed entity crawl; EE's speed and timing fields have no direct match.
            comps[i] = CommentedMap([("type", "Crawler")])
            if len(comp) > 1:
                note("LayingDown", here, f"fields dropped: {strip_data(comp)}")
            stats["LayingDown -> Crawler"] += 1
        elif ctype == "GloveHeatResistance":
            # Wizden #30244: hot-object protection is DamageOnInteractProtection; it gave every heat-proof glove Heat: 5.
            heat = 5 if float(str(comp.get("heatResistance", 323))) > 0 else 0
            comps[i] = CommentedMap([("type", "DamageOnInteractProtection"),
                                     ("damageProtection", CommentedMap([("flatReductions", CommentedMap([("Heat", heat)]))]))])
            stats["GloveHeatResistance -> DamageOnInteractProtection"] += 1
        elif ctype == "ActivatableUIRequiresLock":
            # Wizden renamed it UIRequiresLock; EE locked the entity's own ActivatableUI, so name that key
            new = CommentedMap([("type", "UIRequiresLock")])
            key = next((c.get("key") for c in comps if isinstance(c, dict) and c.get("type") == "ActivatableUI" and c.get("key")), None)
            if key is not None:
                new["userInterfaceKeys"] = [key]
            if "requireLocked" in comp:
                new["requireLocked"] = comp["requireLocked"]
            comps[i] = new
            stats["ActivatableUIRequiresLock -> UIRequiresLock"] += 1
        elif ctype == "StaminaDamageResistance":
            new = CommentedMap([("type", "StaminaResistance")])
            if "coefficient" in comp:
                new["damageCoefficient"] = comp["coefficient"]
            comps[i] = new
            stats["StaminaDamageResistance -> StaminaResistance"] += 1
        elif ctype == "Butcherable" and SPIKE_MARK in spike_comment(comp):
            pass  # already converted: a Wizden kitchen-spike Butcherable
        elif ctype == "Butcherable" and str(comp.get("butcheringType", "Knife")) == "Knife":
            # EE's default butchering type was Knife; Wizden butchers by knife through ToolRefinable.
            new = CommentedMap([("type", "ToolRefinable")])
            if "spawned" in comp:
                new["refineResult"] = comp["spawned"]
            if "butcherDelay" in comp:
                new["refineTime"] = seconds_to_span(comp["butcherDelay"])
            comps[i] = new
            if ent and not index.has_comp(ent, "ToolRefinable"):
                add_parent(item, BUTCHER_MIXIN)
            stats["Butcherable (knife) -> ToolRefinable"] += 1
        elif ctype == "Butcherable" and "butcheringType" in comp:
            del comp["butcheringType"]  # Wizden's Butcherable is the kitchen spike only
            comp.yaml_add_eol_comment(f"# {SPIKE_MARK}", "type")  # so a re-run does not read it as EE's knife default
            stats["Butcherable spike: butcheringType dropped"] += 1
        elif ctype == "SliceableFood":
            slice_id = comp.get("slice") or (slices.field(ent, "slice") if slices and ent else None)
            count = comp.get("count") or (slices.field(ent, "count") if slices and ent else None) or 5
            if not slice_id:
                note("SliceableFood", here, "no slice anywhere in its parents; dropped")
                del comps[i]
                stats["SliceableFood without slice dropped"] += 1
                continue
            new = CommentedMap([("type", "ToolRefinable"),
                                ("refineResult", CommentedSeq([CommentedMap([("id", slice_id), ("amount", int(str(count)))])]))])
            if "sliceTime" in comp:
                new["refineTime"] = seconds_to_span(comp["sliceTime"])
            comps[i] = new
            if ent and not index.has_comp(ent, "ToolRefinableSolution"):
                add_parent(item, SLICE_MIXIN)
            stats["SliceableFood -> ToolRefinable"] += 1
        elif ctype == "Sharp":
            # Wizden: a blade is a Tool with the Slicing quality; that is what ToolRefinable butchering asks for.
            if "butcherDelayModifier" in comp:
                note("Sharp", here, f"butcherDelayModifier {comp['butcherDelayModifier']} dropped (no Wizden field)")
            own_tool = next((c for c in comps if isinstance(c, dict) and c.get("type") == "Tool"), None)
            if own_tool is not None:
                q = own_tool.get("qualities")
                if q is None:
                    own_tool["qualities"] = CommentedSeq(["Slicing"])
                elif "Slicing" not in q:
                    q.append("Slicing")
                del comps[i]
                stats["Sharp -> Tool Slicing (merged)"] += 1
                continue
            if ent and index.has_comp(ent, "Tool"):
                note("Sharp", here, "inherits a Tool: Sharp dropped, check the parent has Slicing")
                del comps[i]
                stats["Sharp dropped (inherited Tool)"] += 1
                continue
            comps[i] = CommentedMap([("type", "Tool"), ("qualities", CommentedSeq(["Slicing"]))])
            stats["Sharp -> Tool Slicing"] += 1
        i += 1

# ---------------------------------------------------------------------------
# Component rules
# ---------------------------------------------------------------------------


def spawn_entry_amount(entry: CommentedMap):
    """EE EntitySpawnEntry amount: Next(amount, maxAmount), max exclusive."""
    amount = int(entry.get("amount", 1))
    max_amount = int(entry.get("maxAmount", 1))
    if max_amount <= amount:
        return amount if amount != 1 else None
    top = max_amount - 1
    if top <= amount:
        return amount if amount != 1 else None
    return tagged("RangeNumberSelector", [("range", f"{amount}, {top}")])


def spawn_entry_to_selector(entry: CommentedMap, grouped: bool) -> CommentedMap:
    ent_id = entry.get("id")
    if ent_id is None or ent_id in EMPTY_SLOT_IDS:
        sel = tagged("NoneSelector", [])
    else:
        sel = CommentedMap([("id", ent_id)])
        amount = spawn_entry_amount(entry)
        if amount is not None:
            sel["amount"] = amount
    prob = entry.get("prob")
    if prob is not None and float(prob) != 1.0:
        # Inside an orGroup the probability is a weight, outside it a chance.
        sel["weight" if grouped else "prob"] = prob
    elif grouped and prob is None:
        pass  # default weight 1 == default prob 1
    return sel


def fill_container(ent: str | None, index: EntityIndex) -> str:
    """Container an EE StorageFill filled: a closet's entity_storage, else a bag's storagebase."""
    if ent and not index.has_comp(ent, "Storage") and (
            index.has_comp(ent, "EntityStorage") or index.child_has_comp(ent, "EntityStorage")):
        return ENTITY_STORAGE_CONTAINER
    return STORAGE_CONTAINER


def convert_storage_fill(comp: CommentedMap, ent: str | None, index: EntityIndex, where: str) -> CommentedMap:
    contents = comp.get("contents") or []
    ungrouped: list = []
    groups: dict[str, list] = {}
    for entry in contents:
        group = entry.get("orGroup")
        if group is None:
            ungrouped.append(spawn_entry_to_selector(entry, grouped=False))
        else:
            groups.setdefault(str(group), []).append(spawn_entry_to_selector(entry, grouped=True))
    children = CommentedSeq(ungrouped)
    for name, members in groups.items():
        children.append(tagged("GroupSelector", [("children", CommentedSeq(members))]))
    container = fill_container(ent, index)
    out = CommentedMap([("type", "EntityTableContainerFill")])
    # #Cythisiax Added - EE's StorageFill inserted biggest items first; Wizden does that only with sort: true
    if container == STORAGE_CONTAINER:
        out["sort"] = True
    out["containers"] = CommentedMap([(container, tagged("AllSelector", [("children", children)]))])
    if comp.get("fillOnMapInit") is False:
        note("StorageFill", where, "`fillOnMapInit: false` has no Wizden field; it now fills on map init")
    if ent is None:
        note("StorageFill", where, "no entity id; assumed storage container `storagebase`")
    stats["StorageFill -> EntityTableContainerFill"] += 1
    return out


FOOD_DROP = {"eatMessage", "requiredStomachs", "popupOnEat"}
DRINK_DROP = {"examinable"}


def convert_food(comp: CommentedMap, where: str, drink: bool) -> CommentedMap:
    out = CommentedMap([("type", "Edible")])
    if drink:
        out["edible"] = "Drink"
        out["solution"] = comp.get("solution", "drink")
        out["destroyOnEmpty"] = False
        out["utensil"] = "None"
    for k, v in comp.items():
        if k == "type" or (drink and k == "solution"):
            continue
        if k in (FOOD_DROP | DRINK_DROP):
            note("Food/Drink", where, f"dropped `{k}: {v}` (no Wizden field)")
            continue
        if k == "ignoreEmpty":
            note("Food/Drink", where, f"dropped `ignoreEmpty: {v}` (Wizden drinks never auto-destroy)")
            continue
        if k == "sound":
            out["useSound"] = v
            continue
        out[k] = v
    stats["Drink -> Edible" if drink else "Food -> Edible"] += 1
    return out


def convert_timer_trigger(comp: CommentedMap, where: str) -> list[CommentedMap]:
    timer = CommentedMap([("type", "TimerTrigger")])
    for k, v in comp.items():
        if k == "type":
            continue
        if k in ("useVerbInstead", "startOnStick", "allowToggleStartOnStick"):
            note("OnUseTimerTrigger", where, f"dropped `{k}: {v}` (no Wizden field)")
            continue
        timer[k] = v
    stats["OnUseTimerTrigger -> TriggerOnUse + TimerTrigger"] += 1
    return [CommentedMap([("type", "TriggerOnUse")]), timer]


# Prototype kinds Wizden merged into another kind.
KIND_RENAMES = {"factionIcon": "statusIcon"}

SIMPLE_RENAMES = {
    "MZInteriorLevel": "CMUZLevelInterior",  # #Cythisiax Added - fork MultiZ interior marker onto the CMU z-levels port
    "ToggleableLightVisuals": "ToggleableVisuals",
    "ProjectileBatteryAmmoProvider": "BatteryAmmoProvider",
    "FrenchieAccent": "FrenchAccent",  # EE's French accent; Wizden ships one
    # #Cythisiax Added - EE's self-weld healing for IPCs and C-27s: Wizden's Repairable (welder, self-repair allowed)
    "WeldingHealable": "Repairable",
    "MZPhysics": "CMUZPhysics",  # #Cythisiax Added - the fork's _MultiZ is replaced by CMU's current z-levels (_ft14/ZLevels)
    # #Cythisiax Added - EE's device-network names; Wizden dropped the Connection suffix (range is a float there)
    "WirelessNetworkConnection": "WirelessNetwork",
    "WiredNetworkConnection": "WiredNetwork",
    # #Cythisiax Added - Wizden hitscans are entities fired by the plain BatteryAmmoProvider (see hitscan_to_entity)
    "HitscanBatteryAmmoProvider": "BatteryAmmoProvider",
    "WelderRefinable": "ToolRefinable",  # #Cythisiax Added - same fields; Wizden reads refineTime seconds as a TimeSpan
}


# Surgery is not ported: these EE/Shitmed components are removed from every entity.
SURGERY_COMPONENTS = set("""
Anesthesia AnesthesiaOnBuckle BleedersClamped BodyPartReattached BodyPartSawed BoneGel BoneSaw
BoneSetter Cautery Drill Hemostat IncisionOpen InternalBleedersClamped OperatingTable
OrganReattached PartsRemoved Retractor RibcageOpen RibcageSawed Sanitized Scalpel SkinRetracted
Surgery SurgeryCleansDirt SurgeryContaminable SurgeryCrossContamination SurgeryDirtiness
SurgerySelfDirty SurgerySpeedModifier SurgeryStep SurgeryStepDirtiness SurgeryTarget SurgeryTool
Targeting Tending Tweezers
""".split())


def strip_surgery(comps: list, where: str) -> None:
    gone = [c.get("type") for c in comps if isinstance(c, dict) and c.get("type") in SURGERY_COMPONENTS]
    if not gone:
        return
    comps[:] = [c for c in comps if not (isinstance(c, dict) and c.get("type") in SURGERY_COMPONENTS)]
    for name in gone:
        stats[f"surgery: removed {name}"] += 1
    note("Surgery", where, "removed " + ", ".join(gone))


RE_COMPONENT_HEAD = re.compile(r"^( *)- type: (\w+)[ \t]*(#.*)?$")


def text_strip_surgery(text: str, where: str) -> str:
    """Remove surgery components line by line, keeping every other byte (comments too)."""
    lines = text.splitlines(keepends=True)
    out, i, removed = [], 0, []
    while i < len(lines):
        m = RE_COMPONENT_HEAD.match(lines[i].rstrip("\r\n"))
        if m and m.group(2) in SURGERY_COMPONENTS:
            indent = len(m.group(1))
            removed.append(m.group(2))
            i += 1
            # the component's own fields sit deeper than its `- type:` dash
            while i < len(lines):
                body = lines[i].rstrip("\r\n")
                if body.strip() and len(body) - len(body.lstrip(" ")) <= indent:
                    break
                if not body.strip():
                    nxt = next((l for l in lines[i:] if l.strip()), "")
                    if len(nxt) - len(nxt.lstrip(" ")) <= indent:
                        break
                i += 1
            continue
        out.append(lines[i])
        i += 1
    for name in removed:
        stats[f"surgery: removed {name}"] += 1
    if removed:
        note("Surgery", where, "removed " + ", ".join(removed))
    return "".join(out)


def convert_hypospray(comp: CommentedMap, where: str) -> CommentedMap:
    """EE Hypospray -> Wizden Injector in a hypospray mode (Wizden merged hyposprays into injectors)."""
    inject_only = bool(comp.get("injectOnly", False))
    mode = "HyposprayInjectMode" if inject_only else "HyposprayDynamicMode"
    out = CommentedMap([("type", "Injector")])
    if "solutionName" in comp:
        out["solutionName"] = comp["solutionName"]
    if "transferAmount" in comp:
        out["currentTransferAmount"] = comp["transferAmount"]
    out["activeModeProtoId"] = mode
    modes = CommentedSeq([mode])
    out["allowedModes"] = modes
    for k in comp:
        if k not in ("type", "solutionName", "transferAmount", "injectOnly"):
            note("Hypospray", where, f"dropped `{k}: {comp[k]}` (Wizden injector modes set timing and targets)")
    stats["Hypospray -> Injector (hypospray mode)"] += 1
    return out


# #Cythisiax Added - EE Udder (milk on a timer, hunger-gated) -> Wizden SolutionProducer on the mob's own udder Solution
# plus SatiationProduction, the same mapping Wizden used for its cow/goat/sheep in commit 6dc1aae3f25
def convert_udder(comp: CommentedMap, comps: list, where: str) -> list[CommentedMap] | None:
    solution = str(comp.get("solutionName", "udder"))
    if not any(isinstance(c, dict) and c.get("type") == "Solution" and c.get("id") == solution for c in comps):
        note("Udder", where, f"no inline Solution `{solution}` on the entity (a SolutionContainerManager udder is not converted)")
        return None
    if any(isinstance(c, dict) and c.get("type") in ("SatiationProduction", "SolutionProducer") for c in comps):
        note("Udder", where, "entity already has a production component; left as is")
        return None
    sat = CommentedMap([("type", "SatiationProduction")])
    if "growthDelay" in comp:
        sat["delay"] = comp["growthDelay"]
    sat["satiationUsage"] = comp.get("hungerUsage", 10)
    sat["minimumSatiationThreshold"] = comp.get("minHungerThreshold", "Okay")  # EE skipped milking below Okay
    gen = CommentedMap([("ReagentId", comp.get("reagentId", "Milk")), ("Quantity", comp.get("quantityPerUpdate", 25))])
    prod = CommentedMap([("type", "SolutionProducer"), ("generated", CommentedMap([("reagents", CommentedSeq([gen]))]))])
    stats["Udder -> SatiationProduction + SolutionProducer"] += 1
    return [sat, prod]


# #Cythisiax Added - EE EggLayer (timed egg with a hunger cost, plus a manual action) -> Wizden's chicken.yml pattern
# from commit 6dc1aae3f25: EntityProducer + EntityProducerAction + SatiationProduction + ActionGrant
def convert_egg_layer(comp: CommentedMap, comps: list, where: str) -> list[CommentedMap] | None:
    spawn = comp.get("eggSpawn")
    if not (isinstance(spawn, list) and len(spawn) == 1 and isinstance(spawn[0], dict) and "id" in spawn[0]):
        note("EggLayer", where, "eggSpawn is not a single entry; left as is")
        return None
    taken = {c.get("type") for c in comps if isinstance(c, dict)}
    if taken & {"EntityProducer", "EntityProducerAction", "SatiationProduction"}:
        note("EggLayer", where, "entity already has a production component; left as is")
        return None
    if "eggLaySound" in comp:
        note("EggLayer", where, f"dropped `eggLaySound: {comp['eggLaySound']}` (Wizden's producer has no sound field)")
    hunger = comp.get("hungerUsage", 60)
    action = str(comp.get("eggLayAction", "ActionAnimalLayEgg"))
    new = [
        CommentedMap([("type", "EntityProducerAction"), ("insufficientSatiationPopup", "action-popup-lay-egg-too-hungry"),
                      ("userPopup", "action-popup-lay-egg-user"), ("othersPopup", "action-popup-lay-egg-others")]),
        CommentedMap([("type", "SatiationProduction"), ("delay", comp.get("eggLayCooldownMin", 60)),
                      ("delayMax", comp.get("eggLayCooldownMax", 120)), ("satiationUsage", hunger),
                      ("minimumSatiation", hunger), ("automaticForPlayers", False)]),
        CommentedMap([("type", "EntityProducer"), ("table", CommentedMap([("id", spawn[0]["id"])]))]),
    ]
    grant = next((c for c in comps if isinstance(c, dict) and c.get("type") == "ActionGrant"), None)
    if grant is None:
        new.append(CommentedMap([("type", "ActionGrant"), ("actions", CommentedSeq([action]))]))
    elif action not in grant.get("actions", []):
        grant["actions"].append(action)  # one ActionGrant per entity: add to the existing one
    stats["EggLayer -> EntityProducer + EntityProducerAction + SatiationProduction"] += 1
    return new


# #Cythisiax Added - EE Advertise (timed ad from a message pack) -> Wizden Vocalizer + DatasetVocalizer; the pack itself
# becomes a localizedDataset in convert_advert_pack. Wait times are seconds in both.
def convert_advertise(comp: CommentedMap, comps: list, where: str) -> list[CommentedMap] | None:
    pack = comp.get("pack")
    if not pack:
        note("Advertise", where, "no pack; left as is")
        return None
    if any(isinstance(c, dict) and c.get("type") == "DatasetVocalizer" for c in comps):
        note("Advertise", where, "entity already has a DatasetVocalizer; left as is")
        return None
    if "prewarm" in comp:
        note("Advertise", where, f"dropped `prewarm: {comp['prewarm']}` (Wizden's vocalizer has no first-delay option)")
    intervals = [("minVocalizeInterval", comp.get("minimumWait", 480)), ("maxVocalizeInterval", comp.get("maximumWait", 600))]
    voc = next((c for c in comps if isinstance(c, dict) and c.get("type") == "Vocalizer"), None)
    new: list[CommentedMap] = []
    if voc is None:
        new.append(CommentedMap([("type", "Vocalizer"), *intervals]))
    else:
        for key, val in intervals:
            voc.setdefault(key, val)
    new.append(CommentedMap([("type", "DatasetVocalizer"), ("dataset", str(pack))]))
    stats["Advertise -> Vocalizer + DatasetVocalizer"] += 1
    return new


# #Cythisiax Added - packs read by Advertise (EE messagePack) -> Wizden localizedDataset, which DatasetVocalizer reads
ADVERT_PACK_USERS: set[str] = set()


def advert_pack_users(roots: list[Path]) -> set[str]:
    out: set[str] = set()
    for root in roots:
        for path in ready.walk_files(root, ".yml"):
            text = ready.read_text(path)
            if "type: Advertise" not in text:
                continue
            try:
                doc = make_yaml(False).load(text)
            except Exception:  # noqa: BLE001 - an unreadable file cannot name a pack
                continue
            for node in walk_maps(doc):
                if node.get("type") == "Advertise" and node.get("pack"):
                    out.add(str(node["pack"]))
    return out


def convert_advert_pack(item: CommentedMap, here: str) -> None:
    msgs = item.get("messages")
    if item.get("id") not in ADVERT_PACK_USERS or not isinstance(msgs, list) or not msgs:
        return
    ms = [re.match(r"^(.*?)(\d+)$", str(v)) for v in msgs]
    if all(ms) and len({m.group(1) for m in ms}) == 1 and [int(m.group(2)) for m in ms] == list(range(1, len(ms) + 1)):
        prefix = ms[0].group(1)  # message keys already count 1..n under one prefix
    else:
        # plain sentences: each becomes a generated loc key, as convert_loc_dataset does for plain names
        slug = re.sub(r"[^a-z0-9]+", "-", str(item.get("id")).lower()).strip("-")
        prefix = f"f14-dataset-{slug}-"
        for n, v in enumerate(msgs, 1):
            v = str(v).replace("\n", " ").strip()
            TEXT_KEYS[f"{prefix}{n}"] = f"{{ {v} }}" if v in FTL_KEYS else v
    del item["messages"]
    item["type"] = "localizedDataset"
    item["values"] = CommentedMap([("prefix", prefix), ("count", len(msgs))])
    stats["messagePack (Advertise pack) -> localizedDataset"] += 1


def convert_components(item: CommentedMap, index: EntityIndex, where: str, smooth: "SmoothIndex | None" = None, slices: "CompDataIndex | None" = None) -> None:
    comps = item.get("components")
    if not isinstance(comps, list):
        return
    convert_ee_replaced(item, index, slices, where)
    ent = item.get("id")
    strip_surgery(comps, f"{where} {ent}")
    convert_satiation(comps, ent, f"{where} {ent}")
    i = 0
    while i < len(comps):
        comp = comps[i]
        ctype = comp.get("type") if isinstance(comp, dict) else None
        new: list[CommentedMap] | None = None
        if ctype == "StorageFill":
            new = [convert_storage_fill(comp, ent, index, f"{where} {ent}")]
        # #Cythisiax Fixed - fills converted before fill_container knew about mixins point at storagebase on
        # closets: move them to entity_storage (idempotent; a bag's fill stays on storagebase)
        elif (ctype == "EntityTableContainerFill" and isinstance(comp.get("containers"), dict)
              and STORAGE_CONTAINER in comp["containers"] and ENTITY_STORAGE_CONTAINER not in comp["containers"]
              and fill_container(ent, index) == ENTITY_STORAGE_CONTAINER):
            rename_key(comp["containers"], STORAGE_CONTAINER, ENTITY_STORAGE_CONTAINER)
            stats["EntityTableContainerFill storagebase -> entity_storage (closet)"] += 1
        elif ctype == "Food":
            new = [convert_food(comp, f"{where} {ent}", drink=False)]
        elif ctype == "Drink":
            new = [convert_food(comp, f"{where} {ent}", drink=True)]
        elif ctype == "Hypospray":
            new = [convert_hypospray(comp, f"{where} {ent}")]
        elif ctype == "Udder":  # #Cythisiax Added - milk producer (see convert_udder)
            new = convert_udder(comp, comps, f"{where} {ent}")
        elif ctype == "EggLayer":  # #Cythisiax Added - egg producer (see convert_egg_layer)
            new = convert_egg_layer(comp, comps, f"{where} {ent}")
        elif ctype == "Advertise":  # #Cythisiax Added - timed ads (see convert_advertise)
            new = convert_advertise(comp, comps, f"{where} {ent}")
        elif ctype == "OnUseTimerTrigger":
            new = convert_timer_trigger(comp, f"{where} {ent}")
        elif ctype == "IconSmooth" and smooth is not None:
            convert_icon_smooth(comp, ent, smooth, f"{where} {ent}")
        elif ctype == "StealTarget" and isinstance(comp.get("stealGroup"), str):
            # Wizden takes a list of steal groups.
            seq = CommentedSeq([comp["stealGroup"]])
            comp["stealGroup"] = seq
            stats["StealTarget.stealGroup -> list"] += 1
        elif ctype in SIMPLE_RENAMES and any(isinstance(c, dict) and c.get("type") == SIMPLE_RENAMES[ctype]
                                             for c in comps):
            # #Cythisiax Added - the entity already has the Wizden component (robot pets had Repairable and
            # WeldingHealable): two of one component break prototype inheritance, so the EE one goes
            new = []
            stats[f"{ctype} dropped: {SIMPLE_RENAMES[ctype]} already present"] += 1
        elif ctype in SIMPLE_RENAMES:
            comp["type"] = SIMPLE_RENAMES[ctype]
            stats[f"{ctype} -> {SIMPLE_RENAMES[ctype]}"] += 1
        elif ctype == "Injector" and any(k in comp for k in INJECTOR_EE_FIELDS):  # #Cythisiax Added
            convert_ee_injector(comp, f"{where} {ent}")
        elif ctype == "Sprite" and "shader" in comp:  # #Cythisiax Added
            convert_sprite_shader(comp, f"{where} {ent}")
        if new is not None:
            comps[i:i + 1] = new
            i += len(new)
        else:
            i += 1
    # #Cythisiax Added - component lists nested in a component (PayloadTrigger, AddComponentSpecial, ...) hold the same
    # EE components; convert them the same way
    for comp in comps:
        if not isinstance(comp, dict):
            continue
        for key, sub in list(comp.items()):
            if key != "type" and isinstance(sub, list) and sub and all(isinstance(c, dict) and "type" in c for c in sub):
                holder = CommentedMap([("id", ent), ("components", sub)])
                convert_components(holder, index, where, smooth, slices)
                comp[key] = holder["components"]


# #Cythisiax Added - the fork's EE Injector (transferAmount / toggleState / injectOnly) -> Wizden's injector modes
INJECTOR_EE_FIELDS = ("transferAmount", "toggleState", "injectOnly", "minTransferAmount", "maxTransferAmount")


def convert_ee_injector(comp: dict, where: str) -> None:
    state = str(comp.get("toggleState", "draw")).lower()
    inject_only = str(comp.get("injectOnly", "false")).lower() == "true"
    for k in INJECTOR_EE_FIELDS:
        comp.pop(k, None)
    if "activeModeProtoId" not in comp:
        comp["activeModeProtoId"] = "SyringeInjectMode" if inject_only or state == "inject" else "SyringeDrawMode"
    if "allowedModes" not in comp:
        comp["allowedModes"] = CommentedSeq(["SyringeInjectMode"] if inject_only else ["SyringeDrawMode", "SyringeInjectMode"])
    note("Injector", where, "EE transfer fields -> Wizden syringe modes (Wizden's syringe transfer amounts)")
    stats["EE Injector -> syringe modes"] += 1


def convert_sprite_shader(comp: dict, where: str) -> None:
    """#Cythisiax Added - Wizden's Sprite has no top-level `shader`; it belongs on a layer."""
    shader = comp.pop("shader")
    layers = comp.get("layers")
    if isinstance(layers, list) and layers:
        for layer in layers:
            if isinstance(layer, dict) and "shader" not in layer:
                layer["shader"] = shader
    else:
        layer = CommentedMap()
        if "state" in comp:
            layer["state"] = comp.pop("state")
        layer["shader"] = shader
        comp["layers"] = CommentedSeq([layer])
    stats["Sprite shader -> layer shader"] += 1


# ---------------------------------------------------------------------------
# Hunger/Thirst -> Wizden Satiation
# ---------------------------------------------------------------------------

# EE threshold names -> Wizden SatiationValue keys.
SATIATION_KEYS = {"OverHydrated": "Overhydrated"}
SATIATION_BASE = {"Hunger": "NormalSatiationHunger", "Thirst": "NormalSatiationThirst"}
SATIATION_MODIFIERS = {"Hunger": "hungerThresholdDecayModifiers", "Thirst": "thirstThresholdDecayModifiers"}
# Fork-only damage fields: Wizden satiation has no starvation/dehydration damage.
SATIATION_DROPPED = {"starvationDamage", "dehydrationDamage", "recoveryDamage"}
# Satiation prototypes generated this run, written to SATIATION_OUT by main().
generated_satiations: dict[str, CommentedMap] = {}


def satiation_proto(kind: str, comp: CommentedMap, ent: str, where: str) -> str:
    """Returns the satiation prototype id for an EE Hunger/Thirst component, generating one if it is customised."""
    proto = CommentedMap()
    if "baseDecayRate" in comp:
        proto["baseChangeRate"] = -float(comp["baseDecayRate"])
    mods = comp.get(SATIATION_MODIFIERS[kind])
    if isinstance(mods, dict):
        proto["changeModifiers"] = CommentedMap((SATIATION_KEYS.get(k, k), v) for k, v in mods.items())
    if isinstance(comp.get("thresholds"), dict):
        proto["thresholds"] = CommentedMap((SATIATION_KEYS.get(k, k), v) for k, v in comp["thresholds"].items())
    for key in comp:
        if key == "type" or key in ("baseDecayRate", SATIATION_MODIFIERS[kind], "thresholds"):
            continue
        if key in SATIATION_DROPPED:
            note("Satiation", where, f"dropped {kind} `{key}` (Wizden satiation has no starvation/dehydration damage)")
        else:
            note("Satiation", where, f"dropped {kind} `{key}` (no Wizden equivalent)")
    if not proto:
        return SATIATION_BASE[kind]
    pid = f"F14{ent}{kind}"
    out = CommentedMap()
    out["type"] = "satiation"
    out["id"] = pid
    out["parent"] = SATIATION_BASE[kind]
    out.update(proto)
    generated_satiations[pid] = out
    return pid


SATIATION_OUT = "_ft14/Satiation/converted.yml"


def write_satiations(path: Path) -> None:
    """Merges this run's generated satiation prototypes into the output file (re-runs find nothing new)."""
    yaml = make_yaml(False)
    existing = CommentedSeq()
    if path.exists():
        existing = yaml.load(path.read_text(encoding="utf-8")) or CommentedSeq()
    have = {p["id"] for p in existing}
    for pid, proto in sorted(generated_satiations.items()):
        if pid not in have:
            existing.append(proto)
    path.parent.mkdir(parents=True, exist_ok=True)
    header = "# #Cythisiax Added - satiation prototypes generated by Tools/f14port/convert.py from fork Hunger/Thirst\n\n"
    path.write_text(header + dump(existing, False), encoding="utf-8", newline="\n")


def convert_satiation(comps: list, ent: str | None, where: str) -> None:
    found = {c["type"]: i for i, c in enumerate(comps) if isinstance(c, dict) and c.get("type") in ("Hunger", "Thirst")}
    if not found or ent is None:
        return
    sat = CommentedMap()
    sat["type"] = "Satiation"
    sats = CommentedMap()
    for kind in ("Hunger", "Thirst"):
        if kind in found:
            sats[kind] = CommentedMap([("prototype", satiation_proto(kind, comps[found[kind]], ent, where))])
            stats[f"{kind} -> Satiation"] += 1
    sat["satiations"] = sats
    first = min(found.values())
    for idx in sorted(found.values(), reverse=True):
        del comps[idx]
    comps.insert(first, sat)


# ---------------------------------------------------------------------------
# Tagged-node rules (effects, conditions, selectors, job requirements)
# ---------------------------------------------------------------------------


def convert_tagged(node: CommentedMap, ctx: dict, where: str) -> None:
    name = tag_of(node)
    if name is None:
        return
    if name in ("SatiateThirst", "SatiateHunger"):
        kind = "Thirst" if name == "SatiateThirst" else "Hunger"
        set_tag(node, "Satiate")
        items = list(node.items())
        node.clear()
        node["satiationType"] = kind
        node.update(items)
        stats[f"{name} -> Satiate"] += 1
    elif name == "PulseBehaviour" and ("minValue" in node or "maxValue" in node):
        # Neither EE nor Wizden has these fields: the fork's values never did anything, so dropping them keeps its behaviour.
        drop_keys(node, ("minValue", "maxValue"), name, where)
        stats["PulseBehaviour minValue/maxValue dropped"] += 1
    elif name == "CreateEntityReactionEffect":
        set_tag(node, "SpawnEntity")
        stats["CreateEntityReactionEffect -> SpawnEntity"] += 1
    elif name in ("FlammableReaction", "ExtinguishReaction"):  # #Cythisiax Added - Wizden entity effects
        set_tag(node, name.removesuffix("Reaction"))
        stats[f"{name} -> {name.removesuffix('Reaction')}"] += 1
    elif name == "TotalDamage":  # #Cythisiax Added - rebuilt in _ft14/EntityConditions
        set_tag(node, "TotalDamageCondition")
        stats["TotalDamage -> TotalDamageCondition"] += 1
    elif name == "ChemVomit":
        set_tag(node, "Vomit")
        stats["ChemVomit -> Vomit"] += 1
    elif name == "ModifyBleedAmount":
        set_tag(node, "ModifyBleed")
        stats["ModifyBleedAmount -> ModifyBleed"] += 1
    elif name == "MovespeedModifier":
        set_tag(node, "MovementSpeedModifier")
        if "statusLifetime" in node:
            note("MovespeedModifier", where, f"dropped `statusLifetime: {node['statusLifetime']}` (Wizden uses a status effect)")
            del node["statusLifetime"]
        stats["MovespeedModifier -> MovementSpeedModifier"] += 1
    elif name == "ReagentThreshold":
        set_tag(node, "ReagentCondition")
        if "reagent" not in node:
            if ctx.get("reagent"):
                node.insert(0, "reagent", ctx["reagent"])
            else:
                note("ReagentThreshold", where, "no reagent and not inside a reagent; needs a reagent id")
        stats["ReagentThreshold -> ReagentCondition"] += 1
    elif name == "OrganType":
        set_tag(node, "MetabolizerTypeCondition")
        should = node.pop("shouldHave", True)
        node["type"] = CommentedSeq([node["type"]]) if not isinstance(node.get("type"), list) else node["type"]
        node["type"].fa.set_flow_style()
        if should is False:
            node["inverted"] = True
        stats["OrganType -> MetabolizerTypeCondition"] += 1
    elif name in GENETICS_RENAMES:
        convert_genetics_effect(node, name, where)
    elif name == "IntegerRangeNumberRNGSelector":
        lo, hi = int(node.get("min", 1)), int(node.get("max", 1))
        set_tag(node, "RangeNumberSelector")
        node.clear()
        # Fork used Next(min, max): max exclusive. Wizden range is inclusive.
        node["range"] = f"{lo}, {max(lo, hi - 1)}"
        stats["IntegerRangeNumberRNGSelector -> RangeNumberSelector"] += 1
    elif name in REAGENT_NAMED_EFFECTS:
        convert_drug_effect(node, name, ctx, where)
    elif name == "NocturineNightVision":
        # Wizden ships night vision as a status effect; the fork's tint colour has no equivalent
        seconds = node.get("durationSeconds", 2.0)
        if "color" in node:
            note(name, where, f"dropped `color: {node['color']}` (Wizden night vision has no per-dose tint)")
        fields = [(k, node[k]) for k in ("conditions", "probability") if k in node]
        node.clear()
        set_tag(node, "ModifyStatusEffect")
        node.update(fields + [("effectProto", "StatusEffectNightVision"), ("time", seconds), ("type", "Update")])
        stats["NocturineNightVision -> ModifyStatusEffect StatusEffectNightVision"] += 1
    elif ctx.get("kind") == "job" and ctx.get("in_requirements"):
        convert_requirement(node, name, where)


# Fork drug effects rebuilt in Content.FT14/Shared/_Misfits/EntityEffects/DrugEffects.cs. Wizden effects are not
# told which reagent runs them, so the ones that need it name it.
REAGENT_NAMED_EFFECTS = {"Addicting", "OverdoseScaledDamage"}
# EE mood: Wizden has no mood system and EE's is not ported.
# #Cythisiax Added - ChemSterilizeSurgical: surgery is dropped (nubody only), so its sterilize effect has no target.
DROPPED_EFFECTS = {"ChemAddMoodlet", "ChemSterilizeSurgical"}


def convert_drug_effect(node: CommentedMap, name: str, ctx: dict, where: str) -> None:
    changed = False
    if "reagent" not in node:
        if ctx.get("reagent"):
            node.insert(0, "reagent", ctx["reagent"])  # first: a key appended after blank lines lands below them
            changed = True
        elif name == "OverdoseScaledDamage":
            note(name, where, "not inside a reagent; needs a `reagent:` id")
    if name == "Addicting" and "withdrawalMoodEffect" in node:
        note(name, where, f"dropped `withdrawalMoodEffect: {node['withdrawalMoodEffect']}` (no mood system on Wizden)")
        del node["withdrawalMoodEffect"]
        changed = True
    if changed:
        stats[f"{name}: names its reagent"] += 1


def drop_effects(seq: list, where: str) -> None:
    for i in range(len(seq) - 1, -1, -1):
        v = seq[i]
        name = tag_of(v)
        if name in DROPPED_EFFECTS:
            detail = f" `{v.get('moodPrototype')}`" if isinstance(v, dict) and v.get("moodPrototype") else ""
            why = "surgery dropped, nubody only" if name == "ChemSterilizeSurgical" else "no mood system on Wizden"  # #Cythisiax Edited
            note("Surgery" if name == "ChemSterilizeSurgical" else "Mood", where, f"dropped {name}{detail} ({why})")
            del seq[i]
            stats[f"{name} dropped ({why})"] += 1


# Fork genetics effects that Wizden already ships; the fork classes were deleted.
# #Cythisiax Added - EE effects written without fields (`- !type:ExtinguishReaction`) load as tagged scalars
SCALAR_EFFECT_RENAMES = {"ExtinguishReaction": "Extinguish", "FlammableReaction": "Flammable", "TotalDamage": "TotalDamageCondition"}

GENETICS_RENAMES = {
    "GeneticsPopupMessage": "PopupMessage", "GeneticsEmote": "Emote", "GeneticsHealthChange": "HealthChange",
    "GeneticsIgnite": "Ignite", "GeneticsElectrocute": "Electrocute", "GeneticsTakeStaminaDamage": "StaminaDamage",
    "GeneticsJitter": "Jitter", "GeneticsPolymorph": "Polymorph", "Knockdown": "ModifyKnockdown",
    "PlaySoundEffect": "PlaySound", "Gib": "Gib",
    "ModifyStatusEffect": "ModifyStatusEffect", "ModifyKnockdown": "ModifyKnockdown", "ModifyParalysis": "ModifyParalysis",
}
# Status effects: fork `refresh: true` reset the time (Wizden Update), `false` stacked it (Wizden Add).
GENETICS_STATUS = {"ModifyStatusEffect", "ModifyKnockdown", "Knockdown", "ModifyParalysis"}


def drop_keys(node: CommentedMap, keys, name: str, where: str) -> None:
    for k in keys:
        if k in node:
            note(name, where, f"dropped `{k}: {node[k]}` (no Wizden equivalent)")
            del node[k]


def convert_genetics_effect(node: CommentedMap, name: str, where: str) -> None:
    new = GENETICS_RENAMES[name]
    if name in GENETICS_STATUS:
        if "refresh" not in node:
            if name == new:
                return  # already Wizden-shaped (idempotent re-run)
        else:
            refresh = node.pop("refresh")
            if refresh is False:
                node["type"] = "Add"
    elif name == "GeneticsPopupMessage":
        method = node.get("method")
        if method is not None and method not in ("PopupEntity", "PopupCoordinates"):
            note(name, where, f"unknown popup method `{method}`; dropped")
            del node["method"]
    elif name == "GeneticsHealthChange":
        drop_keys(node, ("scaleByQuantity", "useTargeting", "targetPart"), name, where)
    elif name == "GeneticsElectrocute":
        if "electrocuteTime" in node:
            node["electrocuteTime"] = seconds_to_span(node["electrocuteTime"])
        if "electrocuteDamageScale" in node:
            rename_key(node, "electrocuteDamageScale", "shockDamage")
    elif name == "GeneticsTakeStaminaDamage":
        node["damage"] = node.pop("amount", 10)
        drop_keys(node, ("immediate", "ignoreResist"), name, where)
    elif name == "PlaySoundEffect":
        drop_keys(node, ("positional",), name, where)
    elif name == "Gib":
        if "gibType" not in node and "gibContents" not in node:
            return  # already Wizden-shaped
        contents = node.pop("gibContents", "Drop")
        node.pop("gibType", None)
        if contents != "Drop":
            node["dropGiblets"] = False
    set_tag(node, new)
    stats[f"{name} -> {new}"] += 1


def convert_requirement(node: CommentedMap, name: str, where: str) -> None:
    if name == "CharacterSpeciesRequirement":
        set_tag(node, "SpeciesRequirement")
    elif name == "CharacterDepartmentTimeRequirement":
        if "max" in node:
            note("JobRequirement", where, f"{name} has `max`; left as is")
            return
        set_tag(node, "DepartmentTimeRequirement")
        node["time"] = seconds_to_span(node.pop("min", 0))
    elif name == "CharacterPlaytimeRequirement":
        if "max" in node:
            note("JobRequirement", where, f"{name} has `max`; left as is")
            return
        secs = node.pop("min", 0)
        tracker = node.pop("tracker", None)
        if tracker is None:
            set_tag(node, "OverallPlaytimeRequirement")
        else:
            set_tag(node, "RoleTimeRequirement")
            node["role"] = tracker
        node["time"] = seconds_to_span(secs)
    else:
        return
    stats[f"{name} (job)"] += 1


# Component names that also appear by name in whitelists (`components: [Food]`).
COMPONENT_NAME_RENAMES = {"Food": "Edible", "Drink": "Edible", **SIMPLE_RENAMES,
                          # Wizden merged hyposprays into injectors; its T-ray scanner is spelled TRayScanner
                          "Hypospray": "Injector", "TrayScanner": "TRayScanner"}


# ---------------------------------------------------------------------------
# EE body-part effects -> nubody organ effects (GeneticsOrganEffects.cs)
# ---------------------------------------------------------------------------

# EE BodyPartType (+ symmetry) -> Wizden organ categories. Wizden has no tail organ.
PART_CATEGORIES = {
    "Head": ["Head"], "Torso": ["Torso"], "Arm": ["ArmLeft", "ArmRight"], "Hand": ["HandLeft", "HandRight"],
    "Leg": ["LegLeft", "LegRight"], "Foot": ["FootLeft", "FootRight"], "Tail": [],
}
ORGAN_EFFECTS = {"RelayBodyParts", "RelayRandomPart", "AddOrganSlot", "RemoveOrganSlot", "MoveOrgan",
                 "RegenerateOrgan", "HasOrganSlot"}
SLOT_EFFECTS = {"AddOrganSlot", "RemoveOrganSlot", "RegenerateOrgan"}


def organ_category(name) -> str:
    """EE slot/organ ids ('right arm', 'head', 'Brain') -> Wizden category ids (ArmRight, Head, Brain)."""
    words = str(name).replace("_", " ").split()
    if len(words) == 2 and words[0].lower() in ("left", "right"):
        words = [words[1], words[0]]
    return "".join(w[:1].upper() + w[1:].lower() for w in words)


def part_categories(types, symmetry, where: str) -> CommentedSeq:
    out = CommentedSeq()
    for part in types if isinstance(types, list) else [types]:
        cats = PART_CATEGORIES.get(str(part))
        if cats is None:
            note("Organ effects", where, f"unknown part type `{part}`; dropped")
            continue
        if not cats:
            note("Organ effects", where, f"part type `{part}` has no Wizden organ category; dropped")
        for cat in cats:
            if symmetry and str(symmetry) != "None" and not cat.endswith(str(symmetry)):
                continue
            out.append(cat)
    out.fa.set_flow_style()
    return out


def lift_slot_effect(effect: CommentedMap, shared: list[tuple[str, object]], where: str) -> CommentedMap | None:
    """A slot effect that ran on a torso part becomes a body-level effect (nubody has no slots)."""
    name = tag_of(effect)
    if name == "AddOrganSlot":
        stats["organ: AddOrganSlot dropped (nubody has no slots)"] += 1
        return None
    if name == "RemoveOrganSlot":
        note("Organ effects", where, f"dropped RemoveOrganSlot `{effect.get('slot')}`: nubody has no slots, "
             "so a removed organ can be grown or attached back")
        stats["organ: RemoveOrganSlot dropped"] += 1
        return None
    if "recursive" in effect:
        note("Organ effects", where, f"dropped RegenerateOrgan `recursive: {effect['recursive']}` "
             "(nubody regrows the one organ and re-adopts orphaned children)")
    stats["organ: RegenerateOrgan slot -> body-level category"] += 1
    return tagged("RegenerateOrgan", shared + [("category", organ_category(effect.get("slot")))])


def convert_organ_effects(seq: list, where: str) -> None:
    i = 0
    while i < len(seq):
        node = seq[i]
        name = tag_of(node) if isinstance(node, dict) else None
        if name not in ORGAN_EFFECTS or not isinstance(node, dict) or (
                name == "RegenerateOrgan" and "category" in node) or (
                name == "MoveOrgan" and (node.get("organ"), node.get("dest")) == (
                    organ_category(node.get("organ")), organ_category(node.get("dest")))):
            i += 1  # already nubody-shaped
            continue
        if name == "RelayBodyParts":
            shared = [(k, node[k]) for k in ("conditions", "probability") if k in node]
            effects = node.get("effects") or []
            lifted = [lift_slot_effect(e, shared, where) for e in effects if tag_of(e) in SLOT_EFFECTS]
            rest = CommentedSeq([e for e in effects if tag_of(e) not in SLOT_EFFECTS])
            new = [e for e in lifted if e is not None]
            if rest:
                relay = tagged("RelayOrgans", shared + [
                    ("categories", part_categories(node.get("partType"), node.get("symmetry"), where)),
                    ("effects", rest)])
                new.insert(0, relay)
                stats["organ: RelayBodyParts -> RelayOrgans"] += 1
            seq[i:i + 1] = new
            i += len(new)
            continue
        if name in ("AddOrganSlot", "RemoveOrganSlot", "RegenerateOrgan"):
            # outside a torso relay the target is already the body
            lifted = lift_slot_effect(node, [(k, node[k]) for k in ("conditions", "probability") if k in node], where)
            seq[i:i + 1] = [lifted] if lifted is not None else []
            i += 1 if lifted is not None else 0
            continue
        if name == "RelayRandomPart":
            fields = [("categories", part_categories(node.get("types"), node.get("partSymmetry"), where)),
                      ("effect", node.get("effect"))]
            if "failEffect" in node:
                fields.append(("failEffect", node["failEffect"]))
            fields = [(k, node[k]) for k in ("conditions", "probability") if k in node] + fields
            seq[i] = tagged("RelayRandomOrgan", fields)
            stats["organ: RelayRandomPart -> RelayRandomOrgan"] += 1
        elif name == "MoveOrgan":
            seq[i] = tagged("MoveOrgan", [(k, node[k]) for k in ("conditions", "probability") if k in node] + [
                ("organ", organ_category(node.get("organ"))), ("dest", organ_category(node.get("dest")))])
            stats["organ: MoveOrgan slot ids -> categories"] += 1
        elif name == "HasOrganSlot":
            fields = [("organ", organ_category(node.get("organ"))), ("parent", str(node.get("partType")))]
            if node.get("symmetry"):
                note("Organ effects", where, f"dropped HasOrganSlot `symmetry: {node['symmetry']}`")
            if node.get("inverted"):
                fields.append(("inverted", node["inverted"]))
            seq[i] = tagged("HasOrganCondition", fields)
            stats["organ: HasOrganSlot -> HasOrganCondition"] += 1
        i += 1


# #Cythisiax Added - invalid damage type names the fork used under `types:` (Burn is a group; Pierce never existed)
DAMAGE_TYPE_FIXES = {"Burn": "Heat", "Pierce": "Piercing"}


def fix_damage_types(node: dict, where: str) -> None:
    types = node.get("types")
    if not isinstance(types, dict) or not any(k in types for k in DAMAGE_TYPE_FIXES):
        return
    for old, new in DAMAGE_TYPE_FIXES.items():
        if old not in types:
            continue
        if new in types:
            types[new] = types[new] + types[old]
            del types[old]
        else:
            rename_key(types, old, new)
        note("Damage type", where, f"`{old}` is not a damage type; became `{new}`")
        stats[f"damage type {old} -> {new}"] += 1


# #Cythisiax Added - flavours the fork named that no prototype defines (not even in the fork) -> Wizden's nearest
FLAVOR_FIXES = {"tato": "potatoes", "potato": "potatoes", "carrots": "carrot", "salt": "salty", "acidic": "acid",
                "tangy": "sour", "piquant": "spicy", "sludgy": "slimy", "bad": "terrible"}


def fix_flavors(node: dict, where: str) -> None:
    flavors = node.get("flavors")
    if node.get("type") != "FlavorProfile" or not isinstance(flavors, list) or not any(f in FLAVOR_FIXES for f in flavors):
        return
    out: list = []
    for f in flavors:
        new = FLAVOR_FIXES.get(f, f)
        if new != f:
            stats[f"flavor {f} -> {new}"] += 1
        if new not in out:
            out.append(new)
    flavors[:] = out


# #Cythisiax Added - enum types Wizden renamed; an unknown enum breaks client startup
ENUM_RENAMES = {"enum.PlantHolderVisuals.": "enum.PlantTrayVisuals.",
                # EE ItemToggle visuals; Wizden's ItemToggleSystem sets ToggleableVisuals.Enabled
                "enum.ToggleVisuals.Toggled": "enum.ToggleableVisuals.Enabled",
                "enum.ToggleVisuals.Layer": "enum.ToggleableVisuals.Layer"}


def rename_enum(s):
    if isinstance(s, str):
        for old, new in ENUM_RENAMES.items():
            if s.startswith(old):
                return new + s[len(old):]
    return s


def walk(node, ctx: dict, where: str) -> None:
    if isinstance(node, dict):
        for k in [k for k in node if rename_enum(k) != k]:  # #Cythisiax Added
            rename_key(node, k, rename_enum(k))
            stats[f"enum {k.rsplit('.', 1)[0]} renamed"] += 1
        for k, v in list(node.items()):
            if isinstance(v, str) and rename_enum(v) != v:
                node[k] = rename_enum(v)
                stats[f"enum {v.rsplit('.', 1)[0]} renamed"] += 1
        fix_damage_types(node, where)  # #Cythisiax Added
        fix_flavors(node, where)  # #Cythisiax Added
        # #Cythisiax Added - Wizden's GenericStatusEffect has no `refresh` (Add already refreshes the time)
        if getattr(getattr(node, "tag", None), "value", None) == "!type:GenericStatusEffect" and "refresh" in node:
            node.pop("refresh")
            stats["GenericStatusEffect refresh dropped"] += 1
        # #Cythisiax Added - whitelist `components:` lists (strings, not component maps): EE's HumanoidAppearance is
        # Wizden nubody's HumanoidProfile, the marker every humanoid species carries
        comps_list = node.get("components")
        if isinstance(comps_list, list) and "HumanoidAppearance" in comps_list and all(isinstance(c, str) for c in comps_list):
            for idx, c in enumerate(comps_list):
                if c == "HumanoidAppearance":
                    comps_list[idx] = "HumanoidProfile"
                    stats["whitelist HumanoidAppearance -> HumanoidProfile"] += 1
        # #Cythisiax Added - Wizden's PlantAdjustMutationLevel needs the mutation list it rolls from
        if (getattr(getattr(node, "tag", None), "value", None) == "!type:PlantAdjustMutationLevel"
                and "mutationTable" not in node):
            node["mutationTable"] = "RandomPlantMutations"
            stats["PlantAdjustMutationLevel: mutationTable RandomPlantMutations added"] += 1
        # #Cythisiax Added - the SurgicalInstrument reactive group belonged to surgery, which is dropped (nubody only)
        if isinstance(node.get("reactiveEffects"), dict) and "SurgicalInstrument" in node["reactiveEffects"]:
            node["reactiveEffects"].pop("SurgicalInstrument")
            stats["reactive group SurgicalInstrument dropped (surgery)"] += 1
        convert_tagged(node, ctx, where)
        comps = node.get("components")
        if isinstance(comps, list) and comps and all(isinstance(c, str) for c in comps):
            for i, c in enumerate(comps):
                if c in COMPONENT_NAME_RENAMES:
                    comps[i] = COMPONENT_NAME_RENAMES[c]
                    stats[f"whitelist {c} -> {COMPONENT_NAME_RENAMES[c]}"] += 1
        for k, v in list(node.items()):
            sub = ctx
            if k == "requirements":
                sub = dict(ctx, in_requirements=True)
            walk(v, sub, where)
    elif isinstance(node, list):
        convert_organ_effects(node, where)
        drop_effects(node, where)
        for i, v in enumerate(node):
            # #Cythisiax Fixed - some effects carry a list in a `type` field; only a string names a component
            if isinstance(v, dict) and isinstance(v.get("type"), str) and v.get("type") in STATUS_COMPONENTS and len(v) == 1:
                # EE marker components that Wizden expresses as a status effect kept on for good
                node[i] = CommentedMap([("type", "PermanentStatusEffects"),
                                        ("statusEffects", CommentedSeq([STATUS_COMPONENTS[v["type"]]]))])
                stats[f"component {v['type']} -> PermanentStatusEffects {STATUS_COMPONENTS[v['type']]}"] += 1
        for i, v in enumerate(node):
            name = None if isinstance(v, (dict, list)) else tag_of(v)
            if name in GENETICS_RENAMES and name != GENETICS_RENAMES[name] and not str(v).strip():
                # Field-less effect (`- !type:GeneticsIgnite`) loads as a tagged scalar, not a map.
                node[i] = tagged(GENETICS_RENAMES[name], [])
                stats[f"{name} -> {GENETICS_RENAMES[name]}"] += 1
                continue
            if name in SCALAR_EFFECT_RENAMES and not str(v).strip():  # #Cythisiax Added - field-less EE effects
                node[i] = tagged(SCALAR_EFFECT_RENAMES[name], [])
                stats[f"{name} -> {SCALAR_EFFECT_RENAMES[name]}"] += 1
                continue
            walk(v, ctx, where)


# ---------------------------------------------------------------------------
# Driver
# ---------------------------------------------------------------------------


# EE components whose effect Wizden runs as a status effect entity.
STATUS_COMPONENTS = {"Muted": "StatusEffectMuted"}

# EE status effect keys the port replaced with Wizden status effect entities (StatusEffectNew).
DROPPED_PROTOTYPES = {
    ("statusEffect", "Addicted"): "status effect entity StatusEffectAddicted (_ft14/StatusEffects/drugs.yml)",
    ("statusEffect", "NocturineNightVision"): "Wizden StatusEffectNightVision",
}


LOC_ID = re.compile(r"^[a-z0-9]+(?:-[a-z0-9]+)*$")
STEP_FTL = REPO / "Content.FT14" / "Resources" / "Locale" / "en-US" / "_ft14" / "construction-graph-steps.ftl"
STEP_KEYS: dict[str, str] = {}   # generated key -> English text


def load_step_keys() -> None:
    """Seed with the live file, so a later run never gives an existing key a different text."""
    if STEP_FTL.exists():
        for line in STEP_FTL.read_text(encoding="utf-8").splitlines():
            if " = " in line and not line.startswith("#"):
                k, v = line.split(" = ", 1)
                STEP_KEYS.setdefault(k.strip(), v)


def step_key(text: str) -> str:
    if not STEP_KEYS:
        load_step_keys()
    slug = re.sub(r"[^a-z0-9]+", "-", text.lower()).strip("-") or "step"
    key = f"construction-graph-tag-ft14-{slug}"
    n = 2
    while STEP_KEYS.get(key, text) != text:
        key = f"construction-graph-tag-ft14-{slug}-{n}"
        n += 1
    STEP_KEYS[key] = text
    return key


def convert_graph_step_names(node, where: str) -> None:
    """Wizden graph steps name themselves with a LocId; the fork wrote English. Each text gets a generated key."""
    if isinstance(node, dict):
        name = node.get("name")
        if name is None and isinstance(node.get("tag"), str):
            # Wizden's linter needs every tag step named; the fork left some unnamed. Name it after the tag.
            words = re.sub(r"(?<=[a-z0-9])(?=[A-Z])", " ", str(node["tag"])).lower()
            node["name"] = step_key(words)
            stats["graph tag step without name -> generated loc key"] += 1
        elif isinstance(name, str) and (not LOC_ID.match(name) or (FTL_KEYS and name not in FTL_KEYS)) and any(k in node for k in ("tag", "allTags", "anyTags", "component", "assemblyId")):
            node["name"] = step_key(name)
            stats["graph step literal name -> generated loc key"] += 1
        for v in node.values():
            convert_graph_step_names(v, where)
    elif isinstance(node, list):
        for v in node:
            convert_graph_step_names(v, where)


# #Cythisiax Added - prototype fields Wizden reads as loc ids that the fork wrote as English.
LOC_FIELDS = {"stack": ("name",), "stealTargetGroup": ("name",), "radioChannel": ("name",),
              "traitCategory": ("name",), "metabolizerType": ("name",), "guideEntry": ("name",),
              "job": ("name", "description"), "reagent": ("name", "desc", "physicalDesc"),
              "lobbyBackground": ("name", "artist")}
TEXT_FTL = REPO / "Content.FT14" / "Resources" / "Locale" / "en-US" / "_ft14" / "generated-proto-text.ftl"
TEXT_KEYS: dict[str, str] = {}
FTL_KEYS: set[str] = set()


def ftl_keys() -> set[str]:
    out: set[str] = set()
    for root in (REPO / "Resources/Locale/en-US", REPO / "Content.FT14/Resources/Locale/en-US"):
        for path in root.rglob("*.ftl"):
            lines = path.read_text(encoding="utf-8-sig", errors="replace").splitlines()
            for n, line in enumerate(lines):
                m = re.match(r"^([A-Za-z][\w-]*)\s*=\s*(.*)$", line)
                if m:
                    out.add(m.group(1))
                    text = m.group(2).strip()
                    if not text:  # multi-line value: its indented continuation lines
                        cont = []
                        for nxt in lines[n + 1:]:
                            if nxt[:1].isspace() and nxt.strip() and not nxt.lstrip().startswith("."):
                                cont.append(nxt.strip())
                            else:
                                break
                        text = " ".join(cont)
                    if text and "{" not in text:
                        FTL_TEXT.setdefault(m.group(1), text)
                    if path.resolve() == TEXT_FTL.resolve():
                        TEXT_KEYS.setdefault(m.group(1), m.group(2))
    return out


FTL_TEXT: dict[str, str] = {}


def entity_name_not_loc_id(item: CommentedMap, here: str) -> None:
    """Wizden generates ent-<id> keys and rejects an entity name/description that is itself a loc id;
    put the English text there instead."""
    for field in ("name", "description"):
        val = item.get(field)
        if isinstance(val, str) and val in FTL_TEXT and FTL_TEXT[val]:
            text = FTL_TEXT[val]
            if text == val:  # `Survivor = Survivor`: Wizden entity names are lower case anyway
                text = val.lower() if val.lower() not in FTL_KEYS else f"{val} "
            item[field] = text.strip() if text.strip() not in FTL_KEYS else text
            stats[f"entity {field}: loc id -> its English text"] += 1


def warp_point_location(item: CommentedMap, where: str) -> None:
    """Wizden's WarpPoint.location is a LocId; the fork wrote the place name."""
    # #Cythisiax Added - Wizden predicts batteries; one wired into the power net must not be (BatterySystem asserts):
    # the fork's breakers, APCs and generators get `netSync: false` on their Battery, as Wizden's APC and SMES do
    comps = item.get("components")
    if isinstance(comps, list):
        types = {c.get("type") for c in comps if isinstance(c, dict)}
        if types & {"PowerNetworkBattery", "ApcPowerReceiverBattery", "PowerConsumer", "BatteryCharger",
                    "BatteryDischarger", "PowerSupplier"}:
            for c in comps:
                if isinstance(c, dict) and c.get("type") == "Battery" and "netsync" not in c and "netSync" not in c:
                    c["netsync"] = False
                    stats["Battery on the power net: netSync false"] += 1
    # #Cythisiax Added - Wizden's BaseStockPart is a Stack that needs a stackType (only the manipulator is left);
    # the fork's capacitors, matter bins and the like are single parts, so they sit on N14BaseStockPart instead
    if item.get("parent") == "BaseStockPart" and item.get("id") != "MicroManipulatorStockPart":
        item["parent"] = "N14BaseStockPart"
        stats["parent BaseStockPart -> N14BaseStockPart"] += 1
    comps = item.get("components")
    # #Cythisiax Added - fork EarthDigging (shovel digs a tile to its base turf) is Wizden's ToolTileCompatible; the
    # tile side is deconstructTools: [ Digging ] on the grass tiles and the Digging quality lives in _ft14/tool_qualities.yml.
    if isinstance(comps, list):
        for i, c in enumerate(comps):
            if isinstance(c, dict) and c.get("type") == "EarthDigging":
                new = CommentedMap([("type", "ToolTileCompatible")])
                if "delay" in c:
                    new["delay"] = c["delay"]
                comps[i] = new
                stats["EarthDigging -> ToolTileCompatible"] += 1
    # #Cythisiax Added - the fork's InternalTemperature took conductivity / thickness / area; Wizden folds them into one
    # `conductance` (W/K) and its own food uses the default, so the fork's fields are dropped
    if isinstance(comps, list):
        for c in comps:
            if isinstance(c, dict) and c.get("type") == "InternalTemperature":
                for f in ("conductivity", "thickness", "area"):
                    if f in c:
                        c.pop(f)
                        stats[f"InternalTemperature {f} dropped"] += 1
    # #Cythisiax Added - EE StealthOnMove (visibility rates) is folded into Wizden's Stealth `data:` (StealthData has
    # passiveVisibilityRate / movementVisibilityRate); other Stealth fields the fork set (maxVisibility...) move there too
    if isinstance(comps, list):
        som = next((c for c in comps if isinstance(c, dict) and c.get("type") == "StealthOnMove"), None)
        if som is not None:
            st = next((c for c in comps if isinstance(c, dict) and c.get("type") == "Stealth"), None)
            if st is None:
                st = CommentedMap([("type", "Stealth")])
                comps.insert(comps.index(som), st)
            data = st.get("data")
            if not isinstance(data, dict):
                data = CommentedMap()
            for f in ("maxVisibility", "minVisibility", "examineThreshold", "lastVisibility"):
                if f in st and f != "lastVisibility":
                    data[f] = st.pop(f)
            for f in ("passiveVisibilityRate", "movementVisibilityRate"):
                if f in som:
                    data[f] = som[f]
            if data:
                st["data"] = data
            comps.remove(som)
            stats["StealthOnMove -> Stealth data"] += 1
    # #Cythisiax Added - fork SolutionHeater.requireHot (heat only while lit) is not in Wizden; the ported BonfireHeater
    # already turns the heater on only while its fire is hot, so the field is dropped.
    if isinstance(comps, list):
        for c in comps:
            if isinstance(c, dict) and c.get("type") == "SolutionHeater" and "requireHot" in c:
                c.pop("requireHot")
                note("SolutionHeater", where, f"`{item.get('id')}`: dropped requireHot (BonfireHeater handles it)")
                stats["SolutionHeater requireHot dropped"] += 1
    # #Cythisiax Added - the fork's WarpPoint had an `id` for Warper links; Wizden's has none, so it moves to WarpPointId
    if isinstance(comps, list):
        for i, c in enumerate(list(comps)):
            if isinstance(c, dict) and c.get("type") == "WarpPoint" and "id" in c:
                comps.insert(comps.index(c) + 1, CommentedMap([("type", "WarpPointId"), ("id", c.pop("id"))]))
                stats["WarpPoint id -> WarpPointId component"] += 1
    # #Cythisiax Added - MachineBoard part requirements name their part with a loc key in Wizden; the fork wrote English
    for c in item.get("components") or ():
        if not (isinstance(c, dict) and c.get("type") == "MachineBoard") or not FTL_KEYS:
            continue
        for req in ("tagRequirements", "componentRequirements", "stackRequirements"):
            for entry in (c.get(req) or {}).values() if isinstance(c.get(req), dict) else ():
                val = entry.get("examineName") if isinstance(entry, dict) else None
                if isinstance(val, str) and val.strip() and val not in FTL_KEYS and val not in TEXT_KEYS:
                    key = "f14-machine-part-" + re.sub(r"[^a-z0-9]+", "-", val.lower()).strip("-")
                    TEXT_KEYS[key] = val
                    entry["examineName"] = key
                    stats["MachineBoard examineName: English text -> generated loc key"] += 1
    for c in item.get("components") or ():
        if isinstance(c, dict) and c.get("type") == "WarpPoint" and isinstance(c.get("location"), str):
            val = c["location"]
            if val in FTL_KEYS or not FTL_KEYS:
                return
            key = "f14-warp-" + re.sub(r"[^a-z0-9]+", "-", val.lower()).strip("-")
            TEXT_KEYS[key] = val
            c["location"] = key
            stats["WarpPoint location: English text -> generated loc key"] += 1


def convert_loc_text(item: CommentedMap, kind: str, here: str) -> None:
    for field in LOC_FIELDS.get(kind, ()):
        val = item.get(field)
        if not isinstance(val, str) or val in FTL_KEYS or not val.strip():
            continue
        if LOC_ID.match(val) and "-" in val:
            # a key nobody defines (the fork's FTL lacks it too): define it, text from the key's last words
            words = val.split("-")
            for lead in ("guide-entry", "reagent-name", "reagent-desc", "job-name", "job-description", "materials", "stack"):
                if val.startswith(lead + "-"):
                    words = val[len(lead) + 1:].split("-")
                    break
            TEXT_KEYS[val] = " ".join(words).capitalize()
            stats[f"{kind} {field}: undefined loc key defined"] += 1
            continue
        slug = re.sub(r"[^a-z0-9]+", "-", str(item.get("id", "")).lower()).strip("-")
        key = f"f14-{re.sub(r'[^a-z0-9]+', '-', kind.lower())}-{slug}-{field.lower()}"
        TEXT_KEYS[key] = val.replace("\n", " ").strip()
        item[field] = key
        stats[f"{kind} {field}: English text -> generated loc key"] += 1


STORY_TEMPLATES: dict[str, tuple[str, list[tuple[str, str]], str]] = {}  # id -> (locId, [(var, dataset)], text)
STORY_YML = REPO / "Content.FT14" / "Resources" / "Prototypes" / "_ft14" / "StoryGen" / "generated-story-templates.yml"
STORY_FTL = REPO / "Content.FT14" / "Resources" / "Locale" / "en-US" / "_ft14" / "generated-story-templates.ftl"


def convert_story_segments(item: CommentedMap, where: str) -> None:
    """EE's PaperRandomStory joined `storySegments` (literal text and dataset ids); Wizden's takes one
    storyTemplate: a loc string with { $variables }, each filled from a localized dataset."""
    comps = item.get("components")
    if not isinstance(comps, list):
        return
    for c in comps:
        if not (isinstance(c, dict) and c.get("type") == "PaperRandomStory" and isinstance(c.get("storySegments"), list)):
            continue
        sep = str(c.get("storySeparator", " "))
        parts, variables = [], []
        for seg in c["storySegments"]:
            seg = str(seg)
            if re.fullmatch(r"[A-Za-z_][\w-]*", seg) and seg in LOC_DATASET_USERS:
                var = f"v{len(variables) + 1}"
                variables.append((var, seg))
                parts.append(f"{{ ${var} }}")
            else:
                parts.append(re.sub(r"[{}]", lambda m: '{ "' + m.group(0) + '" }', seg))
        tid = f"F14Story{item.get('id')}"
        loc = "f14-story-" + re.sub(r"[^a-z0-9]+", "-", str(item.get("id")).lower()).strip("-")
        STORY_TEMPLATES[tid] = (loc, variables, sep.join(parts))
        del c["storySegments"]
        c.pop("storySeparator", None)
        c["template"] = tid
        stats["PaperRandomStory storySegments -> generated storyTemplate"] += 1


def write_story_templates() -> None:
    """Written only on a run that converted stories (a later run finds none left and keeps the files)."""
    if not STORY_TEMPLATES:
        return
    STORY_YML.parent.mkdir(parents=True, exist_ok=True)
    out = ["# #Cythisiax Added - generated by Tools/f14port/convert.py from the fork's PaperRandomStory storySegments. Do not edit.", ""]
    ftl = ["# #Cythisiax Added - generated by Tools/f14port/convert.py: texts of the generated story templates. Do not edit.", ""]
    for tid in sorted(STORY_TEMPLATES):
        loc, variables, text = STORY_TEMPLATES[tid]
        out += ["- type: storyTemplate", f"  id: {tid}", f"  locId: {loc}", "  variables:"]
        out += [f"    {v}: {d}" for v, d in variables] + [""]
        ftl.append(f"{loc} =")
        ftl += [("    " + l) if l.strip() else "" for l in text.split("\n")]
        ftl.append("")
    STORY_YML.write_text("\n".join(out), encoding="utf-8", newline="\n")
    STORY_FTL.write_text("\n".join(ftl), encoding="utf-8", newline="\n")


def write_text_ftl() -> None:
    if not TEXT_KEYS:
        return
    TEXT_FTL.parent.mkdir(parents=True, exist_ok=True)
    body = "".join(f"{k} = {TEXT_KEYS[k]}\n" for k in sorted(TEXT_KEYS))
    TEXT_FTL.write_text("# #Cythisiax Added - generated by Tools/f14port/convert.py: prototype names the fork wrote as English\n"
                        "# where Wizden takes a loc id.\n" + body, encoding="utf-8", newline="\n")


def write_step_ftl() -> None:
    """Merge generated keys into the live FTL; keys already there keep their text."""
    existing: dict[str, str] = {}
    if STEP_FTL.exists():
        for line in STEP_FTL.read_text(encoding="utf-8").splitlines():
            if " = " in line and not line.startswith("#"):
                k, v = line.split(" = ", 1)
                existing[k.strip()] = v
    merged = {**STEP_KEYS, **existing}
    STEP_FTL.parent.mkdir(parents=True, exist_ok=True)
    body = "".join(f"{k} = {merged[k]}\n" for k in sorted(merged))
    STEP_FTL.write_text("# #Cythisiax Added - generated by Tools/f14port/convert.py: construction graph step names the fork wrote as English.\n" + body,
                        encoding="utf-8", newline="\n")


def convert_construction_text(item: CommentedMap, where: str) -> None:
    """Wizden's recipe name/description are loc ids; without one the GUI shows the result entity's own name and description."""
    for field in ("name", "description"):
        value = item.get(field)
        if isinstance(value, str) and (not LOC_ID.match(value) or (FTL_KEYS and value not in FTL_KEYS)):  # `bed` is a word, not a key
            del item[field]
            note("Construction text", where, f"`{item.get('id')}` {field} \"{value}\" dropped: the result entity's own {field} is shown")
            stats[f"construction literal {field} dropped"] += 1


# #Cythisiax Added - Wizden botany rework: plants are entities (BasePlant + Plant* components), not `seed`
# prototypes. SEED_PLANT maps every fork seed id to its plant entity: Wizden's own plant when one already uses the
# same seed packet, else a converted `<Id>Plants` entity. Built once in main() from all prototype roots.
SEED_PLANT: dict[str, str] = {}
SEED_SAME_AS_WIZDEN: set[str] = set()
RE_SEED_ITEM = re.compile(r"^- type: seed\s*\n((?:[ \t].*\n|\s*\n)*)", re.M)


def build_seed_map(roots: list[Path]) -> None:
    packet_to_plant: dict[str, str] = {}
    for path in ready.walk_files(ready.LIVE_PROTO_ROOTS[0], ".yml"):  # Wizden's Resources/Prototypes
        text = ready.read_text(path)
        if "type: PlantData" not in text:
            continue
        for block in re.split(r"\n(?=- type: )", text):
            pid = re.search(r"^  id: (\S+)", block, re.M)
            pkt = re.search(r"^    packetPrototype: (\S+)", block, re.M)
            if pid and pkt:
                packet_to_plant.setdefault(pkt.group(1), pid.group(1))
    for root in roots:
        for path in ready.walk_files(root, ".yml"):
            text = ready.read_text(path)
            if "type: seed" not in text:
                continue
            for m in RE_SEED_ITEM.finditer(text):
                body = m.group(1)
                sid = re.search(r"^  id: (\S+)", body, re.M)
                pkt = re.search(r"^  packetPrototype: (\S+)", body, re.M)
                if not sid:
                    continue
                if pkt and pkt.group(1) in packet_to_plant:
                    SEED_PLANT[sid.group(1)] = packet_to_plant[pkt.group(1)]
                    SEED_SAME_AS_WIZDEN.add(sid.group(1))
                else:
                    s = sid.group(1)
                    SEED_PLANT[s] = s[0].upper() + s[1:] + ("s" if s.endswith("Plant") else "Plants")


def seed_to_plant(item: CommentedMap, where: str) -> CommentedMap | None:
    """One fork `seed` prototype as a Wizden plant entity (None: Wizden already has this plant)."""
    sid = str(item.get("id"))
    if sid in SEED_SAME_AS_WIZDEN:
        stats["seed: same packet as a Wizden plant, Wizden's kept"] += 1
        return None
    comps = CommentedSeq()
    def comp(ctype: str, fields: list[tuple[str, object]]) -> None:
        fields = [(k, v) for k, v in fields if v is not None]
        if fields or ctype in ("PlantTraitLigneous",):
            comps.append(CommentedMap([("type", ctype)] + fields))
    if item.get("plantRsi"):
        comp("Sprite", [("sprite", item["plantRsi"])])
    mutations = [SEED_PLANT.get(str(m), str(m)) for m in (item.get("mutationPrototypes") or [])]
    comp("PlantData", [("name", item.get("name")), ("noun", item.get("noun")),
                       ("packetPrototype", item.get("packetPrototype")),
                       ("productPrototypes", item.get("productPrototypes")),
                       ("mutationPrototypes", CommentedSeq(mutations) if mutations else None)])
    comp("Plant", [(k, item.get(k)) for k in ("lifespan", "maturation", "production", "yield", "potency", "growthStages")])
    comp("PlantGrowth", [(k, item.get(k)) for k in ("waterConsumption", "nutrientConsumption")])
    if item.get("harvestRepeat") is not None:
        comp("PlantHarvest", [("harvestRepeat", item["harvestRepeat"])])
    chems = item.get("chemicals")
    if isinstance(chems, dict) and chems:
        out = CommentedMap()
        for reagent, q in chems.items():
            out[reagent] = CommentedMap((k[0].lower() + k[1:], v) for k, v in (q or {}).items())
        comp("PlantChemicals", [("chemicals", out)])
    if item.get("idealHeat") is not None:
        h = float(item["idealHeat"])
        comp("PlantAtmospheric", [("lowHeatTolerance", round(h - 10, 2)), ("highHeatTolerance", round(h + 10, 2))])
    if item.get("ligneous"):
        comp("PlantTraitLigneous", [])
    handled = {"type", "id", "name", "noun", "displayName", "plantRsi", "packetPrototype", "productPrototypes",
               "mutationPrototypes", "lifespan", "maturation", "production", "yield", "potency", "growthStages",
               "waterConsumption", "nutrientConsumption", "harvestRepeat", "chemicals", "idealHeat", "ligneous"}
    for k in item:
        if k not in handled:
            note("Botany", where, f"seed `{sid}`: `{k}: {item[k]}` dropped (no Wizden plant field)")
    ent = CommentedMap([("type", "entity"), ("parent", "BasePlant"), ("id", SEED_PLANT[sid]),
                        ("categories", CommentedSeq(["HideSpawnMenu"]))])
    ent["categories"].fa.set_flow_style()
    human = re.sub(r"(?<=[a-z])(?=[A-Z])", " ", re.sub(r"Plant$", "", sid)).strip().lower() or sid.lower()
    for key in (item.get("name"), item.get("noun")):  # the fork's seed loc keys were never written: define them
        if isinstance(key, str) and FTL_KEYS and key not in FTL_KEYS and key not in TEXT_KEYS:
            TEXT_KEYS[key] = "seeds" if key == item.get("noun") else human
            stats["seed: undefined loc key defined"] += 1
    shown = item.get("displayName")
    ent["name"] = FTL_TEXT.get(shown) or human if isinstance(shown, str) else human
    ent["components"] = comps
    stats["seed -> plant entity (Wizden botany)"] += 1
    return ent


def drop_renamed_duplicates(item: CommentedMap, where: str) -> None:
    """#Cythisiax Added - EE's Hitscan/ProjectileBatteryAmmoProvider both became BatteryAmmoProvider; an entity that
    had both (one disabled as an override) keeps only the last, as Wizden allows one component per type."""
    comps = item.get("components")
    if not isinstance(comps, list):
        return
    seen: set[str] = set()
    for i in range(len(comps) - 1, -1, -1):
        c = comps[i]
        ctype = c.get("type") if isinstance(c, dict) else None
        if ctype != "BatteryAmmoProvider":
            continue
        if ctype in seen:
            note("Duplicate component", where, f"`{item.get('id')}`: dropped an earlier {ctype} ({dict(c)})")
            del comps[i]
            stats[f"duplicate {ctype} after rename dropped"] += 1
        seen.add(ctype)


def add_to_solution_reactions(item: CommentedMap, where: str) -> None:
    """#Cythisiax Added - EE AddToSolutionReaction (adds the reagent that touched it) -> one Wizden
    AddReagentToSolution per reagent of that reaction."""
    for c in item.get("components") or ():
        if not (isinstance(c, dict) and c.get("type") == "Reactive"):
            continue
        for r in c.get("reactions") or ():
            if not isinstance(r, dict) or not isinstance(r.get("effects"), list):
                continue
            effects = r["effects"]
            for i in range(len(effects) - 1, -1, -1):
                e = effects[i]
                if tag_of(e) != "AddToSolutionReaction":
                    continue
                reagents = list(r.get("reagents") or [])
                if not reagents:
                    note("Reactive", where, "AddToSolutionReaction without reagents: dropped")
                    del effects[i]
                    continue
                solution = e.get("solution", "reagents") if isinstance(e, dict) else "reagents"
                del effects[i]
                for n, reagent in enumerate(reagents):
                    effects.insert(i + n, tagged("AddReagentToSolution", [("reagent", reagent), ("solution", solution)]))
                stats["AddToSolutionReaction -> AddReagentToSolution"] += 1


def hitscan_to_entity(item: CommentedMap, where: str) -> CommentedMap:
    """#Cythisiax Added - an EE `hitscan` prototype as a Wizden hitscan entity (same id)."""
    hid = str(item.get("id"))
    comps = CommentedSeq()
    if item.get("damage") is not None:
        comps.append(CommentedMap([("type", "HitscanBasicDamage"), ("damage", item["damage"])]))
    vis = [(k, item[k]) for k in ("muzzleFlash", "travelFlash", "impactFlash") if item.get(k) is not None]
    if item.get("tintColor") is not None:
        vis.append(("lightColor", item["tintColor"]))
    if vis:
        comps.append(CommentedMap([("type", "HitscanBasicVisuals")] + vis))
    for k in item:
        if k not in ("type", "id", "damage", "muzzleFlash", "travelFlash", "impactFlash", "tintColor"):
            note("Hitscan", where, f"hitscan `{hid}`: `{k}: {item[k]}` dropped (no Wizden field)")
    cats = CommentedSeq(["HideSpawnMenu"])
    cats.fa.set_flow_style()
    ent = CommentedMap([("type", "entity"), ("parent", "LaserHitscanBase"), ("id", hid), ("name", "laser ray"),
                        ("categories", cats), ("components", comps)])
    stats["hitscan -> hitscan entity (Wizden)"] += 1
    return ent


def convert_doc(doc, index: EntityIndex, where: str, smooth: "SmoothIndex | None" = None, slices: "CompDataIndex | None" = None) -> None:
    if not isinstance(doc, list):
        return
    for i in range(len(doc) - 1, -1, -1):  # #Cythisiax Added - seeds become plant entities first
        item = doc[i]
        if isinstance(item, dict) and item.get("type") == "hitscan":
            doc[i] = hitscan_to_entity(item, where)
        elif isinstance(item, dict) and item.get("type") == "seed":
            plant = seed_to_plant(item, where)
            if plant is None:
                del doc[i]
            else:
                doc[i] = plant
    for i in range(len(doc) - 1, -1, -1):
        item = doc[i]
        # #Cythisiax Fixed - an engine `id: !type:CreateVariants` is a map, not a hashable id
        key = (item.get("type"), item.get("id")) if isinstance(item, dict) and isinstance(item.get("id"), str) else None
        if key in DROPPED_PROTOTYPES:
            note("Status effects", where, f"dropped {key[0]} `{key[1]}`: replaced by {DROPPED_PROTOTYPES[key]}")
            del doc[i]
            stats[f"{key[0]} {key[1]} dropped"] += 1
    for item in doc:
        if not isinstance(item, dict):
            continue
        if item.get("id") is not None and not isinstance(item.get("id"), str):
            continue  # #Cythisiax Added - engine `id: !type:CreateVariants` entries hold only ids/parents
        kind = item.get("type")
        if kind in KIND_RENAMES:
            item["type"] = KIND_RENAMES[kind]
            stats[f"kind {kind} -> {KIND_RENAMES[kind]}"] += 1
            kind = item["type"]
        if kind == "entity":
            for c in item.get("components") or ():  # #Cythisiax Added - Wizden's Seed and Produce point at a plant entity
                if isinstance(c, dict) and c.get("type") in ("Seed", "Produce") and "seedId" in c:
                    sid = str(c.pop("seedId"))
                    c["plantId"] = SEED_PLANT.get(sid, sid)
                    stats["Seed seedId -> plantId (Wizden botany)"] += 1
            convert_components(item, index, where, smooth, slices)
            add_to_solution_reactions(item, where)  # #Cythisiax Added
            drop_renamed_duplicates(item, where)  # #Cythisiax Added
        if kind == "entity":
            convert_eye_marking_group(item, where)
            convert_part_layer(item, where)
            drop_part_movers(item, where)
            drop_organ_solution_containers(item, where)
            convert_bodyless_doll(item, where)
            convert_ee_action(item, where)
            convert_ee_cabinet(item, where)
            convert_overlay_sprite(item, where)
            drop_organ_sprite_without_state(item, where)
            static_when_anchored(item, where)
            warp_point_location(item, where)
            convert_story_segments(item, where)
            convert_pda_state(item, where)
            damage_container_to_injurable(item, where)
            drop_unknown_injurable_container(item, where)
            pda_sprite_layers(item, where)
            convert_computer_layers(item, where)
            entity_name_not_loc_id(item, where)
            drop_construction_missing_node(item, where)
            toggleable_container_slot(item, where)
            scm_to_inherited_solution(item, where)
            fill_levels_for_own_rsi(item, where)
            destructible_f14_thresholds(item, where)  # #Cythisiax Added
            wizden_field_moves(item, where)  # #Cythisiax Added
        expand_damage_groups(item, where)  # #Cythisiax Added - any prototype kind (reagents, traits, entities)
        marking_fields(item, where)  # #Cythisiax Added
        convert_kind_fields(item, kind, where)
        if kind == "construction":
            convert_construction_text(item, where)
        if kind == "constructionGraph":
            convert_graph_step_names(item, where)
        ctx = {"kind": kind, "reagent": item.get("id") if kind == "reagent" else None}
        walk(item, ctx, where)
    split_mixed_fill_mixins(doc, index, where)  # #Cythisiax Added
    scm_to_solution_entities(doc, index, where)  # #Cythisiax Added
    udder_on_cow_child(doc, index, where)  # #Cythisiax Added


# #Cythisiax Added - a mob inheriting Wizden's MobCow already holds its udder in the SolutionUdder entity its
# SolutionManager lists; an inline `Solution id: udder` (+ producers from the Udder rule) adds a second one, which
# asserts at load. Do what Wizden's goat does: an own `SolutionUdder` child entity, listed by an overriding manager.
def udder_on_cow_child(doc, index: EntityIndex, where: str) -> None:
    ids = {it.get("id") for it in doc if isinstance(it, dict) and isinstance(it.get("id"), str)}
    for i in range(len(doc) - 1, -1, -1):
        item = doc[i]
        if not isinstance(item, dict) or item.get("type") != "entity" or not isinstance(item.get("id"), str):
            continue
        comps = item.get("components")
        if not isinstance(comps, list):
            continue
        par = item.get("parent")
        parents = [str(x) for x in ([par] if isinstance(par, str) else list(par or []))]
        if not any(x == "MobCow" or index.has_comp(x, "HarvestableSolution") and index.has_comp(x, "SolutionManager")
                   for x in parents):
            continue
        sol = next((c for c in comps if isinstance(c, dict) and c.get("type") == "Solution"
                    and str(c.get("id", "")) == "udder"), None)
        if sol is None:
            continue
        moved = [c for c in comps if isinstance(c, dict) and c.get("type") in ("SatiationProduction", "SolutionProducer")]
        sid = f"F14SolutionUdder{item['id']}"
        sol_comps = CommentedSeq([CommentedMap([("type", "Solution"), ("solution", sol.get("solution"))])])
        for c in moved:
            sol_comps.append(c)
        for c in [sol] + moved:
            comps.remove(c)
        comps.append(CommentedMap([("type", "SolutionManager"), ("solutions", CommentedSeq([sid]))]))
        if sid not in ids:
            new_ent = CommentedMap([("type", "entity"), ("parent", "SolutionUdder"), ("id", sid),
                                    ("categories", CommentedSeq(["HideSpawnMenu"])), ("components", sol_comps)])
            new_ent["categories"].fa.set_flow_style()
            doc.insert(i + 1, new_ent)
            ids.add(sid)
        stats["udder on a MobCow child -> own SolutionUdder entity"] += 1


# #Cythisiax Added - a SolutionContainerManager with several solutions (nightstalker: melee venom + milkable udder)
# becomes Wizden's SolutionManager listing one solution entity per solution, the way Wizden's cow holds SolutionUdder.
# Components that act on one solution move onto its entity: SolutionRegeneration (`solution: X`, a field Wizden
# dropped) and an Udder on that solution (hunger-free -> SolutionRegeneration, else SatiationProduction + SolutionProducer).
def scm_to_solution_entities(doc, index: EntityIndex, where: str) -> None:
    # Only mobs whose Udder blocks them, and only leaf entities: a child overriding one of the solutions (a toilet's
    # `Solution id: toilet`) would add it a second time next to the parent's solution entity, which asserts at load.
    ids = {it.get("id") for it in doc if isinstance(it, dict) and isinstance(it.get("id"), str)}
    for i in range(len(doc) - 1, -1, -1):
        item = doc[i]
        if not isinstance(item, dict) or item.get("type") != "entity" or not isinstance(item.get("id"), str):
            continue
        comps = item.get("components")
        if not isinstance(comps, list):
            continue
        scm = next((c for c in comps if isinstance(c, dict) and c.get("type") == "SolutionContainerManager"
                    and set(c) == {"type", "solutions"} and isinstance(c.get("solutions"), dict)
                    and len(c["solutions"]) > 1), None)
        if scm is None:
            continue
        ent = item["id"]
        if not any(isinstance(c, dict) and c.get("type") == "Udder" for c in comps):
            continue
        if any(ent in ps for ps in index.parents.values()):
            note("Solution", f"{where} {ent}", "several solutions on an entity others inherit from: left as is")
            continue
        made = []
        for name, spec in scm["solutions"].items():
            sid = f"F14Solution{ent}{str(name)[:1].upper()}{str(name)[1:]}"
            sol_comps = CommentedSeq([CommentedMap([("type", "Solution"), ("id", str(name)), ("solution", spec)])])
            for c in list(comps):
                if not isinstance(c, dict):
                    continue
                if c.get("type") == "SolutionRegeneration" and str(c.get("solution")) == str(name):
                    comps.remove(c)
                    c.pop("solution")
                    sol_comps.append(c)
                elif c.get("type") == "Udder" and str(c.get("solutionName", "udder")) == str(name):
                    comps.remove(c)
                    gen = CommentedMap([("reagents", CommentedSeq([CommentedMap(
                        [("ReagentId", c.get("reagentId", "Milk")), ("Quantity", c.get("quantityPerUpdate", 25))])]))])
                    delay = c.get("growthDelay", 10)
                    if float(c.get("hungerUsage", 10)) == 0:
                        sol_comps.append(CommentedMap([("type", "SolutionRegeneration"), ("generated", gen),
                                                       ("duration", delay)]))
                    else:
                        sol_comps.append(CommentedMap([("type", "SatiationProduction"), ("producer", "Parent"),
                                                       ("delay", delay), ("satiationUsage", c.get("hungerUsage", 10)),
                                                       ("minimumSatiationThreshold", c.get("minHungerThreshold", "Okay"))]))
                        sol_comps.append(CommentedMap([("type", "SolutionProducer"), ("generated", gen)]))
                    stats["Udder on a multi-solution mob -> its solution entity"] += 1
            if sid not in ids:
                made.append(CommentedMap([("type", "entity"), ("parent", "Solution"), ("id", sid),
                                          ("categories", CommentedSeq(["HideSpawnMenu"])), ("components", sol_comps)]))
                made[-1]["categories"].fa.set_flow_style()
                ids.add(sid)
        idx = comps.index(scm)
        seq = CommentedSeq([f"F14Solution{ent}{str(n)[:1].upper()}{str(n)[1:]}" for n in scm["solutions"]])
        comps[idx] = CommentedMap([("type", "SolutionManager"), ("solutions", seq)])
        for k, m in enumerate(made):
            doc.insert(i + 1 + k, m)
        stats["SolutionContainerManager (several solutions) -> SolutionManager + solution entities"] += 1
        note("Solution", f"{where} {ent}", f"several solutions -> solution entities {', '.join(seq)}")


# #Cythisiax Added - an EE StorageFill mixin (N14StorageFillDomestic) filled whatever storage its user had; Wizden
# fills one named container. A mixin used by closets (entity_storage) and by shelves/cabinets (storagebase) gets a
# `<Id>Storage` twin on storagebase, and the item-storage users take the twin as parent instead.
STORAGE_TWIN = "Storage"


def is_item_storage(ent: str, index: EntityIndex) -> bool:
    return index.has_comp(ent, "Storage") and not index.has_comp(ent, "EntityStorage")


def is_closet_fill_mixin(ent: str, index: EntityIndex) -> bool:
    return ("EntityTableContainerFill" in index.comps.get(ent, ()) and not index.has_comp(ent, "Storage")
            and not index.has_comp(ent, "EntityStorage") and fill_container(ent, index) == ENTITY_STORAGE_CONTAINER)


def split_mixed_fill_mixins(doc, index: EntityIndex, where: str) -> None:
    import copy
    ids = {it.get("id") for it in doc if isinstance(it, dict) and isinstance(it.get("id"), str)}
    for i in range(len(doc) - 1, -1, -1):
        item = doc[i]
        if not isinstance(item, dict) or item.get("type") != "entity" or not isinstance(item.get("id"), str):
            continue
        pid = item["id"]
        parents = item.get("parent")
        plist = parents if isinstance(parents, list) else [parents] if isinstance(parents, str) else []
        # a shelf/cabinet inheriting a closet fill mixin: point it at the mixin's storagebase twin
        if plist and is_item_storage(pid, index):
            for j, par in enumerate(plist):
                if isinstance(par, str) and is_closet_fill_mixin(par, index):
                    if isinstance(parents, list):
                        parents[j] = par + STORAGE_TWIN
                    else:
                        item["parent"] = par + STORAGE_TWIN
                    stats["fill mixin user with item storage -> <mixin>Storage twin"] += 1
        # the mixin itself: emit its twin once some item-storage entity inherits it
        twin_id = pid + STORAGE_TWIN
        if twin_id in ids or not is_closet_fill_mixin(pid, index):
            continue
        children = [c for c, ps in index.parents.items() if pid in ps or twin_id in ps]
        if not any(is_item_storage(c, index) for c in children):
            continue
        twin = copy.deepcopy(item)
        twin["id"] = twin_id
        for c in twin.get("components") or ():
            if isinstance(c, dict) and c.get("type") == "EntityTableContainerFill" and isinstance(c.get("containers"), dict):
                if ENTITY_STORAGE_CONTAINER in c["containers"]:
                    rename_key(c["containers"], ENTITY_STORAGE_CONTAINER, STORAGE_CONTAINER)
        doc.insert(i + 1, twin)
        ids.add(twin_id)
        stats["closet fill mixin -> <mixin>Storage twin for item storage"] += 1


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--root", type=Path, default=DEFAULT_ROOT)
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()

    dropped = apply_drop_list(args.dry_run)
    index = EntityIndex(ready.LIVE_PROTO_ROOTS + [args.root])
    build_seed_map(ready.LIVE_PROTO_ROOTS + [ready.PENDING_ROOT])  # #Cythisiax Added - Wizden botany
    if args.root.resolve() == ready.LIVE_PROTO_ROOTS[1].resolve() and not args.dry_run:
        # Undo the pending-ref marks first so every rule sees the original prototypes; they are redone at the end.
        for path in ready.walk_files(args.root, ".yml"):
            text = path.read_text(encoding="utf-8")
            if pendingref.PREFIX in text or pendingref.NEW in text:
                text = pendingref.strip_marks(text)
                # #Cythisiax Fixed - an unmarked role under "roles: [] # pending-job:" does not parse; re-sync the list first
                if "type: department" in text:
                    text = sync_department_roles_text(text, live_job_ids())[0]
                path.write_text(text, encoding="utf-8", newline="")
    prewarm_comp_index(ready.LIVE_PROTO_ROOTS + [args.root])  # #Cythisiax Added - one parallel parse for all indexes
    smooth = SmoothIndex(ready.LIVE_PROTO_ROOTS + [args.root])
    slices = CompDataIndex(ready.LIVE_PROTO_ROOTS + [args.root], "SliceableFood")
    global MELEE_INDEX, DOH_INDEX, VISUAL_ORGAN_INDEX, TOGGLE_INDEX
    TOGGLE_INDEX = CompDataIndex(ready.LIVE_PROTO_ROOTS + [args.root], "ToggleableVisuals")
    global STACK_INDEX
    STACK_INDEX = CompDataIndex(ready.LIVE_PROTO_ROOTS + [args.root], "Stack")
    global GRAPH_NODES
    GRAPH_NODES = graph_nodes(ready.LIVE_PROTO_ROOTS + [args.root])
    global FTL_KEYS, DAMAGE_CONTAINERS
    FTL_KEYS = ftl_keys()
    DAMAGE_CONTAINERS = pendingref.proto_ids(ready.LIVE_PROTO_ROOTS + [args.root], "damageContainer")
    global SOLUTION_INDEX
    SOLUTION_INDEX = CompDataIndex(ready.LIVE_PROTO_ROOTS + [args.root], "Solution")
    global SCV_INDEX
    SCV_INDEX = CompDataIndex(ready.LIVE_PROTO_ROOTS + [args.root], "SolutionContainerVisuals")
    global PHYSICS_INDEX, TRANSFORM_INDEX
    PHYSICS_INDEX = CompDataIndex(ready.LIVE_PROTO_ROOTS + [args.root], "Physics")
    TRANSFORM_INDEX = CompDataIndex(ready.LIVE_PROTO_ROOTS + [args.root], "Transform")
    global LOC_DATASET_USERS
    LOC_DATASET_USERS = loc_dataset_users(ready.LIVE_PROTO_ROOTS[1:] + [args.root])
    global ADVERT_PACK_USERS  # #Cythisiax Added - packs named by an Advertise
    ADVERT_PACK_USERS = advert_pack_users(ready.LIVE_PROTO_ROOTS + [args.root])
    global SPRITE_INDEX, OVERLAY_EXTRA
    SPRITE_INDEX = CompDataIndex(ready.LIVE_PROTO_ROOTS + [args.root], "Sprite")
    OVERLAY_EXTRA = overlay_extras()
    VISUAL_ORGAN_INDEX = CompDataIndex(ready.LIVE_PROTO_ROOTS + [args.root], "VisualOrgan")
    MELEE_INDEX = CompDataIndex(ready.LIVE_PROTO_ROOTS + [args.root], "MeleeWeapon")
    live_root = args.root.resolve() == ready.LIVE_PROTO_ROOTS[1].resolve()
    global ORGAN_MIXINS
    ORGAN_MIXINS = organ_mixins(ready.LIVE_PROTO_ROOTS + [args.root])
    global ACTION_ROOTS
    ACTION_ROOTS = action_roots(ready.LIVE_PROTO_ROOTS + [args.root])
    DOH_INDEX = CompDataIndex(ready.LIVE_PROTO_ROOTS + [args.root], "DamageOtherOnHit")
    global BLOOD_INDEX, DAMAGE_GROUPS  # #Cythisiax Added
    BLOOD_INDEX = CompDataIndex(ready.LIVE_PROTO_ROOTS + [args.root], "Bloodstream")
    DAMAGE_GROUPS = damage_groups()
    changed, failed = [], []
    for path in sorted(ready.walk_files(args.root, ".yml")):
        rel = path.relative_to(args.root).as_posix()
        text = ready.read_text(path)
        if not any(k in text for k in TRIGGERS) and not any(
                m in FTL_TEXT for m in re.findall(r"^  (?:name|description): ([A-Za-z0-9][A-Za-z0-9-]*)\s*$", text, re.M)):
            continue
        before = sum(stats.values())
        text = text_strip_surgery(text, rel)
        mid = sum(stats.values())
        try:
            doc = make_yaml(False).load(text)
            convert_doc(doc, index, rel, smooth, slices)
        except Exception as exc:  # noqa: BLE001 - log and keep going
            if os.environ.get("F14PORT_TRACE"):  # #Cythisiax Added - debugging aid: show where a file failed
                import traceback
                traceback.print_exc()
            failed.append(f"`{rel}`: {type(exc).__name__}: {exc}".splitlines()[0])
            continue
        if sum(stats.values()) == before:
            continue
        if sum(stats.values()) == mid:
            out = text  # only surgery went: keep the rest of the file byte for byte
        else:
            out = keep_blank_before_docs(keep_original_lines(
                reattach_tag_comments(dump(doc, indented_lists(text)), text), text), text)
        changed.append(rel)
        if not args.dry_run:
            # keep the source's line endings so diffs show only real changes
            raw = path.read_bytes()
            newline = "\r\n" if b"\r\n" in raw[:4096] else "\n"
            path.write_text(out, encoding="utf-8", newline=newline)

    if generated_satiations and not args.dry_run:
        # once promoted the file lives in Content.FT14: merge there so a re-sync never duplicates its ids
        live = REPO / "Content.FT14" / "Resources" / "Prototypes" / SATIATION_OUT
        write_satiations(live if live.exists() else args.root / SATIATION_OUT)
        changed.append(SATIATION_OUT)
    if STRIPPED and not args.dry_run:
        write_strip_log()
    if STEP_KEYS and not args.dry_run and (stats.get("graph step literal name -> generated loc key") or stats.get("graph tag step without name -> generated loc key")):
        write_step_ftl()
    if not args.dry_run:
        write_text_ftl()
        write_story_templates()
    if live_root:
        for k, v in pendingref.run(args.root, [ready.REPO / "Resources/Prototypes"], ready.REPO / "F14Pending/Resources/Prototypes",
                                   args.dry_run).items():
            stats[f"pending-ref: {k}"] += v
        # after pendingref, so a job it commented out (e.g. dead parent) also leaves its department roles
        sync_live_department_roles(args.root, args.dry_run)
        if not args.dry_run:
            prune_overlays()
    write_log(args.root, changed, failed, args.dry_run)
    print(f"{len(changed)} files changed, {len(failed)} failed to parse, {len(dropped)} dropped")
    for k, v in stats.most_common():
        print(f"  {v:5d}  {k}")
    return 0


TRIGGERS = (
    "StorageFill", "type: Food", "type: Drink", "OnUseTimerTrigger", "ToggleableLightVisuals",
    "ProjectileBatteryAmmoProvider", "SatiateThirst", "SatiateHunger", "ChemVomit",
    "ModifyBleedAmount", "MovespeedModifier", "ReagentThreshold", "OrganType",
    "IntegerRangeNumberRNGSelector", "CharacterSpeciesRequirement", "StealTarget",
    "- Food", "- Drink", "type: factionIcon", "Food]", "Food ]", "Drink]",
    "CharacterDepartmentTimeRequirement", "CharacterPlaytimeRequirement",
    "type: Hunger", "type: Thirst", "!type:Genetics", "!type:Knockdown", "!type:PlaySoundEffect",
    "!type:Gib", "!type:ModifyStatusEffect", "!type:ModifyKnockdown", "!type:ModifyParalysis",
    "type: Hypospray", "!type:CreateEntityReactionEffect", "type: IconSmooth", "type: construction", "type: constructionGraph", "!type:PulseBehaviour", "type: GloveHeatResistance", "type: StaminaDamageResistance", "type: Butcherable", "type: SliceableFood", "type: Sharp", "type: Blueprint", "type: ItemBorgModule", "type: MachineBoard", "type: Sericulture", "type: DamageOtherOnHit", "OrganBaseEyes", "type: VisualOrgan", "type: InputMover", "OrganBase", "WALLET", "BaseSpeciesAppearance", "type: department", "bodyPart: Face", "type: InstantAction", "type: Injurable", "damageContainer:", "type: WarpPoint", "storySegments", "type: Pda", "computerLayerBody", "type: stack", "type: stealTargetGroup", "type: radioChannel", "type: traitCategory", "type: metabolizerType", "type: guideEntry", "type: job", "type: reagent", "type: lobbyBackground", "icon:", "type: Construction", "toggleable-clothing", "type: SolutionContainerManager", "anchored: true", "type: dataset", "metabolisms:", "parent: OrganHuman", "type: Sprite", "type: StaticPrice", "type: ItemCabinet", "ItemCabinetVisualLayers", "MutationActionRouting", "id: ActionBase", "type: EntityTargetAction", "type: WorldTargetAction", "enum.EdgeLayer", "type: ToggleableVisuals", "PowerCellSlotVisuals", "StashVisuals", "type: explosion", "naming:", "BANDAGE", "type: vendingMachineInventory", "type: MeleeWeapon", "type: Sprite", "Hypospray", "TrayScanner", "type: StepTriggerImmune", "type: ActivatableUIRequiresLock", "type: DamageUserOnTrigger", "type: LayingDown", "type: seed", "seedId:", "!type:FlammableReaction", "!type:ExtinguishReaction", "!type:TotalDamage", "!type:AddToSolutionReaction", "type: hitscan", "type: HitscanBatteryAmmoProvider", "type: BatteryAmmoProvider", "type: WirelessNetworkConnection", "type: WiredNetworkConnection", "enum.PlantHolderVisuals", "Burn:", "Pierce:", "type: WelderRefinable", "requireHot:", "type: EarthDigging", "type: FlavorProfile", "type: NightVision", "type: WeldingHealable", "type: Battery", "BaseStockPart", "PlantAdjustMutationLevel", "- HumanoidAppearance", "storagebase:", "examineName:", "type: InternalTemperature", "type: Injector", "shader:", "refresh:", "SurgicalInstrument", "enum.ToggleVisuals", "type: PayloadTrigger", *(f"type: {c}" for c in STRIP_COMPONENTS),
    "!type:NocturineNightVision", "type: statusEffect", "type: FrenchieAccent", "type: Muted", *(f"!type:{e}" for e in REAGENT_NAMED_EFFECTS | DROPPED_EFFECTS),
    *(f"type: {c}" for c in SURGERY_COMPONENTS), *(f"!type:{e}" for e in ORGAN_EFFECTS),
    "type: Udder", "type: EggLayer", "type: Advertise", "type: messagePack",  # #Cythisiax Added - wildlife producers and ad packs
)


DROP_LIST = Path(__file__).with_name("drop.txt")


def apply_drop_list(dry: bool) -> list[str]:
    """Delete the files and folders drop.txt names, so a re-sync never revives them."""
    gone = []
    if not DROP_LIST.exists():
        return gone
    for line in DROP_LIST.read_text(encoding="utf-8").splitlines():
        rel = line.split("#", 1)[0].strip()
        if not rel:
            continue
        target = REPO / rel
        if not target.exists():
            continue
        gone.append(rel)
        if not dry:
            if target.is_dir():
                shutil.rmtree(target)
            else:
                target.unlink()
    return gone


def write_log(root: Path, changed: list[str], failed: list[str], dry: bool) -> None:
    out = [
        "# Conversion log",
        "",
        f"Written by `Tools/f14port/convert.py`{' (dry run)' if dry else ''} over `{root.as_posix() if not root.is_relative_to(REPO) else root.relative_to(REPO).as_posix()}`.",
        f"{len(changed)} files rewritten.",
        "",
        "## Rules applied",
        "",
        "| Count | Rule |",
        "|---:|---|",
    ]
    out += [f"| {v} | {k} |" for k, v in stats.most_common()]
    for rule, lines in sorted(notes.items()):
        out += ["", f"## Notes: {rule} ({len(lines)})", ""]
        out += [f"- {line}" for line in lines]
    if failed:
        out += ["", f"## Files that failed to parse ({len(failed)})", ""]
        out += [f"- {line}" for line in failed]
    LOG_PATH.write_text("\n".join(out) + "\n", encoding="utf-8")


if __name__ == "__main__":
    sys.exit(main())
