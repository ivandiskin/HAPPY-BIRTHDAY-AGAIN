"""Furniture: Table, Chair, Shelf (Slot_1..5), Lamp (LightPoint), Sofa.
Origins on the floor (bottom centre). Front faces Blender -Y."""
import sys, os, math, random, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
importlib.reload(C)
from mathutils import Vector, Matrix


def board(g, center, size, rng, mat="M_Kraft", rot=(0, 0, 0), jitter=0.0015, cuts=1, round_amt=0.04):
    bm = C.bm_lumpy_box(size, (0, 0, 0), cuts=cuts, round_amt=round_amt, jitter=jitter, rng=rng)
    C.bm_xform(bm, center, rot)
    g.add_geo(C.bm_to_geo(bm, mat))


# ------------------------------------------------------------------ Table
def build_table():
    rng = random.Random(10001)
    C.reset_scene()
    g = C.Geo()
    W, D, H = 1.2, 0.7, 0.75
    board(g, (0, 0, H - 0.016), (W, D, 0.032), rng, cuts=3, jitter=0.002)
    # aprons
    board(g, (0, -D / 2 + 0.05, H - 0.07), (W - 0.12, 0.022, 0.08), rng)
    board(g, (0, D / 2 - 0.05, H - 0.07), (W - 0.12, 0.022, 0.08), rng)
    board(g, (-W / 2 + 0.06, 0, H - 0.07), (0.022, D - 0.12, 0.08), rng)
    board(g, (W / 2 - 0.06, 0, H - 0.07), (0.022, D - 0.12, 0.08), rng)
    shim_leg = (1, 1)
    for sx in (-1, 1):
        for sy in (-1, 1):
            short = (sx, sy) == shim_leg
            z0 = 0.024 if short else 0.0
            top = H - 0.032
            c = Vector((sx * (W / 2 - 0.06), sy * (D / 2 - 0.05), (z0 + top) / 2))
            bm = C.bm_between(Vector((c.x + sx * 0.008, c.y, z0)), Vector((c.x, c.y, top)), 0.024, 0.028, segs=4)
            C.bm_apply(bm, Matrix.Translation(Vector((c.x, c.y, 0))) @ Matrix.Rotation(math.pi / 4, 4, "Z") @
                       Matrix.Translation(Vector((-c.x, -c.y, 0))))
            C.bm_jitter(bm, 0.001, rng)
            g.add_geo(C.bm_to_geo(bm, "M_Kraft"))
            if short:
                # folded cardboard shim (3 zig-zag layers) under the short leg
                for k in range(3):
                    board(g, (c.x + 0.012 * (k % 2) - 0.006, c.y + 0.004 * k, 0.004 + k * 0.008),
                          (0.075, 0.06, 0.007), rng, mat="M_Cardboard", rot=(0, 0, 0.15 * (k - 1)), jitter=0.0008)
                # fold edges
                g.add_geo(C.tube_geo([Vector((c.x - 0.04, c.y - 0.03, 0.008)), Vector((c.x - 0.04, c.y + 0.035, 0.008))],
                                     0.004, "M_Cardboard", segs=4))
                g.add_geo(C.tube_geo([Vector((c.x + 0.045, c.y - 0.025, 0.016)), Vector((c.x + 0.045, c.y + 0.04, 0.016))],
                                     0.004, "M_Cardboard", segs=4))
    # a strip of tape and a marker doodle on the top
    tape = [Vector((-0.42, -0.2, H + 0.0008)), Vector((-0.3, -0.24, H + 0.0008)), Vector((-0.295, -0.215, H + 0.0008)),
            Vector((-0.415, -0.175, H + 0.0008))]
    g.add_geo(C.Geo().add(tape, [(0, 1, 2, 3)], "M_Cream"))
    root = g.to_object("Table")
    C.finish_asset(root, views=[(0.5, -1.0, 0.5), (-0.8, 0.7, 0.15)])


# ------------------------------------------------------------------ Chair
def build_chair():
    rng = random.Random(10002)
    C.reset_scene()
    g = C.Geo()
    S = 0.45
    board(g, (0, 0, S - 0.015), (0.44, 0.42, 0.03), rng, cuts=2)
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * 0.19, sy * 0.17
            top = 0.92 if sy > 0 else S - 0.03
            bm = C.bm_between(Vector((x + sx * 0.01, y + sy * 0.01, 0)), Vector((x, y, top)), 0.019, 0.017, segs=4)
            C.bm_apply(bm, Matrix.Translation((x, y, 0)) @ Matrix.Rotation(math.pi / 4, 4, "Z") @ Matrix.Translation((-x, -y, 0)))
            C.bm_jitter(bm, 0.001, rng)
            g.add_geo(C.bm_to_geo(bm, "M_Kraft"))
    # back slats (slightly crooked)
    for z, t in ((0.62, 0.03), (0.75, -0.02), (0.88, 0.015)):
        board(g, (0, 0.17, z), (0.4, 0.02, 0.055), rng, rot=(0, t, 0))
    # stretchers
    for sy in (-1, 1):
        board(g, (0, sy * 0.17, 0.16), (0.36, 0.018, 0.025), rng)
    # a tied seat cushion in teal
    cush = C.bm_lumpy_box((0.38, 0.36, 0.04), (0.01, -0.01, S + 0.02), cuts=2, round_amt=0.5, jitter=0.003, rng=rng)
    g.add_geo(C.bm_to_geo(cush, "M_Teal"))
    root = g.to_object("Chair")
    C.finish_asset(root, views=[(0.6, -1.0, 0.45), (-0.9, 0.6, 0.2)])


# ------------------------------------------------------------------ Shelf
def build_shelf():
    rng = random.Random(10003)
    C.reset_scene()
    g = C.Geo()
    W, H, D, T = 1.0, 1.1, 0.28, 0.025
    for sx in (-1, 1):
        board(g, (sx * (W / 2 - T / 2), 0, H / 2), (T, D, H), rng, cuts=2)
    levels = [0.04, 0.39, 0.74]
    board(g, (0, 0, levels[0] + 0.01), (W - 2 * T, D - 0.01, T), rng)  # bottom
    for z, tilt in ((levels[1], 0.012), (levels[2], -0.01)):
        board(g, (0, -0.005, z + T / 2), (W - 2 * T + 0.004, D - 0.02, T), rng, rot=(0, tilt, 0))
    board(g, (0.01, 0, H + T / 2), (W + 0.04, D + 0.02, T), rng, rot=(0, 0.006, 0))  # top
    board(g, (0, D / 2 - 0.006, H / 2), (W - 0.01, 0.008, H - 0.02), rng, mat="M_Cardboard", jitter=0.001)  # back
    board(g, (0, -D / 2 + 0.01, 0.02), (W - 2 * T, 0.02, 0.04), rng)  # plinth
    # paper doily/labels on shelf edges (cream) and a couple of marker hearts
    for z in (levels[1] + T, levels[2] + T):
        for k in range(9):
            x = -0.42 + k * 0.105
            tri = [Vector((x - 0.05, -D / 2 + 0.002, z + 0.001)), Vector((x + 0.05, -D / 2 + 0.002, z + 0.001)),
                   Vector((x, -D / 2 - 0.004, z - 0.04))]
            g.add_geo(C.double_sided(C.Geo().add(tri, [(0, 1, 2)], "M_Cream" if k % 2 else "M_Yellow")))
    root = g.to_object("Shelf")
    slots = [(-0.24, levels[1] + T), (0.22, levels[1] + T), (-0.2, levels[2] + T), (0.25, levels[2] + T),
             (0.02, H + T)]
    for i, (x, z) in enumerate(slots):
        C.empty("Slot_%d" % (i + 1), (x + rng.uniform(-0.03, 0.03), -0.01 + rng.uniform(-0.02, 0.02), z + 0.004),
                parent=root, size=0.05)
    C.finish_asset(root, views=[(0.4, -1.0, 0.3), (-0.9, -0.5, 0.2)])


# ------------------------------------------------------------------ Lamp
def build_lamp():
    rng = random.Random(10004)
    C.reset_scene()
    g = C.Geo()
    g.add_geo(C.bm_to_geo(C.bm_lathe([(0, 0.032), (0.07, 0.03), (0.095, 0.012), (0.1, 0.0), (0, 0.0)], segs=16), "M_Teal"))
    J0 = Vector((0.0, 0.02, 0.03))
    J1 = Vector((0.01, 0.07, 0.3))
    J2 = Vector((0.0, -0.17, 0.43))
    g.add_geo(C.tube_geo([J0, J1], 0.011, "M_Ink", segs=6))
    g.add_geo(C.tube_geo([J1, J2], 0.010, "M_Ink", segs=6))
    for j in (J0, J1, J2):
        g.add_geo(C.bm_to_geo(C.prim_sphere(0.018, 8, 6), "M_Teal").transformed(Matrix.Translation(j)))
    # spring (marker-ish zigzag) along the lower arm
    d = (J1 - J0).normalized()
    side = d.cross(Vector((1, 0, 0))).normalized()
    zz = [J0.lerp(J1, 0.15 + 0.7 * k / 10) + side * (0.02 if k % 2 else 0.012) for k in range(11)]
    g.add_geo(C.tube_geo(zz, 0.0025, "M_Ink", segs=4))
    # shade: cone opening downward (tilted toward -Y), outside yellow, inside cream
    axis = Vector((0.0, -0.35, -1.0)).normalized()  # from shade top to mouth
    TOP = J2 + Vector((0, -0.01, -0.005))
    outer = C.bm_lathe([(0.03, 0.0), (0.095, -0.14), (0.098, -0.145)], segs=16, wobble=0.02, rng=rng)
    inner = C.bm_lathe([(0.026, -0.003), (0.091, -0.14)], segs=16)
    for v in inner.verts:
        pass
    rotm = Vector((0, 0, -1)).rotation_difference(axis).to_matrix().to_4x4()
    M = Matrix.Translation(TOP) @ rotm
    so = C.bm_to_geo(outer, "M_Yellow")
    si = C.bm_to_geo(inner, "M_Cream")
    # lathe orients faces outward; the inner surface must face inward
    si.faces = [tuple(reversed(f)) for f in si.faces]
    # drop the bottom cap of the outer cone (open shade): remove faces whose all verts at the mouth ring
    keep = []
    for f, m in zip(so.faces, so.mats):
        if len(f) > 4:
            continue
        keep.append((f, m))
    so.faces = [f for f, m in keep]
    so.mats = [m for f, m in keep]
    si.faces = [f for f in si.faces if len(f) <= 4]
    si.mats = si.mats[:len(si.faces)]
    g.add_geo(so, M)
    g.add_geo(si, M)
    g.add_geo(C.disc_geo(M @ Vector((0, 0, 0.0005)), (M.to_3x3() @ Vector((0, 0, 1))), 0.03, "M_Yellow", segs=10))
    BULB = M @ Vector((0, 0, -0.06))
    g.add_geo(C.bm_to_geo(C.prim_sphere(0.028, 10, 8), "M_Cream").transformed(Matrix.Translation(BULB)))
    # switch on the base
    g.add_geo(C.bm_to_geo(C.prim_box(0.02, 0.014, 0.01), "M_Main").transformed(Matrix.Translation((0.045, -0.04, 0.035))))
    root = g.to_object("Lamp")
    C.empty("LightPoint", BULB - axis * 0.0 + axis * 0.035, parent=root, size=0.03)
    C.finish_asset(root, views=[(0.9, -1.0, 0.35), (0.4, -0.6, -0.45)])


# ------------------------------------------------------------------ Sofa
def build_sofa():
    rng = random.Random(10005)
    C.reset_scene()
    g = C.Geo()
    W, D = 1.8, 0.82
    def lump(size, center, mat, cuts=3, rnd=0.45, jit=0.012, rot=(0, 0, 0)):
        bm = C.bm_lumpy_box(size, (0, 0, 0), cuts=cuts, round_amt=rnd, jitter=jit, rng=rng)
        C.bm_xform(bm, center, rot)
        g.add_geo(C.bm_to_geo(bm, mat))
    lump((W - 0.3, D - 0.05, 0.26), (0, 0.0, 0.23), "M_Teal", rnd=0.3)  # base
    lump((W - 0.05, 0.26, 0.5), (0, D / 2 - 0.13, 0.6), "M_Teal", rot=(0.12, 0, 0.0))  # back
    for sx in (-1, 1):
        lump((0.22, D, 0.44), (sx * (W / 2 - 0.11), 0, 0.32), "M_Teal", rot=(0, sx * 0.04, 0))
        lump((0.25, D * 0.98, 0.1), (sx * (W / 2 - 0.11), -0.0, 0.56), "M_Teal", rnd=0.7)  # arm roll
    for k, x in enumerate((-0.5, 0.0, 0.5)):
        lump((0.5, 0.58, 0.14), (x + rng.uniform(-0.01, 0.01), -0.08, 0.42 + rng.uniform(0, 0.02)), "M_Teal",
             rnd=0.6, jit=0.01, rot=(rng.uniform(-0.03, 0.03), rng.uniform(-0.04, 0.04), rng.uniform(-0.03, 0.03)))
        lump((0.48, 0.16, 0.36), (x, 0.2, 0.7), "M_Teal", rnd=0.6, jit=0.01,
             rot=(0.25 + rng.uniform(-0.05, 0.05), rng.uniform(-0.05, 0.05), 0))
    # pillows
    lump((0.32, 0.12, 0.3), (-0.55, 0.06, 0.62), "M_Main", rnd=0.7, jit=0.012, rot=(0.35, 0.2, 0.25))
    lump((0.28, 0.11, 0.26), (0.6, 0.08, 0.6), "M_Yellow", rnd=0.7, jit=0.01, rot=(0.3, -0.3, -0.2))
    # a cream patch sewn on (with marker stitches)
    pc = Vector((0.15, -0.37, 0.26))
    patch = [pc + Vector((-0.06, 0, -0.04)), pc + Vector((0.06, 0, -0.05)), pc + Vector((0.07, 0, 0.04)),
             pc + Vector((-0.05, 0, 0.05))]
    pg = C.Geo().add(patch, [(0, 1, 2, 3)], "M_Cream")
    if (patch[1] - patch[0]).cross(patch[2] - patch[0]).y > 0:
        pg.faces = [tuple(reversed(f)) for f in pg.faces]
    g.add_geo(pg)
    for sx in (-1, 1):
        for sy in (-1, 1):
            g.add_geo(C.bm_to_geo(C.prim_cone(0.03, 0.035, 0.1, segs=6), "M_Kraft").transformed(
                Matrix.Translation((sx * (W / 2 - 0.1), sy * (D / 2 - 0.1), 0.0))))
    root = g.to_object("Sofa")
    C.finish_asset(root, views=[(0.45, -1.0, 0.4), (-0.9, 0.6, 0.25)])


if __name__ == "__main__":
    which = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["table", "chair", "shelf", "lamp", "sofa"]
    fns = {"table": build_table, "chair": build_chair, "shelf": build_shelf, "lamp": build_lamp, "sofa": build_sofa}
    for w in which:
        fns[w]()
