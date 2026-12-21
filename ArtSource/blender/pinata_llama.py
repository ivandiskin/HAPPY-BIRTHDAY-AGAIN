"""Pinata_Llama: rainbow crepe-fringe llama (4 legs, long upright neck, pink ears, googly eyes with lashes,
fringe tail). Profile faces Blender -Y, head points +X (like Pinata_Donkey). Origin = rope point above the back,
all geometry below Z=0, belly ~0.55 below the origin.
Also builds Pinata_Llama_Scraps: the smashed llama lying flat on the floor (origin on the floor).

Fringe rows are aligned to one global height grid so the rainbow stripes run continuously across body,
neck, head and legs (order top->bottom: pink, orange, yellow, green, blue, purple, repeat)."""
import sys, os, math, random, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
importlib.reload(C)
from mathutils import Vector, Matrix, noise

RAINBOW = ["M_FringePink", "M_FringeOrange", "M_FringeYellow", "M_FringeGreen", "M_FringeBlue", "M_FringePurple"]
for _n, _h in zip(RAINBOW, ["FF4FA3", "FF8A2B", "FFD23F", "5ED16A", "3FB8F0", "9B5DE5"]):
    C.mat_hex(_n, _h)

ROW = 0.026          # fringe row step (= one rainbow band)
ZTOP = 0.0           # global row grid reference
J = 0.004

BODY_C = Vector((-0.03, 0.0, -0.44))
BODY_R = (0.25, 0.135, 0.12)
NECK0 = BODY_C + Vector((0.19, 0.0, 0.03))
NECK1 = Vector((0.245, 0.0, -0.19))
HEAD_C = Vector((0.27, 0.0, -0.165))
MUZ_C = HEAD_C + Vector((0.085, 0.0, -0.022))


def rainbow_rows(part, step=ROW):
    """row_phase + colour function so rows of this part sit on the global grid and get the global colour."""
    hmax = max(v.co.z for v in part.bm.verts)
    n = math.ceil((ZTOP - hmax) / step + 0.35)
    h0 = ZTOP - n * step
    phase = (hmax - h0) / step - 0.35

    def col(row, rng):
        return RAINBOW[(n + row) % len(RAINBOW)]
    return phase, col


def build(rng):
    """Returns (parts, items, refs) of an intact llama (no damage)."""
    parts = []

    def add(bm, matname, name):
        C.bm_jitter(bm, J, rng)
        p = C.Part(bm, matname, name=name)
        parts.append(p)
        return p

    body = add(C.bm_ellipsoid(BODY_C, BODY_R, rot=(0, math.radians(-2), 0), segs=18, rings=12), "M_FringePink", "body")
    legs = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            top = BODY_C + Vector((sx * 0.155 + rng.uniform(-0.008, 0.008), sy * 0.068, -0.04))
            bot = top + Vector((sx * 0.018 + rng.uniform(-0.01, 0.01), sy * 0.016, -0.37 + rng.uniform(-0.006, 0.006)))
            legs.append(add(C.bm_between(top, bot, 0.05, 0.043, segs=10), "M_FringeBlue", "leg"))
    neck = add(C.bm_between(NECK0, NECK1, 0.078, 0.062, segs=12), "M_FringeYellow", "neck")
    head = add(C.bm_ellipsoid(HEAD_C, (0.085, 0.072, 0.068), rot=(0, math.radians(12), 0), segs=14, rings=10),
               "M_FringeOrange", "head")
    muzzle = add(C.bm_ellipsoid(MUZ_C, (0.062, 0.058, 0.048), rot=(0, math.radians(10), 0), segs=12, rings=8),
                 "M_Cream", "muzzle")

    items = []
    fr = dict(row_step=ROW, strip_w=(0.022, 0.032), strip_l=(0.04, 0.058), curl=0.14)
    for p in [body, neck, head] + legs:
        ph, col = rainbow_rows(p)
        items += C.add_fringe(p, parts, rng, col, row_phase=ph, drop_low=0.03 if p in legs else 0.0, **fr)
    items += C.add_fringe(muzzle, parts, rng, ["M_Cream"], row_step=0.022, strip_w=(0.02, 0.03),
                          strip_l=(0.025, 0.04), curl=0.12)

    # hooves
    for lg in legs:
        zs = [v.co.z for v in lg.bm.verts]
        low = [v.co for v in lg.bm.verts if v.co.z < min(zs) + 0.005]
        c = sum(low, Vector()) / len(low)
        g = C.bm_to_geo(C.prim_cone(0.05, 0.046, 0.034, segs=10), "M_Ink")
        items.append(C.Item(c, g.transformed(Matrix.Translation(c + Vector((0, 0, -0.012))))))

    # tall pink ears (flattened, slightly banana-curved) with a cream inner patch on the outward side
    for sy in (-1, 1):
        base = HEAD_C + Vector((-0.035, sy * 0.036, 0.05))
        tip = Vector((base.x - 0.03 + rng.uniform(-0.005, 0.005), sy * 0.07, -0.012))
        axis = (tip - base).normalized()
        L = (tip - base).length
        R0, R1, FL = 0.032, 0.006, 0.45

        def shape(p, f):
            return p + Vector((0.018 * math.sin(f * math.pi), 0, 0))  # banana curve forward
        bm = C.bm_between(base, tip, R0, R1, segs=8)
        for v in bm.verts:
            rel = v.co - base
            along = axis * rel.dot(axis)
            perp = rel - along
            perp.y *= FL
            v.co = shape(base + along + perp, rel.dot(axis) / L)
        ear = C.bm_to_geo(bm, "M_FringePink")
        side = Vector((0, 1, 0)) - axis * axis.y  # outward (y) direction orthogonal to the ear axis
        side = side.normalized() * sy
        wdir = axis.cross(side).normalized()
        verts = []
        rows = 5
        for i in range(rows + 1):
            f = 0.12 + 0.72 * i / rows
            r = R0 + (R1 - R0) * f
            c = shape(base + axis * L * f, f) + side * (r * FL + 0.0015)
            w = r * 0.62 * (1.0 if 0 < i < rows else 0.55)
            verts += [c - wdir * w, c + wdir * w]
        faces = [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(rows)]
        inner = C.Geo().add(verts, faces, "M_Cream")
        fv = inner.verts
        if (fv[1] - fv[0]).cross(fv[2] - fv[0]).dot(side) < 0:
            inner.faces = [tuple(reversed(f)) for f in inner.faces]
        ear.add_geo(inner)
        items.append(C.Item(base.lerp(tip, 0.45), ear, "ear"))

    # fluffy topknot between the ears (upright strips)
    for k in range(7):
        p = HEAD_C + Vector((-0.005 + rng.uniform(-0.02, 0.02), rng.uniform(-0.02, 0.02), 0.062))
        d = Vector((rng.uniform(-0.4, 0.3), rng.uniform(-0.4, 0.4), 1)).normalized()
        g = C.double_sided(C.strip_geo(p, Vector((0, -1, 0)), d, rng.uniform(0.02, 0.028), rng.uniform(0.04, 0.06),
                                       RAINBOW[k % 6], rng, curl=0.1))
        items.append(C.Item(p, g, "topknot"))

    # fringe tail: bunch of streamers from the rump, sweeping back and down
    TAIL = BODY_C + Vector((-0.245, 0, 0.04))
    for k in range(7):
        d = Vector((-0.55 + rng.uniform(-0.15, 0.15), rng.uniform(-0.25, 0.25), -1)).normalized()
        nrm = Vector((0, -1, 0)) if k % 2 else Vector((0.3, -1, 0))
        nrm = (nrm - d * nrm.dot(d)).normalized()
        g = C.double_sided(C.strip_geo(TAIL + Vector((0, rng.uniform(-0.015, 0.015), rng.uniform(-0.01, 0.01))),
                                       nrm, d, rng.uniform(0.022, 0.03), rng.uniform(0.14, 0.2),
                                       RAINBOW[k % 6], rng, curl=0.1, segs=4))
        items.append(C.Item(TAIL, g, "tail"))

    # face: big googly eyes with lashes, nostrils, smile
    bvh = C.body_bvh(parts)
    face = C.Geo()
    for sy in (-1, 1):
        hit, n = C.surface_hit(bvh, HEAD_C + Vector((0.025, 0, 0.012)), (0.3, sy, 0.12))
        size = 0.031 if sy < 0 else 0.029
        face.add_geo(C.googly_eye(hit, n, size, rng, lift=0.022))
        c = hit + n * 0.022
        t, b, _ = C.frame(n)
        for a in (55, 80, 105, 130):
            ar = math.radians(a)
            rim = c + (t * math.cos(ar) * (-sy) + b * math.sin(ar)) * size * 0.95 + n * 0.004
            out = (t * math.cos(ar) * (-sy) + b * math.sin(ar)).normalized()
            face.add_geo(C.tube_geo([rim, rim + out * 0.016 + n * 0.004 + b * 0.004], [0.0028, 0.0012], "M_Ink", segs=4))
        hit, n = C.surface_hit(bvh, MUZ_C + Vector((0.035, 0, 0.012)), (0.55, sy * 0.6, 0.2))
        face.add_geo(C.disc_geo(hit + n * 0.016, n, 0.008, "M_Ink", segs=6))
        smile = [MUZ_C + Vector((0.045 - 0.03 * math.cos(a), 0, -0.028 + 0.011 * math.sin(a) - 0.008 * math.cos(a)))
                 for a in [i * math.pi / 6 for i in range(7)]]
        face.add_geo(C.surface_curve(bvh, smile, (0, sy, 0), 0.015, 0.0035))
    items.append(C.Item(MUZ_C, face, "face"))

    refs = dict(body=body, legs=legs, neck=neck, head=head, muzzle=muzzle, bvh=bvh)
    return parts, items, refs


def build_pinata():
    rng = random.Random(4242)
    C.reset_scene()
    parts, items, refs = build(rng)
    bvh = refs["bvh"]
    # rope harness: twine from the back up to the rope point
    back_top = BODY_C + Vector((0.0, 0, BODY_R[2] + 0.005))
    loop_top = Vector((0.0, 0.0, -0.006))
    items.append(C.Item(back_top, C.twine([back_top + Vector((-0.1, 0, -0.012)), loop_top,
                                           back_top + Vector((0.09, 0, -0.004))], 0.0035), "twine"))

    d1, d2, d3 = C.Geo(), C.Geo(), C.Geo()
    for c, dv in [(BODY_C, (-0.4, -1, 0.4)), (BODY_C, (0.5, 1, 0.1)), (HEAD_C, (0.1, -1, 0.5)),
                  (BODY_C, (-0.9, -0.3, -0.1)), (NECK0.lerp(NECK1, 0.5), (0.3, 1, 0))]:
        hit, n = C.surface_hit(bvh, c, dv)
        d1.add_geo(C.crumple_patch(hit, n, rng.uniform(0.04, 0.055), rng.choice(RAINBOW), rng))
    for c, dv in [(BODY_C + Vector((0.05, 0, 0)), (0.0, -1, 0.05)), (BODY_C + Vector((-0.09, 0, 0)), (0, 1, -0.1))]:
        hit, n = C.surface_hit(bvh, c, dv)
        d2.add_geo(C.torn_hole(hit, n, 0.045, rng))
        d2.add_geo(C.candies_in_hole(hit + n * 0.01, n, rng, count=4, size=0.045))
    hit, n = C.surface_hit(bvh, BODY_C + Vector((0.08, 0, 0)), (0.1, -1, -0.7))
    d3.add_geo(C.peeled_flap(hit, n, rng, outer_mat="M_FringeGreen", w=0.1, l=0.14))
    hit, n = C.surface_hit(bvh, BODY_C + Vector((-0.1, 0, 0)), (0.0, 1, -0.6))
    d3.add_geo(C.peeled_flap(hit, n, rng, outer_mat="M_FringeBlue", w=0.09, l=0.12))
    for c, dv in [(NECK0.lerp(NECK1, 0.5), (0.2, -1, 0.2)), (BODY_C, (-0.6, -0.8, 0.5)), (BODY_C, (0.4, 0.8, 0.6))]:
        hit, n = C.surface_hit(bvh, c, dv)
        d3.add_geo(C.fringe_tuft(hit, n, rng, colors=RAINBOW, count=7))

    return C.pinata_pipeline("Llama", parts, items, [d1, d2, d3], n_pieces=12, candy_point=BODY_C, rng=rng,
                             thickness=0.012, side_dir=(1.0, -0.3, 0.1))


# ------------------------------------------------------------------ scraps
def xform_geo(g, fn):
    out = C.Geo()
    out.verts = [fn(Vector(v)) for v in g.verts]
    out.faces = list(g.faces)
    out.mats = list(g.mats)
    return out


def build_scraps():
    rng = random.Random(777)
    C.reset_scene()
    parts, items, refs = build(rng)
    body, legs, neck, head, muzzle = refs["body"], refs["legs"], refs["neck"], refs["head"], refs["muzzle"]
    out = C.Geo()

    # --- 1. burst body shell: keep the lower/back part of the body, jagged rim, cardboard inside
    import bmesh
    bm = body.bm.copy()
    cut_no = Vector((0.15, -1.0, 0.45)).normalized()
    cut_co = BODY_C + cut_no * 0.095
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-6,
                           plane_co=cut_co, plane_no=cut_no, clear_outer=True)
    bm.normal_update()
    for e in bm.edges:
        if e.is_boundary:
            for v in e.verts:
                if not v.tag:
                    v.tag = True
                    v.co += cut_no * rng.uniform(-0.035, 0.03) + v.normal * rng.uniform(-0.006, 0.006)
    for f in bm.faces:
        f.material_index = 0
    C.shellify(bm, 0.012, 1)
    bm.verts.index_update()
    shell = C.Geo()
    shell.verts = [v.co.copy() for v in bm.verts]
    for f in bm.faces:
        shell.faces.append(tuple(v.index for v in f.verts))
        shell.mats.append("M_FringePink" if f.material_index == 0 else "M_Cardboard")
    bm.free()
    for it in items:
        if it.kind == "fringe" and (it.anchor - cut_co).dot(cut_no) < -0.01:
            # only strips that belong to the body surface and lie on the kept side
            loc, nrm, idx, dist = body.bvh.find_nearest(it.anchor)
            if dist < 0.01:
                shell.add_geo(it.geo)

    def squash_body(p):
        q = p - BODY_C
        q = Matrix.Rotation(math.radians(-72), 3, "X") @ q
        q.z *= 0.62
        q += Vector((noise.noise(p * 14.0), noise.noise(p * 14.0 + Vector((5, 1, 2))), noise.noise(p * 14 + Vector((9, 3, 1))))) * 0.012
        return q + Vector((0.0, 0.05, 0.0))
    out.add_geo(xform_geo(shell, squash_body))

    # --- 2. neck + head chunk lying on its side (-Y side with one googly eye facing up)
    hn = C.Geo()
    for p in (neck, head, muzzle):
        hn.add_geo(p.geo())
    for it in items:
        if it.kind in ("ear", "face", "topknot") or (it.kind == "fringe" and (
                (neck.bvh.find_nearest(it.anchor)[3] or 1) < 0.01 or (head.bvh.find_nearest(it.anchor)[3] or 1) < 0.01
                or (muzzle.bvh.find_nearest(it.anchor)[3] or 1) < 0.01)):
            hn.add_geo(it.geo)
    hc = HEAD_C.lerp(NECK0, 0.4)
    Rh = Matrix.Rotation(math.radians(-90), 3, "X")
    Rz = Matrix.Rotation(math.radians(28), 3, "Z")

    def lay_head(p):
        q = Rz @ (Rh @ (p - hc))
        q.z *= 0.8
        return q + Vector((0.42, -0.24, 0.0))
    out.add_geo(xform_geo(hn, lay_head))

    # --- 3. two detached legs lying around
    for li, (lg, pos, yaw) in enumerate(((legs[0], Vector((-0.45, -0.22, 0)), 70), (legs[3], Vector((0.02, -0.42, 0)), -20))):
        g = lg.geo()
        for it in items:
            if it.kind == "fringe" and (lg.bvh.find_nearest(it.anchor)[3] or 1) < 0.01:
                g.add_geo(it.geo)
        cen = g.centroid()
        R = Matrix.Rotation(math.radians(yaw), 3, "Z") @ Matrix.Rotation(math.radians(88), 3, "X")

        def lay_leg(p, cen=cen, R=R, pos=pos):
            return R @ (p - cen) + pos
        out.add_geo(xform_geo(g, lay_leg))

    # --- 4. loose torn fringe strips + crumpled paper + cardboard shards on the floor
    up = Vector((0, 0, 1))
    for k in range(130):
        a = rng.uniform(0, 2 * math.pi)
        r = 0.2 + rng.random() ** 1.6 * 0.5
        p = Vector((math.cos(a) * r * 1.25, math.sin(a) * r, 0.0))
        d = Vector((math.cos(rng.uniform(0, 6.28)), math.sin(rng.uniform(0, 6.28)), 0)).normalized()
        n = (up + Vector((rng.uniform(-0.2, 0.2), rng.uniform(-0.2, 0.2), 0))).normalized()
        d = (d - n * d.dot(n)).normalized()
        g = C.strip_geo(p, n, d, rng.uniform(0.026, 0.04), rng.uniform(0.05, 0.11), rng.choice(RAINBOW), rng,
                        curl=rng.uniform(0.05, 0.4), segs=3)
        out.add_geo(C.double_sided(g))
    for k in range(9):
        a = rng.uniform(0, 2 * math.pi)
        r = rng.uniform(0.25, 0.6)
        p = Vector((math.cos(a) * r * 1.1, math.sin(a) * r, 0.0))
        out.add_geo(C.crumple_patch(p, up, rng.uniform(0.035, 0.06), rng.choice(RAINBOW + ["M_Cardboard"]), rng,
                                    lift=0.012))
    for k in range(6):
        a = rng.uniform(0, 2 * math.pi)
        r = rng.uniform(0.25, 0.6)
        c = Vector((math.cos(a) * r, math.sin(a) * r * 0.9, 0.008))
        outline = []
        nv = 6
        for i in range(nv):
            aa = 2 * math.pi * i / nv + rng.uniform(-0.3, 0.3)
            outline.append(c + Vector((math.cos(aa), math.sin(aa), 0)) * rng.uniform(0.03, 0.07))
        out.add_geo(C.slab_geo(outline, up, 0.01, rng.choice(RAINBOW), back_mat="M_Cardboard"))
    for k in range(4):
        a = rng.uniform(0, 2 * math.pi)
        p = Vector((math.cos(a) * 0.35, math.sin(a) * 0.3, 0.0))
        out.add_geo(C.fringe_tuft(p, up, rng, colors=RAINBOW, count=5, length=(0.04, 0.08), lift=0.006))

    # drop everything onto the floor (min z = 0.002) and ensure nothing sinks below 0
    zmin = min(v.z for v in out.verts)
    out.verts = [Vector((v.x, v.y, max(v.z - zmin + 0.002, 0.002))) for v in out.verts]
    root = out.to_object("Pinata_Llama_Scraps")
    C.finish_asset(root, views=[(0.35, -1.0, 0.9), (0.0, -0.05, 1.0)])
    return root


if __name__ == "__main__":
    build_pinata()
    build_scraps()
