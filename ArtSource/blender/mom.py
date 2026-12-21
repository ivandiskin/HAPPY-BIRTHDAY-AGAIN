"""Mom: tall (~1.85 m) cute-but-off cartoon mom. Pastel long dress, white apron with a pink frill,
chestnut hair in a bun, slightly-too-large eyes, round rosy cheeks, a BIG fixed smile with a row of teeth.
Faces Blender -Y. Root `Mom` (origin at the feet) > `Body`, `Head` (origin at the neck base),
`Arm_L` (+X, character's left) / `Arm_R` (-X) (origin at the shoulder; rest pose = hanging down),
empty `CakeHold` in front of the chest at 1.15 m."""
import sys, os, math, random, importlib
import bmesh
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import charkit as K
importlib.reload(C)
importlib.reload(K)
from mathutils import Vector, Matrix

V = Vector
rng = random.Random(1985)
C.reset_scene()
K.register_mats()


def sep_double(g):
    """Double-sided copy with separate back vertices (smooth shading stays correct)."""
    out = C.Geo()
    out.add_geo(g)
    back = C.Geo()
    back.verts = [v.copy() for v in g.verts]
    back.faces = [tuple(reversed(f)) for f in g.faces]
    back.mats = list(g.mats)
    out.add_geo(back)
    return out


def grid_geo(rows, mat):
    """rows: list of equal-length point lists -> quad grid."""
    g = C.Geo()
    n = len(rows[0])
    verts = [p for r in rows for p in r]
    faces = []
    for i in range(len(rows) - 1):
        for k in range(n - 1):
            a = i * n + k
            faces.append((a, a + 1, a + n + 1, a + n))
    g.add(verts, faces, mat)
    return g


root = C.empty("Mom", (0, 0, 0), size=0.2)

# ====================================================================== Body
DRESS_SY = 0.74
dress_prof = [(0.0, 0.075), (0.28, 0.075), (0.325, 0.095), (0.333, 0.14), (0.315, 0.36), (0.28, 0.62), (0.24, 0.86),
              (0.2, 1.0), (0.178, 1.09), (0.186, 1.2), (0.205, 1.3), (0.2, 1.4), (0.178, 1.46), (0.13, 1.5),
              (0.078, 1.525), (0.0, 1.53)]
dress_bm = C.bm_lathe(dress_prof, segs=36)
C.bm_apply(dress_bm, Matrix.Diagonal((1.0, DRESS_SY, 1.0, 1.0)))
dress = C.Part(dress_bm, "M_Dress")
dbvh = dress.bvh
body = C.Geo()
body.add_geo(dress.geo())

# hem: soft rolled edge
hem = []
for k in range(37):
    a = 2 * math.pi * k / 36
    hem.append(V((math.cos(a) * 0.329, math.sin(a) * 0.329 * DRESS_SY, 0.115)))
body.add_geo(C.tube_geo(hem, 0.016, "M_Dress", segs=8, cap=False))

# shoes peeking out
for sx in (1, -1):
    body.add_geo(C.bm_to_geo(C.bm_ellipsoid(V((sx * 0.085, -0.13, 0.045)), (0.058, 0.1, 0.048), segs=16, rings=8), "M_Shoe"))
    body.add_geo(C.bm_to_geo(C.bm_ellipsoid(V((sx * 0.085, -0.05, 0.05)), (0.055, 0.07, 0.05), segs=14, rings=8), "M_Shoe"))


def on_dress(a, z, lift):
    """Point on the dress surface at angle a (0 = front/-Y) and height z."""
    d = V((math.sin(a), -math.cos(a), 0))
    hit, n = C.surface_hit(dbvh, V((0, 0, z)), d)
    return hit + n * lift, n


# apron skirt panel (front, waist -> knees) + bib
def panel(a_top, a_bot, z_top, z_bot, nu=14, nv=10, lift=0.012, mat="M_Apron"):
    rows = []
    for i in range(nv + 1):
        f = i / nv
        z = z_top + (z_bot - z_top) * f
        aw = a_top + (a_bot - a_top) * f
        row = []
        for k in range(nu + 1):
            u = -1 + 2 * k / nu
            p, n = on_dress(aw * u, z, lift)
            row.append(p)
        rows.append(row)
    return rows


ap_rows = panel(0.85, 1.05, 1.08, 0.42)
apron = grid_geo(ap_rows, "M_Apron")
bib_rows = panel(0.5, 0.62, 1.36, 1.07, nu=10, nv=6)
bib = grid_geo(bib_rows, "M_Apron")
body.add_geo(sep_double(apron))
body.add_geo(sep_double(bib))
# pocket (cute heart-ish rounded pocket) on the apron
pk_rows = panel(0.22, 0.26, 0.86, 0.72, nu=6, nv=4, lift=0.016)
body.add_geo(sep_double(grid_geo([[p for p in r] for r in pk_rows], "M_ApronFrill")))


def frill(edge_pts, out_dirs, depth, waves, mat="M_ApronFrill", lift=0.0):
    """Ruffled band hanging off an edge polyline: alternate in/out along the surface normal."""
    rows = [[], []]
    n_pts = len(edge_pts)
    for k in range(n_pts):
        p = edge_pts[k]
        d, nrm = out_dirs[k]
        ph = math.sin(k / (n_pts - 1) * waves * 2 * math.pi)
        rows[0].append(p + nrm * (lift + 0.004 * ph))
        rows[1].append(p + d * depth + nrm * (lift + 0.016 * ph + 0.01))
    return sep_double(grid_geo(rows, mat))


# frill along the apron bottom hem and the bib top
def edge_samples(a_half, z, n, lift):
    pts, dirs = [], []
    for k in range(n):
        u = -1 + 2 * k / (n - 1)
        p, nrm = on_dress(a_half * u, z, lift)
        pts.append(p)
        dirs.append((V((0, 0, -1)), nrm))
    return pts, dirs


p, d = edge_samples(1.05, 0.425, 60, 0.014)
body.add_geo(frill(p, d, 0.06, 18))
# side frills down the apron edges
for s in (1, -1):
    pts, dirs = [], []
    for i in range(31):
        f = i / 30
        z = 1.07 + (0.43 - 1.07) * f
        a = s * (0.85 + 0.2 * f)
        q, nrm = on_dress(a, z, 0.014)
        side = V((math.sin(a), -math.cos(a), 0)).cross(V((0, 0, 1))) * -s
        side = (side - nrm * side.dot(nrm)).normalized()
        pts.append(q)
        dirs.append((side, nrm))
    body.add_geo(frill(pts, dirs, 0.035, 10))
# bib top frill (stands up a little)
p, d = edge_samples(0.5, 1.355, 30, 0.014)
body.add_geo(frill(p, [(V((0, 0, 1)), n) for _, n in d], 0.03, 8))
# waist band + straps over the shoulders
band = [on_dress(2 * math.pi * k / 40, 1.095, 0.006)[0] for k in range(41)]
body.add_geo(C.tube_geo(band, 0.012, "M_Apron", segs=8, cap=False))
for s in (1, -1):
    strap = [on_dress(s * 0.5, 1.35, 0.013)[0], on_dress(s * 0.52, 1.45, 0.012)[0],
             V((s * 0.115, 0.0, 1.52)), on_dress(s * 2.6, 1.42, 0.012)[0], on_dress(s * 2.75, 1.1, 0.016)[0]]
    body.add_geo(C.tube_geo(strap, 0.011, "M_Apron", segs=6))
# bow at the back of the waist
BOW = on_dress(math.pi, 1.095, 0.03)[0]
for s in (1, -1):
    body.add_geo(C.bm_to_geo(C.bm_ellipsoid(BOW + V((s * 0.065, 0.012, 0.01)), (0.065, 0.022, 0.04), rot=(0, s * 0.25, 0),
                                            segs=14, rings=8), "M_ApronFrill"))
    tail = [BOW + V((s * 0.01, 0.01, -0.01)), BOW + V((s * 0.04, 0.03, -0.12)), BOW + V((s * 0.06, 0.02, -0.24))]
    body.add_geo(C.tube_geo(tail, [0.018, 0.016, 0.014], "M_ApronFrill", segs=6))
body.add_geo(C.bm_to_geo(C.bm_ellipsoid(BOW + V((0, 0.012, 0.005)), (0.026, 0.024, 0.03), segs=10, rings=6), "M_ApronFrill"))
# frilled round neckline
neck_ring = []
for k in range(49):
    a = 2 * math.pi * k / 48
    neck_ring.append(V((math.cos(a) * 0.088, math.sin(a) * 0.075, 1.505 + 0.006 * math.sin(a * 8))))
body.add_geo(C.tube_geo(neck_ring, 0.013, "M_Apron", segs=8, cap=False))

body_ob = body.to_object("Body", parent=root)
K.smooth(body_ob, 60)

# ====================================================================== Head (origin at the neck base)
NECK = V((0, 0.0, 1.5))
HC = V((0, -0.005, 1.668))
head = C.Geo()
head.add_geo(C.bm_to_geo(K.capsule(NECK - V((0, 0, 0.03)), NECK + V((0, 0, 0.1)), 0.05, 0.048, segs=14), "M_Skin"))
hp = C.Part(C.bm_ellipsoid(HC, (0.125, 0.121, 0.138), segs=32, rings=20), "M_Skin")
head.add_geo(hp.geo())
hbvh = hp.bvh


def on_face(x, z, lift):
    hit, n = C.surface_hit(hbvh, HC + V((x, 0, z)), (x * 2.2, -1, z * 0.8))
    return hit + n * lift, n


# big eyes: proud white ovals, large dark irises, tiny highlights, lashes, high arched brows
for sx in (1, -1):
    c, n = on_face(sx * 0.047, 0.012, 0.0)
    t, b, n = C.frame(n)
    rot = Matrix((t, b, n)).transposed().to_4x4()
    eye = C.bm_ellipsoid(V((0, 0, 0)), (0.029, 0.036, 0.012), segs=20, rings=10)
    C.bm_apply(eye, Matrix.Translation(c + n * 0.001) @ rot)
    head.add_geo(C.bm_to_geo(eye, "M_EyeWhite"))
    iris_c = c + n * 0.0125 - b * 0.004 + t * (-sx * 0.002)
    head.add_geo(C.disc_geo(iris_c, n, 0.0185, "M_Ink", segs=16))
    head.add_geo(C.disc_geo(iris_c + n * 0.0008 + b * 0.007 + t * 0.006, n, 0.0055, "M_EyeWhite", segs=8))
    head.add_geo(C.disc_geo(iris_c + n * 0.0008 - b * 0.008 - t * 0.006, n, 0.0025, "M_EyeWhite", segs=6))
    # upper lid line + 3 lashes on the outer corner
    lid = []
    for k in range(9):
        a = math.pi * (0.08 + 0.84 * k / 8)
        lid.append(c + n * 0.006 + t * math.cos(a) * 0.031 + b * math.sin(a) * 0.037)
    head.add_geo(C.tube_geo(lid, 0.0028, "M_Ink", segs=5))
    for k in range(3):
        a = math.pi * (0.12 + 0.12 * k) if sx > 0 else math.pi * (0.88 - 0.12 * k)
        base = c + n * 0.006 + t * math.cos(a) * 0.031 + b * math.sin(a) * 0.037
        tip = base + (t * math.cos(a) + b * math.sin(a)) * 0.016 + b * 0.006 + n * 0.004
        head.add_geo(C.tube_geo([base, tip], [0.0022, 0.0008], "M_Ink", segs=4))
    # eyebrows: thin, high, arched
    brow = []
    for k in range(7):
        u = -1 + 2 * k / 6
        p, nn = on_face(sx * (0.047 + u * 0.026), 0.071 + 0.009 * (1 - u * u) - 0.002 * u * sx, 0.003)
        brow.append(p)
    head.add_geo(C.tube_geo(brow, [0.0025, 0.0035, 0.004, 0.004, 0.004, 0.0035, 0.0025], "M_HairMom", segs=5))
    # round rosy cheeks: half-embedded spheres
    cc, cn = on_face(sx * 0.077, -0.04, 0.0)
    head.add_geo(C.bm_to_geo(C.bm_ellipsoid(cc - cn * 0.012, (0.03, 0.03, 0.03), segs=16, rings=10), "M_Blush"))
# button nose
nc, nn = on_face(0.0, -0.022, 0.0)
head.add_geo(C.bm_to_geo(C.bm_ellipsoid(nc + nn * 0.006, (0.017, 0.014, 0.013), segs=12, rings=8), "M_Skin"))

# BIG fixed smile: crescent mouth, upper teeth row with tooth lines, pink lip outline
MW = 0.068


def z_top(u):
    return -0.066 + 0.03 * u * u


def z_bot(u):
    return -0.066 - 0.042 * (1 - u * u) + 0.03 * u * u


NU = 16
mouth_rows = []
teeth_rows = []
for i in range(5):
    f = i / 4
    mouth_rows.append([on_face(MW * (-1 + 2 * k / NU), z_top(-1 + 2 * k / NU) * (1 - f) + z_bot(-1 + 2 * k / NU) * f, 0.0025)[0]
                       for k in range(NU + 1)])
for i in range(3):
    f = i / 2 * 0.42
    teeth_rows.append([on_face(MW * 0.9 * (-1 + 2 * k / NU),
                               z_top(0.9 * (-1 + 2 * k / NU)) * (1 - f) + z_bot(0.9 * (-1 + 2 * k / NU)) * f - 0.002, 0.0042)[0]
                       for k in range(NU + 1)])
head.add_geo(grid_geo(mouth_rows, "M_Mouth"))
head.add_geo(grid_geo(teeth_rows, "M_Teeth"))
# tooth separation lines + gum line
for u in (-0.6, -0.3, 0.0, 0.3, 0.6):
    a = on_face(MW * 0.9 * u, z_top(0.9 * u) - 0.003, 0.0052)[0]
    b2 = on_face(MW * 0.9 * u, z_top(0.9 * u) * 0.58 + z_bot(0.9 * u) * 0.42 - 0.001, 0.0052)[0]
    head.add_geo(C.tube_geo([a, b2], 0.0011, "M_Ink", segs=4))
teeth_edge = [on_face(MW * 0.9 * u, z_top(0.9 * u) * 0.58 + z_bot(0.9 * u) * 0.42 - 0.002, 0.005)[0]
              for u in [-1 + 2 * k / NU for k in range(NU + 1)]]
head.add_geo(C.tube_geo(teeth_edge, 0.0013, "M_Ink", segs=4))
lip_top = [on_face(MW * u * 1.02, z_top(u) + 0.002, 0.004)[0] for u in [-1 + 2 * k / NU for k in range(NU + 1)]]
lip_bot = [on_face(MW * u * 1.02, z_bot(u) - 0.003, 0.004)[0] for u in [-1 + 2 * k / NU for k in range(NU + 1)]]
head.add_geo(C.tube_geo(lip_top, 0.0042, "M_Lips", segs=6))
head.add_geo(C.tube_geo(lip_bot, 0.0052, "M_Lips", segs=6))
# smile dimples at the corners
for sx in (1, -1):
    c0 = on_face(sx * MW * 1.12, z_top(1.0) + 0.012, 0.003)[0]
    c1 = on_face(sx * MW * 1.2, z_top(1.0) - 0.004, 0.003)[0]
    head.add_geo(C.tube_geo([c0, c1], 0.0022, "M_SkinShade", segs=4))
# ears (mostly under the hair)
for sx in (1, -1):
    head.add_geo(C.bm_to_geo(C.bm_ellipsoid(HC + V((sx * 0.122, 0.015, -0.01)), (0.02, 0.03, 0.04), segs=10, rings=6), "M_Skin"))

# hair: cap swept back from the forehead with a soft side volume, bun on top-back with a pink scrunchie
cap = C.bm_ellipsoid(HC + V((0, 0.01, 0.012)), (0.136, 0.135, 0.148), segs=48, rings=30)
kill = []
for f in cap.faces:
    c = f.calc_center_median() - HC
    # hairline: high over the forehead, lower at the temples, down to the nape at the back
    front = min(1.0, max(0.0, (-c.y - 0.02) / 0.1))
    cut = 0.118 * front - 0.05 * (1 - front) - 0.035 * max(0.0, c.y / 0.135)
    if abs(c.x) > 0.085 and c.y < 0.0:
        cut = max(cut, 0.03)
    if c.z < cut:
        kill.append(f)
bmesh.ops.delete(cap, geom=kill, context="FACES")
head.add_geo(C.bm_to_geo(cap, "M_HairMom"))
# side-swept volume lumps along the hairline
for sx in (1, -1):
    head.add_geo(C.bm_to_geo(C.bm_ellipsoid(HC + V((sx * 0.105, 0.0, 0.075)), (0.04, 0.07, 0.05), rot=(0.3, sx * 0.4, 0),
                                            segs=16, rings=10), "M_HairMom"))
BUN = HC + V((0, 0.05, 0.152))
bun = C.bm_ellipsoid(BUN, (0.072, 0.068, 0.062), segs=20, rings=12)
head.add_geo(C.bm_to_geo(bun, "M_HairMom"))
# bun swirl
sw = []
for k in range(30):
    a = k / 29 * 4 * math.pi
    r = 0.06 * (1 - k / 34)
    sw.append(BUN + V((math.cos(a) * r, math.sin(a) * r * 0.95, 0.045 - 0.0 * k + (0.06 - r) * 0.25)))
hb_bvh = C.Part(C.bm_ellipsoid(BUN, (0.072, 0.068, 0.062), segs=20, rings=12)).bvh
sw2 = []
for p in sw:
    h, n = C.surface_hit(hb_bvh, BUN, p - BUN)
    if h is not None:
        sw2.append(h + n * 0.002)
head.add_geo(C.tube_geo(sw2, 0.006, "M_HairMom", segs=5))
# scrunchie (torus of lumps)
for k in range(12):
    a = 2 * math.pi * k / 12
    q = BUN + V((math.cos(a) * 0.064, math.sin(a) * 0.06, -0.045))
    head.add_geo(C.bm_to_geo(C.bm_ellipsoid(q, (0.022, 0.022, 0.016), rot=(0, 0, a), segs=10, rings=6), "M_ApronFrill"))

head_ob = head.to_object("Head", parent=root, origin=NECK)
K.smooth(head_ob, 70)

# ====================================================================== Arms (origin at the shoulder, hanging down)
arms = {}
for side, sx in (("L", 1), ("R", -1)):
    S = V((sx * 0.225, 0.0, 1.45))
    E = S + V((sx * 0.045, 0.015, -0.3))
    W = E + V((sx * 0.02, -0.035, -0.265))
    g = C.Geo()
    # puff sleeve
    g.add_geo(C.bm_to_geo(C.bm_ellipsoid(S + V((sx * 0.012, 0, -0.035)), (0.092, 0.086, 0.105), rot=(0, sx * 0.25, 0),
                                         segs=22, rings=12), "M_Dress"))
    cuff = []
    cc = S + V((sx * 0.02, 0, -0.12))
    for k in range(25):
        a = 2 * math.pi * k / 24
        cuff.append(cc + V((math.cos(a) * 0.066, math.sin(a) * 0.063, 0.008 * math.sin(a * 6))))
    g.add_geo(C.tube_geo(cuff, 0.012, "M_ApronFrill", segs=6, cap=False))
    # arm (soft, slightly chubby)
    g.add_geo(C.bm_to_geo(K.capsule(S + V((0, 0, -0.03)), E, 0.054, 0.046, segs=16), "M_Skin"))
    g.add_geo(C.bm_to_geo(K.capsule(E, W, 0.046, 0.037, segs=16, mid=[(0.3, 0.048)]), "M_Skin"))
    # mitten hand, palm facing the thigh, thumb forward
    hd = (W - E).normalized()
    side_v = V((0, -1, 0))
    palm_n = hd.cross(side_v).normalized() * (1 if sx > 0 else -1)
    rotm = Matrix((side_v.cross(hd).normalized(), hd, side_v)).transposed().to_4x4()
    hb = C.bm_ellipsoid(V((0, 0, 0)), (0.032, 0.074, 0.05), segs=16, rings=10)
    C.bm_apply(hb, Matrix.Translation(W + hd * 0.06) @ rotm)
    g.add_geo(C.bm_to_geo(hb, "M_Skin"))
    t0 = W + hd * 0.03 + V((0, -0.035, 0))
    g.add_geo(C.bm_to_geo(K.capsule(t0, t0 + (hd * 0.6 + V((0, -0.4, 0))).normalized() * 0.045, 0.014, 0.012, segs=10),
                          "M_Skin"))
    ob = g.to_object("Arm_" + side, parent=root, origin=S)
    K.smooth(ob, 60)
    arms[side] = ob

C.empty("CakeHold", (0, -0.32, 1.15), parent=root, size=0.08)

C.report(root)
C.save_blend("Mom")
C.export_fbx(root)
meshes = [o for o in C.hierarchy(root) if o.type == "MESH"]
K.sheet([(meshes, (0.0, -1.0, 0.1)), (meshes, (-1.0, -0.35, 0.12)), (meshes, (0.45, 1.0, 0.2))],
        C.RENDER_DIR + "/Mom.png", res=520)
K.render_persp(meshes, C.RENDER_DIR + "/Mom_face.png", V((0.08, -0.85, 1.66)), HC + V((0, 0, -0.01)), fov_deg=26,
               res=(560, 560))
K.render_persp(meshes, C.RENDER_DIR + "/Mom_lowangle.png", V((0.5, -1.6, 0.75)), V((0, 0, 1.2)), fov_deg=45,
               res=(560, 700))
