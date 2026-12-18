"""Guest: silly papier-mache party guest puppet (~1.15 m + hat). Faces Blender -Y.
Root empty Guest at the feet; children Body (origin feet), Head (origin at neck) > Hat,
ArmR (origin at right shoulder, character's right = -X) > Wand (origin at the grip)."""
import sys, os, math, random, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
importlib.reload(C)
from mathutils import Vector, Matrix

rng = random.Random(9001)
C.reset_scene()
J = 0.004

root = C.empty("Guest", (0, 0, 0), size=0.2)

# ---------------------------------------------------------------- Body
body = C.Geo()
for sx in (-1, 1):
    shoe = C.bm_ellipsoid(Vector((sx * 0.085, -0.035, 0.042)), (0.06, 0.1, 0.045), rot=(0, 0, sx * 0.15), segs=10, rings=6)
    C.bm_jitter(shoe, 0.003, rng)
    body.add_geo(C.bm_to_geo(shoe, "M_Ink"))
    leg = C.bm_between(Vector((sx * 0.085, 0, 0.05)), Vector((sx * 0.08, 0.005, 0.47)), 0.048, 0.052, segs=8)
    C.bm_jitter(leg, J, rng)
    body.add_geo(C.bm_to_geo(leg, "M_Teal"))
torso = C.bm_lathe([(0, 0.42), (0.15, 0.43), (0.185, 0.54), (0.175, 0.68), (0.14, 0.8), (0.07, 0.855), (0, 0.86)],
                   segs=14, wobble=0.05, rng=rng)
C.bm_apply(torso, Matrix.Diagonal((1.0, 0.75, 1.0, 1)))
C.bm_jitter(torso, J, rng)
body.add_geo(C.bm_to_geo(torso, "M_Main"))
tb = C.Part(C.bm_lathe([(0, 0.42), (0.15, 0.43), (0.185, 0.54), (0.175, 0.68), (0.14, 0.8), (0.07, 0.855), (0, 0.86)],
                       segs=14), "M_Main")
C.bm_apply(tb.bm, Matrix.Diagonal((1.0, 0.75, 1.0, 1)))
tb.refresh()
bvh = tb.bvh
# polka dots + buttons + paper collar + bow tie
for k in range(14):
    a = rng.uniform(-2.6, 2.6)
    z = rng.uniform(0.47, 0.78)
    d = Vector((math.sin(a), -math.cos(a), 0))
    hit, n = C.surface_hit(bvh, Vector((0, 0, z)), d)
    if hit is None:
        continue
    body.add_geo(C.disc_geo(hit + n * 0.006, n, rng.uniform(0.016, 0.024), "M_Yellow", segs=7))
for z in (0.52, 0.6, 0.68):
    hit, n = C.surface_hit(bvh, Vector((0.0, 0, z)), (0.02, -1, 0))
    body.add_geo(C.bm_to_geo(C.prim_cone(0.012, 0.011, 0.008, segs=7), "M_Cream"), C.orient(hit + n * 0.004, n))
collar = []
for k in range(9):
    a = math.pi * (k / 8) + math.pi
    collar.append(Vector((math.cos(a) * 0.09, math.sin(a) * 0.075 - 0.0, 0.83 - 0.02 * abs(math.sin(a)))))
for k in range(len(collar) - 1):
    a, b = collar[k], collar[k + 1]
    tip = (a + b) * 0.5 + Vector((0, -0.03, -0.045))
    body.add_geo(C.double_sided(C.Geo().add([a, b, tip], [(0, 1, 2)], "M_Cream")))
bow_c = Vector((0.0, -0.1, 0.8))
for s in (-1, 1):
    body.add_geo(C.double_sided(C.Geo().add([bow_c, bow_c + Vector((s * 0.06, -0.005, 0.03)),
                                             bow_c + Vector((s * 0.055, -0.005, -0.035))], [(0, 1, 2)], "M_Teal")))
body.add_geo(C.bm_to_geo(C.prim_sphere(0.014, 6, 4), "M_Teal").transformed(Matrix.Translation(bow_c)))
# left arm (static, bent, hand on hip)
la = [Vector((0.16, 0.0, 0.78)), Vector((0.24, 0.01, 0.66)), Vector((0.19, -0.03, 0.54))]
body.add_geo(C.tube_geo(la, [0.042, 0.038, 0.035], "M_Main", segs=8))
body.add_geo(C.bm_to_geo(C.prim_sphere(0.04, 8, 6), "M_Cream").transformed(Matrix.Translation(la[-1] + Vector((-0.02, 0, -0.01)))))
body.add_geo(C.bm_to_geo(C.prim_sphere(0.05, 8, 6), "M_Main").transformed(Matrix.Translation(la[0])))
body_ob = body.to_object("Body", parent=root)

# ---------------------------------------------------------------- Head (origin at the neck)
NECK = Vector((0.0, 0.0, 0.86))
HC = Vector((0.01, -0.01, 1.0))
head = C.Geo()
head.add_geo(C.tube_geo([NECK - Vector((0, 0, 0.03)), NECK + Vector((0, 0, 0.06))], 0.045, "M_Cream", segs=8))
hb = C.bm_ellipsoid(HC, (0.13, 0.12, 0.14), segs=14, rings=10)
C.bm_jitter(hb, 0.005, rng)
head.add_geo(C.bm_to_geo(hb, "M_Cream"))
hp = C.Part(C.bm_ellipsoid(HC, (0.13, 0.12, 0.14), segs=14, rings=10), "M_Cream")
hbvh = hp.bvh
for sx, s in ((-1, 0.034), (1, 0.03)):
    hit, n = C.surface_hit(hbvh, HC + Vector((sx * 0.045, 0, 0.03)), (sx * 0.15, -1, 0.1))
    head.add_geo(C.googly_eye(hit, n, s, rng, lift=0.006))
    hit, n = C.surface_hit(hbvh, HC + Vector((sx * 0.075, 0, -0.035)), (sx * 0.5, -1, -0.1))
    head.add_geo(C.disc_geo(hit + n * 0.003, n, 0.022, "M_Main", segs=7))  # cheeks
    # ears
    head.add_geo(C.bm_to_geo(C.bm_ellipsoid(HC + Vector((sx * 0.128, 0.01, -0.005)), (0.02, 0.03, 0.035), segs=8, rings=5),
                             "M_Cream"))
hit, n = C.surface_hit(hbvh, HC + Vector((0, 0, -0.01)), (0, -1, 0))
head.add_geo(C.bm_to_geo(C.prim_sphere(0.03, 8, 6), "M_Main").transformed(Matrix.Translation(hit + n * 0.018)))
smile = [HC + Vector((0.06 * math.cos(a), 0, -0.055 - 0.03 * math.sin(a))) for a in [math.pi * (0.1 + 0.8 * k / 8) for k in range(9)]]
head.add_geo(C.surface_curve(hbvh, smile, (0, -1, 0), 0.003, 0.0045))
# crepe-paper hair tufts around the back and sides
for k in range(26):
    a = rng.uniform(-0.2, math.pi + 0.2)  # back half (y > 0)
    z = HC.z + rng.uniform(-0.02, 0.09)
    d = Vector((math.cos(a), math.sin(a) * 1.0, 0))
    hit, n = C.surface_hit(hbvh, Vector((HC.x, HC.y, z)), d)
    if hit is None:
        continue
    dd = (Vector((0, 0, -1)) - n * Vector((0, 0, -1)).dot(n)).normalized()
    head.add_geo(C.double_sided(C.strip_geo(hit + n * 0.004, n, dd, rng.uniform(0.02, 0.03), rng.uniform(0.06, 0.1),
                                            "M_Yellow" if k % 3 else "M_Kraft", rng, curl=0.3)))
head_ob = head.to_object("Head", parent=root, origin=NECK)

# Hat (child of Head): crooked cone with stripes and a pompom
HAT_BASE = HC + Vector((0.025, 0.01, 0.115))
hat_dir = Vector((0.35, 0.1, 1)).normalized()
hat = C.Geo()
hat.add_geo(C.bm_to_geo(C.prim_cone(0.07, 0.008, 0.2, segs=12), "M_Yellow"), C.orient(HAT_BASE, hat_dir))
for k in range(3):
    f0 = 0.12 + k * 0.28
    hat.add_geo(C.bm_to_geo(C.prim_cone(0.071 * (1 - f0) + 0.009 * f0 + 0.002, 0.071 * (1 - f0 - 0.1) + 0.002, 0.02,
                                        segs=12, cap=False), "M_Main"), C.orient(HAT_BASE + hat_dir * 0.2 * f0, hat_dir))
hat.add_geo(C.bm_to_geo(C.prim_sphere(0.024, 8, 6), "M_Teal").transformed(Matrix.Translation(HAT_BASE + hat_dir * 0.205)))
# elastic band under the chin
hat.add_geo(C.tube_geo([HAT_BASE + Vector((-0.07, 0.0, -0.005)), HC + Vector((-0.11, -0.04, -0.09)),
                        HC + Vector((0, -0.08, -0.145)), HC + Vector((0.11, -0.04, -0.09)),
                        HAT_BASE + Vector((0.07, 0.0, -0.01))], 0.0025, "M_Ink", segs=4))
hat_ob = hat.to_object("Hat", parent=head_ob, origin=HAT_BASE)

# ---------------------------------------------------------------- ArmR (origin at shoulder) + Wand
SH = Vector((-0.16, 0.0, 0.78))
arm = C.Geo()
pts = [SH, Vector((-0.215, -0.01, 0.65)), Vector((-0.225, -0.04, 0.52))]
arm.add_geo(C.tube_geo(pts, [0.042, 0.038, 0.035], "M_Main", segs=8))
arm.add_geo(C.bm_to_geo(C.prim_sphere(0.05, 8, 6), "M_Main").transformed(Matrix.Translation(SH)))
HAND = Vector((-0.228, -0.055, 0.49))
arm.add_geo(C.bm_to_geo(C.prim_sphere(0.04, 8, 6), "M_Cream").transformed(Matrix.Translation(HAND)))
arm_ob = arm.to_object("ArmR", parent=root, origin=SH)

wand = C.Geo()
GRIP = HAND + Vector((0, -0.01, 0))
wd = Vector((0.05, -0.55, 0.85)).normalized()
tip = GRIP + wd * 0.32
wand.add_geo(C.tube_geo([GRIP - wd * 0.06, tip], 0.006, "M_Kraft", segs=6))
star = []
for k in range(10):
    a = math.pi / 2 + k * math.pi / 5
    r = 0.045 if k % 2 == 0 else 0.019
    star.append(Vector((math.cos(a) * r, 0, math.sin(a) * r)))
star_g = C.slab_geo(star, (0, -1, 0), 0.008, "M_Yellow")
wand.add_geo(star_g, Matrix.Translation(tip + wd * 0.03) @ Matrix.Rotation(0.2, 4, "Y"))
for k in range(3):  # ribbons
    d = Vector((rng.uniform(-0.3, 0.3), rng.uniform(-0.2, 0.2), -1)).normalized()
    wand.add_geo(C.double_sided(C.strip_geo(tip, Vector((0, -1, 0)), d, 0.012, rng.uniform(0.08, 0.12),
                                            ["M_Main", "M_Teal", "M_Cream"][k], rng, curl=0.2, segs=3)))
wand_ob = wand.to_object("Wand", parent=arm_ob, origin=GRIP)

C.finish_asset(root, views=[(0.3, -1.0, 0.15), (-1.0, -0.4, 0.15), (0.6, 1.0, 0.25)], res=480)
