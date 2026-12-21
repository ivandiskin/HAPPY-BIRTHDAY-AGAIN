"""Shared helpers for "Happy Birthday Again" art assets.

Run asset scripts headless:
  blender.exe --background --factory-startup --python ArtSource/blender/<script>.py

Conventions
  * metres, Blender Z-up, asset FRONT faces Blender -Y
  * only the 7 palette materials below
  * every script rebuilds its asset from an empty scene
"""
import bpy
import bmesh
import math
import os
import random
import sys
from mathutils import Vector, Matrix, Euler
from mathutils.bvhtree import BVHTree

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))).replace("\\", "/")
BLEND_DIR = ROOT + "/ArtSource/blend"
RENDER_DIR = ROOT + "/ArtSource/renders"
FBX_DIR = ROOT + "/Assets/_Game/Art/Models"

PALETTE = {
    "M_Main": "E8465B",
    "M_Yellow": "F2B33D",
    "M_Teal": "3E8E86",
    "M_Cream": "F1E4C8",
    "M_Kraft": "C8A06A",
    "M_Cardboard": "9C7448",
    "M_Ink": "2B2420",
}


# ---------------------------------------------------------------- scene / materials
def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for m in list(bpy.data.materials):
        bpy.data.materials.remove(m)


def _srgb_to_lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def hex_lin(h):
    return tuple(_srgb_to_lin(int(h[i:i + 2], 16) / 255.0) for i in (0, 2, 4))


# Extra named colours registered by asset scripts (mat_hex). Names must start with "M_".
EXTRA = {}


def mat_hex(name, hexcol, rough=0.85, emission=None):
    """Register + return a material that is not in the base palette (e.g. rainbow fringe colours)."""
    assert name.startswith("M_"), name
    EXTRA[name] = (hexcol, rough, emission)
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    col = hex_lin(hexcol)
    m.diffuse_color = (*col, 1.0)
    m.roughness = rough
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*col, 1.0)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = 0.0
    if emission:
        try:
            bsdf.inputs["Emission Color"].default_value = (*hex_lin(emission), 1.0)
            bsdf.inputs["Emission Strength"].default_value = 1.0
        except KeyError:
            pass
    return m


def mat(name):
    if name in EXTRA and name not in PALETTE:
        h, r, e = EXTRA[name]
        return mat_hex(name, h, r, e)
    assert name in PALETTE, name
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    col = hex_lin(PALETTE[name])
    m.diffuse_color = (*col, 1.0)
    m.roughness = 0.85
    m.metallic = 0.0
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*col, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.85
    bsdf.inputs["Metallic"].default_value = 0.0
    return m


# ---------------------------------------------------------------- geometry accumulator
class Geo:
    """Simple vertex/face/material accumulator -> one mesh object."""

    def __init__(self):
        self.verts = []
        self.faces = []
        self.mats = []  # material name per face

    def add(self, verts, faces, matname):
        base = len(self.verts)
        self.verts.extend(Vector(v) for v in verts)
        for f in faces:
            self.faces.append(tuple(base + i for i in f))
            self.mats.append(matname)
        return self

    def add_geo(self, other, matrix=None):
        base = len(self.verts)
        if matrix is None:
            self.verts.extend(Vector(v) for v in other.verts)
        else:
            self.verts.extend(matrix @ Vector(v) for v in other.verts)
        for f, m in zip(other.faces, other.mats):
            self.faces.append(tuple(base + i for i in f))
            self.mats.append(m)
        return self

    def transformed(self, matrix):
        g = Geo()
        g.add_geo(self, matrix)
        return g

    def centroid(self):
        if not self.verts:
            return Vector()
        s = Vector()
        for v in self.verts:
            s += v
        return s / len(self.verts)

    def bounds(self):
        xs = [v.x for v in self.verts]
        ys = [v.y for v in self.verts]
        zs = [v.z for v in self.verts]
        return Vector((min(xs), min(ys), min(zs))), Vector((max(xs), max(ys), max(zs)))

    def to_object(self, name, parent=None, origin=None):
        """origin: None -> world origin; 'center' -> bbox centre; Vector -> that point."""
        if origin == "center":
            lo, hi = self.bounds()
            origin = (lo + hi) * 0.5
        elif origin is None:
            origin = Vector()
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(v - origin) for v in self.verts], [], self.faces)
        names = []
        for m in self.mats:
            if m not in names:
                names.append(m)
        for n in names:
            me.materials.append(mat(n))
        idx = {n: i for i, n in enumerate(names)}
        for p, m in zip(me.polygons, self.mats):
            p.material_index = idx[m]
        me.validate(clean_customdata=False)
        me.update()
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        ob.location = origin
        if parent is not None:
            set_parent(ob, parent)
        return ob


def empty(name, loc=(0, 0, 0), parent=None, size=0.05):
    ob = bpy.data.objects.new(name, None)
    ob.empty_display_type = "PLAIN_AXES"
    ob.empty_display_size = size
    bpy.context.scene.collection.objects.link(ob)
    ob.location = Vector(loc)
    if parent is not None:
        set_parent(ob, parent)
    return ob


def set_parent(child, parent):
    """Parent keeping world position (parents are never rotated/scaled here)."""
    bpy.context.view_layer.update()
    wm = child.matrix_world.copy()
    child.parent = parent
    child.matrix_parent_inverse = Matrix.Identity(4)
    bpy.context.view_layer.update()
    child.matrix_world = wm


def world_loc(ob):
    bpy.context.view_layer.update()
    return ob.matrix_world.translation.copy()


# ---------------------------------------------------------------- bmesh primitives
def bm_to_geo(bm, matname):
    g = Geo()
    bm.verts.index_update()
    g.verts = [v.co.copy() for v in bm.verts]
    for f in bm.faces:
        g.faces.append(tuple(v.index for v in f.verts))
        g.mats.append(matname)
    return g


def geo_to_bm(g):
    bm = bmesh.new()
    vs = [bm.verts.new(v) for v in g.verts]
    for f in g.faces:
        try:
            bm.faces.new([vs[i] for i in f])
        except ValueError:
            pass
    bm.normal_update()
    return bm


def prim_sphere(radius=1.0, segs=16, rings=10):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=radius)
    return bm


def prim_cone(r1, r2, depth, segs=12, cap=True):
    """Along +Z from z=0 to z=depth (r1 at bottom, r2 at top)."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=segs,
                          radius1=r1, radius2=r2, depth=depth)
    bmesh.ops.translate(bm, verts=bm.verts, vec=(0, 0, depth / 2))
    return bm


def prim_box(sx, sy, sz):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, verts=bm.verts, vec=(sx, sy, sz))
    return bm


def bm_xform(bm, loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
    m = Matrix.Translation(Vector(loc)) @ Euler(rot, "XYZ").to_matrix().to_4x4() @ \
        Matrix.Diagonal((*scale, 1.0))
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
    bm.normal_update()
    return bm


def bm_jitter(bm, amount, rng):
    for v in bm.verts:
        v.co += Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))) * amount
    bm.normal_update()
    return bm


def geo_prim(bm, matname, loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1), jitter=0.0, rng=None):
    bm_xform(bm, loc, rot, scale)
    if jitter and rng:
        bm_jitter(bm, jitter, rng)
    g = bm_to_geo(bm, matname)
    bm.free()
    return g


def tube_geo(points, radii, matname, segs=8, cap=True):
    """Tube along a polyline. radii: float or list."""
    if not isinstance(radii, (list, tuple)):
        radii = [radii] * len(points)
    pts = [Vector(p) for p in points]
    g = Geo()
    rings = []
    prev_n = None
    for i, p in enumerate(pts):
        if i == 0:
            t = (pts[1] - pts[0]).normalized()
        elif i == len(pts) - 1:
            t = (pts[-1] - pts[-2]).normalized()
        else:
            t = (pts[i + 1] - pts[i - 1]).normalized()
        if prev_n is None:
            ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
            n = t.cross(ref).normalized()
        else:
            n = (prev_n - t * prev_n.dot(t)).normalized()
        prev_n = n
        b = t.cross(n)
        ring = []
        for k in range(segs):
            a = 2 * math.pi * k / segs
            ring.append(p + (n * math.cos(a) + b * math.sin(a)) * radii[i])
        rings.append(ring)
    verts = [v for r in rings for v in r]
    faces = []
    for i in range(len(rings) - 1):
        for k in range(segs):
            a = i * segs + k
            b2 = i * segs + (k + 1) % segs
            faces.append((a, b2, b2 + segs, a + segs))
    if cap:
        faces.append(tuple(reversed(range(segs))))
        last = (len(rings) - 1) * segs
        faces.append(tuple(last + k for k in range(segs)))
    g.add(verts, faces, matname)
    return g


def disc_geo(center, normal, radius, matname, segs=10, rng=None, wobble=0.0, up=None):
    """Flat polygon facing `normal`."""
    n = Vector(normal).normalized()
    ref = up if up is not None else (Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((1, 0, 0)))
    t = n.cross(ref).normalized()
    b = n.cross(t)
    verts = []
    for k in range(segs):
        a = 2 * math.pi * k / segs
        r = radius * (1 + (rng.uniform(-wobble, wobble) if rng else 0))
        verts.append(Vector(center) + (t * math.cos(a) + b * math.sin(a)) * r)
    g = Geo().add(verts, [tuple(range(segs))], matname)
    # make sure it faces n
    f = g.faces[0]
    fn = (verts[1] - verts[0]).cross(verts[2] - verts[0])
    if fn.dot(n) < 0:
        g.faces[0] = tuple(reversed(f))
    return g


def slab_geo(outline, normal, thickness, matname, back_mat=None):
    """Extrude a planar outline (list of Vectors, CCW seen from normal) into a slab."""
    n = Vector(normal).normalized()
    top = [Vector(p) + n * thickness * 0.5 for p in outline]
    bot = [Vector(p) - n * thickness * 0.5 for p in outline]
    k = len(outline)
    g = Geo()
    verts = top + bot
    faces = [tuple(range(k)), tuple(reversed(range(k, 2 * k)))]
    side = []
    for i in range(k):
        j = (i + 1) % k
        side.append((i, i + k, j + k, j))
    # orientation check
    fn = (top[1] - top[0]).cross(top[2] - top[0])
    if fn.dot(n) < 0:
        faces = [tuple(reversed(f)) for f in faces]
        side = [tuple(reversed(f)) for f in side]
    g.add(verts, faces[:1], matname)
    gb = Geo().add(verts, faces[1:] + side, back_mat or matname)
    g.add_geo(gb)
    # add_geo duplicated verts; fine (flat shading)
    return g


# ---------------------------------------------------------------- body parts
class Part:
    """A closed body shell (bmesh) with one outer material."""

    def __init__(self, bm, matname="M_Main", fringe=True, name="part"):
        self.bm = bm
        self.matname = matname
        self.fringe = fringe
        self.name = name
        bm.normal_update()
        self.bvh = BVHTree.FromBMesh(bm)

    def refresh(self):
        self.bm.normal_update()
        self.bvh = BVHTree.FromBMesh(self.bm)

    def inside(self, p, margin=0.0):
        loc, nrm, idx, dist = self.bvh.find_nearest(p)
        if loc is None:
            return False
        return (p - loc).dot(nrm) < -margin

    def geo(self):
        return bm_to_geo(self.bm, self.matname)


def point_inside_any(parts, p, skip=None, margin=0.0):
    for pt in parts:
        if pt is skip:
            continue
        if pt.inside(p, margin):
            return True
    return False


# ---------------------------------------------------------------- fringe
class Item:
    """A small piece of geometry with an anchor (used to assign to pieces)."""
    __slots__ = ("anchor", "geo", "kind")

    def __init__(self, anchor, geo, kind="fringe"):
        self.anchor = Vector(anchor)
        self.geo = geo
        self.kind = kind


def strip_geo(anchor, n, d, w, l, matname, rng, curl=0.22, segs=2):
    """A slightly curled crepe strip hanging from `anchor` along d, facing n."""
    n = n.normalized()
    d = d.normalized()
    t = n.cross(d).normalized()
    verts = []
    skew = rng.uniform(-0.25, 0.25) * w
    for s in range(segs + 1):
        f = s / segs
        c = anchor + d * (l * f) + n * (l * curl * f * f) + t * (skew * f)
        ww = w * (1.0 - 0.12 * f)
        lt = 0.0
        rt = 0.0
        if s == segs:  # wonky scissor cut
            lt = rng.uniform(-0.18, 0.18) * l
            rt = rng.uniform(-0.18, 0.18) * l
        verts.append(c - t * ww * 0.5 + d * lt)
        verts.append(c + t * ww * 0.5 + d * rt)
    faces = []
    for s in range(segs):
        a = s * 2
        faces.append((a, a + 1, a + 3, a + 2))
    g = Geo().add(verts, faces, matname)
    fn = (verts[1] - verts[0]).cross(verts[2] - verts[0])
    if fn.dot(n) < 0:
        g.faces = [tuple(reversed(f)) for f in g.faces]
    return g


def _tri_list(bm):
    bm.normal_update()
    tris = []
    for f in bm.faces:
        vs = f.verts[:]
        for k in range(1, len(vs) - 1):
            tri = (vs[0], vs[k], vs[k + 1])
            tris.append(([v.co.copy() for v in tri], [v.normal.copy() for v in tri], f.normal.copy()))
    return tris


def add_fringe(part, all_parts, rng, colors, axis=(0, 0, 1), row_step=0.03,
               strip_w=(0.022, 0.034), strip_l=(0.045, 0.07), spacing=0.8, offset=0.004,
               curl=0.22, row_phase=0.0, keep=None, drop_low=0.0):
    """Cover `part` with rows of strips. Rows are slices perpendicular to `axis`.

    colors: function(row_index, rng) -> material name, or list cycled per row.
    keep: optional function(point, normal) -> bool to filter strips.
    Returns a list of Item.
    """
    axis = Vector(axis).normalized()
    tris = _tri_list(part.bm)
    hs = [v.co.dot(axis) for v in part.bm.verts]
    hmin, hmax = min(hs), max(hs)
    pcenter = sum((v.co for v in part.bm.verts), Vector()) / len(part.bm.verts)
    items = []
    h = hmax - row_step * (0.35 + row_phase)
    row = 0
    while h > hmin + row_step * 0.15 + drop_low:
        if callable(colors):
            cname = colors(row, rng)
        else:
            cname = colors[row % len(colors)]
        hh = h + rng.uniform(-0.15, 0.15) * row_step
        carry = rng.uniform(0, 0.02)
        for (vs, ns, fn) in tris:
            ds = [v.dot(axis) - hh for v in vs]
            pts = []
            for a, b in ((0, 1), (1, 2), (2, 0)):
                if (ds[a] > 0) != (ds[b] > 0):
                    f = ds[a] / (ds[a] - ds[b])
                    pts.append((vs[a].lerp(vs[b], f), ns[a].lerp(ns[b], f).normalized()))
            if len(pts) != 2:
                continue
            (p0, n0), (p1, n1) = pts
            seg = (p1 - p0).length
            pos = carry
            while pos < seg:
                f = pos / seg if seg > 1e-9 else 0
                p = p0.lerp(p1, f)
                nrm = n0.lerp(n1, f)
                if nrm.length < 1e-6:
                    nrm = fn.copy()
                nrm.normalize()
                w = rng.uniform(*strip_w)
                pos += w * spacing * rng.uniform(0.85, 1.15)
                if point_inside_any(all_parts, p, skip=part, margin=0.002):
                    continue
                if keep and not keep(p, nrm):
                    continue
                down = -axis
                ndot = nrm.dot(axis)
                l = rng.uniform(*strip_l)
                if ndot > 0.7:
                    # up-facing: strips lie flat, pointing away from the part centre
                    r = p - pcenter
                    d = r - nrm * r.dot(nrm)
                    if d.length < 1e-4:
                        d = nrm.orthogonal()
                elif ndot < -0.7:
                    # down-facing: short strips hanging down
                    d = down + nrm * 0.35
                    l *= 0.7
                else:
                    d = down - nrm * down.dot(nrm)
                d.normalize()
                ang = rng.uniform(-0.22, 0.22)
                d = (Matrix.Rotation(ang, 3, nrm) @ d).normalized()
                anchor = p + nrm * (offset + rng.uniform(0, 0.003))
                items.append(Item(p, strip_geo(anchor, nrm, d, w, l, cname, rng, curl=curl * rng.uniform(0.6, 1.4))))
            carry = pos - seg
        h -= row_step
        row += 1
    return items


def row_colors(main="M_Main", accents=("M_Yellow", "M_Teal", "M_Cream"), every=3):
    def f(row, rng):
        if row % every == every - 1:
            return accents[(row // every) % len(accents)]
        return main
    return f


# ---------------------------------------------------------------- surface queries
def body_bvh(parts):
    g = Geo()
    for p in parts:
        g.add_geo(p.geo())
    bm = geo_to_bm(g)
    bvh = BVHTree.FromBMesh(bm)
    bm.free()
    return bvh


def surface_hit(bvh, center, direction):
    d = Vector(direction).normalized()
    origin = Vector(center) + d * 5.0
    loc, nrm, idx, dist = bvh.ray_cast(origin, -d, 10.0)
    if loc is None:
        return None, None
    if nrm.dot(d) < 0:
        nrm = -nrm
    return loc, nrm


def frame(n, up=Vector((0, 0, 1))):
    n = Vector(n).normalized()
    ref = up if abs(n.dot(up)) < 0.95 else Vector((1, 0, 0))
    t = ref.cross(n).normalized()  # horizontal-ish
    b = n.cross(t).normalized()  # up-ish
    return t, b, n


# ---------------------------------------------------------------- damage overlays
def crumple_patch(center, n, radius, matname, rng, segs=9, lift=0.018, crease_mat="M_Ink"):
    """Crumpled flattened paper patch + a couple of marker crease lines."""
    t, b, n = frame(n)
    c = center + n * lift
    ring = []
    for k in range(segs):
        a = 2 * math.pi * k / segs + rng.uniform(-0.2, 0.2)
        r = radius * rng.uniform(0.65, 1.15)
        ring.append(c + (t * math.cos(a) + b * math.sin(a)) * r + n * rng.uniform(-0.25, 0.35) * radius * 0.4)
    mid = c - n * radius * 0.15  # dent: centre pushed in
    verts = [mid] + ring
    faces = []
    for k in range(segs):
        faces.append((0, 1 + k, 1 + (k + 1) % segs))
    g = Geo().add(verts, faces, matname)
    for i, f in enumerate(g.faces):
        vs = [g.verts[j] for j in f]
        if (vs[1] - vs[0]).cross(vs[2] - vs[0]).dot(n) < 0:
            g.faces[i] = tuple(reversed(f))
    # creases
    for _ in range(2):
        k = rng.randrange(segs)
        p0 = mid + n * 0.003
        p1 = ring[k] + n * 0.003
        dirv = (p1 - p0)
        side = n.cross(dirv).normalized() * 0.003
        g.add([p0 - side, p0 + side, p1 + side, p1 - side], [(0, 1, 2, 3)], crease_mat)
        fv = g.verts[-4:]
        if (fv[1] - fv[0]).cross(fv[2] - fv[0]).dot(n) < 0:
            g.faces[-1] = tuple(reversed(g.faces[-1]))
    return g


def torn_hole(center, n, radius, rng, outer_mat="M_Cardboard", inner_mat="M_Ink", lift=0.016, segs=11):
    """Jagged torn ring (cardboard edge) around a dark hole."""
    t, b, n = frame(n)
    c = center + n * lift
    g = Geo()
    inner = []
    outer = []
    for k in range(segs):
        a = 2 * math.pi * k / segs
        ri = radius * rng.uniform(0.75, 1.0)
        ro = ri + radius * rng.uniform(0.18, 0.45) * (1.6 if k % 2 else 0.8)
        dirv = t * math.cos(a) + b * math.sin(a)
        inner.append(c + dirv * ri - n * 0.004)
        outer.append(c + dirv * ro + n * rng.uniform(-0.004, 0.01))
    base = 0
    verts = inner + outer
    faces = []
    for k in range(segs):
        j = (k + 1) % segs
        faces.append((k, segs + k, segs + j, j))
    g.add(verts, faces, outer_mat)
    hole = [c - n * 0.006 + (p - c) * 1.02 for p in inner]
    g.add(hole, [tuple(range(segs))], inner_mat)
    # orientation fix
    for i, f in enumerate(g.faces):
        vs = [g.verts[j] for j in f]
        fn = (vs[1] - vs[0]).cross(vs[2] - vs[0])
        if fn.length > 1e-12 and fn.dot(n) < 0:
            g.faces[i] = tuple(reversed(f))
    return g


def candy_small(kind, rng, size=0.05):
    """Small candies for holes / bursts. Returns Geo centred at origin."""
    cols = ["M_Yellow", "M_Teal", "M_Cream", "M_Main"]
    if kind == "round":
        return geo_prim(prim_sphere(size * 0.45, 8, 6), rng.choice(cols))
    if kind == "wrapped":
        g = geo_prim(prim_sphere(size * 0.32, 8, 6), rng.choice(cols), scale=(1.3, 1, 1))
        c2 = rng.choice(cols)
        g.add_geo(geo_prim(prim_cone(size * 0.05, size * 0.28, size * 0.3, segs=6), c2,
                           loc=(size * 0.35, 0, 0), rot=(0, math.pi / 2, 0)))
        g.add_geo(geo_prim(prim_cone(size * 0.05, size * 0.28, size * 0.3, segs=6), c2,
                           loc=(-size * 0.35, 0, 0), rot=(0, -math.pi / 2, 0)))
        return g
    # stick
    g = geo_prim(prim_cone(size * 0.12, size * 0.12, size * 1.0, segs=6), rng.choice(cols),
                 loc=(0, 0, -size * 0.5))
    return g


def candies_in_hole(center, n, rng, count=3, size=0.05):
    t, b, n = frame(n)
    g = Geo()
    for i in range(count):
        kind = rng.choice(["round", "wrapped", "stick"])
        cg = candy_small(kind, rng, size * rng.uniform(0.8, 1.15))
        off = t * rng.uniform(-0.6, 0.6) * size + b * rng.uniform(-0.6, 0.6) * size
        rot = Euler((rng.uniform(0, 6.28), rng.uniform(0, 6.28), rng.uniform(0, 6.28))).to_matrix().to_4x4()
        m = Matrix.Translation(center + off + n * size * rng.uniform(0.15, 0.5)) @ rot
        g.add_geo(cg, m)
    return g


def fringe_tuft(center, n, rng, colors=("M_Main", "M_Yellow", "M_Cream"), count=7, length=(0.06, 0.11), lift=0.012):
    """Torn strips sticking out at random angles."""
    t, b, n = frame(n)
    g = Geo()
    for i in range(count):
        dirv = (n * rng.uniform(0.4, 1.0) + t * rng.uniform(-1, 1) + b * rng.uniform(-1, 0.6)).normalized()
        face_n = dirv.orthogonal().normalized()
        p = center + n * lift + t * rng.uniform(-0.02, 0.02) + b * rng.uniform(-0.02, 0.02)
        sg = strip_geo(p, face_n, dirv, rng.uniform(0.02, 0.032), rng.uniform(*length),
                       rng.choice(colors), rng, curl=rng.uniform(-0.3, 0.3))
        g.add_geo(sg)
        # make torn strips visible from both sides
        back = Geo().add(sg.verts, [tuple(reversed(f)) for f in sg.faces], sg.mats[0])
        g.add_geo(back)
    return g


def peeled_flap(center, n, rng, outer_mat="M_Main", inner_mat="M_Cardboard", w=0.09, l=0.12, lift=0.012,
                hang=Vector((0, 0, -1))):
    """A torn shell flap: hinged at center, hanging down/out. Outer colour one side, cardboard other."""
    t, b, n = frame(n)
    p0 = center + n * lift
    d = (hang + n * 0.55).normalized()
    side = n.cross(d).normalized()
    if side.length < 0.1:
        side = t
    nrm = d.cross(side).normalized()
    if nrm.dot(n) < 0:
        side = -side
        nrm = -nrm
    rows = 3
    verts = []
    for r in range(rows + 1):
        f = r / rows
        c = p0 + d * l * f + nrm * (0.02 * math.sin(f * 3.0))
        ww = w * (1 - 0.35 * f) * rng.uniform(0.85, 1.1)
        verts.append(c - side * ww * 0.5 + d * rng.uniform(-0.01, 0.01))
        verts.append(c + side * ww * 0.5 + d * rng.uniform(-0.01, 0.01))
    faces = [(r * 2, r * 2 + 1, r * 2 + 3, r * 2 + 2) for r in range(rows)]
    g = Geo().add(verts, faces, outer_mat)
    fv = g.verts
    if (fv[1] - fv[0]).cross(fv[2] - fv[0]).dot(nrm) < 0:
        g.faces = [tuple(reversed(f)) for f in g.faces]
    back = Geo().add(verts, [tuple(reversed(f)) for f in g.faces], inner_mat)
    # offset back slightly
    back.verts = [v - nrm * 0.003 for v in back.verts]
    g.add_geo(back)
    return g


# ---------------------------------------------------------------- pieces
def farthest_points(points, n, rng):
    pts = list(points)
    chosen = [rng.choice(pts)]
    dists = [(p - chosen[0]).length for p in pts]
    while len(chosen) < n:
        i = max(range(len(pts)), key=lambda k: dists[k] * rng.uniform(0.85, 1.0))
        chosen.append(pts[i])
        for k, p in enumerate(pts):
            dists[k] = min(dists[k], (p - pts[i]).length)
    return chosen


def shellify(bm, thickness, inner_index):
    """Give an open surface patch thickness: inner surface + rims use inner_index."""
    bm.normal_update()
    faces = list(bm.faces)
    verts = list(bm.verts)
    boundary = []
    for e in bm.edges:
        if len(e.link_faces) == 1:
            f = e.link_faces[0]
            for lp in f.loops:
                if lp.edge == e:
                    boundary.append((lp.vert, lp.link_loop_next.vert))
                    break
    vmap = {}
    for v in verts:
        vmap[v] = bm.verts.new(v.co - v.normal * thickness)
    for f in faces:
        try:
            nf = bm.faces.new([vmap[v] for v in reversed(f.verts)])
            nf.material_index = inner_index
        except ValueError:
            pass
    for a, b in boundary:
        try:
            nf = bm.faces.new([b, a, vmap[a], vmap[b]])
            nf.material_index = inner_index
        except ValueError:
            pass
    bm.normal_update()


def cut_cell(bm_src, seeds, i, planes):
    bm = bm_src.copy()
    for j in range(len(seeds)):
        if j == i:
            continue
        co, no = planes[(min(i, j), max(i, j))]
        if i > j:
            no = -no
        # clear side towards seed j
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        if not bm.faces:
            break
        bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-6, plane_co=co, plane_no=no, clear_outer=True)
    return bm


def make_pieces(parts, items, n_pieces, rng, thickness=0.012, parent=None, plane_jitter=0.25,
                seed_points=None):
    """Voronoi-ish cut of all parts into n_pieces surface shells.

    Fringe/extra items are distributed to the nearest seed. Returns list of objects.
    """
    all_pts = []
    for p in parts:
        all_pts.extend(v.co.copy() for v in p.bm.verts)
    seeds = seed_points or farthest_points(all_pts, n_pieces, rng)
    planes = {}
    for i in range(len(seeds)):
        for j in range(i + 1, len(seeds)):
            mid = (seeds[i] + seeds[j]) * 0.5
            no = (seeds[j] - seeds[i]).normalized()
            jit = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))) * plane_jitter
            no = (no + jit).normalized()
            mid = mid + (seeds[j] - seeds[i]) * rng.uniform(-0.08, 0.08)
            planes[(i, j)] = (mid, no)

    def nearest_cell(p):
        # respect the actual (jittered) planes: a point belongs to cell i if it is on the
        # inner side of every plane of i.
        for i in range(len(seeds)):
            ok = True
            for j in range(len(seeds)):
                if i == j:
                    continue
                co, no = planes[(min(i, j), max(i, j))]
                if i > j:
                    no = -no
                if (p - co).dot(no) > 0:
                    ok = False
                    break
            if ok:
                return i
        return min(range(len(seeds)), key=lambda k: (seeds[k] - p).length)

    cell_geo = [Geo() for _ in seeds]
    for p in parts:
        for i in range(len(seeds)):
            bm = cut_cell(p.bm, seeds, i, planes)
            if len(bm.faces) == 0:
                bm.free()
                continue
            for f in bm.faces:
                f.material_index = 0
            shellify(bm, thickness, 1)
            bm.verts.index_update()
            g = Geo()
            g.verts = [v.co.copy() for v in bm.verts]
            for f in bm.faces:
                g.faces.append(tuple(v.index for v in f.verts))
                g.mats.append(p.matname if f.material_index == 0 else "M_Cardboard")
            cell_geo[i].add_geo(g)
            bm.free()
    for it in items:
        cell_geo[nearest_cell(it.anchor)].add_geo(it.geo)
    objs = []
    k = 1
    for g in cell_geo:
        if len(g.faces) < 4:
            continue
        objs.append(g.to_object("Piece_%02d" % k, parent=parent, origin="center"))
        k += 1
    return objs


# ---------------------------------------------------------------- pinata assembly
def pinata_pipeline(asset_id, parts, items, dmg_geos, n_pieces, candy_point, rng,
                    thickness=0.012, plane_jitter=0.25, side_dir=(1.0, 0.05, 0.12)):
    """Whole + Dmg1..3 + Pieces + CandyPoint -> save, export, render. Returns root."""
    name = "Pinata_" + asset_id
    root = empty(name, (0, 0, 0), size=0.1)
    whole = Geo()
    for p in parts:
        whole.add_geo(p.geo())
    for it in items:
        whole.add_geo(it.geo)
    whole_ob = whole.to_object("Whole", parent=root)
    dmg_obs = [g.to_object("Dmg%d" % (i + 1), parent=root) for i, g in enumerate(dmg_geos)]
    pieces_root = empty("Pieces", (0, 0, 0), parent=root)
    pieces = make_pieces(parts, items, n_pieces, rng, thickness=thickness, parent=pieces_root,
                         plane_jitter=plane_jitter)
    empty("CandyPoint", candy_point, parent=root)
    lo, hi = report(root)
    print("PIECES", len(pieces))
    if hi.z >= 0.0:
        print("WARNING: geometry above the rope point")
    save_blend(name)
    export_fbx(root)

    cp = Vector(candy_point)
    saved = {}

    def explode():
        for pc in pieces:
            saved[pc.name] = pc.location.copy()
            pc.location = pc.location + (pc.location - cp) * 0.7

    def unexplode():
        for pc in pieces:
            pc.location = saved[pc.name]

    render_contact_sheet([
        {"objs": [whole_ob], "dir": (0.45, -1.0, 0.3)},
        {"objs": [whole_ob], "dir": side_dir},
        {"objs": [whole_ob] + dmg_obs, "dir": (-0.35, -1.0, 0.2)},
        {"objs": pieces, "dir": (0.45, -1.0, 0.3), "before": explode, "after": unexplode},
    ], RENDER_DIR + "/" + name + ".png", res=520)
    return root


# ---------------------------------------------------------------- stats / export / render
def hierarchy(root):
    out = [root]
    for c in root.children:
        out.extend(hierarchy(c))
    return out


def tri_count(objs):
    t = 0
    for o in objs:
        if o.type == "MESH":
            for p in o.data.polygons:
                t += len(p.vertices) - 2
    return t


def asset_bounds(objs):
    bpy.context.view_layer.update()
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    for o in objs:
        if o.type != "MESH":
            continue
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            lo = Vector(map(min, lo, w))
            hi = Vector(map(max, hi, w))
    return lo, hi


def apply_transforms(objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    # triangulate everything before export: non-planar quads / concave n-gons (piece rims, stars, mouths)
    # otherwise get flagged "self-intersecting" and discarded by Unity's importer
    for o in objs:
        if o.type == "MESH":
            bm = bmesh.new()
            bm.from_mesh(o.data)
            bmesh.ops.dissolve_degenerate(bm, dist=1e-6, edges=bm.edges[:])
            ngons = [f for f in bm.faces if len(f.verts) > 3]
            if ngons:
                bmesh.ops.triangulate(bm, faces=ngons, quad_method="BEAUTY", ngon_method="EAR_CLIP")
            bm.to_mesh(o.data)
            o.data.update()
            bm.free()


_FBX_PATCHED = False


def _patch_fbx_bake_space_transform():
    """Blender's FBX exporter (bake_space_transform=True) mis-converts the local matrix of
    objects that are GRANDchildren of the root (e.g. Pieces/Piece_01, Candle_1/Flame_1):
    they keep Z-up local transforms. Correct FBX local for a baked child of a baked parent is
    G @ local @ G^-1. Patched at runtime only (Blender install untouched)."""
    global _FBX_PATCHED
    if _FBX_PATCHED:
        return
    from io_scene_fbx import fbx_utils
    OW = fbx_utils.ObjectWrapper
    orig = OW.fbx_object_matrix

    def patched(self, scene_data, rest=False, local_space=False, global_space=False):
        par = self.parent
        if (not global_space and self._tag == "OB" and par is not None and par._tag == "OB"
                and self.use_bake_space_transform(scene_data)
                and par.use_bake_space_transform(scene_data)
                and self.has_valid_parent(scene_data.objects)
                and not self.parented_to_armature):
            s = scene_data.settings
            return s.global_matrix @ self.matrix_local @ s.global_matrix_inv
        return orig(self, scene_data, rest=rest, local_space=local_space, global_space=global_space)

    OW.fbx_object_matrix = patched
    _FBX_PATCHED = True


def export_fbx(root, asset_name=None):
    _patch_fbx_bake_space_transform()
    asset_name = asset_name or root.name
    objs = hierarchy(root)
    apply_transforms(objs)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    os.makedirs(FBX_DIR, exist_ok=True)
    path = FBX_DIR + "/" + asset_name + ".fbx"
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, object_types={"EMPTY", "MESH"},
        mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False)
    return path


def save_blend(asset_name):
    bpy.context.preferences.filepaths.save_version = 0  # no .blend1 backups
    os.makedirs(BLEND_DIR, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_DIR + "/" + asset_name + ".blend")


def setup_render(res=800):
    sc = bpy.context.scene
    try:
        sc.render.engine = "BLENDER_WORKBENCH"
    except TypeError as e:
        print("engine:", e)
    sh = sc.display.shading
    sh.light = "STUDIO"
    sh.color_type = "MATERIAL"
    sh.show_object_outline = True
    sh.object_outline_color = (0.1, 0.08, 0.07)
    sh.show_cavity = False
    sh.show_shadows = True
    try:
        sh.shadow_intensity = 0.35
    except Exception:
        pass
    if sc.world is None:
        sc.world = bpy.data.worlds.new("World")
    sc.world.color = (0.55, 0.6, 0.65)
    sc.render.resolution_x = res
    sc.render.resolution_y = res
    sc.render.film_transparent = False
    sc.render.image_settings.file_format = "PNG"
    try:
        sc.view_settings.view_transform = "Standard"
    except Exception:
        pass


def render_view(objs_visible, path, view_dir=(0.55, -1.0, 0.35), res=800, margin=1.15):
    """Ortho render framing the given objects. Others are hidden."""
    sc = bpy.context.scene
    setup_render(res)
    vis = set(o.name for o in objs_visible)
    saved = {}
    for o in sc.objects:
        saved[o.name] = o.hide_render
        o.hide_render = o.name not in vis
    lo, hi = asset_bounds([o for o in objs_visible])
    center = (lo + hi) * 0.5
    d = Vector(view_dir).normalized()
    cam_data = bpy.data.cameras.new("RenderCam")
    cam_data.type = "ORTHO"
    cam = bpy.data.objects.new("RenderCam", cam_data)
    sc.collection.objects.link(cam)
    dist = (hi - lo).length * 3 + 2
    cam.location = center + d * dist
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    # fit: project bbox corners into camera space
    bpy.context.view_layer.update()
    inv = cam.matrix_world.inverted()
    xs, ys = [], []
    for o in objs_visible:
        if o.type != "MESH":
            continue
        mw = o.matrix_world
        for v in o.data.vertices:
            pc = inv @ (mw @ v.co)
            xs.append(pc.x)
            ys.append(pc.y)
    cx = (max(xs) + min(xs)) / 2
    cy = (max(ys) + min(ys)) / 2
    cam.location = cam.matrix_world @ Vector((cx, cy, 0))
    cam_data.ortho_scale = max(max(xs) - min(xs), max(ys) - min(ys)) * margin
    cam_data.clip_end = dist * 3
    sc.camera = cam
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
    bpy.data.cameras.remove(cam_data)
    for o in sc.objects:
        if o.name in saved:
            o.hide_render = saved[o.name]
    return path


def render_contact_sheet(views, path, res=600):
    """views: list of (objs, view_dir). Renders each and pastes into one PNG row."""
    tmp = []
    for i, v in enumerate(views):
        if isinstance(v, dict):
            objs, vd = v["objs"], v.get("dir", (0.55, -1.0, 0.35))
            before, after = v.get("before"), v.get("after")
        else:
            objs, vd = v
            before = after = None
        p = path.replace(".png", "_tmp%d.png" % i)
        if before:
            before()
        render_view(objs, p, vd, res=res)
        if after:
            after()
        tmp.append(p)
    imgs = [bpy.data.images.load(p) for p in tmp]
    w = sum(im.size[0] for im in imgs)
    h = max(im.size[1] for im in imgs)
    out = bpy.data.images.new("sheet", w, h, alpha=False)
    import array
    buf = array.array("f", [0.0] * (w * h * 4))
    x0 = 0
    for im in imgs:
        iw, ih = im.size
        px = array.array("f", [0.0] * (iw * ih * 4))
        im.pixels.foreach_get(px)
        for row in range(ih):
            s = row * iw * 4
            d = (row * w + x0) * 4
            buf[d:d + iw * 4] = px[s:s + iw * 4]
        x0 += iw
    out.pixels.foreach_set(buf)
    out.filepath_raw = path
    out.file_format = "PNG"
    out.save()
    for im in imgs:
        bpy.data.images.remove(im)
    bpy.data.images.remove(out)
    for p in tmp:
        try:
            os.remove(p)
        except OSError:
            pass
    return path


def report(root):
    objs = hierarchy(root)
    lo, hi = asset_bounds(objs)
    size = hi - lo
    lines = ["ASSET %s tris=%d size=(%.3f, %.3f, %.3f) lo=(%.3f, %.3f, %.3f) hi=(%.3f, %.3f, %.3f)" % (
        root.name, tri_count(objs), size.x, size.y, size.z, *lo, *hi)]
    for o in objs:
        if o.type == "MESH":
            lines.append("   %-14s mesh  tris=%d" % (o.name, tri_count([o])))
        else:
            lines.append("   %-14s empty at (%.3f, %.3f, %.3f)" % (o.name, *world_loc(o)))
    txt = "\n".join(lines)
    print(txt)
    os.makedirs(ROOT + "/ArtSource/stats", exist_ok=True)
    with open(ROOT + "/ArtSource/stats/" + root.name + ".txt", "w") as f:
        f.write(txt + "\n")
    return lo, hi


# ---------------------------------------------------------------- more helpers
def orient(p, direction, roll=0.0):
    """Matrix placing local +Z along `direction` at point p."""
    q = Vector(direction).normalized().to_track_quat("Z", "Y")
    return Matrix.Translation(Vector(p)) @ q.to_matrix().to_4x4() @ Matrix.Rotation(roll, 4, "Z")


def bm_between(p0, p1, r0, r1, segs=10, cap=True):
    """Tapered cylinder bmesh from p0 to p1."""
    p0, p1 = Vector(p0), Vector(p1)
    L = (p1 - p0).length
    bm = prim_cone(r0, r1, L, segs=segs, cap=cap)
    bmesh.ops.transform(bm, matrix=orient(p0, p1 - p0), verts=bm.verts)
    bm.normal_update()
    return bm


def bm_ellipsoid(center, radii, rot=(0, 0, 0), segs=16, rings=10):
    bm = prim_sphere(1.0, segs, rings)
    bm_xform(bm, center, rot, radii)
    return bm


def googly_eye(p, n, size, rng, lift=0.022, look=None):
    """Cream paper disc with an ink pupil, standing proud of the fringe."""
    n = Vector(n).normalized()
    c = Vector(p) + n * lift
    g = Geo()
    g.add_geo(bm_to_geo(prim_cone(size, size * 0.95, 0.008, segs=12), "M_Cream"),
              orient(c - n * 0.004, n, rng.uniform(0, 6.28)))
    t, b, _ = frame(n)
    off = look if look is not None else (t * rng.uniform(-0.3, 0.3) + b * rng.uniform(-0.35, 0.05)) * size
    off = off - n * off.dot(n)
    g.add_geo(disc_geo(c + n * 0.0065 + off, n, size * 0.5, "M_Ink", segs=8))
    return g


def surface_curve(bvh, pts, direction, lift, radius, matname="M_Ink"):
    """Project points onto the surface along `direction` and draw a marker tube."""
    out = []
    for p in pts:
        hit, n = surface_hit(bvh, p, direction)
        if hit is None:
            continue
        out.append(hit + n * lift)
    if len(out) < 2:
        return Geo()
    return tube_geo(out, radius, matname, segs=5)


def twine(points, radius=0.003, matname="M_Cream"):
    return tube_geo(points, radius, matname, segs=5)


def double_sided(g):
    out = Geo()
    out.add_geo(g)
    for f, m in zip(g.faces, g.mats):
        out.faces.append(tuple(reversed(f)))
        out.mats.append(m)
    return out


def bm_lathe(profile, segs=16, center=(0, 0, 0), wobble=0.0, rng=None):
    """Revolve a (r, z) profile around Z. Points with r == 0 become poles.
    Profile goes from top to bottom (or bottom to top); faces are fixed outward."""
    bm = bmesh.new()
    cen = Vector(center)
    rings = []
    for (r, z) in profile:
        if r <= 1e-6:
            rings.append([bm.verts.new(cen + Vector((0, 0, z)))])
        else:
            ring = []
            for k in range(segs):
                a = 2 * math.pi * k / segs
                rr = r * (1 + (rng.uniform(-wobble, wobble) if rng else 0))
                ring.append(bm.verts.new(cen + Vector((math.cos(a) * rr, math.sin(a) * rr, z))))
            rings.append(ring)
    for i in range(len(rings) - 1):
        a, b = rings[i], rings[i + 1]
        if len(a) == 1 and len(b) == 1:
            continue
        if len(a) == 1:
            for k in range(segs):
                bm.faces.new((a[0], b[k], b[(k + 1) % segs]))
        elif len(b) == 1:
            for k in range(segs):
                bm.faces.new((a[k], b[0], a[(k + 1) % segs]))
        else:
            for k in range(segs):
                j = (k + 1) % segs
                bm.faces.new((a[k], b[k], b[j], a[j]))
    for ring in (rings[0], rings[-1]):
        if len(ring) > 1:
            bm.faces.new(ring)
    # orient faces from the 2D profile (recalc_face_normals fails on thin brims)
    pts = [Vector((r, z)) for r, z in profile]
    closed = pts + [Vector((0.0, pts[-1].y)), Vector((0.0, pts[0].y))]  # close through the axis
    area = 0.0
    for i in range(len(closed)):
        a, b = closed[i], closed[(i + 1) % len(closed)]
        area += a.x * b.y - b.x * a.y
    sgn = 1.0 if area > 0 else -1.0
    bm.normal_update()
    segs2d = [(pts[i], pts[i + 1]) for i in range(len(pts) - 1)]
    for f in bm.faces:
        c = f.calc_center_median() - cen
        r = math.hypot(c.x, c.y)
        # nearest profile segment
        best, bd = None, 1e9
        for a, b in segs2d:
            ab = b - a
            t = 0.0 if ab.length_squared < 1e-12 else max(0.0, min(1.0, (Vector((r, c.z)) - a).dot(ab) / ab.length_squared))
            d = (a + ab * t - Vector((r, c.z))).length
            if d < bd:
                bd, best = d, (a, b)
        a, b = best
        dr, dz = b.x - a.x, b.y - a.y
        n2 = Vector((dz, -dr)) * sgn
        radial = Vector((c.x, c.y, 0)).normalized() if r > 1e-6 else Vector((0, 0, 0))
        exp = radial * n2.x + Vector((0, 0, n2.y))
        if f.normal.dot(exp) < 0:
            f.normal_flip()
    bm.normal_update()
    return bm


def bm_apply(bm, matrix):
    bmesh.ops.transform(bm, matrix=matrix, verts=bm.verts)
    bm.normal_update()
    return bm


def bm_lumpy_box(size, center=(0, 0, 0), cuts=2, round_amt=0.35, jitter=0.0, rng=None):
    """Subdivided box, corners rounded toward a sphere, optional jitter."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=2.0)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=cuts, use_grid_fill=True)
    sx, sy, sz = size
    for v in bm.verts:
        q = v.co.copy()
        m = max(abs(q.x), abs(q.y), abs(q.z))
        s = q.normalized() * m
        q = q.lerp(s, round_amt)
        v.co = Vector((q.x * sx / 2, q.y * sy / 2, q.z * sz / 2)) + Vector(center)
    if jitter and rng:
        bm_jitter(bm, jitter, rng)
    bm.normal_update()
    return bm


def finish_asset(root, views=None, res=520, extra_hidden=()):
    """Report, save .blend, export FBX, render a contact sheet."""
    report(root)
    save_blend(root.name)
    export_fbx(root)
    objs = [o for o in hierarchy(root) if o.type == "MESH" and o.name not in extra_hidden]
    views = views or [(0.45, -1.0, 0.35), (-0.9, 0.6, 0.3)]
    render_contact_sheet([{"objs": objs, "dir": d} for d in views], RENDER_DIR + "/" + root.name + ".png", res=res)
    return root


def mesh_root(name, geo, parent=None, origin=None):
    """Mesh object whose origin is at world origin unless given."""
    return geo.to_object(name, parent=parent, origin=origin)
