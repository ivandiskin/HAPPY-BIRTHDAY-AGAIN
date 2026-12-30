"""Hand-painted textures for the shed toys, their chair and the wooden bat, in the broken-brush look of TreeBarkPaint.

Strokes are laid in 3D on the surface (not in UV space), so they cross UV seams, follow the fur and gather in the folds.
Reads ArtSource/blend/<name>.blend (built by trailer_story.py), exports the FBX again with one atlas material.
Run it after trailer_story.py:
  blender --background --factory-startup --python trailer_paint.py [-- Mascot_Bunny StoryChair Bat ...]"""
import sys
sys.dont_write_bytecode = True
import os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np
import common as C
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
TEX = os.path.join(ROOT, "Assets", "_Game", "Art", "Textures")
BAT = os.path.join(ROOT, "Assets", "_Game", "Resources", "HBA", "WoodenBatWood.png")
SIZE = {"StoryChair": 512}
SMOOTH = ("M_Glass", "M_Eye", "M_Thread", "M_Nose")      # глаза и нитки остаются чистыми
WOOD = ("M_ChairWood",)


def save_png(a, path):
    """a: H x W x 3, sRGB 0..1, строка 0 снизу."""
    h, w = a.shape[:2]
    im = bpy.data.images.new("paint", w, h, alpha=False)
    im.colorspace_settings.name = "sRGB"
    im.pixels.foreach_set(np.concatenate([np.clip(a, 0, 1), np.ones((h, w, 1))], 2).astype(np.float32).ravel())
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()


def srgb(c):
    c = np.clip(np.array(c[:3], dtype=float), 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


def noise3(p, seed, f=3.0):
    r = np.random.default_rng(seed)
    out = np.zeros(len(p))
    for i in range(5):
        k = r.normal(size=3); k *= f * (1.6 ** i) / np.linalg.norm(k)
        out += np.sin(p @ k * 2 * math.pi + r.uniform(0, 6.28)) * 0.62 ** i
    return out / 1.8


def tone(base, s):
    """Цвет по освещённости: тени холоднее и насыщеннее, света теплее."""
    s = np.clip(s, 0, 1)[:, None]
    dark = base * np.array([0.60, 0.56, 0.76])
    light = base + (np.array([1.0, 0.97, 0.86]) - base) * 0.24
    return np.where(s < 0.55, dark + (base - dark) * (s / 0.55), base + (light - base) * ((s - 0.55) / 0.45))


def unwrap(meshes):
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.hide_set(False)
        o.select_set(True)
        while o.data.uv_layers:
            o.data.uv_layers.remove(o.data.uv_layers[0])
        o.data.uv_layers.new(name="Paint")
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(75), island_margin=0.0025, area_weight=0.3, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(margin_method="FRACTION", margin=0.0025, rotate=True, shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT")


def components(me):
    """Номер связной детали для каждой вершины."""
    parent = list(range(len(me.vertices)))
    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]; i = parent[i]
        return i
    for e in me.edges:
        a, b = find(e.vertices[0]), find(e.vertices[1])
        if a != b: parent[a] = b
    return np.array([find(i) for i in range(len(parent))])


def gather(meshes):
    """Треугольники всех частей в мировых координатах."""
    tp, tn, tu, tm, tg, names, colors = [], [], [], [], [], [], []
    for o in meshes:
        me = o.data
        me.calc_loop_triangles()
        mw = o.matrix_world
        nm = mw.to_3x3().inverted().transposed()
        co = np.array([mw @ v.co for v in me.vertices])
        no = np.array([(nm @ v.normal).normalized() for v in me.vertices])
        comp = components(me)
        axis = {}
        for c in np.unique(comp):
            q = co[comp == c]; q = q - q.mean(0)
            axis[c] = np.linalg.svd(q, full_matrices=False)[2][0] if len(q) > 3 else np.array([0, 0, 1.0])
        ids = []
        for m in me.materials:
            if m.name not in names:
                names.append(m.name)
                bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
                colors.append(srgb(bsdf.inputs["Base Color"].default_value))
            ids.append(names.index(m.name))
        uv = me.uv_layers["Paint"].data
        for t in me.loop_triangles:
            vs = list(t.vertices)
            tp.append(co[vs]); tn.append(no[vs] if me.polygons[t.polygon_index].use_smooth else np.repeat(np.array(nm @ t.normal)[None], 3, 0))
            tu.append([uv[l].uv[:] for l in t.loops]); tm.append(ids[t.material_index]); tg.append(axis[comp[vs[0]]])
    return np.array(tp), np.array(tn), np.array(tu), np.array(tm), np.array(tg), names, np.array(colors)


def occlusion(tp, tn):
    """Насколько открыта каждая вершина: складки и стыки деталей темнее."""
    tree = BVHTree.FromPolygons([Vector(v) for v in tp.reshape(-1, 3)], [(i, i + 1, i + 2) for i in range(0, len(tp) * 3, 3)])
    r = np.random.default_rng(5)
    dirs = r.normal(size=(40, 3)); dirs /= np.linalg.norm(dirs, axis=1)[:, None]
    memo, out = {}, np.zeros(tp.shape[:2])
    for i in range(len(tp)):
        for k in range(3):
            key = tuple(np.round(tp[i, k], 4)) + tuple(np.round(tn[i, k], 1))
            if key not in memo:
                n = tn[i, k]; d = np.where((dirs @ n)[:, None] < 0, -dirs, dirs)
                p = Vector(tp[i, k] + n * 0.006)
                free = 0.0
                for q in d:
                    h = tree.ray_cast(p, Vector(q), 0.22)[3]
                    free += 1.0 if h is None else min(1.0, h / 0.22) ** 0.7
                memo[key] = free / len(d)
            out[i, k] = memo[key]
    return out


def raster(tu, N):
    """Для каждого текселя: треугольник и барицентрические веса."""
    tri = np.full((N, N), -1, np.int32); bar = np.zeros((N, N, 3), np.float32)
    for i, u in enumerate(tu * N):
        x0, y0 = np.floor(u.min(0) - 0.5).astype(int); x1, y1 = np.ceil(u.max(0) + 0.5).astype(int)
        x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, N), min(y1, N)
        if x1 <= x0 or y1 <= y0: continue
        X, Y = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
        (ax, ay), (bx, by), (cx, cy) = u
        den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        if abs(den) < 1e-9: continue
        a = ((by - cy) * (X - cx) + (cx - bx) * (Y - cy)) / den
        b = ((cy - ay) * (X - cx) + (ax - cx) * (Y - cy)) / den
        w = np.stack([a, b, 1 - a - b], 2)
        size = max(np.ptp(u[:, 0]), np.ptp(u[:, 1]), 1.0)
        inside = w.min(2) > -0.9 / size
        sub = tri[y0:y1, x0:x1]; put = inside & ((sub < 0) | (w.min(2) > 0))
        sub[put] = i; bar[y0:y1, x0:x1][put] = np.clip(w[put], 0, 1)
    bar /= np.maximum(bar.sum(2, keepdims=True), 1e-6)
    return tri, bar


class Canvas:
    CELL = 0.03
    def __init__(self, pos, nrm, mat, col):
        self.p, self.n, self.m, self.c = pos, nrm, mat, col
        key = np.floor(pos / self.CELL).astype(np.int64)
        order = np.lexsort(key.T)
        k = key[order]
        cut = np.flatnonzero(np.any(np.diff(k, axis=0) != 0, axis=1)) + 1
        self.cells = {tuple(k[s[0]]): s for s in np.split(np.arange(len(k)), cut)}
        self.cells = {a: order[b] for a, b in self.cells.items()}

    def stroke(self, at, n, d, length, width, color, opacity, mat, seed):
        r = max(length, width)
        lo, hi = np.floor((at - r) / self.CELL).astype(int), np.floor((at + r) / self.CELL).astype(int)
        found = [self.cells[c] for c in ((x, y, z) for x in range(lo[0], hi[0] + 1) for y in range(lo[1], hi[1] + 1) for z in range(lo[2], hi[2] + 1)) if c in self.cells]
        if not found: return
        i = np.concatenate(found)
        i = i[(self.m[i] == mat) & (self.n[i] @ n > 0.35)]
        if not len(i): return
        q = self.p[i] - at
        s = q @ d / length; t = q @ np.cross(n, d) / width
        # рваные концы и след щетины — тот же мазок, что на коре
        tip = 1 - 0.11 * np.sin(17 * t + seed) - 0.08 * np.cos(33 * t + 0.7 * seed)
        edge = 0.88 + 0.12 * np.sin(11 * s + seed) + 0.07 * np.sin(23 * s)
        taper = 1 - 0.19 * np.clip(s, 0, 1) ** 2
        k = np.clip((tip - np.abs(s)) * 9, 0, 1) * np.clip((edge * taper - np.abs(t)) * 7, 0, 1)
        k *= np.clip(0.85 + 0.15 * np.cos(t * 40 + seed), 0, 1) * opacity
        self.c[i] += (color - self.c[i]) * k[:, None]


def paint(name):
    bpy.ops.wm.open_mainfile(filepath=C.BLEND_DIR + "/" + name + ".blend")
    root = bpy.data.objects[name]
    meshes = [o for o in C.hierarchy(root) if o.type == "MESH"]
    unwrap(meshes)
    tp, tn, tu, tm, tg, names, colors = gather(meshes)
    N = SIZE.get(name, 1024)
    ao = occlusion(tp, tn)
    tri, bar = raster(tu, N)
    ys, xs = np.nonzero(tri >= 0)
    t, w = tri[ys, xs], bar[ys, xs]
    pos = np.einsum("ij,ijk->ik", w, tp[t]); nrm = np.einsum("ij,ijk->ik", w, tn[t])
    nrm /= np.maximum(np.linalg.norm(nrm, axis=1), 1e-6)[:, None]
    occ = np.einsum("ij,ij->i", w, ao[t]); mat = tm[t]
    rng = np.random.default_rng(sum(map(ord, name)))
    top = tp[:, :, 2].max()

    def light(p, n, o): return np.clip((o - 0.30) / 0.62, 0, 1) * 0.72 + (n[:, 2] * 0.5 + 0.5) * 0.30 + noise3(p, 7, 2.2) * 0.07

    base = colors[mat]
    clean = np.array([n.startswith(SMOOTH) for n in names]); wood = np.array([n.startswith(WOOD) for n in names])
    col = tone(base, np.where(clean[mat], 0.55, light(pos, nrm, occ)))
    cv = Canvas(pos, nrm, mat, col)

    area = np.linalg.norm(np.cross(tp[:, 1] - tp[:, 0], tp[:, 2] - tp[:, 0]), axis=1) / 2
    area = np.where(clean[tm], 0, area); total = area.sum()
    print("PAINT", name, "tris", len(tp), "texels", len(pos), "of", N * N, "area %.2f" % total, names)

    def layer(cover, length, width, opacity, spread, bias=0.0, only=None, tint=None, amount=0.0):
        count = int(cover * total / (length * width * 3.2))
        a = area if only is None else area * only
        if a.sum() <= 0: return
        pick = rng.choice(len(tp), count, p=a / a.sum())
        b = rng.dirichlet((1, 1, 1), count)
        p = np.einsum("ij,ijk->ik", b, tp[pick]); n = np.einsum("ij,ijk->ik", b, tn[pick])
        n /= np.maximum(np.linalg.norm(n, axis=1), 1e-6)[:, None]
        o = np.einsum("ij,ij->i", b, ao[pick])
        value = light(p, n, o) + rng.normal(0, spread, count) + bias
        c = tone(colors[tm[pick]], value) * (1 + rng.normal(0, 0.03, (count, 3)))
        swirl = noise3(p, 11, 1.6) * 0.65 + rng.normal(0, 0.22, count)
        for i in np.argsort(rng.random(count)):
            m = tm[pick[i]]
            g = tg[pick[i]] if wood[m] else np.array([0, 0, -1.0])
            d = g - n[i] * (g @ n[i]); l = np.linalg.norm(d)
            if l < 0.12: d = np.cross(n[i], rng.normal(size=3)); l = np.linalg.norm(d)
            d /= l
            turn = swirl[i] * (0.18 if wood[m] else 1.0)
            d = d * math.cos(turn) + np.cross(n[i], d) * math.sin(turn)
            f = rng.uniform(0.65, 1.35)
            color = c[i] if tint is None else c[i] + (np.array(tint) - c[i]) * amount
            cv.stroke(p[i], n[i], d, length * f, width * rng.uniform(0.7, 1.3), color, opacity * rng.uniform(0.7, 1.0), m, rng.uniform(0, 6.28))

    k = 0.62 if name == "StoryChair" else 1.0
    layer(1.7, 0.042 * k, 0.0135 * k, 0.55, 0.13)
    layer(1.3, 0.026 * k, 0.0070 * k, 0.72, 0.20)
    # тёмные прядки в складках и светлые сверху — то, что читается издали как рисунок
    fold = np.clip((0.72 - ao.mean(1)) * 3.5, 0, 1)
    layer(0.35, 0.024 * k, 0.0036 * k, 0.75, 0.08, bias=-0.30, only=0.12 + fold)
    layer(0.30, 0.020 * k, 0.0034 * k, 0.75, 0.10, bias=0.32, only=np.clip(tn[:, :, 2].mean(1) + 0.35, 0, 1) * (1 - fold * 0.8))
    if name != "StoryChair":
        # затёртая грязь: снизу и пятнами
        mid = tp.mean(1)
        dirt = np.clip(1 - mid[:, 2] / (top * 0.22), 0, 1) ** 1.5 + np.clip(noise3(mid, 23, 1.9) - 0.62, 0, 1) * 2.2
        layer(0.30 * min(1.0, (dirt * area).sum() / total * 4), 0.030, 0.0085, 0.45, 0.10, bias=-0.12, only=dirt, tint=(0.36, 0.27, 0.22), amount=0.6)

    img = np.zeros((N, N, 3)); full = np.zeros((N, N), bool)
    img[ys, xs] = np.clip(cv.c, 0, 1); full[ys, xs] = True
    for _ in range(12):     # кромка островов, чтобы швы не светились на мипах
        add = np.zeros_like(img); cnt = np.zeros((N, N))
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            f = np.roll(full, (dy, dx), (0, 1)); add += np.roll(img, (dy, dx), (0, 1)) * f[..., None]; cnt += f
        new = ~full & (cnt > 0)
        img[new] = add[new] / cnt[new][:, None]; full |= new
    img[~full] = colors[np.bincount(tm).argmax()]
    path = os.path.join(TEX, name + "Paint.png")
    save_png(img, path)

    m = bpy.data.materials.new("M_" + name + "Paint"); m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"); bsdf.inputs["Roughness"].default_value = 0.95
    node = m.node_tree.nodes.new("ShaderNodeTexImage"); node.image = bpy.data.images.load(path)
    m.node_tree.links.new(node.outputs["Color"], bsdf.inputs["Base Color"]); m.node_tree.nodes.active = node
    for o in meshes:
        o.data.polygons.foreach_set("material_index", np.zeros(len(o.data.polygons), np.int32))
        o.data.materials.clear(); o.data.materials.append(m)
    C.export_fbx(root)


def bat():
    """Медовое дерево мазками вдоль биты, обмотка на рукояти, следы плюша от ударов. u — вокруг, v — от рукояти к концу."""
    W, H = 512, 1024
    rng = np.random.default_rng(412)
    y, x = np.mgrid[0:H, 0:W]
    x = (x + 0.5) / W; y = (y + 0.5) / H
    def rgb(h): return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)]) / 255
    a = np.zeros((H, W, 3)) + rgb("CF8A45")
    a += (np.sin(2 * np.pi * (x * 2 + 0.6 * np.sin(y * 5))) * 0.5 + np.sin(2 * np.pi * (x * 5 + 0.4 * np.sin(y * 9))) * 0.3)[..., None] * np.array([0.045, 0.036, 0.022])

    def stroke(cx, cy, length, width, angle, color, opacity):
        seed = rng.uniform(0, 6.28); r = max(length, width) * 1.1
        iy = np.arange(max(0, int((cy - r) * H)), min(H, int((cy + r) * H) + 2)); ix = np.arange(int((cx - r * 2.6) * W), int((cx + r * 2.6) * W) + 2)
        if len(ix) > W: ix = ix[:W]
        # окружность биты вчетверо короче длины: меряем в долях длины
        dx = ((ix + 0.5) / W - cx)[None] * 0.40; dy = ((iy + 0.5) / H - cy)[:, None]
        ca, sa = math.cos(angle), math.sin(angle)
        s = (dx * ca + dy * sa) / length; t = (-dx * sa + dy * ca) / width
        tip = 1 - 0.11 * np.sin(17 * t + seed) - 0.08 * np.cos(33 * t + 0.7 * seed)
        edge = 0.88 + 0.12 * np.sin(11 * s + seed) + 0.07 * np.sin(23 * s)
        k = np.clip((tip - np.abs(s)) * 10, 0, 1) * np.clip((edge * (1 - 0.19 * np.clip(s, 0, 1) ** 2) - np.abs(t)) * 8, 0, 1)
        k = (k * np.clip(0.85 + 0.15 * np.cos(t * 44 + seed), 0, 1) * opacity)[..., None]
        yy, xx = np.ix_(iy, ix % W)
        a[yy, xx] += (rgb(color) - a[yy, xx]) * k

    up = math.pi / 2
    for _ in range(230): stroke(rng.random(), rng.random(), rng.uniform(.05, .13), rng.uniform(.010, .022), up + rng.normal(0, .06), rng.choice(["B9753A", "C47F3E", "D79450", "DFA15A", "C98643", "B06C36"]), rng.uniform(.35, .65))
    for _ in range(420): stroke(rng.random(), rng.random(), rng.uniform(.02, .07), rng.uniform(.004, .010), up + rng.normal(0, .09), rng.choice(["A9652F", "BE7838", "E4AC63", "EDBB74", "D08B46", "C67C3C"]), rng.uniform(.45, .85))
    for _ in range(70): stroke(rng.random(), rng.random(), rng.uniform(.03, .09), rng.uniform(.0016, .0032), up + rng.normal(0, .05), rng.choice(["8A4C28", "95552C", "F4CC88"]), rng.uniform(.5, .8))
    for cx, cy in ((.18, .47), (.63, .72), (.86, .40)):         # сучки
        for ring, c in ((1.0, "9A5A2E"), (0.55, "7C4424")):
            for q in range(10):
                b = 2 * math.pi * q / 10
                stroke(cx + .030 * ring * math.cos(b), cy + .021 * ring * math.sin(b), .006, .0022, math.atan2(.021 * math.cos(b), -.012 * math.sin(b)), c, .7)
    for _ in range(26):                                         # сколы и вмятины на бочке
        cx, cy = rng.random(), rng.uniform(.66, .97)
        stroke(cx, cy, rng.uniform(.006, .016), rng.uniform(.003, .006), rng.uniform(0, 3.1), "8F5229", .7); stroke(cx + .012, cy + .004, rng.uniform(.005, .012), .002, rng.uniform(0, 3.1), "F2CB8B", .7)
    for cx, cy, c in ((.30, .83, "86CDB0"), (.36, .78, "86CDB0"), (.72, .88, "B196D8"), (.78, .80, "B196D8"), (.52, .92, "F0E2C4")):
        for _ in range(9):                                      # ворс игрушек, по которым били
            stroke(cx + rng.normal(0, .035), cy + rng.normal(0, .018), rng.uniform(.006, .018), rng.uniform(.0015, .004), rng.uniform(.4, 2.6), c, rng.uniform(.45, .8))
    # обмотка: косые витки с тенью под каждым
    turns = 9
    lo, hi = .045, .285
    f = (y - lo) / (hi - lo) * turns + x
    k = f - np.floor(f)
    tape = (y > lo + .004 * np.sin(x * 25)) & (y < hi + .004 * np.sin(x * 19 + 2))
    red = rgb("5A86B5") * (0.80 + 0.30 * np.clip(k * 1.5, 0, 1))[..., None]
    red = np.where((k < .13)[..., None], rgb("2F4A72"), red); red = np.where(((k > .80) & (k < .90))[..., None], rgb("8FB6D6"), red)
    a[tape] = red[tape]
    for _ in range(230): stroke(rng.random(), rng.uniform(lo + .012, hi - .012), rng.uniform(.010, .030), rng.uniform(.002, .0045), -.067 + rng.normal(0, .06), rng.choice(["4A74A3", "6B97C2", "3C608C", "7FA9CC"]), rng.uniform(.3, .6))
    for _ in range(40): stroke(rng.random(), hi + rng.uniform(.006, .02), rng.uniform(.006, .016), .003, rng.normal(up, .2), "7C4424", .5)
    save_png(a, BAT)


if __name__ == "__main__":
    names = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["Mascot_Bunny", "Mascot_Bear", "Mascot_Cat", "StoryChair", "Bat"]
    for n in names:
        bat() if n == "Bat" else paint(n)
        print("DONE", n)
