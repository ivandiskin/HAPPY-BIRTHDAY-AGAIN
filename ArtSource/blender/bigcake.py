"""BigCake + BigCandle (yard timer cake).
BigCake: giant 2-tier party cake standing on the grass (~1.5 m dia incl. plate, ~0.9 m tall). Glossy glaze
(roughness 0.25) with rounded drips, cream piping borders, rainbow sprinkles. Origin = floor centre, front -Y.
Empties: CandleSlot_01..12 on the top surface (ring r=0.31; 01 at the front-left = -X/-Y, numbering goes
counter-clockwise seen from above: across the front to the right (01..06), then back across the rear (07..12)),
BalloonTie on the plate rim (back-left).
BigCandle: twisted striped party candle, 0.42 m wax + wick (~0.45 m), 0.06 m dia. Root empty at the base,
children Wax (mesh, origin at base), Wick (mesh, origin at wick base), Flame (empty at the wick tip).
Stripe material M_CandleStripe (pink) can be swapped to red in Unity for the "red candle"."""
import sys, os, math, random, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
importlib.reload(C)
import bmesh
from mathutils import Vector, Matrix, noise

RAINBOW = ["M_FringePink", "M_FringeOrange", "M_FringeYellow", "M_FringeGreen", "M_FringeBlue", "M_FringePurple"]


def register_mats():
    for n, h in zip(RAINBOW, ["FF4FA3", "FF8A2B", "FFD23F", "5ED16A", "3FB8F0", "9B5DE5"]):
        C.mat_hex(n, h)
    C.mat_hex("M_CakePlate", "FFF4E8", 0.35)
    C.mat_hex("M_CakePink", "FF9CC2", 0.7)
    C.mat_hex("M_CakeMint", "8EE6CB", 0.7)
    C.mat_hex("M_GlazeWhite", "FFF7EC", 0.25)
    C.mat_hex("M_GlazePink", "FF5DAE", 0.25)
    C.mat_hex("M_Whip", "FFF1DA", 0.55)
    C.mat_hex("M_CandleStripe", "FF4FA3", 0.45)
    C.mat_hex("M_CandleWhite", "FFF6EC", 0.45)


def smooth(ob, angle=50):
    for p in ob.data.polygons:
        p.use_smooth = True
    try:
        ob.data.set_sharp_from_angle(angle=math.radians(angle))
    except Exception as e:
        print("sharp-from-angle:", e)


# ------------------------------------------------------------------ candle
CANDLE_H = 0.42
CANDLE_R = 0.03
WICK_H = 0.032


def candle_geos():
    """Returns (wax Geo, wick Geo, flame point), candle base at the origin."""
    segs = 16
    P = 0.16                     # rise per turn
    sub = 8                      # rows per turn (4 stripes per turn, 2 rows each)
    dz = P / sub
    jmin = -sub - 1
    jmax = int(CANDLE_H / dz) + 2
    wax = C.Geo()
    verts, idx = [], {}
    for j in range(jmin, jmax + 1):
        for k in range(segs):
            a = 2 * math.pi * k / segs
            z = j * dz + P * k / segs
            r = CANDLE_R * (1.07 if j % 2 else 0.97)
            zc = min(max(z, 0.0), CANDLE_H)
            if zc != z:
                r = CANDLE_R * 0.97
            idx[(j, k)] = len(verts)
            verts.append(Vector((math.cos(a) * r, math.sin(a) * r, zc)))

    def vid(j, k):
        if k >= segs:               # helix wraps: (j, segs) == (j + sub, 0)
            return idx.get((j + sub, k - segs))
        return idx.get((j, k))
    faces, mats = [], []
    for j in range(jmin, jmax):
        for k in range(segs):
            q = [vid(j, k), vid(j, k + 1), vid(j + 1, k + 1), vid(j + 1, k)]
            if None in q:
                continue
            zs = [verts[i].z for i in q]
            if max(zs) - min(zs) < 1e-6:
                continue
            faces.append(tuple(q))
            band = (j // 2) % 2
            mats.append("M_CandleStripe" if band == 0 else "M_CandleWhite")
    wax.verts = verts
    wax.faces = faces
    wax.mats = mats
    # orientation: make side faces point outward
    for i, f in enumerate(wax.faces):
        vs = [wax.verts[n] for n in f]
        fn = (vs[1] - vs[0]).cross(vs[2] - vs[0])
        c = sum(vs, Vector()) / len(vs)
        if fn.dot(Vector((c.x, c.y, 0))) < 0:
            wax.faces[i] = tuple(reversed(f))
    # caps: bottom disc + soft melted dome on top (white wax)
    wax.add_geo(C.disc_geo(Vector((0, 0, 0)), Vector((0, 0, -1)), CANDLE_R * 0.97, "M_CandleWhite", segs=segs))
    top = C.bm_lathe([(0.0, CANDLE_H + 0.006), (CANDLE_R * 0.6, CANDLE_H + 0.004), (CANDLE_R * 0.98, CANDLE_H - 0.002),
                      (CANDLE_R * 1.0, CANDLE_H - 0.012)], segs=segs)
    wax.add_geo(C.bm_to_geo(top, "M_CandleWhite"))
    # wick: slightly bent ink string
    w0 = Vector((0, 0, CANDLE_H + 0.002))
    wpts = [w0, w0 + Vector((0.002, 0, WICK_H * 0.5)), w0 + Vector((0.006, 0.001, WICK_H))]
    wick = C.tube_geo(wpts, [0.0032, 0.003, 0.0026], "M_Ink", segs=6)
    flame = wpts[-1] + Vector((0, 0, 0.004))
    return wax, wick, flame


# ------------------------------------------------------------------ cake pieces
def glaze_geo(R, z_top, thick, lens, matname, segs):
    """Glaze cap over a cylinder of radius R with its top at z_top; lens(a) -> drip length below z_top."""
    rows = [  # (radius, z_offset, uses_drip_fraction)
        (0.0, thick, None), (R * 0.35, thick, None), (R * 0.7, thick, None), (R * 0.93, thick * 0.98, None),
        (R + thick * 0.55, thick * 0.75, None), (R + thick * 0.95, thick * 0.2, None),
        (R + thick, 0.0, 0.25), (R + thick, 0.0, 0.5), (R + thick, 0.0, 0.75),
        (R + thick * 0.85, 0.0, 0.95), (R + thick * 0.45, 0.0, 1.0), (R + 0.002, 0.0, 1.0),
    ]
    g = C.Geo()
    verts = []
    ring_idx = []
    for (r, zo, df) in rows:
        if r == 0.0:
            ring_idx.append([len(verts)])
            verts.append(Vector((0, 0, z_top + zo)))
            continue
        ids = []
        for k in range(segs):
            a = 2 * math.pi * k / segs
            L = lens(a) if df is not None else 0.0
            z = z_top + zo - L * (df or 0.0)
            if df == 1.0 and r > R + thick * 0.3:
                z -= thick * 0.35      # rounded drip bulb
            ids.append(len(verts))
            verts.append(Vector((math.cos(a) * r, math.sin(a) * r, z)))
        ring_idx.append(ids)
    faces = []
    for i in range(len(ring_idx) - 1):
        a, b = ring_idx[i], ring_idx[i + 1]
        if len(a) == 1:
            for k in range(segs):
                faces.append((a[0], b[k], b[(k + 1) % segs]))
        else:
            for k in range(segs):
                faces.append((a[k], b[k], b[(k + 1) % segs], a[(k + 1) % segs]))
    g.add(verts, faces, matname)
    # orient: top faces up, side faces outward
    for i, f in enumerate(g.faces):
        vs = [g.verts[n] for n in f]
        fn = (vs[1] - vs[0]).cross(vs[2] - vs[0])
        c = sum(vs, Vector()) / len(vs)
        out = Vector((c.x, c.y, 0)).normalized() if Vector((c.x, c.y)).length > R * 0.95 else Vector((0, 0, 1))
        if Vector((c.x, c.y)).length <= R * 0.95:
            out = Vector((0, 0, 1))
        if fn.dot(out) < 0:
            g.faces[i] = tuple(reversed(f))
    return g


def drip_fn(rng, R, base, n, lmin, lmax, wmin, wmax):
    drips = []
    k = 0
    a = rng.uniform(0, 0.3)
    while a < 2 * math.pi - 0.05 and k < n:
        w = rng.uniform(wmin, wmax) / R          # half-width in radians
        drips.append((a, w, rng.uniform(lmin, lmax)))
        a += w * 2 + rng.uniform(0.01, 0.12) / R + rng.uniform(0.0, 0.05)
        k += 1

    def f(ang):
        L = base
        for (a0, w, l) in drips:
            d = (ang - a0 + math.pi) % (2 * math.pi) - math.pi
            if abs(d) < w:
                L = max(L, base + l * math.sqrt(1 - (d / w) ** 2))
        return L
    return f


def build_cake():
    rng = random.Random(9090)
    C.reset_scene()
    register_mats()
    g = C.Geo()
    # plate: thick rounded cake stand plate on the grass
    g.add_geo(C.bm_to_geo(C.bm_lathe([(0.0, 0.045), (0.7, 0.045), (0.74, 0.05), (0.755, 0.035), (0.745, 0.012),
                                      (0.71, 0.0), (0.0, 0.0)], segs=64), "M_CakePlate"))
    TIERS = [  # radius, z0, height, body, glaze, segs, drip len range
        (0.62, 0.045, 0.455, "M_CakePink", "M_GlazeWhite", 144, (0.06, 0.2)),
        (0.41, 0.5, 0.36, "M_CakeMint", "M_GlazePink", 104, (0.05, 0.15)),
    ]
    THICK = 0.022
    tops = []
    for i, (R, z0, h, body, gl, segs, (lmin, lmax)) in enumerate(TIERS):
        bm = C.bm_lathe([(0.0, z0 + h), (R * 0.98, z0 + h), (R, z0 + h - 0.01), (R * 1.012, z0 + h * 0.5),
                         (R, z0 + 0.01), (R * 0.98, z0), (0.0, z0)], segs=segs // 2)
        g.add_geo(C.bm_to_geo(bm, body))
        lens = drip_fn(rng, R, 0.03, 40, lmin, lmax, 0.035, 0.06)
        g.add_geo(glaze_geo(R, z0 + h, THICK, lens, gl, segs))
        # piped cream border around the foot of the tier
        nb = int(2 * math.pi * R / (0.11 if i == 0 else 0.1))
        rb = 0.05 if i == 0 else 0.045
        for k in range(nb):
            a = 2 * math.pi * k / nb
            p = Vector((math.cos(a) * (R + rb * 0.35), math.sin(a) * (R + rb * 0.35), z0 + rb * 0.75))
            bmb = bmesh.new()
            bmesh.ops.create_icosphere(bmb, subdivisions=2, radius=rb)
            for v in bmb.verts:
                v.co.z *= 0.85
                v.co *= 1 + 0.08 * noise.noise(v.co * 40 + Vector((k, i, 0)))
            g.add_geo(C.bm_to_geo(bmb, "M_Whip").transformed(Matrix.Translation(p) @ Matrix.Rotation(a, 4, "Z")))
            bmb.free()
        tops.append((R, z0 + h + THICK))

    # sprinkles: on the exposed glaze ring of the bottom tier and all over the top
    def sprinkle(p, yaw):
        s = C.bm_to_geo(C.prim_cone(0.0095, 0.0095, 0.058, segs=6), rng.choice(RAINBOW))
        M = Matrix.Translation(p) @ Matrix.Rotation(yaw, 4, "Z") @ Matrix.Rotation(math.radians(90), 4, "Y") @ \
            Matrix.Translation((0, 0, -0.029))
        g.add_geo(s.transformed(M))
    R0, ztop0 = tops[0]
    R1, ztop1 = tops[1]
    for k in range(70):
        a = rng.uniform(0, 2 * math.pi)
        r = rng.uniform(R1 + 0.06, R0 - 0.03)
        sprinkle(Vector((math.cos(a) * r, math.sin(a) * r, ztop0 + 0.008)), rng.uniform(0, 6.28))
    for k in range(55):
        a = rng.uniform(0, 2 * math.pi)
        r = math.sqrt(rng.random()) * (R1 - 0.03)
        if abs(r - 0.31) < 0.045:
            continue
        sprinkle(Vector((math.cos(a) * r, math.sin(a) * r, ztop1 + 0.008)), rng.uniform(0, 6.28))

    root = g.to_object("BigCake")
    smooth(root, 50)
    slots = []
    for i in range(12):
        a = math.radians(195 + 30 * i)
        p = Vector((math.cos(a) * 0.31, math.sin(a) * 0.31, ztop1))
        slots.append(C.empty("CandleSlot_%02d" % (i + 1), p, parent=root, size=0.05))
    ta = math.radians(150)
    C.empty("BalloonTie", Vector((math.cos(ta) * 0.715, math.sin(ta) * 0.715, 0.05)), parent=root, size=0.05)
    C.finish_asset(root, views=[(0.0, -1.0, 0.35), (0.6, -1.0, 0.9), (0.0, 0.0, 1.0)])

    # extra preview (not exported): cake with the 12 candles in their slots
    wax, wick, flame = candle_geos()
    pc = C.Geo()
    for s in slots:
        p = C.world_loc(s)
        pc.add_geo(wax, Matrix.Translation(p))
        pc.add_geo(wick, Matrix.Translation(p))
    pob = pc.to_object("PreviewCandles")
    smooth(pob, 60)
    C.render_contact_sheet([{"objs": [root, pob], "dir": (0.0, -1.0, 0.3)},
                            {"objs": [root, pob], "dir": (0.6, -1.0, 0.8)}],
                           C.RENDER_DIR + "/BigCake_WithCandles.png", res=600)


def build_candle():
    C.reset_scene()
    register_mats()
    wax, wick, flame = candle_geos()
    root = C.empty("BigCandle", (0, 0, 0), size=0.05)
    wob = wax.to_object("Wax", parent=root)
    smooth(wob, 60)
    wick.to_object("Wick", parent=root, origin=Vector((0, 0, CANDLE_H + 0.002)))
    C.empty("Flame", flame, parent=root, size=0.02)
    C.finish_asset(root, views=[(0.0, -1.0, 0.15), (0.5, -1.0, 0.8)])


if __name__ == "__main__":
    build_cake()
    build_candle()
