"""Hands: first-person forearms with clenched fists (ordinary human, warm peach skin, light-blue rolled sleeve).
Root `Hands` (origin midway between the elbows) > `Arm_L` (+X, character's left), `Arm_R` (-X).
Each arm's origin = elbow; forearm + fist extend toward Blender -Y (Unity +Z), knuckles facing -Y.
Fringe stage children per arm (Unity shows/hides): Fringe1_* (two paper scraps at the wrist),
Fringe2_* (neat ring of fringe around the wrist), Fringe3_* (fringe rows over forearm + hand)."""
import sys, os, math, random, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import charkit as K
importlib.reload(C)
importlib.reload(K)
from mathutils import Vector, Matrix

rng = random.Random(4242)
C.reset_scene()
K.register_mats()

ELBOW_X = 0.17        # elbows at x = +-0.17 from the root
WRIST_Y = -0.245      # canonical (straight) frame: forearm along -Y
FIST_C = Vector((0.0, -0.30, 0.0))

# ------------------------------------------------------------------ canonical LEFT arm (elbow at origin)
parts = []
# forearm: lathe along -Y, a bit wider than tall (palm-down forearm), slight muscle bulge near the elbow
fore_prof = [(0.0, -0.035), (0.03, -0.03), (0.043, -0.012), (0.046, 0.03), (0.045, 0.07), (0.041, 0.12),
             (0.035, 0.18), (0.031, 0.225), (0.03, 0.25), (0.0, 0.262)]
fore_bm = K.lathe_along(Vector((0, 0, 0)), Vector((0, -1, 0)), fore_prof, segs=18, scale_xy=(1.12, 0.88))
forearm = K.part(fore_bm, "M_Skin", parts, "forearm")

# sleeve: rolled light-blue cuff around the elbow (a bit of upper arm sleeve behind the elbow)
sl_prof = [(0.0, -0.095), (0.046, -0.09), (0.051, -0.06), (0.052, -0.01), (0.053, 0.012), (0.057, 0.02),
           (0.06, 0.031), (0.058, 0.042), (0.05, 0.048), (0.04, 0.049), (0.0, 0.05)]
sleeve_bm = K.lathe_along(Vector((0, 0, 0)), Vector((0, -1, 0)), sl_prof, segs=24, scale_xy=(1.1, 0.95))
sleeve = K.part(sleeve_bm, "M_Shirt", parts, "sleeve")

# fist: back of hand / palm block (palm down)
fist_bm = C.bm_lumpy_box((0.084, 0.078, 0.056), center=FIST_C + Vector((0.002, 0.004, 0.004)), cuts=3, round_amt=0.62)
fist = K.part(fist_bm, "M_Skin", parts, "fist")
# wrist blend
wrist_bm = C.bm_ellipsoid(Vector((0.0, -0.255, 0.0)), (0.03, 0.03, 0.024), segs=14, rings=8)
wrist = K.part(wrist_bm, "M_Skin", parts, "wrist")

# curled fingers: index is medial (toward the body centre = -X for the left arm)
fingers = []
knuckles = []
for i, (fx, r, back) in enumerate([(-0.029, 0.0112, 0.0), (-0.009, 0.0118, -0.002), (0.011, 0.0112, 0.0),
                                   (0.029, 0.0098, 0.006)]):
    y0 = -0.327 + back
    pts = [Vector((fx, y0, 0.014)), Vector((fx, y0 - 0.026, 0.008)), Vector((fx, y0 - 0.032, -0.012)),
           Vector((fx, y0 - 0.026, -0.03)), Vector((fx, y0 - 0.008, -0.036)), Vector((fx, y0 + 0.008, -0.03))]
    if i == 3:
        pts = [p + Vector((0, 0.002, 0.002)) for p in pts]
    g = C.tube_geo(pts, [r * 0.95, r, r, r * 0.95, r * 0.85, r * 0.7], "M_Skin", segs=10)
    fingers.append(K.part(C.geo_to_bm(g), "M_Skin", parts, "finger%d" % i))
    # knuckle bump on top
    kb = C.bm_ellipsoid(Vector((fx, y0 - 0.008, 0.027)), (r * 1.05, r * 1.1, r * 0.75), segs=10, rings=6)
    knuckles.append(K.part(kb, "M_Skin", parts, "knuckle%d" % i))

# thumb: from the medial side of the palm, wrapped across the front under index + middle fingers
th_pts = [Vector((-0.036, -0.278, -0.008)), Vector((-0.048, -0.305, -0.016)), Vector((-0.044, -0.334, -0.03)),
          Vector((-0.028, -0.352, -0.04)), Vector((-0.008, -0.356, -0.04))]
thumb_g = C.tube_geo(th_pts, [0.016, 0.015, 0.0135, 0.012, 0.0105], "M_Skin", segs=10)
thumb = K.part(C.geo_to_bm(thumb_g), "M_Skin", parts, "thumb")
# thumb nail (visible from the front-bottom)
nail_c = Vector((-0.012, -0.366, -0.04))

# cartoon-cute: hand slightly oversized, scaled around the wrist
HAND_S = Matrix.Translation((0, -0.25, 0)) @ Matrix.Scale(1.13, 4) @ Matrix.Translation((0, 0.25, 0))
for p in [fist, wrist, thumb] + fingers + knuckles:
    C.bm_apply(p.bm, HAND_S)
    p.refresh()
nail_c = HAND_S @ nail_c

skin_geo = C.Geo()
for p in parts:
    skin_geo.add_geo(p.geo())
skin_geo.add_geo(C.disc_geo(nail_c, (0, -1, -0.15), 0.0075, "M_SkinShade", segs=8))
# subtle knuckle shading on the proximal phalanges (front face): little creases
for fx in (-0.029, -0.009, 0.011):
    skin_geo.add_geo(C.disc_geo(HAND_S @ Vector((fx + 0.01, -0.36, -0.002)), (0, -1, 0), 0.0035, "M_SkinShade", segs=6))

# ------------------------------------------------------------------ fringe stages (canonical frame)
bvh_all = C.body_bvh([forearm, wrist, fist] + fingers + knuckles + [thumb])
bvh_fore = C.body_bvh([forearm])

# Fringe1: two torn paper scraps stuck at the wrist (+ a couple of dangling bits)
f1 = C.Geo()
f1.add_geo(K.scrap_geo(bvh_fore, Vector((0, -0.215, 0)), (0.25, 0, 1), 0.021, "M_FringePink", rng))
f1.add_geo(K.scrap_geo(bvh_fore, Vector((0, -0.232, 0)), (1, 0, -0.35), 0.017, "M_FringeYellow", rng))
for c, d, m in ((Vector((0.006, -0.222, 0.026)), (0.2, 0, 1), "M_FringePink"),
                (Vector((0.033, -0.238, -0.008)), (1, 0, -0.3), "M_FringeYellow")):
    hit, n = C.surface_hit(bvh_fore, Vector((0, c.y, 0)), d)
    if hit is not None:
        for k in range(2):
            dd = Vector((rng.uniform(-0.3, 0.3), -1, -0.4)).normalized()
            dd = (dd - n * dd.dot(n)).normalized()
            f1.add_geo(C.double_sided(C.strip_geo(hit + n * 0.004 + dd * 0.004 * k, n, dd, 0.009, rng.uniform(0.022, 0.032),
                                                  m, rng, curl=0.35, segs=2)))

# Fringe2: neat ring around the wrist, two staggered rows, rainbow per strip
f2 = C.Geo()
f2.add_geo(K.ring_fringe(bvh_fore, Vector((0, -0.2, 0)), (0, 1, 0), 18, rng, length=(0.034, 0.042),
                         width=(0.016, 0.019), curl=0.3))
f2.add_geo(K.ring_fringe(bvh_fore, Vector((0, -0.222, 0)), (0, 1, 0), 18, rng, length=(0.03, 0.038),
                         width=(0.016, 0.019), curl=0.3, phase=0.5, lift=0.006))

# Fringe3: rainbow rows over the forearm (rows across the forearm, strips hanging toward the fist)
# and over the hand (horizontal rows, strips hanging down)
items = []
fr_arm = dict(row_step=0.028, strip_w=(0.021, 0.027), strip_l=(0.044, 0.054), curl=0.1, offset=0.004)
items += C.add_fringe(forearm, parts, rng, K.rainbow_rows(), axis=(0, 1, 0), **fr_arm)
fr_hand = dict(row_step=0.02, strip_w=(0.017, 0.022), strip_l=(0.028, 0.036), curl=0.1, offset=0.003)
items += C.add_fringe(wrist, parts, rng, K.rainbow_rows(3), axis=(0, 1, 0), **fr_hand)
items += C.add_fringe(fist, parts, rng, K.rainbow_rows(1), axis=(0, 1, 0), **fr_hand)
for p in knuckles:
    items += C.add_fringe(p, parts, rng, K.rainbow_rows(4), axis=(0, 1, 0), row_step=0.014,
                          strip_w=(0.014, 0.018), strip_l=(0.02, 0.026), curl=0.08, offset=0.003)
for p in fingers + [thumb]:
    items += C.add_fringe(p, parts, rng, K.rainbow_rows(5), axis=(0, 0, 1), row_step=0.02, spacing=1.05,
                          strip_w=(0.014, 0.018), strip_l=(0.016, 0.022), curl=0.08, offset=0.003)
f3 = C.Geo()
for it in items:
    f3.add_geo(it.geo)

# ------------------------------------------------------------------ pose + build both arms
# canonical -> posed: palm rolled 22 deg inward, forearm pitched up 13 deg, yawed 7 deg inward
POSE = (Matrix.Rotation(math.radians(-7), 4, "Z") @ Matrix.Rotation(math.radians(-13), 4, "X")
        @ Matrix.Rotation(math.radians(22), 4, "Y"))

root = C.empty("Hands", (0, 0, 0), size=0.1)
arms = {}
for side, sx in (("L", 1), ("R", -1)):
    elbow = Vector((sx * ELBOW_X, 0, 0))
    place = Matrix.Translation(elbow)

    def posed(g):
        g = g.transformed(POSE)
        if sx < 0:
            g = K.mirror_x(g)
        return g.transformed(place)

    arm = posed(skin_geo).to_object("Arm_" + side, parent=root, origin=elbow)
    K.smooth(arm, 55)
    arms[side] = arm
    for idx, g in ((1, f1), (2, f2), (3, f3)):
        posed(g).to_object("Fringe%d_%s" % (idx, side), parent=arm, origin=elbow)

# ------------------------------------------------------------------ report / save / export / renders
C.report(root)
C.save_blend("Hands")
C.export_fbx(root)

allobjs = C.hierarchy(root)
base = [arms["L"], arms["R"]]
stage = {i: base + [o for o in allobjs if o.name.startswith("Fringe%d" % i)] for i in (1, 2, 3)}
K.sheet([(base, (0.5, -1.0, 0.45)), (stage[1], (0.5, -1.0, 0.45)), (stage[2], (0.5, -1.0, 0.45)),
         (stage[3], (0.5, -1.0, 0.45))], C.RENDER_DIR + "/Hands.png", res=440)
K.sheet([([arms["L"]], (1.0, -0.2, 0.2)), ([arms["L"]], (0.0, -1.0, 0.05)), ([arms["L"]], (0.0, 0.3, 1.0)),
         ([arms["L"]], (0.3, -0.4, -1.0))], C.RENDER_DIR + "/Hands_details.png", res=440)
# first-person views: camera behind and above the elbows, looking forward
FP_CAM = Vector((0, 0.16, 0.27))
for name, objs in (("FP_base", base), ("FP_stage1", stage[1]), ("FP_stage2", stage[2]), ("FP_stage3", stage[3])):
    K.render_persp(objs, C.RENDER_DIR + "/Hands_%s.png" % name, FP_CAM, FP_CAM + Vector((0, -1, -0.27)),
                   fov_deg=60, res=(800, 450))
