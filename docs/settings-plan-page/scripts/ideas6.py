import sys, math
sys.path.insert(0, '/home/user/mock')
from PIL import Image, ImageDraw, ImageFilter
import previews as P
from ideas import studio, sky, put, txt, ISL, PET, DOCK
from ideas4 import w, h, OR, INK, PANEL
from ideas5 import pill, panel, G, L, CH

WH = (255, 255, 255, 255)
HUES = {'blue': (78, 140, 240), 'teal': (52, 176, 170), 'green': (92, 186, 110), 'amber': (236, 160, 60), 'red': (232, 96, 88),
        'pink': (226, 104, 160), 'purple': (150, 110, 230), 'gray': (120, 126, 136), 'orange': (240, 128, 76)}


def tile(b, x, y, s, hue, g):
    c = HUES[hue]
    t = Image.new('RGBA', (s, s), (0, 0, 0, 0)); d = ImageDraw.Draw(t, 'RGBA')
    for i in range(s):
        k = i / s
        d.line((0, i, s, i), fill=(int(c[0] + (255 - c[0]) * .18 * (1 - k)), int(c[1] + (255 - c[1]) * .18 * (1 - k)), int(c[2] + (255 - c[2]) * .18 * (1 - k)), 255))
    m = Image.new('L', (s, s), 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, s - 1, s - 1), int(s * .28), fill=255)
    t.putalpha(m); d = ImageDraw.Draw(t, 'RGBA')
    q = s / 10; lw = max(2, int(s / 14))
    if g == 'sliders':
        for i, f in enumerate((.35, .65)):
            yy = q * (3.5 + i * 3); d.line((q * 2.5, yy, q * 7.5, yy), fill=WH, width=lw); xx = q * (2.5 + 5 * f); d.ellipse((xx - q, yy - q, xx + q, yy + q), fill=WH)
    elif g == 'star':
        pts = [(s / 2 + math.cos(math.radians(-90 + i * 36)) * (q * 3.4 if i % 2 == 0 else q * 1.5), s / 2 + math.sin(math.radians(-90 + i * 36)) * (q * 3.4 if i % 2 == 0 else q * 1.5)) for i in range(10)]
        d.polygon(pts, fill=WH)
    elif g == 'lock':
        d.rounded_rectangle((q * 3, q * 4.6, q * 7, q * 7.6), q * .6, fill=WH); d.arc((q * 3.7, q * 2.3, q * 6.3, q * 6), 180, 360, fill=WH, width=lw)
    elif g == 'eye':
        d.ellipse((q * 2, q * 3.4, q * 8, q * 6.6), outline=WH, width=lw); d.ellipse((q * 4.1, q * 4.1, q * 5.9, q * 5.9), fill=WH)
    elif g == 'bolt':
        d.polygon([(q * 5.6, q * 2), (q * 3.2, q * 5.4), (q * 4.9, q * 5.4), (q * 4.3, q * 8), (q * 6.8, q * 4.4), (q * 5.1, q * 4.4)], fill=WH)
    elif g == 'moon':
        d.ellipse((q * 2.6, q * 2.6, q * 7.4, q * 7.4), fill=WH); d.ellipse((q * 4, q * 1.8, q * 8.4, q * 6.2), fill=c + (255,))
    elif g == 'grid':
        for i in range(2):
            for j in range(2):
                d.rounded_rectangle((q * (2.6 + i * 2.6), q * (2.6 + j * 2.6), q * (4.6 + i * 2.6), q * (4.6 + j * 2.6)), q * .5, fill=WH)
    elif g == 'search':
        d.ellipse((q * 2.6, q * 2.6, q * 6.2, q * 6.2), outline=WH, width=lw); d.line((q * 5.6, q * 5.6, q * 7.6, q * 7.6), fill=WH, width=lw + 1)
    elif g == 'key':
        d.rounded_rectangle((q * 2, q * 3.2, q * 8, q * 6.8), q, outline=WH, width=lw)
        for i in range(3):
            d.rectangle((q * (3 + i * 1.5), q * 4.4, q * (3.8 + i * 1.5), q * 5.2), fill=WH)
    elif g == 'folder':
        d.rounded_rectangle((q * 2, q * 3.4, q * 8, q * 7.4), q * .6, fill=WH); d.rounded_rectangle((q * 2, q * 2.7, q * 4.8, q * 4), q * .4, fill=WH)
    elif g == 'bell':
        d.pieslice((q * 2.8, q * 2.4, q * 7.2, q * 8.4), 180, 360, fill=WH); d.rectangle((q * 2.8, q * 5.3, q * 7.2, q * 6.6), fill=WH); d.ellipse((q * 4.4, q * 6.8, q * 5.6, q * 8), fill=WH)
    elif g == 'monitor':
        d.rounded_rectangle((q * 2, q * 2.6, q * 8, q * 6.6), q * .5, outline=WH, width=lw); d.line((q * 5, q * 6.6, q * 5, q * 7.6), fill=WH, width=lw); d.line((q * 3.6, q * 7.6, q * 6.4, q * 7.6), fill=WH, width=lw)
    elif g == 'cup':
        d.rounded_rectangle((q * 2.6, q * 3.6, q * 6.4, q * 7.6), q * .8, fill=WH); d.arc((q * 5.6, q * 4.2, q * 7.8, q * 6.6), -90, 90, fill=WH, width=lw)
    elif g == 'wave':
        pts = [(q * (2 + i * .3), s / 2 + math.sin(i * .6) * q * 1.6) for i in range(21)]; d.line(pts, fill=WH, width=lw)
    elif g == 'check':
        d.line((q * 2.8, q * 5.2, q * 4.4, q * 6.8, q * 7.4, q * 3.4), fill=WH, width=lw + 1)
    elif g == 'play':
        d.polygon([(q * 3.6, q * 2.8), (q * 7.4, q * 5), (q * 3.6, q * 7.2)], fill=WH)
    elif g == 'layers':
        for i in range(3):
            yy = q * (3 + i * 1.6); d.polygon([(q * 2, yy + q), (s / 2, yy), (q * 8, yy + q), (s / 2, yy + 2 * q)], outline=WH, fill=None, width=lw)
    elif g == 'corner':
        d.line((q * 2.6, q * 6, q * 2.6, q * 2.6, q * 6, q * 2.6), fill=WH, width=lw + 1); d.ellipse((q * 5.4, q * 5.4, q * 7.4, q * 7.4), fill=WH)
    elif g == 'brush':
        d.line((q * 7.4, q * 2.6, q * 4.4, q * 5.6), fill=WH, width=lw + 1); d.ellipse((q * 2.4, q * 5, q * 5, q * 7.6), fill=WH)
    elif g == 'text':
        txt(d, (s / 2, s / 2), 'Aa', int(s * .42), 'Bold', fill=WH, anchor='mm')
    elif g == 'help':
        txt(d, (s / 2, s / 2), '?', int(s * .55), 'Bold', fill=WH, anchor='mm')
    elif g == 'sound':
        d.polygon([(q * 2.4, q * 4), (q * 3.8, q * 4), (q * 5.4, q * 2.6), (q * 5.4, q * 7.4), (q * 3.8, q * 6), (q * 2.4, q * 6)], fill=WH); d.arc((q * 4.6, q * 3.4, q * 7.6, q * 6.6), -50, 50, fill=WH, width=lw)
    elif g == 'pin':
        d.ellipse((q * 3.4, q * 2.2, q * 6.6, q * 5.4), fill=WH); d.line((q * 5, q * 5.2, q * 5, q * 8), fill=WH, width=lw)
    elif g == 'ai':
        for (cx, cy, r) in ((5, 4.6, 2.2), (7.2, 7.2, 1.1)):
            pts = [(q * cx + math.cos(math.radians(i * 45)) * q * (r if i % 2 == 0 else r * .3), q * cy + math.sin(math.radians(i * 45)) * q * (r if i % 2 == 0 else r * .3)) for i in range(8)]
            d.polygon(pts, fill=WH)
    else:
        d.ellipse((q * 3.6, q * 3.6, q * 6.4, q * 6.4), fill=WH)
    b.alpha_composite(t, (int(x), int(y)))


def row(d, b, y, hue, g, title, right=None, hl=False, x0=40, x1=None):
    x1 = x1 or w - 40
    d.rounded_rectangle((x0, y - 32, x1, y + 32), 16, fill=(58, 46, 38, 255) if hl else (44, 43, 40, 255), outline=OR if hl else None, width=2)
    tile(b, x0 + 16, y - 22, 44, hue, g)
    txt(d, (x0 + 76, y), title, 20, 'SemiBold')
    if right == 'toggle':
        d.rounded_rectangle((x1 - 80, y - 16, x1 - 22, y + 16), 16, fill=OR); d.ellipse((x1 - 54, y - 12, x1 - 26, y + 12), fill=WH)
    elif right == 'off':
        d.rounded_rectangle((x1 - 80, y - 16, x1 - 22, y + 16), 16, fill=(80, 78, 74, 255)); d.ellipse((x1 - 76, y - 12, x1 - 48, y + 12), fill=WH)
    elif right:
        txt(d, (x1 - 24, y), right, 19, 'SemiBold', fill=OR, anchor='rm')


def veil(b, box, color, alpha, r=16):
    lay = Image.new('RGBA', b.size, (0, 0, 0, 0)); ImageDraw.Draw(lay).rounded_rectangle(box, r, fill=color[:3] + (alpha,))
    b.alpha_composite(lay)


def note(d, s, y=None, fill=None, b=None):
    y = y or h - 36
    if b is not None:
        tw = d.textlength(s, font=P.font('Medium', 18)) if hasattr(P, 'font') else len(s) * 9
        veil(b, (28, y - 20, 52 + tw, y + 20), (18, 18, 18), 200, 20)
        d = ImageDraw.Draw(b, 'RGBA'); fill = fill or WH
    txt(d, (40, y), s, 18, fill=fill or G)


def win(d, box, title=True, light=False):
    x0, y0, x1, y1 = box
    d.rounded_rectangle(box, 14, fill=(240, 240, 242, 245) if light else (36, 36, 38, 245), outline=(255, 255, 255, 60), width=2)
    d.rounded_rectangle((x0 + 14, y0 + 14, x0 + (x1 - x0) * .45, y0 + 30), 8, fill=(170, 170, 176, 255) if light else (90, 90, 96, 255))
    for i in range(3):
        if y0 + 50 + i * 26 < y1 - 16:
            d.rounded_rectangle((x0 + 14, y0 + 50 + i * 26, x1 - 30 - i * 30, y0 + 62 + i * 26), 6, fill=(200, 200, 205, 255) if light else (70, 70, 76, 255))


def screen_sky():
    return sky(w, h)


def slider(d, x0, x1, y, f, default=None):
    d.rounded_rectangle((x0, y - 5, x1, y + 5), 5, fill=(70, 68, 64, 255))
    d.rounded_rectangle((x0, y - 5, x0 + (x1 - x0) * f, y + 5), 5, fill=OR)
    if default is not None:
        xd = x0 + (x1 - x0) * default; d.line((xd, y - 14, xd, y + 14), fill=(210, 206, 200, 255), width=3)
    xx = x0 + (x1 - x0) * f; d.ellipse((xx - 13, y - 13, xx + 13, y + 13), fill=WH)
