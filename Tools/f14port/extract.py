#!/usr/bin/env python3
"""Copy fork-needed prototypes out of the fork's shared EE-layer folders.

fallout14 keeps some of its own data outside its folders (`Corvax/`,
`DeltaV/`, `_Goobstation/`, EE's base paths...). Fork prototypes reference
those ids, so they cannot load on Wizden without them. This script finds every
such id, follows parents and references transitively, and copies just those
prototypes (not whole files) into

    F14Pending/Resources/Prototypes/_ft14/Vendored/<original path>

where convert.py and ready.py treat them like any other quarantined file.
It also copies textures the extracted prototypes point at when neither Wizden
nor Content.FT14 has them.

Re-runnable: it rewrites the Vendored tree from scratch each time.

Usage:
    python -I Tools/f14port/extract.py --source <fallout14 checkout or export root>
"""

from __future__ import annotations

import argparse
import json  # #Cythisiax Added - overlay RSI metadata
import re
import shutil
import sys
from collections import Counter, defaultdict
from dataclasses import dataclass, field
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import pendingref  # noqa: E402  #Cythisiax Added
import ready  # noqa: E402

REPO = ready.REPO
PENDING = ready.PENDING_ROOT
VENDOR_MARK = "# #Cythisiax Added - extracted from fallout14 Resources/Prototypes/"  # first line of every vendored file
VENDORED_REL = Path("_ft14") / "Vendored"
VENDORED = PENDING / VENDORED_REL
FT14_RES = REPO / "Content.FT14" / "Resources"
WIZDEN_RES = REPO / "Resources"
REPORT = REPO / "docs" / "f14-port" / "extracted.md"

RE_ITEM_START = re.compile(r"^(\s*)- ")
RE_KIND = re.compile(r"^-?\s*type:\s*(\S+)")
RE_SPRITE = re.compile(r"^\s*-?\s*(?:sprite|rsi):\s*['\"]?([\w./ -]+?\.rsi)['\"]?\s*(?:#.*)?$", re.M)
RE_SOUND = re.compile(r"(/(?:Audio|Textures)/[\w./!-]+\.\w+)")  # #Cythisiax Edited - `!` allowed (GetThatAntag!.ogg)


@dataclass
class SourceItem:
    kind: str
    id: str
    rel: str  # path under Resources/Prototypes
    text: str  # dedented to column 0, leading comments included
    parents: list[str] = field(default_factory=list)
    tokens: set[str] = field(default_factory=set)
    order: int = 0  # position in the source file, so output order is stable run to run


def split_items(text: str) -> list[str]:
    """Top-level list items of a prototype file, each with the comments above it."""
    lines = text.splitlines()
    base = None
    for line in lines:
        m = RE_ITEM_START.match(line)
        if m:
            base = len(m.group(1))
            break
    if base is None:
        return []
    chunks: list[list[str]] = []
    pending_comments: list[str] = []
    current: list[str] | None = None
    for line in lines:
        m = RE_ITEM_START.match(line)
        if m and len(m.group(1)) == base:
            current = pending_comments + [line]
            pending_comments = []
            chunks.append(current)
            continue
        stripped = line.strip()
        if stripped.startswith("#") and (len(line) - len(line.lstrip())) <= base:
            pending_comments.append(line)
            continue
        if current is not None:
            if pending_comments:
                current.extend(pending_comments)
                pending_comments = []
            current.append(line)
    out = []
    for chunk in chunks:
        while chunk and not chunk[-1].strip():
            chunk.pop()
        out.append("\n".join(l[base:] if l[:base].strip() == "" else l.lstrip() for l in chunk))
    return out


RE_MAP_PATH = re.compile(r"^\s*(?:mapPath:|-)\s*(/Maps/\S+\.yml)\s*(?:#.*)?$", re.M)
RE_MAP_PROTO = re.compile(r"^- proto: (\S+)", re.M)
RE_MAP_TILE = re.compile(r"^  -?\d+: (\S+)$", re.M)
RE_MAP_DECAL = re.compile(r"^\s+id: (\S+)$", re.M)


def map_tokens() -> set[str]:
    """#Cythisiax Added - ids placed by the maps gameMap prototypes load (live or quarantined gameMaps; map files
    live or quarantined), so a map can be promoted once the ids it places are here."""
    toks: set[str] = set()
    for path in [*ready.walk_files(FT14_RES / "Prototypes", ".yml"), *ready.walk_files(PENDING, ".yml")]:
        text = ready.read_text(path)
        if "type: gameMap" not in text:
            continue
        for rel in RE_MAP_PATH.findall(text):
            for root in (FT14_RES, PENDING.parent):  # Content.FT14/Resources, F14Pending/Resources
                f = root / rel.lstrip("/")
                if f.exists():
                    body = f.read_text(encoding="utf-8", errors="replace")
                    head = body.split("\nentities:", 1)[0]
                    toks |= set(RE_MAP_PROTO.findall(body)) | set(RE_MAP_TILE.findall(head))
                    toks |= set(RE_MAP_DECAL.findall(body))  # decal ids in DecalGrid (and a few other ids)
                    break
    toks.discard('""')
    return toks


def index_source(proto_root: Path) -> dict[tuple[str, str], SourceItem]:
    items: dict[tuple[str, str], SourceItem] = {}
    for path in ready.walk_files(proto_root, ".yml"):
        rel = path.relative_to(proto_root).as_posix()
        if rel.split("/", 1)[0] in ready.FORK_DIRS:
            continue
        for pos, chunk in enumerate(split_items(ready.read_text(path))):
            parsed = ready.parse_prototype_file(chunk)
            if len(parsed.items) != 1 or not parsed.items[0].id:
                continue
            it = parsed.items[0]
            items.setdefault((it.kind, it.id), SourceItem(it.kind, it.id, rel, chunk, it.parents, parsed.tokens, pos))
    return items


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--source", type=Path, required=True, help="root of a fallout14 tree (has Resources/)")
    args = ap.parse_args()
    src_res = args.source / "Resources"
    if not (src_res / "Prototypes").is_dir():  # #Cythisiax Added - an empty source would wipe Vendored
        raise SystemExit(f"no fork Resources/Prototypes under {args.source}; nothing extracted")
    src_proto = src_res / "Prototypes"

    if VENDORED.exists():
        shutil.rmtree(VENDORED)
    # #Cythisiax Fixed - unify.py moves vendored files out of Vendored/ to flattened paths, so clearing Vendored/
    # alone left the last run's output in place: its ids then counted as present, only new ids were written, and
    # unify's move replaced the old file with that partial one. Clear every quarantined file this script wrote.
    for path in ready.walk_files(PENDING, ".yml"):
        if ready.read_text(path).lstrip("\ufeff").startswith(VENDOR_MARK):
            path.unlink()

    reg, _, _ = ready.build_live_registry()
    pending = {p.relative_to(PENDING).as_posix(): ready.parse_prototype_file(ready.read_text(p))
               for p in ready.walk_files(PENDING, ".yml")}
    have = set(reg.ids) | {(i.kind, i.id) for f in pending.values() for i in f.items if i.id}
    # #Cythisiax Added - live prototypes pendingref.py commented out still exist; do not extract them again
    for path in ready.walk_files(FT14_RES / "Prototypes", ".yml"):
        text = ready.read_text(path)
        if pendingref.PREFIX in text:
            have |= {(i.kind, i.id) for i in ready.parse_prototype_file(pendingref.strip_marks(text)).items if i.id}

    source = index_source(src_proto)
    # #Cythisiax Fixed - convert turns a plain-name `dataset` into a `localizedDataset` with the same id: that is
    # still the fork dataset, so it must not be vendored again as a second copy
    have |= {("dataset", pid) for kind, pid in list(have) if kind == "localizedDataset"}
    missing = {k: v for k, v in source.items() if k not in have}
    by_ref_id: dict[str, list[SourceItem]] = defaultdict(list)
    for (kind, pid), item in missing.items():
        if kind in ready.REF_KINDS:
            by_ref_id[pid].append(item)

    # Seeds: references and parents from every fork file (live and pending).
    # #Cythisiax Fixed - read live files without pendingref's marks: a reference it commented out (its target is
    # quarantined, maybe vendored by this script) is still a reference. Seeding from the marked text dropped those
    # ids, the next run un-commented the references again, and runs flip-flopped.
    fork_files = [ready.parse_prototype_file(pendingref.strip_marks(ready.read_text(p)))
                  for p in ready.walk_files(FT14_RES / "Prototypes", ".yml")] + list(pending.values())
    queue: list[SourceItem] = []
    for parsed in fork_files:
        for tok in parsed.tokens:
            queue.extend(by_ref_id.get(tok, ()))
        for item in parsed.items:
            for parent in item.parents:
                if (item.kind, parent) in missing:
                    queue.append(missing[(item.kind, parent)])

    # #Cythisiax Added - seeds from the map files gameMap prototypes load (mapPath, mapsAbove, mapsBelow):
    # the entities, tiles and decals a playable map places.
    for tok in map_tokens():
        queue.extend(by_ref_id.get(tok, ()))

    chosen: dict[tuple[str, str], SourceItem] = {}
    while queue:
        item = queue.pop()
        key = (item.kind, item.id)
        if key in chosen:
            continue
        chosen[key] = item
        for parent in item.parents:
            if (item.kind, parent) in missing:
                queue.append(missing[(item.kind, parent)])
        for tok in item.tokens:
            queue.extend(by_ref_id.get(tok, ()))

    # Write grouped by original file, keeping source order.
    per_file: dict[str, list[SourceItem]] = defaultdict(list)
    for item in chosen.values():
        per_file[item.rel].append(item)
    for rel, items in per_file.items():
        items.sort(key=lambda i: i.order)
        out = VENDORED / rel
        out.parent.mkdir(parents=True, exist_ok=True)
        header = (f"{VENDOR_MARK}{rel}\n"
                  f"# (shared EE-layer folder) by Tools/f14port/extract.py; fork prototypes need these ids.\n\n")
        out.write_text(header + "\n\n".join(i.text for i in items) + "\n", encoding="utf-8", newline="\n")

    # Textures and sounds the extracted prototypes point at.
    copied_assets, missing_assets = [], []
    for item in chosen.values():
        # #Cythisiax Fixed - batch 10: a sprite written as `/Textures/...` is already rooted
        refs = {"Textures/" + re.sub(r"^/?Textures/", "", m) for m in RE_SPRITE.findall(item.text)}
        refs |= {m.lstrip("/") for m in RE_SOUND.findall(item.text)}
        for ref in refs:
            if (WIZDEN_RES / ref).exists() or (FT14_RES / ref).exists():
                continue
            src = src_res / ref
            if src.exists():
                dst = FT14_RES / ref
                if src.is_dir():
                    shutil.copytree(src, dst, dirs_exist_ok=True)
                else:
                    dst.parent.mkdir(parents=True, exist_ok=True)
                    shutil.copy2(src, dst)
                copied_assets.append(ref)
            else:
                missing_assets.append(f"{ref} (from {item.id})")

    keys = vendor_missing_loc(src_res)
    print(f"{keys} loc entries vendored from the fork's FTL into {VENDORED_FTL.relative_to(REPO).as_posix()}")
    overlays = build_overlay_rsis(src_res)
    print(f"{overlays} overlay RSIs (Wizden RSI + fork-only states) under {OVERLAY.relative_to(REPO).as_posix()}")
    write_report(chosen, per_file, sorted(set(copied_assets)), sorted(set(missing_assets)))
    folders = Counter(i.rel.split("/", 1)[0] for i in chosen.values())
    print(f"{len(chosen)} prototypes from {len(per_file)} files; {len(set(copied_assets))} asset paths copied, "
          f"{len(set(missing_assets))} missing")
    for k, v in folders.most_common():
        print(f"  {v:5d}  {k}")
    return 0


VENDORED_FTL = FT14_RES / "Locale" / "en-US" / "_ft14" / "vendored-ee.ftl"
RE_FTL_KEY = re.compile(r"^([A-Za-z][\w-]*)\s*=")
RE_KEYLIKE = re.compile(r"(?<![\w/.-])([a-z][a-z0-9]*(?:-[a-z0-9]+)+)(?![\w/.-])")


def _ftl_entries(root: Path) -> dict[str, str]:
    """key -> full entry text (with its indented continuation and attribute lines)."""
    out: dict[str, str] = {}
    for path in sorted(root.rglob("*.ftl")) if root.exists() else ():
        key, buf, blanks = None, [], 0
        for line in path.read_text(encoding="utf-8-sig", errors="replace").splitlines() + ["#"]:
            if key and not line.strip():
                blanks += 1  # a blank line inside an indented multi-line value belongs to it
                continue
            if key and line[:1].isspace():
                buf.extend([""] * blanks + [line])
                blanks = 0
                continue
            if key and key not in out:
                out[key] = "\n".join(buf).rstrip()
            m = RE_FTL_KEY.match(line)
            key, buf, blanks = (m.group(1), [line], 0) if m else (None, [], 0)
    return out


def vendor_missing_loc(src_res: Path) -> int:
    """#Cythisiax Added - loc keys the fork's prototypes or C# use that neither Wizden nor Content.FT14 defines,
    copied from the fork's FTL (mostly its EE-layer files: reagent physical descriptions, stack names...).
    The file is rewritten from scratch every run."""
    have: set[str] = set()
    for root in (WIZDEN_RES / "Locale" / "en-US", FT14_RES / "Locale" / "en-US"):
        for path in root.rglob("*.ftl"):
            if path.resolve() == VENDORED_FTL.resolve():
                continue
            for line in path.read_text(encoding="utf-8-sig", errors="replace").splitlines():
                m = RE_FTL_KEY.match(line)
                if m:
                    have.add(m.group(1))
    used: set[str] = set()
    for root in (FT14_RES / "Prototypes", PENDING):
        for path in ready.walk_files(root, ".yml"):
            used |= set(RE_KEYLIKE.findall(ready.read_text(path)))
    for path in (REPO / "Content.FT14").rglob("*.cs"):
        if "obj" in path.parts or "bin" in path.parts:
            continue
        used |= {m for m in re.findall(r'"([a-z][a-z0-9]*(?:-[a-z0-9]+)+)"', path.read_text(encoding="utf-8", errors="replace"))}
    fork = _ftl_entries(src_res / "Locale" / "en-US")
    want = sorted(k for k in used - have if k in fork)
    VENDORED_FTL.parent.mkdir(parents=True, exist_ok=True)
    body = "\n".join(fork[k] for k in want)
    VENDORED_FTL.write_text("# #Cythisiax Added - generated by Tools/f14port/extract.py: loc entries fork prototypes and code use\n"
                            "# that neither Wizden nor Content.FT14 defines, copied from the fallout14 fork's FTL. Do not edit.\n\n"
                            + body + "\n", encoding="utf-8", newline="\n")
    return len(want)


OVERLAY = FT14_RES / "Textures" / "_ft14" / "Overlay"


def _rsi_meta(rsi: Path) -> dict | None:
    try:
        return json.loads((rsi / "meta.json").read_text(encoding="utf-8-sig"))
    except (OSError, ValueError):
        return None


def build_overlay_rsis(src_res: Path) -> int:
    """#Cythisiax Added - fork copies of Wizden RSIs often gained states (cake flavours, id card jobs, vial fills...).
    For each Wizden RSI the fork prototypes name whose fork copy has extra states, write
    Textures/_ft14/Overlay/<same path>: Wizden's RSI as it is now plus the fork-only states (Wizden's newer
    states stay). convert.py points a fork sprite at the overlay only when it uses a fork-only state.
    Rebuilt from scratch on every run, so it is idempotent."""
    refs: set[str] = set()
    for root in (FT14_RES / "Prototypes", PENDING):
        for path in ready.walk_files(root, ".yml"):
            for m in RE_SPRITE.findall(ready.read_text(path)):
                rel = re.sub(r"^/?Textures/", "", m.strip())
                if not rel.startswith("_"):
                    refs.add(rel)
    # Inherited sprites (an ore naming only `state: bluespace` on Wizden's ore.rsi): also take any fork copy of a
    # Wizden RSI whose extra states some fork prototype names.
    used_states: set[str] = set()
    for root in (FT14_RES / "Prototypes", PENDING):
        for path in ready.walk_files(root, ".yml"):
            used_states |= set(re.findall(r"^\s*-?\s*state:\s*['\"]?([\w-]+)", ready.read_text(path), re.M))
    tex = src_res / "Textures"
    for meta in tex.rglob("meta.json"):
        rel = meta.parent.relative_to(tex).as_posix()
        if rel.startswith("_") or rel in refs or not (WIZDEN_RES / "Textures" / rel / "meta.json").exists():
            continue
        wmeta, fmeta = _rsi_meta(WIZDEN_RES / "Textures" / rel), _rsi_meta(meta.parent)
        if wmeta and fmeta:
            extra = {st["name"] for st in fmeta.get("states", [])} - {st["name"] for st in wmeta.get("states", [])}
            if extra & used_states:
                refs.add(rel)
    if OVERLAY.exists():
        shutil.rmtree(OVERLAY)
    made = 0
    for rel in sorted(refs):
        wiz, fork = WIZDEN_RES / "Textures" / rel, src_res / "Textures" / rel
        wmeta, fmeta = _rsi_meta(wiz), _rsi_meta(fork)
        if not wmeta or not fmeta or wmeta.get("size") != fmeta.get("size"):
            continue
        have = {s["name"] for s in wmeta.get("states", [])}
        extra = [s for s in fmeta.get("states", []) if s["name"] not in have and (fork / f"{s['name']}.png").exists()]
        if not extra:
            continue
        out = OVERLAY / rel
        shutil.copytree(wiz, out)
        for st in extra:
            shutil.copy2(fork / f"{st['name']}.png", out / f"{st['name']}.png")
        meta = dict(wmeta)
        meta["states"] = list(wmeta.get("states", [])) + extra
        meta["copyright"] = (f"{wmeta.get('copyright', '')} | Fork-only states "
                             f"({', '.join(s['name'] for s in extra)}) from fallout14: {fmeta.get('copyright', '')}").strip()
        (out / "meta.json").write_text(json.dumps(meta, indent=2, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
        made += 1
    return made


def write_report(chosen, per_file, copied, missing) -> None:
    kinds = Counter(i.kind for i in chosen.values())
    folders = Counter(i.rel.split("/", 1)[0] for i in chosen.values())
    out = [
        "# Prototypes extracted from shared EE-layer folders",
        "",
        "Written by `Tools/f14port/extract.py`. Fork prototypes reference these ids, which fallout14 defines",
        "outside its own folders and Wizden does not define. They were copied (with their parents and references,",
        f"transitively) to `F14Pending/Resources/Prototypes/{VENDORED_REL.as_posix()}/<original path>`.",
        "Some are EE upstream content the fork leaned on; those are candidates for replacing with Wizden ids.",
        "",
        f"{len(chosen)} prototypes from {len(per_file)} source files.",
        "",
        "## By source folder", "", "| Count | Folder |", "|---:|---|",
    ]
    out += [f"| {v} | `{k}` |" for k, v in folders.most_common()]
    out += ["", "## By kind", "", "| Count | Kind |", "|---:|---|"]
    out += [f"| {v} | {k} |" for k, v in kinds.most_common()]
    out += ["", f"## Asset paths copied into Content.FT14/Resources ({len(copied)})", ""]
    out += [f"- `{c}`" for c in copied]
    out += ["", f"## Asset paths missing in the source too ({len(missing)})", ""]
    out += [f"- `{m}`" for m in missing]
    REPORT.write_text("\n".join(out) + "\n", encoding="utf-8", newline="\n")


if __name__ == "__main__":
    sys.exit(main())
