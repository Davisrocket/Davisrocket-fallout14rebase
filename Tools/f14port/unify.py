#!/usr/bin/env python3
# #Cythisiax Added - part of the F14 -> Wizden port tooling (docs/f14-port/PLAN.md).
"""Merge every origin folder of the fork (_Misfits, _Nuclear14, _N14, _NC, _f14, Corvax, _Goobstation, ...)
into one `_ft14` folder, in Content.FT14 and F14Pending alike, and rewrite what points at moved files.

- Code: <side>/<origin>/X -> <side>/_ft14/X; namespaces Content.<Side>.<origin>. -> Content.<Side>._ft14.
- Prototypes: Prototypes/<origin>/X and Prototypes/_ft14/Vendored/<origin or EE folder>/X -> Prototypes/_ft14/X;
  Prototypes/Maps/<Misfits|N14>/X -> Prototypes/_ft14/Maps/X.
- Locale: en-US/<origin>/X -> en-US/_ft14/X.
- Assets: Textures|Audio|ServerInfo/<origin or EE folder>/X -> .../_ft14/X; Maps/<Misfits|N14>/X -> Maps/_ft14/X;
  Resources/_Misfits/X -> Resources/_ft14/X. An .rsi folder moves as one unit.
- Two origins with the same target name: the higher-priority origin keeps it, the other gets `_<tag>`
  (hats.yml + hats_n14.yml). Decisions are kept in unify-map.tsv so every run, and every re-sync, maps alike.
- Asset paths (rooted /Textures/... or unrooted sprite paths), namespaces, hold.txt and drop.txt are rewritten.

Idempotent: on a unified tree it changes nothing. Re-sync: copy the fork folders into F14Pending as before,
run extract.py, then this, then convert.py / nubody.py / ready.py.

Usage: python -I Tools/f14port/unify.py [--dry-run]
"""
from __future__ import annotations

import argparse
import re
import shutil
import sys
from collections import defaultdict
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
TREES = [REPO / "Content.FT14", REPO / "F14Pending"]
MANIFEST = Path(__file__).with_name("unify-map.tsv")
TARGET = "_ft14"

# Origin folder -> suffix tag. Order is priority: earlier keeps the plain name on a clash.
ORIGINS: dict[str, str] = {
    "_ft14": "ft14", "_Misfits": "misfits", "Misfits": "misfits", "_Nuclear14": "n14", "_N14": "n14", "N14": "n14",
    "_NC": "nc", "_f14": "f14", "Corvax": "corvax", "_Corvax": "corvax", "DeltaV": "deltav",
    "Nyanotrasen": "nyano", "EstacaoPirata": "ep", "_Goobstation": "goob", "_NF": "nf", "_RMC14": "rmc",
    "_RMC": "rmc", "_Shitmed": "shitmed", "_BPL14": "bpl", "_MultiZ": "multiz", "SimpleStation14": "ss14",
    "_Arcadis": "arcadis", "_Forge": "forge",
}
EE_TAG = "ee"  # plain EE-layer folders (Textures/Clothing, Vendored/Entities...) rank after every origin
PRIORITY = {tag: i for i, tag in enumerate(dict.fromkeys(list(ORIGINS.values()) + [EE_TAG]))}
CODE_ORIGINS = {"_Misfits", "_NC", "_N14", "_Nuclear14", "_f14"}
ASSET_KINDS = ("Textures", "Audio", "ServerInfo", "Maps", "Top")
TEXT_EXT = {".yml", ".yaml", ".ftl", ".xml", ".cs", ".xaml", ".json", ".txt", ".md", ".swsl", ".toml"}
SKIP_TEXT = {"meta.json"}


# ---------------------------------------------------------------------------- mapping

def split_origin(rel: str, allow_ee: bool) -> tuple[str, str] | None:
    """(tag, rest) for a path whose first segment is an origin (or, if allowed, a plain EE folder)."""
    head, _, rest = rel.partition("/")
    if head in ORIGINS:
        return ORIGINS[head], rest
    if allow_ee and rest:
        return EE_TAG, rel
    return None


def target_of(kind: str, rel: str) -> tuple[str, str] | None:
    """(tag, unsuffixed new rel) for a unit, or None when it is already unified / not ours to move."""
    if kind == "Code":  # rel = Side/<origin>/rest
        side, _, rest = rel.partition("/")
        head, _, tail = rest.partition("/")
        if head in CODE_ORIGINS:
            return ORIGINS[head], f"{side}/{TARGET}/{tail}"
        return None
    if kind == "Locale":  # rel under the locale root, e.g. en-US/_Misfits/x.ftl
        lang, _, rest = rel.partition("/")
        so = split_origin(rest, allow_ee=False)
        if so and so[0] != "ft14":
            return so[0], f"{lang}/{TARGET}/{so[1]}"
        return None
    if kind == "Prototypes":
        if rel.startswith("Maps/"):
            so = split_origin(rel[len("Maps/"):], allow_ee=False)
            return (so[0], f"{TARGET}/Maps/{so[1]}") if so else None
        so = split_origin(rel, allow_ee=False)
        if not so:
            return None
        tag, rest = so
        if tag == "ft14":
            if not rest.startswith("Vendored/"):
                return None
            inner = split_origin(rest[len("Vendored/"):], allow_ee=True)
            if inner is None:  # a file right under Vendored/
                inner = (EE_TAG, rest[len("Vendored/"):])
            tag, rest = inner
        return tag, f"{TARGET}/{rest}"
    if kind == "Maps":
        so = split_origin(rel, allow_ee=False)
        return (so[0], f"{TARGET}/{so[1]}") if so and so[0] != "ft14" else None
    if kind == "Top":  # Resources/_Misfits/...
        so = split_origin(rel, allow_ee=False)
        return (so[0], f"{TARGET}/{so[1]}") if so and so[0] != "ft14" else None
    # Textures / Audio / ServerInfo
    # #Cythisiax Added - Wizden UI themes read slot icons from /Textures/Interface/<theme>/Slots only (wallet slot)
    if kind == "Textures" and re.match(r"Interface/[^/]+/Slots/", rel):
        return None
    so = split_origin(rel, allow_ee=True)
    if not so or so[0] == "ft14":
        return None
    return so[0], f"{TARGET}/{so[1]}"


# Origin folders nested deeper (Ammunition/Boxes/_Misfits, Audio/_Nuclear14/N14/...). Bare "Misfits" is left alone:
# below the top it names things (Logo/Misfits).
NESTED = {k for k in ORIGINS if k.startswith("_") and k != "_ft14"} | {"N14", "Corvax", "DeltaV", "Nyanotrasen",
                                                                       "EstacaoPirata", "SimpleStation14"}


def flatten(rel: str) -> tuple[str | None, str]:
    """Drops origin folders below the top; returns the first dropped origin's tag and the new path."""
    parts = rel.split("/")
    keep, tag = [parts[0]], None
    for part in parts[1:-1]:
        if part in NESTED:
            tag = tag or ORIGINS.get(part, ORIGINS.get("_" + part, EE_TAG))
            continue
        keep.append(part)
    keep.append(parts[-1])
    return tag, "/".join(keep)


def kind_roots(tree: Path) -> list[tuple[str, Path]]:
    res = tree / "Resources"
    roots = [("Code", tree), ("Locale", res / "Locale"), ("Prototypes", res / "Prototypes"),
             ("Maps", res / "Maps"), ("Top", res)]
    roots += [(k, res / k) for k in ("Textures", "Audio", "ServerInfo")]
    return roots


def units(kind: str, root: Path):
    """Relative unit paths under a kind root: files, with .rsi folders as one unit."""
    if not root.is_dir():
        return
    if kind == "Code":
        for side in ("Server", "Shared", "Client"):
            base = root / side
            if base.is_dir():
                for p in base.rglob("*"):
                    if p.is_file():
                        yield p.relative_to(root).as_posix()
        return
    if kind == "Top":
        for head in root.iterdir():
            if head.is_dir() and head.name in ORIGINS:
                for p in head.rglob("*"):
                    if p.is_file():
                        yield p.relative_to(root).as_posix()
        return
    for p in root.rglob("*"):
        if p.is_dir() and p.suffix == ".rsi":
            yield p.relative_to(root).as_posix()
        elif p.is_file() and not any(part.endswith(".rsi") for part in p.relative_to(root).parts[:-1]):
            yield p.relative_to(root).as_posix()


def suffixed(rel: str, tag: str, n: int) -> str:
    path = Path(rel)
    label = tag if n == 1 else f"{tag}{n}"
    name = path.name
    for ext in (".xaml.cs", ".rsi", ".swsl", path.suffix):
        if ext and name.endswith(ext):
            return (path.parent / f"{name[: -len(ext)]}_{label}{ext}").as_posix()
    return (path.parent / f"{name}_{label}").as_posix()


def load_manifest() -> dict[tuple[str, str], str]:
    out = {}
    if MANIFEST.exists():
        for line in MANIFEST.read_text(encoding="utf-8").splitlines():
            if line and not line.startswith("#"):
                kind, old, new = line.split("\t")
                out[(kind, old)] = new
    return out


def save_manifest(mapping: dict[tuple[str, str], str]) -> None:
    lines = ["# #Cythisiax Added - unify.py decisions: kind<TAB>old path<TAB>new path (only renamed or clashing units).",
             "# Kept so every run and every re-sync maps the same way. Edit with care."]
    lines += [f"{k}\t{o}\t{n}" for (k, o), n in sorted(mapping.items())]
    MANIFEST.write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\n")


STICKY: dict[tuple[str, str], str] = {}  # unify-map.tsv, loaded by main()
DUPLICATES: set[tuple[str, str]] = set()  # units identical to the one that keeps the name: deleted, not moved


def unit_digest(kind: str, rel: str) -> str | None:
    import hashlib
    for tree in TREES:
        root = dict(kind_roots(tree))[kind]
        p = root / rel
        if p.exists():
            h = hashlib.sha1()
            files = sorted(f for f in p.rglob("*") if f.is_file()) if p.is_dir() else [p]
            for f in files:
                h.update(f.relative_to(p).as_posix().encode() if p.is_dir() else b"")
                h.update(f.read_bytes())
            return h.hexdigest()
    return None


def build_mapping() -> tuple[dict[tuple[str, str], str], dict[tuple[str, str], str], list[str]]:
    """All moves (kind, old) -> new; the subset worth recording (clashes); clash report lines."""
    sticky = load_manifest()
    wanted: dict[tuple[str, str], tuple[str, str]] = {}
    existing: set[tuple[str, str]] = set()
    for tree in TREES:
        for kind, root in kind_roots(tree):
            for rel in units(kind, root):
                t = target_of(kind, rel)
                base_tag, new = t if t else (None, rel)
                nested_tag, flat = flatten(new)
                if flat != new:
                    t = (base_tag if base_tag and base_tag != "ft14" else nested_tag or EE_TAG, flat)
                if t:
                    wanted[(kind, rel)] = t
                else:
                    existing.add((kind, rel))

    # Lower-cased: Windows and macOS see LMGs.yml and lmgs.yml as one file.
    taken = {(k, r.lower()) for k, r in existing}
    moves: dict[tuple[str, str], str] = {}
    record: dict[tuple[str, str], str] = {}
    report: list[str] = []

    # Sticky decisions first.
    for key, new in sticky.items():
        if key in wanted:
            moves[key] = new
            record[key] = new
            taken.add((key[0], new.lower()))

    groups: dict[tuple[str, str], list[tuple[str, str, str]]] = defaultdict(list)
    for (kind, rel), (tag, new) in wanted.items():
        if (kind, rel) not in moves:
            groups[(kind, new.lower())].append((tag, rel, new))

    for (kind, new), members in sorted(groups.items()):
        members.sort(key=lambda m: (PRIORITY[m[0]], m[1]))
        winner_digest = None
        for i, (tag, rel, plain) in enumerate(members):
            candidate, n = plain, 1
            # The same asset shipped by two origins: keep one copy, point both at it.
            if kind in ASSET_KINDS:
                digest = unit_digest(kind, rel)
                if i == 0:
                    winner_digest = digest
                elif digest is not None and digest == winner_digest:
                    moves[(kind, rel)] = plain
                    DUPLICATES.add((kind, rel))
                    report.append(f"{kind}: {rel} = duplicate of {members[0][1]}")
                    continue
            if i > 0 or (kind, candidate.lower()) in taken:
                candidate = suffixed(plain, tag, n)
                while (kind, candidate.lower()) in taken:
                    n += 1
                    candidate = suffixed(plain, tag, n)
            taken.add((kind, candidate.lower()))
            moves[(kind, rel)] = candidate
            if candidate != plain:
                record[(kind, rel)] = candidate
                report.append(f"{kind}: {rel} -> {candidate}")
    return moves, record, report


# ---------------------------------------------------------------------------- rewriting

RE_TOKEN = re.compile(r"(?<![\w\-.])(/?(?:Textures|Audio|ServerInfo|Maps)/|/)?"
                      # #Cythisiax Edited - file names may carry `!` (Goob's GetThatAntag!.ogg); it was cut off before
                      r"((?:[\w\-.]+/)*[\w\-.!]+\.(?:rsi|png|ogg|wav|svg|xml|json|yml|ttf|otf|swsl|txt|webp|jpg)"
                      r"(?:/[\w\-.]+)*)")
# Sprite paths written without ".rsi" (muzzle-point ids and the like) that start with an origin folder.
RE_BARE = re.compile(r"(?<![\w\-./])(/?Textures/)?((?:" + "|".join(sorted(map(re.escape, ORIGINS), key=len, reverse=True))
                     + r")/(?:[\w\-.]+/)*[\w\-]+)(?![\w\-./])")
RE_NAMESPACE = re.compile(r"\b(Content\.(?:Server|Shared|Client|IntegrationTests|Tests)\.)(_Misfits|_NC|_N14|_Nuclear14|_f14)\b")


def asset_lookup(moves: dict[tuple[str, str], str]) -> dict[str, dict[str, str]]:
    look: dict[str, dict[str, str]] = defaultdict(dict)
    for (kind, old), new in moves.items():
        if kind in ASSET_KINDS:
            look[kind][old] = new
    return look


def rule_target(kind: str, rel: str) -> str | None:
    """Where an old-layout path lives now, by the rules and recorded renames, if that file exists."""
    renamed = STICKY.get((kind, rel))
    if renamed is None:
        t = target_of(kind, rel)
        # Only paths that name an origin folder: a plain path (Objects/Tools/multitool.rsi) may be Wizden's own.
        if t is not None and t[0] == EE_TAG:
            return None
        base = t[1] if t else rel
        _, renamed = flatten(base)
        if renamed == rel:
            return None
    for tree in TREES:
        if (dict(kind_roots(tree))[kind] / renamed).exists():
            return renamed
    return None


def map_token(root: str | None, path: str, look: dict[str, dict[str, str]]) -> str | None:
    kinds: list[str]
    if root is None:
        kinds = ["Textures", "Audio"]
    else:
        r = root.strip("/")
        kinds = ["Top"] if r == "" else [r]
    parts = path.split("/")
    for kind in kinds:
        table = look.get(kind, {})
        for cut in range(len(parts), 0, -1):  # longest moved unit first (an .rsi plus a state file)
            prefix = "/".join(parts[:cut])
            if prefix in table:
                return "/".join([table[prefix]] + parts[cut:])
        # Not moved this run: an old-layout path to something moved earlier (re-synced fork files).
        for cut in range(len(parts), 0, -1):
            prefix = "/".join(parts[:cut])
            if not (prefix.endswith(".rsi") or cut == len(parts)):
                continue
            new = rule_target(kind, prefix)
            if new:
                return "/".join([new] + parts[cut:])
    return None


def rewrite_text(text: str, look) -> str:
    def sub(m: re.Match) -> str:
        root, path = m.group(1), m.group(2)
        new = map_token(root, path, look)
        return m.group(0) if new is None else f"{root or ''}{new}"
    text = RE_TOKEN.sub(sub, text)

    def bare(m: re.Match) -> str:
        new = map_token(m.group(1), m.group(2) + ".rsi", look)
        if new is not None:
            return f"{m.group(1) or ''}{new[:-len('.rsi')]}"
        new = map_token(m.group(1), m.group(2), look)  # a folder (some fork sprites lack the .rsi suffix)
        return m.group(0) if new is None else f"{m.group(1) or ''}{new}"
    text = RE_BARE.sub(bare, text)
    return RE_NAMESPACE.sub(lambda m: m.group(1) + TARGET, text)


def text_files():
    for tree in TREES:
        for p in tree.rglob("*"):
            if p.is_file() and p.suffix.lower() in TEXT_EXT and p.name not in SKIP_TEXT:
                yield p
    # Wizden-owned code that names fork namespaces or assets (marked #Cythisiax edits).
    for proj in ("Content.Server", "Content.Shared", "Content.Client", "Content.IntegrationTests",
                 "Content.Packaging", "Content.YAMLLinter"):
        for p in (REPO / proj).rglob("*.cs"):
            if "/obj/" not in p.as_posix() and "/bin/" not in p.as_posix():
                yield p
    # Wizden's own Resources are never rewritten: nothing there points at fork assets, and its plain paths are its own.


def rewrite_tool_lists(moves) -> int:
    """hold.txt holds Prototypes-relative paths, rewritten to the unified layout."""
    by_kind: dict[str, dict[str, str]] = defaultdict(dict)
    for (kind, old), new in moves.items():
        by_kind[kind][old] = new
    changed = 0

    # drop.txt stays in the fork's own layout (see apply_drop_list): only hold.txt is rewritten.
    for name, mapper in (("hold.txt", lambda s: by_kind["Prototypes"].get(s) or (target_of("Prototypes", s) or (None, s))[1]),):
        path = Path(__file__).with_name(name)
        if not path.exists():
            continue
        out = []
        for line in path.read_text(encoding="utf-8").splitlines():
            body, sep, comment = line.partition("#")
            entry = body.strip()
            if entry:
                new = mapper(entry)
                if new != entry:
                    changed += 1
                    line = line.replace(entry, new, 1)
            out.append(line)
        path.write_text("\n".join(out) + "\n", encoding="utf-8", newline="\n")
    return changed


# ---------------------------------------------------------------------------- main

def apply_drop_list(dry: bool) -> list[str]:
    """drop.txt names fork files in the fork's own layout (F14Pending/Shared/_Misfits/Surgery...). They are
    deleted before merging, so an entry can never hit another origin's file that later takes the same name."""
    path = Path(__file__).with_name("drop.txt")
    gone = []
    if not path.exists():
        return gone
    for line in path.read_text(encoding="utf-8").splitlines():
        entry = line.split("#", 1)[0].strip()
        target = REPO / entry if entry else None
        if target is None or not target.exists():
            continue
        gone.append(entry)
        if not dry:
            shutil.rmtree(target) if target.is_dir() else target.unlink()
    return gone


def remove_empty_dirs(root: Path) -> None:
    for p in sorted((d for d in root.rglob("*") if d.is_dir()), key=lambda d: len(d.parts), reverse=True):
        try:
            p.rmdir()
        except OSError:
            pass


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()

    dropped = apply_drop_list(args.dry_run)
    if dropped:
        print(f"drop.txt: {len(dropped)} fork paths deleted before merging")
    STICKY.update(load_manifest())
    moves, record, report = build_mapping()
    counts = defaultdict(int)
    for (kind, _), _ in moves.items():
        counts[kind] += 1
    print(f"{len(moves)} units to move, {len(report)} renamed for clashes")
    for k in sorted(counts):
        print(f"  {counts[k]:6d}  {k}")
    for line in report[:40]:
        print("   ", line)
    if len(report) > 40:
        print(f"    ... {len(report) - 40} more")
    if args.dry_run:
        return 0

    # 1. Rewrite references while every file still sits at its old path.
    look = asset_lookup(moves)
    rewritten = 0
    for p in text_files():
        try:
            text = p.read_bytes().decode("utf-8")  # bytes: keep CRLF/LF and any BOM exactly
        except (UnicodeDecodeError, OSError):
            continue
        new = rewrite_text(text, look)
        if new != text:
            p.write_bytes(new.encode("utf-8"))
            rewritten += 1

    # 2. Move.
    moved = 0
    for tree in TREES:
        for kind, root in kind_roots(tree):
            for (k, old), new in moves.items():
                if k != kind:
                    continue
                src, dst = root / old, root / new
                if not src.exists():
                    continue
                dst.parent.mkdir(parents=True, exist_ok=True)
                if (k, old) in DUPLICATES:
                    shutil.rmtree(src) if src.is_dir() else src.unlink()
                    moved += 1
                    continue
                if dst.exists():  # re-sync: the fresh copy replaces the unified one
                    shutil.rmtree(dst) if dst.is_dir() else dst.unlink()
                shutil.move(str(src), str(dst))
                moved += 1
        remove_empty_dirs(tree)

    lists = rewrite_tool_lists(moves)
    merged = load_manifest()
    merged.update(record)
    save_manifest(merged)
    print(f"rewrote {rewritten} files, moved {moved} units, updated {lists} hold.txt entries; "
          f"{len(merged)} decisions in {MANIFEST.name}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
