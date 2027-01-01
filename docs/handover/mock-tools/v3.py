"""PR 55 settings mockups, round 3."""
import sys, math, random
sys.path.insert(0, '/home/user/mock')
from PIL import Image, ImageDraw, ImageFilter
import gfx
from gfx import (C, TEXT, TEXT2, MUTED, LINE, SURF, BORDER, SIDEBAR, PANE, WALL, acc, acc_dark, acc_ink, mix,
                 glass, shadow, logo, app_icon, cover, rounded_mask, fnt, render_mode, set_accent, PAL, S)
from icons3 import badge, thumb, row_icon

WW, WH = 1230, 750
SBW = 272

GROUPS = [('island', 'Остров и капсулы'), ('panels', 'Панели и окна'), ('appearance', 'Оформление'),
          ('desktop', 'Рабочий стол'), ('widgets', 'Виджеты и инструменты'), ('sound', 'Звук и уведомления'),
          ('ai', 'May Ai'), ('windows', 'Windows'), ('app', 'Приложение')]
CHILDREN = {'panels': [('start', 'Пуск MayBi'), ('dock', 'MayDock'), ('stage', 'MayStage'), ('finder', 'MayFinder')],
            'appearance': [('theme', 'Тема и цвета'), ('motion', 'Анимации'), ('glow', 'Свечение'), ('window', 'Окно настроек')]}


# ---------------- small line icons ----------------
def chev(c, x, y, down=False, col=MUTED, k=4):
    if down:
        c.line([(x - k, y - k / 2), (x, y + k / 2), (x + k, y - k / 2)], col)
    else:
        c.line([(x - k / 2, y - k), (x + k / 2, y), (x - k / 2, y + k)], col)


def ic_search(c, x, y, col=TEXT2):
    c.ell(x - 6, y - 6, 11, 11, outline=col, width=1.6)
    c.line([(x + 4, y + 4), (x + 8, y + 8)], col, 1.8)


def ic_monitor(c, x, y, col=TEXT2):
    c.rect(x - 8, y - 6, 16, 11, 2, outline=col, width=1.4)
    c.line([(x - 4, y + 8), (x + 4, y + 8)], col, 1.4)


def ic_layers(c, x, y, col=TEXT):
    for i, a in enumerate((90, 160, 255)):
        yy = y - 5 + i * 4.5
        pts = [(x, yy - 4), (x + 8, yy), (x, yy + 4), (x - 8, yy)]
        c.d.polygon([(c.p(a_), c.p(b_)) for a_, b_ in pts], fill=col + (a,))


def ic_back(c, x, y, col=TEXT2):
    c.line([(x + 5, y), (x - 6, y)], col, 1.6)
    c.line([(x - 1, y - 5), (x - 6, y), (x - 1, y + 5)], col, 1.6)


def ic_compare(c, x, y, col):
    c.rect(x - 7, y - 6, 14, 12, 2, outline=col, width=1.4)
    c.line([(x, y - 9), (x, y + 9)], col)


def ic_shrink(c, x, y, col):
    c.line([(x - 6, y - 2), (x, y - 7), (x + 6, y - 2)], col)
    c.line([(x - 6, y + 6), (x, y + 1), (x + 6, y + 6)], col)


def ic_full(c, x, y, col):
    a = 6.5
    for sx in (-1, 1):
        for sy in (-1, 1):
            c.line([(x + sx * a, y + sy * (a - 4)), (x + sx * a, y + sy * a), (x + sx * (a - 4), y + sy * a)], col)


def cursor(c, x, y):
    pts = [(0, 0), (0, 17), (4.5, 13), (8, 20), (10.5, 19), (7, 12), (13, 12)]
    P = [(c.p(x + a), c.p(y + b)) for a, b in pts]
    c.d.polygon(P, fill=(255, 255, 255), outline=(20, 20, 20))


def win_buttons(c):
    y = 30
    x = c.Wb - 116
    c.line([(x - 6, y), (x + 6, y)], TEXT2, 1.4)
    c.rect(x + 34, y - 6, 12, 12, 2, outline=TEXT2, width=1.4)
    c.line([(x + 74, y - 6), (x + 86, y + 6)], TEXT2, 1.4)
    c.line([(x + 86, y - 6), (x + 74, y + 6)], TEXT2, 1.4)


# ---------------- sidebar ----------------
def sidebar(c, open_group, active):
    c.rect(0, 0, SBW, c.Hb, 0, fill=SIDEBAR)
    c.line([(SBW, 0), (SBW, c.Hb)], (44, 44, 42), 1)
    logo(c, 18, 14, 30)
    c.text(58, 30, 'MayBi', 16.5, 'SemiBold')
    c.text(58 + c.tw('MayBi', 16.5, 'SemiBold') + 7, 30, 'Настройки', 13, 'Regular', TEXT2)
    c.rect(16, 58, SBW - 32, 36, 9, fill=(33, 33, 31), outline=(54, 53, 50))
    ic_search(c, 34, 76)
    c.text(52, 76, 'Найти настройку', 13, 'Regular', TEXT2)
    c.rect(SBW - 70, 66, 46, 20, 5, fill=(44, 44, 41))
    c.text(SBW - 47, 76, 'Ctrl K', 10.5, 'Medium', TEXT2, 'mm')
    y = 122
    c.paste(badge('home', 64), 18, y - 13, 26, 26)
    c.text(56, y, 'Главная', 13.5)
    y += 42
    for key, name in GROUPS:
        op = key == open_group
        c.paste(badge(key, 72), 18, y - 13, 26, 26)
        c.text(56, y, name, 13.5, 'SemiBold' if op else 'Medium', TEXT)
        chev(c, SBW - 26, y, down=op)
        y += 38
        if op:
            top = y - 14
            for ck, cname in CHILDREN[open_group]:
                act = ck == active
                if act:
                    c.rect(44, y - 17, SBW - 58, 36, 9, fill=(40, 38, 36))
                c.paste(thumb(ck, 92, 60), 52, y - 15, 46, 30)
                if act:
                    c.rect(51, y - 16, 48, 32, 6, outline=acc(), width=1.3)
                c.text(110, y, cname, 12.5, 'SemiBold' if act else 'Medium', TEXT if act else TEXT2)
                y += 40
            c.line([(33.5, top), (33.5, y - 26)], LINE, 1)
            y += 2


# ---------------- controls ----------------
def toggle(c, x, y, on=True, hit=False, hover=False):
    if hit:
        c.d.rounded_rectangle(c.box(x - 10, y - 16, 60, 32), c.p(12), outline=acc(140), width=max(1, c.p(1)))
    c.rect(x, y - 11, 40, 22, 11, fill=acc() if on else (72, 70, 66))
    cx = x + 29 if on else x + 11
    c.ell(cx - 8, y - 8, 16, 16, fill=(255, 255, 255) if not on else (255, 250, 246))


def tabs_quiet(c, x, y, tabs, sel, w):
    xx = x
    for t in tabs:
        on = t == sel
        c.text(xx, y, t, 13.5, 'SemiBold' if on else 'Medium', TEXT if on else MUTED)
        tw = c.tw(t, 13.5, 'SemiBold' if on else 'Medium')
        if on:
            c.rect(xx, y + 15, tw, 2.5, 1.2, fill=acc())
        xx += tw + 26
    c.line([(x, y + 17.5), (x + w, y + 17.5)], (48, 48, 46), 1)


def segmented(c, x, y, opts, sel, hover=None, h=30, size=12.5):
    ws = [c.tw(o, size) + 24 for o in opts]
    total = sum(ws) + 2 * (len(opts) - 1) + 6
    c.rect(x, y, total, h + 6, (h + 6) / 2, fill=(37, 36, 34), outline=(50, 49, 46))
    cx = x + 3
    pos = {}
    for o, w in zip(opts, ws):
        if o == sel:
            c.rect(cx, y + 3, w, h, h / 2, fill=(64, 61, 57))
        elif o == hover:
            c.d.rounded_rectangle(c.box(cx, y + 3, w, h), c.p(h / 2), fill=(255, 255, 255, 14), outline=acc(160), width=max(1, c.p(1)))
        col = TEXT if o == sel else (acc() if o == hover else TEXT2)
        c.text(cx + w / 2, y + 3 + h / 2, o, size, 'SemiBold' if o == sel else 'Medium', col, 'mm')
        pos[o] = (cx, w)
        cx += w + 2
    return total, pos


def seg_width(c, opts, size=12.5):
    return sum(c.tw(o, size) + 24 for o in opts) + 2 * (len(opts) - 1) + 6


def round_btn(c, x, y, sign, r=15, hover=False):
    c.ell(x - r, y - r, 2 * r, 2 * r, fill=(54, 53, 50) if hover else (46, 45, 42), outline=(66, 65, 61), width=1)
    c.line([(x - 5, y), (x + 5, y)], TEXT, 1.7)
    if sign == '+':
        c.line([(x, y - 5), (x, y + 5)], TEXT, 1.7)


def arc_gauge(c, cx, cy, rad, v, value, unit, thick=10, state='rest', old=None):
    a0, sweep = 135, 270
    bb = c.box(cx - rad, cy - rad, rad * 2, rad * 2)
    w = max(1, c.p(thick))
    track = (70, 68, 64) if state in ('hover', 'drag') else (60, 58, 55)
    c.d.arc(bb, a0, a0 + sweep, fill=track, width=w)
    end = a0 + sweep * v
    dk = acc_dark()
    steps = 90
    for i in range(steps):
        t0 = a0 + (end - a0) * i / steps
        t1 = a0 + (end - a0) * (i + 1) / steps + 0.7
        col = mix(dk, acc(), i / steps)
        c.d.arc(bb, t0, t1, fill=col, width=w)
    rnd = random.Random(int(v * 1000) + (7 if state == 'drag' else 0))
    n = int(36 * v) + 4 + (30 if state == 'drag' else 0)
    for _ in range(n):
        if state == 'drag' and rnd.random() < .6:
            a = math.radians(end - rnd.uniform(0, 40) ** 1.0)
            sz = rnd.uniform(.7, 1.6)
        else:
            a = math.radians(rnd.uniform(a0, end))
            sz = rnd.uniform(.4, 1.0)
        rr = rad - thick / 2 + rnd.uniform(-thick / 2.5, thick / 2.5)
        px, py = cx + rr * math.cos(a), cy + rr * math.sin(a)
        c.d.ellipse(c.box(px - sz / 2, py - sz / 2, sz, sz), fill=(255, 240, 230, 220))

    def at(ang, rr=rad - thick / 2):
        a = math.radians(ang)
        return cx + rr * math.cos(a), cy + rr * math.sin(a)
    px, py = at(a0)
    c.ell(px - thick / 2, py - thick / 2, thick, thick, fill=dk)
    px, py = at(a0 + sweep)
    c.ell(px - thick / 2, py - thick / 2, thick, thick, fill=track)
    px, py = at(end)
    kr = thick * (1.2 if state == 'drag' else .9)
    if state == 'drag':
        halo = Image.new('RGBA', (c.p(60), c.p(60)), (0, 0, 0, 0))
        ImageDraw.Draw(halo).ellipse((c.p(18), c.p(18), c.p(42), c.p(42)), fill=acc(170))
        halo = halo.filter(ImageFilter.GaussianBlur(c.p(6)))
        c.img.paste(halo, (c.p(px - 30), c.p(py - 30)), halo)
    c.ell(px - kr, py - kr, 2 * kr, 2 * kr, fill=(250, 247, 242), outline=(30, 30, 29), width=2)
    vcol = acc() if state == 'drag' else TEXT
    if state == 'drag' and old:
        c.text(cx, cy - 3 - rad * .32, old, rad * .3, 'Bold', (110, 106, 100), 'mm')
    c.text(cx, cy - 3, value, rad * 0.5, 'Bold', vcol, 'mm')
    c.text(cx, cy + rad * 0.36, unit, 11, 'Medium', TEXT2, 'mm')


def dashed_rrect(c, x, y, w, h, r, col, dash=5, gap=4):
    # approximate dashed rounded rect with dashes along straight edges + corner arcs
    for (x0, y0, x1, y1) in [(x + r, y, x + w - r, y), (x + r, y + h, x + w - r, y + h), (x, y + r, x, y + h - r), (x + w, y + r, x + w, y + h - r)]:
        L = math.hypot(x1 - x0, y1 - y0)
        if L < 1:
            continue
        n = int(L // (dash + gap))
        for i in range(n + 1):
            t0 = i * (dash + gap) / L; t1 = min(1, (i * (dash + gap) + dash) / L)
            if t0 >= 1:
                break
            c.line([(x0 + (x1 - x0) * t0, y0 + (y1 - y0) * t0), (x0 + (x1 - x0) * t1, y0 + (y1 - y0) * t1)], col, 1.2)
    for (ax, ay, a) in [(x, y, 180), (x + w - 2 * r, y, 270), (x + w - 2 * r, y + h - 2 * r, 0), (x, y + h - 2 * r, 90)]:
        c.d.arc(c.box(ax, ay, 2 * r, 2 * r), a, a + 90, fill=col, width=max(1, c.p(1.2)))


def pill_slider(c, x, y, w, label, val_txt, v, h=30, hover=False):
    c.rect(x, y, w, h, h / 2, fill=(44, 43, 40))
    fw = max(h, w * v)
    c.rect(x, y, fw, h, h / 2, fill=mix(acc(), PANE, .55))
    c.rect(x + fw - 5, y + 7, 3, h - 14, 1.5, fill=mix(acc(), (255, 255, 255), .6))
    c.text(x + 13, y + h / 2, label, 12.5, 'Medium', TEXT)
    c.text(x + w - 13, y + h / 2, val_txt, 12.5, 'SemiBold', TEXT, 'rm')
    if hover:
        dashed_rrect(c, x - 4, y - 4, w + 8, h + 8, (h + 8) / 2, acc(200))


def wrap(c, s, size, weight, maxw):
    words, line, lines = s.split(), '', []
    for wd in words:
        t = (line + ' ' + wd).strip()
        if c.tw(t, size, weight) > maxw and line:
            lines.append(line); line = wd
        else:
            line = t
    lines.append(line)
    return lines


# ---------------- preview ----------------
DOCK_APPS = ['start', 'files', 'web', 'mail', 'music', 'photos', '|', 'settings', 'trash']
RUNNING = {'files', 'web', 'music'}


def dock(c, x0, y0, w, h, st):
    """Glass dock centered in the preview box; icons always inside unless magnified."""
    s = st.get('icon', 40)
    gap = st.get('gap', 10)
    pad = 9
    shape = st.get('shape', 'orig')
    mode = st.get('render', 'full')
    mag = st.get('magnify')  # index hovered
    n = len([a for a in DOCK_APPS if a != '|'])
    sep_w = 14
    dw = n * s + (n - 1) * gap + sep_w + 2 * pad
    dh = s + 2 * pad + 6
    dx = x0 + (w - dw) / 2
    dy = y0 + h - dh - 16
    glass(c, dx, dy, dw, dh, dh * .38, blur=14, light=.12, sheen=.18)
    xx = dx + pad
    pos = []
    i = 0
    for a in DOCK_APPS:
        if a == '|':
            c.line([(xx + sep_w / 2 - gap / 2 + 1, dy + 12), (xx + sep_w / 2 - gap / 2 + 1, dy + dh - 12)], (255, 255, 255, 90), 1)
            xx += sep_w
            continue
        k = 1.0
        if mag is not None:
            dist = abs(i - mag)
            k = {0: 1.5, 1: 1.22, 2: 1.06}.get(dist, 1.0)
        sz = s * k
        cxm = xx + s / 2
        ic = app_icon(a, c.p(sz), shape)
        ic = render_mode(ic, mode)
        iy = dy + pad + s - sz
        c.paste_px(ic, c.p(cxm - sz / 2), c.p(iy))
        if a in RUNNING:
            c.ell(cxm - 2, dy + dh - 7.5, 4, 4, fill=(255, 255, 255, 220))
        pos.append((a, cxm, iy, sz))
        xx += s + gap
        i += 1
    return (dx, dy, dw, dh), pos


def glass_chip(c, x, y, text, dot=True, size=12, h=28, col=TEXT, dashed=False):
    w = c.tw(text, size) + (34 if dot else 22)
    glass(c, x, y, w, h, h / 2, blur=10, light=.06, dark=.38, sheen=.10, drop=False)
    if dot:
        c.ell(x + 11, y + h / 2 - 3, 6, 6, fill=acc())
    c.text(x + (23 if dot else 11), y + h / 2, text, size, 'Medium', col)
    if dashed:
        dashed_rrect(c, x - 3, y - 3, w + 6, h + 6, h / 2 + 3, acc(200))
    return w


def toolbar(c, x, y):
    n = 3
    w = n * 30 + 8
    glass(c, x - w, y, w, 30, 15, blur=10, light=.06, dark=.38, sheen=.10, drop=False)
    for i, fn in enumerate([ic_compare, ic_shrink, ic_full]):
        fn(c, x - w + 4 + 15 + i * 30, y + 15, (236, 233, 228))


def preview(c, x, y, w, h, st):
    pw, ph = c.p(w), c.p(h)
    bg = cover(WALL, pw, ph, 0.4, 0.58 if h > 180 else 0.72)
    c.img.paste(bg, (c.p(x), c.p(y)), rounded_mask(pw, ph, c.p(14)))
    sub = C(w, h, c.z)
    sub.img = c.img.crop((c.p(x), c.p(y), c.p(x + w), c.p(y + h)))
    sub.d = ImageDraw.Draw(sub.img, 'RGBA')
    box, pos = dock(sub, 0, 0, w, h, st)
    f = st.get('focus')
    if f == 'size':
        a, cxm, iy, sz = pos[0]
        g = 3.5
        rr = sz * .24 + g
        sub.d.rounded_rectangle(sub.box(cxm - sz / 2 - g, iy - g, sz + 2 * g, sz + 2 * g), sub.p(rr), outline=acc(), width=max(1, sub.p(2)))
        lab = st.get('size_label', '40 пкс')
        lw = sub.tw(lab, 11.5) + 22
        glass_chip(sub, cxm - lw / 2, box[1] - 32, lab, dot=False, size=11.5, h=24, col=acc())
    if f == 'spacing':
        a1, c1, i1, s1 = pos[1]; a2, c2, i2, s2 = pos[2]
        xa, xb = c1 + s1 / 2, c2 - s2 / 2
        yy = i1 + s1 / 2
        sub.line([(xa + 1, yy), (xb - 1, yy)], acc(), 1.6)
        for xx_ in (xa + 1, xb - 1):
            sub.line([(xx_, yy - 5), (xx_, yy + 5)], acc(), 1.6)
        lab = st.get('spacing_label', '10 пкс'); lw = sub.tw(lab, 11.5) + 22
        glass_chip(sub, (xa + xb) / 2 - lw / 2, box[1] - 32, lab, dot=False, size=11.5, h=24, col=acc())
    sub.img.putalpha(rounded_mask(pw, ph, c.p(14)))
    c.img.paste(sub.img, (c.p(x), c.p(y)), sub.img)
    glass_chip(c, x + 12, y + 12, st.get('label', 'Размер значков'), dashed=st.get('hover_chip', False))
    toolbar(c, x + w - 12, y + 12)
    return box


# ---------------- items ----------------
def gauge_card(c, cx, y, cw_, data, gstate='rest', sel=False, st=None):
    st = st or {}
    key, title, sub, v, val, unit = data
    h = 132
    c.rect(cx, y, cw_, h, 14, fill=SURF, outline=acc() if sel else (50, 49, 46), width=1.3 if sel else 1)
    rad = 52
    gx = cx + cw_ - 26 - 15 - 12 - rad
    gy = y + h / 2 + 4
    arc_gauge(c, gx, gy, rad, v, val, unit, state=gstate, old=st.get('old_value'))
    round_btn(c, gx - rad - 25, gy + 4, '-', hover=gstate == 'hover')
    round_btn(c, gx + rad + 25, gy + 4, '+', hover=gstate == 'hover')
    if gstate == 'hover':
        dashed_rrect(c, gx - rad - 44, y + 8, 2 * rad + 88, h - 16, 16, acc(200))
    c.paste(row_icon(key, 60), cx + 16, y + 16, 28, 28)
    c.text(cx + 54, y + 30, title, 14, 'SemiBold')
    tmax = gx - rad - 44 - (cx + 16) - 10
    for j, ln in enumerate(wrap(c, sub, 12, 'Regular', tmax)[:3]):
        c.text(cx + 16, y + 62 + j * 17, ln, 12, 'Regular', TEXT2)
    return gx, gy, rad


def draw_item(c, it, x, y, w, st):
    kind = it[0]
    focus = st.get('focus')
    if kind == 'pair':
        _, a, b = it
        gap = 12
        cw_ = (w - gap) / 2
        for i, data in enumerate((a, b)):
            cx = x + i * (cw_ + gap)
            sel = data[0] == focus
            gauge_card(c, cx, y, cw_, data, st.get('gauge_state', 'rest') if sel else 'rest', sel, st)
        return y + 132
    if kind == 'pills':
        sw_ = (w - 44 - 12) / 2
        for i, (lab, vt, v) in enumerate(it[1]):
            pill_slider(c, x + 44 + i * (sw_ + 12), y + 6, sw_, lab, vt, v, 32, hover=st.get('pill_hover') == i)
        return y + 44
    h = 56
    icon = it[1]
    title = it[2]
    selrow = icon == focus or st.get('hover_row') == title
    if kind == 'toggle':
        extra = 46 if (it[4] and it[5]) else 0
    else:
        extra = 0
    if selrow:
        c.rect(x - 8, y, w + 16, h + extra, 12, fill=(39, 37, 35), outline=acc(90), width=1)
    c.paste(row_icon(icon, 60), x + 2, y + h / 2 - 14, 28, 28)
    sub = it[3]
    c.text(x + 44, y + (19 if sub else h / 2), title, 14, 'SemiBold')
    if sub:
        c.text(x + 44, y + 38, sub, 12, 'Regular', TEXT2)
    if kind == 'seg':
        opts, sel = it[4], it[5]
        need = seg_width(c, opts)
        _, pos = segmented(c, x + w - need, y + 10, opts, sel, hover=st.get('seg_hover') if selrow else None)
        if selrow and st.get('seg_hover') in pos:
            px_, pw_ = pos[st['seg_hover']]
            st['_cursor'] = (px_ + pw_ * .55, y + 27)
    elif kind == 'toggle':
        toggle(c, x + w - 44, y + h / 2, it[4], hit=st.get('hit') and selrow)
        if st.get('hit') and selrow:
            st['_cursor'] = (x + w - 22, y + h / 2 + 2)
            c.text(x + w - 64, y + h / 2, 'нажимается только сам переключатель', 11, 'Medium', acc(), 'rm')
        if extra:
            sw_ = (w - 44 - 12) / 2
            for i, (lab, vt, v) in enumerate(it[5]):
                pill_slider(c, x + 44 + i * (sw_ + 12), y + h, sw_, lab, vt, v)
    elif kind == 'drop':
        val = it[4]
        c.text(x + w - 24, y + h / 2, val, 13, 'Medium', TEXT2, 'rm')
        chev(c, x + w - 8, y + h / 2, down=bool(val), k=3.5)
    c.line([(x + 44, y + h + extra + 4), (x + w, y + h + extra + 4)], LINE, 1)
    return y + h + extra + 4


# ---------------- page ----------------
def page(*, z=1.0, open_group='panels', active='dock', crumbs=('Панели и окна', 'MayDock'), title='MayDock',
         title_badge='panels', tabs=('Внешний вид', 'Содержимое', 'Положение', 'Поведение'), tab='Внешний вид',
         ph=250, items=(), st=None, preview_fn=None, zoom_txt='100 %', scroll=0, cursor_at=None):
    st = st or {}
    c = C(WW, WH, z)
    sidebar(c, open_group, active)
    m = 24
    x0 = SBW + m
    cw = c.Wb - SBW - 2 * m
    win_buttons(c)
    ic_back(c, x0 + 8, 30)
    c.text(x0 + 30, 30, crumbs[0], 12.5, 'Regular', TEXT2)
    cx = x0 + 30 + c.tw(crumbs[0], 12.5, 'Regular') + 12
    chev(c, cx, 30, k=3.5)
    c.text(cx + 12, 30, crumbs[1], 12.5, 'SemiBold', TEXT)
    ty = 72
    c.paste(badge(title_badge, 72), x0, ty - 15, 30, 30)
    c.text(x0 + 42, ty, title, 23, 'SemiBold')
    # right cluster: monitor chip, presets, toggle
    toggle(c, x0 + cw - 40, ty, True)
    pb = 34
    px_ = x0 + cw - 40 - 14 - pb
    c.rect(px_, ty - 17, pb, pb, 10, fill=(37, 36, 34), outline=(52, 51, 48))
    ic_layers(c, px_ + pb / 2, ty + 1)
    mon = 'Основной'
    mw = c.tw(mon, 12.5) + 56
    mx = px_ - 8 - mw
    c.rect(mx, ty - 17, mw, 34, 10, fill=(37, 36, 34), outline=(52, 51, 48))
    ic_monitor(c, mx + 19, ty)
    c.text(mx + 34, ty, mon, 12.5, 'Medium', TEXT2)
    chev(c, mx + mw - 14, ty, down=True, k=3.5)
    if st.get('presets_tip'):
        tip = 'Пресеты'
        tw_ = c.tw(tip, 12) + 20
        c.rect(px_ + pb / 2 - tw_ / 2, ty + 22, tw_, 26, 8, fill=(18, 18, 18), outline=(60, 60, 58))
        c.text(px_ + pb / 2, ty + 35, tip, 12, 'Medium', TEXT, 'mm')
    tabs_quiet(c, x0, ty + 40, tabs, tab, cw)
    y = ty + 72
    if preview_fn:
        preview_fn(c, x0, y, cw, ph, st)
    else:
        preview(c, x0, y, cw, ph, st)
    y += ph + 14 - scroll
    foot = c.Hb - 64
    top_clip = ty + 72 + ph + 6
    body = C(WW, WH, z)
    body.img = Image.new('RGB', c.img.size, PANE)
    body.d = ImageDraw.Draw(body.img, 'RGBA')
    yy = y
    for it in items:
        if yy > foot:
            break
        yy = draw_item(body, it, x0, yy, cw, st) + 8
    crop = body.img.crop((0, c.p(top_clip), c.p(c.Wb), c.p(foot)))
    c.img.paste(crop, (0, c.p(top_clip)))
    # restore sidebar region
    sb = C(WW, WH, z); sb.img = Image.new('RGB', c.img.size, SIDEBAR); sb.d = ImageDraw.Draw(sb.img, 'RGBA')
    sidebar(sb, open_group, active)
    c.img.paste(sb.img.crop((0, c.p(top_clip), c.p(SBW + 1), c.p(foot))), (0, c.p(top_clip)))
    # fade under preview when scrolled
    if scroll:
        fade = Image.new('L', (c.p(cw + 20), c.p(14)))
        for i in range(fade.height):
            for j in range(1):
                pass
        g = gfx.vgrad(c.p(cw + 20), c.p(14), (255, 255, 255), (0, 0, 0)).convert('L')
        c.img.paste(Image.new('RGB', g.size, PANE), (c.p(x0 - 10), c.p(top_clip)), g)
    # footer
    c.rect(SBW + 1, foot, c.Wb - SBW, 64, 0, fill=PANE)
    c.line([(SBW, foot), (c.Wb, foot)], (48, 48, 46), 1)
    c.ell(x0 + 2, foot + 29, 6, 6, fill=acc())
    c.text(x0 + 16, foot + 32, '2 изменения', 13, 'Medium', TEXT2)
    chev(c, x0 + 16 + c.tw('2 изменения', 13) + 14, foot + 33, down=True, k=3.5)
    zx = x0 + 16 + c.tw('2 изменения', 13) + 40
    zw = 112
    c.rect(zx, foot + 16, zw, 32, 16, fill=(37, 36, 34), outline=(52, 51, 48))
    c.line([(zx + 11, foot + 32), (zx + 21, foot + 32)], TEXT2, 1.6)
    c.text(zx + zw / 2, foot + 32, zoom_txt, 12.5, 'SemiBold', TEXT, 'mm')
    c.line([(zx + zw - 21, foot + 32), (zx + zw - 11, foot + 32)], TEXT2, 1.6)
    c.line([(zx + zw - 16, foot + 27), (zx + zw - 16, foot + 37)], TEXT2, 1.6)
    bx = x0 + cw - 124
    c.rect(bx, foot + 14, 124, 36, 10, fill=acc())
    c.text(bx + 62, foot + 32, 'Применить', 13.5, 'SemiBold', acc_ink(), 'mm')
    c.text(bx - 64, foot + 32, 'Отменить', 13.5, 'SemiBold', TEXT, 'mm')
    if cursor_at or st.get('_cursor'):
        cx_, cy_ = cursor_at or st['_cursor']
        if top_clip < cy_ < foot or cursor_at:
            cursor(c, cx_, cy_)
    return c


DOCK_ITEMS = [
    ('pair', ('size', 'Размер значков', 'Общий размер всех значков на панели', 0.40, '40', 'пкс'),
             ('spacing', 'Интервал', 'Расстояние между значками', 0.32, '10', 'пкс')),
    ('seg', 'shape', 'Форма значков', None, ['Оригинальная', 'Скруглённая', 'Круг', 'Квадрат'], 'Оригинальная'),
    ('seg', 'labels', 'Подписи', None, ['Всегда', 'При наведении', 'Никогда'], 'При наведении'),
    ('toggle', 'magnify', 'Увеличение при наведении', 'Значки плавно растут под курсором', True,
     [('Сила', '60 %', 0.6), ('Ширина волны', '3 значка', 0.45)]),
    ('drop', 'indicator', 'Индикатор запущенных', 'Форма, длина и прозрачность', 'Точка'),
    ('seg', 'bg', 'Фон панели', None, ['Стекло', 'Акрил', 'Сплошной'], 'Стекло'),
    ('pills', [('Скругление', '18 пкс', 0.5), ('Прозрачность', '35 %', 0.35)]),
    ('toggle', 'winprev', 'Превью окон при наведении', 'Задержка появится после включения', False, None),
    ('drop', 'more', 'Дополнительно', 'Размеры по группам, отступы от края', ''),
]


def caption(img, title, sub, sub2=None):
    hh = 92 if sub2 else 70
    out = Image.new('RGB', (img.width, img.height + hh), (16, 16, 15))
    out.paste(img, (0, hh))
    big = Image.new('RGB', (img.width * S, hh * S), (16, 16, 15))
    d = ImageDraw.Draw(big)
    d.text((22 * S, 25 * S), title, font=fnt('SemiBold', 19 * S), fill=TEXT, anchor='lm')
    d.text((22 * S, 50 * S), sub, font=fnt('Regular', 13.5 * S), fill=TEXT2, anchor='lm')
    if sub2:
        d.text((22 * S, 72 * S), sub2, font=fnt('Regular', 13.5 * S), fill=TEXT2, anchor='lm')
    out.paste(big.resize((img.width, hh), Image.LANCZOS), (0, 0))
    return out
