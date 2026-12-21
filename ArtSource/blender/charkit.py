"""Shared helpers for the character scripts (hands.py, hero.py, mom.py).
Character colours, rainbow fringe, smooth shading, mirroring, perspective preview renders."""
import math
import bpy
import common as C
from mathutils import Vector, Matrix

RAINBOW = ["M_FringePink", "M_FringeOrange", "M_FringeYellow", "M_FringeGreen", "M_FringeBlue", "M_FringePurple"]
_FRINGE_HEX = ["FF4FA3", "FF8A2B", "FFD23F", "5ED16A", "3FB8F0", "9B5DE5"]

# character colours (registered with C.mat_hex; names are shared by Hands / Hero_* / Mom)
CHAR_COLS = {
    "M_Skin": ("F7CDAE", 0.7),       # warm peach skin
    "M_SkinShade": ("E8A585", 0.7),  # knuckles / lips / ears inner
    "M_Shirt": ("BFE0F5", 0.85),     # hero T-shirt + sleeve cuff (light blue)
    "M_Pants": ("4467B8", 0.85),     # hero pants (blue)
    "M_Sock": ("F7F4EE", 0.9),       # hero socks
    "M_HairHero": ("5A3B2A", 0.8),
    "M_Dress": ("B9A5E8", 0.85),     # mom dress (pastel lavender)
    "M_Apron": ("FFF4F7", 0.85),     # mom apron (almost white, pink tint)
    "M_ApronFrill": ("FFB3CF", 0.8),  # apron frill / bow (pastel pink)
    "M_HairMom": ("9A5B3A", 0.75),   # mom hair (warm chestnut)
    "M_Blush": ("FF8FA6", 0.75),     # rosy cheeks
    "M_EyeWhite": ("FFFFFF", 0.35),
    "M_Mouth": ("8E2238", 0.6),
    "M_Teeth": ("FFFDF5", 0.4),
    "M_Lips": ("E9576F", 0.5),
    "M_Shoe": ("6B3A4A", 0.6),
}


def register_mats():
    for n, h in zip(RAINBOW, _FRINGE_HEX):
        C.mat_hex(n, h, 0.85)
    for n, (h, r) in CHAR_COLS.items():
        C.mat_hex(n, h, r)


def smooth(ob, angle=48.0):
    """Smooth shading with sharp edges above `angle` (keeps caps/creases crisp)."""
    me = ob.data
    for p in me.polygons:
        p.use_smooth = True
    try:
        me.set_sharp_from_angle(angle=math.radians(angle))
    except Exception as e:  # older API
        print("set_sharp_from_angle:", e)
    me.update()
    return ob


def mirror_x(g):
    out = C.Geo()
    out.verts = [Vector((-v.x, v.y, v.z)) for v in g.verts]
    out.faces = [tuple(reversed(f)) for f in g.faces]
    out.mats = list(g.mats)
    return out


def lathe_along(p0, p1, profile, segs=16, scale_xy=(1.0, 1.0), roll=0.0):
    """Lathe a (r, t) profile (t in metres along p0->p1) and place it on the segment.
    scale_xy squashes the cross-section (x = local side, y = local up-ish)."""
    bm = C.bm_lathe(profile, segs=segs)
    C.bm_apply(bm, Matrix.Diagonal((scale_xy[0], scale_xy[1], 1.0, 1.0)))
    d = Vector(p1) - Vector(p0)
    C.bm_apply(bm, C.orient(p0, d, roll))
    return bm


def part(bm, mat, parts=None, name="part"):
    p = C.Part(bm, mat, name=name)
    if parts is not None:
        parts.append(p)
    return p


def rainbow_rows(offset=0, per=1):
    def f(row, rng):
        return RAINBOW[((row // per) + offset) % 6]
    return f


def ring_fringe(bvh, center, axis, count, rng, length=(0.04, 0.055), width=(0.02, 0.026), lift=0.004,
                colors=None, phase=0.0, curl=0.25, radius_hint=0.2):
    """A neat ring of strips around a limb: rays from the limb axis outward hit the surface,
    strips hang along -axis. Colour cycles through the rainbow per strip."""
    axis = Vector(axis).normalized()
    ref = Vector((0, 0, 1)) if abs(axis.z) < 0.9 else Vector((1, 0, 0))
    t = axis.cross(ref).normalized()
    b = axis.cross(t)
    g = C.Geo()
    colors = colors or RAINBOW
    for k in range(count):
        a = 2 * math.pi * (k + phase) / count
        d = t * math.cos(a) + b * math.sin(a)
        hit, n = C.surface_hit(bvh, Vector(center), d)
        if hit is None:
            continue
        down = -axis
        dd = down - n * down.dot(n)
        if dd.length < 1e-4:
            continue
        dd = (Matrix.Rotation(rng.uniform(-0.15, 0.15), 3, n) @ dd.normalized()).normalized()
        g.add_geo(C.double_sided(C.strip_geo(hit + n * (lift + rng.uniform(0, 0.002)), n, dd, rng.uniform(*width),
                                             rng.uniform(*length), colors[k % len(colors)], rng,
                                             curl=curl * rng.uniform(0.7, 1.3))))
    return g


def scrap_geo(bvh, center, direction, size, mat, rng, lift=0.003, curl_lift=0.012, segs=9):
    """Torn paper scrap stuck on a surface: a wobbly polygon projected onto the surface,
    one edge peeling up a little. Double-sided."""
    hit, n = C.surface_hit(bvh, center, direction)
    if hit is None:
        return C.Geo()
    t, bb, n = C.frame(n)
    ring = []
    peel_dir = t * math.cos(rng.uniform(0, 6.28)) + bb * math.sin(rng.uniform(0, 6.28))
    for k in range(segs):
        a = 2 * math.pi * k / segs
        r = size * rng.uniform(0.6, 1.15)
        off = t * math.cos(a) * r * 1.25 + bb * math.sin(a) * r * 0.85
        p = hit + off
        h2, n2 = C.surface_hit(bvh, p, n)
        if h2 is None or (h2 - p).length > size * 1.5:
            h2, n2 = p, n
        pk = h2 + n2 * lift
        pk += n * curl_lift * max(0.0, off.normalized().dot(peel_dir)) ** 2
        ring.append(pk)
    c = hit + n * lift
    verts = [c] + ring
    faces = [(0, 1 + k, 1 + (k + 1) % segs) for k in range(segs)]
    g = C.Geo().add(verts, faces, mat)
    fn = (verts[1] - verts[0]).cross(verts[2] - verts[0])
    if fn.dot(n) < 0:
        g.faces = [tuple(reversed(f)) for f in g.faces]
    return C.double_sided(g)


def render_persp(objs, path, cam_loc, look_at, fov_deg=60.0, res=(960, 540), bg=(0.55, 0.6, 0.65)):
    """Perspective Workbench render (e.g. first-person view)."""
    sc = bpy.context.scene
    C.setup_render(res[0])
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.world.color = bg
    vis = set(o.name for o in objs)
    saved = {}
    for o in sc.objects:
        saved[o.name] = o.hide_render
        o.hide_render = o.name not in vis
    cd = bpy.data.cameras.new("PCam")
    cd.sensor_fit = "VERTICAL"
    cd.angle_y = math.radians(fov_deg)
    cd.clip_start = 0.01
    cam = bpy.data.objects.new("PCam", cd)
    sc.collection.objects.link(cam)
    cam.location = Vector(cam_loc)
    cam.rotation_euler = (Vector(look_at) - Vector(cam_loc)).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
    bpy.data.cameras.remove(cd)
    for o in sc.objects:
        if o.name in saved:
            o.hide_render = saved[o.name]
    return path


def sheet(entries, path, res=520):
    """entries: list of (objs, view_dir) -> one contact sheet."""
    return C.render_contact_sheet([{"objs": o, "dir": d} for o, d in entries], path, res=res)


def capsule(p0, p1, r0, r1, segs=14, mid=None, scale_xy=(1.0, 1.0), roll=0.0):
    """Closed rounded limb from p0 (radius r0) to p1 (radius r1); `mid` = optional (t, r) bulges."""
    p0, p1 = Vector(p0), Vector(p1)
    L = (p1 - p0).length
    prof = [(0.0, -r0 * 0.95), (r0 * 0.62, -r0 * 0.75), (r0 * 0.92, -r0 * 0.35), (r0, 0.0)]
    for t, r in (mid or []):
        prof.append((r, t * L))
    prof += [(r1, L), (r1 * 0.92, L + r1 * 0.35), (r1 * 0.62, L + r1 * 0.75), (0.0, L + r1 * 0.95)]
    return lathe_along(p0, p1, prof, segs=segs, scale_xy=scale_xy, roll=roll)


def height_stripes(part_bm, top, band, row_step, row_phase=0.0, offset=0):
    """Colour function for C.add_fringe with axis Z: colour by absolute height so stripes line up
    across separate body parts (rainbow top -> bottom, bands of `band` metres)."""
    hmax = max(v.co.z for v in part_bm.verts)

    def f(row, rng):
        h = hmax - row_step * (0.35 + row_phase) - row * row_step
        return RAINBOW[(int(max(0.0, top - h) / band) + offset) % 6]
    return f
