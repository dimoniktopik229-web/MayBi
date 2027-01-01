"""Catalog badges, sub-page thumbnails and per-row pictograms for v3."""
import math
from PIL import Image, ImageDraw, ImageFilter, ImageChops
from gfx import vgrad, rounded_mask, cover, WALL, A, app_icon, mix

W = 240


def _tile(c1, c2):
    t = vgrad(W, W, c1, c2).convert('RGBA')
    # inner top highlight
    hl = Image.new('RGBA', (W, W), (0, 0, 0, 0))
    ImageDraw.Draw(hl).rounded_rectangle((2, 2, W - 3, W - 3), 56, outline=(255, 255, 255, 60), width=3)
    g = vgrad(W, W, (255, 255, 255), (0, 0, 0)).convert('L')
    hl.putalpha(ImageChops.multiply(hl.getchannel('A'), g))
    t.alpha_composite(hl)
    return t


def _glyph_layer():
    return Image.new('RGBA', (W, W), (0, 0, 0, 0))


def _finish(t, g):
    sh = g.getchannel('A').filter(ImageFilter.GaussianBlur(5)).point(lambda v: v * 0.45)
    blk = Image.new('RGBA', (W, W), (0, 0, 0, 0)); blk.putalpha(sh)
    t.alpha_composite(blk, (0, 5))
    t.alpha_composite(g)
    t.putalpha(ImageChops.multiply(t.getchannel('A'), rounded_mask(W, W, 58)))
    return t


WH = (255, 255, 255, 245)


def badge(kind, size):
    g = _glyph_layer(); d = ImageDraw.Draw(g)
    if kind == 'home':
        t = _tile((120, 118, 112), (70, 68, 64))
        d.polygon([(120, 50), (196, 116), (176, 116), (176, 190), (64, 190), (64, 116), (44, 116)], fill=WH)
        d.rounded_rectangle((104, 140, 136, 190), 6, fill=(90, 88, 84))
    elif kind == 'island':
        t = _tile((112, 118, 255), (62, 66, 196))
        d.rounded_rectangle((56, 46, 184, 92), 23, fill=(10, 10, 14))
        d.ellipse((152, 58, 174, 80), fill=(120, 230, 160))
        d.rounded_rectangle((36, 120, 204, 194), 26, fill=(255, 255, 255, 70), outline=WH, width=6)
        d.rounded_rectangle((56, 134, 92, 170), 10, fill=WH)
        d.rounded_rectangle((104, 140, 186, 150), 5, fill=WH)
        d.rounded_rectangle((104, 162, 160, 172), 5, fill=(255, 255, 255, 150))
    elif kind == 'panels':
        t = _tile((70, 196, 230), (28, 120, 180))
        d.rounded_rectangle((52, 44, 188, 132), 14, fill=(255, 255, 255, 90), outline=WH, width=6)
        d.line((52, 70, 188, 70), fill=WH, width=6)
        d.rounded_rectangle((30, 158, 210, 204), 20, fill=(255, 255, 255, 235))
        for i, col in enumerate([(70, 130, 255), (255, 190, 60), (250, 100, 110), (90, 200, 130)]):
            d.rounded_rectangle((48 + i * 40, 168, 76 + i * 40, 196), 8, fill=col)
    elif kind == 'appearance':
        t = _tile((255, 132, 150), (214, 70, 110))
        d.ellipse((34, 40, 206, 200), fill=WH)
        d.ellipse((134, 132, 176, 174), fill=(0, 0, 0, 0))
        g2 = Image.new('L', (W, W), 0); ImageDraw.Draw(g2).ellipse((132, 130, 178, 176), fill=255)
        g.putalpha(ImageChops.subtract(g.getchannel('A'), g2))
        d = ImageDraw.Draw(g)
        for (cx, cy), col in zip([(82, 96), (124, 72), (166, 92), (78, 146)], [(255, 120, 90), (255, 200, 70), (110, 190, 255), (150, 110, 240)]):
            d.ellipse((cx - 17, cy - 17, cx + 17, cy + 17), fill=col)
    elif kind == 'desktop':
        t = _tile((120, 180, 240), (60, 110, 200))
        d.rounded_rectangle((30, 46, 210, 166), 14, fill=WH)
        scr = cover(WALL, 164, 104, 0.25, 0.55).convert('RGBA'); scr.putalpha(rounded_mask(164, 104, 8))
        g.alpha_composite(scr, (38, 54))
        d.ellipse((168, 62, 190, 84), fill=(255, 226, 170))
        d.rectangle((108, 166, 132, 192), fill=WH)
        d.rounded_rectangle((76, 186, 164, 200), 7, fill=WH)
    elif kind == 'widgets':
        t = _tile((110, 210, 120), (40, 150, 80))
        d.rounded_rectangle((36, 36, 132, 132), 22, fill=WH)
        d.arc((56, 56, 112, 112), 0, 360, fill=(60, 160, 90), width=8); d.line((84, 84, 84, 66), fill=(60, 160, 90), width=7); d.line((84, 84, 98, 92), fill=(60, 160, 90), width=7)
        d.rounded_rectangle((146, 36, 204, 82), 16, fill=(255, 255, 255, 170))
        d.rounded_rectangle((146, 92, 204, 132), 16, fill=(255, 255, 255, 170))
        d.rounded_rectangle((36, 146, 204, 204), 20, fill=(255, 255, 255, 200))
        for i, hgt in enumerate([20, 32, 14, 28, 38, 24, 30]):
            d.rounded_rectangle((60 + i * 20, 190 - hgt, 70 + i * 20, 190), 4, fill=(60, 160, 90))
    elif kind == 'sound':
        t = _tile((255, 170, 70), (230, 100, 40))
        d.rounded_rectangle((44, 96, 84, 146), 8, fill=WH)
        d.polygon([(80, 98), (130, 56), (130, 186), (80, 144)], fill=WH)
        for i, rr in enumerate((36, 62)):
            d.arc((130 - rr, 121 - rr, 130 + rr, 121 + rr), -48, 48, fill=WH, width=12)
    elif kind == 'ai':
        t = _tile((176, 120, 255), (104, 60, 210))

        def star(cx, cy, r, k):
            d.polygon([(cx, cy - r), (cx + k, cy - k), (cx + r, cy), (cx + k, cy + k), (cx, cy + r), (cx - k, cy + k), (cx - r, cy), (cx - k, cy - k)], fill=WH)
        star(110, 130, 74, 16); star(176, 60, 30, 8); star(184, 176, 18, 5)
    elif kind == 'windows':
        t = _tile((90, 150, 255), (40, 90, 220))
        d.rounded_rectangle((34, 48, 206, 192), 16, fill=(255, 255, 255, 80), outline=WH, width=6)
        d.rounded_rectangle((34, 48, 206, 82), 16, fill=WH)
        d.rectangle((34, 68, 206, 82), fill=WH)
        for i in range(3):
            d.ellipse((170 - i * 22, 58, 184 - i * 22, 72), fill=(70, 120, 240))
        for xx, yy in [(54, 100), (130, 100), (54, 146), (130, 146)]:
            d.rounded_rectangle((xx, yy, xx + 56, yy + 34), 6, fill=WH)
    elif kind == 'app':
        t = _tile((150, 150, 156), (82, 82, 90))
        for i in range(8):
            a = math.radians(i * 45 + 22.5)
            cx, cy = 120 + 76 * math.cos(a), 120 + 76 * math.sin(a)
            d.ellipse((cx - 22, cy - 22, cx + 22, cy + 22), fill=WH)
        d.ellipse((50, 50, 190, 190), fill=WH)
        d.ellipse((92, 92, 148, 148), fill=(110, 110, 118))
    elif kind == 'presets':
        t = _tile((120, 118, 112), (70, 68, 64))
        for i, a in enumerate((110, 170, 245)):
            y0 = 60 + i * 36
            d.polygon([(120, y0), (200, y0 + 36), (120, y0 + 72), (40, y0 + 36)], fill=(255, 255, 255, a))
    else:
        raise ValueError(kind)
    return _finish(t, g).resize((size, size), Image.LANCZOS)


# ---------------- sub-page thumbnails: crisp scenes ----------------

def _scene_bg(w, h):
    return cover(WALL, w, h, 0.3, 0.55).convert('RGBA')


def thumb(kind, w, h):
    k = 4
    Wd, Hd = w * k, h * k
    im = _scene_bg(Wd, Hd)
    d = ImageDraw.Draw(im, 'RGBA')
    u = Hd / 30.0

    def win(x0, y0, x1, y1, a=235):
        d.rounded_rectangle((x0, y0, x1, y1), 2.2 * u, fill=(30, 31, 34, a), outline=(255, 255, 255, 80), width=max(1, int(.6 * u)))
        d.rectangle((x0 + .8 * u, y0 + .8 * u, x1 - .8 * u, y0 + 3 * u), fill=(255, 255, 255, 40))
    if kind == 'start':
        d.rectangle((0, Hd - 3.4 * u, Wd, Hd), fill=(16, 16, 18, 230))
        d.rounded_rectangle((Wd / 2 - 1.3 * u, Hd - 2.7 * u, Wd / 2 + 1.3 * u, Hd - .7 * u), .5 * u, fill=(110, 170, 255))
        d.rounded_rectangle((Wd * .27, 3 * u, Wd * .73, Hd - 5 * u), 2.4 * u, fill=(28, 28, 31, 240), outline=(255, 255, 255, 70), width=max(1, int(.6 * u)))
        cols = [(90, 150, 255), (255, 195, 70), (250, 110, 100), (100, 205, 140)]
        for r_ in range(3):
            for c_ in range(4):
                x = Wd * .33 + c_ * Wd * .09
                y = 6 * u + r_ * 5.4 * u
                d.rounded_rectangle((x, y, x + 3.4 * u, y + 3.4 * u), .9 * u, fill=cols[(r_ + c_) % 4])
    elif kind == 'dock':
        d.rounded_rectangle((Wd * .2, Hd - 9 * u, Wd * .8, Hd - 2.4 * u), 3 * u, fill=(255, 255, 255, 70), outline=(255, 255, 255, 140), width=max(1, int(.6 * u)))
        cols = [(90, 150, 255), (255, 195, 70), (70, 190, 230), (250, 100, 120), (170, 170, 178)]
        n = len(cols); span = Wd * .6 - 2 * u; step = span / n
        for i, col in enumerate(cols):
            x = Wd * .2 + u + i * step + (step - 4.6 * u) / 2
            d.rounded_rectangle((x, Hd - 8.1 * u, x + 4.6 * u, Hd - 3.5 * u), 1.2 * u, fill=col)
    elif kind == 'stage':
        for i in range(3):
            y = 4 * u + i * 7.2 * u
            d.rounded_rectangle((2.5 * u, y, 13 * u, y + 6 * u), 1.4 * u, fill=(36, 37, 40, 230), outline=(255, 255, 255, 90 if i else 160), width=max(1, int(.6 * u)))
        win(Wd * .38, 4 * u, Wd * .92, Hd - 4 * u)
    elif kind == 'finder':
        d.rectangle((0, 0, Wd, 3.6 * u), fill=(16, 16, 18, 230))
        for i in range(4):
            d.rounded_rectangle((2 * u + i * 5 * u, 1.3 * u, 5.6 * u + i * 5 * u, 2.3 * u), .5 * u, fill=(255, 255, 255, 170))
        for i, col in enumerate([(120, 220, 150), (255, 255, 255), (110, 180, 255)]):
            x = Wd - 4 * u - i * 3 * u
            d.ellipse((x, 1.1 * u, x + 1.5 * u, 2.6 * u), fill=col)
        win(Wd * .2, 7 * u, Wd * .8, Hd - 3 * u)
    elif kind == 'theme':
        im = vgrad(Wd, Hd, (70, 56, 62), (34, 30, 36)).convert('RGBA'); d = ImageDraw.Draw(im, 'RGBA')
        for i, col in enumerate([(242, 160, 124), (168, 150, 255), (112, 214, 178)]):
            x = Wd * .18 + i * Wd * .23
            d.ellipse((x, Hd * .26, x + Hd * .48, Hd * .74), fill=col)
    elif kind == 'motion':
        im = vgrad(Wd, Hd, (48, 58, 92), (26, 28, 46)).convert('RGBA'); d = ImageDraw.Draw(im, 'RGBA')
        for i in range(4):
            a = 50 + i * 55
            x = Wd * .1 + i * Wd * .15
            d.rounded_rectangle((x, Hd * .28, x + Wd * .3, Hd * .72), 1.6 * u, fill=(255, 255, 255, a // 3), outline=(255, 255, 255, a), width=max(1, int(.5 * u)))
    elif kind == 'glow':
        im = vgrad(Wd, Hd, (28, 24, 22), (18, 17, 16)).convert('RGBA')
        gl = Image.new('RGBA', (Wd, Hd), (0, 0, 0, 0)); gd = ImageDraw.Draw(gl)
        gd.rounded_rectangle((Wd * .08, -Hd * .2, Wd * .92, Hd * .22), 6 * u, fill=tuple(A) + (190,))
        gl = gl.filter(ImageFilter.GaussianBlur(3.5 * u)); im.alpha_composite(gl); d = ImageDraw.Draw(im, 'RGBA')
        d.rounded_rectangle((Wd * .36, 1.5 * u, Wd * .64, 5 * u), 1.8 * u, fill=(10, 10, 12))
        d.rounded_rectangle((Wd * .08, 1.8 * u, Wd * .3, 4.6 * u), 1.4 * u, fill=(10, 10, 12))
    elif kind == 'window':
        d.rounded_rectangle((Wd * .1, 3 * u, Wd * .9, Hd - 3 * u), 2 * u, fill=(32, 32, 31, 225), outline=(255, 255, 255, 80), width=max(1, int(.6 * u)))
        d.rounded_rectangle((Wd * .1, 3 * u, Wd * .32, Hd - 3 * u), 2 * u, fill=(24, 24, 23, 240))
        for i in range(4):
            d.rounded_rectangle((Wd * .14, 6 * u + i * 4.6 * u, Wd * .28, 8 * u + i * 4.6 * u), .8 * u, fill=(255, 255, 255, 110))
            d.rounded_rectangle((Wd * .4, 6 * u + i * 4.6 * u, Wd * .66, 8 * u + i * 4.6 * u), .8 * u, fill=(255, 255, 255, 80))
            d.rounded_rectangle((Wd * .76, 6 * u + i * 4.6 * u, Wd * .84, 8 * u + i * 4.6 * u), 1 * u, fill=tuple(A) if i % 2 == 0 else (90, 88, 84))
    im.putalpha(ImageChops.multiply(im.getchannel('A'), rounded_mask(Wd, Hd, int(2.2 * u))))
    return im.resize((w, h), Image.LANCZOS)


# ---------------- per-row pictograms ----------------
ROWCOL = {'size': (96, 150, 255), 'spacing': (90, 200, 220), 'shape': (255, 140, 150), 'labels': (255, 190, 80),
          'magnify': (176, 130, 255), 'indicator': (110, 210, 140), 'more': (150, 150, 158), 'bg': (100, 180, 255),
          'winprev': (255, 160, 90), 'scale': (242, 160, 124), 'opacity': (120, 190, 255), 'density': (140, 200, 120),
          'wheel': (200, 160, 255), 'prevmode': (255, 150, 120), 'colormode': (255, 120, 160)}


def row_icon(kind, size):
    Wd = 160
    c1 = ROWCOL.get(kind, (150, 150, 158))
    t = vgrad(Wd, Wd, mix(c1, (255, 255, 255), .12), mix(c1, (0, 0, 0), .28)).convert('RGBA')
    g = Image.new('RGBA', (Wd, Wd), (0, 0, 0, 0)); d = ImageDraw.Draw(g)
    w_ = (255, 255, 255, 245); w2 = (255, 255, 255, 150)
    if kind == 'size':
        d.rounded_rectangle((28, 86, 66, 124), 9, fill=w2)
        d.rounded_rectangle((76, 36, 132, 92), 12, fill=w_)
        d.line((52, 76, 78, 50), fill=w_, width=8)
    elif kind == 'spacing':
        d.rounded_rectangle((22, 52, 62, 108), 10, fill=w_); d.rounded_rectangle((98, 52, 138, 108), 10, fill=w_)
        d.line((70, 80, 90, 80), fill=w_, width=7)
        d.polygon([(68, 80), (78, 70), (78, 90)], fill=w_); d.polygon([(92, 80), (82, 70), (82, 90)], fill=w_)
    elif kind == 'shape':
        d.ellipse((24, 30, 84, 90), fill=w2); d.rounded_rectangle((60, 60, 132, 132), 18, fill=w_)
    elif kind == 'labels':
        d.rounded_rectangle((52, 26, 108, 82), 13, fill=w_)
        d.rounded_rectangle((32, 100, 128, 130), 15, fill=w2)
        d.rounded_rectangle((48, 111, 112, 119), 4, fill=(255, 255, 255, 255))
    elif kind == 'magnify':
        d.rounded_rectangle((18, 92, 50, 124), 8, fill=w2)
        d.rounded_rectangle((56, 50, 104, 124), 12, fill=w_)
        d.rounded_rectangle((110, 92, 142, 124), 8, fill=w2)
        d.line((80, 40, 80, 20), fill=w_, width=6); d.polygon([(80, 12), (70, 26), (90, 26)], fill=w_)
    elif kind == 'indicator':
        d.rounded_rectangle((44, 28, 116, 100), 16, fill=w_)
        d.rounded_rectangle((60, 116, 100, 126), 5, fill=w_)
    elif kind == 'more':
        for i, kx in enumerate((100, 56, 86)):
            y = 46 + i * 34
            d.line((30, y, 130, y), fill=w2, width=7); d.ellipse((kx - 12, y - 12, kx + 12, y + 12), fill=w_)
    elif kind == 'bg':
        d.rounded_rectangle((18, 84, 142, 128), 18, fill=(255, 255, 255, 110), outline=w_, width=5)
        for i in range(3):
            d.rounded_rectangle((36 + i * 32, 94, 60 + i * 32, 118), 6, fill=w_)
        d.line((30, 50, 70, 28), fill=w2, width=6); d.line((60, 56, 92, 38), fill=w2, width=6)
    elif kind == 'winprev':
        d.rounded_rectangle((34, 22, 126, 84), 10, fill=w_)
        d.rectangle((40, 30, 120, 40), fill=(0, 0, 0, 0))
        d.polygon([(70, 84), (90, 84), (80, 96)], fill=w_)
        d.rounded_rectangle((24, 108, 136, 136), 12, fill=w2)
    elif kind == 'scale':
        f = None
        d.rounded_rectangle((22, 30, 138, 130), 14, outline=w_, width=7)
        d.polygon([(46, 112), (66, 52), (86, 112), (76, 112), (66, 80), (56, 112)], fill=w_)
        d.polygon([(92, 112), (106, 72), (120, 112), (113, 112), (106, 92), (99, 112)], fill=w2)
    elif kind == 'opacity':
        for i in range(4):
            for j in range(4):
                if (i + j) % 2 == 0:
                    d.rectangle((30 + i * 25, 30 + j * 25, 55 + i * 25, 55 + j * 25), fill=w2)
        d.rectangle((80, 30, 130, 130), fill=w_)
    elif kind == 'density':
        for i in range(4):
            d.rounded_rectangle((28, 30 + i * 28, 132, 44 + i * 28), 6, fill=w_ if i % 2 == 0 else w2)
    elif kind == 'wheel':
        d.rounded_rectangle((48, 22, 112, 138), 32, outline=w_, width=8)
        d.rounded_rectangle((74, 42, 86, 72), 6, fill=w_)
    elif kind == 'prevmode':
        d.rounded_rectangle((20, 34, 140, 104), 12, fill=w2)
        d.rounded_rectangle((20, 112, 140, 128), 6, fill=w_)
    elif kind == 'colormode':
        d.pieslice((24, 24, 136, 136), 90, 210, fill=(255, 255, 255, 255))
        d.pieslice((24, 24, 136, 136), 210, 330, fill=(255, 255, 255, 170))
        d.pieslice((24, 24, 136, 136), 330, 450, fill=(255, 255, 255, 90))
    sh = g.getchannel('A').filter(ImageFilter.GaussianBlur(4)).point(lambda v: v * .35)
    blk = Image.new('RGBA', (Wd, Wd), (0, 0, 0, 0)); blk.putalpha(sh)
    t.alpha_composite(blk, (0, 4)); t.alpha_composite(g)
    t.putalpha(rounded_mask(Wd, Wd, 40))
    return t.resize((size, size), Image.LANCZOS)
