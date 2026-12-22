#!/usr/bin/env python3
"""F14 port: Label currentLabel -> localizedLabel.  # #Cythisiax Added

Wizden forbids LabelComponent.CurrentLabel in entity prototypes (CurrentLabelNotSetInPrototype): the
label must be a LocId in `localizedLabel`, resolved on map init. Fork pills and bottles set literal
`currentLabel: antibiotics 30u`. This rewrites each to `localizedLabel: ft14-label-<slug>` and keeps
the strings in Locale/en-US/_ft14/port/labels.ftl (merged with what is already there).

Text-level rewrite, byte-preserving elsewhere; idempotent. Maps are left alone (saved label state is
runtime data, not a prototype). Usage:
    python -I Tools/f14port/labels.py [--dry-run] [ROOT ...]
Default roots: Content.FT14/Resources/Prototypes and F14Pending/Resources/Prototypes.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
ROOTS = [REPO / "Content.FT14/Resources/Prototypes", REPO / "F14Pending/Resources/Prototypes"]
FTL = REPO / "Content.FT14/Resources/Locale/en-US/_ft14/port/labels.ftl"
LINE = re.compile(r"^(?P<ind>[ \t]+)currentLabel:[ \t]*(?P<val>[^\r\n]+?)[ \t]*(?=\r?$)", re.M)
HEADER = "# #Cythisiax Added - fork prototype labels (currentLabel -> localizedLabel), written by Tools/f14port/labels.py\n"


def slug(text: str) -> str:
    return "ft14-label-" + (re.sub(r"[^a-z0-9]+", "-", text.lower()).strip("-") or "blank")


def unquote(v: str) -> str:
    if len(v) >= 2 and v[0] == v[-1] and v[0] in "\"'":
        return v[1:-1]
    return v


def main(argv: list[str]) -> int:
    dry = "--dry-run" in argv
    roots = [Path(a) for a in argv if not a.startswith("--")] or ROOTS
    entries: dict[str, str] = {}
    if FTL.exists():
        for m in re.finditer(r"^(ft14-label-[\w-]+) = (.*)$", FTL.read_text(encoding="utf-8"), re.M):
            entries[m.group(1)] = m.group(2)
    changed = 0
    for root in roots:
        for p in sorted(root.rglob("*.yml")):
            text = p.read_bytes().decode("utf-8-sig")
            if "currentLabel:" not in text:
                continue

            def rep(m: re.Match) -> str:
                val = unquote(m.group("val"))
                key = slug(val)
                entries[key] = val
                return f"{m.group('ind')}localizedLabel: {key} # #Cythisiax Edited - was currentLabel: {val}"

            new = LINE.sub(rep, text)
            if new != text:
                changed += 1
                print(("would change " if dry else "changed ") + str(p.relative_to(REPO)))
                if not dry:
                    p.write_bytes(new.encode("utf-8"))
    body = HEADER + "".join(f"{k} = {v}\n" for k, v in sorted(entries.items()))
    if entries and (not FTL.exists() or FTL.read_text(encoding="utf-8") != body):
        print(("would write " if dry else "wrote ") + str(FTL.relative_to(REPO)), len(entries), "labels")
        if not dry:
            FTL.parent.mkdir(parents=True, exist_ok=True)
            FTL.write_bytes(body.encode("utf-8"))
    print(f"{changed} files")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
