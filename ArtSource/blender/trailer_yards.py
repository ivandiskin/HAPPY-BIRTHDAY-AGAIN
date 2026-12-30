"""Group A of BRIEF_trailer.md: backyard party props behind the breakable fences.

  Grill        root > Lid (origin on the rear hinge), SmokePoint
  PicnicTable  single mesh (table + two benches + checkered cloth made of geometry)
  Parasol      single mesh
  LawnChair    single mesh
  PartyFood    single mesh, origin tray bottom
  Cooler       root > Lid (origin on the rear hinge); ice and cans inside
  SwingSet     root > Seat_L, Seat_R (origins on the top beam axis)
  Slide        single mesh, exit toward the front (-Y), ladder at +Y
  Seesaw       root > Plank (origin on the axle, modelled level)
  Sandbox      single mesh
  SpringRider  root > Body (origin at the top of the spring)
  PlayHouse    single mesh, open doorway, hollow

Origins on the floor (bottom centre), front faces Blender -Y. "_L" is the object's own left = Blender +X = Unity -X
(same convention as Hands / Mom).
Usage: blender --background --factory-startup --python ArtSource/blender/trailer_yards.py [-- Grill Slide ...]
"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import house as H
from mathutils import Vector, Matrix, Euler

MATS = {
    "M_PlayRed": ("EE3B45", 0.8),
    "M_PlayRedDark": ("D42A3D", 0.8),
    "M_PlayYellow": ("FFC928", 0.8),
    "M_PlayBlue": ("2E9BEF", 0.8),
    "M_PlayGreen": ("4CCB5F", 0.8),
    "M_PlayWhite": ("FFF9EE", 0.8),
    "M_PlayPink": ("FF6FB0", 0.8),
    "M_PlayWood": ("E0A062", 0.85),
    "M_PlayWoodDark": ("B9733F", 0.85),
    "M_GrillRed": ("E8323F", 0.3),
    "M_GrillDark": ("4B4A57", 0.7),
    "M_Steel": ("C6D0DA", 0.35),
    "M_Rubber": ("3A3843", 0.9),
    "M_Coal": ("51464A", 0.95),
    "M_Ember": ("FF7A2B", 0.8, "FF5A14"),
    "M_Bun": ("EFA64B", 0.7),
    "M_BunLight": ("FBE0A8", 0.85),
    "M_Patty": ("7A4328", 0.8),
    "M_Sausage": ("D9553B", 0.4),
    "M_Cheese": ("FFC21F", 0.6),
    "M_Lettuce": ("6FD04A", 0.8),
    "M_Tomato": ("F04A3A", 0.5),
    "M_Ketchup": ("E5232F", 0.3),
    "M_Mustard": ("FFCF1A", 0.3),
    "M_TrayBlue": ("5CC4F2", 0.5),
    "M_IceBlue": ("CFF1FF", 0.25),
    "M_Sand": ("F8DC94", 0.95),
    "M_SandWet": ("E9BF6C", 0.95),
    "M_HorseBlue": ("6CCBF2", 0.6),
    "M_EyeWhite": ("FFFFFF", 0.35),
}
UP = Vector((0, 0, 1))


def V(*a):
    return Vector(a)


# ================================================================ toolkit
def setup():
    H.patch_export()
    C.reset_scene()
    for n, v in MATS.items():
        C.mat_hex(n, v[0], v[1], v[2] if len(v) > 2 else None)


def outward(g):
    """Flip a consistently wound closed shell when its signed volume is negative."""
    vol = 0.0
    for f in g.faces:
        a = g.verts[f[0]]
        for i in range(1, len(f) - 1):
            vol += a.dot(g.verts[f[i]].cross(g.verts[f[i + 1]]))
    if vol < 0:
        g.faces = [tuple(reversed(f)) for f in g.faces]
    return g


def loft(rings, mat, closed=False):
    """Closed skin through rings of equal length (a ring of one point = pole). Open ends get an n-gon cap.
    mat: name, list per ring gap, or function(gap, k)."""
    if callable(mat):
        mf = mat
    elif isinstance(mat, (list, tuple)):
        mf = lambda i, k: mat[i]
    else:
        mf = lambda i, k: mat
    g = C.Geo()
    idx = []
    for r in rings:
        base = len(g.verts)
        g.verts.extend(Vector(p) for p in r)
        idx.append(list(range(base, base + len(r))))
    n = max(len(r) for r in rings)

    def face(vs, m):
        g.faces.append(tuple(vs))
        g.mats.append(m)
    pairs = [(i, (i + 1) % len(rings)) for i in range(len(rings) if closed else len(rings) - 1)]
    for i, j in pairs:
        a, b = idx[i], idx[j]
        for k in range(n):
            q = (k + 1) % n
            if len(a) == 1 and len(b) == 1:
                continue
            if len(a) == 1:
                face((a[0], b[q], b[k]), mf(i, k))
            elif len(b) == 1:
                face((a[k], a[q], b[0]), mf(i, k))
            else:
                face((a[k], a[q], b[q], b[k]), mf(i, k))
    if not closed:
        if len(idx[0]) > 1:
            face(reversed(idx[0]), mf(0, 0))
        if len(idx[-1]) > 1:
            face(idx[-1], mf(len(rings) - 2, 0))
    return outward(g)


def lathe(profile, mat, segs=20, at=(0, 0, 0), axis=UP, squash=(1, 1), closed=False):
    """Revolve (r, z) around +Z, then place at `at` along `axis`."""
    rings = []
    for r, z in profile:
        if r < 1e-6:
            rings.append([V(0, 0, z)])
        else:
            rings.append([V(math.cos(2 * math.pi * k / segs) * r * squash[0],
                            math.sin(2 * math.pi * k / segs) * r * squash[1], z) for k in range(segs)])
    return loft(rings, mat, closed).transformed(C.orient(at, axis))


def arc(cx, cz, rx, rz, a0, a1, n):
    """Profile points on an ellipse, angles in degrees."""
    return [(cx + rx * math.cos(math.radians(a0 + (a1 - a0) * k / n)),
             cz + rz * math.sin(math.radians(a0 + (a1 - a0) * k / n))) for k in range(n + 1)]


def rod(p0, p1, r, mat, segs=10, e=None, r1=None):
    """Cylinder with rounded ends; r1 = radius at p1."""
    p0, p1 = Vector(p0), Vector(p1)
    L = (p1 - p0).length
    r1 = r if r1 is None else r1
    e = min(r * 0.45, L * 0.3) if e is None else e
    if e <= 0:
        prof = [(0, 0), (r, 0), (r1, L), (0, L)]
    else:
        prof = [(0, 0)] + arc(r - e, e, e, e, -90, 0, 2) + arc(r1 - e, L - e, e, e, 0, 90, 2) + [(0, L)]
    return lathe(prof, mat, segs, p0, p1 - p0)


def capsule(p0, p1, r0, r1, mat, segs=14, n=4):
    p0, p1 = Vector(p0), Vector(p1)
    L = (p1 - p0).length
    prof = [(0, -r0)] + arc(0, 0, r0, r0, -90, 0, n)[1:] + arc(0, L, r1, r1, 0, 90, n)[:-1] + [(0, L + r1)]
    return lathe(prof, mat, segs, p0, p1 - p0)


def ball(c, radii, mat, segs=14, rings=8, rot=(0, 0, 0)):
    if not isinstance(radii, (tuple, list)):
        radii = (radii,) * 3
    bm = C.bm_ellipsoid(c, radii, rot, segs, rings)
    g = C.bm_to_geo(bm, mat)
    bm.free()
    return outward(g)


def fillet(points, rad, n=4):
    """Round the inner corners of a polyline."""
    pts = [Vector(p) for p in points]
    out = [pts[0]]
    for a, b, c in zip(pts, pts[1:], pts[2:]):
        u, w = (a - b), (c - b)
        d = min(rad, u.length * 0.48, w.length * 0.48)
        p, q = b + u.normalized() * d, b + w.normalized() * d
        for k in range(n + 1):
            t = k / n
            out.append(p * (1 - t) ** 2 + b * 2 * t * (1 - t) + q * t ** 2)
    out.append(pts[-1])
    return out


def pipe(points, r, mat, rad=0.08, segs=8, n=4):
    return C.tube_geo(fillet(points, rad, n), r, mat, segs=segs)


def beam(p0, p1, w, d, mat, side=(1, 0, 0), r=0.012, segs=2):
    """Bevelled board from p0 to p1; w is measured along `side`, d across it."""
    p0, p1 = Vector(p0), Vector(p1)
    z = (p1 - p0).normalized()
    x = Vector(side)
    x = (x - z * x.dot(z)).normalized()
    y = z.cross(x)
    M = Matrix((x, y, z)).transposed().to_4x4()
    return H.bbox((w, d, (p1 - p0).length), (p0 + p1) / 2, mat, r=r, segs=segs, rot=M)


def bbox(size, center, mat, r=0.02, segs=2, rot=None):
    return H.bbox(size, center, mat, r=r, segs=segs, rot=rot)


def rrect(hx, hy, r, z, n=4):
    out = []
    for cx, cy, a0 in ((hx - r, hy - r, 0), (-hx + r, hy - r, 90), (-hx + r, -hy + r, 180), (hx - r, -hy + r, 270)):
        for k in range(n + 1):
            a = math.radians(a0 + 90 * k / n)
            out.append(V(cx + math.cos(a) * r, cy + math.sin(a) * r, z))
    return out


def rr_loft(levels, mat, n=4):
    """levels: (hx, hy, corner radius, z)."""
    return loft([rrect(hx, hy, r, z, n) for hx, hy, r, z in levels], mat)


def cloth(P, nu, nv, th, matf):
    """Thin closed sheet from a grid function P(i, j); the thickness goes to the back of the surface."""
    p = [[Vector(P(i, j)) for j in range(nv + 1)] for i in range(nu + 1)]

    def nrm(i, j):
        a = p[min(i + 1, nu)][j] - p[max(i - 1, 0)][j]
        b = p[i][min(j + 1, nv)] - p[i][max(j - 1, 0)]
        return a.cross(b).normalized()
    g = C.Geo()
    w = nv + 1
    g.verts = [p[i][j] for i in range(nu + 1) for j in range(w)] + \
              [p[i][j] - nrm(i, j) * th for i in range(nu + 1) for j in range(w)]
    o = (nu + 1) * w

    def at(i, j):
        return i * w + j
    for i in range(nu):
        for j in range(nv):
            q = (at(i, j), at(i + 1, j), at(i + 1, j + 1), at(i, j + 1))
            m = matf(i, j)
            g.faces += [q, tuple(o + x for x in reversed(q))]
            g.mats += [m, m]
    rim = [(at(i, 0), at(i + 1, 0), matf(i, 0)) for i in range(nu)] + \
          [(at(nu, j), at(nu, j + 1), matf(nu - 1, j)) for j in range(nv)] + \
          [(at(i + 1, nv), at(i, nv), matf(i, nv - 1)) for i in reversed(range(nu))] + \
          [(at(0, j + 1), at(0, j), matf(0, j)) for j in reversed(range(nv))]
    for a, b, m in rim:
        g.faces.append((b, a, o + a, o + b))
        g.mats.append(m)
    return outward(g)


def weld(g):
    """Merge coincident vertices so separately built faces form one closed shell."""
    out, key, remap = C.Geo(), {}, []
    for v in g.verts:
        k = tuple(round(c, 5) for c in v)
        if k not in key:
            key[k] = len(out.verts)
            out.verts.append(v.copy())
        remap.append(key[k])
    out.faces = [tuple(remap[i] for i in f) for f in g.faces]
    out.mats = list(g.mats)
    return out


def slab(outline, normal, th, mat, r=0.004, segs=2):
    """Bevelled plate cut from a planar outline, centred on it."""
    n = Vector(normal).normalized()
    return H.bevel(loft([[Vector(p) + n * th * s for p in outline] for s in (-0.5, 0.5)], mat), r, segs)


def plate(outline2d, center, th, mat, r=0.004, segs=2):
    """Slab facing -Y from an (x, z) outline."""
    return slab([Vector(center) + V(x, 0, z) for x, z in outline2d], (0, -1, 0), th, mat, r, segs)


def put(g, *parts):
    for p in parts:
        g.add_geo(p)
    return g


def T(x, y, z, rot=(0, 0, 0)):
    return Matrix.Translation((x, y, z)) @ Euler(rot, "XYZ").to_matrix().to_4x4()


def done(root, views=None, res=640):
    if root.type == "MESH":
        for v in root.data.vertices:                                   # tilted tube ends: cut flat on the floor
            v.co.z = max(0.0, v.co.z)
    for o in C.hierarchy(root):
        if o.type == "MESH":
            H.finalize(o, angle=50)
    C.finish_asset(root, views=views or [(0.55, -1.0, 0.45), (-0.9, 0.7, 0.35)], res=res)
    return root


# ================================================================ food pieces (Grill, PartyFood)
def sausage(L, r, mat="M_Sausage", segs=10):
    """Slightly bent sausage along Y, centred."""
    n = 8
    pts, rad = [], []
    for k in range(n + 1):
        t = -1 + 2 * k / n
        pts.append(V(0, t * L / 2, r * 0.5 * t * t))
        rad.append(r * math.sqrt(max(0.05, 1 - abs(t) ** 5)))
    return C.tube_geo(pts, rad, mat, segs=segs)


def patty(r, h, mat="M_Patty", segs=16):
    e = h * 0.45
    return lathe([(0, 0)] + arc(r - e, e, e, e, -90, 0, 2) + arc(r - e, h - e, e, e, 0, 90, 2) + [(0, h)], mat, segs)


def burger(rng, flag):
    g = C.Geo()
    R = 0.056
    put(g, lathe([(0, 0), (R * 0.86, 0), (R, 0.008), (R, 0.018), (R * 0.93, 0.023), (0, 0.023)], "M_Bun", 16))
    # ruffled lettuce
    n = 28
    rings = []
    for r, z in ((R * 0.7, 0.020), (R * 1.12, 0.021), (R * 1.12, 0.025), (R * 0.7, 0.026)):
        rings.append([V(math.cos(a) * r, math.sin(a) * r, z + (0.004 * math.sin(7 * a) if r > R else 0))
                      for a in [2 * math.pi * k / n for k in range(n)]])
    put(g, loft(rings, "M_Lettuce", closed=True))
    put(g, patty(R * 1.03, 0.02).transformed(T(0, 0, 0.0235)))
    # cheese slice with drooping corners
    s = 0.056

    def slice_(i, j):
        x, y = -s + 2 * s * i / 6, -s + 2 * s * j / 6
        return V(x, y, 0.0475 - max(0.0, math.hypot(x, y) - R * 0.92) * 0.75)
    put(g, cloth(slice_, 6, 6, 0.0035, lambda i, j: "M_Cheese").transformed(T(0, 0, 0, (0, 0, rng.uniform(0, 1.5)))))
    put(g, lathe([(0, 0.046), (R * 0.9, 0.046), (R * 0.9, 0.053), (0, 0.053)], "M_Tomato", 16))
    put(g, lathe([(0, 0.051), (R * 0.95, 0.051), (R * 1.02, 0.057)] + arc(0, 0.060, R * 1.02, 0.033, 8, 78, 5) +
                 [(0, 0.093)], "M_Bun", 16))
    for k in range(9):
        a, e = k * 2.4, math.radians(rng.uniform(38, 74))
        d = V(math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e))
        p = V(d.x * R * 1.02, d.y * R * 1.02, 0.060 + d.z * 0.033)
        put(g, C.bm_to_geo(C.prim_sphere(1, 6, 4), "M_BunLight").transformed(
            C.orient(p, d) @ Matrix.Rotation(a * 3, 4, "Z") @ Matrix.Diagonal((0.0035, 0.0055, 0.002, 1))))
    if flag:
        put(g, rod((0, 0, 0.085), (0, 0, 0.15), 0.0016, "M_PlayWood", 6, e=0))
        put(g, slab([V(0, 0, 0.148), V(0, 0, 0.118), V(0.045, 0, 0.133)], (0, -1, 0), 0.0025, flag, 0.0008, 1))
    return g


def hotdog(sauce):
    """Along Y, resting on z = 0."""
    g = C.Geo()
    for s in (-1, 1):
        put(g, capsule((s * 0.016, -0.062, 0.021), (s * 0.016, 0.062, 0.021), 0.021, 0.021, "M_Bun", 12, 3))
    put(g, sausage(0.18, 0.0165).transformed(T(0, 0, 0.034)))
    pts = [V(0.008 * (1 if k % 2 else -1), -0.066 + 0.012 * k, 0.0505 + 0.008 * ((-0.066 + 0.012 * k) / 0.09) ** 2)
           for k in range(12)]
    put(g, C.tube_geo(fillet(pts, 0.006, 2), 0.0038, sauce, segs=6))
    return g


def bottle(mat, cap="M_PlayWhite"):
    g = C.Geo()
    put(g, lathe([(0, 0), (0.024, 0), (0.028, 0.005), (0.028, 0.055), (0.0265, 0.062), (0.0265, 0.072), (0.028, 0.079),
                  (0.028, 0.118), (0.024, 0.13), (0.018, 0.136), (0, 0.136)], mat, 16))
    put(g, lathe([(0, 0.134), (0.0195, 0.134), (0.0195, 0.147), (0.015, 0.152), (0.0055, 0.182), (0.0035, 0.186), (0, 0.186)],
                 cap, 14))
    put(g, lathe([(0.0285, 0.018), (0.0295, 0.020), (0.0295, 0.050), (0.0285, 0.052), (0.026, 0.052), (0.026, 0.018)],
                 "M_PlayWhite", 16, closed=True))
    return g


# ================================================================ Grill
def build_grill():
    setup()
    rng = random.Random(7101)
    g = C.Geo()
    R, seam = 0.29, 0.76
    # bowl: enamel outside, dark inside
    outer = [(0, seam - 0.22)] + arc(0, seam, R, 0.22, -78, 0, 8)
    prof = outer + [(R + 0.012, seam + 0.001), (R + 0.012, seam + 0.012), (R - 0.018, seam + 0.012)] + \
        arc(0, seam, R - 0.018, 0.2, 0, -78, 6) + [(0, seam - 0.2)]
    put(g, lathe(prof, ["M_GrillRed"] * (len(outer) - 1) + ["M_Steel"] * 3 + ["M_GrillDark"] * 8, 28))
    # coal bed with embers
    put(g, lathe([(0, 0.62), (0.21, 0.62), (0.235, 0.645), (0, 0.655)], "M_Coal", 20))
    for k in range(26):
        a, r = k * 2.39996, 0.205 * math.sqrt((k + 0.5) / 26)
        s = rng.uniform(0.024, 0.036)
        put(g, C.bm_to_geo(C.prim_sphere(1, 6, 4), "M_Ember" if k % 3 == 0 else "M_Coal").transformed(
            T(math.cos(a) * r, math.sin(a) * r, 0.658, (k, k * 2.0, k * 0.7)) @ Matrix.Diagonal((s, s * 0.85, s * 0.8, 1))))
    # grate + food
    zg = seam - 0.012
    ring = [V(math.cos(2 * math.pi * k / 28) * 0.268, math.sin(2 * math.pi * k / 28) * 0.268, zg) for k in range(28)]
    put(g, H.closed_tube(ring, 0.007, "M_Steel", segs=6, depth_axis=UP))
    for k in range(-5, 6):
        x = k * 0.045
        h = math.sqrt(0.262 ** 2 - x * x)
        put(g, rod((x, -h, zg), (x, h, zg), 0.005, "M_Steel", 6, e=0))
    zf = zg + 0.004
    for x, y, a in ((-0.15, 0.02, 0.25), (-0.09, 0.05, 0.2), (-0.03, 0.06, 0.3)):
        put(g, sausage(0.19, 0.02).transformed(T(x, y, zf + 0.018, (0, 0, a))))
    for x, y in ((0.10, 0.10), (0.145, -0.05), (0.02, -0.14)):
        put(g, patty(0.062, 0.028).transformed(T(x, y, zf)))
        put(g, *[bbox((0.09, 0.008, 0.004), (x, y + dy, zf + 0.0285), "M_Coal", r=0.0015, segs=1, rot=(0, 0, 0.0))
                 for dy in (-0.022, 0.0, 0.022)])
    # legs: one in front, two at the back with wheels
    def bowl_pt(a, r=0.21, z=0.62):
        return V(math.cos(a) * r, math.sin(a) * r, z)
    feet = [(math.radians(-90), V(0, -0.33, 0.0)), (math.radians(38), V(0.27, 0.235, 0.085)),
            (math.radians(142), V(-0.27, 0.235, 0.085))]
    for i, (a, foot) in enumerate(feet):
        put(g, rod(foot, bowl_pt(a), 0.018, "M_Steel", 10))
    put(g, rod((0, -0.332, 0), (0, -0.318, 0.07), 0.028, "M_Rubber", 12, r1=0.024))
    put(g, rod((-0.315, 0.235, 0.085), (0.315, 0.235, 0.085), 0.012, "M_Steel", 8))
    for s in (-1, 1):
        ax = V(s, 0, 0)
        c = V(s * 0.272, 0.235, 0.085)
        put(g, lathe([(0, 0), (0.07, 0), (0.085, 0.012), (0.085, 0.034), (0.07, 0.046), (0, 0.046)], "M_Rubber", 20, c, ax))
        put(g, lathe([(0, -0.006), (0.036, -0.006), (0.045, 0.0), (0.045, 0.049), (0.036, 0.055), (0, 0.055)], "M_PlayYellow", 16, c, ax))
    # ash tray on the legs
    zs = 0.27
    put(g, lathe([(0, zs), (0.27, zs), (0.282, zs + 0.006), (0.282, zs + 0.03), (0.268, zs + 0.03), (0.262, zs + 0.014),
                  (0, zs + 0.014)], "M_Steel", 28))
    put(g, rod((0, 0, zs + 0.01), (0, 0, 0.56), 0.02, "M_Steel", 10))
    # side handles with wooden grips
    for s in (-1, 1):
        put(g, pipe([(s * 0.26, -0.075, 0.70), (s * 0.35, -0.075, 0.715), (s * 0.35, 0.075, 0.715), (s * 0.26, 0.075, 0.70)],
                    0.009, "M_Steel", rad=0.03, segs=8, n=3))
        put(g, rod((s * 0.35, -0.055, 0.715), (s * 0.35, 0.055, 0.715), 0.019, "M_PlayWood", 10))
    put(g, bbox((0.09, 0.035, 0.05), (0, R + 0.012, seam - 0.02), "M_Steel", r=0.008))
    root = g.to_object("Grill")

    # lid
    L = C.Geo()
    z0 = seam + 0.013
    prof = [(0, z0 + 0.205)] + arc(0, z0 + 0.012, R + 0.004, 0.193, 80, 0, 9) + [(R + 0.004, z0), (R - 0.012, z0)] + \
        arc(0, z0 + 0.012, R - 0.012, 0.177, 0, 80, 6) + [(0, z0 + 0.189)]
    put(L, lathe(prof, ["M_GrillRed"] * 11 + ["M_GrillDark"] * 9, 28))
    put(L, lathe([(R - 0.004, z0 + 0.001), (R + 0.013, z0 + 0.001), (R + 0.013, z0 + 0.018), (R - 0.004, z0 + 0.018)],
                 "M_Steel", 28, closed=True))
    zt = z0 + 0.19
    for s in (-1, 1):
        put(L, rod((s * 0.055, 0, zt + 0.004), (s * 0.055, 0, 1.03), 0.009, "M_Steel", 8, e=0))
    put(L, rod((-0.09, 0, 1.03), (0.09, 0, 1.03), 0.02, "M_PlayWood", 12))

    def on_lid(az, el):
        a, e = math.radians(az), math.radians(el)
        rx, rz = R + 0.004, 0.193
        p = V(rx * math.cos(e) * math.cos(a), rx * math.cos(e) * math.sin(a), z0 + 0.012 + rz * math.sin(e))
        n = V(math.cos(e) * math.cos(a) / rx, math.cos(e) * math.sin(a) / rx, math.sin(e) / rz).normalized()
        return p, n
    p, n = on_lid(-90, 38)                                             # thermometer
    put(L, lathe([(0, -0.01), (0.047, -0.01), (0.047, 0.008), (0.04, 0.013), (0, 0.013)], "M_Steel", 20, p, n))
    put(L, lathe([(0, 0.01), (0.036, 0.01), (0.036, 0.016), (0, 0.016)], "M_PlayWhite", 20, p, n))
    M = C.orient(p, n)
    put(L, bbox((0.007, 0.034, 0.004), (0, 0, 0), "M_PlayRed", r=0.001, segs=1).transformed(
        M @ T(0.006, 0.007, 0.0175, (0, 0, -0.7))))
    p, n = on_lid(90, 52)                                              # vent
    put(L, lathe([(0, -0.01), (0.04, -0.01), (0.04, 0.006), (0.034, 0.011), (0, 0.011)], "M_Steel", 18, p, n))
    M = C.orient(p, n)
    for k in range(3):
        a = 2 * math.pi * k / 3
        put(L, lathe([(0, 0.008), (0.009, 0.008), (0.009, 0.0125), (0, 0.0125)], "M_GrillDark", 10).transformed(
            M @ T(math.cos(a) * 0.02, math.sin(a) * 0.02, 0)))
    hinge = V(0, R + 0.022, seam + 0.013)
    put(L, rod(hinge + V(-0.05, 0, 0), hinge + V(0.05, 0, 0), 0.013, "M_Steel", 10))
    L.to_object("Lid", parent=root, origin=hinge)
    C.empty("SmokePoint", (0, 0, seam + 0.03), parent=root)
    done(root)


# ================================================================ PicnicTable
def build_picnic_table():
    setup()
    g = C.Geo()
    W, zt = 1.8, 0.743
    for k in range(5):
        put(g, bbox((W, 0.142, 0.04), (0, (k - 2) * 0.15, zt - 0.02), "M_PlayWood", r=0.014))
    for s in (-1, 1):
        for k in (0, 1):
            put(g, bbox((W, 0.14, 0.04), (0, s * (0.535 + 0.145 * k), 0.43), "M_PlayWood", r=0.014))
        x = s * 0.62
        put(g, bbox((0.07, 0.68, 0.07), (x, 0, 0.665), "M_PlayWoodDark", r=0.015))
        put(g, bbox((0.066, 1.46, 0.08), (x, 0, 0.375), "M_PlayWoodDark", r=0.015))
        for t in (-1, 1):
            put(g, beam((x - s * 0.055, t * 0.60, 0.012), (x - s * 0.055, t * 0.235, 0.69), 0.06, 0.095, "M_PlayWoodDark",
                        r=0.015))
            put(g, bbox((0.075, 0.14, 0.03), (x - s * 0.055, t * 0.605, 0.015), "M_PlayGreen", r=0.01))
            for y in (0.31, 0.43):                                     # bolts
                put(g, lathe([(0, 0), (0.016, 0), (0.014, 0.008), (0, 0.01)], "M_Steel", 8,
                             (x + s * 0.032, t * (y if y > 0.4 else 0.42), 0.375), (s, 0, 0)) if y > 0.4 else C.Geo())
        put(g, beam((x - s * 0.02, 0, 0.375), (s * 0.12, 0, 0.70), 0.06, 0.05, "M_PlayWoodDark", side=(0, 1, 0), r=0.012))
    # checkered cloth: every check is its own strip of faces, two grid steps per check
    cell, nx, sub = 0.09, 14, 2
    half, hang, er = 0.375, 0.20, 0.03
    s_flat, s_arc = half, er * math.pi / 2
    cells_y = 2 * round((s_flat + s_arc + hang) / cell)
    tot = s_flat + s_arc + hang

    def P(i, j):
        x = -nx * cell / 2 + i * cell / sub
        s = -tot + 2 * tot * j / (cells_y * sub)
        a, sg = abs(s), (1 if s >= 0 else -1)
        top = 0.75
        if a <= s_flat:
            y, z = a, top
        elif a <= s_flat + s_arc:
            t = (a - s_flat) / er
            y, z = s_flat + er * math.sin(t), top - er * (1 - math.cos(t))
        else:
            d = a - s_flat - s_arc
            y, z = s_flat + er + (d / hang) * (0.022 + 0.018 * math.sin(x * 21 + sg)), top - er - d
        return V(x, sg * y, z)
    put(g, cloth(P, nx * sub, cells_y * sub, 0.008,
                 lambda i, j: "M_PlayRed" if (i // sub + j // sub) % 2 else "M_PlayWhite"))
    root = g.to_object("PicnicTable")
    done(root)


# ================================================================ Parasol
def build_parasol():
    setup()
    g = C.Geo()
    G, sub = 8, 6
    N = G * sub
    zc, ze, R, th = 2.42, 1.93, 1.2, 0.014

    def ring(s, drop=0.0, inset=0.0, dz=0.0, scallop=False):
        out = []
        for k in range(N):
            u = (k % sub) / sub
            a = 2 * math.pi * k / N
            sag = math.sin(math.pi * u)
            # straight chord between ribs + a little sag, like stretched fabric
            chord = math.cos(math.pi / G) / math.cos(math.pi / G * (2 * u - 1))
            r = (R * s) * (1 + (chord - 1) * 0.7) - inset
            z = ze + (zc - ze) * (1 - s ** 1.45) - 0.03 * s * sag - dz
            if scallop:
                z -= drop + 0.055 * abs(math.sin(2 * math.pi * u))
            out.append(V(math.cos(a) * r, math.sin(a) * r, z))
        return out
    rings = [[V(0, 0, zc)]] + [ring(s) for s in (0.18, 0.4, 0.62, 0.82, 0.97, 1.0)]
    rings += [ring(1.0, 0.075, 0.0, 0.0, True), ring(1.0, 0.075, th, 0.0, True)]
    rings += [ring(s, 0, th if s > 0.9 else 0, th) for s in (0.98, 0.82, 0.62, 0.4, 0.18)] + [[V(0, 0, zc - th)]]
    put(g, loft(rings, lambda i, k: "M_PlayRed" if (k // sub) % 2 else "M_PlayWhite"))
    # ribs + struts from the runner
    for k in range(G):
        a = 2 * math.pi * k / G
        d = V(math.cos(a), math.sin(a), 0)
        def rib(s):
            return d * (R * s) + V(0, 0, ze + (zc - ze) * (1 - s ** 1.45) - th - 0.004)
        put(g, C.tube_geo([rib(s) for s in (0.02, 0.18, 0.4, 0.62, 0.82, 0.97)], 0.009, "M_PlayWood", segs=6))
        put(g, rod(d * 0.03 + V(0, 0, 1.78), rib(0.52), 0.009, "M_PlayWood", 6, e=0))
    put(g, lathe([(0, 1.74), (0.05, 1.74), (0.058, 1.75), (0.058, 1.80), (0.05, 1.81), (0, 1.81)], "M_PlayYellow", 16))
    put(g, rod((0, 0, 0.05), (0, 0, 2.44), 0.03, "M_PlayWood", 14))
    put(g, lathe([(0, 2.405), (0.07, 2.405), (0.075, 2.415), (0.045, 2.43), (0.022, 2.436), (0.036, 2.455), (0.038, 2.468),
                  (0.026, 2.49), (0, 2.5)], "M_PlayYellow", 16))
    put(g, lathe([(0, 0), (0.29, 0), (0.31, 0.015), (0.31, 0.05), (0.29, 0.07), (0.12, 0.095), (0.075, 0.12), (0.06, 0.15),
                  (0.06, 0.27), (0.05, 0.28), (0, 0.28)], "M_PlayBlue", 28))
    put(g, rod((0.045, 0, 0.225), (0.11, 0, 0.225), 0.012, "M_PlayYellow", 8))
    put(g, ball((0.12, 0, 0.225), 0.024, "M_PlayYellow", 10, 6))
    root = g.to_object("Parasol")
    done(root, views=[(0.4, -1.0, 0.18), (-0.6, -1.0, -0.35)])


# ================================================================ LawnChair
def build_lawn_chair():
    setup()
    g = C.Geo()
    r = 0.014
    hw = 0.25
    # seat plane and back plane, each given by two points in YZ
    sf, sb = V(0, -0.25, 0.42), V(0, 0.2, 0.385)
    bf, bb = V(0, 0.215, 0.40), V(0, 0.385, 0.886)

    def frame(a, b, rad):
        d = (b - a).normalized()
        n = V(1, 0, 0).cross(d)
        c = [V(-hw, 0, 0) + a, V(hw, 0, 0) + a, V(hw, 0, 0) + b, V(-hw, 0, 0) + b]
        loop = []
        for i in range(4):
            p, q, s = c[i - 1], c[i], c[(i + 1) % 4]
            u, w = (p - q).normalized() * rad, (s - q).normalized() * rad
            for k in range(5):
                t = k / 4
                loop.append((q + u) * (1 - t) ** 2 + q * 2 * t * (1 - t) + (q + w) * t ** 2)
        return H.closed_tube(loop, r, "M_Steel", segs=8, depth_axis=n), d, n
    fs, ds, ns = frame(sf, sb, 0.05)
    fb, db, nb = frame(bf, bb, 0.045)
    put(g, fs, fb)

    # woven straps: a strip rides over / under the crossing ones
    def weave(a, b, d, n, nl, nc, cols_l, cols_c):
        L = (b - a).length
        wl, wc = 2 * (hw - 0.012) / nl, (L - 0.02) / nc
        amp, t = 0.0042, 0.0035

        def strap(path_fn, side, w, mat, m):
            pts = [path_fn(k) for k in range(2 * m + 1)]
            rings = []
            for p in pts:
                rings.append([p - side * w / 2 - n * t, p + side * w / 2 - n * t, p + side * w / 2 + n * t, p - side * w / 2 + n * t])
            return loft(rings, mat)
        for i in range(nl):
            x = -hw + 0.012 + wl * (i + 0.5)

            def fn(k, i=i, x=x):
                s = 0.01 + wc * k / 2
                h = amp * (1 if ((k // 2) + i) % 2 else -1) if k % 2 else 0.0
                if k in (0, 2 * nc):
                    s = 0 if k == 0 else L
                return a + d * s + V(x, 0, 0) + n * h
            put(g, strap(fn, V(1, 0, 0), wl * 0.82, cols_l[i % len(cols_l)], nc))
        for j in range(nc):
            s = 0.01 + wc * (j + 0.5)

            def fn(k, j=j, s=s):
                x = -hw + 0.012 + wl * k / 2
                h = -amp * (1 if ((k // 2) + j) % 2 else -1) if k % 2 else 0.0
                if k in (0, 2 * nl):
                    x = -hw if k == 0 else hw
                return a + d * s + V(x, 0, 0) + n * h
            put(g, strap(fn, d, wc * 0.8, cols_c[j % len(cols_c)], nl))
    weave(sf, sb, ds, ns, 5, 5, ["M_PlayBlue", "M_PlayWhite"], ["M_PlayBlue", "M_PlayYellow"])
    weave(bf, bb, db, nb, 5, 5, ["M_PlayBlue", "M_PlayWhite"], ["M_PlayBlue", "M_PlayYellow"])
    # crossing leg hoops; each hoop is one bent tube with a floor bar
    za = 0.60
    for xo, yf, ya in ((0.302, -0.30, 0.25), (0.276, 0.33, -0.25)):
        put(g, pipe([(-xo, ya, za), (-xo, yf, 0.014), (xo, yf, 0.014), (xo, ya, za)], r, "M_Steel", rad=0.06, segs=8, n=4))
    for s in (-1, 1):
        put(g, bbox((0.058, 0.56, 0.032), (s * 0.289, 0.0, 0.612), "M_PlayRed", r=0.013))
        # leg cross rivet, seat rivets, back bracket down to the armrest
        put(g, rod((s * 0.258, 0.0066, 0.341), (s * 0.320, 0.0066, 0.341), 0.0165, "M_PlayRed", 12))
        for y, z, x in ((-0.062, 0.4046, 0.292), (0.0715, 0.3946, 0.318)):
            put(g, rod((s * 0.24, y, z), (s * x, y, z), 0.010, "M_Steel", 8))
        put(g, rod((s * 0.245, 0.286, 0.603), (s * 0.31, 0.286, 0.603), 0.011, "M_Steel", 8))
        put(g, bbox((0.02, 0.06, 0.05), (s * 0.252, 0.208, 0.393), "M_PlayRed", r=0.007))
    for y in (-0.30, 0.33):
        for s in (-1, 1):
            put(g, rod((s * 0.14, y, 0.015), (s * 0.20, y, 0.015), 0.0152, "M_Rubber", 10, e=0.003))
    root = g.to_object("LawnChair")
    done(root)


# ================================================================ PartyFood
def build_party_food():
    setup()
    rng = random.Random(7105)
    g = C.Geo()
    hx, hy = 0.35, 0.225
    put(g, rr_loft([(hx - 0.03, hy - 0.03, 0.04, 0.0), (hx - 0.02, hy - 0.02, 0.05, 0.004), (hx - 0.004, hy - 0.004, 0.06, 0.03),
                    (hx, hy, 0.062, 0.034), (hx, hy, 0.062, 0.039), (hx - 0.006, hy - 0.006, 0.058, 0.042),
                    (hx - 0.014, hy - 0.014, 0.05, 0.039), (hx - 0.028, hy - 0.028, 0.045, 0.014),
                    (hx - 0.034, hy - 0.034, 0.04, 0.011)], "M_TrayBlue", n=5))
    # checkered paper liner
    n, m = 12, 6
    lx, ly = 0.295, 0.16
    put(g, cloth(lambda i, j: V(-lx + 2 * lx * i / n, -ly + 2 * ly * j / m, 0.0135), n, m, 0.0035,
                 lambda i, j: "M_PlayRed" if (i + j) % 2 else "M_PlayWhite"))
    z = 0.0132
    for x, y, a, s in ((-0.25, -0.055, 0.06, "M_Mustard"), (-0.17, -0.06, -0.05, "M_Ketchup"), (-0.09, -0.052, 0.08, "M_Mustard")):
        put(g, hotdog(s).transformed(T(x, y, z, (0, 0, a))))
    for x, y, f in ((0.035, -0.085, None), (0.175, -0.085, "M_PlayYellow"), (0.07, 0.065, "M_PlayPink"), (0.225, 0.07, None)):
        put(g, burger(rng, f).transformed(T(x, y, z, (0, 0, rng.uniform(-0.3, 0.3)))))
    put(g, bottle("M_Ketchup").transformed(T(-0.262, 0.115, z)))
    put(g, bottle("M_Mustard", "M_PlayRed").transformed(T(-0.192, 0.125, z)))
    # fries box
    fx, fy = -0.09, 0.115
    put(g, rr_loft([(0.034, 0.02, 0.006, z), (0.044, 0.027, 0.007, z + 0.075), (0.040, 0.023, 0.006, z + 0.075),
                    (0.036, 0.02, 0.005, z + 0.05)], "M_PlayRed", n=2).transformed(T(fx, fy, 0)))
    for k in range(13):
        x = -0.03 + 0.03 * (k % 5) / 2
        y = -0.012 + 0.012 * (k // 5)
        top = z + rng.uniform(0.095, 0.125)
        put(g, beam((fx + x * 0.9, fy + y, z + 0.045), (fx + x * 1.25, fy + y * 1.4, top), 0.0095, 0.0095, "M_Cheese",
                    r=0.0015, segs=1))
    root = g.to_object("PartyFood")
    done(root, views=[(0.35, -1.0, 0.7), (-0.8, 0.7, 0.6)])


# ================================================================ Cooler
def build_cooler():
    setup()
    rng = random.Random(7106)
    g = C.Geo()
    hx, hy, zt = 0.28, 0.174, 0.318
    put(g, rr_loft([(hx - 0.03, hy - 0.03, 0.03, 0.0), (hx - 0.012, hy - 0.012, 0.045, 0.006), (hx - 0.004, hy - 0.004, 0.05, 0.02),
                    (hx, hy, 0.052, zt - 0.006), (hx - 0.004, hy - 0.004, 0.05, zt), (hx - 0.032, hy - 0.032, 0.03, zt),
                    (hx - 0.036, hy - 0.036, 0.03, zt - 0.006), (hx - 0.045, hy - 0.045, 0.03, 0.05)],
                   ["M_PlayBlue"] * 3 + ["M_PlayWhite"] * 4, n=4))
    # raised white band
    put(g, loft([rrect(hx + a, hy + a, 0.05, zz, 4) for a, zz in ((-0.006, 0.105), (0.004, 0.109), (0.005, 0.15), (-0.005, 0.154))],
                "M_PlayWhite", closed=True))
    # four stubby feet are the base itself; side grips
    for s in (-1, 1):
        put(g, bbox((0.03, 0.15, 0.03), (s * (hx + 0.005), 0, 0.245), "M_PlayWhite", r=0.011))
    star = H.star_outline(0.052, 0.026)
    put(g, plate(star, (0, -hy - 0.004, 0.215), 0.018, "M_PlayYellow", r=0.004))
    # ice
    iz = 0.215

    def P(i, j):
        edge = i in (0, 12) or j in (0, 7)
        return V(-(hx - 0.038) + 2 * (hx - 0.038) * i / 12, -(hy - 0.038) + 2 * (hy - 0.038) * j / 7,
                 iz + (0 if edge else rng.uniform(-0.008, 0.012)))
    put(g, cloth(P, 12, 7, 0.05, lambda i, j: "M_IceBlue"))
    for k in range(30):
        x, y = rng.uniform(-0.21, 0.21), rng.uniform(-0.115, 0.115)
        s = rng.uniform(0.032, 0.044)
        put(g, bbox((s, s, s * 0.9), (x, y, iz + 0.020), "M_IceBlue" if k % 3 else "M_PlayWhite", r=0.006, segs=1,
                    rot=(rng.uniform(-0.6, 0.6), rng.uniform(-0.6, 0.6), rng.uniform(0, 3))))
    # cans and a bottle half buried in the ice
    def can(mat):
        c = C.Geo()
        put(c, lathe([(0, 0), (0.026, 0), (0.032, 0.008), (0.032, 0.088), (0.026, 0.098), (0, 0.098)], mat, 14))
        put(c, lathe([(0, 0.096), (0.026, 0.096), (0.026, 0.105), (0.022, 0.105), (0.021, 0.1005), (0, 0.1005)], "M_Steel", 14))
        put(c, lathe([(0.0325, 0.03), (0.0335, 0.032), (0.0335, 0.05), (0.0325, 0.052), (0.03, 0.052), (0.03, 0.03)],
                     "M_PlayWhite", 14, closed=True))
        return c
    for x, y, m, rot in ((-0.17, -0.04, "M_PlayRed", (0.12, -0.1, 0)), (-0.075, 0.055, "M_PlayGreen", (-0.1, 0.12, 0)),
                         (0.03, -0.055, "M_FringeOrange", (0.12, 0.08, 0)), (0.17, 0.05, "M_PlayPink", (-0.08, 0.1, 0))):
        if m.startswith("M_Fringe"):
            C.mat_hex(m, "FF8A2B", 0.85)
        put(g, can(m).transformed(T(x, y, 0.198, rot)))
    root = g.to_object("Cooler")

    L = C.Geo()
    z0, lx, ly = zt + 0.002, 0.294, 0.185
    put(L, rr_loft([(hx - 0.045, hy - 0.045, 0.03, z0 - 0.014), (hx - 0.04, hy - 0.04, 0.03, z0), (lx - 0.004, ly - 0.004, 0.05, z0),
                    (lx, ly, 0.054, z0 + 0.006), (lx, ly, 0.054, z0 + 0.04), (lx - 0.006, ly - 0.006, 0.052, z0 + 0.052),
                    (lx - 0.022, ly - 0.022, 0.045, z0 + 0.062), (lx - 0.06, ly - 0.05, 0.035, z0 + 0.064)], "M_PlayWhite", n=4))
    put(L, rr_loft([(0.16, 0.085, 0.03, z0 + 0.055), (0.16, 0.085, 0.03, z0 + 0.073), (0.154, 0.079, 0.027, z0 + 0.078)],
                   "M_PlayRed", n=4))
    put(L, bbox((0.085, 0.02, 0.07), (0, -ly - 0.004, z0 + 0.012), "M_PlayRed", r=0.008))
    hinge = V(0, 0.19, zt + 0.002)
    for s in (-1, 1):
        put(L, rod(hinge + V(s * 0.13 - 0.045, 0, 0), hinge + V(s * 0.13 + 0.045, 0, 0), 0.010, "M_Steel", 8))
        put(L, bbox((0.06, 0.02, 0.05), (s * 0.13, 0.186, z0 + 0.024), "M_Steel", r=0.005, segs=1))
    L.to_object("Lid", parent=root, origin=hinge)
    done(root)


# ================================================================ SwingSet
def chain(p0, p1, r=0.0055, pitch=0.064, hw=0.017, mat="M_Steel"):
    """Interlocked oval links from p0 to p1 (vertical-ish)."""
    p0, p1 = Vector(p0), Vector(p1)
    L = (p1 - p0).length
    n = max(1, round(L / pitch))
    pit = L / n
    d = (p1 - p0).normalized()
    hl = pit / 2 + r * 1.05
    g = C.Geo()
    for k in range(n):
        c = p0 + d * pit * (k + 0.5)
        side = V(1, 0, 0) if k % 2 else V(0, 1, 0)
        dep = d.cross(side)
        loop = []
        for sg in (1, -1):
            for t in range(4):
                a = math.pi * t / 3
                loop.append(c + side * (hw * math.cos(a) * sg) + d * ((hl - hw) * sg + hw * math.sin(a) * sg))
        put(g, H.closed_tube(loop, r, mat, segs=5, depth_axis=dep))
    return g


def build_swing_set():
    setup()
    g = C.Geo()
    zb, xb = 2.215, 1.13
    put(g, rod((-xb - 0.1, 0, zb), (xb + 0.1, 0, zb), 0.05, "M_PlayYellow", 16))
    for s in (-1, 1):
        for t in (-1, 1):
            put(g, rod((s * 1.25, t * 0.70, 0.015), (s * xb, t * 0.015, zb - 0.01), 0.042, "M_PlayRed", 14))
            put(g, rod((s * 1.252, t * 0.70, 0.0), (s * 1.246, t * 0.668, 0.10), 0.05, "M_PlayBlue", 14))
        f = 0.36                                                       # height fraction of the cross bar
        x, y, z = s * (1.25 + (xb - 1.25) * f), 0.70 + (0.015 - 0.70) * f, 0.015 + (zb - 0.025) * f
        put(g, rod((x, -y - 0.03, z), (x, y + 0.03, z), 0.032, "M_PlayBlue", 12))
        put(g, ball((s * xb, 0, zb), (0.085, 0.085, 0.085), "M_PlayBlue", 16, 10))
        put(g, ball((s * (xb + 0.1), 0, zb), (0.06, 0.06, 0.06), "M_PlayRed", 14, 8))
    root = g.to_object("SwingSet")
    # "_L" = the object's own left = Blender +X
    for name, x0, seat, grip in (("Seat_L", 0.5, "M_PlayBlue", "M_PlayYellow"), ("Seat_R", -0.5, "M_PlayGreen", "M_PlayRed")):
        q = C.Geo()
        zs, hw = 0.47, 0.215
        for s in (-1, 1):
            x = x0 + s * hw
            # collar around the beam, eye, chain, rubber grip, chain, seat bracket
            put(q, lathe([(0.052, -0.022), (0.064, -0.022), (0.068, -0.014), (0.068, 0.014), (0.064, 0.022), (0.052, 0.022),
                          (0.047, 0.0)], "M_PlayBlue", 18, (x, 0, zb), (1, 0, 0), closed=True))
            put(q, rod((x, 0, zb - 0.06), (x, 0, zb - 0.10), 0.014, "M_Steel", 8))
            put(q, chain((x, 0, zb - 0.095), (x, 0, 1.36)))
            put(q, rod((x, 0, 1.37), (x, 0, 0.80), 0.019, grip, 10))
            put(q, chain((x, 0, 0.81), (x, 0, zs + 0.06)))
            put(q, bbox((0.022, 0.07, 0.075), (x, 0, zs + 0.035), "M_Steel", r=0.007))
        # curved belt seat
        n = 10
        rings = []
        for k in range(n + 1):
            u = -1 + 2 * k / n
            x, z = x0 + u * (hw + 0.028), zs - 0.035 * (1 - u * u)
            w = 0.085 - 0.012 * u ** 4
            sec = [(-w + 0.012, -0.013), (w - 0.012, -0.013), (w, -0.006), (w, 0.006), (w - 0.012, 0.013), (-w + 0.012, 0.013),
                   (-w, 0.006), (-w, -0.006)]
            rings.append([V(x, y, z + h) for y, h in sec])
        put(q, loft(rings, seat))
        q.to_object(name, parent=root, origin=V(x0, 0, zb))
    done(root)


# ================================================================ Slide
def build_slide():
    setup()
    g = C.Geo()
    y0, y1, zt, ze = 0.52, -1.40, 1.15, 0.20

    def path(s):
        z = ze + (zt - ze) * (1 - (3 * s * s - 2 * s ** 3)) + 0.052 * math.sin(4 * math.pi * s + 0.4) * math.sin(math.pi * s)
        return V(0, y0 + (y1 - y0) * s, z)

    N = 26
    P = [path(k / N) for k in range(N + 1)]

    def nrm(k):
        d = P[min(k + 1, N)] - P[max(k - 1, 0)]
        return V(1, 0, 0).cross(-d).normalized() * (1 if V(1, 0, 0).cross(-d).z > 0 else -1)

    def sweep(section, mat, cut=0.0):
        end = {0: V(0, -cut, 0), N: V(0, cut, 0)}                      # keeps the end caps of neighbours off one plane
        return loft([[P[k] + V(x, 0, 0) + nrm(k) * h + end.get(k, V(0, 0, 0)) for x, h in section] for k in range(N + 1)], mat)
    put(g, sweep([(-0.24, -0.035), (0.24, -0.035), (0.24, 0.022), (0.20, 0.004), (0.12, 0), (-0.12, 0), (-0.20, 0.004), (-0.24, 0.022)],
                 "M_PlayYellow", 0.012))
    for s in (-1, 1):
        sec = [(s * 0.225, -0.055), (s * 0.275, -0.055), (s * 0.29, -0.04), (s * 0.29, 0.135), (s * 0.275, 0.155), (s * 0.24, 0.155),
               (s * 0.225, 0.135)]
        put(g, sweep(sec, "M_PlayRed"))
    # exit foot
    put(g, bbox((0.50, 0.09, 0.05), (0, -1.24, 0.025), "M_PlayBlue", r=0.018))
    for s in (-1, 1):
        put(g, beam((s * 0.2, -1.24, 0.02), (s * 0.2, -1.24, 0.19), 0.06, 0.06, "M_PlayBlue", r=0.015))
    # middle support
    k = 13
    m = P[k]
    put(g, rod((-0.27, m.y, m.z - 0.075), (0.27, m.y, m.z - 0.075), 0.028, "M_PlayBlue", 12))
    for s in (-1, 1):
        put(g, rod((s * 0.31, m.y, 0), (s * 0.24, m.y, m.z - 0.07), 0.03, "M_PlayBlue", 12))
    put(g, rod((-0.29, m.y, 0.2), (0.29, m.y, 0.2), 0.022, "M_PlayBlue", 10))
    # platform + posts
    put(g, bbox((0.60, 0.50, 0.055), (0, 0.76, 1.125), "M_PlayGreen", r=0.018))
    for s in (-1, 1):
        put(g, rod((s * 0.31, 0.50, 0), (s * 0.255, 0.56, 1.12), 0.034, "M_PlayBlue", 12))
        # ladder rail and hand hoop are one bent pipe
        put(g, pipe([(s * 0.30, 1.375, 0.0), (s * 0.29, 1.0, 1.10), (s * 0.29, 0.93, 1.672), (s * 0.29, 0.56, 1.672),
                     (s * 0.29, 0.50, 1.10)], 0.028, "M_PlayBlue", rad=0.14, segs=12, n=6))
    put(g, rod((-0.30, 0.525, 0.62), (0.30, 0.525, 0.62), 0.024, "M_PlayBlue", 10))
    cols = ["M_PlayRed", "M_PlayYellow", "M_PlayGreen", "M_PlayRed", "M_PlayYellow"]
    for i, z in enumerate((0.18, 0.37, 0.56, 0.75, 0.94)):
        y = 1.375 + (1.0 - 1.375) * z / 1.10
        put(g, bbox((0.60, 0.10, 0.042), (0, y - 0.012, z), cols[i], r=0.015))
    root = g.to_object("Slide")
    done(root, views=[(0.95, -1.0, 0.5), (-1.0, 0.75, 0.35)])


# ================================================================ Seesaw
def build_seesaw():
    setup()
    g = C.Geo()
    zp = 0.52
    # base: two rounded triangles with an axle
    for t in (-1, 1):
        pts = [V(-0.30, 0, 0.03), V(0.30, 0, 0.03)]
        for k in range(9):
            a = math.radians(20 + 140 * k / 8)
            pts.append(V(0.095 * math.cos(a), 0, zp + 0.095 * math.sin(a)))
        put(g, slab([p + V(0, t * 0.205, 0) for p in pts], (0, -1, 0), 0.055, "M_PlayBlue", 0.014))
        put(g, lathe([(0, 0), (0.05, 0), (0.05, 0.02), (0.035, 0.034), (0, 0.036)], "M_PlayYellow", 16,
                     (0, t * 0.228, zp), (0, t, 0)))
    put(g, rod((0, -0.225, zp), (0, 0.225, zp), 0.03, "M_Steel", 14))
    put(g, bbox((0.72, 0.56, 0.045), (0, 0, 0.0225), "M_PlayGreen", r=0.018))
    root = g.to_object("Seesaw")

    p = C.Geo()
    # plank: three glued colours (bevelled blocks slightly overlapping would z-fight, so one lofted board)
    xs = [-1.2, -1.19, -1.165, -0.72, -0.36, 0.36, 0.72, 1.165, 1.19, 1.2]
    ins = [0.028, 0.012, 0.0, 0, 0, 0, 0, 0.0, 0.012, 0.028]
    rings = []
    for x, i in zip(xs, ins):
        w, h, c = 0.14 - i, 0.032 - i * 0.55, 0.012
        c = min(c, h * 0.6)
        sec = [(-w + c, -h), (w - c, -h), (w, -h + c), (w, h - c), (w - c, h), (-w + c, h), (-w, h - c), (-w, -h + c)]
        rings.append([V(x, y, zp + 0.045 + z) for y, z in sec])
    put(p, loft(rings, ["M_PlayRed", "M_PlayRed", "M_PlayRed", "M_PlayYellow", "M_PlayRed", "M_PlayYellow", "M_PlayRed",
                        "M_PlayRed", "M_PlayRed"]))
    put(p, lathe([(0.032, -0.13), (0.055, -0.13), (0.062, -0.12), (0.062, 0.12), (0.055, 0.13), (0.032, 0.13)], "M_PlayRed", 18,
                 (0, 0, zp), (0, 1, 0), closed=True))
    for s in (-1, 1):
        z = zp + 0.077
        # seat with a small back rest
        put(p, rr_loft([(0.13, 0.125, 0.05, z - 0.01), (0.14, 0.135, 0.055, z + 0.004), (0.14, 0.135, 0.055, z + 0.022),
                        (0.125, 0.12, 0.045, z + 0.032)], "M_PlayBlue", n=4).transformed(T(s * 0.985, 0, 0)))
        put(p, bbox((0.05, 0.25, 0.13), (s * 1.135, 0, z + 0.07), "M_PlayBlue", r=0.022, segs=3, rot=(0, s * 0.18, 0)))
        # handle hoop
        x = s * 0.70
        put(p, pipe([(x, -0.085, z - 0.02), (x, -0.085, z + 0.21), (x, 0.085, z + 0.21), (x, 0.085, z - 0.02)], 0.017,
                    "M_PlayGreen", rad=0.075, segs=10, n=5))
        for t in (-1, 1):
            put(p, lathe([(0, -0.006), (0.034, -0.006), (0.034, 0.006), (0.026, 0.014), (0, 0.014)], "M_PlayYellow", 12,
                         (x, t * 0.085, z)))
        # rubber bumper under the end
        put(p, lathe([(0, 0), (0.055, 0), (0.06, 0.02), (0.05, 0.05), (0.035, 0.06), (0, 0.06)], "M_Rubber", 14,
                     (s * 1.06, 0, zp + 0.018), (0, 0, -1)))
    p.to_object("Plank", parent=root, origin=V(0, 0, zp))
    done(root)


# ================================================================ Sandbox
def build_sandbox():
    setup()
    rng = random.Random(7110)
    g = C.Geo()
    A = 0.9
    cols = {"front": "M_PlayRed", "back": "M_PlayBlue", "left": "M_PlayGreen", "right": "M_PlayYellow"}
    t, h = 0.085, 0.205
    put(g, bbox((2 * A, t, h), (0, -A + t / 2, h / 2), cols["front"], r=0.02),
        bbox((2 * A, t, h), (0, A - t / 2, h / 2), cols["back"], r=0.02),
        bbox((t, 2 * A - 2 * t + 0.03, h - 0.004), (-A + t / 2 + 0.002, 0, (h - 0.004) / 2), cols["left"], r=0.02),
        bbox((t, 2 * A - 2 * t + 0.03, h - 0.004), (A - t / 2 - 0.002, 0, (h - 0.004) / 2), cols["right"], r=0.02))
    # corner seats
    for sx in (-1, 1):
        for sy in (-1, 1):
            q = [(0.0, 0.0), (0.40, 0.0), (0.40, 0.05), (0.05, 0.40), (0.0, 0.40)]
            pts = [V(sx * (A - x), sy * (A - y), 0.2265) for x, y in q]
            put(g, slab(pts, UP, 0.047, "M_PlayWhite", 0.016))
    # sand
    half = A - t + 0.01
    N = 26

    def sand_h(x, y):
        z = 0.125 + 0.016 * math.sin(x * 6 + 1.2) * math.cos(y * 5 - 0.6) + 0.007 * math.sin(x * 15 + y * 11)
        z += 0.085 * math.exp(-((x - 0.02) ** 2 + (y - 0.40) ** 2) / 0.07)         # heap at the back
        z -= 0.05 * math.exp(-((x - 0.33) ** 2 + (y + 0.12) ** 2) / 0.022)         # dug hole
        z += 0.03 * math.exp(-((x - 0.55) ** 2 + (y + 0.05) ** 2) / 0.015)
        return z
    s = C.Geo()
    for i in range(N + 1):
        for j in range(N + 1):
            x, y = -half + 2 * half * i / N, -half + 2 * half * j / N
            s.verts.append(V(x, y, sand_h(x, y) + rng.uniform(-0.002, 0.002)))
    for i in range(N):
        for j in range(N):
            a = i * (N + 1) + j
            s.faces.append((a, a + N + 1, a + N + 2, a + 1))
            s.mats.append("M_Sand")
    put(g, s)

    # sand castle: bucket-shaped cakes
    def cake(x, y, r, hh, teeth=8):
        z = sand_h(x, y) - 0.02
        n = teeth * 4
        def ring(rr, zz, flute=0.0):
            return [V(x + math.cos(2 * math.pi * k / n) * rr * (1 - (flute if k % 4 in (0, 1) else 0)),
                      y + math.sin(2 * math.pi * k / n) * rr * (1 - (flute if k % 4 in (0, 1) else 0)), zz) for k in range(n)]
        put(g, loft([ring(r * 1.08, z), ring(r, z + 0.03, 0.05), ring(r * 0.84, z + hh, 0.05), ring(r * 0.78, z + hh + 0.006)],
                    "M_SandWet"))
        for k in range(teeth):
            if k % 2:
                continue
            a = 2 * math.pi * (k + 0.4) / teeth
            put(g, bbox((0.03, 0.035, 0.036), (x + math.cos(a) * r * 0.64, y + math.sin(a) * r * 0.64, z + hh + 0.018), "M_SandWet",
                        r=0.006, segs=1, rot=(0, 0, a)))
        return z + hh
    cake(-0.36, -0.10, 0.125, 0.135)
    top = cake(-0.10, 0.02, 0.095, 0.10, 6)
    cake(-0.42, 0.20, 0.095, 0.095, 6)
    ft = sand_h(-0.36, -0.10) - 0.02 + 0.135
    put(g, rod((-0.36, -0.10, ft - 0.03), (-0.36, -0.10, ft + 0.13), 0.005, "M_PlayWood", 6))
    put(g, slab([V(-0.36, -0.10, ft + 0.125), V(-0.36, -0.10, ft + 0.06), V(-0.27, -0.10, ft + 0.092)], (0, -1, 0), 0.006,
                "M_PlayPink", 0.002, 1))
    # bucket (hollow, half full), slightly tilted
    b = C.Geo()
    put(b, lathe([(0, 0), (0.072, 0), (0.078, 0.006), (0.10, 0.15), (0.108, 0.152), (0.110, 0.160), (0.106, 0.168), (0.094, 0.168),
                  (0.088, 0.11), (0, 0.118)], ["M_PlayRed"] * 8 + ["M_Sand"], 24))
    hoop = [V(0.105 * math.cos(a), -0.03 - 0.06 * math.sin(a), 0.155 + 0.085 * math.sin(a)) for a in
            [math.pi * k / 12 for k in range(13)]]
    put(b, C.tube_geo(hoop, 0.0065, "M_PlayYellow", segs=8))
    for s in (-1, 1):
        put(b, ball((s * 0.106, -0.03, 0.153), 0.014, "M_PlayYellow", 10, 6))
    put(g, b.transformed(T(0.52, 0.30, sand_h(0.52, 0.30) - 0.022, (0.10, 0.08, 0.5))))
    # shovel stuck in the sand next to the hole
    sh = C.Geo()
    prof = [(-0.045, 0.0), (-0.052, 0.07), (-0.045, 0.115), (-0.018, 0.13), (0.018, 0.13), (0.045, 0.115), (0.052, 0.07), (0.045, 0.0),
            (0.025, -0.03), (0.0, -0.038), (-0.025, -0.03)]
    put(sh, plate(prof, (0, 0, 0), 0.016, "M_PlayBlue", 0.005))
    put(sh, rod((0, 0, 0.11), (0, 0, 0.25), 0.012, "M_PlayBlue", 10))
    put(sh, pipe([(0, 0, 0.24), (-0.032, 0, 0.262), (-0.032, 0, 0.30), (0.032, 0, 0.30), (0.032, 0, 0.262), (0, 0, 0.24)], 0.009,
                 "M_PlayBlue", rad=0.02, segs=8, n=2))
    put(g, sh.transformed(T(0.55, -0.20, sand_h(0.55, -0.20) - 0.01, (-0.42, 0.22, -0.5))))
    # star mould and a star print cake
    star = H.star_outline(0.075, 0.042)
    zc = sand_h(-0.05, -0.45)
    put(g, slab([V(-0.05 + x, -0.45 + y, zc + 0.010) for x, y in star], UP, 0.05, "M_SandWet", 0.006))
    zc = sand_h(0.18, -0.52)
    put(g, slab([V(0.18 + x * 1.15, -0.52 + y * 1.15, zc + 0.014) for x, y in H.star_outline(0.075, 0.045)], UP, 0.045,
                "M_PlayGreen", 0.009))
    put(g, ball((0.18, -0.52, zc + 0.038), (0.022, 0.022, 0.016), "M_PlayGreen", 10, 6))
    root = g.to_object("Sandbox")
    done(root, views=[(0.45, -1.0, 0.85), (-0.8, 0.8, 0.5)])


# ================================================================ SpringRider
def build_spring_rider():
    setup()
    g = C.Geo()
    zs = 0.34
    put(g, lathe([(0, 0), (0.20, 0), (0.215, 0.012), (0.215, 0.03), (0.20, 0.042), (0.10, 0.05), (0, 0.05)], "M_PlayGreen", 28))
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        put(g, lathe([(0, 0.035), (0.018, 0.035), (0.018, 0.048), (0.012, 0.054), (0, 0.055)], "M_Steel", 8,
                     (math.cos(a) * 0.165, math.sin(a) * 0.165, 0)))
    # coil spring
    turns, n = 4.5, 62
    pts = []
    for k in range(n + 1):
        u = k / n
        a = 2 * math.pi * turns * u
        pts.append(V(0.082 * math.cos(a), 0.082 * math.sin(a), 0.058 + (zs - 0.012 - 0.058) * u))
    put(g, C.tube_geo(pts, 0.0165, "M_PlayRed", segs=8))
    put(g, lathe([(0, zs - 0.024), (0.10, zs - 0.024), (0.105, zs - 0.018), (0.105, zs - 0.002), (0, zs - 0.002)], "M_Steel", 20))
    root = g.to_object("SpringRider")

    b = C.Geo()
    skin, mane = "M_HorseBlue", "M_PlayYellow"
    put(b, lathe([(0, 0), (0.095, 0), (0.095, 0.03), (0.07, 0.07), (0, 0.08)], "M_PlayYellow", 20, (0, 0, zs)))
    put(b, ball((0, 0.02, 0.50), (0.135, 0.25, 0.125), skin, 20, 12))
    put(b, capsule((0, -0.13, 0.545), (0, -0.215, 0.70), 0.098, 0.075, skin, 16, 4))
    # head: cheek, long muzzle, light nose
    put(b, ball((0, -0.245, 0.735), (0.082, 0.10, 0.082), skin, 16, 10))
    put(b, capsule((0, -0.28, 0.718), (0, -0.365, 0.655), 0.068, 0.060, "M_PlayWhite", 16, 4))
    for s in (-1, 1):
        put(b, lathe([(0, 0), (0.026, 0.006), (0.029, 0.03), (0.016, 0.07), (0, 0.085)], skin, 10, (s * 0.045, -0.215, 0.772),
                     (s * 0.35, 0.12, 1), squash=(1, 0.7)))
        put(b, ball((s * 0.064, -0.290, 0.758), (0.016, 0.030, 0.035), "M_EyeWhite", 14, 9, rot=(0, 0, s * 0.35)))
        put(b, ball((s * 0.073, -0.298, 0.755), (0.012, 0.021, 0.026), "M_Ink", 12, 8, rot=(0, 0, s * 0.35)))
        put(b, ball((s * 0.0815, -0.306, 0.765), (0.005, 0.007, 0.008), "M_EyeWhite", 8, 6, rot=(0, 0, s * 0.35)))
        put(b, ball((s * 0.0585, -0.332, 0.684), (0.010, 0.016, 0.014), "M_PlayPink", 10, 6))
        put(b, ball((s * 0.028, -0.418, 0.662), (0.008, 0.008, 0.011), "M_Ink", 8, 6))
        # legs with white socks and hooves
        for y, dy in ((-0.115, -0.085), (0.15, 0.075)):
            p0, p1 = V(s * 0.075, y, 0.45), V(s * 0.118, y + dy, 0.285)
            put(b, rod(p0, p1, 0.058, skin, 12, e=0.012, r1=0.046))
            d = (p1 - p0).normalized()
            put(b, rod(p1 - d * 0.045, p1 + d * 0.02, 0.052, "M_PlayWhite", 12, e=0.012, r1=0.057))
        # grips and foot pegs
        put(b, rod((s * 0.05, -0.185, 0.665), (s * 0.215, -0.185, 0.675), 0.016, "M_Steel", 10))
        put(b, rod((s * 0.115, -0.185, 0.669), (s * 0.225, -0.185, 0.676), 0.024, "M_PlayRed", 12))
        put(b, rod((s * 0.09, 0.02, 0.405), (s * 0.225, 0.02, 0.395), 0.020, "M_PlayRed", 10))
    muzzle = C.geo_to_bm(capsule((0, -0.28, 0.718), (0, -0.365, 0.655), 0.068, 0.060, "M_PlayWhite", 16, 4))
    smile = [V(0.075 * math.sin(a), -0.33, 0.655 - 0.030 * math.cos(a)) for a in [math.radians(-62 + 124 * k / 12) for k in range(13)]]
    put(b, C.surface_curve(C.BVHTree.FromBMesh(muzzle), smile, (0, -1, 0), 0.001, 0.0042))
    # mane, forelock, tail
    for y, z, r in ((-0.255, 0.812, 0.036), (-0.205, 0.808, 0.040), (-0.155, 0.765, 0.044), (-0.12, 0.705, 0.047),
                    (-0.085, 0.645, 0.044)):
        put(b, ball((0, y, z), (r * 0.8, r, r), mane, 12, 8))
    put(b, ball((0, -0.31, 0.80), (0.026, 0.038, 0.022), mane, 10, 7, rot=(0.6, 0, 0)))
    ctrl = [V(0, 0.22, 0.53), V(0, 0.34, 0.66), V(0, 0.42, 0.50), V(0, 0.385, 0.36)]
    tail, rad = [], []
    for k in range(13):
        u = k / 12
        tail.append(ctrl[0] * (1 - u) ** 3 + ctrl[1] * 3 * u * (1 - u) ** 2 + ctrl[2] * 3 * u * u * (1 - u) + ctrl[3] * u ** 3)
        rad.append(0.022 + 0.030 * math.sin(math.pi * min(1.0, u * 0.80)) if u < 0.8 else 0.0396 * math.sqrt(max(0.02, 1 - ((u - 0.8) / 0.2) ** 2)))
    put(b, C.tube_geo(tail, rad, mane, segs=12))
    # saddle: a band around the body with raised ends
    put(b, ball((0, 0.045, 0.505), (0.142, 0.115, 0.133), "M_PlayRed", 20, 12))
    put(b, capsule((-0.055, 0.145, 0.625), (0.055, 0.145, 0.625), 0.034, 0.034, "M_PlayRed", 12, 3))
    put(b, capsule((-0.025, -0.045, 0.632), (0.025, -0.045, 0.632), 0.026, 0.026, "M_PlayRed", 12, 3))
    b.to_object("Body", parent=root, origin=V(0, 0, zs))
    done(root, views=[(0.9, -1.0, 0.3), (-1.0, 0.25, 0.25)])


# ================================================================ PlayHouse
def build_play_house():
    setup()
    g = C.Geo()
    W, D, he, rise, t = 0.70, 0.60, 1.38, 0.615, 0.05
    dx, dhw, dspring = -0.29, 0.27, 0.86                               # door centre, half width, arch start (top 1.13)
    wx, wz, ww = 0.36, 0.82, 0.19                                      # front window centre / half size

    def wall(outer, holes, to3d, n, mat, mat_in):
        """Slab with holes: outline in 2D, to3d(u, v, depth); depth 0 = outside, t = inside."""
        n = Vector(n)
        parts = C.Geo()
        o = [to3d(u, v, 0) for u, v in outer]
        i = [to3d(u, v, t) for u, v in outer]
        ho = [[to3d(u, v, 0) for u, v in h] for h in holes]
        hi = [[to3d(u, v, t) for u, v in h] for h in holes]
        put(parts, H.fill_face([o] + ho, n, mat), H.fill_face([i] + hi, -n, mat_in))
        area = sum(outer[k][0] * outer[(k + 1) % len(outer)][1] - outer[(k + 1) % len(outer)][0] * outer[k][1] for k in range(len(outer)))
        for k in range(len(outer)):
            u0, u1 = outer[k], outer[(k + 1) % len(outer)]
            du, dv = u1[0] - u0[0], u1[1] - u0[1]
            nn = to3d(dv, -du, 0) - to3d(0, 0, 0)
            put(parts, H.quad([o[k], o[(k + 1) % len(o)], i[(k + 1) % len(o)], i[k]], mat, nn * (1 if area > 0 else -1)))
        for h, a, b in zip(holes, ho, hi):
            c = sum((Vector(p) for p in a), Vector()) / len(a)
            put(parts, H.strip(a, b, "M_PlayWhite", lambda p, c=c: (c - p) - n * (c - p).dot(n), closed=True))
        return weld(parts)
    # front wall with the doorway cut from below
    arch = [(dx + dhw * math.cos(a), dspring + dhw * math.sin(a)) for a in [math.pi * k / 14 for k in range(15)]]
    front = [(-W, 0), (dx - dhw, 0)] + arch[::-1] + [(dx + dhw, 0), (W, 0), (W, he), (0, he + rise), (-W, he)]
    sq = lambda c, z, h: [(c - h, z - h), (c + h, z - h), (c + h, z + h), (c - h, z + h)]
    put(g, wall(front, [sq(wx, wz, ww)], lambda u, v, d: V(u, -D + d, v), (0, -1, 0), "M_PlayYellow", "M_PlayWhite"))
    back = [(-W, 0), (W, 0), (W, he), (0, he + rise), (-W, he)]
    put(g, wall(back, [sq(0, 0.80, 0.22)], lambda u, v, d: V(u, D - d, v), (0, 1, 0), "M_PlayYellow", "M_PlayWhite"))
    hy = D - t + 0.004
    side = [(-hy, 0), (hy, 0), (hy, he + 0.012), (-hy, he + 0.012)]
    for s in (-1, 1):
        put(g, wall(side, [sq(0, 0.80, 0.21)], lambda u, v, d, s=s: V(s * (W - 0.002 - d), u, v), (s, 0, 0), "M_PlayYellow", "M_PlayWhite"))

    # window trim: square frame + cross muntins, on any wall
    def window(M, h, box_col):
        w = C.Geo()
        b = 0.05
        for s in (-1, 1):
            put(w, bbox((2 * h + 0.10, 0.045, b), (0, -0.012, s * (h + 0.012)), "M_PlayWhite", r=0.012))
            put(w, bbox((b, 0.04, 2 * h + 0.02), (s * (h + 0.012), -0.012, 0), "M_PlayWhite", r=0.012))
        put(w, bbox((0.034, 0.030, 2 * h + 0.01), (0, 0.02, 0), "M_PlayWhite", r=0.008))
        put(w, bbox((2 * h + 0.01, 0.026, 0.034), (0, 0.02, 0), "M_PlayWhite", r=0.008))
        if box_col:
            put(w, bbox((2 * h + 0.08, 0.10, 0.09), (0, -0.045, -h - 0.075), box_col, r=0.02))
            for k in range(5):
                x = (k - 2) * (h / 2.4)
                c = ("M_PlayPink", "M_PlayWhite", "M_PlayRed", "M_PlayWhite", "M_PlayPink")[k]
                put(w, ball((x, -0.05, -h - 0.028), (0.042, 0.038, 0.03), "M_PlayGreen", 10, 6))
                z = -h - 0.012 + 0.012 * (k % 2)
                petals = [((0.021 + 0.009 * math.cos(5 * a)) * math.cos(a + k), (0.021 + 0.009 * math.cos(5 * a)) * math.sin(a + k))
                          for a in [2 * math.pi * q / 20 for q in range(20)]]
                put(w, loft([[V(x + u, y, z + v) for u, v in petals] for y in (-0.092, -0.078)], c))
                put(w, ball((x, -0.092, z), (0.010, 0.007, 0.010), "M_FringeOrange", 7, 5))
        put(g, w.transformed(M))
    C.mat_hex("M_FringeOrange", "FF8A2B", 0.85)
    window(T(wx, -D, wz), ww, "M_PlayBlue")
    for s in (-1, 1):
        window(T(s * W, 0, 0.80, (0, 0, s * math.pi / 2)), 0.21, "M_PlayBlue")
    window(T(0, D, 0.80, (0, 0, math.pi)), 0.22, None)

    # door trim follows the opening
    trim = [V(dx + dhw + 0.012, -D - 0.006, 0.0)] + \
        [V(dx + (dhw + 0.012) * math.cos(a), -D - 0.006, dspring + (dhw + 0.012) * math.sin(a)) for a in
         [math.pi * k / 16 for k in range(17)]] + [V(dx - dhw - 0.012, -D - 0.006, 0.0)]
    put(g, C.tube_geo(trim, 0.036, "M_PlayBlue", segs=10))
    put(g, plate(H.heart_outline(0.27), (0, -D - 0.012, 1.55), 0.045, "M_PlayPink", r=0.012))
    # corner posts and skirting
    for sx in (-1, 1):
        for sy in (-1, 1):
            put(g, bbox((0.085, 0.085, he - 0.05), (sx * (W - 0.012), sy * (D - 0.012), (he - 0.05) / 2), "M_PlayWhite", r=0.018))
        put(g, bbox((0.035, 2 * D - 0.10, 0.13), (sx * (W + 0.006), 0, 0.065), "M_PlayGreen", r=0.012))
    x0 = dx + dhw + 0.03
    put(g, bbox((W - 0.04 - x0, 0.035, 0.13), ((W - 0.04 + x0) / 2, -D - 0.006, 0.065), "M_PlayGreen", r=0.012))
    put(g, bbox((2 * W - 0.10, 0.035, 0.13), (0, D + 0.006, 0.065), "M_PlayGreen", r=0.012))
    # floor
    for k in range(6):
        w = (2 * W - 2 * t) / 6
        put(g, H.box((w, 2 * D - 2 * t + 0.02, 0.02), (-W + t + w * (k + 0.5), 0, 0.012), "M_PlayWood" if k % 2 else "M_BunLight"))

    # roof: slab per side, rows of chunky shingles, ridge roll
    ang = math.atan2(rise, W)
    ex = 0.778                                                         # eave x
    for s in (-1, 1):
        d = V(s * math.cos(ang), 0, -math.sin(ang))
        n = V(s * math.sin(ang), 0, math.cos(ang))
        top = V(0, 0, he + rise - 0.006)
        L = ex / math.cos(ang)
        M = Matrix((d, V(0, s, 0), n)).transposed().to_4x4()
        c = top + d * (L / 2 - 0.01) + n * 0.022
        put(g, H.bbox((L, 1.35, 0.044), c, "M_PlayWhite", r=0.014, segs=2, rot=M))
        rows, cols = 5, 6
        rl = (L - 0.02) / rows
        for i in range(rows):
            for j in range(cols + (i % 2)):
                w = 1.38 / cols
                y = -0.69 + w * (j + 0.5) - (w / 2 if i % 2 else 0)
                a, b = max(-0.69, y - w / 2), min(0.69, y + w / 2)
                m = ("M_PlayRed", "M_PlayRedDark")[(i * 2 + j + (i // 2)) % 3 == 0]
                cc = top + d * (0.02 + rl * (i + 0.5) + 0.012) + n * (0.062 + 0.002 * (j % 2)) + V(0, (a + b) / 2, 0)
                tilt = Matrix.Rotation(-0.07 * 1, 4, "Y")
                put(g, H.bbox((rl + 0.035, b - a - 0.006, 0.030), cc, m, r=0.011, segs=1, rot=M @ tilt))
    zr = he + rise + 0.022
    put(g, rod((0, -0.70, zr), (0, 0.70, zr), 0.078, "M_PlayRedDark", 16, e=0.02))
    root = g.to_object("PlayHouse")
    done(root, views=[(0.5, -1.0, 0.3), (-0.9, 0.7, 0.4)])


BUILDERS = {"Grill": build_grill, "PicnicTable": build_picnic_table, "Parasol": build_parasol, "LawnChair": build_lawn_chair,
            "PartyFood": build_party_food, "Cooler": build_cooler, "SwingSet": build_swing_set, "Slide": build_slide,
            "Seesaw": build_seesaw, "Sandbox": build_sandbox, "SpringRider": build_spring_rider, "PlayHouse": build_play_house}

if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    low = {k.lower(): f for k, f in BUILDERS.items()}
    for a in (args or list(BUILDERS)):
        low[a.lower()]()
