"""Tree: painterly fairytale tree with organic crown and hand-painted-style texture.
Tapered hand-painted bark with a softly flared foot, a thick side branch to Blender -X (ends ~1.5 m from the
trunk axis at ~2.4 m, empty `HangPoint` under its tip, where the llama rope hangs), crown = layered, irregular foliage clusters in two painterly greens. Origin = trunk foot centre on the floor. Total height ~4.4 m."""
import sys, os, math, random, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
importlib.reload(C)
import bmesh, bpy
from mathutils import Vector, Matrix, noise

C.mat_hex("M_TreeBrown", "9A5A32", 0.9)
C.mat_hex("M_TreeGreen", "569B36", 0.95)
C.mat_hex("M_TreeGreenLight", "8CB847", 0.95)

rng = random.Random(3131)
C.reset_scene()
g = C.Geo()


def nvec(p, f, seed):
    return noise.noise(p * f + Vector((seed, seed * 1.7, seed * 0.3)))


# ---- trunk: lathe with a flared foot, slight taper, gentle wobble (foam pillar)
prof = [(0.0, 3.05), (0.2, 3.05), (0.215, 2.6), (0.23, 2.0), (0.25, 1.4), (0.265, 0.8), (0.285, 0.38),
        (0.33, 0.15), (0.4, 0.055), (0.42, 0.018), (0.4, 0.0), (0.0, 0.0)]
bm = C.bm_lathe(prof, segs=40)
for v in bm.verts:
    v.co.x += 0.048 * math.sin(v.co.z * 1.3)          # soft S-curve
    r = Vector((v.co.x, v.co.y, 0)).length
    if r > 1e-4 and v.co.z > 0.02:
        v.co += Vector((v.co.x, v.co.y, 0)).normalized() * (0.017 * nvec(v.co, 2.2, 1) + 0.012 * math.cos(math.atan2(v.co.y, v.co.x)*5 + v.co.z*.52))
bm.normal_update()
g.add_geo(C.bm_to_geo(bm, "M_TreeBrown"))
bm.free()

# ---- side branch to -X: thick, rising, rounded tip. Tip centre at x=-1.5, z~2.44 (underside ~2.35)
TIP = Vector((-1.5, 0.0, 2.47))
BR = 0.12
ctrl = [Vector((0.02, 0, 1.85)), Vector((-0.5, 0, 2.18)), Vector((-1.0, 0, 2.4)), TIP]


def bez(t):
    # Catmull-ish smooth path through the control points (quadratic blend)
    n = len(ctrl) - 1
    x = t * n
    i = min(int(x), n - 1)
    f = x - i
    p0 = ctrl[max(i - 1, 0)]
    p1, p2 = ctrl[i], ctrl[i + 1]
    p3 = ctrl[min(i + 2, n)]
    return 0.5 * ((2 * p1) + (-p0 + p2) * f + (2 * p0 - 5 * p1 + 4 * p2 - p3) * f * f + (-p0 + 3 * p1 - 3 * p2 + p3) * f ** 3)


pts = [bez(i / 18) for i in range(19)]
radii = [0.2 + (BR - 0.2) * (i / 18) ** 0.7 for i in range(19)]
g.add_geo(C.tube_geo(pts, radii, "M_TreeBrown", segs=28, cap=True))
g.add_geo(C.bm_to_geo(C.prim_sphere(BR, 28, 14), "M_TreeBrown").transformed(Matrix.Translation(TIP)))
# little twig bump on top of the branch (toy detail)
tw0 = bez(0.55)
g.add_geo(C.tube_geo([tw0, tw0 + Vector((-0.06, 0.03, 0.2))], [0.085, 0.06], "M_TreeBrown", segs=12))
g.add_geo(C.bm_to_geo(C.prim_sphere(0.06, 12, 7), "M_TreeBrown").transformed(
    Matrix.Translation(tw0 + Vector((-0.06, 0.03, 0.2)))))


# ---- crown: overlapping puffy foam balls
def puff(center, radius, matname, sub=4, seed=0.0, squash=0.86):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    for v in bm.verts:
        d = v.co.normalized()
        # big soft lumps + small foam dimples
        lump = 0.16 * nvec(d, 2.3, seed) + 0.065 * nvec(d, 6.3, seed + 3) + 0.015 * nvec(d, 14.0, seed + 7)
        v.co = d * radius * (1 + lump)
        v.co.z *= squash
        v.co += center
    bm.normal_update()
    out = C.bm_to_geo(bm, matname)
    bm.free()
    return out


# (centre, radius, colour, subdivisions). Crown spans x -1.5..1.5, z ~2.8..4.4; -X side starts above ~2.85.
PUFFS = [
    ((0.0, 0.05, 3.55), 0.85, "M_TreeGreen", 4),
    ((-0.78, 0.1, 3.45), 0.66, "M_TreeGreenLight", 4),
    ((0.8, 0.05, 3.42), 0.68, "M_TreeGreenLight", 4),
    ((-0.25, -0.45, 3.3), 0.6, "M_TreeGreenLight", 4),
    ((0.35, 0.5, 3.35), 0.62, "M_TreeGreen", 4),
    ((-0.3, 0.1, 3.95), 0.5, "M_TreeGreenLight", 4),
    ((0.42, -0.1, 3.95), 0.48, "M_TreeGreen", 4),
    ((0.95, -0.35, 3.15), 0.45, "M_TreeGreen", 4),
    ((-0.95, -0.3, 3.3), 0.42, "M_TreeGreen", 3),
    ((0.15, -0.6, 3.72), 0.39, "M_TreeGreen", 4),
    ((-0.6, 0.55, 3.6), 0.42, "M_TreeGreen", 4),
    ((-0.65, -0.63, 3.55), .37, "M_TreeGreenLight", 4),
    ((0.62, -0.51, 3.48), .38, "M_TreeGreenLight", 4),
    ((0.75, 0.48, 3.63), .34, "M_TreeGreenLight", 4),
    ((-0.18, 0.61, 3.8), .39, "M_TreeGreen", 4),
    ((-0.93, .18, 3.07), .27, "M_TreeGreen", 4),
]
for i, (c, r, m, sub) in enumerate(PUFFS):
    g.add_geo(puff(Vector(c), r, m, sub=sub, seed=i * 2.37))
# small leaf puff riding on top of the branch near the tip (does not cover the hang point underneath)
g.add_geo(puff(Vector((-1.22, 0.02, 2.7)), 0.21, "M_TreeGreenLight", sub=3, seed=40))

root = g.to_object("Tree")
me = root.data
for p in me.polygons:
    p.use_smooth = True
try:
    me.set_sharp_from_angle(angle=math.radians(50))
except Exception as e:
    print("sharp-from-angle:", e)

C.empty("HangPoint", TIP - Vector((0, 0, BR)), parent=root, size=0.1)
from tree_paint import apply_tree_paint
apply_tree_paint(root, C.ROOT)
# Render the authored RGB maps instead of Workbench material swatches.
_setup = C.setup_render
def _texture_setup(res):
    _setup(res)
    bpy.context.scene.display.shading.color_type = "TEXTURE"
    bpy.context.scene.display.shading.show_object_outline = False
C.setup_render = _texture_setup
C.finish_asset(root, views=[(0.0, -1.0, 0.12), (0.7, -1.0, 0.35), (-1.0, -0.2, 0.15)], res=640)
