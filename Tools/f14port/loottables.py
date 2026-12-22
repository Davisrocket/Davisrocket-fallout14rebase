#!/usr/bin/env python3
"""F14 port: EE gatherable loot tables -> Wizden entity tables.  # #Cythisiax Added

EE `entityLootTable` prototypes (entries: id / prob / amount / maxAmount) become Wizden `entityTable`
prototypes, and a Gatherable `loot:` entry that names a table by id becomes `!type:NestedSelector`.
Wizden reads Gatherable.loot as Dictionary<string, EntityTableSelector>; a bare id there makes the whole
entity prototype fail to load (EntityTableTypeSerializer cast error), so every wild plant vanished.

Text-level rewrite, byte-preserving elsewhere; idempotent. Usage:
    python -I Tools/f14port/loottables.py [--dry-run] [ROOT ...]
Default roots: Content.FT14/Resources/Prototypes and F14Pending/Resources/Prototypes.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
ROOTS = [REPO / "Content.FT14/Resources/Prototypes", REPO / "F14Pending/Resources/Prototypes"]

TABLE_DOC = re.compile(r"^- type: entityLootTable[ \t]*\r?\n(?:(?!- type: ).*(?:\r?\n|$))*", re.M)
ENTRY = re.compile(r"^\s*-\s*id:\s*(\S+)\s*$|^\s+(prob|amount|maxAmount):\s*(\S+)\s*$")


def convert_table(doc: str) -> str:
    nl = "\r\n" if "\r\n" in doc else "\n"
    tid = re.search(r"^  id: (\S+)", doc, re.M)
    if not tid:
        return doc
    entries: list[dict[str, str]] = []
    in_entries = False
    for line in doc.splitlines():
        if re.match(r"^  entries:\s*$", line):
            in_entries = True
            continue
        if not in_entries:
            continue
        m = ENTRY.match(line)
        if not m:
            if line.strip() and not line.startswith("    ") and not line.startswith("  -"):
                in_entries = False
            continue
        if m.group(1):
            entries.append({"id": m.group(1)})
        elif entries:
            entries[-1][m.group(2)] = m.group(3)
    if not entries:
        return doc

    def sel(e: dict[str, str], ind: str) -> list[str]:
        out = [f"{ind}id: {e['id']}"]
        prob = e.get("prob")
        if prob is not None and float(prob) != 1:
            out.append(f"{ind}prob: {prob}")
        lo = int(float(e.get("amount", "1")))
        hi = int(float(e.get("maxAmount", e.get("amount", "1"))))
        if hi > lo:
            out += [f"{ind}amount: !type:RangeNumberSelector", f"{ind}  range: {lo}, {hi}"]
        elif lo != 1:
            out.append(f"{ind}amount: !type:ConstantNumberSelector")
            out.append(f"{ind}  value: {lo}")
        return out

    lines = ["- type: entityTable # #Cythisiax Edited - EE entityLootTable (id/prob/amount/maxAmount)",
             f"  id: {tid.group(1)}"]
    if len(entries) == 1:
        lines.append("  table: !type:EntSelector")
        lines += sel(entries[0], "    ")
    else:  # EE rolls every entry independently
        lines += ["  table: !type:AllSelector", "    children:"]
        for e in entries:
            body = sel(e, "      ")
            lines.append("    - " + body[0].strip())
            lines += body[1:]
    trail = doc[len(doc.rstrip("\r\n")):]
    return nl.join(lines) + (trail or nl)


LOOT_BLOCK = re.compile(r"^(?P<ind> +)loot:[ \t]*\r?\n(?P<body>(?:(?P=ind)  \S.*(?:\r?\n|$))+)", re.M)


def convert_loot(text: str, tables: set[str]) -> tuple[str, int]:
    n = 0

    def fix(m: re.Match) -> str:
        nonlocal n
        ind = m.group("ind")
        out = []
        for line in m.group("body").splitlines(keepends=True):
            lm = re.match(rf"^{ind}  (\w+): ([A-Za-z0-9_-]+)[ \t]*(#.*)?(\r?\n|$)", line)
            if lm and lm.group(2) in tables:
                n += 1
                out.append(f"{ind}  {lm.group(1)}: !type:NestedSelector{(' ' + lm.group(3)) if lm.group(3) else ''}{lm.group(4) or chr(10)}")
                out.append(f"{ind}    tableId: {lm.group(2)}{lm.group(4) or chr(10)}")
            else:
                out.append(line)
        return f"{ind}loot:" + m.group(0)[len(ind) + 5:len(m.group(0)) - len(m.group("body"))] + "".join(out)

    return LOOT_BLOCK.sub(fix, text), n


def main() -> int:
    dry = "--dry-run" in sys.argv
    roots = [Path(a) for a in sys.argv[1:] if not a.startswith("--")] or ROOTS
    files = [p for r in roots if r.exists() for p in sorted(r.rglob("*.yml"))]
    texts = {p: p.read_text(encoding="utf-8-sig") for p in files}
    tables: set[str] = set()
    for t in texts.values():
        for d in re.finditer(r"^- type: (?:entityLootTable|entityTable)[^\n]*\n  id: (\S+)", t, re.M):
            tables.add(d.group(1))
    nt = nl = nf = 0
    for p, t in texts.items():
        new = t
        if "type: entityLootTable" in new:
            new, k = TABLE_DOC.subn(lambda m: convert_table(m.group(0)), new)
            nt += k
        if "loot:" in new and "type: Gatherable" in new:
            new, k = convert_loot(new, tables)
            nl += k
        if new != t:
            nf += 1
            if not dry:
                p.write_text(new, encoding="utf-8")
    print(f"{nt} loot tables, {nl} gatherable loot entries, {nf} files {'would change' if dry else 'changed'}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
