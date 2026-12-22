#!/usr/bin/env python3
# #Cythisiax Added - rewrites the fork's EE `trait` prototypes into Wizden's trait format (character layer port).
"""Port EE `type: trait` prototypes under --root onto Wizden trait prototypes.

Each trait is checked against its fork original (--source, read only) so nothing the fork had is lost silently:
requirements, categories and functions are ensured present on the port, and anything Wizden has no field for is
printed in the note list at the end of the run.

EE trait shape                                   Wizden trait shape
-----------------------------------------------  -------------------------------------------------
points: N                                        cost: N
category: X                                      category: X (kept when Traits/categories defines X)
requirements: [...]                              requirements: [...] (same !type names, SUPPORTED_REQUIREMENTS)
functions: - !type:TraitAddComponent             specials: - !type:AddComponentSpecial
              components: [...]                              components: [...]
                                                             removeExisting: false
functions: - !type:TraitReplaceComponent         specials: - !type:AddComponentSpecial (Wizden default removeExisting)
functions: - !type:TraitRemoveComponent          specials: - !type:RemoveComponentSpecial
functions: - !type:TraitSpawnEntity             specials: - !type:TraitSpawnEntity   (FT14 JobSpecial, same fields)
             / TraitModifyUnarmed / TraitModifyLanguages / TraitAddArmor
Anything dropped is printed in the note list at the end of the run.

Idempotency: every change is "ensure present". A requirement, special or category is only added when an equal one is
not there yet, and functions/points are only rewritten when they are still in the EE shape. A second run therefore
finds nothing to change and writes nothing.

Usage:
    cmd //c "start /b /wait /affinity FFFF /belownormal python -I Tools/f14port/charlayer.py [--root DIR] [--source DIR] [--dry-run]"
"""

from __future__ import annotations

import argparse
import difflib
import io
import json
import re
import sys
from collections import Counter
from pathlib import Path

from ruamel.yaml import YAML

sys.path.insert(0, str(Path(__file__).resolve().parent))
import pendingref  # noqa: E402  #Cythisiax Added - strip its marks before comparing traits with the fork
from ruamel.yaml.comments import CommentedMap, CommentedSeq
from ruamel.yaml.tag import Tag

REPO = Path(__file__).resolve().parents[2]
DEFAULT_ROOT = REPO / "F14Pending" / "Resources" / "Prototypes"
# The fork's EE prototypes: the source of requirements and functions. Only ever read.
DEFAULT_SOURCE = Path("E:/Codebase/fallout14/Resources/Prototypes")
CATEGORY_SOURCES = [
    REPO / "Resources" / "Prototypes",
    REPO / "Content.FT14" / "Resources" / "Prototypes",
]

stats: Counter[str] = Counter()
notes: list[str] = []

RE_TAG_THEN_KEY = re.compile(r"^( *)- (!type:\w+) ([\w.-]+:.*)$", re.M)
RE_TAG_LINE_COMMENT = re.compile(r"- !type:\w+[ \t]+(#.*?)\s*$", re.M)
RE_SEQ_UNDER_KEY = re.compile(r"^( *)[\w.-]+:[ \t]*\r?\n( *)- ", re.M)
RE_CATEGORY = re.compile(r"^- type: traitCategory\s*\n  id: ([\w.-]+)", re.M)
RE_SPACED_DOC = re.compile(r"\n[ \t]*\r?\n- type: [\w.-]+\r?\n(?:  (?!id:)\S.*\r?\n)*?  id: ([\w.-]+)")
RE_TIGHT_DOC = re.compile(r"(?<=[^\n])\n(?=- type: [\w.-]+\n(?:  (?!id:)\S.*\n)*?  id: ([\w.-]+))")

CHANGED_MARK = "# #Cythisiax Edited - charlayer.py: EE trait converted to Wizden trait format"

# Requirement types the port has a class for (Content.FT14/Shared/_ft14/Roles and the Wizden/FT14 requirement set).
# Anything else is dropped with a note.
SUPPORTED_REQUIREMENTS = {
    "CharacterJobRequirement",
    "CharacterDepartmentRequirement",
    "CharacterTraitRequirement",
    "CharacterSpecialRequirement",
    "CharacterItemGroupRequirement",
    "CharacterLogicOrRequirement",
    "CharacterOverallTimeRequirement",
    "CharacterSpeciesRequirement",
    "CharacterSexRequirement",
    "CharacterGenderRequirement",
    "CharacterWhitelistRequirement",
    "MinPlayersRequirement",
}

# EE functions that map onto Wizden's AddComponentSpecial / RemoveComponentSpecial.
# (Wizden special name, removeExisting value or None for the Wizden default)
FUNCTION_TO_SPECIAL = {
    "TraitAddComponent": ("AddComponentSpecial", False),
    "TraitReplaceComponent": ("AddComponentSpecial", None),
    "TraitRemoveComponent": ("RemoveComponentSpecial", None),
}

# EE functions ported as FT14 JobSpecials of the same name. The listed fields are the ones the JobSpecial reads;
# any other field the EE function had is dropped with a note.
PASSTHROUGH_FUNCTIONS = {
    "TraitSpawnEntity": ("prototypes",),
    "TraitModifyUnarmed": (
        "soundHit", "animation", "heavyAnimationFromLight", "damage", "flatDamageIncrease",
        "rangeModifier", "attackRateModifier", "swingAngle",
    ),
    "TraitModifyLanguages": ("languagesSpoken", "languagesUnderstood"),
    "TraitAddArmor": ("damageModifierSets",),
}


# ---------------------------------------------------------------------------
# YAML helpers (copied from Tools/f14port/convert.py so this script stands alone)
# ---------------------------------------------------------------------------


def indented_lists(text: str) -> bool:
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
        out = "".join(line[2:] if line.startswith("  ") else line for line in out.splitlines(keepends=True))
    return RE_TAG_THEN_KEY.sub(lambda m: f"{m.group(1)}- {m.group(2)}\n{m.group(1)}  {m.group(3)}", out)


def reattach_tag_comments(out: str, original: str) -> str:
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


def keep_blank_before_docs(out: str, original: str) -> str:
    spaced = set(RE_SPACED_DOC.findall(original))
    return RE_TIGHT_DOC.sub(lambda m: "\n\n" if m.group(1) in spaced else "\n", out)


def plain_data(x):
    tag = tag_of(x) if isinstance(x, dict) else None
    if isinstance(x, dict):
        return (tag, {str(k): plain_data(v) for k, v in x.items()})
    if isinstance(x, list):
        return [plain_data(v) for v in x]
    return str(x)


def same(a, b) -> bool:
    return plain_data(a) == plain_data(b)


def to_plain(x):
    """Copies a loaded value into plain dict/list so no comments or shared nodes leak into the port."""
    if isinstance(x, dict):
        # #Cythisiax Fixed - keep `!type:` tags of nested maps (a LogicOr's inner requirements lost theirs)
        name = tag_of(x)
        if name:
            return tagged(name, [(str(k), to_plain(v)) for k, v in x.items()])
        return {str(k): to_plain(v) for k, v in x.items()}
    if isinstance(x, list):
        return [to_plain(v) for v in x]
    return x


def keep_original_lines(out: str, original: str) -> str:
    """Put back source lines ruamel only re-spaced, so diffs show real changes only."""
    src = original.splitlines()
    dst = out.splitlines()
    norm = lambda s: re.sub(r"\s+", "", s)  # noqa: E731
    sm = difflib.SequenceMatcher(None, [norm(s) for s in src], [norm(s) for s in dst], autojunk=False)
    result: list[str] = []
    for op, i1, i2, j1, j2 in sm.get_opcodes():
        result.extend(src[i1:i2] if op == "equal" else dst[j1:j2])
    merged = "\n".join(result) + ("\n" if out.endswith("\n") else "")
    try:
        same_doc = plain_data(make_yaml(False).load(merged)) == plain_data(make_yaml(False).load(out)) and \
            merged.count("!type:") == out.count("!type:")
    except Exception:  # noqa: BLE001
        same_doc = False
    return merged if same_doc else out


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


def load_known_categories(roots: list[Path]) -> set[str]:
    known: set[str] = set()
    for root in roots:
        if not root.exists():
            continue
        for path in root.rglob("*.yml"):
            try:
                text = path.read_text(encoding="utf-8", errors="replace")
            except OSError:
                continue
            if "traitCategory" in text:
                known.update(RE_CATEGORY.findall(text))
    return known


def load_source(root: Path) -> dict[str, CommentedMap]:
    """Maps trait id to its EE original, read from the fork. Commented-out traits are ignored by the YAML parser."""
    index: dict[str, CommentedMap] = {}
    if not root.exists():
        print(f"charlayer: source root does not exist, requirements and functions cannot be restored: {root}")
        return index
    for path in sorted(root.rglob("*.yml")):
        text = path.read_text(encoding="utf-8", errors="replace")
        if "type: trait" not in text:
            continue
        try:
            docs = make_yaml(indented_lists(text)).load(text)
        except Exception as exc:  # noqa: BLE001
            stats["source_parse_errors"] += 1
            notes.append(f"`{path}`: source parse error, its traits are not restored: {exc}")
            continue
        if not isinstance(docs, list):
            continue
        for item in docs:
            if isinstance(item, CommentedMap) and item.get("type") == "trait" and "id" in item:
                index.setdefault(str(item["id"]), item)
    stats["source_traits"] = len(index)
    return index


def short(obj, limit: int = 160) -> str:
    text = json.dumps(plain_data(obj), ensure_ascii=False, default=str)
    return text if len(text) <= limit else text[: limit - 3] + "..."


# ---------------------------------------------------------------------------
# Conversion rules
# ---------------------------------------------------------------------------


def requirement_copy(req, trait_id: str, where: str) -> CommentedMap | None:
    name = tag_of(req) or "?"
    if name not in SUPPORTED_REQUIREMENTS:
        notes.append(f"`{trait_id}` ({where}): requirement dropped, no Wizden equivalent: {name} {short(req)}")
        stats["requirements_dropped"] += 1
        return None
    return tagged(name, [(k, to_plain(v)) for k, v in req.items()])


def convert_function(fn, trait_id: str, where: str) -> list[CommentedMap]:
    name = tag_of(fn) or "?"

    if name in FUNCTION_TO_SPECIAL and "components" in fn:
        special_name, remove_existing = FUNCTION_TO_SPECIAL[name]
        items: list[tuple[str, object]] = [("components", to_plain(fn["components"]))]
        if remove_existing is not None:
            items.append(("removeExisting", remove_existing))
        stats[f"function_{name}_converted"] += 1
        return [tagged(special_name, items)]

    if name in PASSTHROUGH_FUNCTIONS:
        allowed = PASSTHROUGH_FUNCTIONS[name]
        items = []
        for key in fn.keys():
            if key in allowed:
                items.append((key, to_plain(fn[key])))
            else:
                notes.append(f"`{trait_id}` ({where}): {name} field dropped, no Wizden field: {key}")
                stats["function_fields_dropped"] += 1
        stats[f"function_{name}_converted"] += 1
        return [tagged(name, items)]

    notes.append(f"`{trait_id}` ({where}): function dropped, no Wizden equivalent yet: {name} {short(fn)}")
    stats["functions_dropped"] += 1
    return []


# #Cythisiax Added - FTL keys -> value, so a trait only gets a description id its locale actually fills
FTL_KEYS: dict[str, str] = {}
for _root in (REPO / "Content.FT14/Resources/Locale/en-US", REPO / "Resources/Locale/en-US"):
    for _ftl in _root.rglob("*.ftl"):
        # a value may start on the next, indented line (`key =` then `    text`)
        for _m in re.finditer(r"^([A-Za-z][\w-]*)[ \t]*=[ \t]*(.*)\n?((?:[ \t]+\S.*\n?)*)", _ftl.read_text(encoding="utf-8", errors="ignore"), re.M):
            FTL_KEYS.setdefault(_m.group(1), (_m.group(2) + _m.group(3)).strip())


def convert_trait(trait: CommentedMap, where: str, known_categories: set[str],
                  source: dict[str, CommentedMap]) -> bool:
    """Brings one trait to the Wizden shape and restores what the fork had. Returns True when anything changed."""
    changed = False
    trait_id = str(trait.get("id", where))
    src = source.get(trait_id)

    # #Cythisiax Added - EE built a trait's text from `trait-name-<id>` / `trait-description-<id>`; Wizden reads
    # `name` / `description` from the prototype
    if "name" not in trait and isinstance(trait.get("id"), str):
        trait.insert(2, "name", f"trait-name-{trait_id}")
        stats["name_locid_added"] += 1
        changed = True
    desc_key = f"trait-description-{trait_id}"
    if "description" not in trait and isinstance(trait.get("id"), str) and FTL_KEYS.get(desc_key):
        trait.insert(3, "description", desc_key)
        stats["description_locid_added"] += 1
        changed = True

    # points -> cost
    if "points" in trait:
        value = trait["points"]
        del trait["points"]
        if "cost" not in trait:
            trait["cost"] = value
        stats["points_to_cost"] += 1
        changed = True
    elif "cost" not in trait and src is not None and "points" in src:
        trait["cost"] = to_plain(src["points"])
        stats["cost_restored"] += 1
        changed = True

    # category: kept when Wizden defines it, restored from the fork when missing
    category = None
    if "category" in trait:
        category = str(trait["category"])
    elif src is not None and "category" in src:
        category = str(src["category"])
    if category is not None:
        if category in known_categories:
            if "category" not in trait:
                trait["category"] = category
                stats["category_restored"] += 1
                changed = True
        else:
            notes.append(f"`{trait_id}` ({where}): category `{category}` is not defined on Wizden, trait left uncategorized")
            stats["category_dropped"] += 1
            if "category" in trait:
                del trait["category"]
                changed = True

    # requirements: unsupported types are dropped, the fork's supported ones are ensured present
    if "requirements" in trait:
        existing_reqs = trait["requirements"] or []
        kept = CommentedSeq()
        for req in existing_reqs:
            name = tag_of(req) or "?"
            if name in SUPPORTED_REQUIREMENTS:
                kept.append(req)
            else:
                notes.append(f"`{trait_id}` ({where}): requirement dropped, no Wizden equivalent: {name} {short(req)}")
                stats["requirements_dropped"] += 1
        if len(kept) != len(existing_reqs):
            trait["requirements"] = kept
            changed = True
    if src is not None:
        for req in src.get("requirements") or []:
            copied = requirement_copy(req, trait_id, where)
            if copied is None:
                continue
            existing = trait.get("requirements")
            if existing is None:
                trait["requirements"] = CommentedSeq()
                existing = trait["requirements"]
            if not any(same(copied, e) for e in existing):
                existing.append(copied)
                stats["requirements_restored"] += 1
                changed = True

    # functions: converted to specials, each ensured present once
    fns: list = []
    if "functions" in trait:
        fns.extend(list(trait["functions"] or []))
        del trait["functions"]
        changed = True
    if src is not None:
        fns.extend(src.get("functions") or [])
    for fn in fns:
        for special in convert_function(fn, trait_id, where):
            if "specials" not in trait or trait["specials"] is None:
                trait["specials"] = CommentedSeq()
            if not any(same(special, s) for s in trait["specials"]):
                trait["specials"].append(special)
                stats["specials_added"] += 1
                changed = True

    return changed


def process_file(path: Path, root: Path, known_categories: set[str], source: dict[str, CommentedMap],
                 dry_run: bool) -> bool:
    original = path.read_text(encoding="utf-8")
    if "type: trait" not in original:
        return False
    # #Cythisiax Fixed - work on the text without pendingref's marks: a special it commented out (dead spawner)
    # read as missing, was restored from the fork, and the next strip put the old one back beside it. pendingref
    # re-marks the file afterwards (convert.py --root runs it last).
    if pendingref.PREFIX in original or pendingref.NEW in original:
        original = pendingref.strip_marks(original)
    indented = indented_lists(original)
    yaml = make_yaml(indented)
    try:
        docs = yaml.load(original)
    except Exception as exc:  # noqa: BLE001
        stats["parse_errors"] += 1
        notes.append(f"`{path}`: parse error, skipped: {exc}")
        return False
    if not isinstance(docs, list):
        return False

    where = str(path.relative_to(root)).replace("\\", "/")
    file_changed = False
    for item in docs:
        if not isinstance(item, CommentedMap) or item.get("type") != "trait":
            continue
        stats["traits_seen"] += 1
        if convert_trait(item, where, known_categories, source):
            stats["traits_changed"] += 1
            file_changed = True
            item.yaml_add_eol_comment(CHANGED_MARK, "id")

    if not file_changed:
        return False

    out = dump(docs, indented)
    out = reattach_tag_comments(out, original)
    out = keep_blank_before_docs(out, original)
    out = keep_original_lines(out, original)
    if out == original:
        return False
    if not dry_run:
        path.write_text(out, encoding="utf-8", newline="\n")
    stats["files_written" if not dry_run else "files_would_write"] += 1
    return True


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--root", type=Path, default=DEFAULT_ROOT, help="prototype root to rewrite")
    parser.add_argument("--source", type=Path, default=DEFAULT_SOURCE,
                        help="fork EE prototype root to restore requirements and functions from (read only)")
    parser.add_argument("--dry-run", action="store_true", help="report only, write nothing")
    args = parser.parse_args(argv)

    root = args.root if args.root.is_absolute() else (REPO / args.root)
    if not root.exists():
        print(f"charlayer: root does not exist: {root}")
        return 1

    source_root = args.source
    source = load_source(source_root)

    known = load_known_categories(CATEGORY_SOURCES + [root])
    stats["known_categories"] = len(known)

    for path in sorted(root.rglob("*.yml")):
        process_file(path, root, known, source, args.dry_run)

    print("charlayer: counts")
    for key in sorted(stats):
        print(f"  {key}: {stats[key]}")

    print(f"charlayer: notes ({len(notes)}), EE features with no Wizden field, not carried over:")
    for line in notes:
        print(f"  - {line}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
