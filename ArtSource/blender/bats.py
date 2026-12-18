"""Bats: Bat_Stick, Bat_Baseball, Bat_Chicken. Origin at the grip, bat extends along +Z.
Doodles/faces are on the -Y side."""
import sys, os, math, random, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
importlib.reload(C)
from mathutils import Vector, Matrix


def smooth_poly(ctrl, n_out):
    """Catmull-Rom resample of a control polyline."""
    P = [Vector(p) for p in ctrl]
    P = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]
    out = []
    segs = len(ctrl) - 1
    for i in range(n_out):
        t = i / (n_out - 1) * segs
        k = min(int(t), segs - 1)
        u = t - k
        p0, p1, p2, p3 = P[k], P[k + 1], P[k + 2], P[k + 3]
        out.append(0.5 * ((2 * p1) + (-p0 + p2) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u +
                          (-p0 + 3 * p1 - 3 * p2 + p3) * u * u * u))
    return out


def tape_band(center, axis, radius, width, matname, tilt, rng):
    axis = Vector(axis).normalized()
    t = axis.orthogonal().normalized()
    ax = (Matrix.Rotation(tilt, 3, t) @ axis).normalized()
    bm = C.prim_cone(radius, radius * rng.uniform(0.98, 1.02), width, segs=10, cap=False)
    g = C.bm_to_geo(bm, matname)
    return g.transformed(C.orient(Vector(center) - ax * width / 2, ax, rng.uniform(0, 6.28)))


def axis_at(pts, z):
    for i in range(len(pts) - 1):
        if pts[i].z <= z <= pts[i + 1].z:
            f = (z - pts[i].z) / (pts[i + 1].z - pts[i].z)
            return pts[i].lerp(pts[i + 1], f), (pts[i + 1] - pts[i]).normalized()
    return pts[-1], (pts[-1] - pts[-2]).normalized()


# ------------------------------------------------------------------ Bat_Stick
def build_stick():
    rng = random.Random(6001)
    C.reset_scene()
    ctrl = [(0, 0, -0.1), (0.004, 0.002, 0.05), (-0.008, 0.0, 0.2), (0.012, -0.006, 0.33), (0.032, 0.0, 0.45),
            (0.036, 0.012, 0.55), (0.052, 0.004, 0.65)]
    pts = smooth_poly(ctrl, 20)
    radii = []
    for i, p in enumerate(pts):
        f = i / (len(pts) - 1)
        radii.append((0.024 - 0.009 * f) * rng.uniform(0.93, 1.07))
    g = C.tube_geo(pts, radii, "M_Cardboard", segs=8)
    # cut ends (lighter wood)
    for p, d, r in ((pts[0], pts[0] - pts[1], radii[0]), (pts[-1], pts[-1] - pts[-2], radii[-1])):
        g.add_geo(C.disc_geo(p + d.normalized() * 0.0015, d, r * 0.92, "M_Kraft", segs=8))
    # twig stubs
    for z, dirv, L in ((0.38, (1, 0.3, 0.9), 0.07), (0.16, (-1, -0.4, 0.7), 0.04)):
        c, ax = axis_at(pts, z)
        d = Vector(dirv).normalized()
        p0 = c + d * 0.005
        p1 = p0 + d * L
        g.add_geo(C.tube_geo([p0, p0.lerp(p1, 0.5) + Vector((0, 0, 0.004)), p1], [0.009, 0.007, 0.005], "M_Cardboard", segs=6))
        g.add_geo(C.disc_geo(p1 + d * 0.001, d, 0.0048, "M_Kraft", segs=6))
    # knots
    for z in (0.27, 0.5, 0.58):
        c, ax = axis_at(pts, z)
        side = ax.orthogonal().normalized()
        side = Matrix.Rotation(rng.uniform(0, 6.28), 3, ax) @ side
        g.add_geo(C.bm_to_geo(C.prim_sphere(0.008, 6, 4), "M_Kraft").transformed(
            Matrix.Translation(c + side * 0.017) @ Matrix.Diagonal((1, 1, 1.6, 1))))
    # grip tape (masking tape bands) + a pink repair tape over a crack
    for k in range(7):
        z = -0.075 + k * 0.024
        c, ax = axis_at(pts, z)
        g.add_geo(tape_band(c, ax, 0.0262, 0.026, "M_Cream", rng.uniform(-0.25, 0.25), rng))
    for z, col in ((0.32, "M_Main"), (0.345, "M_Main"), (0.6, "M_Teal")):
        c, ax = axis_at(pts, z)
        r = 0.0215 if z < 0.5 else 0.018
        g.add_geo(tape_band(c, ax, r, 0.022, col, rng.uniform(-0.35, 0.35), rng))
    # loose tape end
    c, ax = axis_at(pts, 0.07)
    t = ax.orthogonal().normalized()
    g.add_geo(C.double_sided(C.Geo().add([c + t * 0.026 + ax * 0.0, c + t * 0.026 + ax * 0.02,
                                          c + t * 0.05 + ax * 0.012 - Vector((0, 0.01, 0)),
                                          c + t * 0.048 - ax * 0.006], [(0, 1, 2, 3)], "M_Cream")))
    root = g.to_object("Bat_Stick")
    C.finish_asset(root)


# ------------------------------------------------------------------ Bat_Baseball
def build_baseball():
    rng = random.Random(6002)
    C.reset_scene()
    prof = [(0, -0.078), (0.025, -0.077), (0.029, -0.066), (0.024, -0.056), (0.0155, -0.048), (0.015, 0.1),
            (0.017, 0.24), (0.024, 0.37), (0.031, 0.5), (0.035, 0.62), (0.036, 0.69), (0.033, 0.718), (0.024, 0.727),
            (0, 0.729)]
    bm = C.bm_lathe(prof, segs=14, wobble=0.015, rng=rng)
    for v in bm.verts:  # slight bend + dents
        v.co.x += 0.03 * (max(v.co.z, 0) / 0.73) ** 2
    C.bm_jitter(bm, 0.0008, rng)
    g = C.bm_to_geo(bm, "M_Kraft")
    # end grain disc
    g.add_geo(C.disc_geo(Vector((0.03, 0, 0.7295)), (0.05, 0, 1), 0.02, "M_Cardboard", segs=10))

    def axis(z):
        return Vector((0.03 * (max(z, 0) / 0.73) ** 2, 0, z)), Vector((0.06 * max(z, 0) / 0.73 ** 2, 0, 1)).normalized()

    def radius(z):
        for (r0, z0), (r1, z1) in zip(prof, prof[1:]):
            if z0 <= z <= z1 and z1 > z0:
                return r0 + (r1 - r0) * (z - z0) / (z1 - z0)
        return 0.02

    # grip tape: black-ish (ink) tape spiral bands + crooked pink tape patch
    for k in range(8):
        z = -0.04 + k * 0.022
        c, ax = axis(z)
        g.add_geo(tape_band(c, ax, radius(z) + 0.0025, 0.024, "M_Ink", rng.uniform(-0.3, 0.3), rng))
    for z in (0.3, 0.318):
        c, ax = axis(z)
        g.add_geo(tape_band(c, ax, radius(z) + 0.0022, 0.02, "M_Main", rng.uniform(-0.45, 0.45), rng))
    # marker doodles on the barrel (-Y side): smiley + zigzag + little star
    def on_barrel(z, ang, lift=0.0012):
        c, ax = axis(z)
        r = radius(z) * 1.0 + lift
        return c + Vector((math.sin(ang) * r, -math.cos(ang) * r, 0))
    smile_c = 0.6
    ring = [on_barrel(smile_c + 0.022 * math.cos(a), 0.62 * math.sin(a)) for a in [i * math.pi / 6 for i in range(13)]]
    g.add_geo(C.tube_geo(ring, 0.0018, "M_Ink", segs=4))
    g.add_geo(C.tube_geo([on_barrel(smile_c - 0.008 + 0.009 * math.cos(a), 0.3 * math.sin(a) * 0.9)
                          for a in [math.pi / 2 + i * math.pi / 6 for i in range(7)]], 0.0016, "M_Ink", segs=4))
    for s in (-1, 1):
        g.add_geo(C.disc_geo(on_barrel(smile_c + 0.008, s * 0.2, 0.0018), on_barrel(smile_c + 0.008, s * 0.2) -
                             axis(smile_c + 0.008)[0], 0.0035, "M_Ink", segs=5))
    zig = [on_barrel(0.42 + 0.02 * k, (0.25 if k % 2 else -0.25)) for k in range(7)]
    g.add_geo(C.tube_geo(zig, 0.0016, "M_Ink", segs=4))
    star = []
    for k in range(11):
        a = math.pi / 2 + k * 2 * math.pi / 10
        rr = 0.018 if k % 2 == 0 else 0.008
        star.append(on_barrel(0.5 + rr * math.sin(a), (rr * math.cos(a)) / 0.031 + 0.9))
    g.add_geo(C.tube_geo(star, 0.0015, "M_Main", segs=4))
    root = g.to_object("Bat_Baseball")
    C.finish_asset(root)


# ------------------------------------------------------------------ Bat_Chicken
def build_chicken():
    rng = random.Random(6003)
    C.reset_scene()
    g = C.Geo()
    body = C.bm_ellipsoid(Vector((0, 0, 0.26)), (0.062, 0.052, 0.125), segs=12, rings=10)
    C.bm_jitter(body, 0.003, rng)
    g.add_geo(C.bm_to_geo(body, "M_Yellow"))
    neck = [Vector((0, 0, 0.36)), Vector((0.006, 0.0, 0.43)), Vector((0.016, -0.004, 0.49)), Vector((0.02, -0.006, 0.52))]
    g.add_geo(C.tube_geo(neck, [0.028, 0.02, 0.019, 0.02], "M_Yellow", segs=8))
    HC = Vector((0.02, -0.008, 0.548))
    head = C.bm_ellipsoid(HC, (0.032, 0.036, 0.038), segs=10, rings=8)
    g.add_geo(C.bm_to_geo(head, "M_Yellow"))
    # beak (open, two cones) pointing -Y
    for s in (1, -1):
        bk = C.bm_to_geo(C.prim_cone(0.014, 0.001, 0.04, segs=6), "M_Kraft")
        g.add_geo(bk, C.orient(HC + Vector((0, -0.028, 0.004 * s)), Vector((0, -1, 0.35 * s))))
    # comb + wattle
    for k, (dx, dz, r) in enumerate(((-0.018, 0.035, 0.012), (0.0, 0.04, 0.014), (0.018, 0.034, 0.012))):
        g.add_geo(C.bm_to_geo(C.prim_sphere(r, 6, 5), "M_Main").transformed(Matrix.Translation(HC + Vector((dx, 0.002, dz)))))
    g.add_geo(C.bm_to_geo(C.prim_sphere(0.011, 6, 5), "M_Main").transformed(
        Matrix.Translation(HC + Vector((0, -0.03, -0.034))) @ Matrix.Diagonal((0.8, 0.8, 1.5, 1))))
    # X eyes on both sides
    for s in (-1, 1):
        n = Vector((s, -0.5, 0.15)).normalized()
        c = HC + Vector((s * 0.028, -0.018, 0.008)) + n * 0.003
        t, b, _ = C.frame(n)
        for d in (t + b, t - b):
            d = d.normalized() * 0.008
            g.add_geo(C.tube_geo([c - d, c + d], 0.0018, "M_Ink", segs=4))
    # floppy wings
    for s in (-1, 1):
        w = C.bm_ellipsoid(Vector((s * 0.058, 0.0, 0.27)), (0.012, 0.04, 0.07), rot=(0.3, s * 0.25, 0), segs=8, rings=6)
        g.add_geo(C.bm_to_geo(w, "M_Yellow"))
    # tail nub
    g.add_geo(C.bm_to_geo(C.prim_cone(0.03, 0.006, 0.05, segs=6), "M_Yellow"),
              C.orient(Vector((0, 0.04, 0.17)), Vector((0, 1, -0.6))))
    # legs (held at the grip) + three-toed feet
    for s in (-1, 1):
        top = Vector((s * 0.022, 0.0, 0.15))
        bot = Vector((s * 0.01, -0.002, -0.035))
        g.add_geo(C.tube_geo([top, (top + bot) * 0.5 + Vector((s * 0.004, 0, 0)), bot], [0.009, 0.0075, 0.007],
                             "M_Kraft", segs=6))
        for k, ang in enumerate((-0.5, 0.0, 0.5)):
            d = Vector((math.sin(ang) * 0.6 + s * 0.15, -math.cos(ang), -1.4)).normalized()
            g.add_geo(C.tube_geo([bot, bot + d * 0.035], [0.006, 0.003], "M_Kraft", segs=5))
    root = g.to_object("Bat_Chicken")
    C.finish_asset(root, views=[(0.6, -1.0, 0.2), (1.0, 0.4, 0.2)])


if __name__ == "__main__":
    which = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["stick", "baseball", "chicken"]
    for w in which:
        {"stick": build_stick, "baseball": build_baseball, "chicken": build_chicken}[w]()
