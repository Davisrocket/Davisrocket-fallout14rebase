#!/usr/bin/env python3
# #Cythisiax Added - brings fork commits made after the port's source commit into the port.
"""Back-port fallout14 changes between two fork commits into Content.FT14 / F14Pending.

Every file the fork changed between BASE and TARGET is mapped to its unified port path (the same rules and
recorded renames unify.py uses) and then:

  modified  three-way merged: base = fork file at BASE, ours = the port's file, theirs = fork file at TARGET.
            Both fork sides first get unify's path and namespace rewriting, so the port's own rewrites do not
            count as changes. Hand edits (#Cythisiax) and convert.py's conversions survive unless the fork
            changed the same lines; those files are left as they are and listed as conflicts.
            Binary files (textures, audio) are replaced only when the port still has the BASE bytes.
  added     written to F14Pending (prototypes, C#, maps) or Content.FT14 (locale, textures, audio), rewritten.
  deleted   removed from the port when the port still has the BASE content; otherwise listed.

Files outside the fork's own folders (EE / Wizden paths such as Content.Server/NPC or Resources/Prototypes/
Entities) are not touched: prototypes there come through extract.py's vendoring, and C# there is listed for
hand porting onto Wizden's systems. Build, CI and tool folders are skipped.

After it: run extract.py --source <fork tree at TARGET>, unify.py, convert.py (both roots), nubody.py, dedupe.py, loottables.py, labels.py # #Cythisiax Edited - EE loot tables -> Wizden entity tables; currentLabel -> localizedLabel
and ready.py as for a sync (PLAN.md), then build and test.

Applied ranges are recorded in Tools/f14port/source-commits.tsv (resolved to full hashes); a range already applied
is refused unless --force, because merging a range twice can read its own earlier merges as conflicts.
Writes docs/f14-port/backport-<target>.md.

Usage:
    python -I Tools/f14port/backport.py --fork E:/Codebase/fallout14 --base 4960d4f005 --target b1443af5b1
"""

from __future__ import annotations

import argparse
import subprocess
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import unify  # noqa: E402
import pendingref  # noqa: E402

REPO = unify.REPO
FT14, PENDING = REPO / "Content.FT14", REPO / "F14Pending"
DOCS = REPO / "docs" / "f14-port"
STATE = Path(__file__).with_name("source-commits.tsv")
SKIP_PREFIXES = (".github/", "Tools/", "RobustToolbox", "BuildChecker/", "Content.Packaging/", ".claude/")
TEXT_SUFFIXES = unify.TEXT_EXT | {".yml", ".ftl", ".cs", ".xaml", ".txt", ".json", ".md"}
LIVE_KINDS = {"Locale", "Textures", "Audio", "ServerInfo"}  # new files of these kinds can go live straight away


def git(fork: Path, *args: str, binary: bool = False):
    out = subprocess.run(["git", "-C", str(fork), *args], capture_output=True, check=True)
    return out.stdout if binary else out.stdout.decode("utf-8", errors="replace")


def show(fork: Path, commit: str, path: str) -> bytes | None:
    try:
        return git(fork, "show", f"{commit}:{path}", binary=True)
    except subprocess.CalledProcessError:
        return None


def classify(path: str) -> tuple[str, str] | None:
    """(kind, rel) in unify's terms for a fork path, or None when it is not under a port tree."""
    parts = path.split("/")
    if parts[0] in ("Content.Server", "Content.Shared", "Content.Client"):
        return "Code", f"{parts[0].split('.')[1]}/{'/'.join(parts[1:])}"
    if parts[0] != "Resources" or len(parts) < 3:
        return None
    sub, rest = parts[1], "/".join(parts[2:])
    if sub == "Locale":
        return "Locale", rest
    if sub in ("Prototypes", "Textures", "Audio", "Maps", "ServerInfo"):
        return sub, rest
    if sub in unify.ORIGINS:
        return "Top", "/".join(parts[1:])
    return None


def target_rel(kind: str, rel: str) -> str | None:
    """Unified rel for a fork unit, or None when the path is not in one of the fork's own folders."""
    sticky = unify.load_manifest()
    for cut in range(len(rel.split("/")), 0, -1):  # recorded renames are per unit (a file or an .rsi folder)
        unit = "/".join(rel.split("/")[:cut])
        if (kind, unit) in sticky:
            return "/".join([sticky[(kind, unit)]] + rel.split("/")[cut:])
    if kind == "Code" and rel.split("/")[1:2] == [unify.TARGET]:  # the fork's own _ft14 code folder: same path
        return rel
    t = unify.target_of(kind, rel)
    if t is None or t[0] == unify.EE_TAG:
        return None
    _, flat = unify.flatten(t[1])
    return flat


def roots(kind: str) -> list[Path]:
    out = []
    for tree in (FT14, PENDING):
        r = dict(unify.kind_roots(tree)).get(kind)
        if r is not None:
            out.append(r)
    return out


def normalize(text: str) -> str | None:
    import convert  # noqa: PLC0415 - heavy import, only on a conflict
    try:
        doc = convert.make_yaml(False).load(text)
    except Exception:  # noqa: BLE001
        return None
    return convert.keep_blank_before_docs(convert.keep_original_lines(
        convert.reattach_tag_comments(convert.dump(doc, convert.indented_lists(text)), text), text), text)


def hand_edits(ours: str, base: str) -> bool:
    """True when the port's copy carries #Cythisiax lines the fork's base does not (hand edits made in the port)."""
    def marks(text: str) -> set[str]:  # whitespace-insensitive: convert.py re-indents and re-spaces comments
        return {" ".join(l.replace("- ", " ").split()) for l in text.split("\n") if "#Cythisiax" in l}
    return bool(marks(ours) - marks(base))


def unmark(text: str) -> str:
    text = pendingref.strip_marks(text)
    return "\n".join(l.replace("# pending-job: ", "", 1) if l.lstrip().startswith("# pending-job: ") else l
                     for l in text.split("\n"))


def merge3(ours: str, base: str, theirs: str) -> tuple[str, bool]:
    with tempfile.TemporaryDirectory() as d:
        po, pb, pt = (Path(d) / n for n in ("ours", "base", "theirs"))
        for p, t in ((po, ours), (pb, base), (pt, theirs)):
            p.write_text(t, encoding="utf-8", newline="")
        r = subprocess.run(["git", "merge-file", "-p", str(po), str(pb), str(pt)], capture_output=True)
        return r.stdout.decode("utf-8", errors="replace"), r.returncode == 0


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--fork", type=Path, required=True)
    ap.add_argument("--base", required=True)
    ap.add_argument("--target", required=True)
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--force", action="store_true", help="apply a range that is already recorded")
    args = ap.parse_args()
    fork = args.fork
    rng = (git(fork, "rev-parse", args.base).strip(), git(fork, "rev-parse", args.target).strip())
    applied = {tuple(l.split("\t")[:2]) for l in STATE.read_text(encoding="utf-8").splitlines()
               if l and not l.startswith("#")} if STATE.exists() else set()
    if rng in applied and not (args.force or args.dry_run):
        print(f"{args.base}..{args.target} is already applied (see {STATE.name}); use --force to apply it again")
        return 1
    look = unify.asset_lookup(unify.build_mapping()[0])

    def rw(data: bytes) -> str:
        # LF like the rest of the port (Tools/check_crlf.py fails on CRLF)
        return unify.rewrite_text(data.decode("utf-8-sig", errors="replace").replace("\r\n", "\n"), look)

    rows = git(fork, "diff", "--name-status", "--no-renames", args.base, args.target).splitlines()
    done: dict[str, list[str]] = {k: [] for k in ("merged", "taken", "added", "deleted", "unchanged", "conflict",
                                                   "missing", "handport", "skipped", "outside")}
    for row in rows:
        status, path = row.split("\t", 1)
        if path.startswith(SKIP_PREFIXES) or "/" not in path:
            done["skipped"].append(path)
            continue
        c = classify(path)
        if c is None:
            done["skipped"].append(path)
            continue
        kind, rel = c
        new_rel = target_rel(kind, rel)
        if new_rel is None:
            (done["handport"] if kind == "Code" else done["outside"]).append(path)
            continue
        port = next((r / new_rel for r in roots(kind) if (r / new_rel).exists()), None)
        text = Path(new_rel).suffix.lower() in TEXT_SUFFIXES and Path(new_rel).name not in unify.SKIP_TEXT
        base_b = show(fork, args.base, path) if status != "A" else None
        theirs_b = show(fork, args.target, path) if status != "D" else None

        if status == "A" or (port is None and status == "M"):
            if port is not None:  # added on an earlier run: the port's copy (maybe converted since) is kept
                status, base_b = "M", theirs_b
            else:
                if status == "M" and base_b is not None:
                    done["missing"].append(f"{path} -> {new_rel}")
                    continue
                dest_root = roots(kind)[0] if kind in LIVE_KINDS else dict(unify.kind_roots(PENDING))[kind]
                dest = dest_root / new_rel
                if not args.dry_run:
                    dest.parent.mkdir(parents=True, exist_ok=True)
                    if text:
                        dest.write_text(rw(theirs_b), encoding="utf-8", newline="")
                    else:
                        dest.write_bytes(theirs_b)
                done["added"].append(f"{path} -> {dest.relative_to(REPO).as_posix()}")
                continue

        rel_port = port.relative_to(REPO).as_posix() if port else new_rel
        if status == "D":
            if port is None:
                continue
            same = (port.read_text(encoding="utf-8-sig", errors="replace") == rw(base_b)) if text \
                else port.read_bytes() == base_b
            if same:
                if not args.dry_run:
                    port.unlink()
                done["deleted"].append(rel_port)
            else:
                done["conflict"].append(f"{rel_port} (fork deleted it; the port changed it)")
            continue

        # Modified.
        if not text:
            cur = port.read_bytes()
            if cur == theirs_b:
                done["unchanged"].append(rel_port)
            elif cur == base_b:
                if not args.dry_run:
                    port.write_bytes(theirs_b)
                done["taken"].append(rel_port)
            else:
                done["conflict"].append(f"{rel_port} (binary; the port has its own version)")
            continue
        ours = port.read_text(encoding="utf-8-sig", errors="replace")
        if port.suffix == ".yml":
            # The port's reference marks are generated (pendingref.py, convert.py's pending-job pass); merge without
            # them so they do not collide with fork edits, and let the sync's convert run put them back.
            ours = unmark(ours)
        base_t, theirs_t = rw(base_b), rw(theirs_b)
        if ours == theirs_t:
            done["unchanged"].append(rel_port)
            continue
        if ours == base_t:  # the port never touched it: take the fork's file whole (maps, untouched data)
            merged, clean = theirs_t, True
            bucket = "taken"
        else:
            merged, clean = merge3(ours, base_t, theirs_t)
            # #Cythisiax Fixed - skip the ruamel round trip on huge files (maps): it ran 8h+ on Wendover.yml
            if not clean and port.suffix == ".yml" and len(ours) < 2_000_000:
                # convert.py re-serialised the port's copy (ruamel round trip): put both fork sides through the
                # same round trip so formatting does not read as a conflict.
                nb, nt = normalize(base_t), normalize(theirs_t)
                if nb is not None and nt is not None:
                    merged, clean = merge3(ours, nb, nt)
            bucket = "merged"
            if not clean and kind != "Code" and not hand_edits(ours, base_t):
                # Only generated changes in the port's copy (convert.py, pendingref.py): take the fork's file; the
                # sync's convert run re-applies the conversions.
                merged, clean, bucket = theirs_t, True, "taken"
        if not clean:
            done["conflict"].append(rel_port)
            continue
        if kind == "Code" and port.is_relative_to(FT14):
            bucket = "merged"  # live C# was rewritten for Wizden: build and review these
            done["handport"].append(f"{path} (merged into live {rel_port}: review)")
        if not args.dry_run:
            port.write_text(merged, encoding="utf-8", newline="")
        done[bucket].append(rel_port)

    write_report(args, done)
    if not args.dry_run and rng not in applied:
        if not STATE.exists():
            STATE.write_text("# #Cythisiax Added - fork ranges applied by backport.py: base<TAB>target<TAB>names\n",
                             encoding="utf-8", newline="\n")
        with STATE.open("a", encoding="utf-8", newline="\n") as fh:
            fh.write(f"{rng[0]}\t{rng[1]}\t{args.base}..{args.target}\n")
    for k, v in done.items():
        print(f"{k:10} {len(v)}")
    return 0


def write_report(args, done: dict[str, list[str]]) -> None:
    titles = {
        "conflict": "Conflicts (port file left as it was; merge by hand)",
        "handport": "C# to hand-port onto Wizden, or merged into live C# (review)",
        "missing": "Fork files changed whose port copy is gone (dropped or held)",
        "outside": "Shared EE/Wizden-layer data (prototypes come through extract.py; others by hand)",
        "added": "Added", "deleted": "Deleted", "merged": "Merged", "taken": "Taken whole (port had the base)",
        "unchanged": "Already up to date", "skipped": "Skipped (build, CI, tools)",
    }
    lines = [f"# Back-port {args.base}..{args.target}", "",
             "Generated by `Tools/f14port/backport.py`. Re-run it after resolving conflicts; it is idempotent.", ""]
    for k in ("conflict", "handport", "missing", "outside", "added", "deleted", "merged", "taken", "unchanged",
              "skipped"):
        lines += [f"## {titles[k]} ({len(done[k])})", ""] + [f"- `{x}`" for x in sorted(done[k])] + [""]
    DOCS.mkdir(parents=True, exist_ok=True)
    name = "backport-" + args.target.replace("/", "-")[:20] + ("-dryrun" if args.dry_run else "") + ".md"
    (DOCS / name).write_text("\n".join(lines), encoding="utf-8", newline="\n")


if __name__ == "__main__":
    raise SystemExit(main())
