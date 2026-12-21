"""Bedroom props placed by Unity at the House empties:
  Bed        kid single bed (headboard, plump pillow, patchwork quilt). Origin floor centre, foot toward -Y.
  Mirror     root empty (origin bottom centre, faces -Y) > `Frame` (chunky cream frame with pastel beads, feet,
             heart crest) + `Glass` (quad facing -Y, UVs 0..1, origin at the glass centre).
  SmallCake  root mesh (origin plate bottom centre) > `Candle_Red` (origin at the candle base) > empty `Flame`.
Usage: blender --background --factory-startup --python ArtSource/blender/bedroom.py [-- bed mirror smallcake]
"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import common as C
import house as H
from mathutils import Vector, Matrix

EXTRA = {
    "M_BedFrame": ("94CDEB", 0.8),
    "M_Mattress": ("FDFBF5", 0.9),
    "M_Pillow": ("FFFAF0", 0.9),
    "M_QuiltBase": ("F28FB8", 0.9),
    "M_QuiltPink": ("F9B5D0", 0.9),
    "M_QuiltLilac": ("CDB9F2", 0.9),
    "M_QuiltMint": ("B4E8D0", 0.9),
    "M_QuiltYellow": ("FCE397", 0.9),
    "M_MirrorGlass": ("CFE6F0", 0.1),
    "M_BeadPink": ("F9B4CF", 0.5),
    "M_BeadYellow": ("FCE38A", 0.5),
    "M_BeadBlue": ("A9DCF7", 0.5),
    "M_BeadMint": ("B6EBCF", 0.5),
    "M_Plate": ("FFFDF8", 0.35),
    "M_CakeCream": ("FFE6EE", 0.8),
    "M_GlazePink": ("FF7EB0", 0.25),
    "M_CandleRed": ("E8313A", 0.35),
}


def setup():
    H.patch_export()
    C.reset_scene()
    H.reg(EXTRA)


# ------------------------------------------------------------------ Bed
def build_bed():
    setup()
    rng = random.Random(5101)
    g = C.Geo()
    W, L = 1.0, 2.0
    hx, hy = W / 2 - 0.045, L / 2 - 0.045           # post centres
    # posts (legs) + ball finials
    for sy, top in ((1, 1.08), (-1, 0.72)):
        for sx in (-1, 1):
            g.add_geo(H.bbox((0.09, 0.09, top), (sx * hx, sy * hy, top / 2), "M_BedFrame", r=0.03))
            g.add_geo(C.bm_to_geo(C.prim_sphere(0.065, 14, 9), "M_FringeYellow").transformed(
                Matrix.Translation((sx * hx, sy * hy, top + 0.05))))
    # side rails
    for sx in (-1, 1):
        g.add_geo(H.bbox((0.06, 2 * hy, 0.16), (sx * (hx - 0.005), 0, 0.24), "M_BedFrame", r=0.025))
    # headboard (arched) and footboard (lower arch)
    def board(y, z0, z_side, z_top, th=0.05):
        w = hx - 0.02
        pts = [(-w, z0), (w, z0), (w, z_side)]
        for k in range(1, 16):
            t = k / 16
            x = w - 2 * w * t
            pts.append((x, z_side + (z_top - z_side) * math.sin(math.pi * t)))
        pts.append((-w, z_side))
        return H.plate_xz(pts, (0, y, 0), th, "M_BedFrame", r=0.018)
    g.add_geo(board(hy, 0.3, 0.86, 1.0))
    g.add_geo(board(-hy, 0.3, 0.58, 0.66))
    g.add_geo(H.plate_xz(H.star_outline(0.12, 0.055), (0, hy - 0.035, 0.74), 0.025, "M_FringeYellow", r=0.008))
    g.add_geo(H.plate_xz(H.heart_outline(0.13), (0, -hy - 0.035, 0.47), 0.02, "M_FringePink", r=0.006))
    # mattress (top at 0.45 = seat height)
    g.add_geo(H.bbox((0.86, 1.83, 0.17), (0, 0.0, 0.365), "M_Mattress", r=0.05, segs=3))
    # duvet: puffy draped block over the foot 2/3, hem piping, patchwork pillows on top, cream turn-down
    y0, y1 = -hy + 0.04, 0.36
    g.add_geo(H.bbox((1.03, y1 - y0, 0.25), (0, (y0 + y1) / 2, 0.36), "M_QuiltBase", r=0.07, segs=4))
    cols = ["M_QuiltPink", "M_QuiltMint", "M_QuiltYellow", "M_QuiltLilac"]
    nx, ny = 3, 4
    cw, cl = 0.92 / nx, (y1 - y0 - 0.12) / ny
    for i in range(nx):
        for j in range(ny):
            cx = -0.46 + cw * (i + 0.5)
            cy = y0 + 0.03 + cl * (j + 0.5)
            bm = C.bm_lumpy_box((cw - 0.02, cl - 0.02, 0.05), (cx, cy, 0.485), cuts=2, round_amt=0.6,
                                jitter=0.002, rng=rng)
            g.add_geo(C.bm_to_geo(bm, cols[(i + j * 2) % 4]))
            # button tuft at the cell corners
            if i > 0 and j > 0:
                g.add_geo(C.bm_to_geo(C.prim_sphere(0.014, 8, 5), "M_Cream").transformed(
                    Matrix.Translation((-0.46 + cw * i, y0 + 0.03 + cl * j, 0.49))))
    g.add_geo(H.bbox((1.06, 0.2, 0.27), (0, y1 - 0.05, 0.37), "M_Cream", r=0.07, segs=4))
    for sx in (-1, 1):
        g.add_geo(C.tube_geo([Vector((sx * 0.515, y0 + 0.06, 0.245)), Vector((sx * 0.515, y1 - 0.15, 0.245))],
                             0.018, "M_Cream", segs=8))
    g.add_geo(C.tube_geo([Vector((-0.46, y0 - 0.005, 0.245)), Vector((0.46, y0 - 0.005, 0.245))], 0.018, "M_Cream", segs=8))
    # plump pillow (slightly tilted against the headboard)
    bm = C.bm_lumpy_box((0.66, 0.36, 0.2), (0, 0, 0), cuts=5, round_amt=0.75, jitter=0.002, rng=rng)
    # flatten toward the edges and pinch the corners softly (pillow ears)
    for v in bm.verts:
        cx, cy = abs(v.co.x) / 0.33, abs(v.co.y) / 0.18
        f = max(0.0, (cx - 0.55) / 0.45) * max(0.0, (cy - 0.4) / 0.6)
        v.co.z *= (1 - 0.25 * max(cx, cy) ** 2) * (1 - 0.45 * f)
    C.bm_xform(bm, (0, 0.68, 0.535), (-0.22, 0, 0))
    g.add_geo(C.bm_to_geo(bm, "M_Pillow"))
    bm.free()
    root = g.to_object("Bed")
    H.finalize(root)
    C.finish_asset(root, views=[(0.6, -1.0, 0.55), (-1.0, 0.35, 0.35)])
    return root


# ------------------------------------------------------------------ Mirror
def rounded_rect(hx, hz, r, cz, n_corner=6):
    pts = []
    for cx, czc, a0 in ((hx - r, hz - r, 0), (-hx + r, hz - r, 90), (-hx + r, -hz + r, 180), (hx - r, -hz + r, 270)):
        for k in range(n_corner + 1):
            a = math.radians(a0 + 90 * k / n_corner)
            pts.append(Vector((cx + r * math.cos(a), 0, cz + czc + r * math.sin(a))))
    return pts


def build_mirror():
    setup()
    rng = random.Random(5202)
    GW, GH, GZ0 = 0.8, 1.6, 0.24
    gcz = GZ0 + GH / 2
    root = C.empty("Mirror", (0, 0, 0), size=0.2)
    fr = C.Geo()
    # chunky rounded frame tube around the glass
    path = rounded_rect(GW / 2 + 0.06, GH / 2 + 0.06, 0.16, gcz)
    fr.add_geo(H.closed_tube(path, 0.075, "M_Cream", segs=12, radius_d=0.055))
    # back board
    back = [p + Vector((0, 0, 0)) for p in rounded_rect(GW / 2 + 0.06, GH / 2 + 0.06, 0.16, gcz)]
    fr.add_geo(H.bevel(C.slab_geo([p + Vector((0, 0.02, 0)) for p in back], (0, -1, 0), 0.03, "M_Cream"), 0.01, 2, angle=40))
    # pastel beads along the frame front
    beads = ["M_BeadPink", "M_BeadYellow", "M_BeadBlue", "M_BeadMint"]
    total = sum((path[(i + 1) % len(path)] - path[i]).length for i in range(len(path)))
    step = total / 26
    acc, k = 0.0, 0
    for i in range(len(path)):
        a, b = path[i], path[(i + 1) % len(path)]
        seg = (b - a).length
        while acc <= seg:
            p = a.lerp(b, acc / seg if seg > 1e-9 else 0)
            fr.add_geo(C.bm_to_geo(C.prim_sphere(0.034, 12, 8), beads[k % 4]).transformed(
                Matrix.Translation(p + Vector((0, -0.05, 0))) @ Matrix.Diagonal((1, 0.75, 1, 1))))
            k += 1
            acc += step
        acc -= seg
    # heart crest on top + little bow knots
    top = gcz + GH / 2 + 0.06 + 0.07
    fr.add_geo(H.plate_xz(H.heart_outline(0.3), (0, -0.01, top + 0.1), 0.06, "M_FringePink", r=0.02))
    # bun feet + short struts
    for sx in (-1, 1):
        bm = C.bm_lumpy_box((0.16, 0.3, 0.09), (sx * 0.3, -0.08, 0.043), cuts=2, round_amt=0.55)
        fr.add_geo(C.bm_to_geo(bm, "M_Cream"))
        bm.free()
        fr.add_geo(H.bbox((0.07, 0.06, 0.08), (sx * 0.3, 0.0, 0.12), "M_Cream", r=0.02, segs=2))
    frame = fr.to_object("Frame", parent=root)
    H.finalize(frame)
    # glass quad with UVs (u: left->right seen from the front, v: bottom->top)
    gy = -0.012
    me = bpy.data.meshes.new("Glass")
    vs = [(-GW / 2, 0, -GH / 2), (GW / 2, 0, -GH / 2), (GW / 2, 0, GH / 2), (-GW / 2, 0, GH / 2)]
    me.from_pydata(vs, [], [(0, 1, 2, 3)])
    me.materials.append(C.mat("M_MirrorGlass"))
    uv = me.uv_layers.new(name="UVMap")
    for li, lp in enumerate(me.loops):
        x, _, z = vs[lp.vertex_index]
        uv.data[li].uv = (x / GW + 0.5, z / GH + 0.5)
    me.update()
    assert me.polygons[0].normal.y < 0, "glass must face -Y"
    glass = bpy.data.objects.new("Glass", me)
    bpy.context.scene.collection.objects.link(glass)
    glass.location = (0, gy, gcz)
    C.set_parent(glass, root)
    H.finalize(glass, weighted=False)
    C.finish_asset(root, views=[(0.35, -1.0, 0.2), (-0.9, 0.6, 0.25)])
    return root


# ------------------------------------------------------------------ SmallCake
def build_smallcake():
    setup()
    rng = random.Random(5303)
    g = C.Geo()
    g.add_geo(C.bm_to_geo(C.bm_lathe([(0, 0.013), (0.15, 0.014), (0.176, 0.022), (0.185, 0.021), (0.17, 0.008),
                                      (0.11, 0.0), (0, 0.0)], segs=32), "M_Plate"))
    R, Z0, Z1 = 0.14, 0.014, 0.13
    g.add_geo(C.bm_to_geo(C.bm_lathe([(0, Z1), (R - 0.005, Z1), (R, Z1 - 0.008), (R + 0.002, (Z0 + Z1) / 2),
                                      (R, Z0), (0, Z0)], segs=32), "M_CakeCream"))
    # glossy glaze cap + drips
    gz = Z1 + 0.012
    g.add_geo(C.bm_to_geo(C.bm_lathe([(0, gz), (R - 0.02, gz - 0.001), (R + 0.004, Z1 - 0.004), (R + 0.006, Z1 - 0.018),
                                      (R - 0.004, Z1 - 0.016), (0, Z1 - 0.01)], segs=32), "M_GlazePink"))
    nd = 13
    for k in range(nd):
        a = 2 * math.pi * (k + rng.uniform(-0.25, 0.25)) / nd
        Ld = rng.uniform(0.02, 0.055)
        out = Vector((math.cos(a), math.sin(a), 0))
        p0 = out * (R + 0.004) + Vector((0, 0, Z1 - 0.012))
        p1 = p0 + out * 0.001 + Vector((0, 0, -Ld))
        rr = rng.uniform(0.008, 0.011)
        g.add_geo(C.tube_geo([p0, p1], [rr, rr * 0.9], "M_GlazePink", segs=8))
        g.add_geo(C.bm_to_geo(C.prim_sphere(rr * 1.05, 8, 6), "M_GlazePink").transformed(Matrix.Translation(p1)))
    # cream piping: top ring + bottom ring
    for k in range(16):
        a = 2 * math.pi * k / 16
        p = Vector((math.cos(a) * (R - 0.022), math.sin(a) * (R - 0.022), gz + 0.004))
        bm = C.bm_lathe([(0, 0.028), (0.005, 0.024), (0.012, 0.017), (0.0155, 0.008), (0.013, 0.002), (0, 0.0)], segs=10)
        C.bm_apply(bm, Matrix.Translation(p - Vector((0, 0, 0.004))) @ Matrix.Rotation(a, 4, "Z"))
        g.add_geo(C.bm_to_geo(bm, "M_Cream"))
    for k in range(22):
        a = 2 * math.pi * (k + 0.5) / 22
        p = Vector((math.cos(a) * (R + 0.004), math.sin(a) * (R + 0.004), Z0 + 0.008))
        g.add_geo(C.bm_to_geo(C.prim_sphere(0.012, 8, 6), "M_Cream").transformed(Matrix.Translation(p)))
    # sprinkles on the glaze
    sprink = ["M_FringeYellow", "M_FringeBlue", "M_FringeGreen", "M_Cream", "M_FringePurple"]
    for k in range(26):
        a = rng.uniform(0, 2 * math.pi)
        rr = rng.uniform(0.03, 0.095)
        p = Vector((math.cos(a) * rr, math.sin(a) * rr, gz + 0.0025))
        s = C.bm_to_geo(C.prim_box(0.012, 0.0035, 0.0035), sprink[k % len(sprink)])
        g.add_geo(s.transformed(Matrix.Translation(p) @ Matrix.Rotation(rng.uniform(0, 6.28), 4, "Z")))
    root = g.to_object("SmallCake")
    H.finalize(root)
    # ONE red candle in the middle
    base = Vector((0, 0, gz - 0.002))
    hgt = 0.11
    cg = C.Geo()
    cg.add_geo(C.bm_to_geo(C.bm_lathe([(0, hgt), (0.0085, hgt - 0.002), (0.0095, hgt - 0.01), (0.0095, 0.0),
                                       (0, 0.0)], segs=12), "M_CandleRed"))
    # a wax drip and the wick
    cg.add_geo(C.tube_geo([Vector((0.009, 0, hgt - 0.004)), Vector((0.0095, 0, hgt - 0.03))], [0.004, 0.0035],
                          "M_CandleRed", segs=6))
    cg.add_geo(C.bm_to_geo(C.prim_sphere(0.0042, 6, 4), "M_CandleRed").transformed(
        Matrix.Translation((0.0095, 0, hgt - 0.03))))
    tip = Vector((0, 0, hgt + 0.012))
    cg.add_geo(C.tube_geo([Vector((0, 0, hgt - 0.002)), tip], 0.0013, "M_Ink", segs=5))
    cand = cg.transformed(Matrix.Translation(base)).to_object("Candle_Red", parent=root, origin=base)
    H.finalize(cand)
    C.empty("Flame", base + tip + Vector((0, 0, 0.006)), parent=cand, size=0.012)
    C.finish_asset(root, views=[(0.45, -1.0, 0.55), (-0.9, 0.5, 0.25)])
    return root


BUILDERS = {"bed": build_bed, "mirror": build_mirror, "smallcake": build_smallcake}

if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for a in (args or list(BUILDERS)):
        BUILDERS[a.lower()]()
