"""Preview scenes built from the real build's pictures (2x, 1816x454)."""
import sys
sys.path.insert(0, '/home/user/mock')
from PIL import Image, ImageDraw, ImageFilter, ImageFont
from gfx import cover, WALL, rounded_mask

SH = '/home/claude/shots/after19/'
W, H = 1816, 454
F = '/usr/share/fonts/opentype/inter/Inter-%s.otf'


def font(w, s):
    return ImageFont.truetype(F % w, int(s))


def card(name):
    im = Image.open(SH + name).convert('RGB').crop((297, 151, 1205, 378))
    return im.resize((W, H), Image.LANCZOS).convert('RGBA')


def sky(fx=.42, fy=.62):
    return cover(WALL, W, H, fx, fy).convert('RGBA')


def sprite(name, box, pad=6, feather=5):
    """Real element cut from a build picture (card coords, 1x). Edges fade into whatever is under them."""
    x0, y0, x1, y1 = box
    im = Image.open(SH + name).convert('RGB').crop((297 + x0 - pad, 151 + y0 - pad, 297 + x1 + pad, 151 + y1 + pad))
    im = im.resize((im.width * 2, im.height * 2), Image.LANCZOS).convert('RGBA')
    m = Image.new('L', im.size, 0)
    ImageDraw.Draw(m).rounded_rectangle((pad * 2, pad * 2, im.width - pad * 2, im.height - pad * 2), 16, fill=255)
    im.putalpha(m.filter(ImageFilter.GaussianBlur(feather)))
    return im


def dark_cut(name, box, thr=95, close=25):
    """Cut a dark MayBi surface (island, panel, dock) out of the sky by its darkness; holes such as text are closed."""
    x0, y0, x1, y1 = box
    im = Image.open(SH + name).convert('RGB').crop((297 + x0, 151 + y0, 297 + x1, 151 + y1))
    im = im.resize((im.width * 2, im.height * 2), Image.LANCZOS)
    lum = im.convert('L')
    m = lum.point(lambda v: 255 if v < thr else 0)
    m = m.filter(ImageFilter.MaxFilter(close)).filter(ImageFilter.MinFilter(close))
    m = m.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(1.2))
    out = im.convert('RGBA'); out.putalpha(m)
    return out


def island():  # closed island with Spark, as it looks now
    return dark_cut('Layout.jpg', (270, 47, 660, 104))


def chip(d, x, y, text, col=(242, 160, 124, 255), size=22):
    f = font('SemiBold', size)
    tw = d.textlength(text, font=f)
    d.rounded_rectangle((x, y, x + tw + 32, y + 40), 20, fill=(20, 20, 20, 205), outline=col, width=2)
    d.text((x + 16 + tw / 2, y + 20), text, font=f, fill=col, anchor='mm')
    return tw + 32


def cursor(d, x, y, s=1.6):
    pts = [(0, 0), (0, 17), (4.5, 13), (8, 20), (10.5, 19), (7, 12), (13, 12)]
    d.polygon([(x + a * s, y + b * s) for a, b in pts], fill=(255, 255, 255, 255), outline=(20, 20, 20, 255))


def window(base, box, title='Документ — Редактор', r=14, light=True):
    """A plain app window of the person's own (not a MayBi element)."""
    x0, y0, x1, y1 = box
    sh = Image.new('RGBA', base.size, (0, 0, 0, 0))
    ImageDraw.Draw(sh).rounded_rectangle((x0, y0 + 8, x1, y1 + 8), r, fill=(0, 0, 0, 110))
    base.alpha_composite(sh.filter(ImageFilter.GaussianBlur(14)))
    d = ImageDraw.Draw(base, 'RGBA')
    bg, bar, ink, line = ((246, 246, 248), (232, 233, 237), (60, 62, 68), (214, 215, 220)) if light else ((36, 38, 42), (46, 48, 53), (210, 212, 216), (64, 66, 72))
    d.rounded_rectangle(box, r, fill=bg + (255,))
    d.rectangle((x0, y0 + (0 if r == 0 else r), x1, y0 + 44), fill=bar + (255,))
    d.rounded_rectangle((x0, y0, x1, y0 + 44), r, fill=bar + (255,))
    d.text((x0 + 22, y0 + 24), title, font=font('Medium', 19), fill=ink + (255,), anchor='lm')
    for i, k in enumerate(('—', '▢', '✕')):
        d.text((x1 - 110 + i * 40, y0 + 24), k, font=font('Regular', 19), fill=ink + (255,), anchor='mm')
    for i in range(7):
        w = [0.62, 0.8, 0.55, 0.7, 0.4, 0.66, .5][i]
        d.rounded_rectangle((x0 + 70, y0 + 96 + i * 30, x0 + 70 + (x1 - x0) * .42 * w, y0 + 106 + i * 30), 5, fill=line)
    return d
