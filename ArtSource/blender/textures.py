"""Procedural painted textures for the yard pavilion (walls, ceiling, turf, mural tree).

Pure numpy; PNGs are written directly (8-bit sRGB, no colour management involved), so the
values in this file ARE the final sRGB colours.

Run either way:
  "C:/Program Files/Blender Foundation/Blender 4.5/blender.exe" --background --factory-startup --python ArtSource/blender/textures.py
  "C:/Program Files/Blender Foundation/Blender 4.5/4.5/python/bin/python.exe" ArtSource/blender/textures.py [wall ceiling turf tree]

Outputs -> Assets/_Game/Art/Textures/
  Mural_Wall.png     2048x1024  tiles horizontally
  Mural_Ceiling.png  1024x1024  tiles both ways
  Turf_Albedo.png    1024x1024  tiles both ways
  Turf_Normal.png    1024x1024  tangent-space, OpenGL (+Y up) convention, tiles both ways
  Mural_Tree.png     1024x1024  RGBA
"""
import os
import struct
import sys
import zlib

import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "Textures")
F = np.float32


# ---------------------------------------------------------------- io
def save_png(path, img):
    """img: float HxWx3/4 in 0..1 (sRGB values), row 0 = top."""
    a = np.clip(img, 0.0, 1.0)
    a = (a * 255.0 + 0.5).astype(np.uint8)
    h, w, c = a.shape
    ctype = {3: 2, 4: 6}[c]
    raw = b"".join(b"\x00" + a[y].tobytes() for y in range(h))

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    png = b"\x89PNG\r\n\x1a\n"
    png += chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, ctype, 0, 0, 0))
    png += chunk(b"sRGB", b"\x00")
    png += chunk(b"IDAT", zlib.compress(raw, 9))
    png += chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(png)
    print("wrote", path, w, "x", h)


# ---------------------------------------------------------------- helpers
def hexc(s):
    s = s.lstrip("#")
    return np.array([int(s[i:i + 2], 16) / 255.0 for i in (0, 2, 4)], F)


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def mix(a, b, t):
    """a, b: colour (3,) or image (H,W,3); t: (H,W) or scalar."""
    t = np.asarray(t, F)
    if t.ndim == 2:
        t = t[..., None]
    return a + (b - a) * t


def lay(img, col, alpha):
    """Paint colour/colour-image over img with coverage alpha (H,W)."""
    img[:] = mix(img, col, alpha)


def grid(w, h):
    y, x = np.mgrid[0:h, 0:w].astype(F)
    return x + 0.5, y + 0.5


def fft_noise(h, w, scale_x, scale_y=None, seed=0):
    """Periodic smooth noise (tiles both ways), ~N(0,1). scale = feature size in px."""
    scale_y = scale_x if scale_y is None else scale_y
    rng = np.random.default_rng(seed)
    n = rng.standard_normal((h, w)).astype(F)
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.fftfreq(w)[None, :]
    g = np.exp(-((fx * scale_x) ** 2 + (fy * scale_y) ** 2) * 2.0 * np.pi ** 2 / 4.0)
    r = np.real(np.fft.ifft2(np.fft.fft2(n) * g)).astype(F)
    r -= r.mean()
    r /= (r.std() + 1e-8)
    return r


def blur(a, sigma):
    """Periodic gaussian blur of a 2D (or HxWxC) array."""
    if a.ndim == 3:
        return np.stack([blur(a[..., i], sigma) for i in range(a.shape[2])], -1)
    h, w = a.shape
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.fftfreq(w)[None, :]
    g = np.exp(-2.0 * (np.pi * sigma) ** 2 * (fx ** 2 + fy ** 2))
    return np.real(np.fft.ifft2(np.fft.fft2(a) * g)).astype(F)


def wrapd(d, period):
    if period is None:
        return d
    return (d + period * 0.5) % period - period * 0.5


def aa(sdf, px=1.2):
    """Coverage from a signed distance (negative inside)."""
    return smoothstep(px, -px, sdf)


def brush_texture(h, w, seed, angle_scale=(90.0, 3.0)):
    """Subtle directional brush streaks (+-1)."""
    a = fft_noise(h, w, angle_scale[0], angle_scale[1], seed)
    b = fft_noise(h, w, 6.0, 6.0, seed + 1)
    return a * 0.7 + b * 0.3


# ---------------------------------------------------------------- clouds
CLOUD_WHITE = hexc("FFFFFF")
CLOUD_CREAM = hexc("FFFDF6")
CLOUD_SHADE = hexc("C9C4EC")   # soft lavender-grey
CLOUD_DEEP = hexc("ADA8DE")


def cloud_layer(img, X, Y, cx, cy, s, lobes, wrap_w=None, wrap_h=None, light=(-0.45, -0.9)):
    """Puffy cartoon cloud. lobes: (dx, dy, r) in units of s (y up negative). Flat-ish bottom at cy."""
    dx_all = wrapd(X - cx, wrap_w)
    dy_all = wrapd(Y - cy, wrap_h)
    # bounding box crop for speed
    ext = s * 3.2
    m = (np.abs(dx_all) < ext) & (np.abs(dy_all) < ext)
    if not m.any():
        return
    ys, xs = np.where(m)
    y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    # wrapped crops can be whole-row; fine for these sizes
    dx = dx_all[y0:y1, x0:x1]
    dy = dy_all[y0:y1, x0:x1]
    d = np.full(dx.shape, 1e9, F)
    shade_front = np.zeros(dx.shape, F)
    owner_d = np.full(dx.shape, 1e9, F)
    lx_, ly_ = light
    ln = (lx_ ** 2 + ly_ ** 2) ** 0.5
    lx_, ly_ = lx_ / ln, ly_ / ln
    seam = np.zeros(dx.shape, F)
    # lobes sorted back (top) to front (bottom): later lobes cover earlier ones
    for (ox, oy, r) in sorted(lobes, key=lambda l: l[1]):
        px, py, rr = ox * s, oy * s, r * s
        dist = np.sqrt((dx - px) ** 2 + (dy - py) ** 2)
        dl = dist - rr
        # sphere-ish lighting for this lobe (top-left lit)
        nx = (dx - px) / rr
        ny = (dy - py) / rr
        lit = np.clip(nx * lx_ + ny * ly_, -1, 1)
        inside = dl < 0
        # seam line where this lobe's edge lies over an earlier lobe
        seam = np.where(inside, 0.0, seam)
        seam = np.maximum(seam, smoothstep(3.0, 0.0, np.abs(dl)) * (d < 0) * (dl > 0))
        shade_front = np.where(inside, lit, shade_front)
        d = np.minimum(d, dl)
    # flat bottom (smooth max)
    bottom = dy - 0.05 * s
    k = 0.12 * s
    hcl = np.clip(0.5 - 0.5 * (bottom - d) / k, 0, 1)
    d = (bottom * (1 - hcl) + d * hcl) + k * hcl * (1 - hcl)
    d = np.maximum(d, -1e9)
    cov = aa(d, 1.3)
    # colour: cream white, lavender belly, soft top-light shading per lobe
    belly = smoothstep(-0.55 * s, 0.05 * s, dy)
    col = mix(CLOUD_WHITE, CLOUD_CREAM, 0.5)
    col = np.broadcast_to(col, dx.shape + (3,)).copy()
    lobe_shade = smoothstep(0.25, -0.9, shade_front) * 0.30
    col = mix(col, CLOUD_SHADE, np.clip(belly * 0.85 + lobe_shade * (1 - belly * 0.5), 0, 1))
    col = mix(col, CLOUD_DEEP, smoothstep(-0.12 * s, 0.05 * s, dy) * 0.45)
    # inner rim toward the outline (subtle painted edge)
    rim = smoothstep(-0.06 * s, 0.0, d) * (0.25 + 0.6 * belly)
    col = mix(col, CLOUD_SHADE, rim * 0.6)
    col = mix(col, CLOUD_SHADE, seam * 0.30)
    # little specular-ish highlight on the top lobes
    hl = smoothstep(0.55, 0.95, shade_front) * (1 - belly)
    col = mix(col, CLOUD_WHITE, hl * 0.8)
    sub = img[y0:y1, x0:x1]
    lay(sub, col, cov)
    img[y0:y1, x0:x1] = sub


CLOUD_SHAPES = [
    # (dx, dy, r)   y negative = up
    [(-1.25, -0.30, 0.55), (-0.55, -0.75, 0.75), (0.30, -0.95, 0.85), (1.05, -0.55, 0.65),
     (1.65, -0.25, 0.42), (-0.10, -0.25, 0.60), (0.75, -0.20, 0.55)],
    [(-0.95, -0.30, 0.50), (-0.25, -0.75, 0.70), (0.55, -0.60, 0.62), (1.15, -0.28, 0.42),
     (0.15, -0.22, 0.55)],
    [(-1.55, -0.25, 0.40), (-0.95, -0.60, 0.58), (-0.15, -0.95, 0.78), (0.65, -0.80, 0.70),
     (1.35, -0.45, 0.55), (1.90, -0.22, 0.36), (-0.55, -0.22, 0.50), (0.55, -0.25, 0.55)],
    [(-0.60, -0.30, 0.48), (0.05, -0.70, 0.62), (0.70, -0.35, 0.48), (0.10, -0.20, 0.45)],
]


# ---------------------------------------------------------------- wall mural
SKY_TOP = hexc("3C8FE6")
SKY_MID = hexc("6FB6F2")
SKY_LOW = hexc("CDEBFB")
SKY_HAZE = hexc("E9F7FD")


def hill_curve(xn, base, terms):
    """xn: 0..1 (periodic). terms: (k, amp, phase)."""
    y = np.full_like(xn, base)
    for k, a, ph in terms:
        y += a * np.sin(2 * np.pi * (k * xn + ph))
    return y


def paint_hill(img, X, Y, W, H, curve_y, light_col, mid_col, dark_col, depth_px, seed, slope_curve=None):
    """Paint a hill layer below curve_y(x) (pixels). Soft gradient + slope lighting + crest rim."""
    cy = curve_y[None, :]
    d = Y - cy                       # >0 below the crest
    cov = smoothstep(-1.2, 1.2, d)
    t = smoothstep(0, depth_px, d)
    col = mix(np.broadcast_to(light_col, img.shape).copy(), mid_col, smoothstep(0.0, 0.35, t))
    col = mix(col, dark_col, smoothstep(0.35, 1.0, t))
    # slope lighting: light from upper-left -> slopes rising to the right (dy/dx<0 in image) are lit
    slope = np.gradient(curve_y) if slope_curve is None else slope_curve
    slope = np.clip(slope * 6.0, -1, 1)[None, :]
    near_crest = 1 - smoothstep(0, depth_px * 0.7, d)
    col = mix(col, hexc("F4FFB0"), np.clip(-slope, 0, 1) * near_crest * 0.22)
    col = mix(col, dark_col, np.clip(slope, 0, 1) * near_crest * 0.25)
    # bright painted crest rim
    rim = smoothstep(0.0, 2.0, d) * smoothstep(9.0, 3.0, d)
    col = mix(col, hexc("E8FF9E"), rim * 0.35)
    # paint texture: big soft blotches + brush streaks
    blot = fft_noise(H, W, 120.0, 60.0, seed)
    streak = fft_noise(H, W, 60.0, 5.0, seed + 7)
    col = col * (1.0 + (blot * 0.025 + streak * 0.006))[..., None]
    lay(img, col, cov)


def small_tree(img, X, Y, x, ground_y, size, seed, W, haze=0.0):
    """Little lollipop tree whose trunk base sits at (x, ground_y)."""
    rng = np.random.default_rng(seed)
    trunk_h = size * 0.55
    crown_r = size * 0.62
    ccx = x
    ccy = ground_y - trunk_h - crown_r * 0.55
    dxw = wrapd(X - x, W)
    ext = size * 2.2
    m = (np.abs(dxw) < ext)[0]
    if not m.any():
        return
    cols = np.where(m)[0]
    rows = slice(max(0, int(ccy - crown_r * 2)), min(img.shape[0], int(ground_y + size * 0.6)))
    sub = img[rows][:, cols]
    dx = dxw[rows][:, cols]
    dy = Y[rows][:, cols] - ground_y
    # trunk
    tw = size * 0.10
    trunk = np.maximum(np.abs(dx) - tw * (1 + 0.6 * smoothstep(-size * 0.3, 0, dy)), np.maximum(-(dy + trunk_h + crown_r * 0.2), dy - size * 0.04))
    hz = hexc("B9DDB0")
    lay(sub, mix(mix(hexc("9A6235"), hexc("6E4224"), smoothstep(-tw, tw, dx)), hz, haze), aa(trunk, 1.0))
    # crown: 3 lumps
    cdy = Y[rows][:, cols] - ccy
    lumps = [(0.0, 0.0, 1.0), (-0.55, 0.25, 0.62), (0.55, 0.22, 0.66), (0.0, -0.35, 0.75)]
    d = np.full(dx.shape, 1e9, F)
    for lx, ly, lr in lumps:
        d = np.minimum(d, np.sqrt((dx - lx * crown_r) ** 2 + (cdy - ly * crown_r) ** 2) - lr * crown_r)
    tone = rng.uniform(-0.04, 0.04)
    base = hexc("3FA34A") * (1 + tone)
    lit = np.clip((-(dx + crown_r * 0.35) * 0.7 - (cdy + crown_r * 0.45)) / crown_r, -1.2, 1.2)
    col = mix(np.broadcast_to(base, sub.shape).copy(), hexc("8FDB5E"), smoothstep(0.2, 1.0, lit) * 0.8)
    col = mix(col, hexc("2A7D3C"), smoothstep(0.2, 1.2, -lit) * 0.7)
    col = mix(col, hexc("2A7D3C"), smoothstep(-crown_r * 0.12, 0, d) * 0.35)
    col = mix(col, hz, haze)
    lay(sub, col, aa(d, 1.0))
    img[rows, cols] = sub


def make_wall(W=2048, H=1024):
    X, Y = grid(W, H)
    img = np.zeros((H, W, 3), F)
    yn = Y / H
    # sky gradient
    sky = mix(SKY_TOP, SKY_MID, smoothstep(0.0, 0.32, yn))
    sky = mix(sky, SKY_LOW, smoothstep(0.25, 0.58, yn))
    sky = mix(sky, SKY_HAZE, smoothstep(0.50, 0.64, yn))
    sky *= (1.0 + fft_noise(H, W, 160.0, 60.0, 3) * 0.015 + fft_noise(H, W, 120.0, 7.0, 4) * 0.005)[..., None]
    img[:] = sky
    # soft sun glow in the top-left area (painted, no disc) - keep subtle
    # clouds
    clouds = [
        (190, 250, 78, 0), (690, 160, 58, 1), (1120, 310, 84, 2), (1560, 150, 52, 3), (1880, 360, 46, 1),
    ]
    for cx, cy, s, k in clouds:
        cloud_layer(img, X, Y, cx, cy, s, CLOUD_SHAPES[k], wrap_w=W)

    xn = (X[0] / W).astype(F)
    # far hills (pale, bluish green)
    far = hill_curve(xn, 0.615 * H, [(1, 0.022 * H, 0.10), (3, 0.018 * H, 0.55), (5, 0.010 * H, 0.2), (8, 0.004 * H, 0.7)])
    paint_hill(img, X, Y, W, H, far, hexc("C8F0A0"), hexc("A6DE88"), hexc("86C978"), 0.10 * H, 11)
    # tiny far trees on the far hills
    rng = np.random.default_rng(5)
    for x in [120, 170, 520, 900, 935, 1290, 1640, 1680, 1715]:
        gx = int(x) % W
        small_tree(img, X, Y, x, far[gx] + 5, 15 + rng.uniform(-2, 2), x, W, haze=0.35)
    # mid hills
    mid = hill_curve(xn, 0.70 * H, [(1, 0.030 * H, 0.62), (2, 0.025 * H, 0.15), (4, 0.012 * H, 0.4), (7, 0.004 * H, 0.1)])
    paint_hill(img, X, Y, W, H, mid, hexc("A6E06A"), hexc("7CCB52"), hexc("5AB04A"), 0.12 * H, 21)
    for x in [330, 375, 1150, 1200, 1880]:
        gx = int(x) % W
        small_tree(img, X, Y, x, mid[gx] + 7, 26 + rng.uniform(-3, 3), x + 1, W, haze=0.12)
    # near hills (saturated)
    near = hill_curve(xn, 0.80 * H, [(1, 0.035 * H, 0.35), (2, 0.030 * H, 0.80), (3, 0.020 * H, 0.05), (5, 0.006 * H, 0.3)])
    paint_hill(img, X, Y, W, H, near, hexc("8EDB4E"), hexc("5DC044"), hexc("3D9F3E"), 0.14 * H, 31)
    # front ground band: darkest green at the bottom ~5% to meet the turf
    front = hill_curve(xn, 0.905 * H, [(2, 0.012 * H, 0.6), (3, 0.010 * H, 0.15), (6, 0.004 * H, 0.4)])
    paint_hill(img, X, Y, W, H, front, hexc("6CC948"), hexc("46A83F"), hexc("2F8A37"), 0.05 * H, 41)
    img[:] = mix(img, hexc("2C8236"), smoothstep(0.935, 0.965, yn))
    # global brush texture
    br = brush_texture(H, W, 99, (90.0, 5.0))
    img *= (1.0 + br * 0.005)[..., None]
    return img


# ---------------------------------------------------------------- ceiling
def make_ceiling(N=1024):
    X, Y = grid(N, N)
    img = np.zeros((N, N, 3), F)
    n = fft_noise(N, N, 260.0, 260.0, 51)
    base = mix(hexc("62ACF0"), hexc("80C3F6"), smoothstep(-1.6, 1.6, n))
    base *= (1.0 + fft_noise(N, N, 90.0, 90.0, 52) * 0.008 + fft_noise(N, N, 8.0, 8.0, 53) * 0.004)[..., None]
    img[:] = base
    clouds = [(210, 270, 70, 0), (720, 190, 56, 1), (520, 650, 74, 2), (120, 860, 50, 3), (860, 810, 56, 1),
              (930, 460, 44, 3)]
    for cx, cy, s, k in clouds:
        cloud_layer(img, X, Y, cx, cy, s, CLOUD_SHAPES[k], wrap_w=N, wrap_h=N)
    return img


# ---------------------------------------------------------------- turf
def make_turf(N=1024, seed=7):
    """Short artificial grass fibres, stamped as tapered blades with occlusion; returns (albedo, normal)."""
    rng = np.random.default_rng(seed)
    nb = 52000
    x0 = rng.uniform(0, N, nb)
    y0 = rng.uniform(0, N, nb)
    # brushed patches: blade direction follows a smooth periodic field
    fld = fft_noise(N, N, 160.0, 160.0, seed + 3)
    base_ang = fld[y0.astype(int) % N, x0.astype(int) % N] * 1.4
    ang = base_ang + rng.normal(0, 0.55, nb)
    ln = rng.uniform(9.0, 20.0, nb)
    z = rng.uniform(0, 1, nb)
    tone = rng.uniform(-1, 1, nb)
    hgt = np.zeros((N, N), F)
    t_at = np.zeros((N, N), F)
    tone_at = np.zeros((N, N), F)
    steps = 26
    ca, sa = np.cos(ang), np.sin(ang)
    for i in range(steps):
        t = i / (steps - 1)
        wdt = 1.25 * (1.0 - 0.75 * t)
        for off in (-1.0, 0.0, 1.0):
            px = np.floor(x0 + ca * ln * t - sa * off * wdt * 0.7).astype(np.int64) % N
            py = np.floor(y0 + sa * ln * t + ca * off * wdt * 0.7).astype(np.int64) % N
            v = (0.45 * z + 0.55 * t + 0.02).astype(F)
            np.maximum.at(hgt, (py, px), v)
            win = v >= hgt[py, px] - 1e-6
            t_at[py[win], px[win]] = t
            tone_at[py[win], px[win]] = tone[win]
    covered = (hgt > 0).astype(F)
    # albedo
    low = fft_noise(N, N, 220.0, 220.0, seed + 1)
    patch = smoothstep(-1.6, 1.6, low)
    g_dark = hexc("2F8F35")
    g_mid = mix(hexc("43B23E"), hexc("4FBD43"), patch)
    g_tip = mix(hexc("7AD650"), hexc("8EDD58"), patch)
    col = mix(np.broadcast_to(g_dark, (N, N, 3)).copy(), g_mid, smoothstep(0.0, 0.45, t_at))
    col = mix(col, g_tip, smoothstep(0.45, 1.0, t_at))
    # per-blade hue variation: blue-ish green vs yellow-ish green
    col = mix(col, col * np.array([0.82, 1.0, 1.05], F), np.clip(-tone_at, 0, 1) * 0.6)
    col = mix(col, col * np.array([1.18, 1.04, 0.85], F), np.clip(tone_at, 0, 1) * 0.5)
    col *= (0.88 + 0.2 * hgt)[..., None]
    backing = hexc("1E6B2A")
    col = mix(backing, col, covered)
    alb = blur(col, 0.55)
    # normal map from height (OpenGL convention: green = +V = up in the image)
    hn = blur(hgt, 1.1)
    strength = 4.0
    dhdx = (np.roll(hn, -1, 1) - np.roll(hn, 1, 1)) * 0.5
    dhdv = (np.roll(hn, 1, 0) - np.roll(hn, -1, 0)) * 0.5   # row-1 is "up"
    nx = -dhdx * strength
    ny = -dhdv * strength
    nz = np.ones_like(nx)
    l = np.sqrt(nx * nx + ny * ny + nz * nz)
    nrm = np.stack([nx / l, ny / l, nz / l], -1) * 0.5 + 0.5
    return alb, nrm


# ---------------------------------------------------------------- mural tree (RGBA)
def make_tree(N=1024):
    X, Y = grid(N, N)
    rgb = np.zeros((N, N, 3), F)
    rgb[:] = hexc("3E9C46")          # edge colour for transparent pixels (no dark fringes)
    alpha = np.zeros((N, N), F)

    def paint(col, cov):
        nonlocal alpha
        lay(rgb, col, cov)
        alpha = alpha + (1 - alpha) * cov

    cx = N * 0.5
    ground = N * 0.955
    # ---- trunk with root flare
    dy = Y - ground
    tw = N * 0.042 + N * 0.055 * smoothstep(-N * 0.11, 0, dy) ** 2
    bend = np.sin((Y / N) * 6.0) * N * 0.006
    tdx = X - cx - bend
    trunk = np.maximum(np.abs(tdx) - tw, np.maximum(-(Y - N * 0.45), dy))
    trunk = np.maximum(trunk, np.sqrt(np.maximum(np.abs(tdx) - (tw - N * 0.02), 0) ** 2 + np.maximum(dy + N * 0.02, 0) ** 2) - N * 0.02)
    tcol = mix(hexc("B57E48"), hexc("8C5B31"), smoothstep(-tw, tw, tdx * 1.4))
    tcol = mix(tcol, hexc("6A4123"), smoothstep(tw * 0.3, tw, tdx) * 0.6)
    tcol *= (1.0 + fft_noise(N, N, 2.5, 30.0, 81) * 0.03)[..., None]
    tcol = mix(tcol, hexc("5B3820"), smoothstep(N * 0.66, N * 0.56, Y) * 0.6)   # crown shadow
    paint(tcol, aa(trunk, 1.4))
    # ---- crown: round bush with a scalloped rim
    ccx, ccy, R = cx, N * 0.39, N * 0.335
    Lx, Ly = -0.55, -0.83
    rng = np.random.default_rng(4)
    rim_lumps = []
    n = 13
    for i in range(n):
        a = 2 * np.pi * i / n + rng.uniform(-0.08, 0.08) - np.pi / 2
        rr = R * rng.uniform(0.27, 0.33)
        dist = R - rr * 0.95
        rim_lumps.append((ccx + np.cos(a) * dist, ccy + np.sin(a) * dist * 0.96, rr))
    d = np.sqrt((X - ccx) ** 2 + ((Y - ccy) / 0.96) ** 2) - R * 0.80
    for (px, py, rr) in rim_lumps:
        d = np.minimum(d, np.sqrt((X - px) ** 2 + (Y - py) ** 2) - rr)
    # global ball light
    gx, gy = (X - ccx) / R, (Y - ccy) / R
    glob = gx * Lx + gy * Ly
    # local lump light near the rim
    loc = np.zeros((N, N), F)
    wsum = np.zeros((N, N), F)
    for (px, py, rr) in rim_lumps:
        dd = np.sqrt((X - px) ** 2 + (Y - py) ** 2)
        w = smoothstep(rr * 1.05, rr * 0.4, dd)
        loc += w * (((X - px) * Lx + (Y - py) * Ly) / rr)
        wsum += w
    loc = loc / np.maximum(wsum, 1e-4)
    lw = np.clip(wsum, 0, 1) * smoothstep(R * 0.45, R * 0.75, np.sqrt(gx ** 2 + gy ** 2) * R)
    lit = glob * (1 - lw * 0.5) + loc * lw * 0.5
    ccol = mix(np.broadcast_to(hexc("48B04B"), rgb.shape).copy(), hexc("8EDC5A"), smoothstep(0.05, 0.85, lit))
    ccol = mix(ccol, hexc("C8F27E"), smoothstep(0.7, 1.1, lit) * 0.55)
    ccol = mix(ccol, hexc("2D8743"), smoothstep(0.0, -0.8, lit) * 0.8)
    ccol = mix(ccol, hexc("1F6B3A"), smoothstep(-0.55, -1.2, lit) * 0.55)
    # inner clumps, back (top) to front (bottom): each covers the ones behind it; inner edge is lit
    # top-left and shaded bottom-right, so overlapping clumps read as a painted bush
    clumps = [(-0.30, -0.42, 0.30), (0.22, -0.48, 0.28), (-0.52, 0.02, 0.27), (0.02, -0.08, 0.30),
              (0.52, -0.04, 0.27), (-0.24, 0.36, 0.29), (0.30, 0.34, 0.29)]
    shade_ov = np.zeros((N, N), F)
    light_ov = np.zeros((N, N), F)
    for (ox, oy, r) in sorted(clumps, key=lambda c: c[1]):
        px, py, rr = ccx + ox * R, ccy + oy * R, r * R
        dd = np.sqrt((X - px) ** 2 + (Y - py) ** 2)
        inside = smoothstep(rr + 1.0, rr - 1.0, dd)
        shade_ov *= (1 - inside)
        light_ov *= (1 - inside)
        cosl = ((X - px) * Lx + (Y - py) * Ly) / np.maximum(dd, 1e-3)
        edge = smoothstep(rr * 0.80, rr * 0.97, dd) * inside
        shade_ov += edge * smoothstep(0.0, -0.7, cosl)
        light_ov += smoothstep(rr * 0.70, rr * 0.88, dd) * smoothstep(rr * 0.97, rr * 0.90, dd) * smoothstep(0.1, 0.8, cosl)
    ccol = mix(ccol, hexc("2D8743"), np.clip(shade_ov, 0, 1) * 0.6)
    ccol = mix(ccol, hexc("B9EE78"), np.clip(light_ov, 0, 1) * 0.5)
    ccol = mix(ccol, hexc("2A8040"), smoothstep(-R * 0.04, 0, d) * 0.30)   # painted rim
    ccol *= (1.0 + fft_noise(N, N, 5.0, 5.0, 91) * 0.008 + fft_noise(N, N, 70.0, 70.0, 92) * 0.02)[..., None]
    paint(ccol, aa(d, 1.4))
    return np.concatenate([rgb, alpha[..., None]], -1)


def main():
    os.makedirs(OUT, exist_ok=True)
    # blender: args after "--" (e.g. ... --python textures.py -- wall turf); plain python: argv[1:]
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ([] if "bpy" in sys.modules else sys.argv[1:])
    only = [a for a in args if a in ("wall", "ceiling", "turf", "tree")]
    want = lambda k: not only or k in only
    if want("wall"):
        save_png(os.path.join(OUT, "Mural_Wall.png"), make_wall())
    if want("ceiling"):
        save_png(os.path.join(OUT, "Mural_Ceiling.png"), make_ceiling())
    if want("turf"):
        alb, nrm = make_turf()
        save_png(os.path.join(OUT, "Turf_Albedo.png"), alb)
        save_png(os.path.join(OUT, "Turf_Normal.png"), nrm)
    if want("tree"):
        save_png(os.path.join(OUT, "Mural_Tree.png"), make_tree())


if __name__ == "__main__":
    main()
