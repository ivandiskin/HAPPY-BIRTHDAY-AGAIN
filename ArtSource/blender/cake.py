"""Cake: homemade 2-tier table cake (~0.35 m), cream + pink frosting, wonky.
Children Candle_1..5 (origin at candle base) each with child empty Flame_N at the wick tip.
Origin at the cake bottom centre. Front faces Blender -Y."""
import sys, os, math, random, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
importlib.reload(C)
from mathutils import Vector, Matrix

rng = random.Random(7001)
C.reset_scene()
g = C.Geo()

# cardboard cake board
g.add_geo(C.bm_to_geo(C.bm_lathe([(0, 0.008), (0.185, 0.008), (0.188, 0.0), (0, 0.0)], segs=20, wobble=0.02, rng=rng),
                      "M_Kraft"))

TIERS = [  # radius, z0, height, body colour, frosting colour, offset, tilt(deg)
    (0.16, 0.008, 0.09, "M_Cream", "M_Main", Vector((0, 0, 0)), 1.2),
    (0.105, 0.1, 0.072, "M_Main", "M_Cream", Vector((0.012, 0.008, 0)), -2.5),
]
tops = []
for i, (r, z0, h, col, fcol, off, tilt) in enumerate(TIERS):
    M = Matrix.Translation(off) @ Matrix.Translation((0, 0, z0)) @ \
        Matrix.Rotation(math.radians(tilt), 4, Vector((1, 0.5, 0)).normalized())
    bm = C.bm_lathe([(0, h), (r * 0.98, h), (r, h - 0.006), (r * 1.01, h * 0.5), (r * 0.995, 0), (0, 0)],
                    segs=24, wobble=0.012, rng=rng)
    C.bm_apply(bm, M)
    C.bm_jitter(bm, 0.0012, rng)
    g.add_geo(C.bm_to_geo(bm, col))
    # frosting cap on top (slightly larger, lumpy)
    cap = C.bm_lathe([(0, h + 0.012), (r * 0.9, h + 0.011), (r * 1.03, h + 0.004), (r * 1.035, h - 0.008),
                      (r * 0.9, h - 0.004), (0, h - 0.004)], segs=24, wobble=0.02, rng=rng)
    C.bm_apply(cap, M)
    g.add_geo(C.bm_to_geo(cap, fcol))
    # drips
    nd = int(r * 90)
    for k in range(nd):
        a = 2 * math.pi * (k + rng.uniform(-0.3, 0.3)) / nd
        L = rng.uniform(0.012, 0.04)
        p0 = M @ Vector((math.cos(a) * r * 1.03, math.sin(a) * r * 1.03, h - 0.004))
        out = (M.to_3x3() @ Vector((math.cos(a), math.sin(a), 0))).normalized()
        pts = [p0, p0 + out * 0.002 + Vector((0, 0, -L))]
        g.add_geo(C.tube_geo(pts, [0.0075, 0.0065], fcol, segs=5))
        g.add_geo(C.bm_to_geo(C.prim_sphere(0.0075, 5, 4), fcol).transformed(Matrix.Translation(pts[-1])))
    # piped blobs around the bottom edge
    nb = int(r * 70)
    for k in range(nb):
        a = 2 * math.pi * (k + rng.uniform(-0.15, 0.15)) / nb
        p = M @ Vector((math.cos(a) * r * 1.0, math.sin(a) * r * 1.0, 0.007))
        g.add_geo(C.bm_to_geo(C.prim_sphere(0.009 * rng.uniform(0.85, 1.15), 6, 4),
                              "M_Main" if (i + k) % 2 else "M_Cream").transformed(Matrix.Translation(p)))
    tops.append((M, r, h))

# sprinkles on the lower tier's exposed ring
M0, r0, h0 = tops[0]
for k in range(40):
    a = rng.uniform(0, 2 * math.pi)
    rr = rng.uniform(0.12, 0.15)
    p = M0 @ Vector((math.cos(a) * rr, math.sin(a) * rr, h0 + 0.013))
    s = C.bm_to_geo(C.prim_box(0.01, 0.003, 0.003), rng.choice(["M_Yellow", "M_Teal", "M_Cream"]))
    g.add_geo(s.transformed(Matrix.Translation(p) @ Matrix.Rotation(rng.uniform(0, 6.28), 4, "Z")))
# marker-drawn heart on the front of the lower tier (on the cream)
heart = []
for k in range(17):
    t = 2 * math.pi * k / 16
    x = 16 * math.sin(t) ** 3
    z = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
    heart.append(Vector((x * 0.0012, -0.3, 0.05 + z * 0.0012)))
bvh_bm = C.geo_to_bm(g)
from mathutils.bvhtree import BVHTree
bvh = BVHTree.FromBMesh(bvh_bm)
g.add_geo(C.surface_curve(bvh, [Vector((p.x, 0, p.z)) for p in heart], (0, -1, 0), 0.0015, 0.0018, "M_Main"))

root = g.to_object("Cake")

# candles on the top tier
M1, r1, h1 = tops[1]
placed = []
spots = [(-0.045, -0.03), (0.028, -0.05), (0.06, 0.02), (-0.012, 0.055), (-0.06, 0.03)]
for i, (x, y) in enumerate(spots):
    x += rng.uniform(-0.008, 0.008)
    y += rng.uniform(-0.008, 0.008)
    base = M1 @ Vector((x, y, h1 + 0.01))
    hgt = rng.uniform(0.062, 0.08)
    tilt = Matrix.Rotation(math.radians(rng.uniform(3, 10)), 3, Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0)).normalized())
    up = (tilt @ Vector((0, 0, 1))).normalized()
    cg = C.Geo()
    col = ["M_Yellow", "M_Teal", "M_Cream", "M_Main", "M_Yellow"][i]
    stripe = "M_Main" if col != "M_Main" else "M_Cream"
    cg.add_geo(C.bm_to_geo(C.prim_cone(0.0048, 0.0044, hgt, segs=8), col), C.orient(Vector(), up))
    for s in range(3):
        cg.add_geo(C.bm_to_geo(C.prim_cone(0.0052, 0.0052, 0.006, segs=8), stripe),
                   C.orient(up * hgt * (0.2 + 0.28 * s), up))
    tip = up * (hgt + 0.009)
    cg.add_geo(C.tube_geo([up * hgt, tip], 0.0011, "M_Ink", segs=4))
    cand = cg.transformed(Matrix.Translation(base)).to_object("Candle_%d" % (i + 1), parent=root, origin=base)
    C.empty("Flame_%d" % (i + 1), base + tip + up * 0.004, parent=cand, size=0.01)

C.finish_asset(root, views=[(0.45, -1.0, 0.55), (-0.9, 0.5, 0.25)])
