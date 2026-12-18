"""Pinata_CakeMonster (final boss): huge wonky 3-tier cake, drippy frosting, goofy angry face,
giant paper candles. Front (face) faces Blender -Y. Origin = rope point above the candles."""
import sys, os, math, random, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
importlib.reload(C)
from mathutils import Vector, Matrix

rng = random.Random(5005)
C.reset_scene()

parts = []
# (radius, z_bottom, height, colour, frosting colour, x/y offset, tilt)
TIERS = [
    (0.72, -1.32, 0.40, "M_Main", "M_Cream", (0.0, 0.0), 1.5),
    (0.52, -0.92, 0.31, "M_Cream", "M_Main", (0.03, 0.02), -2.0),
    (0.335, -0.61, 0.25, "M_Main", "M_Cream", (-0.02, 0.01), 2.5),
]
tier_info = []
for i, (r, zb, h, col, fcol, off, tilt) in enumerate(TIERS):
    prof = [(0, zb + h), (r * 0.97, zb + h), (r, zb + h - 0.02), (r * 1.01, zb + h * 0.5), (r * 0.99, zb), (0, zb)]
    bm = C.bm_lathe(prof, segs=28, wobble=0.012, rng=rng)
    M = Matrix.Translation((off[0], off[1], 0)) @ \
        Matrix.Translation((0, 0, zb)) @ Matrix.Rotation(math.radians(tilt), 4, Vector((1, 0.3, 0)).normalized()) @ \
        Matrix.Translation((0, 0, -zb))
    C.bm_apply(bm, M)
    C.bm_jitter(bm, 0.004, rng)
    p = C.Part(bm, col, name="tier%d" % i)
    parts.append(p)
    tier_info.append((p, r, zb, h, col, fcol, M))

FACE_C = Vector((0, -0.72, -1.1))

items = []
for i, (p, r, zb, h, col, fcol, M) in enumerate(tier_info):
    accents = ("M_Yellow", "M_Cream", "M_Teal") if col == "M_Main" else ("M_Yellow", "M_Main", "M_Teal")
    items += C.add_fringe(p, parts, rng, C.row_colors(col, accents, every=3), row_step=0.04,
                          strip_w=(0.032, 0.046), strip_l=(0.05, 0.08), curl=0.12,
                          keep=lambda q, n: n.z < 0.6)

bvh = C.body_bvh(parts)

# frosting: lumpy ring around each tier's top edge + drips, top surface frosting disc
for i, (p, r, zb, h, col, fcol, M) in enumerate(tier_info):
    ztop = zb + h
    ring = []
    segs = 40
    for k in range(segs + 1):
        a = 2 * math.pi * k / segs
        rr = r * 1.03 + 0.012 * math.sin(a * 7 + i)
        ring.append(M @ Vector((math.cos(a) * rr, math.sin(a) * rr, ztop - 0.012 + 0.01 * math.sin(a * 5 + i * 2))))
    radii = [0.038 + 0.01 * math.sin(k * 1.7 + i) for k in range(segs + 1)]
    fg = C.tube_geo(ring, radii, fcol, segs=7, cap=False)
    # frosted top
    top = C.disc_geo(M @ Vector((0, 0, ztop + 0.006)), (M.to_3x3() @ Vector((0, 0, 1))), r * 1.0, fcol, segs=28)
    fg.add_geo(top)
    items.append(C.Item(M @ Vector((0, 0, ztop)), fg, "frosting"))
    # drips (skip the face area on the bottom tier)
    nd = int(r * 22)
    for k in range(nd):
        a = 2 * math.pi * (k + rng.uniform(-0.3, 0.3)) / nd
        if i == 0 and abs(math.atan2(math.sin(a + math.pi / 2), math.cos(a + math.pi / 2))) < 0.55:
            continue
        L = rng.uniform(0.05, 0.17) * (1.3 if i == 0 else 1.0)
        rr = r * 1.035
        p0 = M @ Vector((math.cos(a) * rr, math.sin(a) * rr, ztop - 0.02))
        outward = (M.to_3x3() @ Vector((math.cos(a), math.sin(a), 0))).normalized()
        pts = [p0, p0 + outward * 0.012 + Vector((0, 0, -L * 0.5)), p0 + outward * 0.012 + Vector((0, 0, -L))]
        dg = C.tube_geo(pts, [0.026, 0.022, 0.024], fcol, segs=6)
        dg.add_geo(C.bm_to_geo(C.prim_sphere(0.03, 6, 4), fcol).transformed(Matrix.Translation(pts[-1])))
        items.append(C.Item(p0, dg, "drip"))
    # sprinkles on the exposed top ring
    for k in range(int(r * 40)):
        a = rng.uniform(0, 2 * math.pi)
        inner = TIERS[i + 1][0] + 0.06 if i < 2 else 0.12
        rr = rng.uniform(inner, r * 0.92)
        if i == 2 and rr < 0.2:
            rr += 0.1
        pos = M @ Vector((math.cos(a) * rr, math.sin(a) * rr, ztop + 0.012))
        sg = C.bm_to_geo(C.prim_box(0.035, 0.009, 0.009), rng.choice(["M_Yellow", "M_Teal", "M_Main", "M_Cream"]))
        items.append(C.Item(pos, sg.transformed(Matrix.Translation(pos) @ Matrix.Rotation(rng.uniform(0, 6.28), 4, "Z")),
                            "sprinkle"))

# giant candles on the top tier with paper flames
p3, r3, zb3, h3, _, _, M3 = tier_info[2]
ztop3 = zb3 + h3
for k, (x, y, hgt, tilt) in enumerate(((-0.14, -0.05, 0.16, -6), (0.03, 0.08, 0.19, 4), (0.17, -0.07, 0.14, 9))):
    base = M3 @ Vector((x, y, ztop3))
    up = (Matrix.Rotation(math.radians(tilt), 3, "Y") @ Vector((0, 0, 1))).normalized()
    g = C.Geo()
    g.add_geo(C.bm_to_geo(C.prim_cone(0.036, 0.033, hgt, segs=10), "M_Cream"), C.orient(base, up))
    for s in range(3):  # spiral-ish stripes
        f = (s + 0.5) / 3.3
        g.add_geo(C.bm_to_geo(C.prim_cone(0.039, 0.038, 0.022, segs=10), ["M_Teal", "M_Main", "M_Yellow"][k]),
                  C.orient(base + up * (hgt * f), up, s))
    wick_top = base + up * (hgt + 0.02)
    g.add_geo(C.tube_geo([base + up * hgt, wick_top], 0.004, "M_Ink", segs=4))
    # flat paper flame (two crossed teardrops)
    for rot in (0.0, math.pi / 2):
        outl = [Vector((x, 0, z)) for x, z in ((0, 0.12), (0.022, 0.075), (0.034, 0.038), (0.026, 0.012), (0, 0.0),
                                               (-0.026, 0.012), (-0.034, 0.038), (-0.02, 0.078))]
        fl = C.Geo().add([Vector((0, 0, 0.04))] + outl, [(0, j + 1, (j + 1) % 8 + 1) for j in range(8)], "M_Yellow")
        fl = C.double_sided(fl)
        inner = C.Geo().add([Vector((0, -0.004, 0.04)), Vector((-0.018, -0.004, 0.025)), Vector((0, -0.004, 0.085)),
                             Vector((0.018, -0.004, 0.025))], [(0, 1, 2), (0, 2, 3)], "M_Main")
        fl.add_geo(C.double_sided(inner))
        fl.add_geo(C.double_sided(inner.transformed(Matrix.Translation((0, 0.008, 0)))))
        g.add_geo(fl, Matrix.Translation(wick_top - Vector((0, 0, 0.012))) @ Matrix.Rotation(rot + 0.3 * k, 4, "Z"))
    items.append(C.Item(base, g, "candle"))

# face: huge uneven googly eyes, angry brows, open grin with paper teeth
face = C.Geo()
eye_pts = []
for x, z, s in ((-0.2, -1.04, 0.105), (0.17, -1.05, 0.088)):
    hit, n = C.surface_hit(bvh, Vector((x, 0, z)), (0, -1, 0))
    face.add_geo(C.googly_eye(hit, n, s, rng, lift=0.04, look=Vector((0.02 if x < 0 else -0.015, 0, -0.03))))
    eye_pts.append((hit, n, s))
for (hit, n, s), side in zip(eye_pts, (-1, 1)):
    t, b, _ = C.frame(n)
    a0 = hit + n * 0.06 + b * (s + 0.035) + t * (-side) * (s * 0.1)
    brow = [a0 - t * s * 1.1 + b * (0.04 * side), a0, a0 + t * s * 1.1 - b * (0.04 * side)]
    face.add_geo(C.tube_geo(brow, [0.013, 0.02, 0.013], "M_Ink", segs=6))
# mouth outline (open grin)
mouth = []
for k in range(15):
    f = k / 14
    x = -0.24 + 0.48 * f
    zt = -1.17 + 0.03 * math.sin(f * math.pi) + rng.uniform(-0.004, 0.004)
    mouth.append((x, zt))
lower = []
for k in range(15):
    f = k / 14
    x = 0.24 - 0.48 * f
    zb_ = -1.17 - 0.1 * math.sin(f * math.pi) ** 0.8
    lower.append((x, zb_))
outline = mouth + lower[1:-1]
mp = []
for (x, z) in outline:
    hit, n = C.surface_hit(bvh, Vector((x, 0, z)), (0, -1, 0))
    mp.append(hit + n * 0.038)
ctr = sum(mp, Vector()) / len(mp)
mg = C.Geo().add([ctr] + mp, [(0, j + 1, (j + 1) % len(mp) + 1) for j in range(len(mp))], "M_Ink")
for i2, f in enumerate(mg.faces):
    vs = [mg.verts[j] for j in f]
    if (vs[1] - vs[0]).cross(vs[2] - vs[0]).y > 0:
        mg.faces[i2] = tuple(reversed(f))
face.add_geo(mg)
# teeth: cream paper triangles hanging from the top lip
for k in range(1, 13, 2):
    if k in (5, 9):
        continue  # gaps = goofy
    a, b2 = mp[k - 1], mp[k + 1]
    tip = (a + b2) * 0.5 + Vector((0, -0.006, -0.055 - rng.uniform(0, 0.02)))
    tg = C.Geo().add([a + Vector((0, -0.005, 0.0)), b2 + Vector((0, -0.005, 0.0)), tip], [(0, 2, 1)], "M_Cream")
    face.add_geo(C.double_sided(tg))
face.add_geo(C.tube_geo(mp[:15], 0.008, "M_Ink", segs=5))
items.append(C.Item(FACE_C, face, "face"))

# hanging harness twine from the top tier edge up to the rope point
for a in (0.3, 2.4, 4.4):
    p0 = M3 @ Vector((math.cos(a) * 0.3, math.sin(a) * 0.3, ztop3 + 0.03))
    items.append(C.Item(p0, C.twine([p0, Vector((0, 0, -0.008))], 0.005), "twine"))

# ---- damage overlays
d1, d2, d3 = C.Geo(), C.Geo(), C.Geo()
for c, dv in [(Vector((0, 0, -1.12)), (-0.8, -0.6, 0)), (Vector((0, 0, -1.1)), (0.7, -0.7, 0)),
              (Vector((0, 0, -0.75)), (0.2, -1, 0)), (Vector((0, 0, -1.1)), (0.1, 1, 0)),
              (Vector((0, 0, -0.45)), (-0.6, -0.8, 0)), (Vector((0, 0, -0.75)), (-0.7, 0.7, 0))]:
    hit, n = C.surface_hit(bvh, c, dv)
    d1.add_geo(C.crumple_patch(hit, n, rng.uniform(0.07, 0.1), rng.choice(["M_Main", "M_Cream"]), rng, lift=0.035))
for c, dv in [(Vector((0, 0, -1.15)), (-0.55, -0.85, 0)), (Vector((0, 0, -0.78)), (0.6, -0.8, 0)),
              (Vector((0, 0, -1.1)), (0.4, 0.9, 0)), (Vector((0, 0, -0.5)), (0.3, -0.95, 0))]:
    hit, n = C.surface_hit(bvh, c, dv)
    d2.add_geo(C.torn_hole(hit, n, 0.075, rng, lift=0.03))
    d2.add_geo(C.candies_in_hole(hit + n * 0.02, n, rng, count=5, size=0.06))
# Dmg3: a slab of the top tier's frosting rim torn loose and dangling + flaps + tufts
hit, n = C.surface_hit(bvh, Vector((0, 0, -0.42)), (0.8, -0.6, 0))
d3.add_geo(C.peeled_flap(hit, n, rng, outer_mat="M_Main", w=0.16, l=0.22, lift=0.03))
hit, n = C.surface_hit(bvh, Vector((0, 0, -1.05)), (-0.95, -0.3, 0))
d3.add_geo(C.peeled_flap(hit, n, rng, outer_mat="M_Main", w=0.2, l=0.26, lift=0.03))
hit, n = C.surface_hit(bvh, Vector((0, 0, -0.72)), (-0.3, 0.95, 0))
d3.add_geo(C.peeled_flap(hit, n, rng, outer_mat="M_Cream", w=0.18, l=0.22, lift=0.03))
for c, dv in [(Vector((0, 0, -1.2)), (0.9, -0.4, 0)), (Vector((0, 0, -0.8)), (-0.8, -0.6, 0)),
              (Vector((0, 0, -0.5)), (0.6, 0.8, 0)), (Vector((0, 0, -1.0)), (0.3, 1, 0))]:
    hit, n = C.surface_hit(bvh, c, dv)
    d3.add_geo(C.fringe_tuft(hit, n, rng, count=9, length=(0.09, 0.16), lift=0.03))

C.pinata_pipeline("CakeMonster", parts, items, [d1, d2, d3], n_pieces=15, candy_point=Vector((0, 0, -0.95)),
                  rng=rng, thickness=0.016, side_dir=(1.0, -0.25, 0.25))
