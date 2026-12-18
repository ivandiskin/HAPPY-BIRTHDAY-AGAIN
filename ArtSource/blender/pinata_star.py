"""Pinata_Star: puffy 5-point star with crepe fringe rows, tip streamers and googly eyes.
Front faces Blender -Y. Origin = rope point at the top tip."""
import sys, os, math, random, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
importlib.reload(C)
from mathutils import Vector, Matrix
import bmesh

rng = random.Random(1001)
C.reset_scene()

R_OUT, R_IN = 0.225, 0.088
T_CENTER, T_EDGE = 0.07, 0.024
TILT = math.radians(4)  # slightly crooked
CZ = -(R_OUT * 1.05 + 0.03)  # star centre (top tip ~3 cm below the rope point)
CENTER = Vector((0, 0, CZ))


def star_outline(sub=3):
    pts = []
    corners = []
    for k in range(10):
        a = math.pi / 2 + k * math.pi / 5 + TILT
        r = (R_OUT if k % 2 == 0 else R_IN) * rng.uniform(0.94, 1.05)
        corners.append(Vector((math.cos(a) * r, math.sin(a) * r)))
    for k in range(10):
        a, b = corners[k], corners[(k + 1) % 10]
        for s in range(sub):
            pts.append(a.lerp(b, s / sub))
    return pts, corners


def puffy_star():
    outline, corners = star_outline()
    K = 4
    bm = bmesh.new()
    front_rings, back_rings = [], []
    for side, rings in ((-1, front_rings), (1, back_rings)):
        for k in range(1, K + 1):
            f = k / K
            y = T_EDGE + (T_CENTER - T_EDGE) * (1 - f ** 2.2)
            ring = []
            for p in outline:
                q = p * f
                ring.append(bm.verts.new((q.x, side * y * rng.uniform(0.96, 1.04), CZ + q.y)))
            rings.append(ring)
    cf = bm.verts.new((0, -T_CENTER, CZ))
    cb = bm.verts.new((0, T_CENTER, CZ))
    n = len(outline)
    for c, rings in ((cf, front_rings), (cb, back_rings)):
        for i in range(n):
            bm.faces.new((c, rings[0][i], rings[0][(i + 1) % n]))
        for k in range(K - 1):
            for i in range(n):
                j = (i + 1) % n
                bm.faces.new((rings[k][i], rings[k + 1][i], rings[k + 1][j], rings[k][j]))
    fr, br = front_rings[-1], back_rings[-1]
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((fr[i], br[i], br[j], fr[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # rotate a few degrees around Z so it is not perfectly frontal
    bmesh.ops.rotate(bm, verts=bm.verts, cent=CENTER, matrix=Matrix.Rotation(math.radians(5), 3, "Z"))
    bm.normal_update()
    tips = [Matrix.Rotation(math.radians(5), 3, "Z") @ Vector((c.x, 0, CZ + c.y))
            for c in corners[0::2]]
    return bm, tips


bm, tips = puffy_star()
body = C.Part(bm, "M_Main", name="star")
parts = [body]

# ---- fringe
items = C.add_fringe(body, parts, rng, C.row_colors("M_Main", ("M_Yellow", "M_Teal", "M_Cream"), every=3),
                     row_step=0.022, strip_w=(0.02, 0.03), strip_l=(0.03, 0.046), offset=0.003, curl=0.12)

# ---- streamers from the lower/side tips (tips[0] is the top)
streamer_cols = ["M_Main", "M_Yellow", "M_Teal", "M_Cream"]
for ti, tip in enumerate(tips[1:]):
    tdir = (tip - CENTER).normalized()
    count = 3 if tip.z < CZ else 2
    for s in range(count):
        L = rng.uniform(0.12, 0.2) if tip.z < CZ else rng.uniform(0.06, 0.1)
        start = tip + tdir * 0.005 + Vector((rng.uniform(-0.012, 0.012), rng.uniform(-0.02, 0.02), 0))
        d = Vector((rng.uniform(-0.15, 0.15) + tdir.x * 0.25, rng.uniform(-0.1, 0.1), -1)).normalized()
        nrm = Vector((0, -1, 0)) + Vector((rng.uniform(-0.4, 0.4), 0, 0))
        nrm = (nrm - d * nrm.dot(d)).normalized()
        g = C.strip_geo(start, nrm, d, rng.uniform(0.022, 0.03), L, streamer_cols[(s + ti) % 4], rng,
                        curl=rng.uniform(-0.15, 0.15), segs=4)
        back = C.Geo().add(g.verts, [tuple(reversed(f)) for f in g.faces], g.mats[0])
        g.add_geo(back)
        items.append(C.Item(tip, g, "streamer"))

# ---- googly paper eyes + marker smile on the front
bvh = C.body_bvh(parts)
face = C.Geo()
for ex, size in ((-0.04, 0.026), (0.036, 0.022)):
    hit, n = C.surface_hit(bvh, CENTER + Vector((ex, 0, 0.025)), (0, -1, 0))
    c = hit + n * 0.026
    face.add_geo(C.geo_prim(C.prim_cone(size, size * 0.95, 0.008, segs=12), "M_Cream",
                            loc=c, rot=(math.pi / 2, 0, rng.uniform(-0.2, 0.2))))
    pupil = c + n * 0.0105 + Vector((rng.uniform(-0.008, 0.008), 0, rng.uniform(-0.01, 0.0)))
    face.add_geo(C.disc_geo(pupil, n, size * 0.5, "M_Ink", segs=8))
smile = []
for k in range(7):
    a = math.radians(-60 + k * 20)
    x = math.sin(a) * 0.04
    z = -0.025 - math.cos(a) * 0.02 + rng.uniform(-0.002, 0.002)
    hit, n = C.surface_hit(bvh, CENTER + Vector((x, 0, z)), (0, -1, 0))
    smile.append(hit + n * 0.024)
face.add_geo(C.tube_geo(smile, 0.0045, "M_Ink", segs=5))
items.append(C.Item(CENTER + Vector((0, -0.08, 0)), face, "face"))

# ---- hanging tab at the top tip (cardboard loop the rope goes through)
top = tips[0]
loop = [top + Vector((0.012 * math.sin(a), 0, 0.012 * (1 - math.cos(a)) - 0.004))
        for a in [i * math.pi / 5 for i in range(-5, 6)]]
items.append(C.Item(top, C.tube_geo([Vector((p.x, p.y, min(p.z, -0.003))) for p in loop], 0.003, "M_Kraft", segs=5), "tab"))

# ---- damage overlays
d1, d2, d3 = C.Geo(), C.Geo(), C.Geo()
for dv in [(-0.6, -1, 0.5), (0.7, -1, -0.4), (0.2, 1, 0.3), (-0.9, -0.2, -0.6)]:
    hit, n = C.surface_hit(bvh, CENTER, dv)
    d1.add_geo(C.crumple_patch(hit, n, rng.uniform(0.035, 0.05), rng.choice(["M_Main", "M_Main", "M_Cream"]), rng))
for dv in [(0.45, -1, 0.15), (-0.3, 1, -0.3)]:
    hit, n = C.surface_hit(bvh, CENTER + Vector((0, 0, -0.01)), dv)
    d2.add_geo(C.torn_hole(hit, n, 0.032, rng))
    d2.add_geo(C.candies_in_hole(hit + n * 0.01, n, rng, count=3, size=0.04))
# a torn flap peeled from the lower-left point area, plus torn fringe tufts
hit, n = C.surface_hit(bvh, CENTER + Vector((-0.05, 0, -0.03)), (-0.4, -1, -0.5))
d3.add_geo(C.peeled_flap(hit, n, rng, w=0.08, l=0.11))
d3.add_geo(C.fringe_tuft(hit + Vector((0.01, 0, 0.02)), n, rng, count=6))
for dv in [(0.8, -0.6, 0.6), (0.1, 1, -0.6)]:
    hit, n = C.surface_hit(bvh, CENTER, dv)
    d3.add_geo(C.fringe_tuft(hit, n, rng, count=7))

C.pinata_pipeline("Star", parts, items, [d1, d2, d3], n_pieces=10, candy_point=CENTER, rng=rng,
                  thickness=0.012, side_dir=(1.0, -0.15, 0.1))
