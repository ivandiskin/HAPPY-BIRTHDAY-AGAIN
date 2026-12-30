"""Trailer story props (BRIEF_trailer.md, group B): three abandoned costume mascots for the locked shed,
the chair, bare bulb, toy horn, padlock, and the stairs / black door of the final shot.

Usage: blender --background --factory-startup --python trailer_story.py [-- Name1 Name2 ...]
Fronts face Blender -Y (Unity +Z). Plush bodies: overlapping blobs -> voxel remesh -> dents + lumps -> decimate;
patches, eyes, stitches and rope are then projected onto the final surface, so nothing floats or cuts through."""
import sys
sys.dont_write_bytecode = True
import os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import bmesh
import common as C
import charkit as K
from mathutils import Vector, Matrix, noise
from mathutils.bvhtree import BVHTree

V = Vector
UP = V((0, 0, 1))
FRONT = V((0, -1, 0))

COLS = {
    "M_PlushMint": ("86CDB0", 0.95), "M_PlushMintDark": ("5FA98F", 0.95),
    "M_PlushCoral": ("E9785F", 0.95), "M_PlushCoralDark": ("BF5548", 0.95),
    "M_PlushLilac": ("B196D8", 0.95), "M_PlushLilacDark": ("8568B8", 0.95),
    "M_PlushCream": ("F0E2C4", 0.95), "M_PlushPink": ("EE9AA6", 0.95),
    "M_PatchYellow": ("F0BC45", 0.9), "M_PatchBlue": ("5E9CC9", 0.9), "M_PatchRed": ("D9545E", 0.9),
    "M_Thread": ("3A2A2E", 0.8), "M_EyeRim": ("3D2F36", 0.8),
    "M_GlassAmber": ("E8952E", 0.12), "M_GlassTeal": ("35A79C", 0.12), "M_GlassLime": ("C5CF3F", 0.12),
    "M_GlassPupil": ("17121A", 0.08), "M_GlassGlint": ("FFFFFF", 0.2),
    "M_NoseDark": ("5A3340", 0.4),
    "M_Rope": ("D9B777", 0.95), "M_RopeDark": ("A98348", 0.95),
    "M_ChairWood": ("C48A50", 0.8), "M_ChairWoodDark": ("9A6535", 0.8),
    "M_Metal": ("8D939C", 0.35), "M_Cable": ("2E2A30", 0.6), "M_Brass": ("E0AC3E", 0.35),
    "M_BrassDark": ("B07F28", 0.4),
    "M_HornWhite": ("FFF7EA", 0.6),
    "M_StairWhite": ("FBFAF6", 0.8), "M_StairShade": ("DDE3F0", 0.85),
    "M_DoorBlack": ("17141B", 0.45), "M_DoorBlackPanel": ("29242F", 0.5), "M_Void": ("000000", 1.0),
}


def start():
    C.reset_scene()
    K.register_mats()
    for n, (h, r) in COLS.items():
        C.mat_hex(n, h, r)
    C.mat_hex("M_BulbGlow", "FFE9AE", 0.2, emission="FFDC8A")
    bpy.context.scene.view_settings.exposure = 0.75     # Workbench studio light is dim; previews only


def finish(root, views, res=520, extra=None):
    """Save, export, render. extra: function -> list of extra view dicts, built after the export."""
    objs = C.hierarchy(root)
    lo, hi = C.asset_bounds(objs)
    print("ASSET %s tris=%d lo=(%.3f %.3f %.3f) hi=(%.3f %.3f %.3f)" % (root.name, C.tri_count(objs), *lo, *hi))
    for o in objs:
        print("   %-12s %-5s at (%.3f %.3f %.3f) tris=%d" % (o.name, o.type, *C.world_loc(o), C.tri_count([o])))
    check_volumes(objs)
    C.save_blend(root.name)
    C.export_fbx(root)
    meshes = [o for o in objs if o.type == "MESH"]
    sheet = [{"objs": meshes, "dir": d} for d in views]
    if extra:
        sheet += extra(meshes)
    C.render_contact_sheet(sheet, C.RENDER_DIR + "/" + root.name + ".png", res=res)


def check_volumes(objs):
    """Every closed shell must have a positive signed volume (= outward normals)."""
    for o in objs:
        if o.type != "MESH":
            continue
        bm = bmesh.new()
        bm.from_mesh(o.data)
        seen, bad = set(), 0
        for f0 in bm.faces:
            if f0 in seen:
                continue
            stack, comp = [f0], []
            seen.add(f0)
            while stack:
                f = stack.pop()
                comp.append(f)
                for e in f.edges:
                    for g in e.link_faces:
                        if g not in seen:
                            seen.add(g)
                            stack.append(g)
            if any(len(e.link_faces) != 2 for f in comp for e in f.edges):
                continue
            c = comp[0].verts[0].co
            vol = 0.0
            for f in comp:
                vs = [v.co - c for v in f.verts]
                for k in range(1, len(vs) - 1):
                    vol += vs[0].dot(vs[k].cross(vs[k + 1]))
            if vol < -1e-12:
                bad += 1
        if bad:
            print("   WARNING inverted shells in", o.name, bad)
        bm.free()


# ==================================================================== plush toolkit
def blob(g, center, radii, rot=(0, 0, 0), segs=20, rings=12):
    if not isinstance(radii, (tuple, list)):
        radii = (radii,) * 3
    g.add_geo(C.bm_to_geo(C.bm_ellipsoid(V(center), radii, rot, segs, rings), "M_Main"))


def limb(g, pts, radii, flat=None):
    """Chain of overlapping balls along a polyline. flat: (matrix3, (a, b, c)) squashes every ball."""
    pts = [V(p) for p in pts]
    for i in range(len(pts) - 1):
        a, b = pts[i], pts[i + 1]
        n = max(2, int((b - a).length / (min(radii[i], radii[i + 1]) * 0.3)))
        for k in range(n + (i == len(pts) - 2)):
            f = k / n
            r = radii[i] + (radii[i + 1] - radii[i]) * f
            bm = C.prim_sphere(1.0, 14, 10)
            m = Matrix.Diagonal((r, r, r, 1))
            if flat:
                m = flat[0].to_4x4() @ Matrix.Diagonal((r * flat[1][0], r * flat[1][1], r * flat[1][2], 1))
            C.bm_apply(bm, Matrix.Translation(a.lerp(b, f)) @ m)
            g.add_geo(C.bm_to_geo(bm, "M_Main"))
            bm.free()


def _bm_from_modifier(bm, setup):
    me = bpy.data.meshes.new("tmp")
    bm.to_mesh(me)
    ob = bpy.data.objects.new("tmp", me)
    bpy.context.scene.collection.objects.link(ob)
    setup(ob)
    dg = bpy.context.evaluated_depsgraph_get()
    dg.update()
    me2 = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    out = bmesh.new()
    out.from_mesh(me2)
    bpy.data.objects.remove(ob)
    bpy.data.meshes.remove(me)
    bpy.data.meshes.remove(me2)
    return out


def _keep_biggest(bm):
    """Drop inner islands left by the voxel remesh."""
    comps, seen = [], set()
    for v0 in bm.verts:
        if v0 in seen:
            continue
        stack, comp = [v0], []
        seen.add(v0)
        while stack:
            v = stack.pop()
            comp.append(v)
            for e in v.link_edges:
                w = e.other_vert(v)
                if w not in seen:
                    seen.add(w)
                    stack.append(w)
        comps.append(comp)
    comps.sort(key=len, reverse=True)
    for c in comps[1:]:
        bmesh.ops.delete(bm, geom=c, context="VERTS")


def fuse(g, matname, tris, voxel=0.013, smooth=5, lump=0.006, dents=(), deform=None, seed=0.0):
    """Union of blobs -> one plush shell (C.Part). dents: (center, radius, push vector)."""
    src = C.geo_to_bm(g)

    def rm(ob):
        m = ob.modifiers.new("r", "REMESH")
        m.mode = "VOXEL"
        m.voxel_size = voxel
    bm = _bm_from_modifier(src, rm)
    src.free()
    _keep_biggest(bm)
    for _ in range(smooth):
        bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.normal_update()
    off = V((seed, seed * 1.7, -seed))
    new = []
    for v in bm.verts:
        p = v.co.copy()
        n1 = noise.noise(p * 8.0 + off)
        n2 = noise.noise(p * 19.0 - off)
        p += v.normal * (lump * n1 * 1.5 + lump * 0.6 * n2)
        for c, r, push in dents:
            d = (v.co - V(c)).length / r
            if d < 1:
                p += V(push) * (1 - d * d) ** 2
        new.append(p)
    for v, p in zip(bm.verts, new):
        v.co = deform(p) if deform else p
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    ratio = tris / len(bm.faces)

    def dec(ob):
        m = ob.modifiers.new("d", "DECIMATE")
        m.ratio = ratio
    out = _bm_from_modifier(bm, dec)
    bm.free()
    bmesh.ops.recalc_face_normals(out, faces=out.faces[:])
    return C.Part(out, matname)


def hit(bvh, p, n, dist=3.0):
    """First surface point met when coming from p + n*dist along -n (nearest point as a fallback)."""
    n = V(n).normalized()
    loc, nrm, _, _ = bvh.ray_cast(V(p) + n * dist, -n, dist * 2 + 1)
    if loc is None:
        loc, nrm, _, _ = bvh.find_nearest(V(p))
    if nrm.dot(n) < 0:
        nrm = (nrm - n * nrm.dot(n) * 1.02).normalized()
    return loc, nrm


def ellipse(a, b, n=22, wob=0.0, rng=None, power=1.0):
    out = []
    for k in range(n):
        t = 2 * math.pi * k / n
        s = 1 + (rng.uniform(-wob, wob) if rng else 0)
        c, d = math.cos(t), math.sin(t)
        out.append((a * s * math.copysign(abs(c) ** power, c), b * s * math.copysign(abs(d) ** power, d)))
    return out


def rrect(a, b, rng, wob=0.06, rot=0.0, n=16):
    """Hand-cut square-ish patch outline."""
    pts = ellipse(a, b, n, wob, rng, power=0.5)
    c, s = math.cos(rot), math.sin(rot)
    return [(x * c - y * s, x * s + y * c) for x, y in pts]


def star(r1, r2, rot=0.0, sub=2):
    """Star outline with slightly rounded tips."""
    raw = []
    for k in range(10):
        a = math.pi / 2 + rot + k * math.pi / 5
        r = r1 if k % 2 == 0 else r2
        raw.append(V((math.cos(a) * r, math.sin(a) * r)))
    pts = []
    for k in range(10):
        a, b = raw[k], raw[(k + 1) % 10]
        if k % 2 == 0:
            z = raw[k - 1]
            pts += [a.lerp(z, 0.13), a * 0.96, a.lerp(b, 0.13)]
        else:
            pts.append(a)
        for j in range(1, sub):
            pts.append(a.lerp(b, 0.13 + 0.87 * j / sub if k % 2 == 0 else j / sub * 0.87))
    return [(p.x, p.y) for p in pts]


def panel(bvh, center, direction, outline, mat, lift=0.008, up=UP, stitch=None, stitch_n=14, dist=3.0,
          stitch_len=0.022, sew_r=0.0028):
    """Puffy sewn-on felt panel following the surface. Its rim is tucked below the surface."""
    t, b, n = C.frame(direction, up)
    c = V(center)
    c0, n0 = hit(bvh, c, n, dist)
    verts = [c0 + n0 * lift]
    steps = [(0.5, 1.0), (0.85, 0.95), (1.0, -0.45)] if len(outline) < 13 else [(0.4, 1.0), (0.78, 1.0), (0.94, 0.75), (1.0, -0.45)]
    k = len(outline)
    rim = []
    for f, h in steps:
        for (u, w) in outline:
            p, nn = hit(bvh, c + (t * u + b * w) * f, n, dist)
            verts.append(p + nn * lift * h)
            if f == 1.0:
                rim.append((p, nn))
    faces = [(0, 1 + i, 1 + (i + 1) % k) for i in range(k)]
    for s in range(len(steps) - 1):
        a = 1 + s * k
        for i in range(k):
            j = (i + 1) % k
            faces.append((a + i, a + k + i, a + k + j, a + j))
    g = C.Geo().add(verts, faces, mat)
    if (verts[1] - verts[0]).cross(verts[2] - verts[0]).dot(n) < 0:
        g.faces = [tuple(reversed(f)) for f in g.faces]
    if stitch:
        # evenly spaced dashes across the rim
        per = [0.0]
        for i in range(k):
            per.append(per[-1] + (rim[(i + 1) % k][0] - rim[i][0]).length)
        for s in range(stitch_n):
            d = per[-1] * (s + 0.5) / stitch_n
            i = max(j for j in range(k) if per[j] <= d)
            f = (d - per[i]) / max(1e-6, per[i + 1] - per[i])
            p = rim[i][0].lerp(rim[(i + 1) % k][0], f)
            nn = rim[i][1].lerp(rim[(i + 1) % k][1], f).normalized()
            inward = (c0 - p)
            inward = (inward - nn * inward.dot(nn)).normalized()
            a = p + inward * stitch_len * 0.62 + nn * (lift * 0.95 + sew_r * 0.4)
            m = p + inward * stitch_len * 0.1 + nn * (lift * 0.75 + sew_r * 0.4)
            q, qn = hit(bvh, p - inward * stitch_len * 0.38, nn, 0.05)
            g.add_geo(C.tube_geo([a, m, q + qn * sew_r * 0.2], sew_r * 1.15, stitch, segs=3))
    return g


def cap(center, radius, axis, ang, mat, segs=20, rings=5):
    """Spherical cap (open below)."""
    prof = [(math.sin(ang * i / rings) * radius, math.cos(ang * i / rings) * radius) for i in range(rings + 1)]
    m = C.orient(center, axis)
    g = C.Geo()
    verts = [m @ V((0, 0, radius))]
    for r, z in prof[1:]:
        for k in range(segs):
            a = 2 * math.pi * k / segs
            verts.append(m @ V((math.cos(a) * r, math.sin(a) * r, z)))
    faces = [(0, 1 + k, 1 + (k + 1) % segs) for k in range(segs)]
    for i in range(rings - 1):
        a = 1 + i * segs
        for k in range(segs):
            j = (k + 1) % segs
            faces.append((a + k, a + segs + k, a + segs + j, a + j))
    return g.add(verts, faces, mat)


def ring_tube(points, radius, mat, segs=6):
    """Closed tube through a loop of points."""
    pts = [V(p) for p in points]
    k = len(pts)
    cen = sum(pts, V()) / k
    verts, faces = [], []
    for i in range(k):
        t = (pts[(i + 1) % k] - pts[i - 1]).normalized()
        o = pts[i] - cen
        o = (o - t * o.dot(t)).normalized()
        b = t.cross(o)
        for s in range(segs):
            a = 2 * math.pi * s / segs
            verts.append(pts[i] + (o * math.cos(a) + b * math.sin(a)) * radius)
    for i in range(k):
        j = (i + 1) % k
        for s in range(segs):
            u = (s + 1) % segs
            faces.append((i * segs + s, i * segs + u, j * segs + u, j * segs + s))
    return C.Geo().add(verts, faces, mat)


def glass_eye(bvh, p, direction, R, iris, look=(0, 0), lid=None, lid_mat=None, lid_roll=0.0, facing=0.5):
    """Big glass eye: felt rim, coloured dome, pupil, glint, optional droopy plush eyelid (lid = tilt up in radians)."""
    d = V(direction).normalized()
    c, n = hit(bvh, p, d)
    n = n.lerp(d, facing).normalized()
    t, b, n = C.frame(n)
    S = R * 1.12
    cen = c - n * S * 0.42
    g = cap(cen, S, n, math.radians(80), iris, 18, 4)
    rim = []
    for k in range(16):
        a = 2 * math.pi * k / 16
        q = c + (t * math.cos(a) + b * math.sin(a)) * R * 1.03
        s, _ = hit(bvh, q, n, 0.12)
        rim.append(s + n * 0.002)
    g.add_geo(ring_tube(rim, R * 0.13, "M_EyeRim", 5))
    ax = (n + t * look[0] + b * look[1]).normalized()
    g.add_geo(cap(cen, S + 0.0016, ax, math.radians(35), "M_GlassPupil", 16, 3))
    gl = (n + t * (look[0] - 0.30) + b * (look[1] + 0.36)).normalized()
    g.add_geo(cap(cen, S + 0.0034, gl, math.radians(10), "M_GlassGlint", 10, 2))
    gl = (n + t * (look[0] + 0.26) + b * (look[1] - 0.30)).normalized()
    g.add_geo(cap(cen, S + 0.0034, gl, math.radians(5), "M_GlassGlint", 8, 1))
    if lid is not None:
        ub = (b * math.cos(lid_roll) + t * math.sin(lid_roll))
        la = (n * math.cos(lid) + ub * math.sin(lid)).normalized()
        Sl = S * 1.05 + 0.003
        ang = math.radians(72)
        g.add_geo(cap(cen, Sl, la, ang, lid_mat, 16, 4))
        m = C.orient(cen, la)
        g.add_geo(ring_tube([m @ V((math.cos(2 * math.pi * k / 16) * Sl * math.sin(ang),
                                    math.sin(2 * math.pi * k / 16) * Sl * math.sin(ang),
                                    Sl * math.cos(ang))) for k in range(16)], 0.0045, "M_EyeRim", 4))
    return g


def cuff(bvh, center, axis, reach, r, mat, n=14, segs=6, sink=0.1):
    """Seam roll around a limb: walks from the limb axis out to the limb's own wall (never further than `reach`)."""
    c = V(center)
    t, b, _ = C.frame(V(axis))
    pts, dirs, ls = [], [], []
    for k in range(n):
        a = 2 * math.pi * k / n
        d = t * math.cos(a) + b * math.sin(a)
        p, _, _, L = bvh.ray_cast(c, d, reach)
        dirs.append(d)
        ls.append(L if p is not None else None)
    ok = sorted(x for x in ls if x is not None)
    med = ok[len(ok) // 2]
    ls = [min(x if x is not None else med, med * 1.25) for x in ls]
    ax = V(axis).normalized()
    verts, faces = [], []
    for d, L in zip(dirs, ls):                    # wide soft band: flat across, long along the limb
        for s in range(segs):
            a = 2 * math.pi * s / segs
            verts.append(c + d * (L + r * sink + math.cos(a) * r * 0.8) + ax * math.sin(a) * r * 1.6)
    for k in range(n):
        j = (k + 1) % n
        for s in range(segs):
            u = (s + 1) % segs
            faces.append((k * segs + s, j * segs + s, j * segs + u, k * segs + u))
    g = C.Geo().add(verts, faces, mat)
    f = faces[0]                                  # outermost quad must look away from the limb
    if (verts[f[1]] - verts[f[0]]).cross(verts[f[2]] - verts[f[0]]).dot(dirs[0]) < 0:
        g.faces = [tuple(reversed(q)) for q in g.faces]
    return g


def soften(ob):
    """Plush is smooth everywhere; paper (fringe colours, party ruff) keeps crisp folds."""
    K.smooth(ob, 88)
    me = ob.data
    paper = [m.name.startswith("M_Fringe") for m in me.materials]
    for q in me.polygons:
        if paper[q.material_index]:
            q.use_smooth = False
    return ob


def thread_curve(bvh, pts2d, y0=0.0, r=0.0045, ticks=0, tick_len=0.03, mat="M_Thread", ends=True):
    """Stitched line on the front of a head: (x, z) points projected along -Y, with cross stitches."""
    P = []
    for x, z in pts2d:
        P.append(hit(bvh, (x, y0, z), FRONT))
    line = [p + n * r * 0.45 for p, n in P]
    g = C.tube_geo(line, r, mat, segs=5)
    k = len(line)
    for s in range(ticks):
        f = s / (ticks - 1) * (k - 1) if ends else (s + 0.5) / ticks * (k - 1)
        i = min(k - 2, int(f))
        p = line[i].lerp(line[i + 1], f - i)
        n = P[i][1].lerp(P[i + 1][1], f - i).normalized()
        side = n.cross(line[i + 1] - line[i]).normalized()
        L = tick_len * (1.35 if s in (0, ticks - 1) and ends else 1.0) * 0.5
        pts = []
        for u in (-1, 0, 1):
            q, qn = hit(bvh, p + side * L * u, n, 0.08)
            pts.append(q + qn * r * (0.45 if u else 1.1))
        g.add_geo(C.tube_geo(pts, r * 0.8, mat, segs=4))
    return g


def geo_bvh(g):
    bm = C.geo_to_bm(g)
    bv = BVHTree.FromBMesh(bm)
    bm.free()
    return bv


def clamp_floor(g, z=0.001):
    for v in g.verts:
        v.z = max(v.z, z)
    return g


def smile_pts(w, z0, dip, n=17, skew=0.0):
    """Wide U: corners at z0, middle at z0 - dip."""
    return [(w * u, z0 - dip * (1 - abs(u) ** 2.2) + skew * u) for u in [-1 + 2 * k / (n - 1) for k in range(n)]]


def place(g, m):
    return g.transformed(m)


# ==================================================================== rope
class Hull:
    """Taut rope support: convex outline of everything it is wrapped around, per height."""

    def __init__(self, geo, center):
        self.c = V((center[0], center[1]))
        es = set()
        for f in geo.faces:
            for i in range(len(f)):
                a, b = f[i], f[(i + 1) % len(f)]
                es.add((min(a, b), max(a, b)))
        self.edges = [(geo.verts[a], geo.verts[b]) for a, b in es]
        self.cache = {}

    @staticmethod
    def convex(pts):
        pts = sorted(set((round(p[0], 5), round(p[1], 5)) for p in pts))

        def half(seq):
            out = []
            for p in seq:
                while len(out) > 1 and ((out[-1][0] - out[-2][0]) * (p[1] - out[-2][1]) -
                                        (out[-1][1] - out[-2][1]) * (p[0] - out[-2][0])) <= 0:
                    out.pop()
                out.append(p)
            return out[:-1]
        return half(pts) + half(pts[::-1])

    def section(self, z, r):
        key = round(z, 3)
        if key not in self.cache:
            pts = []
            for zz in (key - r * 0.8, key, key + r * 0.8):
                for a, b in self.edges:
                    if (a.z > zz) != (b.z > zz):
                        p = a.lerp(b, (zz - a.z) / (b.z - a.z))
                        pts.append((p.x, p.y))
            self.cache[key] = self.convex(pts)
        return self.cache[key]

    def point(self, ang, z, r, lift=0.0):
        """ang 0 = front (-Y), growing towards +X. Rope centre line at distance r + lift from the outline."""
        base = self.section(z, r)
        R = r + lift
        pts = self.convex([(x + math.cos(a) * R, y + math.sin(a) * R) for x, y in base
                           for a in [2 * math.pi * k / 16 for k in range(16)]])
        d = V((math.sin(ang), -math.cos(ang)))
        best = 0.0
        for i in range(len(pts)):
            a, b = V(pts[i]) - self.c, V(pts[(i + 1) % len(pts)]) - self.c
            e = b - a
            den = d.x * e.y - d.y * e.x
            if abs(den) < 1e-12:
                continue
            t = (a.x * e.y - a.y * e.x) / den
            u = (a.x * d.y - a.y * d.x) / den
            if t > 0 and -1e-6 <= u <= 1 + 1e-6:
                best = max(best, t)
        return V((self.c.x + d.x * best, self.c.y + d.y * best, z))


def resample(pts, ds):
    out, carry = [pts[0].copy()], 0.0
    for a, b in zip(pts, pts[1:]):
        L = (b - a).length
        if L < 1e-9:
            continue
        s = ds - carry
        while s <= L:
            out.append(a.lerp(b, s / L))
            s += ds
        carry = L - (s - ds)
    if (out[-1] - pts[-1]).length > ds * 0.3:
        out.append(pts[-1].copy())
    return out


def rope(pts, r=0.02, pitch=0.2, ds=0.037):
    """Three-strand laid rope: triangular-lobed section spinning along the path, shaded per strand."""
    P = resample([V(p) for p in pts], ds)
    verts, faces, mats = [], [], []
    nrm = None
    seg = 6
    for i, p in enumerate(P):
        t = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
        if nrm is None:
            nrm = t.orthogonal().normalized()
        nrm = (nrm - t * nrm.dot(t)).normalized()
        b = t.cross(nrm)
        tw = 2 * math.pi * i * ds / pitch
        for k in range(seg):
            a = tw + 2 * math.pi * k / seg
            rr = r * (1.0 if k % 2 == 0 else 0.7)
            verts.append(p + (nrm * math.cos(a) + b * math.sin(a)) * rr)
    for i in range(len(P) - 1):
        for k in range(seg):
            j = (k + 1) % seg
            faces.append((i * seg + k, i * seg + j, (i + 1) * seg + j, (i + 1) * seg + k))
            mats.append("M_Rope" if k % 2 == 0 else "M_RopeDark")
    faces.append(tuple(reversed(range(seg))))
    mats.append("M_RopeDark")
    last = (len(P) - 1) * seg
    faces.append(tuple(last + k for k in range(seg)))
    mats.append("M_RopeDark")
    g = C.Geo().add(verts, faces, "M_Rope")
    g.mats = mats
    return g


def frayed_end(p, d, rng, r=0.02):
    g = C.Geo()
    d = V(d).normalized()
    t, b, _ = C.frame(d)
    for k in range(5):
        a = 2 * math.pi * k / 5 + 0.4
        o = t * math.cos(a) + b * math.sin(a)
        q = V(p) + o * r * 0.5
        g.add_geo(C.tube_geo([q - d * 0.01, q + d * 0.022 + o * 0.005, q + d * rng.uniform(0.035, 0.05) + o * 0.016],
                             [0.007, 0.006, 0.002], "M_Rope" if k % 2 else "M_RopeDark", segs=3))
    return g


def wrap(hull, z0, z1, turns, r, knot_z, rng, knot_ang=0.0, tail=((-0.05, 0.12), (0.06, 0.16)), wob=0.006, drape=None):
    """One rope: from the knot down/up to the coil, `turns` around, back over the coil to the knot, two loose tails."""
    path = []
    diag = 0.85
    for k in range(9):  # knot -> coil start, dropping from "over the coil" to "on the surface"
        f = k / 8
        path.append(hull.point(knot_ang + diag * f, knot_z + (z0 - knot_z) * f, r, lift=2 * r * (1 - f) ** 0.6))
    n = int(turns * 44)
    for k in range(1, n + 1):
        f = k / n
        a = knot_ang + diag + (2 * math.pi * turns - 2 * diag) * f
        z = z0 + (z1 - z0) * f + math.sin(a * 1.3 + z0 * 40) * wob
        path.append(hull.point(a, z, r))
    zl = path[-1].z
    for k in range(1, 9):
        f = k / 8
        path.append(hull.point(knot_ang - diag * (1 - f), zl + (knot_z - zl) * f, r, lift=2 * r * f ** 0.6))
    g = rope(path, r)
    c = hull.point(knot_ang, knot_z, r, lift=2.1 * r)
    out = V((math.sin(knot_ang), -math.cos(knot_ang), 0))
    side = V((math.cos(knot_ang), math.sin(knot_ang), 0))
    # knot: flattened trefoil
    kn = []
    for k in range(33):
        t = 2 * math.pi * k / 32
        kn.append(c + side * (math.sin(t) + 2 * math.sin(2 * t)) * r * 0.62
                  + UP * (math.cos(t) - 2 * math.cos(2 * t)) * r * 0.62
                  - out * math.sin(3 * t) * r * 0.85 + out * r * 0.35)
    g.add_geo(rope(kn, r * 0.92, pitch=0.12, ds=0.021))
    # tails hang from the knot and rest on what is below
    for dx, L in tail:
        pts = [c + side * math.copysign(r * 0.8, dx) + out * r * 0.3]
        if drape:  # over the coil, down the belly, then along the lap
            pts += drape(c, dx, L, r)
        else:      # hangs free
            for k in range(1, 7):
                f = k / 6
                pts.append(pts[0] + V((dx * f, 0, -L * f)) - out * r * 0.5 * f)
        g.add_geo(rope(pts, r * 0.95))
        g.add_geo(frayed_end(pts[-1], pts[-1] - pts[-2], rng, r))
    return g


# ==================================================================== rounded woodwork
def rbox(g, center, size, mat, bevel=0.012, rot=None, segs=2, jitter=0.0, rng=None):
    bm = C.prim_box(*size)
    if jitter and rng:
        C.bm_jitter(bm, jitter, rng)
    bmesh.ops.bevel(bm, geom=bm.edges[:], offset=min(bevel, min(size) * 0.42), segments=segs, profile=0.5,
                    affect="EDGES", clamp_overlap=True)
    m = Matrix.Translation(V(center))
    if rot is not None:
        m = m @ rot
    C.bm_apply(bm, m)
    g.add_geo(C.bm_to_geo(bm, mat))
    bm.free()


# seat top 0.45, backrest front face y = 0.185
CH_W, CH_FY, CH_BY = 0.19, -0.18, 0.205


def chair_geo():
    rng = random.Random(77)
    g = C.Geo()
    W, D = "M_ChairWood", "M_ChairWoodDark"
    rbox(g, (0, 0.005, 0.428), (0.46, 0.45, 0.044), W, 0.018, segs=3)
    for sx in (-1, 1):
        rbox(g, (sx * CH_W, CH_FY, 0.205), (0.046, 0.046, 0.41), W, 0.012)
        rbox(g, (sx * CH_W, CH_BY, 0.45), (0.046, 0.04, 0.90), W, 0.013)
        rbox(g, (sx * CH_W, (CH_FY + CH_BY) / 2, 0.13), (0.026, CH_BY - CH_FY, 0.03), D, 0.009)
        rbox(g, (sx * CH_W, (CH_FY + CH_BY) / 2, 0.383), (0.028, CH_BY - CH_FY, 0.05), D, 0.009)
    rbox(g, (0, CH_FY, 0.383), (CH_W * 2, 0.028, 0.05), D, 0.009)
    rbox(g, (0, CH_BY, 0.383), (CH_W * 2, 0.028, 0.05), D, 0.009)
    rbox(g, (0, CH_BY, 0.16), (CH_W * 2, 0.026, 0.03), D, 0.009)
    for z, h, a in ((0.845, 0.075, 0.0), (0.70, 0.05, 0.025), (0.575, 0.05, -0.02)):
        rbox(g, (0, CH_BY, z), (CH_W * 2 + 0.01, 0.024, h), W if h > 0.06 else D, 0.01,
             rot=Matrix.Rotation(a, 4, "Y"))
    # peg heads
    for sx in (-1, 1):
        for z in (0.845, 0.383):
            y = CH_BY + 0.02 if z > 0.5 else CH_FY - 0.023
            bm = C.bm_ellipsoid((sx * CH_W, y, z), (0.009, 0.005, 0.009), segs=8, rings=6)
            g.add_geo(C.bm_to_geo(bm, D))
    return g


def build_StoryChair():
    ob = chair_geo().to_object("StoryChair")
    K.smooth(ob, 35)
    finish(ob, [(0.5, -1, 0.45), (-0.8, 1, 0.35)])


def rosette(p, n, R):
    """Pleated ribbon badge with two limp tails."""
    t, b, n = C.frame(n)
    g = C.Geo()
    for rad, off, mat, amp in ((R, 0.012, "M_PatchYellow", 0.007), (R * 0.68, 0.020, "M_PatchRed", 0.004)):
        N = 20
        rim = [p + n * (off + amp * math.sin(k * math.pi / 2 + 0.7)) + (t * math.cos(2 * math.pi * k / N) + b * math.sin(2 * math.pi * k / N))
               * rad * (1 + 0.05 * math.sin(k * 1.7)) for k in range(N)]
        bot = [q - n * 0.005 for q in rim]
        verts = [p + n * (off + 0.004)] + rim + bot + [p - n * 0.004]
        faces = [(0, 1 + k, 1 + (k + 1) % N) for k in range(N)]
        faces += [(1 + k, 1 + N + k, 1 + N + (k + 1) % N, 1 + (k + 1) % N) for k in range(N)]
        faces += [(1 + N + k, 2 * N + 1, 1 + N + (k + 1) % N) for k in range(N)]
        g.add(verts, faces, mat)
    for s, L in ((-1, 0.062), (1, 0.075)):       # tails tucked under the disc, hanging down
        d = (-b + t * s * 0.35).normalized()
        w = d.cross(n).normalized() * R * 0.26
        a0, a1 = p + n * 0.007 + d * R * 0.4, p + n * 0.012 + d * (R * 0.8 + L)
        g.add_geo(C.slab_geo([a0 - w, a0 + w, a1 + w, a1 - d * 0.012, a1 - w], n, 0.004, "M_PatchRed"))
    g.add_geo(C.bm_to_geo(C.bm_ellipsoid(p + n * 0.024, (R * 0.3,) * 3, segs=10, rings=7), "M_PlushCream"))
    return g


# ==================================================================== Bunny
def build_Mascot_Bunny():
    rng = random.Random(501)
    root = C.empty("Mascot_Bunny", (0, 0, 0), size=0.2)
    chair = chair_geo()

    def sit(p):
        # squashed by the seat, the backrest and the floor; waist squeezed by the rope
        if p.y > -0.215 and abs(p.x) < 0.232 and p.z < 0.60:
            p.z = max(p.z, 0.4525)
        if 0.45 < p.z < 0.93 and abs(p.x) < 0.225:
            p.y = min(p.y, 0.182)
        if 0.60 < p.z < 0.83:
            s = 1 - 0.055 * math.sin((p.z - 0.60) / 0.23 * math.pi) ** 0.7
            p.x *= s
            p.y = p.y * s if p.y < 0 else p.y
        p.z = max(p.z, 0.001)
        return p

    g = C.Geo()
    blob(g, (0, 0.0, 0.64), (0.205, 0.178, 0.205))
    blob(g, (0, 0.015, 0.78), (0.175, 0.15, 0.17))
    limb(g, [(0, 0.02, 0.86), (0, 0.01, 0.96)], [0.11, 0.095])
    for s in (-1, 1):
        limb(g, [(s * 0.145, 0.02, 0.865), (s * 0.252, 0.01, 0.73), (s * 0.278, -0.02, 0.57), (s * 0.283, -0.045, 0.50)],
             [0.075, 0.07, 0.064, 0.058])
        limb(g, [(s * 0.10, -0.02, 0.545), (s * 0.12, -0.275, 0.53)], [0.098, 0.088])
        limb(g, [(s * 0.12, -0.285, 0.52), (s * 0.115, -0.30, 0.30), (s * 0.115, -0.305, 0.12)], [0.086, 0.07, 0.066])
    body = fuse(g, "M_PlushMint", 1360, seed=1.0, deform=sit,
                dents=[((0.10, -0.20, 0.60), 0.13, (0, 0.03, 0)), ((-0.30, -0.02, 0.70), 0.1, (0.02, 0, 0))])
    B = C.Geo()
    B.add_geo(body.geo())
    # cream tummy panel
    B.add_geo(panel(body.bvh, (0, 0, 0.75), FRONT, ellipse(0.125, 0.115), "M_PlushCream", 0.008,
                    stitch="M_Thread", stitch_n=16))
    # mitts and big feet
    wrapped = C.Geo().add_geo(chair).add_geo(body.geo())
    for s in (-1, 1):
        h = C.Geo()
        blob(h, (s * 0.287, -0.055, 0.425), (0.062, 0.072, 0.082))
        limb(h, [(s * 0.27, -0.10, 0.44), (s * 0.262, -0.135, 0.405)], [0.032, 0.027])
        hand = fuse(h, "M_PlushCream", 190, voxel=0.011, lump=0.004, seed=3 + s)
        B.add_geo(hand.geo())
        f = C.Geo()
        blob(f, (s * 0.122, -0.355, 0.055), (0.083, 0.135, 0.075), rot=(0, 0, s * 0.1))
        blob(f, (s * 0.118, -0.305, 0.075), (0.078, 0.08, 0.075))
        foot = fuse(f, "M_PlushCream", 250, voxel=0.013, lump=0.004, seed=5 + s, deform=sit)
        B.add_geo(foot.geo())
        for x in (-0.028, 0.028):  # toe stitches
            pts = []
            for a in (0.35, 0.7, 1.05):
                p, n = hit(foot.bvh, (s * 0.128 + x, -0.38, 0.05), (0, -math.cos(a), math.sin(a)))
                pts.append(p + n * 0.002)
            B.add_geo(C.tube_geo(pts, 0.0042, "M_Thread", segs=5))
        # cuffs over the seams
        B.add_geo(cuff(body.bvh, (s * 0.284, -0.044, 0.50), (0, -0.2, -1), 0.12, 0.013, "M_PlushMintDark", 12))
        B.add_geo(cuff(body.bvh, (s * 0.115, -0.305, 0.135), (0, 0, 1), 0.11, 0.013, "M_PlushMintDark", 12))
    # sewn patches: knee (coral) and shoulder (yellow)
    B.add_geo(panel(body.bvh, (0.125, -0.33, 0.50), (0.1, -1, 0.75), rrect(0.05, 0.045, rng, rot=0.3), "M_PatchRed",
                    0.006, stitch="M_Thread", stitch_n=10))
    B.add_geo(panel(body.bvh, (-0.20, -0.0, 0.855), (-0.7, -0.75, 0.6), rrect(0.042, 0.042, rng, rot=-0.2),
                    "M_PatchYellow", 0.006, stitch="M_Thread", stitch_n=9))
    # rope: chest + arms + backrest, and shins + front chair legs
    bb = C.geo_to_bm(B)
    lap = BVHTree.FromBMesh(bb)
    bb.free()

    def drape(c, dx, L, r):
        out = []
        zl = 0.665
        for k in range(1, 4):
            f = k / 3
            p, n = hit(lap, (c.x + dx * 0.5 * f, 0, c.z + (zl - c.z) * f), FRONT, 0.6)
            out.append(V((p.x, min(p.y - r, c.y + 0.004 + 0.02 * f), p.z)))
        y0 = out[-1].y
        for k in range(1, 6):
            f = k / 5
            q = V((c.x + dx * (0.5 + 0.9 * f), y0 - L * f, 0.60))
            p, n = hit(lap, q, UP, 0.3)
            out.append(V((q.x, q.y, p.z + r * 0.95 + 0.035 * (1 - f) ** 2)))
        return out
    B.add_geo(wrap(Hull(wrapped, (0, 0.03)), 0.635, 0.775, 3, 0.02, 0.705, rng, knot_ang=0.12, tail=((-0.09, 0.10), (0.07, 0.13)),
                   drape=drape))
    legs = C.Geo().add_geo(body.geo())                       # shins + the front chair legs only
    for s in (-1, 1):
        rbox(legs, (s * CH_W, CH_FY, 0.205), (0.046, 0.046, 0.41), "M_ChairWood", 0.012)
    B.add_geo(wrap(Hull(legs, (0, -0.25)), 0.235, 0.325, 2, 0.02, 0.28, rng, knot_ang=-0.05,
                   tail=((-0.03, 0.09), (0.035, 0.12))))
    # collar roll + a wilted birthday rosette pinned to the chest
    B.add_geo(cuff(body.bvh, (0, 0.012, 0.905), (0, -0.15, 1), 0.16, 0.018, "M_PlushMintDark", 18))
    p, n = hit(body.bvh, (0.108, 0, 0.84), (0.3, -1, 0.3))
    B.add_geo(rosette(p, n, 0.046))
    soften(B.to_object("Body", parent=root))

    # ---- head (built upright, neck at the origin, then tilted)
    NECK = V((0, -0.005, 0.915))
    h = C.Geo()
    blob(h, (0, -0.02, 0.165), (0.165, 0.155, 0.165))
    blob(h, (0, -0.03, 0.115), (0.192, 0.158, 0.115))        # wide low cheeks
    blob(h, (0, -0.145, 0.105), (0.098, 0.07, 0.068))        # muzzle
    ex = Matrix.Rotation(0.0, 3, "Z")
    limb(h, [(-0.085, 0.0, 0.29), (-0.115, 0.015, 0.40), (-0.13, 0.02, 0.45), (-0.128, 0.005, 0.505)],
         [0.05, 0.066, 0.06, 0.036], flat=(ex, (1, 0.5, 1)))
    limb(h, [(0.085, 0.0, 0.29), (0.12, 0.01, 0.38), (0.155, 0.0, 0.435)], [0.05, 0.064, 0.056], flat=(ex, (1, 0.5, 1)))
    limb(h, [(0.155, 0.0, 0.435), (0.20, -0.035, 0.44), (0.245, -0.065, 0.375), (0.262, -0.075, 0.29)],
         [0.056, 0.054, 0.056, 0.036], flat=(Matrix.Rotation(0.5, 3, "Y"), (1, 0.55, 1)))
    head = fuse(h, "M_PlushMint", 1700, voxel=0.0115, seed=2.0,
                dents=[((-0.10, -0.08, 0.31), 0.13, (0.02, 0.02, -0.035)), ((0.2, -0.05, 0.1), 0.08, (-0.018, 0, 0))])
    bv = head.bvh
    H = C.Geo()
    H.add_geo(head.geo())
    muzz = [(0.1 * math.cos(a), 0.058 * math.sin(a) + 0.012 * abs(math.cos(a)))
            for a in [2 * math.pi * k / 24 for k in range(24)]]
    H.add_geo(panel(bv, (0, 0, 0.10), FRONT, muzz, "M_PlushCream", 0.006))
    fv = geo_bvh(H)
    H.add_geo(panel(bv, (-0.112, 0, 0.395), (0.05, -1, 0), [(x + y * -0.17, y) for x, y in ellipse(0.034, 0.085, 18)],
                    "M_PlushPink", 0.006))
    H.add_geo(panel(bv, (0.112, 0, 0.352), (-0.05, -1, 0), [(x + y * 0.3, y) for x, y in ellipse(0.032, 0.055, 16)],
                    "M_PlushPink", 0.006))
    H.add_geo(glass_eye(bv, (-0.083, 0, 0.205), (-0.25, -1, 0.1), 0.046, "M_GlassAmber", look=(0.08, -0.05)))
    H.add_geo(glass_eye(bv, (0.083, 0, 0.202), (0.25, -1, 0.1), 0.046, "M_GlassAmber", look=(0.02, 0.10),
                        lid=1.12, lid_mat="M_PlushMintDark", lid_roll=0.25))
    n0, nn = hit(bv, (0, 0, 0.142), FRONT)
    H.add_geo(C.bm_to_geo(C.bm_ellipsoid(n0 + V((0, 0.0, 0)), (0.027, 0.018, 0.019), segs=12, rings=7), "M_PlushPink"))
    # two felt teeth under the seam
    for s in (-1, 1):
        H.add_geo(panel(bv, (s * 0.0165, 0, 0.060), FRONT, rrect(0.0145, 0.023, rng, 0.03, n=12), "M_EyeWhite", 0.007))
    H.add_geo(thread_curve(fv, [(0, 0.128), (0, 0.105), (0, 0.083)], r=0.004))
    H.add_geo(thread_curve(fv, smile_pts(0.155, 0.135, 0.054), r=0.005, ticks=11, tick_len=0.032))
    H.add_geo(panel(bv, (0.012, 0, 0.275), (0.1, -1, 0.75), rrect(0.034, 0.032, rng, rot=0.4), "M_PatchBlue", 0.006,
                    stitch="M_Thread", stitch_n=9))
    M = Matrix.Translation(NECK) @ Matrix.Rotation(math.radians(13), 4, "Y") @ Matrix.Rotation(math.radians(9), 4, "X") \
        @ Matrix.Rotation(math.radians(-6), 4, "Z") @ Matrix.Scale(1.16, 4)
    soften(place(H, M).to_object("Head", parent=root, origin=NECK))

    def with_chair(meshes):
        c = chair_geo().to_object("ChairPreview")
        K.smooth(c, 35)
        a = meshes + [c]
        return [{"objs": a, "dir": (0.5, -1, 0.35)}, {"objs": a, "dir": (-0.9, 0.9, 0.35)}, {"objs": a, "dir": (-1, -0.12, 0.1)}]
    finish(root, [(0, -1, 0.1)], extra=with_chair, res=640)


# ==================================================================== Bear
def build_Mascot_Bear():
    rng = random.Random(502)

    def floor(p):
        # soft contact: everything below ~3 cm is pressed flat onto the floor
        if p.z < 0.03:
            p.z = max(0.001, 0.03 - (0.03 - p.z) * 0.45) if p.z > -0.03 else 0.001
        return p

    g = C.Geo()
    blob(g, (-0.13, 0.06, 0.225), (0.25, 0.205, 0.235))
    blob(g, (0.05, 0.05, 0.21), (0.19, 0.17, 0.215))
    limb(g, [(0.12, 0.04, 0.20), (0.22, 0.02, 0.18)], [0.14, 0.12])
    # under leg stretched out, upper leg folded over in front of it
    limb(g, [(-0.28, 0.09, 0.12), (-0.43, 0.11, 0.09), (-0.53, 0.12, 0.085)], [0.11, 0.092, 0.08])
    limb(g, [(-0.25, -0.01, 0.30), (-0.37, -0.20, 0.215), (-0.47, -0.225, 0.12)], [0.115, 0.10, 0.08])
    # under arm along the floor, upper arm flopped down in front of the chest
    limb(g, [(0.12, -0.02, 0.10), (0.17, -0.18, 0.075), (0.20, -0.28, 0.07)], [0.085, 0.074, 0.066])
    limb(g, [(0.10, 0.0, 0.345), (0.07, -0.155, 0.31), (0.04, -0.25, 0.20), (0.035, -0.28, 0.13)], [0.085, 0.077, 0.07, 0.066])
    body = fuse(g, "M_PlushCoral", 3000, seed=11.0, deform=floor,
                dents=[((-0.10, 0.02, 0.47), 0.17, (0, 0, -0.045)), ((-0.40, -0.25, 0.27), 0.08, (0.012, 0.012, -0.018))])
    B = C.Geo()
    B.add_geo(body.geo())
    BD = V((-0.05, -1, 0.42))
    ax = V((1, 0, 0))
    B.add_geo(panel(body.bvh, (-0.145, 0.03, 0.225), BD, ellipse(0.135, 0.145, 24), "M_PlushCream", 0.008, up=ax,
                    dist=0.34))
    # the star is a felt patch sewn on slightly crooked, over the tummy panel
    tum = C.Geo().add_geo(B)
    tb = C.geo_to_bm(tum)
    tbvh = BVHTree.FromBMesh(tb)
    tb.free()
    B.add_geo(panel(tbvh, (-0.145, 0.03, 0.23), BD, star(0.112, 0.06, rot=0.22, sub=1), "M_PatchYellow", 0.007, up=ax,
                    dist=0.34, stitch="M_Thread", stitch_n=20, stitch_len=0.018))
    # paws + feet with pads
    def paw(center, radii, rot, seed, tris=220):
        p = C.Geo()
        blob(p, center, radii, rot)
        return fuse(p, "M_PlushCoralDark", tris, voxel=0.012, lump=0.004, seed=seed, deform=floor)
    for c, r, rot, sd in (((0.21, -0.335, 0.06), (0.066, 0.078, 0.06), (0, 0, 0.2), 1), ((0.03, -0.305, 0.07), (0.066, 0.07, 0.072), (0.2, 0, 0), 2)):
        B.add_geo(paw(c, r, rot, sd).geo())
    for c, rot, sd, d in (((-0.585, 0.125, 0.105), (0, 0.1, 0), 3, (-1, -0.12, 0.12)), ((-0.535, -0.225, 0.105), (0, 0, 0.35), 4, (-1, -0.35, 0.15))):
        ft = paw(c, (0.07, 0.10, 0.105), rot, sd, 300)
        B.add_geo(ft.geo())
        B.add_geo(panel(ft.bvh, c, d, ellipse(0.045, 0.04, 16), "M_PlushCream", 0.006))
        t, b, n = C.frame(V(d))
        for u in (-0.05, 0.0, 0.05):
            B.add_geo(panel(ft.bvh, V(c) + t * u + b * (0.063 - abs(u) * 0.25), d, ellipse(0.015, 0.014, 10), "M_PlushCream", 0.005))
    for c, axs in (((0.195, -0.262, 0.07), (0.25, -1, -0.02)), ((0.037, -0.268, 0.155), (0, -0.4, -1)),
                   ((-0.515, 0.118, 0.086), (-1, 0.1, 0)), ((-0.45, -0.22, 0.135), (-1, -0.15, -0.8))):
        B.add_geo(cuff(body.bvh, c, axs, 0.12, 0.013, "M_PlushCream"))
    B.add_geo(panel(body.bvh, (-0.30, 0.03, 0.40), (-0.35, -0.15, 1), rrect(0.055, 0.047, rng, rot=0.3), "M_PatchBlue", 0.006,
                    stitch="M_Thread", stitch_n=10))
    B.add_geo(panel(body.bvh, (0.075, -0.12, 0.36), (0.1, -0.55, 1), rrect(0.036, 0.04, rng, rot=-0.3), "M_PlushCream", 0.006,
                    stitch="M_Thread", stitch_n=9))

    # ---- head, upright local space, neck at the origin
    h = C.Geo()
    blob(h, (0, -0.02, 0.165), (0.205, 0.165, 0.165))
    blob(h, (0, -0.02, 0.125), (0.19, 0.165, 0.13))
    blob(h, (0, -0.165, 0.115), (0.105, 0.095, 0.075))        # long blunt snout
    limb(h, [(0, 0, -0.02), (0, 0, 0.08)], [0.10, 0.11])
    for s in (-1, 1):                                          # small wide-set ears
        blob(h, (s * 0.18, 0.0, 0.28), (0.07, 0.038, 0.066), rot=(0, s * 0.5, 0))
    TILT = Matrix.Translation(V((0.205, -0.01, 0.20))) @ Matrix.Rotation(math.radians(-24), 4, "X") \
        @ Matrix.Rotation(math.radians(97), 4, "Y") @ Matrix.Rotation(math.radians(6), 4, "Z") @ Matrix.Scale(1.08, 4)
    inv = TILT.inverted()

    def hfloor(p):
        return inv @ floor(TILT @ p)
    head = fuse(h, "M_PlushCoral", 1900, voxel=0.012, seed=12.0, deform=hfloor,
                dents=[((-0.13, -0.10, 0.30), 0.13, (0.018, 0.02, -0.035))])
    bv = head.bvh
    H = C.Geo()
    H.add_geo(head.geo())
    H.add_geo(panel(bv, (0, 0, 0.115), FRONT, ellipse(0.098, 0.068, 24), "M_PlushCream", 0.006))
    fv = geo_bvh(H)
    for s in (-1, 1):
        H.add_geo(panel(bv, (s * 0.187, 0, 0.287), FRONT, ellipse(0.04, 0.037, 14), "M_PlushPink", 0.005))
    # the free (upper) eye is wide open, the one near the floor is half shut
    H.add_geo(glass_eye(bv, (-0.095, 0, 0.215), (-0.2, -1, 0.15), 0.043, "M_GlassTeal", look=(0.0, 0.08)))
    H.add_geo(glass_eye(bv, (0.095, 0, 0.215), (0.2, -1, 0.15), 0.043, "M_GlassTeal", look=(0.1, 0.0),
                        lid=1.05, lid_mat="M_PlushCoralDark", lid_roll=-0.2))
    n0, _ = hit(fv, (0, 0, 0.15), (0, -1, 0.2))
    H.add_geo(C.bm_to_geo(C.bm_ellipsoid(n0, (0.037, 0.021, 0.025), segs=14, rings=8), "M_NoseDark"))
    H.add_geo(thread_curve(fv, [(0, 0.14), (0, 0.11), (0, 0.082)], r=0.0045))
    H.add_geo(thread_curve(fv, smile_pts(0.15, 0.125, 0.045), r=0.005, ticks=9, tick_len=0.034))
    B.add_geo(place(H, TILT))
    ob = clamp_floor(B).to_object("Mascot_Bear")
    soften(ob)
    finish(ob, [(0, -1, 0.35), (0.6, -1, 0.9), (-0.8, -0.7, 0.5), (0.3, 1, 0.6)], res=640)


# ==================================================================== Cat
def build_Mascot_Cat():
    rng = random.Random(503)
    root = C.empty("Mascot_Cat", (0, 0, 0), size=0.2)
    WALL = 0.36

    def rest(p):
        p.y = min(p.y, WALL)
        if p.z < 0.025:
            p.z = max(0.001, 0.025 - (0.025 - p.z) * 0.45) if p.z > -0.03 else 0.001
        return p

    g = C.Geo()
    blob(g, (0, 0.17, 0.20), (0.205, 0.195, 0.205))
    blob(g, (0, 0.215, 0.38), (0.165, 0.15, 0.20))
    limb(g, [(0, 0.20, 0.50), (0, 0.15, 0.61)], [0.115, 0.085])
    limb(g, [(-0.10, 0.08, 0.105), (-0.17, -0.10, 0.095), (-0.215, -0.25, 0.085)], [0.105, 0.09, 0.074])
    limb(g, [(0.10, 0.08, 0.105), (0.15, -0.09, 0.115), (0.165, -0.245, 0.085)], [0.105, 0.092, 0.074])
    limb(g, [(-0.12, 0.21, 0.52), (-0.235, 0.19, 0.38), (-0.285, 0.12, 0.20), (-0.29, 0.06, 0.12)], [0.075, 0.068, 0.062, 0.056])
    limb(g, [(0.12, 0.21, 0.52), (0.245, 0.18, 0.37), (0.235, 0.06, 0.26), (0.20, 0.0, 0.225)], [0.075, 0.068, 0.062, 0.056])
    body = fuse(g, "M_PlushLilac", 2300, seed=21.0, deform=rest,
                dents=[((0.0, 0.0, 0.42), 0.15, (0, 0.04, 0)), ((-0.17, -0.12, 0.19), 0.09, (0, 0, -0.022))])
    B = C.Geo()
    B.add_geo(body.geo())
    B.add_geo(panel(body.bvh, (0, 0.1, 0.32), (0, -1, 0.15), ellipse(0.10, 0.155, 24), "M_PlushCream", 0.008, dist=0.35,
                    stitch="M_Thread", stitch_n=18))

    def mitt(blobs, tris, seed):
        p = C.Geo()
        for c, r, rot in blobs:
            blob(p, c, r, rot)
        return fuse(p, "M_PlushCream", tris, voxel=0.0115, lump=0.004, seed=seed, deform=rest)
    B.add_geo(mitt([((-0.292, 0.01, 0.062), (0.062, 0.078, 0.058), (0, 0, 0.1)), ((-0.24, 0.0, 0.05), (0.03, 0.035, 0.03), (0, 0, 0))], 220, 2).geo())
    B.add_geo(mitt([((0.18, -0.055, 0.225), (0.06, 0.07, 0.048), (0.15, 0, 0.3)), ((0.13, -0.035, 0.235), (0.032, 0.03, 0.028), (0, 0, 0))], 220, 3).geo())
    for c, yaw, sd in (((-0.228, -0.30, 0.115), -0.25, 4), ((0.172, -0.295, 0.115), 0.12, 5)):
        ft = mitt([(c, (0.08, 0.066, 0.118), (0, 0, yaw))], 300, sd)
        B.add_geo(ft.geo())
        d = V((math.sin(yaw), -math.cos(yaw), 0.05))
        B.add_geo(panel(ft.bvh, V(c) + V((0, 0, -0.02)), d, ellipse(0.045, 0.04, 16), "M_PlushPink", 0.006))
        t, b, n = C.frame(d)
        for u in (-0.043, 0.0, 0.043):
            B.add_geo(panel(ft.bvh, V(c) + t * u + b * (0.063 - abs(u) * 0.35), d, ellipse(0.0155, 0.0155, 10), "M_PlushPink", 0.005))
    for c, axs in (((-0.29, 0.075, 0.145), (0, -0.5, -1)), ((0.21, 0.017, 0.236), (-0.4, -1, -0.3)),
                   ((-0.208, -0.225, 0.087), (-0.3, -1, 0)), ((0.165, -0.222, 0.09), (0.1, -1, 0))):
        B.add_geo(cuff(body.bvh, c, axs, 0.115, 0.013, "M_PlushLilacDark"))
    # striped tail curling round on the floor
    ctl = [V(p) for p in ((0.10, 0.26, 0.09), (0.22, 0.305, 0.055), (0.32, 0.27, 0.047), (0.35, 0.17, 0.047),
                          (0.335, 0.07, 0.047), (0.35, -0.03, 0.045), (0.345, -0.10, 0.046))]
    tail = resample([catmull(ctl, i / 60) for i in range(61)], 0.0205)
    rad = [0.044 * min(1.0, 0.5 + 0.5 * math.sqrt(max(0.0, (len(tail) - 1 - i) / 3.0))) for i in range(len(tail))]
    tg = C.tube_geo(tail, rad, "M_PlushLilac", segs=10)
    nf = len(tail) - 1
    for i in range(nf):
        if (i // 2) % 2 == 1:
            for k in range(10):
                tg.mats[i * 10 + k] = "M_PlushLilacDark"
    B.add_geo(tg)
    B.add_geo(panel(body.bvh, (-0.165, -0.10, 0.15), (-0.1, -0.35, 1), rrect(0.046, 0.05, rng, rot=0.2), "M_PatchYellow", 0.006,
                    stitch="M_Thread", stitch_n=10))
    B.add_geo(panel(body.bvh, (0.25, 0.13, 0.36), (0.8, -0.75, 0.35), rrect(0.034, 0.042, rng, rot=0.25), "M_PatchRed", 0.006,
                    stitch="M_Thread", stitch_n=9))
    # crumpled party ruff hides the neck seam
    NECK = V((0, 0.125, 0.615))
    axn = V((0, -0.30, 1)).normalized()
    t, b, _ = C.frame(axn, up=V((0, 1, 0)))
    cols = ["M_FringePink", "M_FringeYellow", "M_FringeBlue"]
    N = 48
    rows = []
    for (r0, z0, amp) in ((0.075, 0.0, 0.0), (0.115, -0.004, 0.012), (0.152, -0.022, 0.024)):
        rows.append([NECK - axn * 0.01 + (t * math.cos(a) + b * math.sin(a)) * r0 * (1 + 0.05 * math.sin(a * 3 + 1))
                     + axn * (z0 + amp * math.sin(a * 12)) for a in [2 * math.pi * k / N for k in range(N)]])
    for j in range(2):
        rg = C.Geo()
        fs = []
        ms = []
        for k in range(N):
            m = (k + 1) % N
            fs.append((k, N + k, N + m, m))
            ms.append(cols[(k // 4) % 3])
        rg.add(rows[j] + rows[j + 1], fs, cols[0])
        rg.mats = ms
        f0 = fs[0]
        vv = rg.verts
        if (vv[f0[1]] - vv[f0[0]]).cross(vv[f0[2]] - vv[f0[0]]).dot(axn) < 0:
            rg.faces = [tuple(reversed(f)) for f in rg.faces]
        B.add_geo(rg)
        back = C.Geo().add([v - axn * 0.004 for v in rg.verts], [tuple(reversed(f)) for f in rg.faces], cols[0])
        back.mats = list(rg.mats)
        B.add_geo(back)
    soften(B.to_object("Body", parent=root))

    # ---- head, upright local space
    h = C.Geo()
    blob(h, (0, -0.03, 0.15), (0.20, 0.16, 0.145))
    blob(h, (0, -0.04, 0.115), (0.215, 0.15, 0.10))
    for s in (-1, 1):
        blob(h, (s * 0.05, -0.165, 0.10), (0.062, 0.052, 0.047))       # whisker pads
        limb(h, [(s * 0.115, 0.0, 0.235), (s * 0.15, 0.005, 0.30), (s * 0.172, 0.005, 0.348)], [0.072, 0.047, 0.02],
             flat=(Matrix.Rotation(s * 0.4, 3, "Y"), (1.0, 0.5, 1.0)))
    limb(h, [(0, 0, 0.0), (0, 0, 0.08)], [0.07, 0.08])
    head = fuse(h, "M_PlushLilac", 1800, voxel=0.0115, seed=22.0, smooth=4,
                dents=[((0.10, -0.06, 0.29), 0.12, (-0.01, 0.015, -0.032)), ((-0.18, 0.005, 0.36), 0.09, (0.022, -0.02, -0.02))])
    bv = head.bvh
    H = C.Geo()
    H.add_geo(head.geo())
    for s in (-1, 1):
        H.add_geo(panel(bv, (s * 0.148, 0, 0.288), FRONT, [(-s * 0.03 , -0.028), (s * 0.034, -0.034), (s * 0.022, 0.03), (s * 0.012, 0.034)]
                        if s > 0 else [(0.03, -0.028), (-0.012, 0.034), (-0.022, 0.03), (-0.034, -0.034)][::-1], "M_PlushPink", 0.006))
    H.add_geo(panel(bv, (0, 0, 0.102), FRONT, ellipse(0.105, 0.05, 24), "M_PlushCream", 0.006))
    fv = geo_bvh(H)
    # forehead stripes
    for x, L in ((-0.036, 0.026), (0.0, 0.036), (0.036, 0.026)):
        H.add_geo(panel(bv, (x, 0, 0.262 - abs(x) * 0.2), (0, -1, 0.6), ellipse(0.010, L, 12), "M_PlushLilacDark", 0.006))
    H.add_geo(glass_eye(bv, (-0.092, 0, 0.18), (-0.2, -1, 0.05), 0.047, "M_GlassLime", look=(0.05, 0.05),
                        lid=1.28, lid_mat="M_PlushLilacDark", lid_roll=-0.12))
    H.add_geo(glass_eye(bv, (0.092, 0, 0.18), (0.2, -1, 0.05), 0.047, "M_GlassLime", look=(-0.08, 0.0),
                        lid=1.12, lid_mat="M_PlushLilacDark", lid_roll=0.16))
    n0, _ = hit(bv, (0, 0, 0.138), FRONT)
    H.add_geo(C.bm_to_geo(C.bm_ellipsoid(n0, (0.024, 0.017, 0.016), segs=12, rings=8), "M_PlushPink"))
    H.add_geo(thread_curve(fv, [(0, 0.125), (0, 0.105), (0, 0.086)], r=0.004))
    H.add_geo(thread_curve(fv, smile_pts(0.165, 0.122, 0.045, skew=0.006), r=0.0048, ticks=10, tick_len=0.032))
    for s in (-1, 1):
        for k, z in enumerate((0.134, 0.118, 0.102)):
            p, n = hit(fv, (s * 0.078, 0, z), (s * 0.5, -1, 0))
            e = p + V((s * (0.15 - 0.012 * k), -0.035, (1 - k) * 0.04 + 0.01))
            mid = p.lerp(e, 0.55) + V((0, 0, 0.012))
            if s > 0 and k == 1:                                         # one bent whisker
                e = mid + V((0.02, -0.03, -0.055))
            H.add_geo(C.tube_geo([p - n * 0.006, mid, e], [0.0035, 0.003, 0.002], "M_Thread", segs=5))
    # squashed paper party hat between the ears
    base, bn = hit(bv, (0.045, 0.03, 0.2), (0.12, 0, 1))
    tip = base + V((0.075, -0.01, 0.135))
    hg = C.Geo()
    nseg, nr = 18, 6
    ax2 = (V((0.12, 0, 1))).normalized()
    t, b, _ = C.frame(ax2, up=V((0, 1, 0)))
    verts, faces, mats = [], [], []
    for i in range(nr + 1):
        f = i / nr
        c = base.lerp(tip, f) - ax2 * 0.02 * (1 - f) + V((-0.02 * math.sin(f * math.pi), 0, 0))
        r = 0.064 * (1 - f) + 0.004
        for k in range(nseg):
            a = 2 * math.pi * k / nseg + i * 0.22
            dent = 1 - (0.35 * math.exp(-((f - 0.5) / 0.18) ** 2) * max(0, math.cos(a + 1.9)) ** 2)
            verts.append(c + (t * math.cos(a) + b * math.sin(a)) * r * dent)
    for i in range(nr):
        for k in range(nseg):
            j = (k + 1) % nseg
            faces.append((i * nseg + k, i * nseg + j, (i + 1) * nseg + j, (i + 1) * nseg + k))
            mats.append("M_PatchRed" if (k // 3) % 2 == 0 else "M_PlushCream")
    hg.add(verts, faces, "M_PatchRed")
    hg.mats = mats
    H.add_geo(hg)
    H.add_geo(C.bm_to_geo(C.bm_ellipsoid(tip, (0.022, 0.022, 0.02), segs=10, rings=8), "M_PatchYellow"))
    M = Matrix.Translation(NECK) @ Matrix.Rotation(math.radians(-14), 4, "Y") @ Matrix.Rotation(math.radians(15), 4, "X") \
        @ Matrix.Rotation(math.radians(7), 4, "Z")
    soften(place(H, M).to_object("Head", parent=root, origin=NECK))
    finish(root, [(0, -1, 0.1), (0.7, -1, 0.75), (-1, -0.35, 0.25), (0.6, 1, 0.5)], res=640)


def catmull(p, u):
    n = len(p) - 1
    x = min(n - 1e-6, u * n)
    i = int(x)
    f = x - i
    a, b, c, d = p[max(0, i - 1)], p[i], p[i + 1], p[min(n, i + 2)]
    return 0.5 * ((2 * b) + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f * f + (3 * b - a - 3 * c + d) * f ** 3)


# ==================================================================== small props
def lathe(g, profile, mat, segs=20, m=None):
    bm = C.bm_lathe(profile, segs=segs)
    if m is not None:
        C.bm_apply(bm, m)
    g.add_geo(C.bm_to_geo(bm, mat))
    bm.free()


def build_BareBulb():
    g = C.Geo()
    lathe(g, [(0, 0), (0.05, 0), (0.054, -0.006), (0.052, -0.016), (0.03, -0.028), (0.012, -0.036), (0, -0.036)], "M_StairWhite")
    pts = [V((0.006 * math.sin(k / 16 * math.pi * 2) * math.sin(k / 16 * math.pi), 0, -0.03 - 0.575 * k / 16)) for k in range(17)]
    g.add_geo(C.tube_geo(pts, 0.0065, "M_Cable", segs=8))
    lathe(g, [(0, -0.585), (0.014, -0.585), (0.02, -0.595), (0.027, -0.605), (0.029, -0.65), (0.026, -0.657), (0, -0.657)], "M_Cable")
    lathe(g, [(0, -0.65), (0.021, -0.652), (0.023, -0.658), (0.0205, -0.663), (0.023, -0.668), (0.0205, -0.673), (0.0215, -0.68), (0, -0.68)],
          "M_Metal")
    lathe(g, [(0, -0.672), (0.0185, -0.676), (0.021, -0.69), (0.033, -0.712), (0.046, -0.738), (0.05, -0.76), (0.046, -0.783),
              (0.034, -0.801), (0.017, -0.811), (0, -0.813)], "M_BulbGlow", segs=24)
    ob = g.to_object("BareBulb")
    K.smooth(ob, 50)
    C.empty("LightPoint", (0, 0, -0.755), parent=ob)
    finish(ob, [(0.4, -1, 0.15), (0.2, -1, -0.8)])


def build_ToyHorn():
    """Mouthpiece at +Y, bell towards -Y, paper tongue unrolls along -Y."""
    root = C.empty("ToyHorn", (0, 0, 0), size=0.05)
    m = Matrix.Rotation(math.pi / 2, 4, "X")            # lathe +Z -> -Y
    g = C.Geo()
    lathe(g, [(0, -0.082), (0.0075, -0.082), (0.0095, -0.079), (0.0092, -0.07), (0.0072, -0.062), (0.0072, -0.046), (0, -0.046)],
          "M_HornWhite", 16, m)
    lathe(g, [(0, -0.052), (0.012, -0.052), (0.0145, -0.048), (0.0145, -0.04), (0.012, -0.036), (0, -0.036)], "M_FringeYellow", 18, m)
    # striped bell: bands of one smooth flare, open mouth with an inner wall
    def rad(z):
        f = (z + 0.04) / 0.105
        return 0.0115 + 0.0205 * f ** 2.1
    seg = 24
    zs = [-0.04 + 0.105 * i / 12 for i in range(13)]
    verts, faces, mats = [], [], []
    prof = [(rad(z), z) for z in zs] + [(rad(zs[-1]) + 0.0025, 0.0675), (rad(zs[-1]) + 0.001, 0.0705), (rad(zs[-1]) - 0.003, 0.0695),
                                        (0.022, 0.055), (0.016, 0.042), (0.0001, 0.04)]
    for r, z in prof:
        for k in range(seg):
            a = 2 * math.pi * k / seg + z * 14.0        # the mesh itself spirals, so stripe edges stay clean
            verts.append(m @ V((math.cos(a) * r, math.sin(a) * r, z)))
    for i in range(len(prof) - 1):
        for k in range(seg):
            j = (k + 1) % seg
            faces.append((i * seg + k, i * seg + j, (i + 1) * seg + j, (i + 1) * seg + k))
            if i < 12:
                mats.append(["M_FringePink", "M_HornWhite"][(k // 3) % 2])
            elif i < 15:
                mats.append("M_FringeYellow")
            else:
                mats.append("M_FringePurple")
    bell = C.Geo().add(verts, faces, "M_FringePink")
    bell.mats = mats
    g.add_geo(bell)
    K.smooth(g.to_object("Body", parent=root), 50)

    # tongue: flattened paper tube, coloured bands, rounded nose, faint lengthwise crease
    L, Y0 = 0.186, 0.052
    seg = 14
    cols = ["M_FringeBlue", "M_FringeYellow", "M_FringePink", "M_FringeGreen", "M_FringeOrange"]
    rows = [(0.0, 1.0)] + [(i / 10 * 0.92, 1.0) for i in range(1, 11)] + [(0.965, 0.86), (0.99, 0.55), (1.0, 0.15)]
    verts, faces, mats = [], [], []
    for f, s in rows:
        w = (0.0125 + 0.0045 * min(1, f * 4)) * s
        h = (0.0085 - 0.001 * f) * (s if s < 1 else 1)
        for k in range(seg):
            a = 2 * math.pi * k / seg
            verts.append(V((math.cos(a) * w, -(Y0 + L * f), math.sin(a) * h * (1 - 0.22 * abs(math.sin(a)) ** 8))))
    for i in range(len(rows) - 1):
        for k in range(seg):
            j = (k + 1) % seg
            faces.append((i * seg + k, i * seg + j, (i + 1) * seg + j, (i + 1) * seg + k))
            mats.append(cols[min(i, 10) // 2 % 5])
    faces += [tuple(reversed(range(seg))), tuple((len(rows) - 1) * seg + k for k in range(seg))]
    mats += [cols[0], cols[0]]
    r = C.Geo().add(verts, faces, cols[0])
    r.mats = mats
    K.smooth(r.to_object("Roll", parent=root, origin=V((0, -Y0, 0))), 50)
    finish(root, [(0.9, -0.7, 0.5), (0.35, -1, 0.35), (1, 0.5, 0.2)])


def build_Padlock():
    root = C.empty("Padlock", (0, 0, 0), size=0.05)
    g = C.Geo()
    # one loft of rounded rectangles: soft body with two raised bands
    prof = [(-0.018, 0.0), (-0.008, 0.002), (-0.002, 0.008), (0, 0.017), (0, 0.020), (0.0035, 0.0215), (0.0035, 0.0325),
            (0, 0.034), (0, 0.091), (0.0035, 0.0925), (0.0035, 0.1035), (0, 0.105), (0, 0.108), (-0.002, 0.117), (-0.008, 0.123),
            (-0.018, 0.125)]
    hw, hd, cr, n = 0.0765, 0.0315, 0.0245, 6
    verts, faces, mats = [], [], []
    for off, z in prof:
        for q, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
            for k in range(n):
                a = math.pi / 2 * (q + k / (n - 1))
                verts.append(V((sx * (hw - cr) + math.cos(a) * (cr + off), sy * (hd - cr) + math.sin(a) * (cr + off), z)))
    seg = 4 * n
    for i in range(len(prof) - 1):
        for k in range(seg):
            j = (k + 1) % seg
            faces.append((i * seg + k, i * seg + j, (i + 1) * seg + j, (i + 1) * seg + k))
            mats.append("M_BrassDark" if i in (4, 5, 6, 8, 9, 10) else "M_Brass")
    faces += [tuple(reversed(range(seg))), tuple((len(prof) - 1) * seg + k for k in range(seg))]
    mats += ["M_Brass"] * 2
    bg = C.Geo().add(verts, faces, "M_Brass")
    bg.mats = mats
    g.add_geo(bg)
    # keyhole plate and keyhole
    m = Matrix.Translation(V((0, -0.031, 0.0625))) @ Matrix.Rotation(math.pi / 2, 4, "X")
    lathe(g, [(0, -0.004), (0.028, -0.004), (0.029, 0.002), (0.026, 0.005), (0, 0.005)], "M_BrassDark", 24, m)
    kh = [(0.0095 * math.cos(a), 0.009 + 0.0095 * math.sin(a)) for a in [math.radians(-50 + 280 * k / 14) for k in range(15)]]
    kh += [(-0.0085, -0.018), (0.0085, -0.018)]
    pts = [V((x, -0.0372, 0.0625 + z)) for x, z in kh]
    g.add_geo(C.slab_geo(pts, FRONT, 0.002, "M_Ink"))
    for sx in (-1, 1):
        lathe(g, [(0, 0.118), (0.0165, 0.118), (0.0165, 0.127), (0.0145, 0.129), (0, 0.129)], "M_BrassDark", 16,
              Matrix.Translation(V((sx * 0.045, 0, 0))))
        g.add_geo(C.disc_geo((sx * 0.045, 0, 0.1298), UP, 0.0122, "M_Ink", segs=16))   # socket, seen once unlocked
    K.smooth(g.to_object("Body", parent=root), 40)
    s = []
    for k in range(4):
        s.append(V((-0.045, 0, 0.09 + 0.012 * k)))
    s += [V((-0.045 * math.cos(a), 0, 0.142 + 0.047 * math.sin(a))) for a in [math.pi * k / 16 for k in range(17)]]
    s += [V((0.045, 0, 0.126)), V((0.045, 0, 0.108))]
    K.smooth(C.tube_geo(s, 0.011, "M_Metal", segs=12).to_object("Shackle", parent=root, origin=V((-0.045, 0, 0.125))), 50)
    finish(root, [(0.4, -1, 0.3), (-0.6, 1, 0.5)])


STEPS, RISE, TREAD = 14, 3.0 / 14, 0.27


def build_SkyStairs():
    g = C.Geo()
    W = 1.1
    lip, th = 0.024, 0.072
    # solid saw-tooth core with a sloping underside; treads are separate rounded slabs
    core = []
    for i in range(STEPS):
        core.append((lip + i * TREAD, i * RISE + (0.0 if i == 0 else -0.012)))
        core.append((lip + i * TREAD, (i + 1) * RISE - 0.012))
    yb = STEPS * TREAD - 0.004
    top = [(yb, STEPS * RISE - 0.012)]
    bottom = [(yb, STEPS * RISE - 0.36), (0.36, 0.0)]
    ow = W / 2 - 0.02
    for sx in (-1, 1):
        # side skins as columns so the polygons stay simple
        for i in range(STEPS):
            y0, y1 = lip + i * TREAD, (lip + (i + 1) * TREAD if i < STEPS - 1 else yb)
            z1 = (i + 1) * RISE - 0.012

            def under(y):
                if y <= 0.36:
                    return 0.0
                f = (y - 0.36) / (yb - 0.36)
                return f * (STEPS * RISE - 0.36)
            ys = [y0] + ([0.36] if y0 < 0.36 < y1 else []) + [y1]
            pts = [V((sx * ow, y, under(y))) for y in ys] + [V((sx * ow, y1, z1)), V((sx * ow, y0, z1))]
            f = tuple(range(len(pts)))
            g.add(pts, [f if sx > 0 else tuple(reversed(f))], "M_StairShade")
    for i in range(STEPS):  # risers
        y = lip + i * TREAD
        z0, z1 = i * RISE - (0.012 if i else 0), (i + 1) * RISE - 0.012
        g.add([V((-ow, y, z0)), V((ow, y, z0)), V((ow, y, z1)), V((-ow, y, z1))], [(0, 1, 2, 3)], "M_StairShade")
    zb = STEPS * RISE - 0.36
    g.add([V((-ow, yb, zb)), V((ow, yb, zb)), V((ow, yb, STEPS * RISE - 0.012)), V((-ow, yb, STEPS * RISE - 0.012))], [(3, 2, 1, 0)], "M_StairShade")
    g.add([V((-ow, 0.36, 0)), V((ow, 0.36, 0)), V((ow, yb, zb)), V((-ow, yb, zb))], [(3, 2, 1, 0)], "M_StairShade")
    g.add([V((-ow, lip, 0)), V((ow, lip, 0)), V((ow, 0.36, 0)), V((-ow, 0.36, 0))], [(3, 2, 1, 0)], "M_StairShade")
    for i in range(STEPS):
        y0 = i * TREAD
        d = TREAD + lip + 0.012 if i < STEPS - 1 else TREAD
        rbox(g, (0, y0 + d / 2, (i + 1) * RISE - th / 2), (W, d, th), "M_StairWhite", 0.026, segs=3)
    ob = g.to_object("SkyStairs")
    K.smooth(ob, 35)
    finish(ob, [(0.6, -1, 0.35), (0, -1, 0.25), (-0.9, 0.8, -0.25)])


def build_SkyDoor():
    root = C.empty("SkyDoor", (0, 0, 0), size=0.1)
    W, H, D, F = 1.0, 2.1, 0.13, 0.085
    g = C.Geo()
    for sx in (-1, 1):
        rbox(g, (sx * (W / 2 - F / 2), 0, (H - 0.02) / 2), (F, D, H - 0.02), "M_StairWhite", 0.016, segs=3)
    rbox(g, (0, 0, H - 0.05), (W, D + 0.016, 0.10), "M_StairWhite", 0.018, segs=3)
    rbox(g, (0, 0, 0.0125), (W - 2 * F + 0.03, D - 0.012, 0.025), "M_StairShade", 0.008)
    # inner stop the leaf closes against
    iw = W / 2 - F
    for sx in (-1, 1):
        rbox(g, (sx * (iw - 0.006), 0.036, 1.0), (0.03, 0.022, 1.99), "M_StairShade", 0.005)
    rbox(g, (0, 0.036, H - 0.108), (2 * iw, 0.022, 0.03), "M_StairShade", 0.005)
    K.smooth(g.to_object("Frame", parent=root), 35)

    lw = 2 * iw - 0.012
    z0, z1 = 0.031, H - 0.106
    yl, tl = -0.002, 0.045
    piv = V((-iw + 0.006, yl - tl / 2, z0))
    piv.z = 0.0
    lf = C.Geo()
    rbox(lf, (0, yl, (z0 + z1) / 2), (lw, tl, z1 - z0), "M_DoorBlack", 0.009)
    for side in (-1, 1):
        y = yl + side * tl / 2
        for cx in (-0.185, 0.185):
            for cz, h in ((0.50, 0.66), (1.40, 0.92)):
                rbox(lf, (cx, y, cz), (0.29, 0.016, h), "M_DoorBlackPanel", 0.007)
                rbox(lf, (cx, y + side * 0.006, cz), (0.215, 0.018, h - 0.075), "M_DoorBlack", 0.008)
        m = Matrix.Translation(V((lw / 2 - 0.05, y, 0.985))) @ Matrix.Rotation(math.pi / 2 * (1 if side < 0 else -1), 4, "X")
        lathe(lf, [(0, -0.004), (0.026, -0.004), (0.027, 0.004), (0.022, 0.008), (0.011, 0.011), (0.0105, 0.026), (0.02, 0.031),
                   (0.0285, 0.043), (0.0275, 0.056), (0.017, 0.066), (0, 0.068)] if side < 0 else
              [(0, -0.004), (0.024, -0.004), (0.024, 0.004), (0.016, 0.0115), (0, 0.0115)], "M_Brass", 18, m)
    K.smooth(lf.to_object("Leaf", parent=root, origin=piv), 35)
    v = C.Geo()
    v.add_geo(C.bm_to_geo(C.bm_xform(C.prim_box(W - 0.05, 0.006, H - 0.045), (0, 0.0555, (H - 0.045) / 2 + 0.004)), "M_Void"))
    v.to_object("Void", parent=root)

    def opened(meshes):
        leaf = next(o for o in meshes if o.name == "Leaf")

        def a():
            leaf.rotation_euler.z = math.radians(-75)
            bpy.context.view_layer.update()

        def b():
            leaf.rotation_euler.z = 0
            bpy.context.view_layer.update()
        return [{"objs": meshes, "dir": (0.5, -1, 0.2), "before": a, "after": b}]
    finish(root, [(0.4, -1, 0.15), (-0.5, 1, 0.2)], extra=opened)


ALL = ["StoryChair", "Mascot_Bunny", "Mascot_Bear", "Mascot_Cat", "BareBulb", "ToyHorn", "Padlock", "SkyStairs", "SkyDoor"]

if __name__ == "__main__":
    names = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for name in names or ALL:
        start()
        globals()["build_" + name]()
