"""Pinata_Fish: very fat puffer fish with paper spikes, big pouty lips, fins and a fan tail.
Profile faces Blender -Y (mouth points +X). Origin = rope point above the dorsal fin."""
import sys, os, math, random, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
importlib.reload(C)
from mathutils import Vector, Matrix

rng = random.Random(3003)
C.reset_scene()

BC = Vector((0.0, 0.0, -0.47))
R = 0.32
parts = []


def add(bm, matname, name, jitter=0.005):
    C.bm_jitter(bm, jitter, rng)
    p = C.Part(bm, matname, name=name)
    parts.append(p)
    return p


body = add(C.bm_ellipsoid(BC, (R * 1.04, R * 0.97, R), rot=(0, 0, math.radians(3)), segs=22, rings=14),
           "M_Main", "body", jitter=0.007)
upper_lip = add(C.bm_ellipsoid(BC + Vector((0.31, 0.0, 0.03)), (0.075, 0.13, 0.05), rot=(0, math.radians(-12), 0),
                               segs=14, rings=8), "M_Yellow", "lip_up")
lower_lip = add(C.bm_ellipsoid(BC + Vector((0.30, 0.01, -0.055)), (0.075, 0.12, 0.056), rot=(0, math.radians(14), 0),
                               segs=14, rings=8), "M_Yellow", "lip_low")
tail_parts = []
for sz, ang in ((1, 32), (-1, -28)):
    c = BC + Vector((-0.43, 0.0, sz * 0.1))
    tail_parts.append(add(C.bm_ellipsoid(c, (0.16, 0.035, 0.075), rot=(0, math.radians(ang), 0), segs=12, rings=8),
                          "M_Teal", "tail"))
fins = []
for sy in (-1, 1):
    c = BC + Vector((0.04, sy * 0.31, -0.06))
    fins.append(add(C.bm_ellipsoid(c, (0.1, 0.022, 0.05), rot=(math.radians(sy * 20), math.radians(30), sy * 0.3),
                                   segs=10, rings=6), "M_Teal", "fin"))
dorsal = add(C.bm_ellipsoid(BC + Vector((-0.06, 0, 0.29)), (0.14, 0.025, 0.1), rot=(0, math.radians(-15), 0),
                            segs=12, rings=8), "M_Teal", "dorsal")

# ---- fringe
n_rows = int(2 * R / 0.026)


def body_cols(row, r):
    if row > n_rows * 0.66:
        return "M_Cream" if row % 3 else "M_Yellow"  # pale belly
    return "M_Teal" if row % 3 == 2 else "M_Main"


items = []
fr = dict(row_step=0.026, strip_w=(0.024, 0.036), strip_l=(0.04, 0.062), curl=0.14)
items += C.add_fringe(body, parts, rng, body_cols, **fr)
for p in tail_parts + fins + [dorsal]:
    items += C.add_fringe(p, parts, rng, ["M_Teal", "M_Teal", "M_Yellow"], row_step=0.022,
                          strip_w=(0.02, 0.03), strip_l=(0.035, 0.05), curl=0.12)

# lips stay smooth (glossy-paper look); dark mouth slit between them
mouth = C.bm_ellipsoid(BC + Vector((0.335, 0.005, -0.012)), (0.04, 0.1, 0.022), segs=10, rings=6)
items.append(C.Item(BC + Vector((0.33, 0, -0.01)), C.bm_to_geo(mouth, "M_Ink"), "mouth"))

bvh = C.body_bvh(parts)

# ---- paper spikes (puffer!)
N = 60
golden = math.pi * (3 - math.sqrt(5))
for i in range(N):
    z = 1 - 2 * (i + 0.5) / N
    r = math.sqrt(1 - z * z)
    a = golden * i
    d = Vector((r * math.cos(a), r * math.sin(a), z))
    if d.x > 0.55 or d.x < -0.72:
        continue  # face / tail
    if d.z > 0.8 or d.z < -0.85:
        continue  # dorsal fin / rope, bottom
    if abs(d.y) > 0.75 and d.x > 0.1 and d.z > -0.1:
        continue  # eyes
    d = (d + Vector((rng.uniform(-0.08, 0.08), rng.uniform(-0.08, 0.08), rng.uniform(-0.08, 0.08)))).normalized()
    hit, n = C.surface_hit(bvh, BC, d)
    if hit is None:
        continue
    L = rng.uniform(0.1, 0.13)
    sd = (n * 0.8 + d * 0.2).normalized()
    g = C.bm_to_geo(C.prim_cone(0.03, 0.002, L, segs=6), "M_Cream" if i % 3 else "M_Yellow")
    items.append(C.Item(hit, g.transformed(C.orient(hit - n * 0.01, sd, rng.uniform(0, 6.28))), "spike"))

# ---- big googly eyes
face = C.Geo()
for sy, s in ((-1, 0.06), (1, 0.055)):
    hit, n = C.surface_hit(bvh, BC, (0.62, sy * 0.72, 0.32))
    face.add_geo(C.googly_eye(hit, n, s, rng, lift=0.03))
    # marker eyebrow
    t, b, _ = C.frame(n)
    pts = [hit + n * 0.05 + b * 0.075 + t * (k - 2) * 0.022 + b * (0.008 * (2 - abs(k - 2))) for k in range(5)]
    face.add_geo(C.tube_geo(pts, 0.006, "M_Ink", segs=5))
items.append(C.Item(BC + Vector((0.2, 0, 0.1)), face, "face"))

# ---- twine to the rope point
top = BC + Vector((0.06, 0, R - 0.02))
items.append(C.Item(top, C.twine([top + Vector((0.12, 0, -0.03)), Vector((0.0, 0, -0.006)),
                                  top + Vector((-0.2, 0, -0.04))], 0.004), "twine"))

# ---- damage overlays
d1, d2, d3 = C.Geo(), C.Geo(), C.Geo()
for dv in [(-0.2, -1, 0.3), (0.3, 1, 0.1), (-0.5, -0.6, -0.4), (0.1, -0.5, 0.75), (-0.4, 0.8, -0.3)]:
    hit, n = C.surface_hit(bvh, BC, dv)
    d1.add_geo(C.crumple_patch(hit, n, rng.uniform(0.05, 0.075), rng.choice(["M_Main", "M_Cream", "M_Main"]), rng,
                               lift=0.022))
for dv in [(0.1, -1, -0.15), (-0.25, 1, 0.1), (-0.35, -0.7, 0.5)]:
    hit, n = C.surface_hit(bvh, BC, dv)
    d2.add_geo(C.torn_hole(hit, n, 0.055, rng, lift=0.02))
    d2.add_geo(C.candies_in_hole(hit + n * 0.012, n, rng, count=4, size=0.05))
# Dmg3: the lower tail lobe torn and dangling + flaps/tufts
tail_root = BC + Vector((-0.31, 0.0, -0.06))
hang = C.Geo()
lobe = C.bm_ellipsoid(Vector((0, 0, -0.12)), (0.05, 0.03, 0.12), segs=10, rings=6)
hang.add_geo(C.bm_to_geo(lobe, "M_Teal"))
hang.add_geo(C.fringe_tuft(Vector((0, 0, -0.2)), Vector((0, -1, 0)), rng, colors=("M_Teal", "M_Yellow"), count=5))
hang.add_geo(C.twine([Vector((0, 0, 0.0)), Vector((0.0, -0.005, -0.03))], 0.006, "M_Cardboard"))
d3.add_geo(hang.transformed(Matrix.Translation(tail_root + Vector((-0.03, -0.05, -0.04))) @
                            Matrix.Rotation(math.radians(-12), 4, "Y")))
hit, n = C.surface_hit(bvh, BC, (-0.1, -0.7, -0.6))
d3.add_geo(C.peeled_flap(hit, n, rng, w=0.12, l=0.16, lift=0.02))
for dv in [(0.3, -0.8, 0.4), (-0.5, 0.6, 0.5), (0.2, 0.7, -0.6)]:
    hit, n = C.surface_hit(bvh, BC, dv)
    d3.add_geo(C.fringe_tuft(hit, n, rng, count=8, length=(0.07, 0.12), lift=0.02))

C.pinata_pipeline("Fish", parts, items, [d1, d2, d3], n_pieces=14, candy_point=BC, rng=rng,
                  thickness=0.014, side_dir=(1.0, -0.3, 0.1))
