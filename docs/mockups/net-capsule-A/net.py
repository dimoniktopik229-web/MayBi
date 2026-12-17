"""Mockups: MayFinder network capsule + monitoring panels, three directions.
Run: python3 -I net.py OUTDIR
"""
import math, random, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter

S = 2
F = '/usr/share/fonts/opentype/inter/Inter-%s.otf'
WHITE = (240, 242, 246)
MUT = (146, 150, 160)
DIM = (98, 102, 112)
PANEL = (20, 21, 25)
CARD = (31, 33, 38)
CARD2 = (38, 40, 46)
DOWN = (110, 214, 226)   # teal: download
UP = (246, 168, 128)     # peach: upload
GOOD = (128, 214, 150)
random.seed(7)


def p(v):
    return int(round(v * S))


def font(w, s):
    return ImageFont.truetype(F % w, p(s))


def text(d, x, y, s, w, size, col=WHITE, anchor='la'):
    d.text((p(x), p(y)), s, font=font(w, size), fill=col, anchor=anchor)


def tw(d, s, w, size):
    return d.textlength(s, font=font(w, size)) / S


def rr(d, box, r, fill=None, outline=None, width=1):
    x0, y0, x1, y1 = box
    d.rounded_rectangle([p(x0), p(y0), p(x1), p(y1)], p(r), fill=fill, outline=outline, width=p(width) if outline else 0)


def mix(c, t, bg):
    return tuple(int(bg[i] + (c[i] - bg[i]) * t) for i in range(3))


def backdrop(w, h):
    img = Image.new('RGB', (p(w), p(h)))
    px = img.load()
    a, b, c = (64, 46, 92), (40, 48, 92), (112, 84, 98)
    for y in range(p(h)):
        for x in range(0, p(w)):
            t = x / p(w)
            u = y / p(h)
            col = [a[i] * (1 - t) + b[i] * t for i in range(3)]
            col = [col[i] * (1 - u * .5) + c[i] * u * .5 for i in range(3)]
            px[x, y] = tuple(int(v) for v in col)
    return img.filter(ImageFilter.GaussianBlur(p(30)))


def shadow(base, box, r, strength=110):
    x0, y0, x1, y1 = box
    m = Image.new('L', base.size, 0)
    ImageDraw.Draw(m).rounded_rectangle([p(x0), p(y0 + 10), p(x1), p(y1 + 14)], p(r), fill=strength)
    m = m.filter(ImageFilter.GaussianBlur(p(18)))
    base.paste((6, 6, 10), (0, 0), m)


def capsule_shape(base, cx, w, h, fill=PANEL, fillet=12, r=None):
    """Capsule hanging from the screen top with a smooth outward fillet, no outline."""
    d = ImageDraw.Draw(base)
    r = h / 2 if r is None else r
    x0, x1 = cx - w / 2, cx + w / 2
    rr(d, (x0, -h, x1, h), r, fill=fill)
    # fillets: fill the corner, then cut a circle
    for side in (-1, 1):
        ex = x0 if side < 0 else x1
        if side < 0:
            d.rectangle([p(ex - fillet), 0, p(ex), p(fillet)], fill=fill)
            d.ellipse([p(ex - 2 * fillet), 0, p(ex), p(2 * fillet)], fill=None)
        else:
            d.rectangle([p(ex), 0, p(ex + fillet), p(fillet)], fill=fill)
    return d


def cut_fillets(base, bg, cx, w, fillet=12):
    x0, x1 = cx - w / 2, cx + w / 2
    for ex, ox in ((x0 - fillet, x0 - 2 * fillet), (x1 + fillet, x1)):
        m = Image.new('L', base.size, 0)
        md = ImageDraw.Draw(m)
        md.ellipse([p(ox), 0, p(ox + 2 * fillet), p(2 * fillet)], fill=255)
        md.rectangle([0, p(fillet), base.size[0], base.size[1]], fill=0)
        md.rectangle([0, 0, p(min(ex, ox + fillet) - fillet), base.size[1]], fill=0) if False else None
        base.paste(bg.crop((0, 0) + base.size), (0, 0), m)


def arrow(d, x, y, up, col, s=7):
    if up:
        pts = [(x, y - s * .55), (x - s * .5, y + s * .1), (x + s * .5, y + s * .1)]
        d.line([(p(x), p(y)), (p(x), p(y + s * .55))], fill=col, width=p(1.6))
    else:
        pts = [(x, y + s * .55), (x - s * .5, y - s * .1), (x + s * .5, y - s * .1)]
        d.line([(p(x), p(y - s * .55)), (p(x), p(y))], fill=col, width=p(1.6))
    d.polygon([(p(a), p(b)) for a, b in pts], fill=col)


def series(n, base, var, seed):
    random.seed(seed)
    v, out = base, []
    for i in range(n):
        v = max(base * .15, v + random.uniform(-var, var))
        if random.random() < .06:
            v += var * 3
        out.append(v)
    return out


def spark(d, box, vals, col, bg, fill=True, width=1.6, top=None):
    x0, y0, x1, y1 = box
    top = max(top or 0, max(vals) * 1.15)
    n = len(vals)
    pts = [(x0 + (x1 - x0) * i / (n - 1), y1 - (y1 - y0) * v / top) for i, v in enumerate(vals)]
    if fill:
        for k in range(12):
            t = k / 12
            poly = [(p(x), p(y + (y1 - y) * t)) for x, y in pts] + [(p(x1), p(y1)), (p(x0), p(y1))]
            d.polygon(poly, fill=mix(col, .16 * (1 - t), bg))
    d.line([(p(x), p(y)) for x, y in pts], fill=col, width=p(width), joint='curve')


def header(d, x, y, w, title, back=True):
    if back:
        d.ellipse([p(x), p(y), p(x + 30), p(y + 30)], fill=CARD2)
        d.line([(p(x + 17), p(y + 9)), (p(x + 11), p(y + 15)), (p(x + 17), p(y + 21))], fill=WHITE, width=p(1.7), joint='curve')
        tx = x + 42
    else:
        tx = x
    text(d, tx, y + 15, title, 'SemiBold', 16, WHITE, 'lm')
    cx = x + w - 15
    for a, b in ((-5, 5), (5, -5)):
        d.line([(p(cx - 5), p(y + 15 + a)), (p(cx + 5), p(y + 15 + b))], fill=MUT, width=p(1.6))


def app_icon(d, x, y, s, hue):
    cols = [(92, 132, 240), (236, 120, 96), (120, 196, 140), (196, 140, 236), (236, 196, 96), (110, 190, 220)]
    c = cols[hue % len(cols)]
    rr(d, (x, y, x + s, y + s), s * .28, fill=c)
    rr(d, (x + s * .28, y + s * .28, x + s * .72, y + s * .72), s * .12, fill=mix(WHITE, .85, c))


def toggle(d, x, y, on, acc=DOWN):
    rr(d, (x, y, x + 34, y + 20), 10, fill=acc if on else (60, 63, 70))
    cx = x + (24 if on else 10)
    d.ellipse([p(cx - 7), p(y + 3), p(cx + 7), p(y + 17)], fill=WHITE if on else (200, 203, 210))


def chevron(d, x, y, col=DIM):
    d.line([(p(x - 3), p(y - 5)), (p(x + 2), p(y)), (p(x - 3), p(y + 5))], fill=col, width=p(1.6), joint='curve')


def ring(d, cx, cy, r, frac, col, bg, w=7):
    d.ellipse([p(cx - r), p(cy - r), p(cx + r), p(cy + r)], outline=mix(WHITE, .1, bg), width=p(w))
    d.arc([p(cx - r), p(cy - r), p(cx + r), p(cy + r)], -90, -90 + 360 * frac, fill=col, width=p(w))


APPS = [('Firefox', '1,2 МБ/с', '84 КБ/с', .82, 1), ('Discord', '96 КБ/с', '12 КБ/с', .18, 3),
        ('Steam', '40 КБ/с', '2 КБ/с', .08, 0), ('Telegram', '6 КБ/с', '1 КБ/с', .02, 5)]
DOWN_S = series(60, 420, 120, 3)
UP_S = [v * .42 + n for v, n in zip(DOWN_S, series(60, 20, 8, 11))]
TOP = max(DOWN_S) * 1.15


def panel_box(base, x, y, w, h, r=26, fill=PANEL):
    shadow(base, (x, y, x + w, y + h), r)
    d = ImageDraw.Draw(base)
    rr(d, (x, y, x + w, y + h), r, fill=fill)
    return d


def label(d, x, y, s):
    text(d, x, y, s, 'SemiBold', 13, (226, 228, 236))


# ---------------------------------------------------------------- variant A
def a_capsule(base, cx):
    w, h = 124, 34
    d = ImageDraw.Draw(base)
    rr(d, (cx - w / 2, -20, cx + w / 2, h), 17, fill=PANEL)
    arrow(d, cx - 40, 11, False, DOWN, 7)
    text(d, cx - 30, 11, '646 Б/с', 'SemiBold', 11, WHITE, 'lm')
    arrow(d, cx - 40, 25, True, UP, 7)
    text(d, cx - 30, 25, '318 Б/с', 'Medium', 11, (196, 200, 208), 'lm')
    spark(d, (cx + 22, 8, cx + 52, 28), DOWN_S[-20:], DOWN, PANEL, width=1.3)


def a_network(base, x, y):
    W, H = 330, 560
    d = panel_box(base, x, y, W, H)
    header(d, x + 16, y + 16, W - 32, 'Интернет')
    # reading card
    cy = y + 62
    rr(d, (x + 14, cy, x + W - 14, cy + 186), 20, fill=CARD)
    text(d, x + 30, cy + 16, 'Ethernet', 'Medium', 12, MUT)
    rr(d, (x + W - 98, cy + 12, x + W - 28, cy + 32), 10, fill=mix(GOOD, .16, CARD))
    d.ellipse([p(x + W - 88), p(cy + 19), p(x + W - 82), p(cy + 25)], fill=GOOD)
    text(d, x + W - 76, cy + 22, 'в сети', 'Medium', 10.5, GOOD, 'lm')
    arrow(d, x + 34, cy + 52, False, DOWN, 9)
    text(d, x + 46, cy + 52, 'Получение', 'Medium', 11, MUT, 'lm')
    text(d, x + 30, cy + 64, '646 Б/с', 'SemiBold', 26)
    arrow(d, x + 180, cy + 52, True, UP, 9)
    text(d, x + 192, cy + 52, 'Отправка', 'Medium', 11, MUT, 'lm')
    text(d, x + 176, cy + 64, '318 Б/с', 'SemiBold', 26)
    spark(d, (x + 28, cy + 104, x + W - 28, cy + 150), DOWN_S, DOWN, CARD, top=TOP)
    spark(d, (x + 28, cy + 104, x + W - 28, cy + 150), UP_S, UP, CARD, fill=False, width=1.3, top=TOP)
    text(d, x + 28, cy + 158, '1 мин назад', 'Medium', 9.5, DIM)
    text(d, x + W - 28, cy + 158, 'сейчас', 'Medium', 9.5, DIM, 'ra')
    # session pills
    sy = cy + 198
    for i, (lab, val, col, up) in enumerate((('За сеанс', '1,9 ГБ', DOWN, False), ('За сеанс', '131 МБ', UP, True))):
        px0 = x + 14 + i * ((W - 28) / 2 + 4)
        rr(d, (px0, sy, px0 + (W - 28) / 2 - 4, sy + 44), 16, fill=CARD)
        arrow(d, px0 + 18, sy + 22, up, col, 8)
        text(d, px0 + 30, sy + 14, lab, 'Medium', 10, MUT)
        text(d, px0 + 30, sy + 26, val, 'SemiBold', 13)
    # apps
    ay = sy + 56
    rr(d, (x + 14, ay, x + W - 14, ay + 206), 20, fill=CARD)
    label(d, x + 30, ay + 14, 'Приложения')
    text(d, x + W - 30, ay + 15, 'сейчас', 'Medium', 10.5, DIM, 'ra')
    for i, (n, dn, upv, share, hue) in enumerate(APPS[:3]):
        ry = ay + 42 + i * 40
        app_icon(d, x + 28, ry, 24, hue)
        text(d, x + 62, ry + 1, n, 'Medium', 12.5)
        rr(d, (x + 62, ry + 20, x + 62 + 120, ry + 24), 2, fill=mix(WHITE, .08, CARD))
        rr(d, (x + 62, ry + 20, x + 62 + 120 * max(share, .04), ry + 24), 2, fill=DOWN)
        text(d, x + W - 30, ry + 2, dn, 'SemiBold', 11.5, WHITE, 'ra')
        text(d, x + W - 30, ry + 16, upv, 'Medium', 10, MUT, 'ra')
    ry = ay + 164
    d.line([(p(x + 28), p(ry - 6)), (p(x + W - 28), p(ry - 6))], fill=mix(WHITE, .06, CARD), width=p(1))
    text(d, x + 28, ry + 10, 'Фоновые службы без трафика · 6', 'Medium', 11, MUT, 'lm')
    chevron(d, x + W - 32, ry + 10)
    text(d, x + W / 2, y + H - 16, 'Учитывается TCP IPv4 · без UDP, QUIC и IPv6', 'Medium', 9.5, DIM, 'mm')


def a_memory(base, x, y):
    W, H = 330, 430
    d = panel_box(base, x, y, W, H)
    header(d, x + 16, y + 16, W - 32, 'Память')
    cy = y + 62
    rr(d, (x + 14, cy, x + W - 14, cy + 150), 20, fill=CARD)
    ring(d, x + 82, cy + 75, 44, .67, (160, 150, 246), CARD, 9)
    text(d, x + 82, cy + 70, '67%', 'SemiBold', 20, WHITE, 'mm')
    text(d, x + 82, cy + 90, 'занято', 'Medium', 10, MUT, 'mm')
    text(d, x + 148, cy + 34, '21,4 ГБ', 'SemiBold', 22)
    text(d, x + 148, cy + 62, 'из 32 ГБ', 'Medium', 12, MUT)
    text(d, x + 148, cy + 92, 'Свободно 10,6 ГБ', 'Medium', 11.5, (200, 204, 212))
    text(d, x + 148, cy + 110, '2 × DDR5 · 6000 МГц', 'Medium', 11, MUT)
    py = cy + 162
    rr(d, (x + 14, py, x + W - 14, py + 196), 20, fill=CARD)
    label(d, x + 30, py + 14, 'Больше всего памяти')
    for i, (n, v, f, hue) in enumerate((('Firefox', '2,2 ГБ', .9, 1), ('Discord', '940 МБ', .4, 3), ('MayBi', '310 МБ', .14, 4), ('Steam', '280 МБ', .12, 0))):
        ry = py + 44 + i * 36
        app_icon(d, x + 28, ry, 22, hue)
        text(d, x + 60, ry + 2, n, 'Medium', 12)
        rr(d, (x + 60, ry + 18, x + 200, ry + 22), 2, fill=mix(WHITE, .08, CARD))
        rr(d, (x + 60, ry + 18, x + 60 + 140 * f, ry + 22), 2, fill=(160, 150, 246))
        text(d, x + W - 30, ry + 6, v, 'SemiBold', 11.5, WHITE, 'ra')


def a_hub(base, x, y):
    W, H = 330, 380
    d = panel_box(base, x, y, W, H)
    header(d, x + 16, y + 16, W - 32, 'Мониторинг', back=False)
    rows = [('CPU', 'Процессор', '23%', (120, 170, 246), True), ('RAM', 'Память', '21,4 ГБ', (160, 150, 246), True),
            ('GPU', 'Видеокарта', '28%', (128, 214, 150), False), ('NET', 'Интернет', '↓ 646 Б/с', DOWN, True),
            ('HDD', 'Диск', '3 МБ/с', (236, 196, 96), False)]
    cy = y + 62
    rr(d, (x + 14, cy, x + W - 14, cy + 270), 20, fill=CARD)
    for i, (code, n, v, col, on) in enumerate(rows):
        ry = cy + 12 + i * 52
        rr(d, (x + 26, ry + 6, x + 60, ry + 40), 11, fill=mix(col, .2, CARD))
        text(d, x + 43, ry + 23, code, 'Bold', 9, col, 'mm')
        text(d, x + 72, ry + 9, n, 'Medium', 12.5)
        text(d, x + 72, ry + 26, v, 'Medium', 11, MUT)
        chevron(d, x + W - 34, ry + 23)
        if i < len(rows) - 1:
            d.line([(p(x + 72), p(ry + 50)), (p(x + W - 26), p(ry + 50))], fill=mix(WHITE, .05, CARD), width=p(1))
    text(d, x + 30, y + H - 30, 'Показывать в Пуске', 'Medium', 12, (210, 214, 222), 'lm')
    text(d, x + W - 30, y + H - 30, 'CPU · RAM · Интернет', 'Medium', 11, MUT, 'rm')


# ---------------------------------------------------------------- variant B
def b_capsule(base, cx):
    w, h = 150, 34
    d = ImageDraw.Draw(base)
    rr(d, (cx - w / 2, -20, cx + w / 2, h), 17, fill=PANEL)
    spark(d, (cx - w / 2 + 16, 24, cx + w / 2 - 16, 31), DOWN_S[-30:], mix(DOWN, .7, PANEL), PANEL, width=1.1)
    arrow(d, cx - 52, 14, False, DOWN, 7)
    text(d, cx - 43, 14, '646', 'SemiBold', 12, WHITE, 'lm')
    arrow(d, cx + 8, 14, True, UP, 7)
    text(d, cx + 17, 14, '318 Б/с', 'SemiBold', 12, WHITE, 'lm')


def b_network(base, x, y):
    W, H = 330, 560
    d = panel_box(base, x, y, W, H)
    header(d, x + 16, y + 16, W - 32, 'Интернет')
    cy = y + 58
    # big chart, edge to edge
    spark(d, (x + 14, cy + 64, x + W - 14, cy + 176), DOWN_S, DOWN, PANEL, top=TOP, width=2)
    spark(d, (x + 14, cy + 64, x + W - 14, cy + 176), UP_S, UP, PANEL, top=TOP, width=1.6)
    for k in range(4):
        gy = cy + 70 + k * 35
        d.line([(p(x + 14), p(gy)), (p(x + W - 14), p(gy))], fill=mix(WHITE, .04, PANEL), width=p(1))
    text(d, x + 22, cy + 6, '646 Б/с', 'SemiBold', 28, DOWN)
    text(d, x + 22, cy + 42, 'получение', 'Medium', 11, MUT)
    text(d, x + W - 22, cy + 6, '318 Б/с', 'SemiBold', 28, UP, 'ra')
    text(d, x + W - 22, cy + 42, 'отправка', 'Medium', 11, MUT, 'ra')
    text(d, x + 22, cy + 182, 'Ethernet · за сеанс ↓ 1,9 ГБ  ↑ 131 МБ', 'Medium', 10.5, DIM)
    # segmented
    sy = cy + 208
    rr(d, (x + 14, sy, x + W - 14, sy + 34), 17, fill=CARD)
    rr(d, (x + 18, sy + 4, x + W / 2, sy + 30), 13, fill=CARD2)
    text(d, x + (x + 18 + x + W / 2) / 2 - x, sy + 17, 'Приложения', 'SemiBold', 11.5, WHITE, 'mm')
    text(d, x + W * .75 - 4, sy + 17, 'Подключение', 'Medium', 11.5, MUT, 'mm')
    ay = sy + 48
    for i, (n, dn, upv, share, hue) in enumerate(APPS):
        ry = ay + i * 50
        rr(d, (x + 14, ry, x + W - 14, ry + 44), 14, fill=CARD)
        app_icon(d, x + 24, ry + 10, 24, hue)
        text(d, x + 58, ry + 9, n, 'Medium', 12.5)
        bw = 110
        rr(d, (x + 58, ry + 28, x + 58 + bw, ry + 32), 2, fill=mix(WHITE, .08, CARD))
        rr(d, (x + 58, ry + 28, x + 58 + bw * max(share, .04), ry + 32), 2, fill=DOWN)
        rr(d, (x + 58 + bw * max(share, .04), ry + 28, x + 58 + bw * max(share, .04) + bw * share * .15 + 3, ry + 32), 2, fill=UP)
        text(d, x + W - 26, ry + 11, '↓ ' + dn, 'SemiBold', 11, WHITE, 'ra')
        text(d, x + W - 26, ry + 26, '↑ ' + upv, 'Medium', 10, MUT, 'ra')
    text(d, x + W / 2, y + H - 16, 'TCP IPv4 · фоновые службы без трафика скрыты', 'Medium', 9.5, DIM, 'mm')


def b_memory(base, x, y):
    W, H = 330, 430
    d = panel_box(base, x, y, W, H)
    header(d, x + 16, y + 16, W - 32, 'Память')
    cy = y + 58
    vals = series(60, 60, 4, 5)
    spark(d, (x + 14, cy + 64, x + W - 14, cy + 160), vals, (160, 150, 246), PANEL, top=100, width=2)
    text(d, x + 22, cy + 6, '21,4 ГБ', 'SemiBold', 28, (180, 170, 250))
    text(d, x + 22, cy + 42, 'занято из 32 ГБ · 67%', 'Medium', 11, MUT)
    sy = cy + 176
    for i, (n, v, f, hue) in enumerate((('Firefox', '2,2 ГБ', .9, 1), ('Discord', '940 МБ', .4, 3), ('MayBi', '310 МБ', .14, 4))):
        ry = sy + i * 50
        rr(d, (x + 14, ry, x + W - 14, ry + 44), 14, fill=CARD)
        app_icon(d, x + 24, ry + 10, 24, hue)
        text(d, x + 58, ry + 9, n, 'Medium', 12.5)
        rr(d, (x + 58, ry + 28, x + 168, ry + 32), 2, fill=mix(WHITE, .08, CARD))
        rr(d, (x + 58, ry + 28, x + 58 + 110 * f, ry + 32), 2, fill=(160, 150, 246))
        text(d, x + W - 26, ry + 22, v, 'SemiBold', 11.5, WHITE, 'rm')


def b_hub(base, x, y):
    W, H = 330, 380
    d = panel_box(base, x, y, W, H)
    header(d, x + 16, y + 16, W - 32, 'Мониторинг', back=False)
    rows = [('Процессор', '23%', (120, 170, 246), series(30, 30, 8, 1)), ('Память', '67%', (160, 150, 246), series(30, 60, 3, 2)),
            ('Видеокарта', '28%', (128, 214, 150), series(30, 25, 10, 4)), ('Интернет', '↓ 646 Б/с', DOWN, DOWN_S[-30:]),
            ('Диск', '3 МБ/с', (236, 196, 96), series(30, 10, 6, 9))]
    for i, (n, v, col, s) in enumerate(rows):
        ry = y + 60 + i * 60
        rr(d, (x + 14, ry, x + W - 14, ry + 54), 16, fill=CARD)
        text(d, x + 28, ry + 12, n, 'Medium', 12)
        text(d, x + 28, ry + 29, v, 'SemiBold', 14, col)
        spark(d, (x + 160, ry + 12, x + W - 46, ry + 44), s, col, CARD, width=1.3)
        chevron(d, x + W - 30, ry + 27)


# ---------------------------------------------------------------- variant C
def c_capsule(base, cx):
    w, h = 176, 30
    d = ImageDraw.Draw(base)
    rr(d, (cx - w / 2, -20, cx + w / 2, h), 15, fill=PANEL)
    d.ellipse([p(cx - 74), p(12), p(cx - 68), p(18)], fill=DOWN)
    text(d, cx - 62, 15, '646 Б/с', 'SemiBold', 11.5, WHITE, 'lm')
    d.ellipse([p(cx + 8), p(12), p(cx + 14), p(18)], fill=UP)
    text(d, cx + 20, 15, '318 Б/с', 'SemiBold', 11.5, WHITE, 'lm')


def tile(d, box, fill=CARD):
    rr(d, box, 18, fill=fill)


def c_network(base, x, y):
    W, H = 330, 560
    d = panel_box(base, x, y, W, H)
    header(d, x + 16, y + 16, W - 32, 'Интернет')
    g = 8
    cw = (W - 28 - g) / 2
    ty = y + 62
    for i, (lab, val, col, up, s) in enumerate((('Получение', '646', DOWN, False, DOWN_S[-24:]), ('Отправка', '318', UP, True, UP_S[-24:]))):
        tx = x + 14 + i * (cw + g)
        tile(d, (tx, ty, tx + cw, ty + 120), mix(col, .1, CARD))
        arrow(d, tx + 20, ty + 22, up, col, 9)
        text(d, tx + 32, ty + 22, lab, 'Medium', 11, (210, 214, 222), 'lm')
        text(d, tx + 16, ty + 38, val, 'SemiBold', 30)
        text(d, tx + 16 + tw(d, val, 'SemiBold', 30) + 4, ty + 54, 'Б/с', 'Medium', 12, MUT)
        bars = s
        top = max(bars) * 1.1
        for k, v in enumerate(bars):
            bx = tx + 16 + k * (cw - 32) / len(bars)
            bh = 26 * v / top
            rr(d, (bx, ty + 106 - bh, bx + (cw - 32) / len(bars) - 2, ty + 106), 1.5, fill=mix(col, .75, CARD))
    sy = ty + 128
    tile(d, (x + 14, sy, x + W - 14, sy + 54))
    text(d, x + 28, sy + 14, 'Ethernet · за сеанс', 'Medium', 10.5, MUT)
    text(d, x + 28, sy + 30, '↓ 1,9 ГБ     ↑ 131 МБ', 'SemiBold', 13)
    rr(d, (x + W - 92, sy + 17, x + W - 28, sy + 37), 10, fill=mix(GOOD, .16, CARD))
    text(d, x + W - 60, sy + 27, 'в сети', 'Medium', 10.5, GOOD, 'mm')
    ay = sy + 62
    label(d, x + 20, ay + 4, 'Кто качает')
    gy = ay + 28
    for i, (n, dn, upv, share, hue) in enumerate(APPS):
        tx = x + 14 + (i % 2) * (cw + g)
        ry = gy + (i // 2) * 92
        tile(d, (tx, ry, tx + cw, ry + 84))
        app_icon(d, tx + 14, ry + 14, 26, hue)
        text(d, tx + 48, ry + 20, n, 'Medium', 12, WHITE)
        text(d, tx + 14, ry + 50, '↓ ' + dn, 'SemiBold', 12, WHITE)
        text(d, tx + 14, ry + 66, '↑ ' + upv, 'Medium', 10.5, MUT)
    text(d, x + W / 2, y + H - 16, 'TCP IPv4 · службы без трафика скрыты', 'Medium', 9.5, DIM, 'mm')


def c_memory(base, x, y):
    W, H = 330, 430
    d = panel_box(base, x, y, W, H)
    header(d, x + 16, y + 16, W - 32, 'Память')
    g = 8
    cw = (W - 28 - g) / 2
    ty = y + 62
    tile(d, (x + 14, ty, x + 14 + cw, ty + 150), mix((160, 150, 246), .1, CARD))
    ring(d, x + 14 + cw / 2, ty + 70, 46, .67, (160, 150, 246), mix((160, 150, 246), .1, CARD), 9)
    text(d, x + 14 + cw / 2, ty + 70, '67%', 'SemiBold', 20, WHITE, 'mm')
    text(d, x + 14 + cw / 2, ty + 134, 'занято', 'Medium', 11, MUT, 'mm')
    tx = x + 14 + cw + g
    tile(d, (tx, ty, tx + cw, ty + 71))
    text(d, tx + 14, ty + 14, 'Используется', 'Medium', 10.5, MUT)
    text(d, tx + 14, ty + 32, '21,4 ГБ', 'SemiBold', 17)
    tile(d, (tx, ty + 79, tx + cw, ty + 150))
    text(d, tx + 14, ty + 93, 'Свободно', 'Medium', 10.5, MUT)
    text(d, tx + 14, ty + 111, '10,6 ГБ', 'SemiBold', 17)
    gy = ty + 160
    for i, (n, v, hue) in enumerate((('Firefox', '2,2 ГБ', 1), ('Discord', '940 МБ', 3), ('MayBi', '310 МБ', 4), ('Steam', '280 МБ', 0))):
        tx = x + 14 + (i % 2) * (cw + g)
        ry = gy + (i // 2) * 74
        tile(d, (tx, ry, tx + cw, ry + 66))
        app_icon(d, tx + 14, ry + 12, 22, hue)
        text(d, tx + 44, ry + 16, n, 'Medium', 12)
        text(d, tx + 14, ry + 42, v, 'SemiBold', 13)


def c_hub(base, x, y):
    W, H = 330, 380
    d = panel_box(base, x, y, W, H)
    header(d, x + 16, y + 16, W - 32, 'Мониторинг', back=False)
    g = 8
    cw = (W - 28 - g) / 2
    rows = [('Процессор', '23%', (120, 170, 246), .23, True), ('Память', '67%', (160, 150, 246), .67, True),
            ('Видеокарта', '28%', (128, 214, 150), .28, False), ('Интернет', '646 Б/с', DOWN, None, True)]
    for i, (n, v, col, f, on) in enumerate(rows):
        tx = x + 14 + (i % 2) * (cw + g)
        ry = y + 62 + (i // 2) * 128
        tile(d, (tx, ry, tx + cw, ry + 120), mix(col, .08, CARD))
        text(d, tx + 14, ry + 14, n, 'Medium', 11.5, (214, 218, 226))
        if f is not None:
            ring(d, tx + cw - 34, ry + 72, 20, f, col, mix(col, .08, CARD), 6)
        else:
            arrow(d, tx + cw - 34, ry + 72, False, col, 14)
        text(d, tx + 14, ry + 58, v, 'SemiBold', 18)
        text(d, tx + 14, ry + 98, 'в Пуске' if on else 'скрыт', 'Medium', 10, col if on else DIM)
    ry = y + 62 + 256
    tile(d, (x + 14, ry, x + W - 14, ry + 46))
    text(d, x + 28, ry + 23, 'Диск', 'Medium', 12, WHITE, 'lm')
    text(d, x + W - 44, ry + 23, '3 МБ/с', 'SemiBold', 12, (236, 196, 96), 'rm')
    chevron(d, x + W - 30, ry + 23)


def compose(name, title, sub, cap, net, mem, hub, out):
    W, H = 1180, 760
    base = backdrop(W, H)
    d = ImageDraw.Draw(base)
    text(d, 40, 30, title, 'Bold', 26)
    text(d, 40, 66, sub, 'Medium', 13.5, (214, 210, 226))
    # fake screen top edge strip for the capsule
    strip = Image.new('RGB', (p(W), p(150)), (0, 0, 0))
    scr = backdrop(W, 150)
    base.paste(scr.crop((0, 0, p(W - 80), p(54))), (p(40), p(100)))
    sub_img = Image.new('RGB', (p(W - 80), p(54)))
    sub_img.paste(scr.crop((0, 0, p(W - 80), p(54))))
    tmp = sub_img
    cap(tmp, (W - 80) / 2)
    base.paste(tmp, (p(40), p(100)))
    d = ImageDraw.Draw(base)
    text(d, 52, 140, 'Капсула', 'Medium', 11, (210, 206, 222))
    net(base, 40, 180)
    mem(base, 425, 180)
    hub(base, 810, 180)
    base = base.resize((W * 2 // 1, H * 2 // 1) if False else (int(W * 1.6), int(H * 1.6)), Image.LANCZOS)
    base.save(out)


if __name__ == '__main__':
    o = sys.argv[1]
    compose('A', 'Вариант A · Мягкий', 'Большие цифры и график за минуту, полоски доли у приложений, фоновые службы свёрнуты.',
            a_capsule, a_network, a_memory, a_hub, o + '/net-A.png')
    compose('B', 'Вариант B · Графики', 'Живой график на всю ширину, цифры прямо на нём, вкладки Приложения / Подключение.',
            b_capsule, b_network, b_memory, b_hub, o + '/net-B.png')
    compose('C', 'Вариант C · Плитки', 'Цветные плитки со столбиками, приложения карточками, кольца на сводке.',
            c_capsule, c_network, c_memory, c_hub, o + '/net-C.png')
