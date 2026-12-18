"""Pinata_Cactus: saguaro cactus with both arms up, wide sombrero with pompoms, googly eyes,
marker mustache, paper flowers and a little fringed pot. Front faces Blender -Y.
Origin = rope point at the top of the sombrero crown."""
import sys, os, math, random, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
importlib.reload(C)
from mathutils import Vector, Matrix

rng = random.Random(4004)
C.reset_scene()

parts = []


def add(bm, matname, name, jitter=0.004):
    C.bm_jitter(bm, jitter, rng)
    p = C.Part(bm, matname, name=name)
    parts.append(p)
    return p


TR = 0.125          # trunk radius
T_TOP = -0.13       # top of trunk dome (under the hat)
T_BOT = -0.80
trunk = add(C.bm_lathe([(0, T_TOP), (0.07, T_TOP - 0.012), (0.105, T_TOP - 0.045), (TR, T_TOP - 0.1),
                        (TR * 1.03, -0.5), (TR * 1.06, T_BOT), (0, T_BOT)], segs=16, wobble=0.04, rng=rng),
            "M_Teal", "trunk")

arms = []  # (horizontal part, elbow, upright part)
for sx, zj, reach, up in ((-1, -0.6, 0.28, 0.21), (1, -0.53, 0.26, 0.18)):
    y = rng.uniform(-0.015, 0.015)
    start = Vector((sx * 0.05, y, zj))
    elbow = Vector((sx * reach, y + rng.uniform(-0.02, 0.02), zj + 0.02))
    r = 0.062
    h = add(C.bm_between(start, elbow, r, r * 0.97, segs=10), "M_Teal", "arm_h")
    e = add(C.bm_ellipsoid(elbow, (r * 0.98, r * 0.98, r * 0.98), segs=10, rings=7), "M_Teal", "elbow")
    top = elbow + Vector((sx * rng.uniform(0.0, 0.025), 0, up))
    vbm = C.bm_lathe([(0, up), (0.04, up - 0.01), (0.058, up - 0.04), (r * 0.96, up - 0.07), (r * 0.97, 0.0),
                      (0, 0.0)], segs=10)
    C.bm_apply(vbm, C.orient(elbow, top - elbow))
    v = add(vbm, "M_Teal", "arm_v")
    arms.append((h, e, v, sx, start, elbow, top))

pot = add(C.bm_lathe([(0, -0.74), (0.165, -0.74), (0.175, -0.765), (0.16, -0.78), (0.135, -0.9), (0, -0.9)],
                     segs=16, wobble=0.03, rng=rng), "M_Main", "pot")

# sombrero (lathe profile, then tilted)
HAT_Z = -0.168
hat_prof = [(0, 0.135), (0.055, 0.13), (0.08, 0.105), (0.092, 0.04), (0.11, 0.012), (0.2, 0.006), (0.28, 0.022),
            (0.31, 0.05), (0.322, 0.048), (0.29, 0.01), (0.2, -0.006), (0.1, -0.01), (0, -0.012)]
hat_bm = C.bm_lathe(hat_prof, segs=24, wobble=0.015, rng=rng)
HAT_M = Matrix.Translation((0.015, 0.0, HAT_Z)) @ Matrix.Rotation(math.radians(9), 4, Vector((0.4, 1, 0)).normalized())
C.bm_apply(hat_bm, HAT_M)
hat = add(hat_bm, "M_Yellow", "hat", jitter=0.002)

# ---- fringe
items = []
fr = dict(row_step=0.024, strip_w=(0.022, 0.032), strip_l=(0.035, 0.055), curl=0.12)
green = C.row_colors("M_Teal", ("M_Cream", "M_Teal", "M_Yellow"), every=3)
items += C.add_fringe(trunk, parts, rng, green, **fr)
for (h, e, v, sx, start, elbow, top) in arms:
    items += C.add_fringe(h, parts, rng, green, axis=Vector((sx, 0, 0)), **fr)
    items += C.add_fringe(e, parts, rng, green, **fr)
    items += C.add_fringe(v, parts, rng, green, **fr)
items += C.add_fringe(pot, parts, rng, ["M_Main", "M_Yellow"], **fr)
HAT_C = HAT_M @ Vector((0, 0, 0))
items += C.add_fringe(hat, parts, rng, ["M_Yellow", "M_Yellow", "M_Main"], row_step=0.02,
                      strip_w=(0.02, 0.03), strip_l=(0.03, 0.045), curl=0.1,
                      keep=lambda p, n: (p - HAT_C).to_2d().length < 0.1 and n.z < 0.9)

# sombrero brim: zigzag trim (pink triangles) + hanging pompoms
trim = C.Geo()
for k in range(26):
    a0 = 2 * math.pi * k / 26
    a1 = 2 * math.pi * (k + 0.5) / 26
    a2 = 2 * math.pi * (k + 1) / 26
    pts = [HAT_M @ Vector((math.cos(a) * r, math.sin(a) * r, z)) for a, r, z in
           ((a0, 0.24, 0.02), (a1, 0.29, 0.042), (a2, 0.24, 0.02))]
    up = (HAT_M.to_3x3() @ Vector((0, 0, 1))).normalized()
    pts = [p + up * 0.012 for p in pts]
    g = C.Geo().add(pts, [(0, 1, 2)], "M_Main" if k % 2 else "M_Teal")
    trim.add_geo(C.double_sided(g))
items.append(C.Item(HAT_C, trim, "trim"))
for k in range(12):
    a = 2 * math.pi * (k + rng.uniform(-0.2, 0.2)) / 12
    rim = HAT_M @ Vector((math.cos(a) * 0.3, math.sin(a) * 0.3, 0.035))
    L = rng.uniform(0.035, 0.05)
    ball = rim + Vector((0, 0, -L))
    g = C.twine([rim, ball], 0.002, "M_Ink")
    g.add_geo(C.bm_to_geo(C.prim_sphere(0.017, 8, 6), "M_Main" if k % 2 else "M_Teal").transformed(
        Matrix.Translation(ball)))
    items.append(C.Item(rim, g, "pompom"))

bvh = C.body_bvh(parts)

# face: googly eyes + marker mustache + cheeks
face = C.Geo()
for x, s in ((-0.045, 0.032), (0.05, 0.029)):
    hit, n = C.surface_hit(bvh, Vector((x, 0, -0.29)), (0, -1, 0))
    face.add_geo(C.googly_eye(hit, n, s, rng, lift=0.022))
must = []
for k in range(9):
    f = (k - 4) / 4
    must.append(Vector((f * 0.085, 0, -0.355 + 0.025 * f * f - 0.01 * abs(f) ** 0.5 + (0.015 if abs(f) > 0.9 else 0))))
hits = []
for p in must:
    hit, n = C.surface_hit(bvh, p, (0, -1, 0))
    hits.append(hit + n * 0.024)
face.add_geo(C.tube_geo(hits, [0.006, 0.01, 0.014, 0.016, 0.012, 0.016, 0.014, 0.01, 0.006], "M_Ink", segs=6))
items.append(C.Item(Vector((0, -0.12, -0.32)), face, "face"))

# paper flowers on an arm top and on the trunk
def flower(p, n, col):
    g = C.Geo()
    t, b, n = C.frame(n)
    for k in range(5):
        a = 2 * math.pi * k / 5 + rng.uniform(-0.2, 0.2)
        d = t * math.cos(a) + b * math.sin(a)
        c = p + d * 0.028
        g.add_geo(C.double_sided(C.disc_geo(c + n * 0.004 * (k % 2), n + d * 0.25, 0.024, col, segs=6)))
    g.add_geo(C.disc_geo(p + n * 0.008, n, 0.014, "M_Yellow", segs=6))
    return g

for c, dv, col in ((arms[0][6], (0, 0, 1), "M_Main"), (Vector((0.03, 0, -0.47)), (0.5, -1, 0.2), "M_Main"),
                   (arms[1][6] + Vector((0, 0, -0.05)), (0.6, -0.8, 0.3), "M_Cream")):
    hit, n = C.surface_hit(bvh, c - Vector(dv).normalized() * 0.0, dv)
    items.append(C.Item(hit, flower(hit + n * 0.02, n, col), "flower"))

# ---- damage overlays
d1, d2, d3 = C.Geo(), C.Geo(), C.Geo()
for c, dv in [(Vector((0, 0, -0.55)), (-0.5, -1, 0.1)), (Vector((0, 0, -0.45)), (0.6, 1, 0)),
              (arms[1][5], (0.3, -1, 0.3)), (Vector((0, 0, -0.68)), (0.8, -0.6, 0))]:
    hit, n = C.surface_hit(bvh, c, dv)
    d1.add_geo(C.crumple_patch(hit, n, rng.uniform(0.04, 0.055), rng.choice(["M_Teal", "M_Cream"]), rng))
for c, dv in [(Vector((0.02, 0, -0.5)), (0.15, -1, 0)), (Vector((-0.02, 0, -0.42)), (-0.3, 1, 0))]:
    hit, n = C.surface_hit(bvh, c, dv)
    d2.add_geo(C.torn_hole(hit, n, 0.045, rng))
    d2.add_geo(C.candies_in_hole(hit + n * 0.01, n, rng, count=4, size=0.045))
# Dmg3: left arm tip snapped and dangling on a paper hinge + tufts
h, e, v, sx, start, elbow, top = arms[0]
snap = elbow + (top - elbow) * 0.55
dang = C.Geo()
dbm = C.bm_lathe([(0, 0.0), (0.045, -0.01), (0.058, -0.03), (0.06, -0.12), (0, -0.125)], segs=10)
dang.add_geo(C.bm_to_geo(dbm, "M_Teal"))
dang.add_geo(C.disc_geo(Vector((0, 0, -0.126)), (0, 0, -1), 0.055, "M_Cardboard", segs=10))
dang.add_geo(C.fringe_tuft(Vector((0, 0, -0.12)), Vector((0, 0, -1)), rng, colors=("M_Teal", "M_Cream"), count=6))
d3.add_geo(dang.transformed(Matrix.Translation(snap + Vector((sx * 0.07, -0.02, -0.03))) @
                            Matrix.Rotation(math.radians(-sx * 15), 4, "Y")))
d3.add_geo(C.torn_hole(snap + Vector((sx * 0.06, 0, 0)), Vector((sx, -0.3, 0)), 0.04, rng, lift=0.01))
for c, dv in [(Vector((0, 0, -0.35)), (0.7, -0.7, 0)), (Vector((0, 0, -0.6)), (-0.6, -0.8, 0)),
              (Vector((0, 0, -0.5)), (0.2, 1, 0))]:
    hit, n = C.surface_hit(bvh, c, dv)
    d3.add_geo(C.fringe_tuft(hit, n, rng, colors=("M_Teal", "M_Cream", "M_Yellow"), count=7))

C.pinata_pipeline("Cactus", parts, items, [d1, d2, d3], n_pieces=12, candy_point=Vector((0, 0, -0.48)), rng=rng,
                  thickness=0.012, side_dir=(1.0, -0.2, 0.15))
