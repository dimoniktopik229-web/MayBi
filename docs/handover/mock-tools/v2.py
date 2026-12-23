import sys, math
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, '/home/user/mock')
from common import ref as _ref, F, SIDEBAR, PANE, TEXT, TEXT2, MUTED, ACCENT, LINE, rounded
from badges import badge, scene_thumb

S = 2
WW, WH = 1230, 750
REFIMG = _ref()
SURF = (38, 37, 35)
SURF2 = (44, 43, 40)
BORDER = (58, 57, 54)


def fnt(weight, size):
    return ImageFont.truetype(F % weight, max(6, int(round(size))))


def cover(img, w, h, fy=0.5):
    iw, ih = img.size
    s = max(w / iw, h / ih)
    nw, nh = int(iw * s + 0.5), int(ih * s + 0.5)
    big = img.resize((nw, nh), Image.LANCZOS)
    ox = (nw - w) // 2
    oy = int(min(max(fy * nh - h / 2, 0), nh - h))
    return big.crop((ox, oy, ox + w, oy + h)), s, ox, oy


class R:
    def __init__(self, z):
        self.z = z
        self.k = z * S
        self.img = Image.new('RGB', (WW * S, WH * S), PANE)
        self.d = ImageDraw.Draw(self.img, 'RGBA')
        self.Wb = WW / z
        self.Hb = WH / z

    def p(self, v):
        return int(round(v * self.k))

    def box(self, x, y, w, h):
        return (self.p(x), self.p(y), self.p(x + w), self.p(y + h))

    def rect(self, x, y, w, h, r=0, fill=None, outline=None, width=1):
        self.d.rounded_rectangle(self.box(x, y, w, h), self.p(r), fill=fill, outline=outline,
                                 width=max(1, self.p(width)) if outline else 0)

    def font(self, size, weight='Medium'):
        return fnt(weight, size * self.k)

    def text(self, x, y, s, size=14, weight='Medium', col=TEXT, anchor='lm'):
        self.d.text((self.p(x), self.p(y)), s, font=self.font(size, weight), fill=col, anchor=anchor)

    def tw(self, s, size=14, weight='Medium'):
        return self.font(size, weight).getlength(s) / self.k

    def line(self, pts, col, width=1.4):
        self.d.line([(self.p(a), self.p(b)) for a, b in pts], fill=col, width=max(1, self.p(width)), joint='curve')

    def paste(self, im, x, y, w, h):
        im = im.convert('RGBA').resize((max(1, self.p(w)), max(1, self.p(h))), Image.LANCZOS)
        self.img.paste(im, (self.p(x), self.p(y)), im)

    def refcrop(self, box, x, y, w, h):
        self.paste(REFIMG.crop(box), x, y, w, h)

    def final(self):
        return self.img.convert('RGB').resize((WW, WH), Image.LANCZOS)


# ---------- small drawn icons ----------

def ic_chevron(r, x, y, down=False, col=MUTED, k=4):
    if down:
        r.line([(x - k, y - k / 2), (x, y + k / 2), (x + k, y - k / 2)], col)
    else:
        r.line([(x - k / 2, y - k), (x + k / 2, y), (x - k / 2, y + k)], col)


def ic_compare(r, x, y, col):
    r.rect(x - 7, y - 6, 14, 12, 2, outline=col, width=1.4)
    r.line([(x, y - 9), (x, y + 9)], col)


def ic_shrink(r, x, y, col):
    r.line([(x - 7, y - 2), (x, y - 7), (x + 7, y - 2)], col)
    r.line([(x - 7, y + 6), (x, y + 1), (x + 7, y + 6)], col)


def ic_expand(r, x, y, col):
    r.line([(x - 7, y + 2), (x, y + 7), (x + 7, y + 2)], col)
    r.line([(x - 7, y - 6), (x, y - 1), (x + 7, y - 6)], col)


def ic_full(r, x, y, col):
    a = 7
    for sx in (-1, 1):
        for sy in (-1, 1):
            r.line([(x + sx * a, y + sy * (a - 4)), (x + sx * a, y + sy * a), (x + sx * (a - 4), y + sy * a)], col)


def ic_pin(r, x, y, col):
    r.line([(x - 5, y - 7), (x + 5, y - 7)], col)
    r.line([(x - 4, y - 7), (x - 5, y + 1), (x + 5, y + 1), (x + 4, y - 7)], col)
    r.line([(x, y + 1), (x, y + 8)], col)


# ---------- sidebar ----------
GROUPS = [('island', 'Остров и капсулы'), ('panels', 'Панели и окна'), ('appearance', 'Оформление'),
          ('desktop', 'Рабочий стол'), ('widgets', 'Виджеты и инструменты'), ('sound', 'Звук и уведомления'),
          ('ai', 'May Ai'), ('windows', 'Windows'), ('app', 'Приложение')]
CHILDREN = {'panels': [('start', 'Пуск MayBi'), ('dock', 'MayDock'), ('stage', 'MayStage'), ('finder', 'MayFinder')],
            'appearance': [('theme', 'Тема и цвета'), ('motion', 'Анимации'), ('glow', 'Свечение'), ('window', 'Окно настроек')]}


def child_thumb(key, w, h):
    if key in ('start', 'dock', 'stage', 'finder'):
        return scene_thumb(key, w, h)
    k = 3
    W, H = w * k, h * k
    from common import gradient
    if key == 'theme':
        g = gradient(W, H, (90, 60, 70), (40, 30, 40)).convert('RGBA'); d = ImageDraw.Draw(g, 'RGBA')
        for i, c in enumerate([(242, 160, 124), (150, 130, 255), (110, 210, 190)]):
            d.ellipse((W * .15 + i * W * .25, H * .25, W * .15 + i * W * .25 + H * .5, H * .75), fill=c)
    elif key == 'motion':
        g = gradient(W, H, (50, 60, 90), (28, 30, 46)).convert('RGBA'); d = ImageDraw.Draw(g, 'RGBA')
        for i in range(4):
            a = 60 + i * 50
            d.rounded_rectangle((W * .15 + i * W * .12, H * .3, W * .15 + i * W * .12 + W * .3, H * .7), 6, fill=(255, 255, 255, a // 3), outline=(255, 255, 255, a), width=2)
    elif key == 'glow':
        g = gradient(W, H, (30, 26, 24), (20, 18, 18)).convert('RGBA'); d = ImageDraw.Draw(g, 'RGBA')
        for i in range(14, 0, -1):
            d.ellipse((W / 2 - i * 9, -i * 4, W / 2 + i * 9, i * 5 + 4), fill=(242, 160, 124, 22))
        d.rounded_rectangle((W * .4, 6, W * .6, 14), 4, fill=(12, 12, 14))
    else:  # window
        g = gradient(W, H, (40, 40, 38), (28, 28, 27)).convert('RGBA'); d = ImageDraw.Draw(g, 'RGBA')
        d.rounded_rectangle((W * .12, H * .15, W * .88, H * .85), 6, fill=(32, 32, 31), outline=(90, 90, 88), width=2)
        d.rectangle((W * .12, H * .15, W * .34, H * .85), fill=(25, 25, 24))
        d.rounded_rectangle((W * .42, H * .3, W * .8, H * .42), 3, fill=(242, 160, 124))
    return rounded(g.convert('RGB'), 6 * k).resize((w, h), Image.LANCZOS)


def sidebar(r, open_group, active_child, rail=False):
    sw = 72 if rail else 264
    r.rect(0, 0, sw, r.Hb, 0, fill=SIDEBAR)
    r.line([(sw, 0), (sw, r.Hb)], (44, 44, 42), 1)
    # logo
    r.refcrop((16, 12, 48, 46), 18, 13, 32, 34)
    if not rail:
        r.text(58, 30, 'MayBi', 16.5, 'SemiBold')
        r.text(58 + r.tw('MayBi', 16.5, 'SemiBold') + 7, 30, 'Настройки', 13.5, 'Regular', TEXT2)
        r.rect(16, 58, 232, 36, 8, fill=(33, 33, 31), outline=(56, 55, 52))
        r.refcrop((26, 68, 44, 86), 26, 67, 18, 18)
        r.text(52, 76, 'Найти настройку', 13.5, 'Regular', TEXT2)
        r.rect(194, 66, 46, 20, 5, fill=(44, 44, 41))
        r.text(217, 76, 'Ctrl K', 10.5, 'Medium', TEXT2, 'mm')
    else:
        r.rect(16, 58, 40, 36, 8, fill=(33, 33, 31), outline=(56, 55, 52))
        r.refcrop((26, 68, 44, 86), 27, 67, 18, 18)
    y = 120
    r.refcrop((22, 115, 46, 139), 22 if not rail else 24, y - 12, 24, 24)
    if not rail:
        r.text(56, y, 'Главная', 14)
    y += 44
    for key, name in GROUPS:
        op = key == open_group
        if rail:
            if y + 24 > r.Hb - 70:
                break
            if op:
                r.rect(12, y - 20, 48, 40, 10, fill=(44, 42, 39), outline=ACCENT, width=1.2)
            r.paste(badge(key, 64), 20, y - 16, 32, 32)
            y += 46
            continue
        r.paste(badge(key, 64), 18, y - 14, 28, 28)
        r.text(56, y, name, 14, 'SemiBold' if op else 'Medium', TEXT)
        ic_chevron(r, 240, y, down=op)
        y += 40
        if op:
            top = y - 16
            for ck, cname in CHILDREN[open_group]:
                act = ck == active_child
                if act:
                    r.rect(33, y - 11, 3, 22, 1.5, fill=ACCENT)
                r.paste(child_thumb(ck, 108, 72), 52, y - 11, 33, 22)
                if act:
                    r.rect(51, y - 12, 35, 24, 5, outline=ACCENT, width=1.2)
                r.text(96, y, cname, 13.5, 'SemiBold' if act else 'Medium', ACCENT if act else TEXT2)
                y += 34
            r.line([(34.5, top), (34.5, y - 22)], LINE, 1)
            y += 4
    # presets
    by = r.Hb - 66
    r.line([(0, by), (sw, by)], (44, 44, 42), 1)
    r.refcrop((22, 704, 46, 728), 22 if not rail else 24, by + 21, 24, 24)
    if not rail:
        r.text(56, by + 33, 'Пресеты', 14, 'SemiBold')
        ic_chevron(r, 236, by + 33, down=True)
    return sw


# ---------- controls ----------

def toggle(r, x, y, on=True, hit=False):
    if hit:
        r.d.rounded_rectangle(r.box(x - 12, y - 18, 64, 36), r.p(12), outline=ACCENT + (150,), width=max(1, r.p(1)))
    r.rect(x, y - 10, 40, 20, 10, fill=ACCENT if on else (70, 68, 64))
    cx = x + 30 if on else x + 10
    r.d.ellipse(r.box(cx - 7, y - 7, 14, 14), fill=(40, 30, 26) if on else (220, 216, 210))


def arc_gauge(r, cx, cy, rad, v, value, unit, thick=9):
    a0, sweep = 135, 270
    bb = r.box(cx - rad, cy - rad, rad * 2, rad * 2)
    w = max(1, r.p(thick))
    r.d.arc(bb, a0, a0 + sweep, fill=(62, 60, 57), width=w)
    steps = 80
    end = a0 + sweep * v
    for i in range(steps):
        t0 = a0 + (end - a0) * i / steps
        t1 = a0 + (end - a0) * (i + 1) / steps + 0.6
        t = i / steps
        col = tuple(int((214, 120, 86)[j] + (ACCENT[j] + 13 - (214, 120, 86)[j]) * t) for j in range(3))
        col = tuple(min(255, c) for c in col)
        r.d.arc(bb, t0, t1, fill=col, width=w)
    import random
    rnd = random.Random(int(v * 1000))
    for _ in range(int(40 * v) + 4):  # sparkles
        a = math.radians(rnd.uniform(a0, end))
        rr = rad - thick / 2 + rnd.uniform(-thick / 2.6, thick / 2.6)
        px, py = cx + rr * math.cos(a), cy + rr * math.sin(a)
        s = rnd.uniform(0.4, 1.0)
        r.d.ellipse(r.box(px - s / 2, py - s / 2, s, s), fill=(255, 236, 222, 210))
    for ang in (a0,):
        a = math.radians(ang)
        px, py = cx + (rad - thick / 2) * math.cos(a), cy + (rad - thick / 2) * math.sin(a)
        r.d.ellipse(r.box(px - thick / 2, py - thick / 2, thick, thick), fill=(214, 120, 86))
    a = math.radians(a0 + sweep)
    px, py = cx + (rad - thick / 2) * math.cos(a), cy + (rad - thick / 2) * math.sin(a)
    r.d.ellipse(r.box(px - thick / 2, py - thick / 2, thick, thick), fill=(62, 60, 57))
    a = math.radians(end)
    px, py = cx + (rad - thick / 2) * math.cos(a), cy + (rad - thick / 2) * math.sin(a)
    r.d.ellipse(r.box(px - thick * .85, py - thick * .85, thick * 1.7, thick * 1.7), fill=(246, 243, 238), outline=(32, 32, 31), width=r.p(2))
    r.text(cx, cy - 3, value, rad * 0.52, 'Bold', TEXT, 'mm')
    r.text(cx, cy + rad * 0.36, unit, 11, 'Medium', TEXT2, 'mm')


def pill_slider(r, x, y, w, label, val_txt, v, h=30):
    r.rect(x, y, w, h, h / 2, fill=(44, 43, 40))
    r.rect(x, y, max(h, w * v), h, h / 2, fill=(122, 82, 64))
    r.rect(x + max(h, w * v) - 4, y + 6, 3, h - 12, 1.5, fill=(250, 214, 196))
    r.text(x + 13, y + h / 2, label, 12.5, 'Medium', TEXT)
    r.text(x + w - 13, y + h / 2, val_txt, 12.5, 'SemiBold', TEXT, 'rm')


def segmented(r, x, y, opts, sel, h=32, size=12.5):
    ws = [r.tw(o, size) + 26 for o in opts]
    total = sum(ws) + 4 * (len(opts) - 1) + 8
    r.rect(x, y, total, h + 8, (h + 8) / 2, fill=(37, 36, 34), outline=(52, 51, 48))
    cx = x + 4
    for o, w in zip(opts, ws):
        if o == sel:
            r.d.rounded_rectangle(r.box(cx, y + 4, w, h), r.p(h / 2), fill=ACCENT + (30,), outline=ACCENT, width=max(1, r.p(1.2)))
        r.text(cx + w / 2, y + 4 + h / 2, o, size, 'SemiBold' if o == sel else 'Medium', ACCENT if o == sel else TEXT2, 'mm')
        cx += w + 4
    return total


def seg_width(r, opts, size=12.5):
    return sum(r.tw(o, size) + 26 for o in opts) + 4 * (len(opts) - 1) + 8


# ---------- preview ----------
PREV_SRC = REFIMG.crop((298, 165, 1197, 407))
DOCK = (276, 144, 621, 215)


def preview(r, x, y, w, h, mode, focus_label, focus):
    pw, ph = r.p(w), r.p(h)
    fy = 0.5 if (mode == 'full' and h >= 200) else (DOCK[1] + DOCK[3]) / 2 / PREV_SRC.size[1]
    im, s, ox, oy = cover(PREV_SRC, pw, ph, fy)
    im = im.convert('RGBA')
    d = ImageDraw.Draw(im, 'RGBA')

    def m(xx, yy):
        return xx * s - ox, yy * s - oy
    if focus == 'size':
        x0, y0 = m(294, 160); x1, y1 = m(333, 200)
        d.rounded_rectangle((x0 - 4, y0 - 4, x1 + 4, y1 + 4), 10 * S, outline=ACCENT, width=2 * S)
        f = fnt('SemiBold', 11 * r.k)
        lx, ly = (x0 + x1) / 2, y0 - 18 * r.k
        tw = f.getlength('44 пкс') + 14 * r.k
        d.rounded_rectangle((lx - tw / 2, ly - 10 * r.k, lx + tw / 2, ly + 10 * r.k), 10 * r.k, fill=(20, 20, 22, 220))
        d.text((lx, ly), '44 пкс', font=f, fill=ACCENT, anchor='mm')
    if focus == 'spacing':
        pass
    if focus == 'magnify':
        # enlarge the firefox icon and neighbours to show the wave
        for (sx0, sx1, k) in [(392, 438, 1.45), (338, 386, 1.18), (444, 492, 1.18)]:
            a, b = m(sx0, 150); c, e = m(sx1, 206)
            crop = im.crop((int(a), int(b), int(c), int(e)))
            nw, nh = int(crop.width * k), int(crop.height * k)
            big = crop.resize((nw, nh), Image.LANCZOS)
            im.alpha_composite(big, (int((a + c) / 2 - nw / 2), int(e - nh - 4 * r.k)))
    im = rounded(im.convert('RGB'), r.p(14))
    r.img.paste(im, (r.p(x), r.p(y)), im)
    # focus chip
    f = r.font(12, 'Medium')
    chip_w = r.tw(focus_label, 12) + 34
    r.d.rounded_rectangle(r.box(x + 12, y + 12, chip_w, 28), r.p(14), fill=(18, 18, 20, 175), outline=(255, 255, 255, 45), width=max(1, r.p(1)))
    r.d.ellipse(r.box(x + 23, y + 23, 6, 6), fill=ACCENT)
    r.text(x + 35, y + 26, focus_label, 12, 'Medium', TEXT)
    # glass toolbar
    n = 3
    tbw = n * 32 + 8
    tx, ty = x + w - tbw - 12, y + 12
    r.d.rounded_rectangle(r.box(tx, ty, tbw, 32), r.p(16), fill=(18, 18, 20, 175), outline=(255, 255, 255, 45), width=max(1, r.p(1)))
    cols = (236, 233, 228)
    icons = [ic_compare, ic_pin if mode == 'strip' else ic_shrink, ic_full]
    for i, fn in enumerate(icons):
        cx = tx + 4 + 16 + i * 32
        if mode == 'strip' and fn is ic_pin:
            r.d.ellipse(r.box(cx - 13, ty + 3, 26, 26), fill=ACCENT + (60,))
        fn(r, cx, ty + 16, cols)


# ---------- page ----------

def page(z, *, open_group='panels', active='dock', crumbs=('Панели и окна', 'MayDock'), title='MayDock',
         tabs=('Внешний вид', 'Содержимое', 'Положение', 'Поведение'), tab='Внешний вид',
         preview_mode='full', focus='size', focus_label='Размер значков', items=(), hit=False,
         zoom_txt='100 %', preview_fn=None, title_icon=(298, 64, 326, 92)):
    r = R(z)
    rail = r.Wb < 900
    sw = sidebar(r, open_group, active, rail)
    m = 24
    x0 = sw + m
    cw = r.Wb - sw - 2 * m
    # window buttons
    r.refcrop((1086, 12, 1216, 48), r.Wb - 140, 12, 130, 36)
    # breadcrumb
    r.refcrop((296, 19, 316, 39), x0, 20, 20, 20)
    r.text(x0 + 34, 30, crumbs[0], 12.5, 'Regular', TEXT2)
    cx = x0 + 34 + r.tw(crumbs[0], 12.5, 'Regular') + 14
    ic_chevron(r, cx, 30, k=3.5)
    r.text(cx + 14, 30, crumbs[1], 12.5, 'SemiBold', TEXT)
    # title row
    ty = 74
    r.refcrop(title_icon, x0, ty - 14, 28, 28)
    r.text(x0 + 40, ty, title, 24, 'SemiBold')
    # right: monitor chip + toggle
    toggle(r, x0 + cw - 40, ty, True)
    mon = 'Основной'
    mw = r.tw(mon, 12.5) + 58
    mx = x0 + cw - 40 - 16 - mw
    r.rect(mx, ty - 16, mw, 32, 16, fill=(37, 36, 34), outline=(52, 51, 48))
    r.refcrop((938, 68, 958, 88), mx + 10, ty - 9, 18, 18)
    r.text(mx + 34, ty, mon, 12.5, 'Medium', TEXT2)
    ic_chevron(r, mx + mw - 14, ty, down=True, k=3.5)
    # tabs: inline after title if room, else new row
    sw_tabs = seg_width(r, tabs, 13)
    title_end = x0 + 40 + r.tw(title, 24, 'SemiBold') + 24
    if title_end + sw_tabs + 16 < mx:
        segmented(r, title_end, ty - 20, tabs, tab, h=32, size=13)
        y = ty + 34
    else:
        segmented(r, x0, ty + 30, tabs, tab, h=32, size=13)
        y = ty + 84
    # preview
    ph = {'full': 280, 'strip': 116, 'compact': 150}[preview_mode]
    ph = min(ph, max(110, (r.Hb - 66 - y) * 0.42))  # preview gives way when space is short
    if preview_fn:
        preview_fn(r, x0, y, cw, ph)
    else:
        preview(r, x0, y, cw, ph, preview_mode, focus_label, focus)
    y += ph + 16
    # items
    foot = r.Hb - 66
    for it in items:
        if y > foot:
            break
        y = draw_item(r, it, x0, y, cw, focus, hit) + 8
    # footer
    r.rect(sw + 1, foot, r.Wb - sw, 66, 0, fill=PANE)
    r.line([(sw, foot), (r.Wb, foot)], (48, 48, 46), 1)
    r.d.ellipse(r.box(x0 + 2, foot + 30, 6, 6), fill=ACCENT)
    r.text(x0 + 16, foot + 33, '2 изменения', 13, 'Medium', TEXT2)
    ic_chevron(r, x0 + 16 + r.tw('2 изменения', 13) + 16, foot + 34, down=True, k=3.5)
    zx = x0 + 16 + r.tw('2 изменения', 13) + 44
    zw = 112
    r.rect(zx, foot + 17, zw, 32, 16, fill=(37, 36, 34), outline=(52, 51, 48))
    r.line([(zx + 11, foot + 33), (zx + 21, foot + 33)], TEXT2, 1.6)
    r.text(zx + zw / 2, foot + 33, zoom_txt, 12.5, 'SemiBold', TEXT, 'mm')
    r.line([(zx + zw - 21, foot + 33), (zx + zw - 11, foot + 33)], TEXT2, 1.6)
    r.line([(zx + zw - 16, foot + 28), (zx + zw - 16, foot + 38)], TEXT2, 1.6)
    bx = x0 + cw - 124
    r.rect(bx, foot + 15, 124, 36, 10, fill=ACCENT)
    r.text(bx + 62, foot + 33, 'Применить', 13.5, 'SemiBold', (40, 26, 20), 'mm')
    r.text(bx - 64, foot + 33, 'Отменить', 13.5, 'SemiBold', TEXT, 'mm')
    return r.final()


ICONS = {'magnify': 510, 'size': 449, 'spacing': 510, 'shape': 572, 'more': 641}


def row_icon(r, key, x, y):
    yy = ICONS.get(key, 641)
    r.refcrop((300, yy - 12, 324, yy + 12), x, y - 12, 24, 24)


def draw_item(r, it, x, y, w, focus, hit):
    kind = it[0]
    if kind == 'pair':
        _, a, b = it
        gap = 12
        cwid = (w - gap) / 2
        h = 128
        for i, (key, title, sub, v, val, unit) in enumerate((a, b)):
            cx = x + i * (cwid + gap)
            sel = key == focus
            r.rect(cx, y, cwid, h, 14, fill=SURF, outline=ACCENT if sel else (50, 49, 46), width=1.3 if sel else 1)
            gr = 50
            gx = cx + cwid - gr - 22
            arc_gauge(r, gx, y + h / 2 + 4, gr, v, val, unit)
            row_icon(r, key, cx + 16, y + 28)
            r.text(cx + 48, y + 28, title, 14, 'SemiBold')
            tmax = gx - gr - (cx + 16) - 8
            words, line, lines = sub.split(), '', []
            for wd in words:
                t = (line + ' ' + wd).strip()
                if r.tw(t, 12, 'Regular') > tmax and line:
                    lines.append(line); line = wd
                else:
                    line = t
            lines.append(line)
            for j, ln in enumerate(lines[:3]):
                r.text(cx + 16, y + 56 + j * 17, ln, 12, 'Regular', TEXT2)
            # stepper
            sy = y + h - 26
            for j in range(2):
                bx = cx + 30 + j * 34
                r.rect(bx - 14, sy - 13, 28, 26, 13, fill=(48, 47, 44))
                r.line([(bx - 5, sy), (bx + 5, sy)], TEXT, 1.6)
                if j:
                    r.line([(bx, sy - 5), (bx, sy + 5)], TEXT, 1.6)
        return y + h
    if kind == 'seg':
        _, key, title, sub, opts, sel = it
        need = seg_width(r, opts)
        tw = max(r.tw(title, 14, 'SemiBold'), r.tw(sub or '', 12, 'Regular'))
        inline = 48 + tw + 24 + need <= w
        h = 58 if inline else 100
        selrow = key == focus
        if selrow:
            r.rect(x - 8, y, w + 16, h, 12, fill=(40, 36, 33), outline=ACCENT + (110,), width=1)
        row_icon(r, key, x + 4, y + (29 if inline else 24))
        r.text(x + 44, y + (20 if sub else 29) if inline else y + 16, title, 14, 'SemiBold')
        if sub:
            r.text(x + 44, y + 39 if inline else y + 35, sub, 12, 'Regular', TEXT2)
        if inline:
            segmented(r, x + w - need, y + 9, opts, sel)
        else:
            segmented(r, x + 44, y + 52, opts, sel)
        r.line([(x + 44, y + h + 4), (x + w, y + h + 4)], LINE, 1)
        return y + h + 4
    if kind == 'toggle':
        _, key, title, sub, on, subsliders = it
        selrow = key == focus
        h = 58
        extra = 46 if (on and subsliders) else 0
        if selrow:
            r.rect(x - 8, y, w + 16, h + extra, 12, fill=(40, 36, 33), outline=ACCENT + (110,), width=1)
        row_icon(r, key, x + 4, y + 29)
        r.text(x + 44, y + 20, title, 14, 'SemiBold')
        r.text(x + 44, y + 39, sub, 12, 'Regular', TEXT2)
        toggle(r, x + w - 44, y + 29, on, hit and selrow)
        if hit and selrow:
            r.text(x + w - 70, y + 29, 'нажимается только здесь', 11, 'Medium', ACCENT, 'rm')
        if extra:
            sw_ = (w - 44 - 12) / 2
            for i, (lab, vt, v) in enumerate(subsliders):
                pill_slider(r, x + 44 + i * (sw_ + 12), y + h, sw_, lab, vt, v)
        r.line([(x + 44, y + h + extra + 4), (x + w, y + h + extra + 4)], LINE, 1)
        return y + h + extra + 4
    if kind == 'drop':
        _, key, title, sub, val = it
        h = 58 if sub else 48
        row_icon(r, key, x + 4, y + h / 2)
        r.text(x + 44, y + (20 if sub else h / 2), title, 14, 'SemiBold')
        if sub:
            r.text(x + 44, y + 39, sub, 12, 'Regular', TEXT2)
        r.text(x + w - 24, y + h / 2, val, 13, 'Medium', TEXT2, 'rm')
        ic_chevron(r, x + w - 8, y + h / 2, down=val != '', k=3.5) if val else ic_chevron(r, x + w - 8, y + h / 2)
        r.line([(x + 44, y + h + 4), (x + w, y + h + 4)], LINE, 1)
        return y + h + 4
    if kind == 'pills':
        _, sl = it
        sw_ = (w - 44 - 12) / 2
        for i, (lab, vt, v) in enumerate(sl):
            pill_slider(r, x + 44 + i * (sw_ + 12), y + 6, sw_, lab, vt, v, 32)
        return y + 44
    raise ValueError(kind)


DOCK_ITEMS = [
    ('pair', ('size', 'Размер значков', 'Общий размер всех значков на панели', 0.42, '44', 'пкс'),
             ('spacing', 'Интервал', 'Расстояние между значками', 0.3, '8', 'пкс')),
    ('seg', 'shape', 'Форма значков', None, ['Оригинальная', 'Скруглённая', 'Круг', 'Квадрат'], 'Оригинальная'),
    ('seg', 'more', 'Подписи', None, ['Всегда', 'При наведении', 'Никогда'], 'При наведении'),
    ('toggle', 'magnify', 'Увеличение при наведении', 'Значки плавно растут под курсором', True,
     [('Сила', '60 %', 0.6), ('Ширина волны', '3 значка', 0.45)]),
    ('drop', 'shape', 'Индикатор запущенных', 'Форма, длина и прозрачность', 'Линия'),
    ('drop', 'more', 'Дополнительно', 'Скругление, прозрачность, размеры по группам', ''),
    ('seg', 'shape', 'Фон панели', None, ['Стекло', 'Акрил', 'Сплошной'], 'Стекло'),
    ('pills', [('Скругление', '18 пкс', 0.5), ('Прозрачность', '35 %', 0.35)]),
    ('toggle', 'more', 'Превью окон при наведении', 'Задержка появится после включения', False, None),
]


def caption(img, title, sub):
    out = Image.new('RGB', (img.width, img.height + 70), (16, 16, 15))
    out.paste(img, (0, 70))
    big = Image.new('RGB', (img.width * S, 70 * S), (16, 16, 15))
    d = ImageDraw.Draw(big)
    d.text((22 * S, 25 * S), title, font=fnt('SemiBold', 19 * S), fill=TEXT, anchor='lm')
    d.text((22 * S, 50 * S), sub, font=fnt('Regular', 13.5 * S), fill=TEXT2, anchor='lm')
    out.paste(big.resize((img.width, 70), Image.LANCZOS), (0, 0))
    return out


def window_preview(r, x, y, w, h):
    from common import gradient
    pw, ph = r.p(w), r.p(h)
    g = gradient(pw, ph, (48, 44, 42), (30, 29, 28)).convert('RGBA')
    g = rounded(g.convert('RGB'), r.p(14))
    r.img.paste(g, (r.p(x), r.p(y)), g)
    # three mini windows at 65 / 100 / 150
    labels = [('65 %', 0.65), ('100 %', 1.0), ('150 %', 1.5)]
    cwid = (w - 4 * 18) / 3
    for i, (lab, sc) in enumerate(labels):
        cx = x + 18 + i * (cwid + 18)
        cy = y + 18
        sel = lab == '100 %'
        r.rect(cx, cy, cwid, h - 36, 10, fill=(32, 32, 31), outline=ACCENT if sel else (70, 69, 66), width=1.3 if sel else 1)
        r.rect(cx, cy, cwid * 0.28, h - 36, 10, fill=(25, 25, 24))
        fs = 11 * sc
        yy = cy + 18 * sc
        for j in range(int((h - 60) / (26 * sc))):
            r.text(cx + cwid * 0.28 + 12, yy, ('Размер значков' if sc < 1.2 else 'Размер') if j % 2 == 0 else 'Интервал', fs, 'SemiBold')
            r.rect(cx + cwid - 12 - 30 * sc, yy - 6 * sc, 30 * sc, 12 * sc, 6 * sc, fill=ACCENT if j % 2 == 0 else (70, 68, 64))
            yy += 26 * sc
            if yy > cy + h - 50:
                break
        r.rect(cx + cwid / 2 - 30, cy + h - 36 - 26, 60, 20, 10, fill=(18, 18, 20, 200))
        r.text(cx + cwid / 2, cy + h - 36 - 16, lab, 11.5, 'SemiBold', ACCENT if sel else TEXT, 'mm')


WINDOW_ITEMS = [
    ('pair', ('size', 'Масштаб содержимого', 'Шрифты, значки и отступы внутри окна. Само окно не меняется', 0.4, '100', '%'),
             ('spacing', 'Прозрачность окна', 'Насколько видно рабочий стол под окном', 0.2, '20', '%')),
    ('seg', 'shape', 'Плотность строк', None, ['Просторно', 'Обычно', 'Компактно'], 'Обычно'),
    ('toggle', 'more', 'Масштаб по Ctrl и колёсику', 'Ctrl + 0 возвращает 100 %', True, None),
    ('seg', 'more', 'Превью настроек', None, ['Само подстраивается', 'Всегда большое', 'Скрыто'], 'Само подстраивается'),
]


if __name__ == '__main__':
    out = sys.argv[1]
    a = page(1.0, items=DOCK_ITEMS)
    caption(a, '1. Страница открыта',
            'Меню: цветные значки разделов, у подстраниц маленькие картинки-превью. Вкладки стали переключателем. Превью шире и выше, сверху стеклянные кнопки.').save(f'{out}/v2-1-page.png')
    b = page(1.0, items=DOCK_ITEMS[3:], preview_mode='strip', focus='magnify', focus_label='Увеличение при наведении', hit=True)
    caption(b, '2. Прокрутили и выбрали строку',
            'Превью само сжалось в полосу и показывает выбранную настройку. Переключатель срабатывает только по нему самому, зона нажатия чуть больше.').save(f'{out}/v2-2-scrolled.png')
    c1 = page(0.65, items=DOCK_ITEMS, zoom_txt='65 %')
    c2 = page(1.5, items=DOCK_ITEMS, zoom_txt='150 %')
    gap = 28
    c = Image.new('RGB', (WW * 2 + gap, WH), (16, 16, 15))
    c.paste(c1, (0, 0)); c.paste(c2, (WW + gap, 0))
    caption(c, '3. Масштаб содержимого 65 % и 150 %. Окно одного размера',
            'При 65 % видно больше настроек. При 150 % меню само становится узкой полосой значков, вкладки уходят на отдельную строку, пары ползунков остаются рядом.').save(f'{out}/v2-3-scale.png')
    d_ = page(1.0, open_group='appearance', active='window', crumbs=('Оформление', 'Окно настроек'), title='Окно настроек',
              tabs=('Размер и вид', 'Поведение'), tab='Размер и вид', preview_mode='compact', focus='size',
              items=WINDOW_ITEMS, preview_fn=window_preview, title_icon=(22, 395, 46, 419))
    caption(d_, '4. Где живёт масштаб: Оформление, Окно настроек',
            'Для настроек без картинки превью невысокое и показывает пример. Масштаб можно менять и кнопками внизу окна, и Ctrl с колёсиком.').save(f'{out}/v2-4-window-settings.png')
