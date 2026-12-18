"""Candies (5-7 cm): Candy_Wrapped, Candy_Lollipop, Candy_Round, Candy_Stick. Origin at centre."""
import sys, os, math, random, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
importlib.reload(C)
from mathutils import Vector, Matrix


def helix(r, z0, z1, turns, phase=0.0, n=40, x_axis=False):
    pts = []
    for i in range(n + 1):
        f = i / n
        a = phase + f * turns * 2 * math.pi
        p = Vector((math.cos(a) * r, math.sin(a) * r, z0 + (z1 - z0) * f))
        if x_axis:
            p = Vector((p.z, p.x, p.y))
        pts.append(p)
    return pts


def build_wrapped():
    rng = random.Random(8001)
    C.reset_scene()
    g = C.Geo()
    body = C.bm_ellipsoid(Vector(), (0.019, 0.015, 0.014), segs=12, rings=8)
    g.add_geo(C.bm_to_geo(body, "M_Main"))
    # wrapper stripes
    for k in range(3):
        pts = []
        for i in range(13):
            f = i / 12
            x = -0.015 + 0.03 * f
            a = k * 2.1 + f * 0.6 * 2 * math.pi
            sc = math.sqrt(max(0.0, 1 - (x / 0.019) ** 2))
            pts.append(Vector((x, 0.0153 * sc * math.cos(a), 0.0143 * sc * math.sin(a))))
        g.add_geo(C.tube_geo(pts, 0.0013, "M_Cream", segs=4))
    # twisted ends with pleated frills
    for s in (-1, 1):
        twist = C.bm_to_geo(C.prim_cone(0.006, 0.0035, 0.008, segs=6), "M_Main")
        g.add_geo(twist, C.orient(Vector((s * 0.017, 0, 0)), Vector((s, 0, 0))))
        n = 14
        verts = [Vector((s * 0.025, 0, 0))]
        for k in range(n):
            a = 2 * math.pi * k / n
            rr = 0.012 if k % 2 == 0 else 0.0065
            verts.append(Vector((s * (0.034 + rng.uniform(-0.002, 0.002)), math.cos(a) * rr, math.sin(a) * rr)))
        faces = [(0, 1 + k, 1 + (k + 1) % n) for k in range(n)]
        frill = C.Geo().add(verts, faces, "M_Main")
        g.add_geo(C.double_sided(frill))
    ob = g.to_object("Candy_Wrapped", origin="center")
    C.finish_asset(ob, views=[(0.3, -1.0, 0.5), (1.0, 0.2, 0.3)], res=360)


def build_lollipop():
    rng = random.Random(8002)
    C.reset_scene()
    g = C.Geo()
    D = Vector((0, 0, 0.012))
    disc = C.bm_lathe([(0, 0.005), (0.02, 0.005), (0.0235, 0.002), (0.0235, -0.002), (0.02, -0.005), (0, -0.005)],
                      segs=16, wobble=0.02, rng=rng)
    C.bm_apply(disc, Matrix.Translation(D) @ Matrix.Rotation(math.pi / 2, 4, "X"))
    g.add_geo(C.bm_to_geo(disc, "M_Cream"))
    for sy in (-1, 1):
        sp = []
        for i in range(30):
            f = i / 29
            a = f * 3.2 * math.pi * 2
            r = 0.002 + 0.019 * f
            sp.append(D + Vector((math.cos(a) * r, sy * 0.0055, math.sin(a) * r)))
        g.add_geo(C.tube_geo(sp, 0.0022, "M_Main", segs=4))
    g.add_geo(C.tube_geo([D + Vector((0, 0, -0.018)), D + Vector((0.002, 0, -0.05))], 0.0024, "M_Cream", segs=6))
    ob = g.to_object("Candy_Lollipop", origin="center")
    C.finish_asset(ob, views=[(0.3, -1.0, 0.3), (1.0, 0.2, 0.3)], res=360)


def build_round():
    rng = random.Random(8003)
    C.reset_scene()
    g = C.Geo()
    b = C.prim_sphere(0.025, 14, 10)
    C.bm_jitter(b, 0.0006, rng)
    g.add_geo(C.bm_to_geo(b, "M_Teal"))
    # paper-dot speckles + a cream "highlight" blob
    for k in range(9):
        d = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))).normalized()
        g.add_geo(C.disc_geo(d * 0.0252, d, 0.003, rng.choice(["M_Yellow", "M_Main", "M_Cream"]), segs=5))
    d = Vector((-0.4, -0.6, 0.7)).normalized()
    g.add_geo(C.disc_geo(d * 0.0253, d, 0.006, "M_Cream", segs=7))
    ob = g.to_object("Candy_Round", origin="center")
    C.finish_asset(ob, views=[(0.3, -1.0, 0.3), (-1.0, 0.4, -0.2)], res=360)


def build_stick():
    rng = random.Random(8004)
    C.reset_scene()
    g = C.Geo()
    body = C.bm_lathe([(0, 0.032), (0.0055, 0.031), (0.007, 0.027), (0.007, -0.027), (0.0055, -0.031), (0, -0.032)],
                      segs=10)
    C.bm_apply(body, Matrix.Rotation(math.radians(3), 4, "Y"))
    g.add_geo(C.bm_to_geo(body, "M_Cream"))
    for k, col in enumerate(("M_Main", "M_Main", "M_Teal")):
        pts = helix(0.0071, -0.026, 0.026, 2.2, phase=k * 2.1, n=24)
        pts = [Matrix.Rotation(math.radians(3), 3, "Y") @ p for p in pts]
        g.add_geo(C.tube_geo(pts, 0.0017, col, segs=4))
    ob = g.to_object("Candy_Stick", origin="center")
    C.finish_asset(ob, views=[(0.3, -1.0, 0.3), (1.0, 0.2, 0.3)], res=360)


if __name__ == "__main__":
    which = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["wrapped", "lollipop", "round", "stick"]
    for f in [{"wrapped": build_wrapped, "lollipop": build_lollipop, "round": build_round, "stick": build_stick}[w] for w in which]:
        f()
