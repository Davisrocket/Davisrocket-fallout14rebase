#!/usr/bin/env python3
"""F14 port readiness checker.

Decides which YAML prototype files in F14Pending/Resources/Prototypes could be
promoted (moved) into the live Content.FT14/Resources/Prototypes root right now.

A pending file is READY when:
  * every prototype kind it uses is live (a [Prototype] class in live C#),
  * every component it lists is live (a XxxComponent class, or a
    [ComponentProtoName] attribute, in live C#),
  * every !type:Name tag it uses names a class or record in live C#, and
  * every parent it inherits from is either live, or defined in the same file,
    or defined in another pending file that is itself READY.

The last rule is a least fixpoint: files that depend on each other in a cycle
stay BLOCKED, because neither can move without the other.

Usage (from anywhere; paths are derived from this script's location):
    python -I Tools/f14port/ready.py
    python -I Tools/f14port/ready.py --dir Maps/Misfits
    python -I Tools/f14port/ready.py --json out.json --md other.md

Standard library only. The YAML is parsed line by line on purpose: the files
use custom tags such as !type:Foo that PyYAML cannot load.

Limitations: comments are stripped with simple regexes, so a '//' inside a C#
string literal, or a '#' inside a YAML quoted value, can hide text on that line.
"""

from __future__ import annotations

import argparse
import json
import re
import sys
from collections import defaultdict, deque
from dataclasses import dataclass, field
from pathlib import Path

# ---------------------------------------------------------------------------
# Locations
# ---------------------------------------------------------------------------

# Tools/f14port/ready.py -> worktree root is two levels up from the script.
REPO = Path(__file__).resolve().parents[2]

PENDING_ROOT = REPO / "F14Pending" / "Resources" / "Prototypes"

LIVE_PROTO_ROOTS = [
    REPO / "Resources" / "Prototypes",
    REPO / "Content.FT14" / "Resources" / "Prototypes",
]

LIVE_CODE_ROOTS = [
    REPO / "Content.Shared",
    REPO / "Content.Server",
    REPO / "Content.Client",
    REPO / "Content.FT14" / "Shared",
    REPO / "Content.FT14" / "Server",
    REPO / "Content.FT14" / "Client",
    *sorted(p for p in (REPO / "RobustToolbox").glob("Robust.*") if p.is_dir()),
]

DEFAULT_MD = REPO / "docs" / "f14-port" / "readiness.md"

# Build output folders that generated .cs files live in. Skipped when walking.
SKIP_DIR_NAMES = {"bin", "obj"}

# ---------------------------------------------------------------------------
# Regexes for live C#
# ---------------------------------------------------------------------------

RE_CS_BLOCK_COMMENT = re.compile(r"/\*.*?\*/", re.S)
RE_CS_LINE_COMMENT = re.compile(r"//[^\n]*")

# `class XxxComponent` -> component name `Xxx`.
RE_COMPONENT_CLASS = re.compile(r"\bclass\s+(\w+)Component\b")
RE_COMPONENT_PROTO_NAME = re.compile(r'ComponentProtoName\(\s*"([^"]+)"')

# `[Prototype]` or `[Prototype("name")]`, optional extra attributes, then the
# class declaration. Group 1 = attribute arguments, group 2 = class name.
RE_PROTOTYPE_CLASS = re.compile(
    r"\[\s*Prototype\b((?:\"[^\"]*\"|[^\]\"])*)\]"
    # later attributes may hold ']' inside strings, e.g. [DebuggerDisplay("X [{ID}]")]
    r"(?:\s*\[(?:\"[^\"]*\"|[^\]\"])*\])*"
    r"\s*(?:(?:public|internal|sealed|partial|abstract|static|file)\s+)*"
    r"(?:class|record(?:\s+(?:class|struct))?)\s+(\w+)"
)

# Any class or record name. Used for !type:Name targets.
RE_CS_TYPE_NAME = re.compile(r"\b(?:class|record(?:\s+(?:class|struct))?)\s+(\w+)")

# ---------------------------------------------------------------------------
# Regexes and helpers for YAML
# ---------------------------------------------------------------------------

# Top-level prototype item: `- type: kind` at column 0. Also used on stripped
# body text for component entries (`  - type: Name`).
RE_TYPE_ENTRY = re.compile(r"^- type:\s*(\S+)")
RE_COMPONENTS_KEY = re.compile(r"^(\s*)components:\s*$")
RE_NESTED_COMPONENTS_KEY = re.compile(r"^-?\s*added:\s*$")
# Keys whose values are prose or paths, never prototype ids.
RE_TEXT_KEY = re.compile(r"^-?\s*(name|description|desc|suffix|sprite|state|path|texture|rsi|icon|examineMessage|popup|message|text|label|currentLabel):")
RE_PATHLIKE = re.compile(r"\S*/\S*")
RE_ICON_ID = re.compile(r"""^-?\s*icon:\s*["']?[A-Za-z]\w+["']?\s*$""")
# Kinds whose ids other prototypes reference by ProtoId; a reference to one that
# is still pending breaks loading or crashes systems at startup.
REF_KINDS = {
    "entity", "reagent", "tag", "stack", "material", "latheRecipe", "latheCategory",
    "reaction", "construction", "constructionGraph", "entityTable", "damageModifierSet",
    "soundCollection", "startingGear", "accessLevel", "accessGroup",  # #Cythisiax Edited - jobs name access groups
    "npcFaction", "seed", "flavor",
    "metabolizerType", "decal", "tile", "damageType", "damageGroup", "radioChannel",
    "Tag", "species", "dataset", "localizedDataset", "htnCompound", "stealTargetGroup",
    "job", "department", "playTimeTracker", "polymorph", "emote", "alert", "statusEffect",
    "language", "accent",  # batch 5: the port's language system; Corvax `latin` word accent
    "jobIcon",  # #Cythisiax Added - batch 10: fork jobs use Corvax job icons; a missing one crashes the lobby
    # #Cythisiax Added - device network frequencies and link ports (Goob station radio: StationRadio, VinylMusic)
    "deviceFrequency", "sourcePort", "sinkPort",
    # #Cythisiax Added - Corvax loadout kit sets (_ft14/UndecidedLoadout); kits list them by id
    "UndecidedLoadoutBackpackSet",
    # #Cythisiax Added - traits name other traits in requirements (LanguageTribal); Tools/f14port/charlayer.py
    "trait",
    # #Cythisiax Added - Wizden loadouts and groups (Tools/f14port/loadouts.py)
    "loadout", "loadoutGroup",
}
# Reference kinds whose missing ids crash systems at startup or break loading
# (the chemistry guide indexes reagents, stacks and materials directly).
# Missing references to other kinds only produce linter errors, which are
# tracked in lint-baseline.md instead of holding files back.
HARD_REF_KINDS = {
    "reagent", "reaction", "stack", "material", "constructionGraph", "metabolizerType",
    "damageType", "damageGroup", "radioChannel", "seed",
}
RE_TOKEN = re.compile(r"\b[A-Za-z][A-Za-z0-9_]{2,}\b")
RE_FIELD_KEY = re.compile(r"^(id|parent):(.*)$")
RE_BANG_TYPE = re.compile(r"!type:(\w+)")


def strip_yaml_comment(raw: str) -> str:
    """Drop a trailing `# comment` (a '#' at line start or after whitespace)."""
    return re.sub(r"(^|\s)#.*$", "", raw).rstrip()


def clean_scalar(value: str) -> str:
    """Trim whitespace and surrounding quotes from a YAML scalar."""
    return value.strip().strip("'\"").strip()


def parse_inline_list(value: str) -> list[str]:
    """Parse the value of `parent:`: `A`, `[A, B]`, `~`, or empty."""
    value = value.strip()
    if value in ("", "~", "null"):
        return []
    if value.startswith("[") and value.endswith("]"):
        parts = (clean_scalar(p) for p in value[1:-1].split(","))
        return [p for p in parts if p]
    cleaned = clean_scalar(value)
    return [cleaned] if cleaned else []


def read_text(path: Path) -> str:
    # utf-8-sig strips a BOM, which would otherwise hide the first `- type:` line
    return path.read_text(encoding="utf-8-sig", errors="ignore")


def walk_files(root: Path, suffix: str):
    """Yield files with `suffix` under `root`, skipping bin/obj folders."""
    for path in sorted(root.rglob(f"*{suffix}")):
        parts = path.relative_to(root).parts[:-1]
        if any(part in SKIP_DIR_NAMES for part in parts):
            continue
        yield path


# ---------------------------------------------------------------------------
# Parsed structures
# ---------------------------------------------------------------------------


@dataclass
class Item:
    """One top-level prototype in a YAML file."""

    kind: str
    id: str | None = None
    parents: list[str] = field(default_factory=list)
    components: list[str] = field(default_factory=list)
    # #Cythisiax Added - ids made by `id: !type:CreateVariants` (Wizden pipes, etc.)
    variant_ids: list[str] = field(default_factory=list)


@dataclass
class ParsedFile:
    items: list[Item]
    bang_types: set[str]
    # Every identifier-like token in the file (outside comments). Used to find
    # references to ids that only a still-blocked pending file defines.
    tokens: set[str] = field(default_factory=set)


@dataclass
class LiveRegistry:
    """Everything that is live: C# kinds, components, types, and YAML ids."""

    kinds: set[str] = field(default_factory=set)
    components: set[str] = field(default_factory=set)
    type_names: set[str] = field(default_factory=set)
    ids: set[tuple[str, str]] = field(default_factory=set)  # (kind, id)


@dataclass
class FileReport:
    """Readiness data for one pending file."""

    path: str
    items: int
    unknown_kinds: set[str] = field(default_factory=set)
    unknown_components: set[str] = field(default_factory=set)
    unknown_types: set[str] = field(default_factory=set)
    # Parent ids that are not live and not defined in any pending file.
    missing_parents: set[str] = field(default_factory=set)
    # Defining pending file -> parent ids that live there.
    pending_parents: dict[str, set[str]] = field(default_factory=dict)
    # Pending file -> ids it defines that this file mentions (reagents in a
    # reaction, entities in a fill table...). Conservative: any matching token.
    pending_refs: dict[str, set[str]] = field(default_factory=dict)
    # Ids only the fork's shared EE-layer folders define (see scan_source_only).
    source_refs: set[str] = field(default_factory=set)
    ready: bool = False

    @property
    def local_ok(self) -> bool:
        """True when nothing is missing except possibly pending parents."""
        return not (
            self.unknown_kinds
            or self.unknown_components
            or self.unknown_types
            or self.missing_parents
            or self.source_refs
        )


# ---------------------------------------------------------------------------
# Live registry
# ---------------------------------------------------------------------------


def strip_cs_comments(text: str) -> str:
    text = RE_CS_BLOCK_COMMENT.sub("", text)
    return RE_CS_LINE_COMMENT.sub("", text)


def prototype_kind(args: str, class_name: str) -> str | None:
    """Kind of a [Prototype] class: explicit name, else class minus 'Prototype'."""
    explicit = re.match(r'\s*\(\s*"([^"]+)"', args)
    if explicit:
        return explicit.group(1)
    base = class_name[: -len("Prototype")] if class_name.endswith("Prototype") else class_name
    return base[:1].lower() + base[1:] if base else None


def scan_live_code(reg: LiveRegistry) -> int:
    """Fill kinds, components and type names from live C#. Returns file count."""
    files = 0
    for root in LIVE_CODE_ROOTS:
        if not root.is_dir():
            continue
        for path in walk_files(root, ".cs"):
            files += 1
            text = strip_cs_comments(read_text(path))
            # #Cythisiax Edited - the engine drops a Client/Server/Shared prefix from component names (ComponentFactory)
            for cname in RE_COMPONENT_CLASS.findall(text):
                reg.components.add(cname)
                for prefix in ("Client", "Server", "Shared"):
                    if cname.startswith(prefix) and len(cname) > len(prefix):
                        reg.components.add(cname[len(prefix):])
            reg.components.update(RE_COMPONENT_PROTO_NAME.findall(text))
            reg.type_names.update(RE_CS_TYPE_NAME.findall(text))
            for args, class_name in RE_PROTOTYPE_CLASS.findall(text):
                kind = prototype_kind(args, class_name)
                if kind:
                    reg.kinds.add(kind)
    return files


def scan_live_prototypes(reg: LiveRegistry) -> int:
    """Fill live (kind, id) pairs from the live YAML roots. Returns file count."""
    files = 0
    for root in LIVE_PROTO_ROOTS:
        if not root.is_dir():
            continue
        for path in walk_files(root, ".yml"):
            files += 1
            text = read_text(path)
            # #Cythisiax Added - tags Wizden YAML already uses are valid even when no C# class has the name
            # (the NPC blackboard's !type:Bool / !type:Single map to serializer aliases, not classes)
            if root == REPO / "Resources" / "Prototypes":  # Wizden's own YAML only, not live fork files
                reg.type_names.update(RE_BANG_TYPE.findall(text))
            for item in parse_prototype_file(text).items:
                if item.id:
                    reg.ids.add((item.kind, item.id))
                for vid in item.variant_ids:  # #Cythisiax Added
                    reg.ids.add((item.kind, vid))
    return files


def build_live_registry() -> tuple[LiveRegistry, int, int]:
    reg = LiveRegistry()
    code_files = scan_live_code(reg)
    yaml_files = scan_live_prototypes(reg)
    return reg, code_files, yaml_files


# ---------------------------------------------------------------------------
# YAML parsing (line based)
# ---------------------------------------------------------------------------


def parse_prototype_file(text: str) -> ParsedFile:
    """Parse top-level prototypes, their ids, parents and components.

    * Top-level items start with `- type: kind` at column 0.
    * `id:` and `parent:` are read at indent 2 (the item's own keys).
    * `parent:` may be inline (`[A, B]`) or a block list below it.
    * Components are `- type: Name` entries under a `components:` key. The
      entries are the list items at the indent of the first one found, so
      deeper nested lists are ignored.
    """
    items: list[Item] = []
    bang_types: set[str] = set()
    tokens: set[str] = set()
    current: Item | None = None
    comp_indent: int | None = None  # indent of the open `components:` key
    nested_key: int | None = None  # indent of a nested component list key (`added:`)
    nested_entry: int | None = None  # indent of its `- type:` entries
    entry_indent: int | None = None  # indent of its `- type:` entries
    parent_list = False  # reading a block-style `parent:` list
    variant_parent = False  # inside `parent: !type:CreateVariants`
    variant_values: str | None = None  # accumulating a multi-line `values: [...]`
    variant_id = False  # #Cythisiax Added - inside `id: !type:CreateVariants`

    # Some files indent the whole top-level list (`  - type: entity`). Use the
    # indent of the first list item as the base and dedent every line by it.
    lines = text.splitlines()
    base = 0
    for raw in lines:
        probe = strip_yaml_comment(raw)
        if probe.strip():
            stripped = probe.lstrip(" ")
            if stripped.startswith("- "):
                base = len(probe) - len(stripped)
            break
    if base:
        prefix = " " * base
        lines = [l[base:] if l.startswith(prefix) else l.lstrip(" ") for l in lines]

    for raw in lines:
        line = strip_yaml_comment(raw)
        if not line.strip():
            continue
        bang_types.update(RE_BANG_TYPE.findall(line))
        # #Cythisiax Edited - batch 10: a bare id after `icon:` is a prototype reference (a job's jobIcon), not a sprite
        if not RE_TEXT_KEY.match(line.strip()) or RE_ICON_ID.match(line.strip()):
            # drop path-like values (sprites, sounds) before collecting tokens
            tokens.update(RE_TOKEN.findall(RE_PATHLIKE.sub(" ", line)))

        top = RE_TYPE_ENTRY.match(line)
        if top:
            current = Item(kind=top.group(1))
            items.append(current)
            comp_indent = entry_indent = None
            parent_list = variant_parent = False
            variant_values = None
            continue
        if current is None:
            continue

        indent = len(line) - len(line.lstrip(" "))
        body = line.strip()

        # Inside a components block: collect entries, skip everything nested
        # except component lists a component carries for later (`added:`, as in ComponentMutation).
        if comp_indent is not None:
            if indent > comp_indent or (indent == comp_indent and body.startswith("- ")):
                entry = RE_TYPE_ENTRY.match(body)
                if nested_key is not None and (indent < nested_key or (indent == nested_key and not body.startswith("- "))):
                    nested_key = nested_entry = None
                if entry:
                    if entry_indent is None:
                        entry_indent = indent
                    if indent == entry_indent:
                        current.components.append(entry.group(1))
                    elif nested_key is not None:
                        if nested_entry is None:
                            nested_entry = indent
                        if indent == nested_entry:
                            current.components.append(entry.group(1))
                elif RE_NESTED_COMPONENTS_KEY.match(body):
                    # #Cythisiax Added - mutation `added:` lists name components the engine must know
                    nested_key, nested_entry = indent, None
                continue
            comp_indent = entry_indent = None  # block ended; handle this line below
            nested_key = nested_entry = None

        # `parent: !type:CreateVariants` + `values: [A, B, ...]` (may span lines):
        # every value is a parent the engine must resolve.
        if variant_values is not None:
            variant_values += " " + body
            if "]" in body:
                inner = variant_values.split("[", 1)[-1].split("]", 1)[0]
                current.parents.extend(clean_scalar(v) for v in inner.split(",") if clean_scalar(v))
                variant_values = None
            continue
        # #Cythisiax Added - `id: !type:CreateVariants` + `values: [A, B]`: each value is an id this item defines
        if variant_id and indent > 2:
            if body.startswith("values:"):
                current.variant_ids.extend(parse_inline_list(body[len("values:"):].strip()))
            continue
        variant_id = False
        if variant_parent and indent > 2:
            if body.startswith("values:"):
                rest = body[len("values:"):].strip()
                if rest.startswith("[") and "]" not in rest:
                    variant_values = rest
                elif rest.startswith("["):
                    current.parents.extend(parse_inline_list(rest))
                else:
                    parent_list = True
            continue
        variant_parent = False

        if parent_list:
            if body.startswith("- "):
                current.parents.extend(p for p in [clean_scalar(body[2:])] if p)
                continue
            parent_list = False

        comps = RE_COMPONENTS_KEY.match(line)
        if comps:
            comp_indent = len(comps.group(1))
            entry_indent = None
            continue

        if indent == 2:
            key = RE_FIELD_KEY.match(body)
            if key:
                name, value = key.group(1), key.group(2).strip()
                if name == "id" and value.startswith("!type:CreateVariants"):  # #Cythisiax Added
                    variant_id = True
                elif name == "id":
                    current.id = clean_scalar(value) or None
                elif value == "":
                    parent_list = True
                elif value.startswith("!type:"):
                    variant_parent = True
                else:
                    current.parents.extend(parse_inline_list(value))

    return ParsedFile(items=items, bang_types=bang_types, tokens=tokens)


# ---------------------------------------------------------------------------
# Readiness analysis
# ---------------------------------------------------------------------------


HOLD_FILE = Path(__file__).resolve().parent / "hold.txt"


def load_hold() -> set[str]:
    """Files that must stay pending regardless of readiness (see hold.txt)."""
    if not HOLD_FILE.exists():
        return set()
    lines = (line.split("#", 1)[0].strip() for line in HOLD_FILE.read_text(encoding="utf-8").splitlines())
    return {line for line in lines if line}


FORK_DIRS = {"_Misfits", "_Nuclear14", "_f14", "_ft14"}


def scan_source_only(source: Path, reg: LiveRegistry, pending: dict[str, ParsedFile]) -> dict[str, str]:
    """Reference-kind ids the fork defines outside its own folders and nobody live or pending defines.

    These came from the shared EE-layer folders that are not being ported; a
    file that names one depends on data that has to be extracted first.
    """
    pending_ids = {(i.kind, i.id) for parsed in pending.values() for i in parsed.items if i.id}
    # #Cythisiax Added - live items pendingref.py commented out (they wait on pending ids) still exist: pendingref
    # restores them once their targets go live, so they are not missing EE-layer data
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import pendingref  # local import: pendingref imports this module
    for path in walk_files(REPO / "Content.FT14" / "Resources" / "Prototypes", ".yml"):
        text = read_text(path)
        if pendingref.PREFIX in text:
            pending_ids |= {(i.kind, i.id) for i in parse_prototype_file(pendingref.strip_marks(text)).items if i.id}
    found: dict[str, str] = {}
    for path in walk_files(source, ".yml"):
        rel = path.relative_to(source).as_posix()
        if rel.split("/", 1)[0] in FORK_DIRS:
            continue
        try:
            parsed = parse_prototype_file(read_text(path))
        except Exception:  # noqa: BLE001
            continue
        for item in parsed.items:
            key = (item.kind, item.id)
            # #Cythisiax Edited - kinds Wizden does not load (EE `seed`) are never what a live reference resolves to
            if item.id and item.kind in HARD_REF_KINDS and item.kind in reg.kinds and key not in reg.ids and key not in pending_ids:
                found.setdefault(item.id, rel)
    return found


def analyse(reg: LiveRegistry, pending: dict[str, ParsedFile],
            source_only: dict[str, str] | None = None) -> tuple[dict[str, FileReport], set[str]]:
    """Check every pending file and compute the READY set (least fixpoint)."""
    # Index every pending definition: (kind, id) -> first file that defines it.
    defined: dict[tuple[str, str], str] = {}
    for rel, parsed in pending.items():
        for item in parsed.items:
            if item.id:
                defined.setdefault((item.kind, item.id), rel)

    # Any-kind id index, for the conservative reference check.
    # Token -> [(kind, defining pending file)] for reference-style kinds. Kind-
    # aware: an id that is live as a tag does not make a pending graph live.
    pending_refs_by_tok: dict[str, list[tuple[str, str]]] = {}
    for (kind, pid), rel in defined.items():
        # #Cythisiax Edited - a pending id of a kind Wizden does not load (EE `seed`, now plant entities) can never be
        # what a live reference resolves to, so it does not block (bread's `banana` flavour is not the banana seed)
        if kind in HARD_REF_KINDS and kind in reg.kinds and (kind, pid) not in reg.ids:
            pending_refs_by_tok.setdefault(pid, []).append((kind, rel))

    # #Cythisiax Added - kinds whose files resolve some soft references at startup: construction graphs
    # resolve their node entities (client construction menu), species their mobs and name datasets (server userdb).
    startup_refs = {"constructionGraph": {"entity"}, "species": {"entity", "dataset", "localizedDataset"}}
    pending_soft_by_tok: dict[str, list[tuple[str, str]]] = {}
    for (kind, pid), rel in defined.items():
        if kind in {k for ks in startup_refs.values() for k in ks} and (kind, pid) not in reg.ids:
            pending_soft_by_tok.setdefault(pid, []).append((kind, rel))

    reports: dict[str, FileReport] = {}
    for rel, parsed in pending.items():
        own = {(i.kind, i.id) for i in parsed.items if i.id}
        hard_here = {k for i in parsed.items for k in startup_refs.get(i.kind, ())}

        rep = FileReport(path=rel, items=len(parsed.items))
        rep.unknown_kinds = {i.kind for i in parsed.items if i.kind not in reg.kinds}
        rep.unknown_components = {
            c for i in parsed.items for c in i.components if c not in reg.components
        }
        rep.unknown_types = {t for t in parsed.bang_types if t not in reg.type_names}

        for item in parsed.items:
            for parent in item.parents:
                key = (item.kind, parent)
                if key in reg.ids or key in own:
                    continue  # live, or defined in this same file
                owner = defined.get(key)
                if owner is None:
                    rep.missing_parents.add(parent)
                else:
                    rep.pending_parents.setdefault(owner, set()).add(parent)
        for tok in parsed.tokens:
            if source_only and tok in source_only and tok not in {pid for (_, pid) in own}:
                rep.source_refs.add(f"{tok} ({source_only[tok]})")
            for kind, owner in pending_refs_by_tok.get(tok, ()):
                if owner != rel and (kind, tok) not in own:
                    rep.pending_refs.setdefault(owner, set()).add(tok)
            for kind, owner in pending_soft_by_tok.get(tok, ()):
                if kind in hard_here and owner != rel and (kind, tok) not in own:
                    rep.pending_refs.setdefault(owner, set()).add(tok)
        reports[rel] = rep

    # Greatest fixpoint: start from every locally clean file and drop any file
    # that inherits from or references a pending file outside the set. Files
    # that reference each other (factions <-> radio channels) move together.
    hold = load_hold()
    for rel in hold & reports.keys():
        reports[rel].unknown_kinds.add("held in Tools/f14port/hold.txt")
    ready: set[str] = {rel for rel, rep in reports.items() if rep.local_ok}
    changed = True
    while changed:
        changed = False
        for rel in list(ready):
            rep = reports[rel]
            if any(dep not in ready for dep in rep.pending_parents) or \
                    any(dep not in ready for dep in rep.pending_refs):
                ready.discard(rel)
                changed = True

    for rel, rep in reports.items():
        rep.ready = rel in ready
    return reports, ready


def blocker_labels(rep: FileReport, ready: set[str]) -> set[str]:
    """Human-readable reasons a file is blocked (empty for READY files)."""
    labels = {f"kind {k}" for k in rep.unknown_kinds}
    labels |= {f"component {c}" for c in rep.unknown_components}
    labels |= {f"!type:{t}" for t in rep.unknown_types}
    labels |= {f"parent {p} (not defined)" for p in rep.missing_parents}
    labels |= {f"ref {r} [EE-layer]" for r in sorted(rep.source_refs)[:3]}
    for dep, parents in rep.pending_parents.items():
        if dep not in ready:
            labels |= {f"parent {p} (in {dep})" for p in parents}
    for dep, refs in rep.pending_refs.items():
        if dep not in ready:
            labels |= {f"ref {r} (in {dep})" for r in sorted(refs)[:3]}
    return labels


def reachable(start: set[str], dependents: dict[str, set[str]]) -> set[str]:
    """Files that are blocked by `start`, directly or through other files."""
    seen = set(start)
    queue = deque(start)
    while queue:
        current = queue.popleft()
        for nxt in dependents.get(current, ()):
            if nxt not in seen:
                seen.add(nxt)
                queue.append(nxt)
    return seen


def rank_blockers(reports: dict[str, FileReport], ready: set[str], scope: set[str]) -> list[dict]:
    """Rank blockers by how many in-scope files they block.

    `direct` counts files whose own report names the blocker. `transitive`
    also counts files that wait on those files through pending parents.
    """
    direct: dict[str, set[str]] = defaultdict(set)
    dependents: dict[str, set[str]] = defaultdict(set)
    for rel, rep in reports.items():
        for dep in rep.pending_parents:
            dependents[dep].add(rel)
        if rel in ready:
            continue
        for label in blocker_labels(rep, ready):
            direct[label].add(rel)

    rows = []
    for label, files in direct.items():
        direct_in = files & scope
        if not direct_in:
            continue
        transitive_in = reachable(files, dependents) & scope
        rows.append({
            "blocker": label,
            "transitive": len(transitive_in),
            "direct": len(direct_in),
            "direct_files": sorted(direct_in),
        })
    rows.sort(key=lambda r: (-r["transitive"], -r["direct"], r["blocker"]))
    return rows


# ---------------------------------------------------------------------------
# Output
# ---------------------------------------------------------------------------


def render_markdown(
    scope_label: str,
    reg: LiveRegistry,
    reports: dict[str, FileReport],
    ready: set[str],
    scope: set[str],
    blockers: list[dict],
    code_files: int,
    yaml_files: int,
) -> str:
    in_scope_ready = sorted(r for r in scope if r in ready)
    in_scope_blocked = sorted(r for r in scope if r not in ready)
    only_pending = [
        r for r in in_scope_blocked if reports[r].local_ok
    ]

    out: list[str] = []
    add = out.append
    add("# F14 pending prototype readiness")
    add("")
    add(f"Scope: `F14Pending/Resources/Prototypes/{scope_label}`" if scope_label else "Scope: all of `F14Pending/Resources/Prototypes`")
    add("Regenerate: `python -I Tools/f14port/ready.py` (from the worktree root).")
    add("")
    add("## Summary")
    add("")
    add(f"- Pending files in scope: {len(scope)}")
    add(f"- **READY: {len(in_scope_ready)}**")
    add(f"- **Blocked: {len(in_scope_blocked)}**")
    add(f"- Blocked only by other pending files (cycle or chain): {len(only_pending)}")
    add(f"- Live C# scanned: {code_files} files; live YAML scanned: {yaml_files} files")
    add(f"- Live registry: {len(reg.kinds)} prototype kinds, {len(reg.components)} components, "
        f"{len(reg.type_names)} !type targets, {len(reg.ids)} live prototype ids")
    add("")

    add(f"## READY files ({len(in_scope_ready)})")
    add("")
    if in_scope_ready:
        out.extend(f"- `{r}`" for r in in_scope_ready)
    else:
        add("_None._")
    add("")

    add("## Blockers, ranked")
    add("")
    add("`Blocks` counts in-scope files that wait on the blocker, directly or through pending parents. "
        "`Direct` counts only the files that name it.")
    add("")
    if blockers:
        add("| # | Blocker | Blocks | Direct |")
        add("|---|---|---:|---:|")
        for n, row in enumerate(blockers, 1):
            add(f"| {n} | {row['blocker']} | {row['transitive']} | {row['direct']} |")
    else:
        add("_No blockers._")
    add("")

    add(f"## Blocked files ({len(in_scope_blocked)})")
    add("")
    for rel in in_scope_blocked:
        rep = reports[rel]
        labels = sorted(blocker_labels(rep, ready))
        add(f"- `{rel}` ({rep.items} items): " + "; ".join(labels))
    add("")
    return "\n".join(out)


def build_json(
    scope_label: str,
    reg: LiveRegistry,
    reports: dict[str, FileReport],
    ready: set[str],
    scope: set[str],
    blockers: list[dict],
) -> dict:
    files = {}
    for rel in sorted(scope):
        rep = reports[rel]
        files[rel] = {
            "ready": rep.ready,
            "items": rep.items,
            "blockers": sorted(blocker_labels(rep, ready)),
            "unknown_kinds": sorted(rep.unknown_kinds),
            "unknown_components": sorted(rep.unknown_components),
            "unknown_types": sorted(rep.unknown_types),
            "missing_parents": sorted(rep.missing_parents),
            "pending_parents": {k: sorted(v) for k, v in sorted(rep.pending_parents.items())},
        }
    return {
        "scope": scope_label,
        "summary": {
            "files": len(scope),
            "ready": sum(1 for r in scope if r in ready),
            "blocked": sum(1 for r in scope if r not in ready),
            "live_kinds": len(reg.kinds),
            "live_components": len(reg.components),
            "live_type_names": len(reg.type_names),
            "live_ids": len(reg.ids),
        },
        "ready": sorted(r for r in scope if r in ready),
        "blockers": blockers,
        "files": files,
    }


# ---------------------------------------------------------------------------
# Entry point
# ---------------------------------------------------------------------------


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Report which F14Pending prototype files are ready to promote.")
    parser.add_argument("--dir", default="", help="only report files under this subfolder of F14Pending/Resources/Prototypes")
    parser.add_argument("--source", type=Path, metavar="DIR",
                        help="the fork's full Resources/Prototypes; ids defined only there (shared EE-layer folders) count as missing")
    parser.add_argument("--json", type=Path, metavar="OUT", help="also write machine-readable results to OUT")
    parser.add_argument("--md", type=Path, default=DEFAULT_MD, help=f"markdown report path (default: {DEFAULT_MD.relative_to(REPO).as_posix()})")
    args = parser.parse_args(argv)

    if not PENDING_ROOT.is_dir():
        print(f"error: pending root not found: {PENDING_ROOT}", file=sys.stderr)
        return 1

    prefix = args.dir.replace("\\", "/").strip("/")
    scope_label = prefix

    reg, code_files, yaml_files = build_live_registry()

    # Parse every pending file so cross-file parents resolve, even when --dir
    # restricts what is reported.
    pending = {
        path.relative_to(PENDING_ROOT).as_posix(): parse_prototype_file(read_text(path))
        for path in walk_files(PENDING_ROOT, ".yml")
    }
    source_only = scan_source_only(args.source, reg, pending) if args.source else {}
    reports, ready = analyse(reg, pending, source_only)

    scope = {
        rel for rel in reports
        if not prefix or rel == prefix or rel.startswith(prefix + "/")
    }
    if not scope:
        print(f"error: no pending files under --dir {prefix!r}", file=sys.stderr)
        return 1

    blockers = rank_blockers(reports, ready, scope)
    markdown = render_markdown(scope_label, reg, reports, ready, scope, blockers, code_files, yaml_files)

    args.md.parent.mkdir(parents=True, exist_ok=True)
    args.md.write_text(markdown, encoding="utf-8", newline="\n")

    if args.json:
        data = build_json(scope_label, reg, reports, ready, scope, blockers)
        args.json.parent.mkdir(parents=True, exist_ok=True)
        args.json.write_text(json.dumps(data, indent=2), encoding="utf-8", newline="\n")

    in_ready = sum(1 for r in scope if r in ready)
    print(f"scope: {prefix or '(all)'}  files: {len(scope)}  ready: {in_ready}  blocked: {len(scope) - in_ready}")
    print(f"live registry: {len(reg.kinds)} kinds, {len(reg.components)} components, "
          f"{len(reg.type_names)} !type targets, {len(reg.ids)} ids")
    print("top blockers:")
    for row in blockers[:10]:
        print(f"  {row['transitive']:5}  {row['blocker']}")
    print(f"wrote {args.md}")
    if args.json:
        print(f"wrote {args.json}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
