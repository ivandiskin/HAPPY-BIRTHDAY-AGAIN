"""House: toy cottage for the play-pavilion yard + its one-room bedroom interior.

Root `House` (empty). Origin = floor level at the centre of the door threshold. Front (door) faces Blender -Y,
the body extends toward +Y. Children:
  Shell   walls (outside AND inside faces), roof, trim, window, bedroom floor/ceiling/wallpaper/rug/lamp
  Door    arched leaf, origin at the hinge (left edge seen from outside = -X), closed = rotation 0
  empties DoorLightPoint, MirrorSpot, BedSpot, MomSpot, SitSpot, SideCamSpot, CeilingLightPoint
          (an empty's local -Y axis = its facing direction; for SideCamSpot = where the camera looks)

Usage:
  blender --background --factory-startup --python ArtSource/blender/house.py            build + export + renders
  blender --background --factory-startup --python ArtSource/blender/house.py -- dressed also a preview with
          Bed/Mirror/SmallCake/Mom/Hero_Sit FBX (when they exist) placed at the spots

Also a tiny toolkit (bevelled geo, smooth "toy" normals, perspective renders) imported by bedroom.py.
"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import common as C
from mathutils import Vector, Matrix, Euler

# ---------------------------------------------------------------- materials (registered per build)
MATS = {
    # exterior
    "M_WallCream": ("FBE8C6", 0.85),
    "M_Brick": ("EDAA80", 0.85),
    "M_BaseBrick": ("C9785A", 0.85),
    "M_Wood": ("A9663B", 0.8),
    "M_DoorWood": ("CF8A4E", 0.8),
    "M_KnobGold": ("F5C445", 0.3),
    "M_RoofTile": ("EF586B", 0.8),
    "M_WindowGlass": ("A9DDF6", 0.2),
    "M_TrimWhite": ("FFF7EA", 0.85),
    # interior
    "M_Wallpaper": ("F7CDD7", 0.9),
    "M_WallStripe": ("FDE7ED", 0.9),
    "M_Wainscot": ("BDE6D3", 0.85),
    "M_FloorA": ("DDA267", 0.8),
    "M_FloorB": ("CB8E55", 0.8),
    "M_FloorC": ("E6B57F", 0.8),
    "M_Ceiling": ("FFF6EA", 0.9),
    "M_LampGlow": ("FFF1C4", 0.5, "FFE7A0"),
    "M_RugPink": ("F6A3C2", 0.9),
    "M_RugYellow": ("FCE08E", 0.9),
    # shared rainbow names (brief)
    "M_FringePink": ("FF4FA3", 0.85),
    "M_FringeOrange": ("FF8A2B", 0.85),
    "M_FringeYellow": ("FFD23F", 0.85),
    "M_FringeGreen": ("5ED16A", 0.85),
    "M_FringeBlue": ("3FB8F0", 0.85),
    "M_FringePurple": ("9B5DE5", 0.85),
}


def reg(extra=None):
    for n, v in list(MATS.items()) + list((extra or {}).items()):
        C.mat_hex(n, v[0], v[1], v[2] if len(v) > 2 else None)


# ---------------------------------------------------------------- toolkit
def _no_apply(objs):
    """Export hook: meshes are already triangulated with custom normals by finalize(); nothing is rotated.
    (common.apply_transforms would clear the rotation of the facing empties and drop custom normals.)"""
    return None


def patch_export():
    C.apply_transforms = _no_apply


def box(size, center=(0, 0, 0), mat="M_Wood", rot=None):
    bm = C.prim_box(*size)
    g = C.bm_to_geo(bm, mat)
    bm.free()
    M = Matrix.Translation(Vector(center))
    if rot is not None:
        M = M @ (rot if isinstance(rot, Matrix) else Euler(rot, "XYZ").to_matrix().to_4x4())
    return g.transformed(M)


def bevel(g, width, segs=3, angle=35.0, clamp=True):
    """Round every edge sharper than `angle` with the Bevel modifier; returns a new Geo."""
    ob = g.to_object("_bevel_tmp")
    md = ob.modifiers.new("Bevel", "BEVEL")
    md.width = width
    md.segments = segs
    md.limit_method = "ANGLE"
    md.angle_limit = math.radians(angle)
    md.use_clamp_overlap = clamp
    dg = bpy.context.evaluated_depsgraph_get()
    ev = ob.evaluated_get(dg)
    me = ev.to_mesh()
    names = [m.name for m in ob.data.materials]
    out = C.Geo()
    out.verts = [v.co.copy() for v in me.vertices]
    for p in me.polygons:
        out.faces.append(tuple(p.vertices))
        out.mats.append(names[p.material_index])
    ev.to_mesh_clear()
    mesh = ob.data
    bpy.data.objects.remove(ob)
    bpy.data.meshes.remove(mesh)
    return out


def bbox(size, center=(0, 0, 0), mat="M_Wood", r=0.03, segs=3, rot=None):
    return bevel(box(size, center, mat, rot), r, segs)


def finalize(ob, angle=40.0, weighted=True):
    """Triangulate, smooth-shade (sharp above `angle`) and area-weighted normals so big flat faces stay flat
    while bevels read round. Custom normals go into the FBX."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-6, edges=bm.edges[:])
    ng = [f for f in bm.faces if len(f.verts) > 3]
    if ng:
        bmesh.ops.triangulate(bm, faces=ng, quad_method="BEAUTY", ngon_method="EAR_CLIP")
    bm.to_mesh(me)
    bm.free()
    me.shade_smooth()
    me.set_sharp_from_angle(angle=math.radians(angle))
    if weighted:
        md = ob.modifiers.new("WN", "WEIGHTED_NORMAL")
        md.mode = "FACE_AREA"
        md.weight = 50
        md.keep_sharp = True
        with bpy.context.temp_override(object=ob, active_object=ob, selected_objects=[ob],
                                       selected_editable_objects=[ob]):
            bpy.ops.object.modifier_apply(modifier=md.name)
    me.update()
    return ob


def quad(pts, mat, normal):
    pts = [Vector(p) for p in pts]
    fn = (pts[1] - pts[0]).cross(pts[2] - pts[0])
    if fn.dot(Vector(normal)) < 0:
        pts = pts[::-1]
    return C.Geo().add(pts, [(0, 1, 2, 3)], mat)


def fill_face(loops, normal, mat):
    """Planar face from an outer loop + hole loops (scanfill), oriented to `normal`."""
    bm = bmesh.new()
    for loop in loops:
        vs = [bm.verts.new(Vector(p)) for p in loop]
        for i in range(len(vs)):
            bm.edges.new((vs[i], vs[(i + 1) % len(vs)]))
    bmesh.ops.triangle_fill(bm, use_beauty=True, use_dissolve=False, edges=bm.edges[:], normal=Vector(normal))
    n = Vector(normal)
    for f in bm.faces:
        f.normal_update()
        if f.normal.dot(n) < 0:
            f.normal_flip()
    g = C.bm_to_geo(bm, mat)
    bm.free()
    return g


def strip(loopA, loopB, mat, inward, closed=False):
    """Quads between two parallel loops (wall reveals); `inward(c)` = wanted normal direction at c."""
    g = C.Geo()
    n = len(loopA)
    for i in range(n if closed else n - 1):
        j = (i + 1) % n
        q = [Vector(loopA[i]), Vector(loopA[j]), Vector(loopB[j]), Vector(loopB[i])]
        c = sum(q, Vector()) / 4
        fn = (q[1] - q[0]).cross(q[3] - q[0])
        if fn.dot(inward(c)) < 0:
            q = q[::-1]
        g.add(q, [(0, 1, 2, 3)], mat)
    return g


def closed_tube(points, radius, mat, segs=10, depth_axis=Vector((0, 1, 0)), radius_d=None):
    """Closed tube along a planar loop (no seam); cross-section radius `radius` in-plane, `radius_d` along depth."""
    rd = radius if radius_d is None else radius_d
    pts = [Vector(p) for p in points]
    n = len(pts)
    b = Vector(depth_axis).normalized()
    verts, faces = [], []
    for i in range(n):
        t = (pts[(i + 1) % n] - pts[i - 1]).normalized()
        nn = t.cross(b).normalized()
        for k in range(segs):
            a = 2 * math.pi * k / segs
            verts.append(pts[i] + nn * math.cos(a) * radius + b * math.sin(a) * rd)
    for i in range(n):
        j = (i + 1) % n
        for k in range(segs):
            k2 = (k + 1) % segs
            faces.append((i * segs + k, i * segs + k2, j * segs + k2, j * segs + k))
    g = C.Geo().add(verts, faces, mat)
    # orient outward: compare with the direction from the ring centre
    for fi, f in enumerate(g.faces):
        vs = [g.verts[x] for x in f]
        c = sum(vs, Vector()) / 4
        ring_c = pts[f[0] // segs]
        fn = (vs[1] - vs[0]).cross(vs[3] - vs[0])
        if fn.dot(c - ring_c) < 0:
            g.faces[fi] = tuple(reversed(f))
    return g


def arch_loop(hw, spring, z0, n=18):
    """Arched opening outline in XZ: bottom-left -> up -> arc over -> bottom-right."""
    pts = [(-hw, z0)]
    for k in range(n + 1):
        t = math.pi * (1 - k / n)
        pts.append((hw * math.cos(t), spring + hw * math.sin(t)))
    pts.append((hw, z0))
    return pts


def heart_outline(size, n=36):
    out = []
    for k in range(n):
        t = 2 * math.pi * k / n
        x = 16 * math.sin(t) ** 3
        z = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
        out.append((x * size / 32.0, z * size / 32.0))
    return out


def star_outline(r_out, r_in, n=5):
    out = []
    for k in range(2 * n):
        r = r_out if k % 2 == 0 else r_in
        a = math.pi / 2 + math.pi * k / n
        out.append((math.cos(a) * r, math.sin(a) * r))
    return out


def plate_xz(outline2d, center, thickness, mat, r=0.012, segs=2):
    """Flat bevelled cut-out (heart, star...) facing -Y at `center`."""
    c = Vector(center)
    pts = [c + Vector((x, 0, z)) for x, z in outline2d]
    return bevel(C.slab_geo(pts, (0, -1, 0), thickness, mat), r, segs, angle=40)


# ---------------------------------------------------------------- perspective preview renders
def persp_render(path, loc, target=None, rot_quat=None, fov_v=60.0, res=(960, 540), hidden=(), shadows=False):
    sc = bpy.context.scene
    C.setup_render(res[0])
    sc.render.resolution_y = res[1]
    sc.display.shading.show_shadows = shadows
    sc.display.shading.show_object_outline = True
    cd = bpy.data.cameras.new("PCam")
    cd.sensor_fit = "VERTICAL"
    cd.angle_y = math.radians(fov_v)
    cd.clip_start = 0.02
    cd.clip_end = 200
    cam = bpy.data.objects.new("PCam", cd)
    sc.collection.objects.link(cam)
    cam.location = Vector(loc)
    if rot_quat is not None:
        cam.rotation_euler = rot_quat.to_euler()
    else:
        cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    saved = {o.name: o.hide_render for o in sc.objects}
    for o in hidden:
        o.hide_render = True
    sc.camera = cam
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    for o in sc.objects:
        if o.name in saved:
            o.hide_render = saved[o.name]
    bpy.data.objects.remove(cam)
    bpy.data.cameras.remove(cd)
    return path


def eevee_render(path, loc, target, fov_v=40.0, res=(960, 540), sun_dir=(0.5, -0.8, -0.9), point=None,
                 world=(0.62, 0.74, 0.9)):
    """Preview-only EEVEE render with a soft sun + sky-ish world (+ optional point light). Temp objects removed."""
    sc = bpy.context.scene
    prev = sc.render.engine
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try:
            sc.render.engine = eng
            break
        except TypeError:
            continue
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    try:
        sc.view_settings.view_transform = "Standard"
    except Exception:
        pass
    if sc.world is None:
        sc.world = bpy.data.worlds.new("World")
    sc.world.use_nodes = True
    bg = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (*world, 1.0)
    bg.inputs[1].default_value = 0.9
    temp = []
    ld = bpy.data.lights.new("PrevSun", "SUN")
    ld.energy = 3.2
    ld.angle = math.radians(12)
    sun = bpy.data.objects.new("PrevSun", ld)
    sc.collection.objects.link(sun)
    sun.rotation_euler = Vector(sun_dir).to_track_quat("-Z", "Y").to_euler()
    temp.append((sun, ld))
    if point is not None:
        pd = bpy.data.lights.new("PrevPoint", "POINT")
        pd.energy = 220
        pd.color = (1.0, 0.9, 0.75)
        pd.shadow_soft_size = 0.4
        po = bpy.data.objects.new("PrevPoint", pd)
        sc.collection.objects.link(po)
        po.location = Vector(point)
        temp.append((po, pd))
    cd = bpy.data.cameras.new("ECam")
    cd.sensor_fit = "VERTICAL"
    cd.angle_y = math.radians(fov_v)
    cd.clip_start = 0.02
    cam = bpy.data.objects.new("ECam", cd)
    sc.collection.objects.link(cam)
    cam.location = Vector(loc)
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    for ob, data in temp + [(cam, cd)]:
        bpy.data.objects.remove(ob)
        if isinstance(data, bpy.types.Light):
            bpy.data.lights.remove(data)
        else:
            bpy.data.cameras.remove(data)
    sc.render.engine = prev
    return path


# ---------------------------------------------------------------- house dimensions (Blender metres)
FY0, FY1 = -0.075, 0.075      # front wall outer / inner face
BY0, BY1 = 3.675, 3.825       # back wall inner / outer face
XI, XO = 2.3, 2.45            # side walls inner / outer |x|   -> interior 4.6 x 3.6
CEIL, EAVE, RU = 2.5, 2.6, 3.85  # ceiling, wall top (eaves), roof underside at the ridge
FLOOR = 0.012                 # bedroom floor surface (keeps clear of the Unity turf plane at 0)
DHW, DSP = 0.545, 1.625       # door opening half width, arch spring height (apex 2.17)
WCX, WCZ, WH = 1.45, 1.35, 0.36  # window centre x/z, half size (one small square window)
ROOF_A = math.atan2(RU - EAVE, XO)
ROOF_T = 0.28
RIDGE_Y0, RIDGE_Y1 = FY0 - 0.42, BY1 + 0.3
RCX, RCY = 0.0, (FY1 + BY0) / 2   # room centre


def build_shell(rng):
    g = C.Geo()
    W0, W1 = WCX - WH, WCX + WH
    Z0, Z1 = WCZ - WH, WCZ + WH
    win = [(W0, Z0), (W1, Z0), (W1, Z1), (W0, Z1)]
    door = arch_loop(DHW, DSP, 0.0)

    def xz(loop, y):
        return [Vector((x, y, z)) for x, z in loop]

    # ---------------- walls: outside faces
    front_out = [(-XO, 0.0)] + door + [(XO, 0.0), (XO, EAVE), (0.0, RU), (-XO, EAVE)]
    g.add_geo(fill_face([xz(front_out, FY0), xz(win, FY0)], (0, -1, 0), "M_WallCream"))
    g.add_geo(fill_face([xz([(-XO, 0), (XO, 0), (XO, EAVE), (0, RU), (-XO, EAVE)], BY1)], (0, 1, 0), "M_WallCream"))
    for s in (-1, 1):
        g.add_geo(quad([(s * XO, FY0, 0), (s * XO, BY1, 0), (s * XO, BY1, EAVE), (s * XO, FY0, EAVE)],
                       "M_WallCream", (s, 0, 0)))
    # ---------------- walls: inside faces (bedroom)
    front_in = [(-XI, 0.0)] + door + [(XI, 0.0), (XI, CEIL), (-XI, CEIL)]
    g.add_geo(fill_face([xz(front_in, FY1), xz(win, FY1)], (0, 1, 0), "M_Wallpaper"))
    g.add_geo(quad([(-XI, BY0, 0), (XI, BY0, 0), (XI, BY0, CEIL), (-XI, BY0, CEIL)], "M_Wallpaper", (0, -1, 0)))
    for s in (-1, 1):
        g.add_geo(quad([(s * XI, FY1, 0), (s * XI, BY0, 0), (s * XI, BY0, CEIL), (s * XI, FY1, CEIL)],
                       "M_Wallpaper", (-s, 0, 0)))
    # ceiling
    g.add_geo(quad([(-XI, FY1, CEIL), (XI, FY1, CEIL), (XI, BY0, CEIL), (-XI, BY0, CEIL)], "M_Ceiling", (0, 0, -1)))
    # ---------------- reveals (wall thickness inside the openings)
    g.add_geo(strip(xz(door, FY0), xz(door, FY1), "M_WallCream",
                    lambda c: Vector((-c.x, 0, max(0.0, min(DSP, c.z)) - c.z))))
    g.add_geo(strip(xz(win, FY0), xz(win, FY1), "M_WallCream",
                    lambda c: Vector((WCX - c.x, 0, WCZ - c.z)), closed=True))

    # ---------------- floor: staggered two/three-tone planks running door -> back wall
    n_pl = 23
    pw = 2 * XI / n_pl
    tones = ["M_FloorA", "M_FloorB", "M_FloorC"]
    for i in range(n_pl):
        x0, x1 = -XI + i * pw, -XI + (i + 1) * pw
        cuts = [FY1]
        y = FY1 + rng.uniform(0.3, 1.6)
        while y < BY0 - 0.3:
            cuts.append(y)
            y += rng.uniform(1.1, 1.9)
        cuts.append(BY0)
        for k in range(len(cuts) - 1):
            g.add_geo(quad([(x0, cuts[k], FLOOR), (x1, cuts[k], FLOOR), (x1, cuts[k + 1], FLOOR),
                            (x0, cuts[k + 1], FLOOR)], tones[(i * 2 + k + rng.randrange(2)) % 3], (0, 0, 1)))
    # threshold board (top at 1.6 cm, walkable)
    g.add_geo(bbox((2 * DHW, FY1 - FY0 + 0.01, 0.016), (0, 0, 0.008), "M_Wood", r=0.006, segs=2))

    rest = C.Geo()   # bevelled trim, added at the end

    # ---------------- exterior trim
    # base course (terracotta band), split at the door
    BC_H = 0.3
    for x0, x1 in ((-XO - 0.05, -DHW - 0.13), (DHW + 0.13, XO + 0.05)):
        rest.add_geo(bbox((x1 - x0, 0.08, BC_H), ((x0 + x1) / 2, FY0 - 0.015, BC_H / 2), "M_BaseBrick", r=0.03))
    rest.add_geo(bbox((2 * XO + 0.1, 0.08, BC_H), (0, BY1 + 0.015, BC_H / 2), "M_BaseBrick", r=0.03))
    for s in (-1, 1):
        rest.add_geo(bbox((0.08, BY1 - FY0 + 0.1, BC_H), (s * (XO + 0.015), (FY0 + BY1) / 2, BC_H / 2),
                          "M_BaseBrick", r=0.03))
    # corner posts
    for sx in (-1, 1):
        for yy, sy in ((FY0, -1), (BY1, 1)):
            rest.add_geo(bbox((0.2, 0.2, EAVE + 0.02), (sx * (XO - 0.05), yy + sy * 0.05, (EAVE + 0.02) / 2),
                              "M_Wood", r=0.05))
    # eave beams along the side walls, tie beams across front/back
    for s in (-1, 1):
        rest.add_geo(bbox((0.11, BY1 - FY0 + 0.12, 0.17), (s * (XO + 0.02), (FY0 + BY1) / 2, EAVE - 0.07),
                          "M_Wood", r=0.04))
    for yy, sy in ((FY0, -1), (BY1, 1)):
        rest.add_geo(bbox((2 * XO + 0.12, 0.1, 0.17), (0, yy + sy * 0.025, EAVE - 0.03), "M_Wood", r=0.04))
        # gable rafters under the roof edge
        L = math.hypot(XO, RU - EAVE) + 0.08
        for s in (-1, 1):
            a = ROOF_A if s > 0 else -ROOF_A
            nrm = Vector((s * math.sin(ROOF_A), 0, math.cos(ROOF_A)))
            cen = Vector((s * XO / 2, yy + sy * 0.025, (EAVE + RU) / 2)) - nrm * 0.085
            rest.add_geo(bbox((L, 0.1, 0.15), cen, "M_Wood", r=0.04, rot=(0, a, 0)))
    # heart plaque in the front gable
    rest.add_geo(plate_xz(heart_outline(0.42), (0, FY0 - 0.03, 3.08), 0.05, "M_Main", r=0.014))
    # cartoon brick clusters
    patterns = [
        [(0, 0), (0.29, 0), (0.145, 0.14)],
        [(0, 0), (0.145, 0.14), (-0.145, 0.14), (0, 0.28)],
        [(0, 0), (0.29, 0), (0.145, 0.14), (0.435, 0.14)],
        [(0, 0), (0.145, 0.14)],
    ]

    def bricks(anchor_u, anchor_z, pat, place):
        for du, dz in patterns[pat]:
            u = anchor_u + du + rng.uniform(-0.01, 0.01)
            z = anchor_z + dz + rng.uniform(-0.006, 0.006)
            rest.add_geo(place(u, z))

    def on_front(u, z):
        return bbox((0.25, 0.04, 0.105), (u, FY0 - 0.008, z), "M_Brick", r=0.02, segs=2,
                    rot=(0, rng.uniform(-0.03, 0.03), 0))

    def on_back(u, z):
        return bbox((0.25, 0.04, 0.105), (u, BY1 + 0.008, z), "M_Brick", r=0.02, segs=2)

    def on_side(s):
        def f(u, z):
            return bbox((0.04, 0.25, 0.105), (s * (XO + 0.008), u, z), "M_Brick", r=0.02, segs=2,
                        rot=(rng.uniform(-0.03, 0.03), 0, 0))
        return f

    for u, z, p in ((-1.95, 0.55, 0), (-1.45, 1.7, 1), (-1.0, 2.2, 3), (1.65, 0.45, 3), (0.95, 2.18, 0)):
        bricks(u, z, p, on_front)
    for u, z, p in ((-1.6, 0.6, 2), (0.9, 1.5, 1), (-0.4, 2.1, 0)):
        bricks(u, z, p, on_back)
    for s in (-1, 1):
        for u, z, p in ((0.6, 0.55, 2), (2.4, 1.55, 1), (1.4, 2.1, 3), (3.1, 0.6, 0)):
            bricks(u if s > 0 else BY1 - u + FY0, z, p, on_side(s))

    # door casing (outside brown, inside white) — chunky round moulding
    rest.add_geo(C.tube_geo([Vector((x, FY0 - 0.02, z)) for x, z in arch_loop(DHW + 0.05, DSP, 0.0, 22)],
                            0.065, "M_Wood", segs=10))
    rest.add_geo(C.tube_geo([Vector((x, FY1 + 0.02, z)) for x, z in arch_loop(DHW + 0.05, DSP, 0.0, 22)],
                            0.06, "M_TrimWhite", segs=10))
    # little keystone at the arch top
    rest.add_geo(bbox((0.16, 0.1, 0.2), (0, FY0 - 0.04, DSP + DHW + 0.1), "M_Wood", r=0.04))

    # window: casing, sill, flower box (outside); white casing + sill (inside); cross frame + pane in the middle
    bw = 0.1
    rest.add_geo(bbox((2 * WH + 2 * bw, 0.07, bw), (WCX, FY0 - 0.02, Z1 + bw / 2), "M_Wood", r=0.03))
    for x in (W0 - bw / 2, W1 + bw / 2):
        rest.add_geo(bbox((bw, 0.07, 2 * WH), (x, FY0 - 0.02, WCZ), "M_Wood", r=0.03))
    rest.add_geo(bbox((2 * WH + 0.3, 0.16, 0.08), (WCX, FY0 - 0.05, Z0 - 0.035), "M_Wood", r=0.03))
    # flower box + flowers
    rest.add_geo(bbox((2 * WH + 0.16, 0.2, 0.18), (WCX, FY0 - 0.13, Z0 - 0.17), "M_Teal", r=0.04))
    for k in range(9):
        x = W0 - 0.02 + k * (2 * WH + 0.04) / 8
        leaf = C.bm_to_geo(C.prim_sphere(0.065, 10, 7), "M_FringeGreen")
        rest.add_geo(leaf.transformed(Matrix.Translation((x, FY0 - 0.13 + rng.uniform(-0.03, 0.03), Z0 - 0.06))
                                      @ Matrix.Diagonal((1, 1, 0.75, 1))))
    for k in range(5):
        x = W0 + 0.05 + k * (2 * WH - 0.1) / 4
        col = ["M_FringePink", "M_FringeYellow", "M_Cream", "M_FringePink", "M_FringeOrange"][k]
        fl = C.bm_to_geo(C.prim_sphere(0.05, 10, 7), col)
        rest.add_geo(fl.transformed(Matrix.Translation((x, FY0 - 0.15, Z0 + 0.0 + rng.uniform(-0.01, 0.02)))))
        ce = C.bm_to_geo(C.prim_sphere(0.022, 8, 5), "M_FringeYellow" if col != "M_FringeYellow" else "M_FringeOrange")
        rest.add_geo(ce.transformed(Matrix.Translation((x, FY0 - 0.195, Z0 + 0.01))))
    # inside casing + sill
    rest.add_geo(bbox((2 * WH + 2 * bw, 0.05, bw), (WCX, FY1 + 0.015, Z1 + bw / 2), "M_TrimWhite", r=0.02))
    for x in (W0 - bw / 2, W1 + bw / 2):
        rest.add_geo(bbox((bw, 0.05, 2 * WH), (x, FY1 + 0.015, WCZ), "M_TrimWhite", r=0.02))
    rest.add_geo(bbox((2 * WH + 0.26, 0.12, 0.05), (WCX, FY1 + 0.04, Z0 - 0.02), "M_TrimWhite", r=0.02))
    # pane (both sides) + white frame ring + cross
    for yy, n in ((-0.004, (0, -1, 0)), (0.004, (0, 1, 0))):
        g.add_geo(quad([(W0, yy, Z0), (W1, yy, Z0), (W1, yy, Z1), (W0, yy, Z1)], "M_WindowGlass", n))
    fr = 0.05
    rest.add_geo(bbox((2 * WH, 0.07, fr), (WCX, 0, Z0 + fr / 2), "M_TrimWhite", r=0.015, segs=2))
    rest.add_geo(bbox((2 * WH, 0.07, fr), (WCX, 0, Z1 - fr / 2), "M_TrimWhite", r=0.015, segs=2))
    rest.add_geo(bbox((fr, 0.07, 2 * WH), (W0 + fr / 2, 0, WCZ), "M_TrimWhite", r=0.015, segs=2))
    rest.add_geo(bbox((fr, 0.07, 2 * WH), (W1 - fr / 2, 0, WCZ), "M_TrimWhite", r=0.015, segs=2))
    rest.add_geo(bbox((0.05, 0.08, 2 * WH), (WCX, 0, WCZ), "M_TrimWhite", r=0.015, segs=2))
    rest.add_geo(bbox((2 * WH, 0.08, 0.05), (WCX, 0, WCZ), "M_TrimWhite", r=0.015, segs=2))

    # doormat (1.4 cm)
    rest.add_geo(bbox((1.0, 0.52, 0.012), (0, -0.5, 0.006), "M_FringePink", r=0.005, segs=2))
    rest.add_geo(bbox((0.84, 0.38, 0.006), (0, -0.5, 0.013), "M_FringeYellow", r=0.003, segs=1))

    # ---------------- roof: two thick rounded slabs + pillow shingle rows + ridge roll
    ylen = RIDGE_Y1 - RIDGE_Y0
    ymid = (RIDGE_Y0 + RIDGE_Y1) / 2
    over = 0.36
    x_start = -0.12
    Ls = (XO + over - x_start) / math.cos(ROOF_A)
    for s in (-1, 1):
        a = s * ROOF_A
        d = Vector((s * math.cos(ROOF_A), 0, -math.sin(ROOF_A)))
        n = Vector((s * math.sin(ROOF_A), 0, math.cos(ROOF_A)))
        P0 = Vector((s * x_start, ymid, RU + math.tan(ROOF_A) * abs(x_start)))
        cen = P0 + d * Ls / 2 + n * ROOF_T / 2
        rest.add_geo(bbox((Ls, ylen, ROOF_T), cen, "M_Main", r=0.11, segs=4, rot=(0, a, 0)))
        # shingle rows (soft pillows), staggered, lower edge lifted
        tile_w, tile_l, tile_t = 0.44, 0.36, 0.07
        row = 0
        sd = Ls - tile_l / 2 + 0.02
        while sd > 0.32:
            nt = int(ylen / tile_w)
            off = (tile_w / 2) if row % 2 else 0.0
            span = nt * tile_w
            for k in range(nt + (1 if row % 2 else 0)):
                yy = RIDGE_Y0 + (ylen - span) / 2 + tile_w / 2 + k * tile_w - off
                if yy - tile_w / 2 < RIDGE_Y0 - 0.02 or yy + tile_w / 2 > RIDGE_Y1 + 0.02:
                    continue
                bm = C.bm_lumpy_box((tile_l, tile_w - 0.025, tile_t), (0, 0, 0), cuts=1, round_amt=0.55)
                tg = C.bm_to_geo(bm, "M_RoofTile")
                bm.free()
                p = P0 + d * sd + n * (ROOF_T + tile_t * 0.12)
                rot = Matrix.Rotation(a - s * 0.09, 4, "Y")
                rest.add_geo(tg.transformed(Matrix.Translation((p.x, yy + rng.uniform(-0.006, 0.006), p.z)) @ rot))
            sd -= tile_l * 0.8
            row += 1
    ridge_z = RU + ROOF_T / math.cos(ROOF_A) - 0.02
    rest.add_geo(C.tube_geo([Vector((0, RIDGE_Y0 + 0.02, ridge_z)), Vector((0, RIDGE_Y1 - 0.02, ridge_z))],
                            0.105, "M_Main", segs=14))
    for yy in (RIDGE_Y0 + 0.02, RIDGE_Y1 - 0.02):
        rest.add_geo(C.bm_to_geo(C.prim_sphere(0.105, 14, 8), "M_Main").transformed(Matrix.Translation((0, yy, ridge_z))))

    # ---------------- bedroom trim
    T_W = 0.012  # wainscot panel thickness
    RAIL_Z = 0.955

    def wall_runs():
        """(axis, fixed coord, inward sign, [ranges]) for the 4 inside walls."""
        return [
            ("x", -XI, 1, [(FY1, BY0)]),
            ("x", XI, -1, [(FY1, BY0)]),
            ("y", BY0, -1, [(-XI, XI)]),
            ("y", FY1, 1, [(-XI, -DHW - 0.11), (DHW + 0.11, XI)]),
        ]

    def wall_box(axis, fixed, s, a, b, off, depth, z0, z1, mat, r, segs=2):
        if axis == "x":
            return bbox((depth, b - a, z1 - z0), (fixed + s * (off + depth / 2), (a + b) / 2, (z0 + z1) / 2), mat, r, segs)
        return bbox((b - a, depth, z1 - z0), ((a + b) / 2, fixed + s * (off + depth / 2), (z0 + z1) / 2), mat, r, segs)

    for axis, fixed, s, ranges in wall_runs():
        for a, b in ranges:
            rest.add_geo(wall_box(axis, fixed, s, a, b, 0.0, T_W, 0.0, RAIL_Z, "M_Wainscot", 0.004, 1))
            rest.add_geo(wall_box(axis, fixed, s, a, b, T_W, 0.024, 0.0, 0.11, "M_TrimWhite", 0.008))
            rest.add_geo(wall_box(axis, fixed, s, a, b, 0.0, 0.04, RAIL_Z - 0.03, RAIL_Z + 0.03, "M_TrimWhite", 0.012))
            # little vertical battens on the wainscot
            L = b - a
            nb = max(1, int(L / 0.55))
            for k in range(1, nb):
                c = a + L * k / nb
                rest.add_geo(wall_box(axis, fixed, s, c - 0.02, c + 0.02, T_W, 0.012, 0.11, RAIL_Z - 0.03,
                                      "M_TrimWhite", 0.004, 1))
    # wallpaper stripes on the upper walls (2 mm proud)
    SZ0, SZ1 = RAIL_Z + 0.03, CEIL - 0.07
    sw, sp = 0.11, 0.3

    def stripes(axis, fixed, s, a, b, skip=None):
        u = a + 0.1
        while u + sw < b - 0.05:
            if not (skip and skip(u, u + sw)):
                if axis == "x":
                    pts = [(fixed + s * 0.002, u, SZ0), (fixed + s * 0.002, u + sw, SZ0),
                           (fixed + s * 0.002, u + sw, SZ1), (fixed + s * 0.002, u, SZ1)]
                    nrm = (s, 0, 0)
                else:
                    pts = [(u, fixed + s * 0.002, SZ0), (u + sw, fixed + s * 0.002, SZ0),
                           (u + sw, fixed + s * 0.002, SZ1), (u, fixed + s * 0.002, SZ1)]
                    nrm = (0, s, 0)
                g.add_geo(quad(pts, "M_WallStripe", nrm))
            u += sp

    stripes("x", -XI, 1, FY1, BY0)
    stripes("x", XI, -1, FY1, BY0)
    stripes("y", BY0, -1, -XI, XI)
    stripes("y", FY1, 1, -XI, XI,
            skip=lambda u0, u1: (u1 > -DHW - 0.14 and u0 < DHW + 0.14) or (u1 > W0 - 0.14 and u0 < W1 + 0.14))
    # crown moulding (round)
    cz = CEIL - 0.035
    for p0, p1 in (((-XI + 0.02, FY1 + 0.02), (XI - 0.02, FY1 + 0.02)), ((-XI + 0.02, BY0 - 0.02), (XI - 0.02, BY0 - 0.02)),
                   ((-XI + 0.02, FY1 + 0.02), (-XI + 0.02, BY0 - 0.02)), ((XI - 0.02, FY1 + 0.02), (XI - 0.02, BY0 - 0.02))):
        rest.add_geo(C.tube_geo([Vector((p0[0], p0[1], cz)), Vector((p1[0], p1[1], cz))], 0.045, "M_TrimWhite", segs=10))
    # ceiling lamp: glowing dome with a yellow rim
    lamp = C.bm_lathe([(0.0, CEIL), (0.3, CEIL), (0.31, CEIL - 0.03), (0.0, CEIL - 0.03)], segs=24, center=(RCX, RCY, 0))
    rest.add_geo(C.bm_to_geo(lamp, "M_FringeYellow"))
    dome = C.bm_lathe([(0.0, CEIL - 0.025), (0.27, CEIL - 0.025), (0.25, CEIL - 0.09), (0.18, CEIL - 0.14),
                       (0.09, CEIL - 0.165), (0.0, CEIL - 0.17)], segs=24, center=(RCX, RCY, 0))
    rest.add_geo(C.bm_to_geo(dome, "M_LampGlow"))
    # round rug (mom stands on it)
    for r, h, col in ((0.95, 0.008, "M_RugPink"), (0.72, 0.011, "M_Cream"), (0.47, 0.014, "M_RugYellow"),
                      (0.2, 0.017, "M_RugPink")):
        rug = C.bm_lathe([(0.0, FLOOR + h), (r - 0.012, FLOOR + h), (r, FLOOR + h - 0.005), (r - 0.004, FLOOR),
                          (0.0, FLOOR)], segs=40, center=(-0.35, 2.15, 0))
        rest.add_geo(C.bm_to_geo(rug, col))
    # scalloped pompoms around the rug edge
    for k in range(28):
        a = 2 * math.pi * k / 28
        p = Vector((-0.35 + math.cos(a) * 0.97, 2.15 + math.sin(a) * 0.97, FLOOR + 0.008))
        rest.add_geo(C.bm_to_geo(C.prim_sphere(0.035, 8, 5), "M_RugPink").transformed(
            Matrix.Translation(p) @ Matrix.Diagonal((1, 1, 0.35, 1))))

    g.add_geo(rest)
    return g


def build_door():
    """Arched plank door, origin at the hinge (-X edge, middle of the leaf thickness)."""
    hw, z0, apex, th = 0.525, 0.02, 2.15, 0.06
    spring = apex - hw
    outline = [Vector((x, 0, z)) for x, z in arch_loop(hw, spring, z0, 22)]
    leaf = bevel(C.slab_geo(outline, (0, -1, 0), th, "M_DoorWood"), 0.016, 2, angle=40)
    g = C.Geo()
    g.add_geo(leaf)
    # plank grooves on both faces
    for x in (-0.315, -0.105, 0.105, 0.315):
        ztop = spring + math.sqrt(max(0.0, hw * hw - x * x)) - 0.05
        for sy in (-1, 1):
            yy = sy * (th / 2 + 0.0015)
            g.add_geo(quad([(x - 0.008, yy, z0 + 0.05), (x + 0.008, yy, z0 + 0.05), (x + 0.008, yy, ztop),
                            (x - 0.008, yy, ztop)], "M_Wood", (0, sy, 0)))
    # straps (outside) with rivets, cross straps (inside)
    for z in (0.45, 1.45):
        g.add_geo(bbox((0.98, 0.022, 0.085), (0, -th / 2 - 0.006, z), "M_Wood", r=0.01, segs=2))
        for x in (-0.38, -0.12, 0.12, 0.38):
            g.add_geo(C.bm_to_geo(C.prim_sphere(0.016, 8, 5), "M_KnobGold").transformed(
                Matrix.Translation((x, -th / 2 - 0.018, z))))
        g.add_geo(bbox((0.98, 0.02, 0.07), (0, th / 2 + 0.006, z), "M_Wood", r=0.01, segs=2))
    # little heart window plate (painted) high on the door
    g.add_geo(plate_xz(heart_outline(0.2), (0, -th / 2 - 0.008, 1.88), 0.02, "M_Main", r=0.006))
    # round knobs both sides + back plates
    kx, kz = 0.38, 1.0
    for sy in (-1, 1):
        plate = C.bm_lathe([(0, 0.012), (0.05, 0.012), (0.055, 0.0), (0, 0.0)], segs=16)
        C.bm_apply(plate, C.orient(Vector((kx, sy * th / 2, kz)), Vector((0, sy, 0))))
        g.add_geo(C.bm_to_geo(plate, "M_KnobGold"))
        stem = C.bm_between(Vector((kx, sy * th / 2, kz)), Vector((kx, sy * (th / 2 + 0.05), kz)), 0.014, 0.014, segs=8)
        g.add_geo(C.bm_to_geo(stem, "M_KnobGold"))
        g.add_geo(C.bm_to_geo(C.prim_sphere(0.045, 14, 9), "M_KnobGold").transformed(
            Matrix.Translation((kx, sy * (th / 2 + 0.075), kz))))
    # hinge plates on the -X edge (outside)
    for z in (0.35, 1.75):
        g.add_geo(bbox((0.16, 0.015, 0.05), (-hw + 0.08, -th / 2 - 0.006, z), "M_Ink", r=0.006, segs=1))
    # built in house space (door centred on x=0); to_object(origin=hinge) puts the origin on the hinge
    return g


SPOTS = {
    # name: (location, yaw_deg)  yaw = Blender Z rotation; the empty's -Y axis is its facing direction
    "DoorLightPoint": ((0.0, 0.42, 2.2), 0.0),
    "MirrorSpot": ((-XI + 0.14, 2.95, FLOOR), 90.0),     # left wall (visible through the door), faces +X
    "BedSpot": ((XI - 0.58, BY0 - 1.05, FLOOR), 0.0),    # bed centre; foot toward the door
    "MomSpot": ((0.05, 2.45, FLOOR), 0.0),               # between mirror and bed, faces the door
    "SitSpot": ((XI - 0.58 - 0.5 + 0.1, 2.45, FLOOR), -90.0),  # on the bed's room-side edge, faces the mirror (-X)
    "CeilingLightPoint": ((RCX, RCY, CEIL - 0.2), 0.0),
}
SIDECAM_LOC = Vector((0.72, 0.3, 1.25))
SIDECAM_TARGET = Vector((0.68, 2.45, 1.0))


def build_house():
    patch_export()
    C.reset_scene()
    reg()
    rng = random.Random(4242)
    root = C.empty("House", (0, 0, 0), size=0.5)
    shell = build_shell(rng).to_object("Shell", parent=root)
    finalize(shell)
    hinge = Vector((-0.525, 0.0, 0.0))
    door = build_door().to_object("Door", parent=root, origin=hinge)
    finalize(door)
    for name, (loc, yaw) in SPOTS.items():
        e = C.empty(name, loc, parent=root, size=0.25)
        e.empty_display_type = "ARROWS"
        e.rotation_euler = (0, 0, math.radians(yaw))
    cam = C.empty("SideCamSpot", SIDECAM_LOC, parent=root, size=0.25)
    cam.empty_display_type = "ARROWS"
    cam.rotation_euler = (SIDECAM_TARGET - SIDECAM_LOC).to_track_quat("-Y", "Z").to_euler()
    bpy.context.view_layer.update()

    C.finish_asset(root, views=[(0.55, -1.0, 0.4), (-0.7, 1.0, 0.45)], res=640)
    R = C.RENDER_DIR + "/House_"
    persp_render(R + "Front.png", (0.6, -9.5, 2.0), (0, 1.0, 2.0), fov_v=32, shadows=True)
    persp_render(R + "ThreeQuarter.png", (5.6, -6.8, 2.6), (0, 1.6, 1.7), fov_v=38, shadows=True)
    persp_render(R + "SpawnView.png", (0.0, -1.5, 1.6), (0, 2.0, 1.9), fov_v=60, shadows=True)
    persp_render(R + "Back.png", (-5.0, 9.0, 3.0), (0, 1.8, 1.6), fov_v=38, shadows=True)
    eevee_render(R + "Eevee.png", (5.6, -6.8, 2.6), (0, 1.6, 1.7), fov_v=38)
    door.rotation_euler = (0, 0, math.radians(100))
    eevee_render(R + "Eevee_Inside.png", (1.7, 3.35, 1.65), (-0.6, 0.3, 1.0), fov_v=60,
                 point=(RCX, RCY, CEIL - 0.25))
    persp_render(R + "Doorway.png", (0.0, -0.9, 1.6), (0.0, 3.0, 1.25), fov_v=60)
    persp_render(R + "InsideToDoor.png", (1.6, 3.4, 1.65), (-0.3, 0.0, 1.1), fov_v=60)
    persp_render(R + "InsideLeft.png", (1.0, 0.6, 1.6), (-2.3, 2.6, 1.1), fov_v=60)
    door.rotation_euler = (0, 0, 0)
    return root


# ---------------------------------------------------------------- dressed preview (optional)
def import_at(fbx_name, world_matrix):
    path = C.FBX_DIR + "/" + fbx_name + ".fbx"
    if not os.path.exists(path):
        return None
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    roots = [o for o in new if o.parent is None]
    bpy.context.view_layer.update()
    for r in roots:
        r.matrix_world = world_matrix @ r.matrix_world
    bpy.context.view_layer.update()
    return roots


def dressed_preview(root):
    objs = {o.name: o for o in C.hierarchy(root)}
    mw = lambda n: objs[n].matrix_world.copy()
    placed = {}
    for fbx, spot in (("Bed", "BedSpot"), ("Mirror", "MirrorSpot"), ("Mom", "MomSpot"), ("Hero_Sit", "SitSpot")):
        placed[fbx] = import_at(fbx, mw(spot))
        if placed[fbx] is None:
            # placeholder capsule
            h = 1.85 if fbx == "Mom" else (1.2 if fbx == "Hero_Sit" else 0.5)
            bm = C.prim_cone(0.22, 0.2, h, segs=12)
            g = C.bm_to_geo(bm, "M_Teal")
            ob = g.transformed(mw(spot)).to_object("Proxy_" + fbx)
    # cake: Mom's CakeHold if present, else in front of mom at 1.15 m
    hold = bpy.data.objects.get("CakeHold")
    # (imported objects carry the FBX axis fix in their world matrix: keep only the position)
    m = (Matrix.Translation(hold.matrix_world.translation) if hold else mw("MomSpot") @ Matrix.Translation((0, -0.3, 1.15)))
    import_at("SmallCake", m)
    sc = objs["SideCamSpot"]
    d = (sc.matrix_world.to_3x3() @ Vector((0, -1, 0))).normalized()
    R = C.RENDER_DIR + "/House_Dressed_"
    persp_render(R + "SideCam.png", sc.matrix_world.translation, rot_quat=d.to_track_quat("-Z", "Y"), fov_v=60)
    objs["Door"].rotation_euler = (0, 0, math.radians(-100))  # opening outward keeps the mirror in view
    persp_render(R + "Doorway.png", (0.0, -0.9, 1.6), (0.0, 3.0, 1.2), fov_v=60)
    persp_render(R + "Overview.png", (2.1, 0.35, 2.35), (-0.6, 2.6, 0.6), fov_v=75)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    r = build_house()
    if "dressed" in args:
        dressed_preview(r)
