#!/usr/bin/env python3
# #Cythisiax Added - Batch 6: the fork's EE loadouts onto Wizden's lobby loadouts.
"""Converts the fork's EE loadout prototypes onto Wizden's loadout system, in place, in both prototype roots.

EE model: one global list of `loadout` entries (category tab, point cost, requirements, items) with
`characterItemGroup` caps ("pick at most N of these") and `loadoutCategory` tabs, one point budget.
Wizden model: per job a `roleLoadout` (point budget, list of groups), `loadoutGroup` (tab with min/max picks,
list of loadouts), `loadout` (effects that gate it, gear).

What this writes:
- every EE `loadout` becomes a Wizden `loadout` (dummyEntity = first item, effects = cost + requirements) plus an
  `f14LoadoutGear` with the same id (the items and how they go on; Content.FT14 F14LoadoutGearSystem puts them on);
- every `characterItemGroup` of loadouts becomes a `loadoutGroup` (maxLimit = maxItems, minLimit 0);
- every `loadoutCategory` becomes a `loadoutGroup` `F14Loadout<Category>` holding the loadouts no item group caps;
- `_ft14/Loadouts/role_loadouts.yml` (live root): a `roleLoadout` per fork job with the groups it can pick from,
  14 points (the fork's game.loadouts_points);
- the group names in Content.FT14 Locale `_ft14/loadouts/groups.ftl`.
Requirements: jobs/departments/species/traits -> FT14 effects; time -> Wizden JobRequirementLoadoutEffect;
item groups -> the group itself. Re-runnable: converted files are recognised and only the computed lists change.
"""
from __future__ import annotations

import io
import re
import sys
from collections import Counter, defaultdict
from pathlib import Path

from ruamel.yaml import YAML
from ruamel.yaml.comments import CommentedMap, CommentedSeq
from ruamel.yaml.tag import Tag

sys.path.insert(0, str(Path(__file__).resolve().parent))
import pendingref  # noqa: E402

REPO = Path(__file__).resolve().parents[2]
LIVE = REPO / "Content.FT14/Resources/Prototypes"
PENDING = REPO / "F14Pending/Resources/Prototypes"
WIZDEN = REPO / "Resources/Prototypes"
ROLE_FILE = LIVE / "_ft14/Loadouts/role_loadouts.yml"
# #Cythisiax Added - a chameleonOutfit per fork job with a role loadout (Wizden's ChameleonJobLoadoutTest wants one
# for every round-start job); it holds only the job, so the outfit is the job's own starting gear
CHAMELEON_FILE = LIVE / "_ft14/Roles/chameleon_outfits.yml"
FTL_FILE = REPO / "Content.FT14/Resources/Locale/en-US/_ft14/loadouts/groups.ftl"
FORK_LOCALE = Path("E:/Codebase/fallout14/Resources/Locale/en-US")
POINTS = 14
MARK = "# #Cythisiax Edited - loadouts.py: EE loadout converted to Wizden loadout + f14LoadoutGear"

# tab order in the lobby; item groups sit with the category most of their loadouts came from
CATEGORY_ORDER = ["Uniform", "Outer", "Head", "Mask", "Eyes", "Neck", "Hands", "Shoes", "Accessories", "Items",
                  "Weapons", "Roles", "Uncategorized"]

stats: Counter = Counter()
notes: list[str] = []


def make_yaml() -> YAML:
    y = YAML(typ="rt")
    y.preserve_quotes = True
    y.width = 4096
    y.indent(mapping=2, sequence=4, offset=2)
    return y


def tag_of(node) -> str | None:
    tag = getattr(node, "tag", None)
    value = getattr(tag, "value", None) if tag is not None else None
    if value and value.startswith("!type:"):
        return value[len("!type:"):]
    return None


def tagged(name: str, items: list[tuple[str, object]]) -> CommentedMap:
    m = CommentedMap()
    for k, v in items:
        m[k] = v
    m.yaml_set_ctag(Tag(suffix=f"!type:{name}"))
    return m


def plain_list(v) -> list:
    if v is None:
        return []
    if isinstance(v, (list, tuple)):
        return [str(x) for x in v]
    return [str(v)]


def flow(items: list[str]) -> CommentedSeq:
    s = CommentedSeq(items)
    return s


def seconds(v) -> str:
    """EE wrote times as seconds; Wizden TimeSpan fields read '<n>s'... ints are read as seconds too."""
    return v


# --------------------------------------------------------------------------- requirements -> effects

def convert_requirement(req, lid: str, groups: list[str]) -> list[CommentedMap]:
    name = tag_of(req) or "?"
    inverted = bool(req.get("inverted", False)) if isinstance(req, dict) else False
    inv = [("inverted", True)] if inverted else []
    if name == "CharacterItemGroupRequirement":
        groups.append(str(req.get("group")))
        return []
    if name == "CharacterJobRequirement":
        return [tagged("F14JobLoadoutEffect", [("jobs", flow(plain_list(req.get("jobs"))))] + inv)]
    if name == "CharacterDepartmentRequirement":
        return [tagged("F14DepartmentLoadoutEffect", [("departments", flow(plain_list(req.get("departments"))))] + inv)]
    if name == "CharacterSpeciesRequirement":
        return [tagged("F14SpeciesLoadoutEffect", [("species", flow(plain_list(req.get("species"))))] + inv)]
    if name == "CharacterTraitRequirement":
        return [tagged("F14TraitLoadoutEffect", [("traits", flow(plain_list(req.get("traits"))))] + inv)]
    if name in ("CharacterDepartmentTimeRequirement", "CharacterPlaytimeRequirement", "CharacterOverallTimeRequirement"):
        out = []
        for bound, inv_flag in (("min", inverted), ("max", not inverted)):
            if bound not in req:
                continue
            fields: list[tuple[str, object]] = []
            if name == "CharacterDepartmentTimeRequirement":
                kind = "DepartmentTimeRequirement"
                fields.append(("department", str(req.get("department"))))
            elif name == "CharacterPlaytimeRequirement":
                kind = "RoleTimeRequirement"
                fields.append(("role", str(req.get("tracker"))))
            else:
                kind = "OverallPlaytimeRequirement"
            fields.append(("time", req[bound]))
            if inv_flag:
                fields.append(("inverted", True))
            out.append(tagged("JobRequirementLoadoutEffect", [("requirement", tagged(kind, fields))]))
        return out
    notes.append(f"`{lid}`: requirement dropped, no Wizden equivalent: {name}")
    stats["requirements_dropped"] += 1
    return []


# --------------------------------------------------------------------------- per-file conversion

GEAR_FIELDS = (("exclusive", "exclusive"), ("customName", "customName"), ("customDescription", "customDescription"),
               ("customColorTint", "customColorTint"), ("canBeHeirloom", "canBeHeirloom"))


def is_ee_loadout(it) -> bool:
    return isinstance(it, dict) and it.get("type") == "loadout" and "items" in it


def wizden_loadout_ids() -> set[str]:
    ids = set()
    for path in WIZDEN.rglob("*.yml"):
        text = path.read_text(encoding="utf-8", errors="ignore")
        if "type: loadout" in text:
            ids |= set(re.findall(r"^- type: loadout\s*\n\s+id: (\S+)", text, re.M))
    return ids


WIZDEN_LOADOUTS: set[str] = set()
KNOWN: set[str] = set()


def rename(lid: str) -> str:
    """#Cythisiax Added - a fork loadout id Wizden already uses (Cane) gets an F14 prefix."""
    return f"F14{lid}" if lid in WIZDEN_LOADOUTS else lid


def convert_loadout(it: CommentedMap, info: dict) -> tuple[CommentedMap, CommentedMap]:
    lid = rename(str(it["id"]))
    items = plain_list(it.get("items"))
    groups: list[str] = []
    effects = CommentedSeq()
    cost = it.get("cost", 1)
    try:
        cost_n = int(cost)
    except (TypeError, ValueError):
        cost_n = 1
    if cost_n > 0:
        effects.append(tagged("PointsCostLoadoutEffect", [("cost", cost_n)]))
    for req in it.get("requirements") or []:
        effects.extend(convert_requirement(req, lid, groups))
    if it.get("components"):
        notes.append(f"`{lid}`: EE loadout components dropped: {list(it['components'])}")
    if it.get("functions"):
        notes.append(f"`{lid}`: EE loadout functions dropped")

    out = CommentedMap()
    out["type"] = "loadout"
    out["id"] = lid
    if items:
        out["dummyEntity"] = items[0]
    if effects:
        out["effects"] = effects
    out.yaml_set_start_comment(MARK)

    gear = CommentedMap()
    gear["type"] = "f14LoadoutGear"
    gear["id"] = lid
    gear["items"] = flow(items)
    for src, dst in GEAR_FIELDS:
        if src in it:
            gear[dst] = it[src]

    info[lid] = {
        "category": str(it.get("category", "Uncategorized")),
        "groups": groups,
        "effects": effects,
    }
    stats["loadouts"] += 1
    return out, gear


def read_wizden_loadout(it, info: dict, gear_index: dict) -> None:
    """A loadout this script already wrote: recover what the group and role passes need."""
    lid = str(it["id"])
    if lid not in gear_index:
        return
    effects = it.get("effects") or []
    info[lid] = {"category": gear_index[lid].get("category", "Uncategorized"),
                 "groups": gear_index[lid].get("groups", []), "effects": effects}


def dump(y: YAML, docs) -> str:
    buf = io.StringIO()
    y.dump(docs, buf)
    out = buf.getvalue()
    # the fork writes top-level documents at column 0; ruamel's sequence offset indents the root list too
    lines = out.split("\n")
    if all(not ln or ln.startswith("  ") or ln.lstrip().startswith("#") for ln in lines):
        out = "\n".join(ln[2:] if ln.startswith("  ") else ln for ln in lines)
    return out


# --------------------------------------------------------------------------- main

def iter_files():
    for root in (LIVE, PENDING):
        for path in sorted(root.rglob("*.yml")):
            yield root, path


def load(path: Path):
    text = path.read_text(encoding="utf-8")
    marked = pendingref.PREFIX in text or pendingref.NEW in text
    if marked:
        text = pendingref.strip_marks(text)
    return text


def main() -> int:
    y = make_yaml()
    WIZDEN_LOADOUTS.update(wizden_loadout_ids())
    info: dict[str, dict] = {}
    item_groups: dict[str, dict] = {}       # id -> {"max": n, "members": [...], "path": Path}
    categories: dict[str, Path] = {}
    meta_path = REPO / "Tools/f14port/loadouts_meta.yml"
    meta = (y.load(meta_path.read_text(encoding="utf-8")) if meta_path.exists() else None) or {}

    # pass 1: convert loadouts in place, collect groups and categories
    for root, path in iter_files():
        text = load(path)
        if not any(k in text for k in ("type: loadout", "type: characterItemGroup", "type: loadoutCategory",
                                       "type: loadoutGroup")):
            continue
        try:
            docs = y.load(text)
        except Exception as exc:  # noqa: BLE001
            notes.append(f"`{path}`: parse error, skipped: {exc}")
            continue
        if not isinstance(docs, list):
            continue
        changed = False
        out_docs = CommentedSeq()
        for it in docs:
            if is_ee_loadout(it):
                wl, gear = convert_loadout(it, info)
                nid = rename(str(it["id"]))
                meta[nid] = {"category": info[nid]["category"], "groups": info[nid]["groups"]}
                out_docs.append(wl)
                out_docs.append(gear)
                changed = True
                continue
            if isinstance(it, dict) and it.get("type") == "loadout":
                read_wizden_loadout(it, info, meta)
            if isinstance(it, dict) and it.get("type") == "characterItemGroup":
                members = [rename(str(x.get("id"))) for x in it.get("items") or []
                           if isinstance(x, dict) and x.get("type") == "loadout"]
                # #Cythisiax Fixed - only groups of loadouts; trait groups (accents, plain id lists) stay as they are
                if members:
                    gid = str(it["id"])
                    item_groups[gid] = {"max": int(it.get("maxItems", 1)), "members": members, "path": path}
                    g = CommentedMap()
                    g["type"] = "loadoutGroup"
                    g["id"] = gid
                    g["name"] = f"f14-loadout-group-{gid}"
                    g["minLimit"] = 0
                    g["maxLimit"] = int(it.get("maxItems", 1))
                    g["loadouts"] = flow(members)
                    g.yaml_set_start_comment("# #Cythisiax Edited - loadouts.py: EE characterItemGroup -> Wizden loadoutGroup")
                    out_docs.append(g)
                    changed = True
                    stats["item_groups"] += 1
                    continue
            if isinstance(it, dict) and it.get("type") == "loadoutGroup" and str(it.get("name", "")).startswith("f14-loadout-group-"):
                gid = str(it["id"])
                if gid.startswith("F14Loadout"):
                    categories[gid[len("F14Loadout"):]] = path
                else:
                    item_groups[gid] = {"max": int(it.get("maxLimit", 1)), "members": plain_list(it.get("loadouts")),
                                        "path": path}
            if isinstance(it, dict) and it.get("type") == "loadoutCategory":
                cat = str(it["id"])
                categories[cat] = path
                g = CommentedMap()
                g["type"] = "loadoutGroup"
                g["id"] = f"F14Loadout{cat}"
                g["name"] = f"f14-loadout-group-F14Loadout{cat}"
                g["minLimit"] = 0
                g["maxLimit"] = 99
                g["loadouts"] = flow([])
                g.yaml_set_start_comment("# #Cythisiax Edited - loadouts.py: EE loadoutCategory -> Wizden loadoutGroup")
                out_docs.append(g)
                changed = True
                continue
            out_docs.append(it)
        if changed:
            docs[:] = list(out_docs)  # keep the file's own header comment
            path.write_text(dump(y, docs), encoding="utf-8", newline="\n")
            stats["files_written"] += 1

    # membership: a loadout capped by an item group lives there, otherwise in its category's group
    for lid, inf in info.items():
        placed = False
        for gid in inf["groups"]:
            if gid in item_groups:
                if lid not in item_groups[gid]["members"]:
                    item_groups[gid]["members"].append(lid)
                placed = True
        for gid, g in item_groups.items():
            if lid in g["members"]:
                placed = True
        inf["placed"] = placed
    cat_members: dict[str, list[str]] = defaultdict(list)
    for lid, inf in sorted(info.items()):
        if not inf["placed"]:
            cat_members[inf["category"]].append(lid)
    for cat in cat_members:
        if cat not in categories:
            categories[cat] = LIVE / "_ft14/Loadouts/categories_generated.yml"

    # pass 2: write the computed group lists
    KNOWN.clear()
    KNOWN.update(info)
    write_groups(y, item_groups, categories, cat_members)

    # role loadouts
    write_roles(y, info, item_groups, cat_members)
    write_ftl(item_groups, categories)

    meta_path.write_text(dump(y, meta), encoding="utf-8", newline="\n")
    print("loadouts: counts")
    for k in sorted(stats):
        print(f"  {k}: {stats[k]}")
    for n in notes[:40]:
        print("  note:", n)
    if len(notes) > 40:
        print(f"  note: ... {len(notes) - 40} more")
    return 0


def write_groups(y, item_groups, categories, cat_members) -> None:
    by_path: dict[Path, dict[str, list[str]]] = defaultdict(dict)
    known = set(KNOWN)
    for gid, g in item_groups.items():
        # #Cythisiax Fixed - the fork's groups list a few loadouts it never defined (or commented out); drop those
        by_path[g["path"]][gid] = [m for m in g["members"] if m in known]
    for cat, path in categories.items():
        by_path[path][f"F14Loadout{cat}"] = cat_members.get(cat, [])
    for path, groups in by_path.items():
        if path.exists():
            text = load(path)
            docs = y.load(text) or CommentedSeq()
        else:
            docs = CommentedSeq()
            docs.yaml_set_start_comment("# #Cythisiax Added - loadouts.py: loadout groups for EE categories with no file")
        seen = set()
        for it in docs:
            if isinstance(it, dict) and it.get("type") == "loadoutGroup" and str(it.get("id")) in groups:
                it["loadouts"] = flow(sorted(set(groups[str(it["id"])]), key=groups[str(it["id"])].index))
                seen.add(str(it["id"]))
        for gid, members in groups.items():
            if gid in seen:
                continue
            g = CommentedMap()
            g["type"] = "loadoutGroup"
            g["id"] = gid
            g["name"] = f"f14-loadout-group-{gid}"
            g["minLimit"] = 0
            g["maxLimit"] = 99
            g["loadouts"] = flow(members)
            docs.append(g)
        new = dump(y, docs)
        if not path.exists() or load(path) != new:
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(new, encoding="utf-8", newline="\n")


def fork_jobs() -> dict[str, set[str]]:
    """Fork job ids, and the departments each one is in."""
    jobs: set[str] = set()
    depts: dict[str, set[str]] = defaultdict(set)
    y = YAML(typ="safe")
    for root in (LIVE, PENDING):
        for path in root.rglob("*.yml"):
            text = path.read_text(encoding="utf-8")
            if "type: job" not in text and "type: department" not in text:
                continue
            for m in re.finditer(r"^- type: job\s*\n(?:\s+.*\n)*?\s+id: (\S+)", pendingref.strip_marks(text), re.M):
                jobs.add(m.group(1))
            try:
                docs = y.load(pendingref.strip_marks(text)) or []
            except Exception:  # noqa: BLE001
                continue
            for it in docs if isinstance(docs, list) else []:
                if isinstance(it, dict) and it.get("type") == "department":
                    for r in it.get("roles") or []:
                        depts[str(r)].add(str(it.get("id")))
    return {j: depts.get(j, set()) for j in jobs}


def wizden_role_ids() -> set[str]:
    ids = set()
    for path in WIZDEN.rglob("*.yml"):
        text = path.read_text(encoding="utf-8", errors="ignore")
        if "type: roleLoadout" in text:
            ids |= set(re.findall(r"^- type: roleLoadout\s*\n\s+id: (\S+)", text, re.M))
    return ids


def allowed(effects, job: str, job_depts: set[str]) -> bool:
    for e in effects or []:
        name = tag_of(e)
        if name == "F14JobLoadoutEffect":
            if (job in plain_list(e.get("jobs"))) == bool(e.get("inverted", False)):
                return False
        elif name == "F14DepartmentLoadoutEffect":
            if bool(job_depts & set(plain_list(e.get("departments")))) == bool(e.get("inverted", False)):
                return False
    return True


def group_category(members: list[str], info: dict) -> str:
    c = Counter(info[m]["category"] for m in members if m in info)
    return c.most_common(1)[0][0] if c else "Uncategorized"


def order_key(cat: str) -> int:
    return CATEGORY_ORDER.index(cat) if cat in CATEGORY_ORDER else len(CATEGORY_ORDER)


# #Cythisiax Added - job ids defined in the live roots (Wizden + Content.FT14); a chameleonOutfit may name only these
def live_jobs() -> set[str]:
    out: set[str] = set()
    for root in (WIZDEN, LIVE):
        for p in root.rglob("*.yml"):
            text = p.read_text(encoding="utf-8", errors="ignore")
            out.update(re.findall(r"^- type: job\s*\n(?:  .*\n)*?  id: (\w+)", text, re.M))
    return out


def write_roles(y, info, item_groups, cat_members) -> None:
    groups: list[tuple[int, str, list[str]]] = []
    for gid, g in item_groups.items():
        groups.append((order_key(group_category(g["members"], info)), gid, g["members"]))
    for cat, members in cat_members.items():
        groups.append((order_key(cat), f"F14Loadout{cat}", members))
    groups.sort(key=lambda t: (t[0], t[1]))
    taken = wizden_role_ids()
    live = live_jobs()
    docs = CommentedSeq()
    chameleons = CommentedSeq()
    chameleons.yaml_set_start_comment(
        "# #Cythisiax Added - loadouts.py: a chameleonOutfit per fork job that has a role loadout; only the job, so\n"
        "# the outfit copies the job's starting gear. Generated, do not edit by hand.")
    docs.yaml_set_start_comment(
        "# #Cythisiax Added - loadouts.py: a Wizden roleLoadout per fork job, holding every loadout group it can\n"
        f"# pick from; {POINTS} points like the fork's game.loadouts_points. Generated, do not edit by hand.")
    for job, depts in sorted(fork_jobs().items()):
        rid = f"Job{job}"
        if rid in taken:
            continue
        gids = [gid for _, gid, members in groups
                if any(m in info and allowed(info[m]["effects"], job, depts) for m in members)]
        if not gids:
            continue
        r = CommentedMap()
        r["type"] = "roleLoadout"
        r["id"] = rid
        r["groups"] = flow(gids)
        r["points"] = POINTS
        docs.append(r)
        stats["role_loadouts"] += 1
        if job not in live:
            continue
        c = CommentedMap()
        c["type"] = "chameleonOutfit"
        c["id"] = f"F14{job}ChameleonOutfit"
        c["job"] = job
        chameleons.append(c)
    for path, seq in ((ROLE_FILE, docs), (CHAMELEON_FILE, chameleons)):
        path.parent.mkdir(parents=True, exist_ok=True)
        new = dump(y, seq)
        if not path.exists() or path.read_text(encoding="utf-8") != new:
            path.write_text(new, encoding="utf-8", newline="\n")


def readable(gid: str) -> str:
    s = re.sub(r"^(F14Loadout|N14Loadout|MisfitsLoadout|Misfits|N14|Loadout)", "", gid)
    s = re.sub(r"Group$", "", s)
    s = re.sub(r"(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", " ", s).strip()
    return s or gid


def write_ftl(item_groups, categories) -> None:
    fork = {}
    if FORK_LOCALE.exists():
        for f in FORK_LOCALE.rglob("*.ftl"):
            for m in re.finditer(r"^loadout-category-(\w+)\s*=\s*(.+)$", f.read_text(encoding="utf-8", errors="ignore"), re.M):
                fork.setdefault(m.group(1), m.group(2).strip())
    lines = ["# #Cythisiax Added - loadouts.py: lobby tab names of the fork's loadout groups. Generated."]
    for cat in sorted(categories):
        lines.append(f"f14-loadout-group-F14Loadout{cat} = {fork.get(cat, readable(cat))}")
    for gid in sorted(item_groups):
        lines.append(f"f14-loadout-group-{gid} = {readable(gid)}")
    FTL_FILE.parent.mkdir(parents=True, exist_ok=True)
    new = "\n".join(lines) + "\n"
    if not FTL_FILE.exists() or FTL_FILE.read_text(encoding="utf-8") != new:
        FTL_FILE.write_text(new, encoding="utf-8", newline="\n")


if __name__ == "__main__":
    sys.exit(main())
