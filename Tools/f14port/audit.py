#!/usr/bin/env python3
# #Cythisiax Added - final audit of the port's own rules, over the diff against the Wizden commit it is built on.
"""Checks, each listed in docs/f14-port/audit-rules.md:
  1. annotations   every changed hunk in a file outside the fork folders carries a #Cythisiax note
  2. engine        RobustToolbox points at the same commit as Wizden's (no engine edits)
  3. origins       no per-origin fork folders left in live paths (_Misfits, _Nuclear14, Corvax, ...)
  4. dropped       no old Shitmed surgery, body parts or Z.A.X. (F14Surgery on nubody is ours)
  5. secrets       no likely secrets in files the port added or changed
  6. pending       live files that still name ids only defined in F14Pending (pendingref's markers are fine)
Read-only. Usage: python -I Tools/f14port/audit.py [--base 01c1a4368c]
"""
from __future__ import annotations

import argparse
import re
import subprocess
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
OUT = REPO / "docs" / "f14-port" / "audit-rules.md"

# Paths the fork owns outright: no annotation needed.
FORK_OWNED = ("Content.FT14/", "F14Pending/", "docs/f14-port/", "Tools/f14port/", "Tools/ci/")
ORIGIN_DIRS = ("_Misfits", "_Nuclear14", "_NC", "_Shitmed", "_EE", "_EinsteinEngines", "Corvax", "_DV", "DeltaV",
               "_Goobstation", "_Goob", "_Forge", "_Nyano", "Nyanotrasen", "_NF", "_CMU", "_CP14", "_f14", "_Floof",
               "_White", "_Impstation", "_Mono")
TEXT_EXT = {".cs", ".yml", ".yaml", ".ftl", ".xaml", ".json", ".toml", ".py", ".ps1", ".sh", ".md", ".txt", ".swsl"}
SECRET_RES = [
    re.compile(r"(?i)\b(api[_-]?key|secret|password|passwd|token)\b\s*[:=]\s*[\"']?[A-Za-z0-9_\-+/=]{12,}"),
    re.compile(r"\bghp_[A-Za-z0-9]{30,}\b"),
    re.compile(r"\b(sk|pk)_(live|test)_[A-Za-z0-9]{16,}\b"),
    re.compile(r"discord(app)?\.com/api/webhooks/\d+/[A-Za-z0-9_\-]{20,}"),
    re.compile(r"-----BEGIN (RSA |EC |OPENSSH )?PRIVATE KEY-----"),
]


def git(*args: str) -> str:
    return subprocess.run(["git", "-C", str(REPO), *args], capture_output=True, check=True).stdout.decode(
        "utf-8", errors="replace")


def changed_files(base: str) -> list[tuple[str, str]]:
    rows = []
    for line in git("diff", "--name-status", "--no-renames", base, "--", ".", ":!RobustToolbox").splitlines():
        status, path = line.split("\t", 1)
        rows.append((status, path))
    return rows


def check_annotations(base: str, rows) -> list[str]:
    bad = []
    for status, path in rows:
        if path.startswith(FORK_OWNED) or status == "D" or Path(path).suffix not in TEXT_EXT:
            continue
        if path.startswith((".github/", "BuildChecker/")):
            continue
        # EF writes these itself; the migration's own .cs file carries the note
        if "/Migrations/" in path and path.endswith((".Designer.cs", "ModelSnapshot.cs")):
            continue
        if status == "A":
            text = (REPO / path).read_text(encoding="utf-8", errors="replace") if (REPO / path).exists() else ""
            if "Cythisiax" not in text:
                bad.append(f"{path}: new file, no #Cythisiax note")
            continue
        diff = git("diff", "-U3", base, "--", path)
        hunks = re.split(r"^@@.*$", diff, flags=re.M)[1:]
        heads = re.findall(r"^@@ -\d+(?:,\d+)? \+(\d+).*$", diff, flags=re.M)
        for head, hunk in zip(heads, hunks):
            lines = hunk.splitlines()
            changed = [l for l in lines if l[:1] in "+-" and l[1:].strip()]
            if not changed or "Cythisiax" in hunk:
                continue
            bad.append(f"{path}:{head}: changed hunk without a #Cythisiax note")
    return bad


def check_engine(base: str) -> list[str]:
    ours = git("ls-tree", "HEAD", "RobustToolbox").split()[2]
    theirs = git("ls-tree", base, "RobustToolbox").split()[2]
    return [] if ours == theirs else [f"RobustToolbox at {ours[:10]}, Wizden base has {theirs[:10]}"]


def check_origins() -> list[str]:
    bad = set()
    for path in git("ls-files").splitlines():
        if path.startswith(("F14Pending/", "docs/", "Tools/", "RobustToolbox")):
            continue
        parts = path.split("/")
        for p in parts[:-1]:
            if p in ORIGIN_DIRS:
                bad.add("/".join(parts[: parts.index(p) + 1]))
    return sorted(bad)


def check_dropped() -> list[str]:
    hits = []
    pat = re.compile(r"(?i)\b(type:\s*Surgery\w*|Shitmed|SurgerySystem|SharedSurgerySystem|BodyPartComponent|TargetBodyPart|ZaxUnit|StationAiNpc|ZaxShunt|ZaxSpecial)\b")
    for path in git("ls-files", "Content.FT14", "Resources/Prototypes", "Content.Server", "Content.Shared",
                    "Content.Client").splitlines():
        if Path(path).suffix not in {".yml", ".cs"}:
            continue
        try:
            text = (REPO / path).read_text(encoding="utf-8", errors="replace")
        except OSError:
            continue
        for i, line in enumerate(text.splitlines(), 1):
            s = line.strip()
            if s.startswith(("#", "//")) or "Cythisiax" in s:
                continue
            if pat.search(line):
                hits.append(f"{path}:{i}: {s[:120]}")
    return hits


def check_secrets(rows) -> list[str]:
    hits = []
    for status, path in rows:
        if status == "D" or Path(path).suffix not in TEXT_EXT or not (REPO / path).exists():
            continue
        text = (REPO / path).read_text(encoding="utf-8", errors="replace")
        for i, line in enumerate(text.splitlines(), 1):
            for r in SECRET_RES:
                if r.search(line):
                    hits.append(f"{path}:{i}: matches {r.pattern[:40]}...")  # the value itself is not printed
                    break
    return hits


def check_pending() -> list[str]:
    pending_ids = set()
    id_re = re.compile(r"^\s*(?:-\s*)?id:\s*([A-Za-z0-9_\-]+)\s*(?:#.*)?$")
    for p in (REPO / "F14Pending").rglob("*.yml"):
        for line in p.read_text(encoding="utf-8", errors="replace").splitlines():
            m = id_re.match(line)
            if m:
                pending_ids.add(m.group(1))
    live_ids = set()
    live_files = list((REPO / "Content.FT14" / "Resources" / "Prototypes").rglob("*.yml")) + \
        list((REPO / "Resources" / "Prototypes").rglob("*.yml"))
    for p in live_files:
        for line in p.read_text(encoding="utf-8", errors="replace").splitlines():
            m = id_re.match(line)
            if m:
                live_ids.add(m.group(1))
    only_pending = {i for i in pending_ids - live_ids if re.match(r"[A-Za-z][A-Za-z0-9_\-]{3,}$", i)}
    if not only_pending:
        return []
    word = re.compile(r"\b(" + "|".join(sorted(map(re.escape, only_pending), key=len, reverse=True)) + r")\b")
    hits = []
    for p in live_files:
        for i, line in enumerate(p.read_text(encoding="utf-8", errors="replace").splitlines(), 1):
            s = line.strip()
            if not s or s.startswith("#"):
                continue
            code = s.split(" #", 1)[0]
            m = word.search(code)
            if m and not id_re.match(line):
                hits.append(f"{p.relative_to(REPO).as_posix()}:{i}: {m.group(1)}")
    return hits


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--base", default="01c1a4368c")
    args = ap.parse_args()
    rows = changed_files(args.base)
    checks = [
        ("1. Annotations outside fork folders", check_annotations(args.base, rows)),
        ("2. Engine untouched", check_engine(args.base)),
        ("3. No per-origin fork folders in live paths", check_origins()),
        ("4. No old Shitmed surgery, body parts or Z.A.X.", check_dropped()),
        ("5. No likely secrets in changed files", check_secrets(rows)),
        ("6. Live prototypes naming ids only in F14Pending", check_pending()),
    ]
    out = [f"# Port rules audit (base {args.base}, HEAD {git('rev-parse', '--short', 'HEAD').strip()})", "",
           f"{len(rows)} files differ from Wizden.", ""]
    for title, items in checks:
        out.append(f"## {title}: {'pass' if not items else f'{len(items)} finding(s)'}")
        out += [f"- {x}" for x in items[:400]]
        if len(items) > 400:
            out.append(f"- ... and {len(items) - 400} more")
        out.append("")
    OUT.write_text("\n".join(out), encoding="utf-8", newline="\n")
    for title, items in checks:
        print(f"{title}: {'pass' if not items else len(items)}")
    print(f"wrote {OUT}")


if __name__ == "__main__":
    main()
