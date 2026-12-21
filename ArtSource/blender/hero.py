"""Hero_Sit / Hero_Mirror: the player character (young adult, cartoon, simple face).
  blender ... --python hero.py -- sit mirror
Hero_Sit: sitting on a bed edge (seat 0.45 m), hands on knees, origin = floor under the seat, faces -Y.
          Children: Body (all clothes/skin), FringeA (wrists), FringeB (forearms + hands),
          FringeC (stripes on shoulders / upper torso). Unity shows the fringe overlays progressively.
Hero_Mirror: the same person standing (~1.75 m), arms a little away from the body, FULLY covered in
          horizontal rainbow crepe-fringe stripes (piñata costume), no readable face. Origin floor centre, faces -Y.
          Children: Body (kraft paper base), Fringe."""
import sys, os, math, random, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import charkit as K
importlib.reload(C)
importlib.reload(K)
from mathutils import Vector, Matrix

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["sit", "mirror"]
V = Vector


def build_body(pose, segs=16, base_mat=None):
    """Returns (parts dict name -> Part, extra Geo (non-solid details), joints dict).
    base_mat: override every material (Hero_Mirror)."""
    m = (lambda name: base_mat or name)
    P = {}
    sit = pose == "sit"
    dz = -0.34 if sit else 0.0
    sx_list = (("L", 1), ("R", -1))  # character's left = +X (faces -Y)
    J = {}
    # head / neck
    HC = V((0, 0, 1.598 + dz))
    J["head"] = HC
    P["head"] = K.part(C.bm_ellipsoid(HC, (0.114, 0.118, 0.134), segs=segs + 4, rings=segs - 2), m("M_Skin"))
    P["neck"] = K.part(K.capsule(V((0, 0.005, 1.39 + dz)), V((0, 0.0, 1.5 + dz)), 0.047, 0.044, segs=segs - 4), m("M_Skin"))
    # torso (shirt)
    prof = [(0.0, 0.905), (0.14, 0.905), (0.163, 0.94), (0.152, 1.06), (0.163, 1.2), (0.172, 1.32),
            (0.158, 1.405), (0.11, 1.452), (0.06, 1.468), (0.0, 1.472)]
    tb = C.bm_lathe([(r, z + dz) for r, z in prof], segs=segs + 6)
    C.bm_apply(tb, Matrix.Diagonal((1.0, 0.64, 1.0, 1.0)))
    P["torso"] = K.part(tb, m("M_Shirt"))
    # pelvis (pants)
    PC = V((0, 0.015, 0.905 + dz))
    P["pelvis"] = K.part(C.bm_ellipsoid(PC, (0.158, 0.112, 0.11), segs=segs + 2, rings=segs - 4), m("M_Pants"))
    for side, sx in sx_list:
        # legs
        if sit:
            hip, knee, ank = V((sx * 0.088, 0.0, 0.535)), V((sx * 0.1, -0.42, 0.535)), V((sx * 0.105, -0.45, 0.09))
            foot_c, foot_rot = V((sx * 0.105, -0.5, 0.046)), 0.0
        else:
            hip, knee, ank = V((sx * 0.088, 0.0, 0.875)), V((sx * 0.094, -0.008, 0.48)), V((sx * 0.1, 0.0, 0.088))
            foot_c, foot_rot = V((sx * 0.102, -0.045, 0.046)), 0.0
        P["thigh" + side] = K.part(K.capsule(hip, knee, 0.075, 0.058, segs=segs, mid=[(0.35, 0.074)]), m("M_Pants"))
        P["shin" + side] = K.part(K.capsule(knee, ank, 0.057, 0.042, segs=segs, mid=[(0.28, 0.058)]), m("M_Pants"))
        P["foot" + side] = K.part(C.bm_ellipsoid(foot_c, (0.05, 0.112, 0.047), rot=(0, 0, foot_rot), segs=segs, rings=segs - 6),
                                  m("M_Sock"))
        P["ankle" + side] = K.part(K.capsule(ank + V((0, 0, -0.035)), ank + V((0, 0, 0.06)), 0.043, 0.045, segs=segs - 4),
                                   m("M_Sock"))
        J["knee" + side] = knee
        # arms
        S = V((sx * 0.19, 0.0, 1.385 + dz))
        if sit:
            E = V((sx * 0.235, -0.125, 0.83))
            W = V((sx * 0.15, -0.33, 0.655))
            hand_dir = V((sx * -0.12, -1.0, -0.42)).normalized()
            palm_n = V((sx * 0.25, 0.1, -1)).normalized()
        else:
            E = S + V((sx * 0.065, 0.012, -0.268))
            W = E + V((sx * 0.045, -0.035, -0.248))
            hand_dir = (W - E).normalized()
            palm_n = V((-sx, 0.05, 0)).normalized()  # palms face the thighs
        J["S" + side], J["E" + side], J["W" + side] = S, E, W
        P["upper" + side] = K.part(K.capsule(S, E, 0.048, 0.04, segs=segs - 2), m("M_Skin"))
        sl_end = S + (E - S) * 0.5
        if base_mat is None:
            P["sleeve" + side] = K.part(K.capsule(S + V((sx * -0.01, 0, 0.01)), sl_end, 0.066, 0.058, segs=segs), m("M_Shirt"))
        P["fore" + side] = K.part(K.capsule(E, W, 0.039, 0.031, segs=segs - 2, mid=[(0.25, 0.041)]), m("M_Skin"))
        # mitten hand, flattened along the palm normal
        hc = W + hand_dir * 0.055
        side_v = hand_dir.cross(palm_n).normalized()
        palm_n2 = side_v.cross(hand_dir).normalized()
        rotm = Matrix((side_v, hand_dir, palm_n2)).transposed().to_4x4()
        hb = C.bm_ellipsoid(V((0, 0, 0)), (0.04, 0.062, 0.024), segs=segs, rings=segs - 6)
        C.bm_apply(hb, Matrix.Translation(hc) @ rotm)
        P["hand" + side] = K.part(hb, m("M_Skin"))
        # thumb on the inner side (toward the body centre for a palm-down hand)
        tdir = (hand_dir * 0.8 - side_v * sx * 0.0 + V((-sx, 0, 0)) * 0.5).normalized()
        if not sit:
            tdir = (hand_dir * 0.7 + (-palm_n) * -0.2 + V((0, -1, 0)) * 0.5).normalized()
        t0 = W + hand_dir * 0.025 + (V((-sx * 0.028, 0, 0)) if sit else V((0, -0.028, 0)))
        P["thumb" + side] = K.part(K.capsule(t0, t0 + tdir * 0.045, 0.014, 0.012, segs=10), m("M_Skin"))
        J["hand" + side] = hc
        J["hand_dir" + side] = hand_dir
    # ears
    for side, sx in sx_list:
        P["ear" + side] = K.part(C.bm_ellipsoid(HC + V((sx * 0.111, 0.012, -0.008)), (0.019, 0.03, 0.038), segs=10, rings=6),
                                 m("M_Skin"))
    return P, J


def face_and_hair(P, J, rng):
    g = C.Geo()
    HC = J["head"]
    hbvh = C.body_bvh([P["head"]])
    for sx in (1, -1):
        hit, n = C.surface_hit(hbvh, HC + V((sx * 0.037, 0, 0.002)), (sx * 0.14, -1, 0.02))
        g.add_geo(C.disc_geo(hit + n * 0.002, n, 0.0145, "M_Ink", segs=12))
        t, b, _ = C.frame(n)
        g.add_geo(C.disc_geo(hit + n * 0.0032 + b * 0.005 + t * 0.004, n, 0.0042, "M_EyeWhite", segs=6))
        hit, n = C.surface_hit(hbvh, HC + V((sx * 0.056, 0, -0.04)), (sx * 0.3, -1, -0.12))
        g.add_geo(C.disc_geo(hit + n * 0.0015, n, 0.019, "M_Blush", segs=10))  # soft blush
    # tiny nose
    hit, n = C.surface_hit(hbvh, HC + V((0, 0, -0.028)), (0, -1, 0))
    g.add_geo(C.bm_to_geo(C.bm_ellipsoid(hit + n * 0.004, (0.014, 0.012, 0.011), segs=10, rings=6), "M_Skin"))
    # hair: cap over the top/back, hairline above the forehead, a few soft bangs
    cap = C.bm_ellipsoid(HC + V((0, 0.008, 0.012)), (0.124, 0.129, 0.138), segs=24, rings=14)
    kill = []
    for f in cap.faces:
        c = f.calc_center_median() - HC
        cut = 0.052 - (c.y + 0.13) / 0.26 * 0.14 - max(0.0, -c.x) * 0.25 * max(0.0, -c.y) * 8
        if c.z < cut or (abs(c.x) > 0.085 and c.z < 0.02 and c.y < 0.03):
            kill.append(f)
    import bmesh
    bmesh.ops.delete(cap, geom=kill, context="FACES")
    hair = C.bm_to_geo(cap, "M_HairHero")
    g.add_geo(hair)  # single-sided: slightly larger than the head, inside never seen
    return g


def body_geo(P, names=None):
    g = C.Geo()
    for k, p in P.items():
        if names is None or k in names:
            g.add_geo(p.geo())
    return g


# ====================================================================== Hero_Sit
def make_sit():
    rng = random.Random(77)
    C.reset_scene()
    K.register_mats()
    P, J = build_body("sit", segs=18)
    parts = list(P.values())
    root = C.empty("Hero_Sit", (0, 0, 0), size=0.2)
    body = body_geo(P)
    body.add_geo(face_and_hair(P, J, rng))
    # pants seams / sock cuffs: a darker waistband line under the shirt hem
    body_ob = body.to_object("Body", parent=root)
    K.smooth(body_ob, 60)

    # FringeA: neat rainbow ring at each wrist
    fa = C.Geo()
    for side in ("L", "R"):
        E, W = J["E" + side], J["W" + side]
        ax = (E - W).normalized()
        bvh = C.body_bvh([P["fore" + side]])
        fa.add_geo(K.ring_fringe(bvh, W + ax * 0.03, ax, 16, rng, length=(0.04, 0.05), width=(0.017, 0.021), curl=0.3))
        fa.add_geo(K.ring_fringe(bvh, W + ax * 0.055, ax, 16, rng, length=(0.036, 0.044), width=(0.017, 0.021),
                                 curl=0.3, phase=0.5, lift=0.006))
    C.Geo.to_object(fa, "FringeA", parent=root)

    # FringeB: rows over forearms and hands (rows across the limb, strips hanging toward the fingers)
    items = []
    for side in ("L", "R"):
        E, W = J["E" + side], J["W" + side]
        ax = (E - W).normalized()
        items += C.add_fringe(P["fore" + side], parts, rng, K.rainbow_rows(), axis=ax, row_step=0.028,
                              strip_w=(0.022, 0.028), strip_l=(0.045, 0.055), curl=0.12, offset=0.004)
        hax = -J["hand_dir" + side]
        items += C.add_fringe(P["hand" + side], parts, rng, K.rainbow_rows(3), axis=hax, row_step=0.022,
                              strip_w=(0.018, 0.024), strip_l=(0.03, 0.04), curl=0.1, offset=0.003)
        items += C.add_fringe(P["thumb" + side], parts, rng, K.rainbow_rows(5), axis=hax, row_step=0.02,
                              strip_w=(0.014, 0.018), strip_l=(0.02, 0.026), curl=0.1, offset=0.003)
    fb = C.Geo()
    for it in items:
        fb.add_geo(it.geo)
    fb.to_object("FringeB", parent=root)

    # FringeC: horizontal rainbow stripes on the shoulders and upper torso (height-banded, top -> bottom)
    items = []
    top = J["head"].z - 0.2  # stripes start at the shoulders
    chest_line = 0.88
    keep = lambda p, n: p.z > chest_line
    for k in ("torso", "sleeveL", "sleeveR"):
        pt = P[k]
        items += C.add_fringe(pt, parts, rng, K.height_stripes(pt.bm, top, 0.042, 0.03), axis=(0, 0, 1), row_step=0.03,
                              strip_w=(0.024, 0.032), strip_l=(0.045, 0.058), curl=0.12, offset=0.005, keep=keep)
    fc = C.Geo()
    for it in items:
        fc.add_geo(it.geo)
    fc.to_object("FringeC", parent=root)

    C.report(root)
    C.save_blend("Hero_Sit")
    C.export_fbx(root)
    objs = C.hierarchy(root)
    by = {o.name: o for o in objs}
    b = [by["Body"]]
    allf = b + [by["FringeA"], by["FringeB"], by["FringeC"]]
    K.sheet([(b, (0.3, -1.0, 0.15)), (b, (-1.0, -0.15, 0.1)), (b + [by["FringeA"]], (0.55, -1.0, 0.35)),
             (b + [by["FringeA"], by["FringeB"]], (0.55, -1.0, 0.35)), (allf, (0.55, -1.0, 0.35)), (allf, (-0.5, 1.0, 0.3))],
            C.RENDER_DIR + "/Hero_Sit.png", res=420)
    K.render_persp(b, C.RENDER_DIR + "/Hero_Sit_face.png", V((0.12, -0.75, 1.3)), J["head"], fov_deg=30, res=(500, 500))


# ====================================================================== Hero_Mirror
def make_mirror():
    rng = random.Random(1313)
    C.reset_scene()
    K.register_mats()
    P, J = build_body("stand", segs=14, base_mat="M_Kraft")
    parts = list(P.values())
    root = C.empty("Hero_Mirror", (0, 0, 0), size=0.2)
    body = body_geo(P)
    body_ob = body.to_object("Body", parent=root)
    K.smooth(body_ob, 60)
    top = J["head"].z + 0.13
    band = 0.075
    items = []
    keep = lambda p, n: p.z > 0.035
    for k, pt in P.items():
        small = k.startswith(("thumb", "ear", "hand"))
        step = 0.024 if small else 0.034
        items += C.add_fringe(pt, parts, rng, K.height_stripes(pt.bm, top, band, step), axis=(0, 0, 1), row_step=step,
                              strip_w=(0.02, 0.026) if small else (0.026, 0.034),
                              strip_l=(0.035, 0.045) if small else (0.05, 0.064),
                              curl=0.14, offset=0.005, keep=keep)
    fr = C.Geo()
    for it in items:
        fr.add_geo(it.geo)
    for v in fr.verts:  # strips hanging off the feet splay on the floor instead of going through it
        v.z = max(v.z, 0.002)
    fr.to_object("Fringe", parent=root)
    C.report(root)
    C.save_blend("Hero_Mirror")
    C.export_fbx(root)
    objs = [o for o in C.hierarchy(root) if o.type == "MESH"]
    K.sheet([(objs, (0.0, -1.0, 0.08)), (objs, (-1.0, -0.3, 0.12)), (objs, (0.4, 1.0, 0.2))],
            C.RENDER_DIR + "/Hero_Mirror.png", res=520)


if "sit" in ARGS:
    make_sit()
if "mirror" in ARGS:
    make_mirror()
