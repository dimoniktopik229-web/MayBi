"""Shared drawing helpers for v3 mockups: canvas, glass, icons."""
import math
from PIL import Image, ImageDraw, ImageFilter, ImageEnhance, ImageFont, ImageChops

F = '/usr/share/fonts/opentype/inter/Inter-%s.otf'
S = 2
SIDEBAR = (25, 25, 24)
PANE = (32, 32, 31)
TEXT = (246, 243, 238)
TEXT2 = (188, 185, 178)
MUTED = (140, 137, 131)
LINE = (52, 52, 50)
SURF = (38, 37, 35)
BORDER = (56, 55, 52)
WALL = Image.open('/home/user/assets/wp/coast.jpg').convert('RGB')
MARK = Image.open('/home/user/assets/maybi-mark.png').convert('RGBA')

PAL = {'peach': (242, 160, 124), 'mint': (112, 214, 178), 'violet': (168, 150, 255)}
A = list(PAL['peach'])


def set_accent(c):
    A[:] = list(c)


def acc(a=None):
    return tuple(A) + ((a,) if a is not None else ())


def mix(c1, c2, t):
    return tuple(int(round(c1[i] + (c2[i] - c1[i]) * t)) for i in range(3))


def acc_dark():
    return mix(tuple(A), (0, 0, 0), 0.22)


def acc_ink():
    return mix(tuple(A), (0, 0, 0), 0.84)


def fnt(weight, size):
    return ImageFont.truetype(F % weight, max(6, int(round(size))))


def rounded_mask(w, h, r):
    m = Image.new('L', (w, h), 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, w - 1, h - 1), r, fill=255)
    return m


def vgrad(w, h, c1, c2):
    top = Image.new('RGB', (1, 2))
    top.putpixel((0, 0), c1); top.putpixel((0, 1), c2)
    return top.resize((w, h), Image.BILINEAR)


def cover(img, w, h, fx=0.5, fy=0.5):
    iw, ih = img.size
    s = max(w / iw, h / ih)
    nw, nh = int(iw * s + 0.5), int(ih * s + 0.5)
    big = img.resize((nw, nh), Image.LANCZOS)
    ox = int(min(max(fx * nw - w / 2, 0), nw - w))
    oy = int(min(max(fy * nh - h / 2, 0), nh - h))
    return big.crop((ox, oy, ox + w, oy + h))


class C:
    """Supersampled canvas in logical units scaled by z."""

    def __init__(self, w, h, z=1.0, bg=PANE):
        self.z = z
        self.k = z * S
        self.W, self.H = w, h
        self.Wb, self.Hb = w / z, h / z
        self.img = Image.new('RGB', (int(w * S), int(h * S)), bg)
        self.d = ImageDraw.Draw(self.img, 'RGBA')

    def p(self, v):
        return int(round(v * self.k))

    def box(self, x, y, w, h):
        return (self.p(x), self.p(y), self.p(x + w), self.p(y + h))

    def rect(self, x, y, w, h, r=0, fill=None, outline=None, width=1):
        self.d.rounded_rectangle(self.box(x, y, w, h), self.p(r), fill=fill, outline=outline,
                                 width=max(1, self.p(width)) if outline else 0)

    def ell(self, x, y, w, h, fill=None, outline=None, width=1):
        self.d.ellipse(self.box(x, y, w, h), fill=fill, outline=outline, width=max(1, self.p(width)) if outline else 0)

    def font(self, size, weight='Medium'):
        return fnt(weight, size * self.k)

    def text(self, x, y, s, size=14, weight='Medium', col=TEXT, anchor='lm'):
        self.d.text((self.p(x), self.p(y)), s, font=self.font(size, weight), fill=col, anchor=anchor)

    def tw(self, s, size=14, weight='Medium'):
        return self.font(size, weight).getlength(s) / self.k

    def line(self, pts, col, width=1.4):
        self.d.line([(self.p(a), self.p(b)) for a, b in pts], fill=col, width=max(1, self.p(width)), joint='curve')

    def paste(self, im, x, y, w=None, h=None):
        im = im.convert('RGBA')
        if w is not None:
            im = im.resize((max(1, self.p(w)), max(1, self.p(h))), Image.LANCZOS)
        self.img.paste(im, (self.p(x), self.p(y)), im)

    def paste_px(self, im, px, py):
        im = im.convert('RGBA')
        self.img.paste(im, (int(px), int(py)), im)

    def final(self):
        return self.img.resize((int(self.W), int(self.H)), Image.LANCZOS)


def shadow(c, x, y, w, h, rad, alpha=90, blur=10, dy=4):
    pad = c.p(blur * 3)
    W, H = c.p(w) + pad * 2, c.p(h) + pad * 2
    m = Image.new('L', (W, H), 0)
    ImageDraw.Draw(m).rounded_rectangle((pad, pad, pad + c.p(w), pad + c.p(h)), c.p(rad), fill=alpha)
    m = m.filter(ImageFilter.GaussianBlur(c.p(blur)))
    blk = Image.new('RGB', (W, H), (0, 0, 0))
    c.img.paste(blk, (c.p(x) - pad, c.p(y + dy) - pad), m)


def glass(c, x, y, w, h, rad, blur=16, light=0.10, dark=0.0, sat=1.25, sheen=0.16, edge=(0.55, 0.14), drop=True):
    """Frosted glass like iOS widgets: blurred backdrop, light veil, top sheen, bright top rim, soft shadow."""
    if drop:
        shadow(c, x, y, w, h, rad, alpha=70, blur=12, dy=6)
    bx0, by0, bx1, by1 = c.box(x, y, w, h)
    pad = c.p(blur * 2)
    big = c.img.crop((bx0 - pad, by0 - pad, bx1 + pad, by1 + pad)).filter(ImageFilter.GaussianBlur(c.p(blur)))
    reg = big.crop((pad, pad, pad + bx1 - bx0, pad + by1 - by0))
    reg = ImageEnhance.Color(reg).enhance(sat)
    if light:
        reg = Image.blend(reg, Image.new('RGB', reg.size, (255, 255, 255)), light)
    if dark:
        reg = Image.blend(reg, Image.new('RGB', reg.size, (10, 12, 16)), dark)
    W, H = reg.size
    if sheen:
        g = Image.new('L', (1, 100))
        for i in range(100):
            g.putpixel((0, i), int(255 * sheen * max(0, 1 - i / 55) ** 1.6))
        g = g.resize((W, H), Image.BILINEAR)
        reg = Image.composite(Image.new('RGB', reg.size, (255, 255, 255)), reg, g)
    m = rounded_mask(W, H, c.p(rad))
    c.img.paste(reg, (bx0, by0), m)
    # rim: bright on top, faint at bottom
    rim = Image.new('L', (W, H), 0)
    ImageDraw.Draw(rim).rounded_rectangle((0, 0, W - 1, H - 1), c.p(rad), outline=255, width=max(1, c.p(1)))
    g = Image.new('L', (1, 2)); g.putpixel((0, 0), int(255 * edge[0])); g.putpixel((0, 1), int(255 * edge[1]))
    g = g.resize((W, H), Image.BILINEAR)
    rim = ImageChops.multiply(rim, g)
    c.img.paste(Image.new('RGB', (W, H), (255, 255, 255)), (bx0, by0), rim)


def logo(c, x, y, size):
    c.paste(MARK, x, y, size, size * MARK.height / MARK.width)


# ---------------- generic app icons (no brands) ----------------
def _sq(W, c1, c2, r=0.24):
    g = vgrad(W, W, c1, c2).convert('RGBA')
    g.putalpha(rounded_mask(W, W, int(W * r)))
    return g


def app_icon(kind, size=88, shape='orig'):
    W = 256
    d = None
    if kind == 'start':
        t = _sq(W, (96, 150, 255), (52, 92, 220)); d = ImageDraw.Draw(t)
        for i, (xx, yy) in enumerate([(64, 64), (136, 64), (64, 136), (136, 136)]):
            d.rounded_rectangle((xx, yy, xx + 56, yy + 56), 14, fill=(255, 255, 255, 235 if i != 1 else 170))
    elif kind == 'files':
        t = Image.new('RGBA', (W, W)); d = ImageDraw.Draw(t)
        d.rounded_rectangle((24, 52, 120, 100), 18, fill=(230, 160, 40))
        d.rounded_rectangle((24, 70, 232, 214), 22, fill=(232, 168, 44))
        d.rounded_rectangle((24, 96, 232, 214), 22, fill=(255, 205, 80))
        d.rounded_rectangle((40, 112, 216, 120), 4, fill=(255, 230, 160))
    elif kind == 'web':
        t = Image.new('RGBA', (W, W)); d = ImageDraw.Draw(t)
        g = vgrad(W, W, (70, 200, 230), (40, 110, 220)).convert('RGBA'); m = Image.new('L', (W, W)); ImageDraw.Draw(m).ellipse((20, 20, 236, 236), fill=255)
        t.paste(g, (0, 0), m); d = ImageDraw.Draw(t)
        for e in [(20, 20, 236, 236), (78, 20, 178, 236), (118, 20, 138, 236)]:
            d.ellipse(e, outline=(255, 255, 255, 200), width=8)
        for yy in (84, 128, 172):
            hw = math.sqrt(max(0, 108 ** 2 - (yy - 128) ** 2))
            d.line((128 - hw + 6, yy, 128 + hw - 6, yy), fill=(255, 255, 255, 200), width=8)
    elif kind == 'mail':
        t = _sq(W, (110, 190, 255), (40, 120, 235)); d = ImageDraw.Draw(t)
        d.rounded_rectangle((50, 76, 206, 180), 14, fill=(255, 255, 255))
        d.line((56, 84, 128, 140, 200, 84), fill=(70, 150, 245), width=10, joint='curve')
    elif kind == 'music':
        t = _sq(W, (255, 110, 130), (225, 50, 90)); d = ImageDraw.Draw(t)
        d.rounded_rectangle((112, 60, 126, 170), 6, fill='white'); d.rounded_rectangle((166, 46, 180, 156), 6, fill='white')
        d.polygon([(112, 60), (180, 46), (180, 80), (112, 94)], fill='white')
        d.ellipse((76, 150, 128, 194), fill='white'); d.ellipse((130, 136, 182, 180), fill='white')
    elif kind == 'photos':
        t = _sq(W, (255, 255, 255), (232, 232, 236)); d = ImageDraw.Draw(t, 'RGBA')
        cols = [(255, 170, 60), (250, 90, 90), (200, 90, 220), (90, 120, 250), (60, 190, 230), (90, 200, 120)]
        for i, col in enumerate(cols):
            a = math.radians(i * 60)
            cx, cy = 128 + 42 * math.cos(a), 128 + 42 * math.sin(a)
            d.ellipse((cx - 38, cy - 38, cx + 38, cy + 38), fill=col + (190,))
    elif kind == 'settings':
        t = _sq(W, (170, 170, 176), (110, 110, 118)); d = ImageDraw.Draw(t)
        for i in range(8):
            a = math.radians(i * 45)
            cx, cy = 128 + 74 * math.cos(a), 128 + 74 * math.sin(a)
            d.ellipse((cx - 22, cy - 22, cx + 22, cy + 22), fill=(235, 235, 240))
        d.ellipse((60, 60, 196, 196), fill=(235, 235, 240)); d.ellipse((100, 100, 156, 156), fill=(125, 125, 132))
    elif kind == 'trash':
        t = Image.new('RGBA', (W, W)); d = ImageDraw.Draw(t, 'RGBA')
        d.rounded_rectangle((62, 60, 194, 82), 10, fill=(220, 225, 232))
        d.polygon([(70, 90), (186, 90), (176, 220), (80, 220)], fill=(200, 208, 218, 230))
        for xx in (102, 128, 154):
            d.line((xx, 108, xx, 200), fill=(150, 160, 175), width=8)
    else:
        raise ValueError(kind)
    if shape != 'orig':
        if kind in ('files', 'web', 'trash'):
            bg = {'files': ((255, 214, 100), (235, 170, 40)), 'web': ((70, 200, 230), (40, 110, 220)), 'trash': ((120, 128, 140), (80, 86, 98))}[kind]
            base = vgrad(W, W, *bg).convert('RGBA')
            small = t.resize((180, 180), Image.LANCZOS)
            base.alpha_composite(small, (38, 38))
            t = base
        m = Image.new('L', (W, W), 0)
        md = ImageDraw.Draw(m)
        if shape == 'circle':
            md.ellipse((0, 0, W - 1, W - 1), fill=255)
        elif shape == 'square':
            md.rounded_rectangle((0, 0, W - 1, W - 1), 22, fill=255)
        else:
            md.rounded_rectangle((0, 0, W - 1, W - 1), 64, fill=255)
        t.putalpha(ImageChops.multiply(t.getchannel('A'), m) if kind not in ('files', 'web', 'trash') else m)
    return t.resize((size, size), Image.LANCZOS)


def render_mode(icon, mode):
    """SwiftUI-like rendering modes: full color, accented (one accent tint), desaturated."""
    if mode == 'full':
        return icon
    a = icon.getchannel('A')
    lum = icon.convert('L')
    if mode == 'mono':
        lum = ImageEnhance.Contrast(lum).enhance(1.1)
        g = Image.merge('RGB', [lum.point(lambda v, j=j: int(40 + (A[j] - 40) * (0.35 + 0.65 * v / 255))) for j in range(3)])
    else:
        g = Image.merge('RGB', [lum.point(lambda v: int(70 + v * 0.62))] * 3)
    out = g.convert('RGBA'); out.putalpha(a)
    return out
