"""Decor: Card, Garland, Balloon, BalloonDeflated, PictureFrame, GiftBox, PartyHorn, CandyBag, PartyHat.
Front faces Blender -Y. Origins: see each builder (mostly bottom centre)."""
import sys, os, math, random, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
importlib.reload(C)
import bmesh
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree


def flat_poly(points, normal, mat):
    g = C.Geo().add(points, [tuple(range(len(points)))], mat)
    v = g.verts
    if (v[1] - v[0]).cross(v[2] - v[0]).dot(Vector(normal)) < 0:
        g.faces = [tuple(reversed(f)) for f in g.faces]
    return g


def fan_poly(center, points, normal, mat):
    pts = [Vector(center)] + [Vector(p) for p in points]
    n = len(points)
    g = C.Geo().add(pts, [(0, 1 + k, 1 + (k + 1) % n) for k in range(n)], mat)
    for i, f in enumerate(g.faces):
        a, b, c = (g.verts[j] for j in f)
        if (b - a).cross(c - a).dot(Vector(normal)) < 0:
            g.faces[i] = tuple(reversed(f))
    return g


def heart_pts(cx, cz, s, n=16):
    out = []
    for k in range(n):
        t = 2 * math.pi * k / n
        x = 16 * math.sin(t) ** 3
        z = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
        out.append((cx + x * s, cz + z * s))
    return out


def star_pts(cx, cz, r1, r2, n=5, rot=0.0):
    return [(cx + math.cos(math.pi / 2 + rot + k * math.pi / n) * (r1 if k % 2 == 0 else r2),
             cz + math.sin(math.pi / 2 + rot + k * math.pi / n) * (r1 if k % 2 == 0 else r2)) for k in range(2 * n)]


# ------------------------------------------------------------------ Card
def build_card():
    """Tent card. Origin bottom centre. Front panel faces -Y (flat, clear, for the Unity text)."""
    rng = random.Random(11001)
    C.reset_scene()
    g = C.Geo()
    W, L, spread = 0.2, 0.145, 0.05
    apex_z = math.sqrt(L * L - spread * spread)
    T = 0.0025
    for side in (-1, 1):
        b0 = Vector((-W / 2, side * spread, 0.0))
        b1 = Vector((W / 2, side * spread, 0.0))
        a1 = Vector((W / 2 + rng.uniform(-0.002, 0.002), 0, apex_z))
        a0 = Vector((-W / 2 + rng.uniform(-0.002, 0.002), 0, apex_z))
        n = (b1 - b0).cross(a0 - b0).normalized()
        if n.y * side < 0:
            n = -n

        def onp(u, v, lift=T / 2 + 0.0006):
            return b0.lerp(b1, u).lerp(a0.lerp(a1, u), v) + n * lift

        # panel slab
        g.add_geo(C.slab_geo([b0, b1, a1, a0], n, T, "M_Cream"))
        if side > 0:
            # doodles on the back panel only
            for (cx, cz, mat) in ((0.25, 0.45, "M_Main"), (0.72, 0.62, "M_Teal")):
                hp = heart_pts(cx, cz, 0.012)
                g.add_geo(fan_poly(onp(cx, cz), [onp(u, v) for u, v in hp], n, mat))
            sp = star_pts(0.5, 0.25, 0.09, 0.04, rot=0.2)
            g.add_geo(fan_poly(onp(0.5, 0.25), [onp(u, v) for u, v in sp], n, "M_Yellow"))
        else:
            # thin wobbly marker border on the front, far from the centre
            ring = [(0.05, 0.08), (0.95, 0.07), (0.955, 0.92), (0.04, 0.93), (0.05, 0.08)]
            for (u0, v0), (u1, v1) in zip(ring, ring[1:]):
                p0, p1 = onp(u0, v0), onp(u1, v1)
                sv = n.cross(p1 - p0).normalized() * 0.0015
                g.add_geo(flat_poly([p0 - sv, p1 - sv, p1 + sv, p0 + sv], n, "M_Main"))
    root = g.to_object("Card")
    C.finish_asset(root, views=[(0.35, -1.0, 0.35), (-0.5, 1.0, 0.4)], res=420)


# ------------------------------------------------------------------ Garland
def build_garland():
    """3 m bunting. Origin at the left end, runs along +X, flags hang down, face -Y."""
    rng = random.Random(11002)
    C.reset_scene()
    g = C.Geo()
    L = 3.0
    end_z = 0.03

    def string_at(x):
        f = x / L
        return Vector((x, 0.0, end_z * f - 0.16 * 4 * f * (1 - f)))

    g.add_geo(C.tube_geo([string_at(L * k / 40) for k in range(41)], 0.003, "M_Cream", segs=4))
    cols = ["M_Main", "M_Yellow", "M_Teal", "M_Main", "M_Cream", "M_Yellow", "M_Main", "M_Teal"]
    x = 0.12
    k = 0
    while x < L - 0.14:
        w = rng.uniform(0.11, 0.15)
        h = rng.uniform(0.13, 0.18)
        p0 = string_at(x - w / 2)
        p1 = string_at(x + w / 2)
        mid = (p0 + p1) / 2
        tip = mid + Vector((rng.uniform(-0.02, 0.02), rng.uniform(-0.015, 0.015), -h))
        col = cols[k % len(cols)]
        flag = C.Geo().add([p0 + Vector((0, 0.002, 0)), p1 + Vector((0, 0.002, 0)), tip], [(0, 2, 1)], col)
        g.add_geo(C.double_sided(flag))
        fold = [p0 + Vector((0, -0.004, 0.004)), p1 + Vector((0, -0.004, 0.004)),
                p1 + Vector((0, -0.006, -0.012)), p0 + Vector((0, -0.006, -0.012))]
        g.add_geo(C.double_sided(C.Geo().add(fold, [(0, 3, 2, 1)], col)))
        if k % 3 == 1:
            c = mid + (tip - mid) * 0.4 + Vector((0, -0.004, 0))
            g.add_geo(C.double_sided(C.disc_geo(c, (0, -1, 0), 0.015, "M_Cream" if col != "M_Cream" else "M_Main", segs=7)))
        x += w + rng.uniform(0.04, 0.09)
        k += 1
    root = g.to_object("Garland")
    C.finish_asset(root, views=[(0.0, -1.0, 0.15), (0.5, -1.0, 0.6)], res=600)


# ------------------------------------------------------------------ Balloon
def balloon_body_bm(rng, scale=1.0):
    prof = [(0, 0.0), (0.018, 0.008), (0.06, 0.035), (0.11, 0.09), (0.135, 0.16), (0.132, 0.225), (0.105, 0.28),
            (0.055, 0.308), (0, 0.315)]
    prof = [(r * scale, z * scale) for r, z in prof]
    return C.bm_lathe(prof, segs=16, wobble=0.01, rng=rng)


def build_balloon():
    """Root empty Balloon at the string's bottom end; BalloonBody (origin at its centre) + String (origin at knot)."""
    rng = random.Random(11003)
    C.reset_scene()
    KNOT = Vector((0.0, 0.0, 0.58))
    root = C.empty("Balloon", (0, 0, 0), size=0.1)
    body = C.Geo()
    bm = balloon_body_bm(rng)
    C.bm_apply(bm, Matrix.Translation(KNOT + Vector((0, 0, 0.012))) @ Matrix.Rotation(0.06, 4, "Y"))
    body.add_geo(C.bm_to_geo(bm, "M_Main"))
    bvh = BVHTree.FromBMesh(bm)
    body.add_geo(C.bm_to_geo(C.prim_cone(0.006, 0.014, 0.016, segs=8), "M_Main").transformed(
        Matrix.Translation(KNOT - Vector((0, 0, 0.004)))))
    body.add_geo(C.bm_to_geo(C.prim_sphere(0.009, 6, 4), "M_Main").transformed(Matrix.Translation(KNOT)))
    BC = KNOT + Vector((0, 0, 0.17))
    body.to_object("BalloonBody", parent=root, origin=BC)
    s = []
    n = 70
    for k in range(n + 1):
        f = k / n
        z = (KNOT.z - 0.008) * (1 - f)
        r = 0.018 * (1 - f) ** 1.5 + 0.003
        a = f * 9 * 2 * math.pi
        s.append(Vector((math.cos(a) * r + 0.02 * math.sin(f * 3), math.sin(a) * r, z)))
    C.twine(s, 0.0018, "M_Cream").to_object("String", parent=root, origin=KNOT)
    C.finish_asset(root, views=[(0.4, -1.0, 0.2), (-0.8, 0.6, 0.1)], res=420)


def build_balloon_deflated():
    """Sad half-deflated balloon lying on the floor. Origin bottom centre-ish (floor)."""
    rng = random.Random(11004)
    C.reset_scene()
    bm = balloon_body_bm(rng, 0.95)
    for v in bm.verts:
        z = v.co.z
        f = z / 0.3
        v.co.x *= 0.85 + 0.25 * f
        v.co.y *= 0.85 + 0.25 * f
        v.co.z = z * 0.75
        v.co += Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))) * 0.0035
    C.bm_apply(bm, Matrix.Rotation(math.radians(-80), 4, "Y"))
    zmin0 = min(v.co.z for v in bm.verts)
    for v in bm.verts:  # flatten: it sags onto the floor, with a few wrinkles
        h = v.co.z - zmin0
        v.co.z = zmin0 + h * 0.42 + 0.008 * math.sin(v.co.x * 55 + v.co.y * 30) * min(1.0, h / 0.1)
    zmin = min(v.co.z for v in bm.verts)
    for v in bm.verts:
        if v.co.z < zmin + 0.03:
            v.co.z = zmin + 0.03 - (zmin + 0.03 - v.co.z) * 0.15
    zmin = min(v.co.z for v in bm.verts)
    xs = [v.co.x for v in bm.verts]
    C.bm_apply(bm, Matrix.Translation((-(min(xs) + max(xs)) / 2 + 0.05, 0, -zmin)))
    g = C.bm_to_geo(bm, "M_Yellow")
    knot = min(bm.verts, key=lambda v: v.co.x).co.copy()
    g.add_geo(C.bm_to_geo(C.prim_sphere(0.009, 6, 4), "M_Yellow").transformed(Matrix.Translation(knot + Vector((-0.004, 0, 0)))))
    g.add_geo(C.twine([knot + Vector((-0.01, 0, 0)), Vector((knot.x - 0.06, 0.03, 0.004)), Vector((knot.x - 0.12, -0.01, 0.003)),
                       Vector((knot.x - 0.17, 0.04, 0.003)), Vector((knot.x - 0.22, 0.02, 0.003))], 0.0018, "M_Cream"))
    bvh = BVHTree.FromBMesh(bm)
    lo = Vector((min(xs), 0, 0))
    xs2 = [v.co.x for v in bm.verts]
    cx = (min(xs2) + max(xs2)) / 2 + 0.03
    zt = max(v.co.z for v in bm.verts)
    face = C.Geo()
    for ex in (-0.035, 0.035):
        pts = [Vector((cx + ex + 0.012 * math.cos(a), 0, zt * 0.62 + 0.006 * math.sin(a))) for a in (0.3, 1.2, 2.0, 2.8)]
        face.add_geo(C.surface_curve(bvh, pts, (0, -1, 0), 0.002, 0.0022))
    mouth = [Vector((cx + 0.025 * math.cos(a), 0, zt * 0.32 + 0.012 * math.sin(a))) for a in [math.pi * k / 6 for k in range(7)]]
    face.add_geo(C.surface_curve(bvh, mouth, (0, -1, 0), 0.002, 0.0024))
    g.add_geo(face)
    root = g.to_object("BalloonDeflated")
    C.finish_asset(root, views=[(0.3, -1.0, 0.4), (-0.6, 1.0, 0.4)], res=420)


# ------------------------------------------------------------------ PictureFrame
def build_picture_frame():
    """Wall frame 0.4 x 0.5. Origin at the centre of the back (wall side), front faces -Y.
    Child Portrait = paper + naive marker drawing."""
    rng = random.Random(11005)
    C.reset_scene()
    g = C.Geo()
    W, H, B, D = 0.4, 0.5, 0.05, 0.03
    boards = [((0, -D / 2, H / 2 - B / 2), (W + 0.008, D, B), 0.01), ((0, -D / 2, -H / 2 + B / 2), (W, D, B), -0.012),
              ((-W / 2 + B / 2, -D / 2, 0), (B, D, H - 2 * B + 0.004), 0.008),
              ((W / 2 - B / 2, -D / 2, 0), (B, D, H - 2 * B), -0.006)]
    for c, s, rot in boards:
        bm = C.bm_lumpy_box(s, (0, 0, 0), cuts=1, round_amt=0.05, jitter=0.0012, rng=rng)
        C.bm_xform(bm, c, (0, rot, 0))
        g.add_geo(C.bm_to_geo(bm, "M_Yellow"))
    bm = C.prim_box(W - 0.04, 0.006, H - 0.04)
    C.bm_xform(bm, (0, -0.006, 0))
    g.add_geo(C.bm_to_geo(bm, "M_Kraft"))
    root = g.to_object("PictureFrame")

    YP = -0.0095
    PZ = Vector((0, YP, 0.0))
    p = C.Geo()

    def at(x, z, lay=0):
        return Vector((x, YP - 0.0008 * lay, z))

    paper = [at(-W / 2 + B - 0.004, -H / 2 + B - 0.004), at(W / 2 - B + 0.004, -H / 2 + B - 0.004),
             at(W / 2 - B + 0.004, H / 2 - B + 0.004), at(-W / 2 + B - 0.004, H / 2 - B + 0.004)]
    p.add_geo(flat_poly(paper, (0, -1, 0), "M_Cream"))

    def blob(cx, cz, rx, rz, mat, lay, n=14, wob=0.06):
        pts = [at(cx + math.cos(2 * math.pi * k / n) * rx * (1 + rng.uniform(-wob, wob)),
                  cz + math.sin(2 * math.pi * k / n) * rz * (1 + rng.uniform(-wob, wob)), lay) for k in range(n)]
        return fan_poly(at(cx, cz, lay), pts, (0, -1, 0), mat), pts

    def line(pts2d, width, mat, lay):
        g2 = C.Geo()
        pts = [at(x, z, lay) for x, z in pts2d]
        for a, b in zip(pts, pts[1:]):
            d = b - a
            if d.length < 1e-6:
                continue
            sv = Vector((0, -1, 0)).cross(d).normalized() * width / 2
            g2.add_geo(flat_poly([a - sv, b - sv, b + sv, a + sv], (0, -1, 0), mat))
        return g2

    sg, _ = blob(0.105, 0.155, 0.03, 0.03, "M_Yellow", 1)
    p.add_geo(sg)
    for k in range(8):
        a = 2 * math.pi * k / 8 + 0.2
        p.add_geo(line([(0.105 + math.cos(a) * 0.038, 0.155 + math.sin(a) * 0.038),
                        (0.105 + math.cos(a) * 0.055, 0.155 + math.sin(a) * 0.055)], 0.004, "M_Yellow", 1))
    p.add_geo(fan_poly(at(0, -0.135, 1), [at(-0.085, -0.19, 1), at(0.09, -0.19, 1), at(0.05, -0.065, 1),
                                          at(-0.045, -0.068, 1)], (0, -1, 0), "M_Teal"))
    p.add_geo(line([(-0.045, -0.08), (-0.1, -0.03), (-0.12, 0.01)], 0.005, "M_Ink", 2))
    p.add_geo(line([(0.05, -0.08), (0.1, -0.12), (0.125, -0.1)], 0.005, "M_Ink", 2))
    hg, hpts = blob(0.0, 0.02, 0.07, 0.08, "M_Kraft", 1, n=16)
    p.add_geo(hg)
    p.add_geo(line([(v.x, v.z) for v in hpts] + [(hpts[0].x, hpts[0].z)], 0.004, "M_Ink", 2))
    hair = [(-0.075 + 0.015 * k, 0.085 + (0.025 if k % 2 else 0.0) + rng.uniform(-0.005, 0.005)) for k in range(11)]
    p.add_geo(line(hair, 0.005, "M_Cardboard", 2))
    for ex in (-0.025, 0.027):
        eg, _ = blob(ex, 0.035, 0.008, 0.011, "M_Ink", 3, n=8)
        p.add_geo(eg)
        cg, _ = blob(ex * 1.7, 0.0, 0.012, 0.009, "M_Main", 3, n=8)
        p.add_geo(cg)
    smile = [(math.cos(a) * 0.035, -0.005 - math.sin(a) * 0.028) for a in [math.pi * (0.1 + 0.8 * k / 8) for k in range(9)]]
    p.add_geo(line(smile, 0.005, "M_Ink", 3))
    hp = heart_pts(0.0, -0.125, 0.0012)
    p.add_geo(fan_poly(at(0, -0.125, 2), [at(x, z, 2) for x, z in hp], (0, -1, 0), "M_Main"))
    p.to_object("Portrait", parent=root, origin=PZ)
    C.finish_asset(root, views=[(0.0, -1.0, 0.05), (0.6, -1.0, 0.3)], res=440)


# ------------------------------------------------------------------ GiftBox
def build_giftbox():
    """Wrapped present with a lopsided bow. Origin bottom centre.
    The lid, its ribbon and the bow are a separate child "Lid": the box opens in the game."""
    rng = random.Random(11006)
    C.reset_scene()
    g = C.Geo()
    S, H = 0.24, 0.19
    box = C.bm_lumpy_box((S, S * 0.95, H - 0.03), (0, 0, (H - 0.03) / 2), cuts=2, round_amt=0.06, jitter=0.002, rng=rng)
    g.add_geo(C.bm_to_geo(box, "M_Teal"))
    lid = C.bm_lumpy_box((S + 0.014, S * 0.95 + 0.014, 0.045), (0, 0, 0), cuts=2, round_amt=0.08, jitter=0.002, rng=rng)
    C.bm_xform(lid, (0.004, 0, H - 0.024), (0.0, 0.03, 0.03))
    top_g = C.Geo()                          # всё, что снимается вместе с крышкой
    top_g.add_geo(C.bm_to_geo(lid, "M_Teal"))
    rim = H - 0.024 - 0.0225                 # нижний край крышки
    # тёмное дно видно, когда крышка снята
    q = S * 0.5 - 0.02
    g.add_geo(flat_poly([Vector((-q, -q, H - 0.028)), Vector((q, -q, H - 0.028)), Vector((q, q, H - 0.028)), Vector((-q, q, H - 0.028))],
                        (0, 0, 1), "M_Ink"))
    both = C.Geo()
    both.add_geo(g)
    both.add_geo(top_g)
    bvh_bm = C.geo_to_bm(both)
    bvh = BVHTree.FromBMesh(bvh_bm)
    C_ = Vector((0, 0, H / 2))
    for k in range(30):
        d = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-0.6, 1)))
        hit, n = C.surface_hit(bvh, C_, d)
        if hit is None or n.z < -0.5 or abs(hit.x) < 0.03 or abs(hit.y) < 0.03:
            continue
        (top_g if hit.z > rim else g).add_geo(C.disc_geo(hit + n * 0.0015, n, rng.uniform(0.01, 0.015), "M_Cream", segs=6))
    # ribbon cross: rays cast from the box centre sweep across the lid and down each side
    for (ax_x, ax_y) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        path = []
        for k in range(13):
            ang = (math.pi / 2) * (k / 12)  # 0 = straight up, pi/2 = sideways
            d = Vector((ax_x * math.sin(ang), ax_y * math.sin(ang), math.cos(ang)))
            hit, n = C.surface_hit(bvh, Vector((0, 0, H * 0.55)), d)
            if hit is not None:
                path.append((hit + n * 0.003, n))
        for z in (H * 0.4, H * 0.15, 0.01):
            hit, n = C.surface_hit(bvh, Vector((0, 0, z)), (ax_x, ax_y, 0))
            if hit is not None:
                path.append((hit + n * 0.003, n))
        for (a, na), (b, nb) in zip(path, path[1:]):
            d = b - a
            if d.length < 1e-5:
                continue
            n = (na + nb).normalized()
            sv = n.cross(d).normalized() * 0.015
            (top_g if min(a.z, b.z) > rim else g).add_geo(flat_poly([a - sv, b - sv, b + sv, a + sv], n, "M_Yellow"))
    hit, n = C.surface_hit(bvh, Vector((0, 0, H * 0.55)), (0, 0, 1))
    top = hit + Vector((0, 0, 0.004))
    for s, size, tilt in ((-1, 0.075, 0.5), (1, 0.05, -0.3)):
        loop = []
        for k in range(13):
            a = 2 * math.pi * k / 12
            loop.append(top + Vector((s * (size * 0.5 + math.cos(a + math.pi) * -size * 0.5),
                                      math.sin(tilt) * 0.03 * math.sin(a),
                                      0.012 + math.sin(a) * size * 0.32 + size * 0.3)))
        top_g.add_geo(C.tube_geo(loop, [0.011 * (1 + 0.25 * math.sin(k)) for k in range(13)], "M_Main", segs=6))
    top_g.add_geo(C.bm_to_geo(C.prim_sphere(0.018, 8, 6), "M_Main").transformed(Matrix.Translation(top + Vector((0, 0, 0.014)))))
    for s in (-1, 1):
        tail = [top + Vector((0, 0, 0.01)), top + Vector((s * 0.03, -0.04, 0.0)), top + Vector((s * 0.05, -0.1, -0.008))]
        top_g.add_geo(C.tube_geo(tail, [0.009, 0.008, 0.007], "M_Main", segs=5))
    root = g.to_object("GiftBox")
    C.mesh_root("Lid", top_g, parent=root, origin=Vector((0.004, 0, H - 0.024)))
    C.finish_asset(root, views=[(0.45, -1.0, 0.6), (-0.9, 0.6, 0.3)], res=420)


# ------------------------------------------------------------------ PartyHorn
def build_party_horn():
    """Cone party horn ~0.25 m. Origin at the mouthpiece, horn extends along -Y (front)."""
    rng = random.Random(11007)
    C.reset_scene()
    g = C.Geo()
    ax = Vector((0, -1, 0))
    L = 0.24
    g.add_geo(C.bm_to_geo(C.prim_cone(0.009, 0.008, 0.026, segs=10), "M_Cream"), C.orient(Vector((0, 0.012, 0)), ax))
    n = 6
    start = Vector((0, -0.012, 0))
    for k in range(n):
        f0, f1 = k / n, (k + 1) / n
        r0 = 0.008 + 0.037 * f0 ** 1.6
        r1 = 0.008 + 0.037 * f1 ** 1.6
        seg = C.prim_cone(r0, r1, L / n, segs=12, cap=False)
        g.add_geo(C.bm_to_geo(seg, "M_Main" if k % 2 == 0 else "M_Yellow"), C.orient(start + ax * L * f0, ax))
        inner = C.bm_to_geo(C.prim_cone(r0 * 0.94, r1 * 0.94, L / n, segs=12, cap=False), "M_Cream")
        inner.faces = [tuple(reversed(f)) for f in inner.faces]
        g.add_geo(inner, C.orient(start + ax * L * f0, ax))
    bell = start + ax * L
    for k in range(20):
        a = 2 * math.pi * k / 20 + rng.uniform(-0.08, 0.08)
        rad = Vector((math.cos(a), 0, math.sin(a)))
        p = bell + rad * 0.044
        d = (ax * 0.6 + rad * 0.8).normalized()
        nrm = (rad - d * rad.dot(d)).normalized()
        g.add_geo(C.double_sided(C.strip_geo(p, nrm, d, 0.014, rng.uniform(0.025, 0.04),
                                             "M_Teal" if k % 2 else "M_Cream", rng, curl=0.2)))
    root = g.to_object("PartyHorn")
    C.finish_asset(root, views=[(0.7, -1.0, 0.4), (-1.0, 0.3, 0.3)], res=420)


# ------------------------------------------------------------------ CandyBag
def build_candy_bag():
    """Kraft paper bag overflowing with candy. Origin bottom centre."""
    rng = random.Random(11008)
    C.reset_scene()
    W, Dp, H = 0.16, 0.1, 0.2
    bm = C.bm_lumpy_box((W, Dp, H), (0, 0, H / 2), cuts=3, round_amt=0.04, jitter=0.003, rng=rng)
    top = [f for f in bm.faces if f.calc_center_median().z > H - 0.004 and f.normal.z > 0.7]
    bmesh.ops.delete(bm, geom=top, context="FACES")
    for v in bm.verts:
        if v.co.z > H - 0.03:
            v.co.x *= 1.06
            v.co.y *= 1.1
            v.co.z += rng.uniform(-0.012, 0.012)
    for f in bm.faces:
        f.material_index = 0
    bm.normal_update()
    bvh = BVHTree.FromBMesh(bm)
    C.shellify(bm, 0.003, 1)
    bm.verts.index_update()
    g = C.Geo()
    g.verts = [v.co.copy() for v in bm.verts]
    for f in bm.faces:
        g.faces.append(tuple(v.index for v in f.verts))
        g.mats.append("M_Kraft" if f.material_index == 0 else "M_Cardboard")
    bm.free()
    smile = [Vector((0.03 * math.cos(a), 0, 0.09 - 0.022 * math.sin(a))) for a in [math.pi * (0.15 + 0.7 * k / 6) for k in range(7)]]
    g.add_geo(C.surface_curve(bvh, smile, (0, -1, 0), 0.0016, 0.0022))
    for ex in (-0.02, 0.02):
        hit, n = C.surface_hit(bvh, Vector((ex, 0, 0.115)), (0, -1, 0))
        g.add_geo(C.disc_geo(hit + n * 0.0016, n, 0.005, "M_Ink", segs=6))
    hit, n = C.surface_hit(bvh, Vector((0.05, 0, 0.17)), (0, -1, 0))
    g.add_geo(flat_poly([hit + Vector((-0.02, -0.002, -0.006)), hit + Vector((0.03, -0.002, 0.004)),
                         hit + Vector((0.028, -0.002, 0.016)), hit + Vector((-0.022, -0.002, 0.006))], (0, -1, 0), "M_Main"))
    for k in range(18):
        kind = rng.choice(["round", "wrapped", "stick", "wrapped"])
        cg = C.candy_small(kind, rng, rng.uniform(0.04, 0.055))
        p = Vector((rng.uniform(-0.055, 0.055), rng.uniform(-0.03, 0.03), H - 0.025 + rng.uniform(0, 0.045)))
        rot = Matrix.Rotation(rng.uniform(0, 6.28), 4, "Z") @ Matrix.Rotation(rng.uniform(0, 6.28), 4, "X")
        g.add_geo(cg, Matrix.Translation(p) @ rot)
    g.add_geo(C.tube_geo([Vector((0.03, 0.01, 0.15)), Vector((0.045, 0.012, 0.262))], 0.003, "M_Cream", segs=5))
    LP = Vector((0.047, 0.012, 0.28))
    lp = C.bm_lathe([(0, 0.006), (0.022, 0.006), (0.024, 0), (0.022, -0.006), (0, -0.006)], segs=12)
    C.bm_apply(lp, Matrix.Translation(LP) @ Matrix.Rotation(math.pi / 2, 4, "X"))
    g.add_geo(C.bm_to_geo(lp, "M_Main"))
    g.add_geo(C.tube_geo([LP + Vector((0.018 * math.cos(a) * (a / 12), -0.0065, 0.018 * math.sin(a) * (a / 12)))
                          for a in [k * 0.5 for k in range(1, 25)]], 0.0022, "M_Cream", segs=4))
    root = g.to_object("CandyBag")
    C.finish_asset(root, views=[(0.4, -1.0, 0.45), (-0.8, 0.6, 0.3)], res=420)


# ------------------------------------------------------------------ PartyHat
def build_party_hat():
    """Cone party hat ~0.2 m with polka dots, crepe pompom and fringe trim. Origin base centre."""
    rng = random.Random(11009)
    C.reset_scene()
    g = C.Geo()
    tilt = Vector((0.06, 0.03, 1)).normalized()
    Hh, R = 0.19, 0.075
    M = C.orient(Vector(), tilt)
    cone = C.prim_cone(R, 0.004, Hh, segs=16, cap=False)
    C.bm_jitter(cone, 0.0012, rng)
    g.add_geo(C.bm_to_geo(cone, "M_Main"), M)
    inner = C.bm_to_geo(C.prim_cone(R - 0.002, 0.003, Hh - 0.004, segs=16, cap=False), "M_Cardboard")
    inner.faces = [tuple(reversed(f)) for f in inner.faces]
    g.add_geo(inner, M)
    for k in range(18):
        f = rng.uniform(0.1, 0.8)
        a = rng.uniform(0, 2 * math.pi)
        r = R * (1 - f) + 0.004 * f + 0.0022
        p = Vector((math.cos(a) * r, math.sin(a) * r, Hh * f))
        n = Vector((math.cos(a), math.sin(a), R / Hh)).normalized()
        g.add_geo(C.disc_geo(M @ p, M.to_3x3() @ n, 0.009 * (1 - f * 0.5), "M_Yellow", segs=6))
    tip = M @ Vector((0, 0, Hh))
    for k in range(16):
        d = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-0.2, 1))).normalized()
        nrm = d.orthogonal().normalized()
        g.add_geo(C.double_sided(C.strip_geo(tip, nrm, d, 0.012, rng.uniform(0.025, 0.04),
                                             "M_Teal" if k % 3 else "M_Cream", rng, curl=0.3)))
    g.add_geo(C.bm_to_geo(C.prim_sphere(0.012, 6, 4), "M_Teal").transformed(Matrix.Translation(tip)))
    for k in range(26):
        a = 2 * math.pi * k / 26
        rad = Vector((math.cos(a), math.sin(a), 0))
        p = M @ (rad * (R * 0.94 + 0.004) + Vector((0, 0, 0.014)))
        d = (M.to_3x3() @ (Vector((0, 0, -1)) + rad * 0.5)).normalized()
        nrm = (M.to_3x3() @ rad).normalized()
        g.add_geo(C.double_sided(C.strip_geo(p, nrm, d, 0.016, rng.uniform(0.02, 0.028), "M_Cream", rng, curl=0.3)))
    g.add_geo(C.tube_geo([M @ Vector((-R, 0, 0.004)), Vector((-0.04, -0.02, -0.07)), Vector((0.0, -0.03, -0.1)),
                          Vector((0.04, -0.02, -0.07)), M @ Vector((R, 0, 0.004))], 0.0015, "M_Ink", segs=4))
    root = g.to_object("PartyHat")
    C.finish_asset(root, views=[(0.4, -1.0, 0.3), (-0.7, 0.6, -0.4)], res=420)


BUILDERS = {"card": build_card, "garland": build_garland, "balloon": build_balloon,
            "balloondeflated": build_balloon_deflated, "pictureframe": build_picture_frame, "giftbox": build_giftbox,
            "partyhorn": build_party_horn, "candybag": build_candy_bag, "partyhat": build_party_hat}

if __name__ == "__main__":
    which = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else list(BUILDERS)
    for w in which:
        BUILDERS[w]()
