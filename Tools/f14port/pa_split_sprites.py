# #Cythisiax Added - Cuts every old power armor suit's worn sprite into per-part sprites for the modular PA frame,
# and unpacks the frame sprite from Uranium Fever's frame.rsic. Idempotent: rerun any time. See docs/f14-port/pa-frame-design.md section 9.
#
# Run from the repo root:  python -I Tools/f14port/pa_split_sprites.py
# Needs Pillow and PyYAML.
import json
import os
import re
import sys

import yaml
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
FT14_RES = os.path.join(ROOT, "Content.FT14", "Resources")
PROTO = os.path.join(FT14_RES, "Prototypes", "_ft14", "Entities")
OUT_DIR = os.path.join(FT14_RES, "Textures", "_ft14", "Objects", "Specific", "PowerArmor")
TEXTURE_ROOTS = [os.path.join(FT14_RES, "Textures"), os.path.join(ROOT, "Resources", "Textures")]

UF_FRAME_RSIC = r"C:\tmp\uranium-fever-client\Textures\_Nuclear14\Clothing\Power Armor\frame.rsic"

# #Cythisiax Fixed - UF's own file says "Taken from MS13" under CC-BY-SA-3.0, but the art is Mojave Sun 13's, whose readme
# puts every icon in its mojave folder under CC-BY-NC-SA-3.0. All four directions match the state "frame" there exactly.
FRAME_LICENSE = "CC-BY-NC-SA-3.0"
FRAME_COPYRIGHT = ("Taken from mojave-sun-13 at https://github.com/Mojave-Sun/mojave-sun-13/blob/"
                   "8fb5efc941504c6ad498acc48eccfc892398c287/mojave/icons/mob/large-worn-icons/32x48/armor.dmi (state frame)"
                   "; cropped to 32x32 (bottom aligned) and split into regions for the modular PA frame")

# Prototype files (or folders) that hold the PA suits.
SOURCES = [
    os.path.join(PROTO, "Clothing", "OuterClothing", "powerarmor.yml"),
    os.path.join(PROTO, "Clothing", "OuterClothing", "powerarmor_corvax.yml"),
    os.path.join(PROTO, "Clothing", "OuterClothing", "PowerArmor"),
    os.path.join(PROTO, "Clothing", "Legion", "legionpa.yml"),
    os.path.join(PROTO, "Clothing", "Legion", "principes_pa.yml"),
    os.path.join(PROTO, "Objects", "Clothing", "OuterClothing", "ncr_heavy_trooper_pa.yml"),
    os.path.join(PROTO, "Objects", "Clothing", "OuterClothing", "ncr_salvaged_pa.yml"),
]

SUIT_STATE = "equipped-OUTERCLOTHING"

# ---------------------------------------------------------------------------------------------
# TUNABLE REGION MASKS. All numbers are fractions of the opaque bounding box of the source
# direction (so they work for any RSI size). Every opaque pixel goes to exactly one part.
# ---------------------------------------------------------------------------------------------
# South / north views
LEG_TOP = 0.62      # rows at or below this fraction of the height are legs (split at the centre column)
ARM_TOP = 0.18      # arms start this far down (shoulders above stay on the torso)
ARM_FRAC = 0.24     # arm = this fraction of the width on each outer side, between ARM_TOP and LEG_TOP
# East / west views (side on). The near limb takes the front pixels, the far limb the back pixels.
SIDE_LEG_TOP = 0.62
SIDE_ARM_TOP = 0.18
SIDE_ARM_BAND = 0.30  # near arm = columns within centre +/- this fraction of the width, between SIDE_ARM_TOP and SIDE_LEG_TOP
# Far arm gets no pixels in a side view (it is behind the body); far leg takes the back half of the leg rows.

DIRS = ["south", "north", "east", "west"]  # RSI direction order
BODY_STATES = ["torso", "arm-left", "arm-right", "leg-left", "leg-right"]


def classify(x, y, d, box):
    """Return the part name for an opaque pixel at (x, y) in direction index d (0 S, 1 N, 2 E, 3 W)."""
    x0, y0, x1, y1 = box
    w = x1 - x0
    h = y1 - y0
    cx = x0 + w / 2.0
    if d in (0, 1):
        # Facing south the character's left is on the viewer's right; facing north it is on the viewer's left.
        viewer_left_is_char_left = d == 1
        if y >= y0 + LEG_TOP * h:
            on_viewer_left = x + 0.5 < cx
            return "leg-left" if on_viewer_left == viewer_left_is_char_left else "leg-right"
        if y >= y0 + ARM_TOP * h:
            edge = ARM_FRAC * w
            if x < x0 + edge:
                return "arm-left" if viewer_left_is_char_left else "arm-right"
            if x >= x1 - edge:
                return "arm-right" if viewer_left_is_char_left else "arm-left"
        return "torso"
    # Side views. East faces right: the character's right side is toward the camera. West: left side.
    near = "right" if d == 2 else "left"
    far = "left" if near == "right" else "right"
    front_is_high_x = d == 2
    if y >= y0 + SIDE_LEG_TOP * h:
        in_front = (x + 0.5 >= cx) == front_is_high_x
        return "leg-" + (near if in_front else far)
    if y >= y0 + SIDE_ARM_TOP * h and abs(x + 0.5 - cx) <= SIDE_ARM_BAND * w:
        return "arm-" + near
    return "torso"


# ---------------------------------------------------------------------------------------------
# RSI helpers
# ---------------------------------------------------------------------------------------------
def frames_of(state):
    delays = state.get("delays")
    return len(delays[0]) if delays else 1


def read_state_tiles(rsi_dir, state_name):
    """Return (tiles, size, meta) where tiles[dir] is a PIL RGBA tile, or (None, reason, meta)."""
    with open(os.path.join(rsi_dir, "meta.json"), encoding="utf-8") as f:
        meta = json.load(f)
    size = (meta["size"]["x"], meta["size"]["y"])
    index = 0
    target = None
    for st in meta["states"]:
        dirs = st.get("directions", 1)
        frames = frames_of(st)
        if st["name"] == state_name:
            target = (st, index)
            break
        index += dirs * frames
    if target is None:
        return None, "state %s missing" % state_name, None
    st, index = target
    dirs = st.get("directions", 1)
    frames = frames_of(st)
    if dirs != 4:
        return None, "state %s has %d directions" % (state_name, dirs), None
    png = os.path.join(rsi_dir, state_name + ".png")
    if os.path.isfile(png):
        img = Image.open(png).convert("RGBA")
        cols = max(img.width // size[0], 1)
        base = 0
    else:
        # Older RSIs keep all states in one sheet only when the png is named after the state; RSIs always do.
        return None, "no png for state %s" % state_name, None
    tiles = []  # tiles[dir][frame]; RSI order is direction major, frame minor
    for i in range(4):
        row = []
        for fr in range(frames):
            n = base + i * frames + fr
            tx = (n % cols) * size[0]
            ty = (n // cols) * size[1]
            row.append(img.crop((tx, ty, tx + size[0], ty + size[1])))
        tiles.append(row)
    delays = st.get("delays")
    return tiles, size, (meta, delays)


def write_rsi(out_dir, size, states, license_, copyright_):
    """states: list of (name, dirs, delays). dirs[d] is a list of frame tiles for direction d.
    Each state becomes its own png, tiles in direction-major, frame-minor order."""
    os.makedirs(out_dir, exist_ok=True)
    meta_states = []
    wanted = set()
    for name, dirs, delays in states:
        flat = [t for d in dirs for t in d]
        n = len(flat)
        cols = 2 if n == 4 else (4 if n > 4 else 1)
        rows = (n + cols - 1) // cols
        sheet = Image.new("RGBA", (size[0] * cols, size[1] * rows), (0, 0, 0, 0))
        for i, t in enumerate(flat):
            sheet.paste(t, ((i % cols) * size[0], (i // cols) * size[1]))
        fname = name + ".png"
        wanted.add(fname)
        sheet.save(os.path.join(out_dir, fname), optimize=False)
        entry = {"name": name}
        if len(dirs) == 4:
            entry["directions"] = 4
        if delays:
            entry["delays"] = delays
        meta_states.append(entry)
    meta = {"version": 1, "license": license_, "copyright": copyright_,
            "size": {"x": size[0], "y": size[1]}, "states": meta_states}
    with open(os.path.join(out_dir, "meta.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(meta, f, indent=2)
        f.write("\n")
    # Remove stale pngs from older runs.
    for fn in os.listdir(out_dir):
        if fn.endswith(".png") and fn not in wanted:
            os.remove(os.path.join(out_dir, fn))


# ---------------------------------------------------------------------------------------------
# Prototype scanning
# ---------------------------------------------------------------------------------------------
class AnyLoader(yaml.SafeLoader):
    pass


def _any_tag(loader, suffix, node):
    if isinstance(node, yaml.MappingNode):
        return loader.construct_mapping(node, deep=True)
    if isinstance(node, yaml.SequenceNode):
        return loader.construct_sequence(node, deep=True)
    return loader.construct_scalar(node)


AnyLoader.add_multi_constructor("!", _any_tag)


def yaml_files(path):
    if os.path.isdir(path):
        for dp, _, fns in os.walk(path):
            for fn in sorted(fns):
                if fn.endswith(".yml"):
                    yield os.path.join(dp, fn)
    elif os.path.isfile(path):
        yield path
    else:
        print("WARNING: source missing: " + path)


def load_entities():
    ents = {}
    for src in SOURCES:
        for fp in yaml_files(src):
            with open(fp, encoding="utf-8") as f:
                try:
                    docs = yaml.load(f, Loader=AnyLoader)
                except yaml.YAMLError as e:
                    print("WARNING: cannot parse %s: %s" % (fp, e))
                    continue
            for d in docs or []:
                if isinstance(d, dict) and d.get("type") == "entity" and "id" in d:
                    ents[d["id"]] = d
    return ents


def comp(ent, name):
    for c in ent.get("components") or []:
        if isinstance(c, dict) and c.get("type") == name:
            return c
    return None


def resolve(ents, eid, seen=None):
    """Return (has_integrity, sprite) following parents that live in the scanned files."""
    seen = seen or set()
    if eid in seen or eid not in ents:
        return False, None
    seen.add(eid)
    ent = ents[eid]
    has = comp(ent, "PowerArmorIntegrity") is not None
    sprite = None
    for cname in ("Clothing", "Sprite"):
        c = comp(ent, cname)
        if c and c.get("sprite"):
            sprite = c["sprite"]
            break
    parents = ent.get("parent") or []
    if isinstance(parents, str):
        parents = [parents]
    for p in parents:
        ph, ps = resolve(ents, p, seen)
        has = has or ph
        if sprite is None:
            sprite = ps
    return has, sprite


def key_of(sprite):
    s = sprite.replace("\\", "/")
    for prefix in ("_ft14/Clothing/OuterClothing/", "_ft14/"):
        if s.startswith(prefix):
            s = s[len(prefix):]
            break
    if s.endswith(".rsi"):
        s = s[:-4]
    return s.replace("/", "_")


def find_rsi(sprite):
    for root in TEXTURE_ROOTS:
        p = os.path.join(root, sprite.replace("/", os.sep))
        if os.path.isdir(p):
            return p
    return None


# ---------------------------------------------------------------------------------------------
# Splitting
# ---------------------------------------------------------------------------------------------
def centred_icon(tile, size):
    bb = tile.getbbox()
    out = Image.new("RGBA", size, (0, 0, 0, 0))
    if bb is None:
        return out
    crop = tile.crop(bb)
    out.paste(crop, ((size[0] - crop.width) // 2, (size[1] - crop.height) // 2))
    return out


def split_tile(tile, d, size):
    """Split one tile of direction d into per-part tiles. Returns (dict part -> tile, total, placed)."""
    px = tile.load()
    bbox = tile.getchannel("A").point(lambda a: 255 if a > 0 else 0).getbbox()
    outs = {n: Image.new("RGBA", size, (0, 0, 0, 0)) for n in BODY_STATES}
    total = placed = 0
    if bbox is not None:
        opx = {n: o.load() for n, o in outs.items()}
        for y in range(size[1]):
            for x in range(size[0]):
                p = px[x, y]
                if p[3] == 0:
                    continue
                total += 1
                opx[classify(x, y, d, bbox)][x, y] = p
                placed += 1
    return outs, total, placed


def split_suit(key, rsi_dir):
    tiles, size, extra = read_state_tiles(rsi_dir, SUIT_STATE)
    if tiles is None:
        return size  # reason
    meta, delays = extra
    parts = {n: [] for n in BODY_STATES}
    for d, frames in enumerate(tiles):
        per = {n: [] for n in BODY_STATES}
        for tile in frames:
            outs, total, placed = split_tile(tile, d, size)
            assert total == placed
            for n in BODY_STATES:
                per[n].append(outs[n])
        for n in BODY_STATES:
            parts[n].append(per[n])
    states = [(n, parts[n], delays) for n in BODY_STATES]
    states.append(("icon-torso", [[centred_icon(parts["torso"][0][0], size)]], None))
    states.append(("icon-arm", [[centred_icon(parts["arm-left"][0][0], size)]], None))
    states.append(("icon-leg", [[centred_icon(parts["leg-left"][0][0], size)]], None))
    lic = meta.get("license", "unknown")
    cr = meta.get("copyright", "unknown")
    cr = cr.rstrip() + "; split into frame parts"
    write_rsi(os.path.join(OUT_DIR, "Parts", key + ".rsi"), size, states, lic, cr)
    return None


# ---------------------------------------------------------------------------------------------
# Frame sprite
# ---------------------------------------------------------------------------------------------
def unpack_frame():
    """Unpack UF frame.rsic (32x48 tiles, 4 directions, atlas 2x2) and crop each tile to 32x32 so
    the feet line up with the 32x32 suit sprites (both are bottom aligned, so we keep the bottom 32 rows)."""
    if not os.path.isfile(UF_FRAME_RSIC):
        if os.path.isfile(os.path.join(OUT_DIR, "frame.rsi", "meta.json")):
            print("frame: UF source not found, keeping existing frame.rsi")
        else:
            print("WARNING: frame source missing: " + UF_FRAME_RSIC)
        return
    img = Image.open(UF_FRAME_RSIC).convert("RGBA")
    meta_txt = img.info.get("robusttoolbox_rsic_meta", "{}")
    src_meta = json.loads(meta_txt)
    tw, th = src_meta["size"]["x"], src_meta["size"]["y"]
    cols = img.width // tw
    tiles = []
    for i in range(4):
        tx, ty = (i % cols) * tw, (i // cols) * th
        t = img.crop((tx, ty, tx + tw, ty + th))
        tiles.append(t.crop((0, th - 32, tw, th)))
    icon = centred_icon(tiles[0], (32, 32))
    write_rsi(os.path.join(OUT_DIR, "frame.rsi"), (32, 32), [("frame", [[t] for t in tiles], None), ("icon", [[icon]], None)],
              FRAME_LICENSE, FRAME_COPYRIGHT)
    print("frame: wrote frame.rsi (%s)" % FRAME_LICENSE)


def split_frame():
    """Cut the frame sprite with the same masks as the parts into frame-torso, frame-arm-left and so on, so the
    visualizer can hide each region of bare frame once its part is fitted (nothing of the frame shows on a full set)."""
    rsi_dir = os.path.join(OUT_DIR, "frame.rsi")
    tiles, size, extra = read_state_tiles(rsi_dir, "frame")
    if tiles is None:
        print("WARNING: frame split skipped: " + str(size))
        return
    meta, delays = extra
    regions = {n: [] for n in BODY_STATES}
    for d, frames in enumerate(tiles):
        per = {n: [] for n in BODY_STATES}
        for tile in frames:
            outs, total, placed = split_tile(tile, d, size)
            assert total == placed
            for n in BODY_STATES:
                per[n].append(outs[n])
        for n in BODY_STATES:
            regions[n].append(per[n])
    icon_tiles, _, _ = read_state_tiles(rsi_dir, "frame")
    states = [("frame", tiles, delays)]
    states += [("frame-" + n, regions[n], delays) for n in BODY_STATES]
    states.append(("icon", [[centred_icon(icon_tiles[0][0], size)]], None))
    write_rsi(rsi_dir, size, states, meta.get("license", "CC-BY-SA-3.0"), meta.get("copyright", "unknown"))
    print("frame: split into " + ", ".join("frame-" + n for n in BODY_STATES))


# ---------------------------------------------------------------------------------------------
# Seams between pieces of different suits
# ---------------------------------------------------------------------------------------------
# #Cythisiax Added - every suit is cut at its own height and width, so a torso of one suit with the arms or legs of
# another left see-through slits at the joints. Torsos and legs now keep a little of their own suit's art under the joint.
# The layer above covers it on a matching set, so full sets look exactly as before.
SEAM_ROWS = 5  # how far art may reach under a joint, up or down (arms start between rows 9 and 14 across the suits)
SEAM_COLUMNS = 2  # and sideways


def _near(mask, x, y):
    """True if a pixel of the mask is close enough to (x, y) for art to be kept there. Stops strays far from the joint."""
    return (any((x, y + j) in mask for j in range(-SEAM_ROWS, SEAM_ROWS + 1))
            or any((x + i, y) in mask for i in range(-SEAM_COLUMNS, SEAM_COLUMNS + 1)))


def _between(mask_a, mask_b, x, y, size):
    """True if (x, y) has a pixel of mask_a on one side and one of mask_b on the other, or mask_a above and mask_b below."""
    left_a = any((i, y) in mask_a for i in range(x))
    right_a = any((i, y) in mask_a for i in range(x + 1, size[0]))
    left_b = any((i, y) in mask_b for i in range(x))
    right_b = any((i, y) in mask_b for i in range(x + 1, size[0]))
    if (left_a and right_b) or (right_a and left_b):
        return True
    return any((x, j) in mask_a for j in range(y)) and any((x, j) in mask_b for j in range(y + 1, size[1]))


def fill_seams():
    """Rewrites the body states of the frame and every part RSI in place. Rerunnable: the cut is redone from the whole suit."""
    sets = {}
    parts_dir = os.path.join(OUT_DIR, "Parts")
    folders = [(os.path.join(OUT_DIR, "frame.rsi"), "frame-")]
    folders += [(os.path.join(parts_dir, k), "") for k in sorted(os.listdir(parts_dir)) if k.endswith(".rsi")]
    for folder, prefix in folders:
        layers = {n: read_state_tiles(folder, prefix + n) for n in BODY_STATES}
        size = layers["torso"][1]
        dirs = []
        for d in range(4):
            frames = []
            for fr in range(len(layers["torso"][0][d])):
                whole = Image.new("RGBA", size, (0, 0, 0, 0))
                for n in ("leg-left", "leg-right", "torso", "arm-left", "arm-right"):
                    tile = layers[n][0][d][fr]
                    # Plain copy, not blending: the pieces hold the same art wherever they overlap.
                    whole.paste(tile, (0, 0), tile.getchannel("A").point(lambda a: 255 if a else 0))
                outs, _, _ = split_tile(whole, d, size)
                solid = {n: {(x, y) for y in range(size[1]) for x in range(size[0]) if outs[n].getpixel((x, y))[3] == 255}
                         for n in BODY_STATES}
                frames.append((whole, outs, solid))
            dirs.append(frames)
        sets[folder] = (prefix, size, dirs)

    added = 0
    for folder, (prefix, size, dirs) in sets.items():
        for d, frames in enumerate(dirs):
            others = [o[2][d][0][2] for o in sets.values() if o[1] == size]
            for whole, outs, solid in frames:
                fill = {"torso": set(), "leg-left": set(), "leg-right": set()}
                arms = solid["arm-left"] | solid["arm-right"]
                for other in others:
                    # This torso with the other suit's arms.
                    for arm in ("arm-left", "arm-right"):
                        for x, y in solid[arm] - other[arm] - fill["torso"]:
                            if _near(solid["torso"], x, y) and _between(solid["torso"], other[arm], x, y, size):
                                fill["torso"].add((x, y))
                    # These legs under the other suit's torso and arms.
                    upper = other["torso"] | other["arm-left"] | other["arm-right"]
                    for x, y in (solid["torso"] | arms) - upper:
                        leg = _leg_side(x, d, whole)
                        if (x, y) not in fill[leg] and _near(solid[leg], x, y) and _between(upper, solid[leg], x, y, size):
                            fill[leg].add((x, y))
                    # The left leg is drawn first, so it closes the gap to another suit's right leg.
                    for x, y in solid["leg-right"] - other["leg-right"] - fill["leg-left"]:
                        if _near(solid["leg-left"], x, y) and _between(solid["leg-left"], other["leg-right"], x, y, size):
                            fill["leg-left"].add((x, y))
                for name, pixels in fill.items():
                    added += len(pixels)
                    for xy in pixels:
                        outs[name].putpixel(xy, whole.getpixel(xy))
        for name in BODY_STATES:
            path = os.path.join(folder, prefix + name + ".png")
            sheet = Image.open(path).convert("RGBA")
            cols = max(sheet.width // size[0], 1)
            flat = [f[1][name] for frames in dirs for f in frames]
            for i, tile in enumerate(flat):
                sheet.paste(tile, ((i % cols) * size[0], (i // cols) * size[1]))
            sheet.save(path, optimize=False)
    print("seams: %d pixels kept under the joints of %d sets" % (added, len(sets)))


def _leg_side(x, d, whole):
    """Which leg stands under column x."""
    box = whole.getchannel("A").point(lambda a: 255 if a > 0 else 0).getbbox()
    return classify(x, box[3] - 1, d, box)


def main():
    # #Cythisiax Added - redo only the joints of the existing part and frame sprites.
    if "--seams-only" in sys.argv:
        fill_seams()
        return
    unpack_frame()
    split_frame()
    # #Cythisiax Added - the old suits were commented out on 2026-12-21, so the part RSIs are frozen: only redo the frame.
    if "--frame-only" in sys.argv:
        fill_seams()
        return
    ents = load_entities()
    keys = {}
    skipped = []
    for eid, ent in sorted(ents.items()):
        has, sprite = resolve(ents, eid)
        if not has or not sprite:
            continue
        keys.setdefault(sprite, []).append(eid)
    done = []
    for sprite in sorted(keys):
        key = key_of(sprite)
        rsi_dir = find_rsi(sprite)
        if rsi_dir is None:
            skipped.append((sprite, "rsi folder not found"))
            continue
        try:
            reason = split_suit(key, rsi_dir)
        except Exception as e:  # keep going, report at the end
            reason = "error: %r" % (e,)
        if reason:
            skipped.append((sprite, reason))
        else:
            done.append((key, sprite))
    fill_seams()
    print("KEYS (%d):" % len(done))
    for key, sprite in done:
        print("  %s  <-  %s" % (key, sprite))
    print("SKIPPED (%d):" % len(skipped))
    for sprite, reason in skipped:
        print("  %s : %s" % (sprite, reason))


if __name__ == "__main__":
    main()
