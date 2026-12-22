# #Cythisiax Added - writes docs/f14-port/lint-baseline.md from a Content.YAMLLinter log.
"""Summarise a YAML linter log into docs/f14-port/lint-baseline.md.

Usage: python -I Tools/f14port/lintreport.py <lint.log>
Run the linter pinned to cores 0-15 first (see PLAN.md).
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
OUT = REPO / "docs/f14-port/lint-baseline.md"
LIVE = REPO / "Content.FT14/Resources/Prototypes"

LINE = re.compile(r"^::error in (?P<file>\S+?)\((?P<line>\d+),\d+\)\s+(?P<msg>.*)$")
TOTAL = re.compile(r"^(\d+) errors found")

# (heading, test) in the order the report lists them; first match wins.
CATEGORIES = [
    ("Missing locale id", lambda m: "No localization message found" in m),
    ("Missing prototype reference", lambda m: " found with id " in m or "No EntityPrototype found" in m),
    ("Field not found (renamed/removed field)", lambda m: "Field \"" in m and "not found" in m),
    ("Duplicate ID (fork redefines a Wizden prototype)", lambda m: "Found dupe prototype ID" in m),
    ("Enum parse (renamed enum)", lambda m: "Failed to parse enum" in m or "is not a valid enum value" in m),
    ("Invalid resource path or sprite state", lambda m: "Invalid RSI state" in m or ".rsi" in m or "Invalid resource" in m),
    ("Other", lambda m: True),
]
ORDER = [c[0] for c in CATEGORIES]
# The report keeps its historical section order.
REPORT_ORDER = [ORDER[1], ORDER[0], ORDER[2], ORDER[6], ORDER[3], ORDER[4], ORDER[5]]


def main() -> int:
    log = Path(sys.argv[1])
    rows: dict[str, list[tuple[str, str, str]]] = {c: [] for c in ORDER}
    total = None
    seen = set()
    for raw in log.read_text(encoding="utf-8", errors="replace").splitlines():
        if (t := TOTAL.match(raw.strip())):
            total = int(t.group(1))
        m = LINE.match(raw.strip())
        if not m:
            continue
        key = (m["file"], m["line"], m["msg"])
        if key in seen:
            continue
        seen.add(key)
        for name, test in CATEGORIES:
            if test(m["msg"]):
                rows[name].append(key)
                break

    live = sum(1 for _ in LIVE.rglob("*.yml"))
    out = [
        "# YAML linter baseline",
        "",
        f"Content.FT14 has {live} live fork prototype files. `Content.YAMLLinter` (pinned to cores 0-15) reports "
        f"**{total if total is not None else '?'} errors**; the tables list {len(seen)} distinct messages, since one linter error can carry several.",
        "",
        "Since the first porting batch, files that only *reference* ids still in quarantine are promoted (references to "
        "entities, tags and the like are linter errors, not load failures), so missing references are expected here and "
        "shrink as features move out of F14Pending. Files whose references the engine rejects at startup stay held "
        "(`Tools/f14port/hold.txt`).",
        "",
        "Duplicate ids need a decision: Einstein Engines let the fork redefine Wizden prototypes in its own folders, and "
        "Wizden does not allow redefinition.",
        "",
        f"Regenerate: `python -I Tools/f14port/lintreport.py <lint.log>`.",
    ]
    for name in REPORT_ORDER:
        items = sorted(rows[name], key=lambda r: (r[0], int(r[1]), r[2]))
        if not items:
            continue
        out += ["", f"## {name} ({len(items)})", "", "| File | Line | Message |", "|---|---|---|"]
        out += [f"| `{f}` | {ln} | {msg.replace('|', '\\|')} |" for f, ln, msg in items]
    OUT.write_text("\n".join(out) + "\n", encoding="utf-8", newline="\n")
    print(f"wrote {OUT} ({len(seen)} messages, total {total})")
    for name in REPORT_ORDER:
        print(f"  {len(rows[name]):5d}  {name}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
