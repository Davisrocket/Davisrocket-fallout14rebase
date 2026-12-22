#!/usr/bin/env python3
# #Cythisiax Added - YAML linter gate for local CI. The port starts with known linter errors (fork prototypes
# that name ids still quarantined in F14Pending), so the gate fails only on errors not in the known list,
# and on a linter that did not finish (startup errors). Messages are compared without file paths, so moving
# a file between folders does not count as a new error.
#
#   python Tools/ci/lint_gate.py <linter log> Tools/ci/yaml-lint-known.txt            # check
#   python Tools/ci/lint_gate.py <linter log> Tools/ci/yaml-lint-known.txt --update   # accept the current set
import re
import sys
from pathlib import Path

PREFIX = re.compile(r"^::error in \S+ +")


def messages(log: str) -> set[str]:
    return {PREFIX.sub("", line).rstrip() for line in log.splitlines() if line.startswith("::error")}


def main() -> int:
    log_path, known_path = Path(sys.argv[1]), Path(sys.argv[2])
    update = "--update" in sys.argv[3:]
    log = log_path.read_text(encoding="utf-8", errors="replace")

    # #Cythisiax Fixed - a clean run prints "No errors found in N ms", which the gate read as a startup failure
    if "Unhandled exception" in log or not re.search(r"(?:\d+|No) errors found in", log):
        print("Linter did not finish: startup failure. First error lines:")
        for line in [l for l in log.splitlines() if "[ERRO]" in l or "Unhandled" in l][:20]:
            print("  " + line[:400])
        return 1

    current = messages(log)
    if update:
        known_path.write_text("\n".join(sorted(current)) + "\n", encoding="utf-8", newline="\n")
        print(f"Known list updated: {len(current)} messages")
        return 0

    known = set(known_path.read_text(encoding="utf-8").splitlines()) if known_path.exists() else set()
    new = sorted(current - known)
    fixed = len(known - current)
    print(f"{len(current)} distinct messages, {len(new)} new, {fixed} known ones gone")
    for line in new:
        print(f"::error ::NEW {line}")
    if fixed and not new:
        print("Errors went away: refresh the list with --update so they cannot come back unnoticed.")
    return 1 if new else 0


if __name__ == "__main__":
    sys.exit(main())
