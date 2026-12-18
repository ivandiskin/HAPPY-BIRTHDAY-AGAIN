"""Pinata_Donkey: classic pinata donkey (body, 4 legs, neck, head, muzzle, tall ears, mane, tail).
Profile faces Blender -Y (head points +X). Origin = rope point above the back."""
import sys, os, math, random, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
importlib.reload(C)
from mathutils import Vector, Matrix

rng = random.Random(2002)
C.reset_scene()

BODY_C = Vector((0.0, 0.0, -0.52))
J = 0.004  # vertex jitter

parts = []


def add(bm, matname, name, fringe=True, jitter=J):
    C.bm_jitter(bm, jitter, rng)
    p = C.Part(bm, matname, fringe=fringe, name=name)
    parts.append(p)
    return p


body = add(C.bm_ellipsoid(BODY_C, (0.27, 0.135, 0.13), rot=(0, math.radians(-3), 0), segs=18, rings=12),
           "M_Main", "body")
legs = []
for sx in (-1, 1):
    for sy in (-1, 1):
        top = BODY_C + Vector((sx * 0.16 + rng.uniform(-0.01, 0.01), sy * 0.065, -0.02))
        bot = top + Vector((sx * 0.025 + rng.uniform(-0.015, 0.015), sy * 0.02, -0.25 + rng.uniform(-0.01, 0.01)))
        legs.append(add(C.bm_between(top, bot, 0.052, 0.042, segs=10), "M_Yellow", "leg"))
NECK0 = BODY_C + Vector((0.2, 0, 0.03))
NECK1 = BODY_C + Vector((0.3, 0.0, 0.24))
neck = add(C.bm_between(NECK0, NECK1, 0.08, 0.065, segs=10), "M_Main", "neck")
HEAD_C = BODY_C + Vector((0.37, 0.0, 0.27))
head = add(C.bm_ellipsoid(HEAD_C, (0.12, 0.08, 0.078), rot=(0, math.radians(22), 0), segs=14, rings=10),
           "M_Main", "head")
MUZ_C = HEAD_C + Vector((0.11, 0.0, -0.045))
muzzle = add(C.bm_ellipsoid(MUZ_C, (0.075, 0.072, 0.062), rot=(0, math.radians(15), 0), segs=12, rings=8),
             "M_Cream", "muzzle")

# ---- fringe
def stripes(row, r):
    return ["M_Yellow", "M_Yellow", "M_Teal", "M_Teal"][row % 4]

items = []
body_cols = C.row_colors("M_Main", ("M_Cream", "M_Yellow", "M_Teal"), every=3)
fr = dict(row_step=0.024, strip_w=(0.022, 0.032), strip_l=(0.035, 0.055), curl=0.14)
items += C.add_fringe(body, parts, rng, body_cols, **fr)
for lg in legs:
    items += C.add_fringe(lg, parts, rng, stripes, drop_low=0.03, **fr)
items += C.add_fringe(neck, parts, rng, body_cols, **fr)
items += C.add_fringe(head, parts, rng, C.row_colors("M_Main", ("M_Cream",), every=3), **fr)
items += C.add_fringe(muzzle, parts, rng, ["M_Cream"], row_step=0.022, strip_w=(0.02, 0.03),
                      strip_l=(0.025, 0.04), curl=0.12)

# hooves: cardboard-ish ink caps
for lg in legs:
    zs = [v.co.z for v in lg.bm.verts]
    low = [v.co for v in lg.bm.verts if v.co.z < min(zs) + 0.005]
    c = sum(low, Vector()) / len(low)
    g = C.bm_to_geo(C.prim_cone(0.05, 0.047, 0.035, segs=10), "M_Ink")
    items.append(C.Item(c, g.transformed(Matrix.Translation(c + Vector((0, 0, -0.012))))))

# ears: flat-ish cones with a cream inner patch
for sy in (-1, 1):
    base = HEAD_C + Vector((-0.04, sy * 0.04, 0.05))
    tip = base + Vector((-0.04 + rng.uniform(-0.02, 0.02), sy * 0.045, 0.17 + rng.uniform(-0.01, 0.01)))
    bm = C.bm_between(base, tip, 0.038, 0.006, segs=8)
    # flatten the ear sideways
    axis = (tip - base).normalized()
    for v in bm.verts:
        rel = v.co - base
        along = axis * rel.dot(axis)
        perp = rel - along
        perp.y *= 0.45
        v.co = base + along + perp
    ear = C.Geo().add_geo(C.bm_to_geo(bm, "M_Main"))
    mid = base.lerp(tip, 0.45)
    items.append(C.Item(mid, ear, "ear"))

# mane: upright strips along the top of the neck/head
for k in range(9):
    f = k / 8
    p = NECK0.lerp(NECK1 + Vector((0.02, 0, 0.06)), f) + Vector((-0.07 + 0.03 * f, rng.uniform(-0.01, 0.01), 0.055))
    d = Vector((-0.35 + rng.uniform(-0.2, 0.2), rng.uniform(-0.15, 0.15), 1)).normalized()
    g = C.double_sided(C.strip_geo(p, Vector((0, -1, 0)), d, rng.uniform(0.025, 0.033), rng.uniform(0.06, 0.085),
                                   ["M_Teal", "M_Yellow", "M_Cream"][k % 3], rng, curl=0.1))
    items.append(C.Item(p, g, "mane"))

# tail: bunch of long streamers from the rump
TAIL = BODY_C + Vector((-0.27, 0, 0.03))
for k in range(6):
    d = Vector((-0.35 + rng.uniform(-0.15, 0.15), rng.uniform(-0.25, 0.25), -1)).normalized()
    nrm = Vector((0, -1, 0)) if k % 2 else Vector((0.3, -1, 0))
    nrm = (nrm - d * nrm.dot(d)).normalized()
    g = C.double_sided(C.strip_geo(TAIL + Vector((0, rng.uniform(-0.015, 0.015), rng.uniform(-0.01, 0.01))), nrm, d,
                                   rng.uniform(0.022, 0.03), rng.uniform(0.16, 0.26),
                                   ["M_Main", "M_Yellow", "M_Teal", "M_Cream"][k % 4], rng, curl=0.08, segs=4))
    items.append(C.Item(TAIL, g, "tail"))

# face: googly eyes on both sides, nostrils + grin on the muzzle
bvh = C.body_bvh(parts)
face = C.Geo()
for sy in (-1, 1):
    hit, n = C.surface_hit(bvh, HEAD_C + Vector((0.0, 0, 0.03)), (0.25, sy, 0.25))
    face.add_geo(C.googly_eye(hit, n, 0.026 if sy < 0 else 0.024, rng, lift=0.02))
    hit, n = C.surface_hit(bvh, MUZ_C + Vector((0.04, 0, 0.01)), (0.5, sy * 0.6, 0.2))
    face.add_geo(C.disc_geo(hit + n * 0.018, n, 0.011, "M_Ink", segs=6))
    grin = [MUZ_C + Vector((0.05 - 0.035 * math.cos(a), 0, -0.035 + 0.012 * math.sin(a) - 0.01 * math.cos(a)))
            for a in [i * math.pi / 6 for i in range(7)]]
    face.add_geo(C.surface_curve(bvh, grin, (0, sy, 0), 0.016, 0.004))
items.append(C.Item(MUZ_C, face, "face"))

# hanging twine: from the back up to the rope point
back_top = BODY_C + Vector((0.0, 0, 0.13))
loop_top = Vector((0.0, 0.0, -0.006))
items.append(C.Item(back_top, C.twine([back_top + Vector((-0.09, 0, -0.01)), loop_top, back_top + Vector((0.09, 0, 0.0))],
                                      0.0035), "twine"))

# ---- damage overlays
d1, d2, d3 = C.Geo(), C.Geo(), C.Geo()
for c, dv in [(BODY_C, (-0.4, -1, 0.4)), (BODY_C, (0.5, 1, 0.1)), (HEAD_C, (0.3, -1, 0.1)),
              (BODY_C, (-0.9, -0.3, -0.1))]:
    hit, n = C.surface_hit(bvh, c, dv)
    d1.add_geo(C.crumple_patch(hit, n, rng.uniform(0.04, 0.055), rng.choice(["M_Main", "M_Cream"]), rng))
for c, dv in [(BODY_C + Vector((0.05, 0, 0)), (0.0, -1, 0.05)), (BODY_C + Vector((-0.08, 0, 0)), (0, 1, -0.1))]:
    hit, n = C.surface_hit(bvh, c, dv)
    d2.add_geo(C.torn_hole(hit, n, 0.045, rng))
    d2.add_geo(C.candies_in_hole(hit + n * 0.01, n, rng, count=4, size=0.045))
# Dmg3: torn flaps hanging off the belly and the neck + torn fringe tufts
hit, n = C.surface_hit(bvh, BODY_C + Vector((0.08, 0, 0)), (0.1, -1, -0.7))
d3.add_geo(C.peeled_flap(hit, n, rng, w=0.1, l=0.14))
hit, n = C.surface_hit(bvh, BODY_C + Vector((-0.1, 0, 0)), (0.0, 1, -0.6))
d3.add_geo(C.peeled_flap(hit, n, rng, outer_mat="M_Main", w=0.09, l=0.12))
for c, dv in [(NECK0.lerp(NECK1, 0.5), (0.2, -1, 0.2)), (BODY_C, (-0.6, -0.8, 0.5)), (BODY_C, (0.4, 0.8, 0.6))]:
    hit, n = C.surface_hit(bvh, c, dv)
    d3.add_geo(C.fringe_tuft(hit, n, rng, count=7))

C.pinata_pipeline("Donkey", parts, items, [d1, d2, d3], n_pieces=12, candy_point=BODY_C, rng=rng,
                  thickness=0.012, side_dir=(1.0, -0.3, 0.1))
