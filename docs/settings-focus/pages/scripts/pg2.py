"""Per-page settings mockups, v3 style, second pass with every accepted plan decision (21 Dec).

Sidebar and preview come from the real MayBi build (cloud shots of the PR 89 branch), so the island, dock,
capsules and panels look exactly as in the app. Rows are drawn in the v3 style with the app's own row badges.
"""
import sys
sys.path.insert(0, '/home/user/mock')
from PIL import Image, ImageDraw, ImageFilter
import gfx
from gfx import C, TEXT, TEXT2, MUTED, LINE, SURF, PANE, acc, acc_ink, mix, rounded_mask, cover, WALL
import v3
from v3 import toggle, segmented, seg_width, arc_gauge, round_btn, tabs_quiet, chev, ic_back, ic_monitor, ic_layers, win_buttons, glass_chip, toolbar, wrap
from rbadge import badge
from v3 import seg_width as _sw

SHOTS = '/home/claude/shots/after19'
WW = 1230
SBW = 272
X0 = 296
CW = 910
PV_Y, PV_H = 151, 227
SIDEBAR_BG = (26, 26, 24)
PANE_BG = (34, 33, 31)


def shot(name):
    return Image.open(f'{SHOTS}/{name}').convert('RGB')


def up(img, k=2):
    return img.resize((img.width * k, img.height * k), Image.LANCZOS)


# ---------------- v2 controls ----------------
def toggle(c, x, y, on=True, **kw):
    """K8.4: a bit larger, knob with a soft shadow."""
    c.rect(x - 2, y - 13, 46, 26, 13, fill=acc() if on else (72, 70, 66))
    cx = x + 31 if on else x + 11
    c.ell(cx - 10, y - 9, 22, 22, fill=(0, 0, 0, 60))
    c.ell(cx - 10, y - 11, 22, 22, fill=(255, 250, 246) if on else (236, 234, 230))


def new_chip(c, x, y):
    """N2: blue «Новое» until the first visit."""
    w = c.tw('Новое', 10.5, 'Bold') + 14
    c.rect(x, y - 9, w, 18, 9, fill=(64, 120, 230))
    c.text(x + w / 2, y, 'Новое', 10.5, 'Bold', (255, 255, 255), 'mm')
    return w


def star(c, x, y, on=False):
    """U1: a star appears on the hovered row."""
    import math
    pts = []
    for i in range(10):
        r = 8 if i % 2 == 0 else 3.6
        a = -math.pi / 2 + i * math.pi / 5
        pts.append((x + r * math.cos(a), y + r * math.sin(a)))
    pts.append(pts[0])
    if on:
        c.d.polygon([(c.p(a), c.p(b)) for a, b in pts], fill=acc())
    else:
        c.line(pts, TEXT2, 1.3)


# ---------------- rows ----------------
def text_block(c, x, y, s, size, weight, col, maxw, max_lines=3, lh=None):
    lh = lh or size * 1.42
    lines = wrap(c, s, size, weight, maxw)[:max_lines]
    for i, ln in enumerate(lines):
        c.text(x, y + i * lh, ln, size, weight, col, 'lm')
    return len(lines) * lh


import pg as _pg
GLYPHS = _pg.GLYPHS


def put_badge(c, ident, x, y, size=28):
    b = badge(ident, int(size * c.k), GLYPHS.get(ident))
    c.img.paste(b, (c.p(x), c.p(y)), b)


def marker(c, n, x, y):
    c.ell(x - 9, y - 9, 18, 18, fill=acc())
    c.text(x, y + .5, str(n), 10.5, 'Bold', acc_ink(), 'mm')


def heading(c, x, y, h, ident, title, sub, right_w, see=None, new=False):
    put_badge(c, ident, x + 2, y + h / 2 - 14)
    maxw = CW - 44 - right_w - 24
    if sub or see:
        sub_lines = [(ln, TEXT2) for ln in (wrap(c, sub, 12, 'Regular', maxw)[:2] if sub else [])]
        if see:
            sub_lines += [(ln, acc()) for ln in wrap(c, 'Увидишь: ' + see, 12, 'Regular', maxw)[:2]]
        th = 19 + len(sub_lines) * 16
        ty = y + h / 2 - th / 2
        c.text(x + 44, ty + 9, title, 14, 'SemiBold', TEXT, 'lm')
        if new:
            new_chip(c, x + 44 + c.tw(title, 14, 'SemiBold') + 10, ty + 9)
        for i, (ln, col) in enumerate(sub_lines):
            c.text(x + 44, ty + 27 + i * 16, ln, 12, 'Regular', col, 'lm')
    else:
        c.text(x + 44, y + h / 2, title, 14, 'SemiBold', TEXT, 'lm')
        if new:
            new_chip(c, x + 44 + c.tw(title, 14, 'SemiBold') + 10, y + h / 2)


def pill(c, x, y, w, h, txt, primary=False):
    c.rect(x, y, w, h, h / 2, fill=acc() if primary else (44, 43, 40), outline=None if primary else (60, 59, 56))
    c.text(x + w / 2, y + h / 2, txt, 12.5, 'SemiBold', acc_ink() if primary else TEXT, 'mm')


def pill_slider(c, x, y, w, frac, val, h=30, df=None):
    c.rect(x, y, w, h, h / 2, fill=(48, 46, 43))
    if df is not None:  # I3: grey tick at the standard value, double click returns to it
        c.rect(x + w * df - 1, y - 5, 2, h + 10, 1, fill=(120, 117, 112))
    fw = max(h, w * frac)
    c.rect(x, y, fw, h, h / 2, fill=mix(acc(), (40, 36, 34), .38))
    c.rect(x + fw - 7, y + 6, 3, h - 12, 1.5, fill=(255, 255, 255))
    c.text(x + w - 14, y + h / 2, val, 12.5, 'SemiBold', TEXT, 'rm')


def keycaps(c, x_right, y, keys):
    ws = [c.tw(k, 12, 'SemiBold') + 18 for k in keys]
    x = x_right - sum(ws) - 6 * (len(keys) - 1)
    for k, w in zip(keys, ws):
        c.rect(x, y - 14, w, 28, 7, fill=(46, 45, 42), outline=(70, 68, 64))
        c.line([(x + 3, y + 13), (x + w - 3, y + 13)], (24, 24, 22), 1.4)
        c.text(x + w / 2, y, k, 12, 'SemiBold', TEXT, 'mm')
        x += w + 6
    return sum(ws) + 6 * (len(keys) - 1)


def dial_card(c, x, y, w, ident, title, sub, frac, val, unit, sel=False):
    h = 132
    c.rect(x, y, w, h, 14, fill=(39, 38, 36), outline=acc() if sel else (52, 51, 48), width=1.3 if sel else 1)
    rad = 50
    gx = x + w - 26 - 15 - 12 - rad
    gy = y + h / 2 + 4
    arc_gauge(c, gx, gy, rad, frac, val, unit, state='rest')
    round_btn(c, gx - rad - 25, gy + 4, '-')
    round_btn(c, gx + rad + 25, gy + 4, '+')
    put_badge(c, ident, x + 16, y + 16)
    tmax = gx - rad - 44 - (x + 16) - 10
    tl = wrap(c, title, 14, 'SemiBold', tmax - 38)[:2]
    for j, ln in enumerate(tl):
        c.text(x + 54, y + 30 + j * 18, ln, 14, 'SemiBold', TEXT, 'lm')
    for j, ln in enumerate(wrap(c, sub, 12, 'Regular', tmax)[:3]):
        c.text(x + 16, y + 62 + (len(tl) - 1) * 14 + j * 16, ln, 12, 'Regular', TEXT2, 'lm')


def draw_rows(c, items, y, marks, nolast=False):
    global X0, CW
    x = X0
    for it in items:
        kind = it['k']
        n = it.get('n')
        top = y
        if kind == 'dials':
            gap = 12
            w = (CW - gap) / 2
            for i, d in enumerate(it['d']):
                dial_card(c, x + i * (w + gap), y + 4, w, d[0], d[1], d[2], d[3], d[4], d[5], sel=d[6] if len(d) > 6 else False)
            h = 144
        elif kind == 'note':
            lines = wrap(c, it['t'], 12, 'Regular', 640)
            for i, ln in enumerate(lines):
                c.text(x + 44, y + 12 + i * 17, ln, 12, 'Regular', MUTED, 'lm')
            h = 12 + len(lines) * 17 + 4
        elif kind == 'section':
            c.text(x, y + 24, it['t'].upper(), 11.5, 'Bold', acc(), 'lm')
            h = 40
        elif kind == 'card':
            sx, sw = X0, CW
            probe = C(WW, 4000, 1.0)
            X0, CW = x + 18, sw - 36
            inner_h = draw_rows(probe, it['items'], 0, []) - 0
            top_pad = 40 if it.get('t') else 10
            h = top_pad + inner_h + 6
            c.rect(x, y + 4, sw, h - 8, 18, fill=(39, 38, 36), outline=(52, 51, 48))
            if it.get('t'):
                c.text(x + 18, y + 26, it['t'].upper(), 11.5, 'Bold', acc(), 'lm')
            sub_marks = []
            end_ = draw_rows(c, it['items'], y + top_pad - 2, sub_marks, nolast=True)
            c.rect(x + 1, end_ - 1, sw - 2, 3, 0, fill=(39, 38, 36))
            X0, CW = sx, sw
            marks.extend(sub_marks)
            y += h + 10
            continue
        elif kind == 'more':
            chev(c, x + 8, y + 22, down=False, k=3.5)
            c.text(x + 22, y + 22, it.get('t', 'Дополнительно'), 13, 'SemiBold', TEXT2, 'lm')
            if it.get('sub'):
                c.text(x + 22 + c.tw(it.get('t', 'Дополнительно'), 13, 'SemiBold') + 10, y + 22, it['sub'], 12, 'Regular', MUTED, 'lm')
            h = 44
        elif kind == 'block':
            hh = 64
            heading(c, x, y, hh, it['id'], it['t'], it.get('s'), 0, new=it.get('new'))
            bh = it['draw'](c, x + 44, y + hh, CW - 44)
            h = hh + bh + 14
            c.line([(x + 44, y + h), (x + CW, y + h)], (48, 47, 45), 1)
        elif kind == 'actions':
            hh = 64
            heading(c, x, y, hh, it['id'], it['t'], it.get('s'), 0, new=it.get('new'))
            ax = x + 44
            for v in it['v']:
                w = c.tw(v, 12.5, 'SemiBold') + 30
                pill(c, ax, y + hh, w, 30, v); ax += w + 8
            h = hh + 44
            c.line([(x + 44, y + h), (x + CW, y + h)], (48, 47, 45), 1)
        elif kind == 'raw':
            h = it['draw'](c, x, y, CW)
        elif kind == 'squares':
            hh = 64
            heading(c, x, y, hh, it['id'], it['t'], it.get('s'), 0, new=it.get('new'))
            sz = it.get('size', 104)
            gap = 12
            ty = y + hh
            if it.get('filter'):
                segmented(c, x + 44, ty, it['filter'], it['filter'][0])
                ty += 44
            per = int((CW - 44 + gap) // (sz + gap))
            for i, tile in enumerate(it['tiles']):
                lab, art, on = tile[0], tile[1], tile[2]
                tx = x + 44 + (i % per) * (sz + gap)
                yy = ty + (i // per) * (sz + 36 + gap)
                hl = i == it.get('sel')
                tint = tile[3] if len(tile) > 3 and tile[3] else (46, 45, 42)
                c.rect(tx, yy, sz, sz, 18, fill=mix(tint, (34, 33, 31), .55) if on else (38, 37, 35),
                       outline=acc() if hl else ((92, 88, 82) if on else (56, 55, 52)), width=2 if hl else 1)
                if isinstance(art, Image.Image):
                    a = art.convert('RGBA')
                    k = (sz * .58 * c.k) / max(a.width, a.height)
                    a = a.resize((max(1, int(a.width * k)), max(1, int(a.height * k))), Image.NEAREST)
                    if not on:
                        a.putalpha(a.getchannel('A').point(lambda v: v * .45))
                    c.img.paste(a, (int((tx + sz / 2) * c.k - a.width / 2), int((yy + sz / 2) * c.k - a.height / 2)), a)
                elif isinstance(art, str):
                    put_badge(c, art, tx + sz / 2 - 22, yy + sz / 2 - 22, 44)
                if on:
                    c.ell(tx + sz - 24, yy + 8, 16, 16, fill=acc())
                    c.line([(tx + sz - 20, yy + 16), (tx + sz - 17.5, yy + 19), (tx + sz - 12, yy + 13)], acc_ink(), 1.8)
                else:
                    c.ell(tx + sz - 24, yy + 8, 16, 16, outline=(90, 88, 84), width=1.4)
                c.text(tx + sz / 2, yy + sz + 14, lab, 11.5, 'SemiBold' if on else 'Medium', TEXT if on else MUTED, 'mm')
            rows = (len(it['tiles']) + per - 1) // per
            h = ty - y + rows * (sz + 36 + gap) + 6
            c.line([(x + 44, y + h), (x + CW, y + h)], (48, 47, 45), 1)
        elif kind == 'reset':
            c.text(x + 22, y + 20, 'Сбросить эту категорию', 12.5, 'Medium', TEXT2, 'lm')
            c.d.arc(c.box(x + 2, y + 14, 12, 12), 40, 330, fill=TEXT2, width=c.p(1.4))
            h = 40
        else:
            h = it.get('h', 64)
            right = 0
            if kind == 'toggle':
                right = 44
            elif kind == 'seg':
                right = seg_width(c, it['o'])
            elif kind == 'slider':
                right = it.get('w', 300)
            elif kind == 'drop':
                right = it.get('w', 230)
            elif kind == 'action':
                right = c.tw(it['v'], 12.5, 'SemiBold') + 30
            elif kind == 'keys':
                right = 160
            elif kind == 'gallery':
                right = 0
            if it.get('hl'):
                c.rect(x - 8, y + 3, CW + 16, h - 6, 12, fill=(40, 38, 36), outline=acc(110), width=1)
            if kind == 'gallery':
                hh = 64
                heading(c, x, y, hh, it['id'], it['t'], it.get('s'), 0, new=it.get('new'))
                tiles = it['tiles']
                tw_, th_ = it.get('tw', 104), it.get('th', 84)
                tx = x + 44
                ty = y + hh
                for i, tile in enumerate(tiles):
                    if tx + tw_ > x + CW:
                        tx = x + 44; ty += th_ + 30
                    sel = i == it.get('sel', 0)
                    c.rect(tx, ty, tw_, th_, 12, fill=(44, 43, 40), outline=acc() if sel else (60, 59, 56), width=1.6 if sel else 1)
                    if isinstance(tile[1], Image.Image):
                        im = tile[1].resize((c.p(tw_ - 8), c.p(th_ - 8)), Image.LANCZOS)
                        c.img.paste(im, (c.p(tx + 4), c.p(ty + 4)), rounded_mask(im.width, im.height, c.p(9)))
                    elif tile[1]:
                        c.rect(tx + 4, ty + 4, tw_ - 8, th_ - 8, 9, fill=tile[1])
                    c.text(tx + tw_ / 2, ty + th_ + 13, tile[0], 12, 'SemiBold' if sel else 'Medium', TEXT if sel else TEXT2, 'mm')
                    if len(tile) > 2 and tile[2] is not None:
                        toggle(c, tx + tw_ - 46, ty + th_ - 16, tile[2])
                    tx += tw_ + 12
                h = ty + th_ + 30 - y
            else:
                if it.get('see') and 'h' not in it:
                    h = 80
                heading(c, x, y, h, it['id'], it['t'], it.get('s'), right, it.get('see'), new=it.get('new'))
                cy = y + h / 2
                if it.get('hl'):
                    star(c, x + CW - right - (70 if it.get('changed') else 22), cy)
                if it.get('changed'):
                    tw_ = c.tw(it['t'], 14, 'SemiBold')
                    ty_ = cy - (8 if (it.get('s') or it.get('see')) else 0)
                    c.ell(x + 44 + tw_ + 8, ty_ - 3 if (it.get('s') or it.get('see')) else cy - 3, 6, 6, fill=acc())
                    rx = x + CW - right - 26
                    c.ell(rx - 13, cy - 13, 26, 26, fill=(44, 43, 40), outline=(64, 62, 58))
                    c.d.arc(c.box(rx - 6, cy - 6, 12, 12), 300, 210, fill=acc(), width=c.p(1.6))
                    c.line([(rx - 6, cy - 4), (rx - 6.5, cy + 1), (rx - 2, cy - 1)], acc(), 1.6)
                if kind == 'toggle':
                    toggle(c, x + CW - 44, cy, it.get('on', True))
                elif kind == 'seg':
                    w = seg_width(c, it['o'])
                    segmented(c, x + CW - w, cy - 15, it['o'], it['sel'])
                elif kind == 'slider':
                    w = it.get('w', 300)
                    pill_slider(c, x + CW - w, cy - 15, w, it['f'], it['v'], df=it.get('df'))
                elif kind == 'drop':
                    w = it.get('w', 230)
                    c.rect(x + CW - w, cy - 16, w, 32, 9, fill=(40, 39, 37), outline=(60, 59, 56))
                    c.text(x + CW - w + 14, cy, it['v'], 12.5, 'Medium', TEXT, 'lm')
                    chev(c, x + CW - 16, cy, down=True, k=3.5)
                elif kind == 'action':
                    w = right
                    pill(c, x + CW - w, cy - 15, w, 30, it['v'])
                elif kind == 'keys':
                    keycaps(c, x + CW, cy, it['v'])
            c.line([(x + 44, y + h), (x + CW, y + h)], (48, 47, 45), 1)
        if n:
            marks.append((n, top + (h / 2 if kind not in ('gallery',) else 32)))
        y += h
    return y


def vignette(pv):
    """K8.7: soft vignette at the preview edges."""
    from PIL import ImageDraw as _D, ImageFilter as _F
    w, h = pv.size
    m = Image.new('L', (w, h), 0)
    _D.Draw(m).rounded_rectangle((w * .04, h * .08, w * .96, h * .92), int(h * .2), fill=255)
    m = m.filter(_F.GaussianBlur(h * .12))
    dark = Image.new('RGBA', (w, h), (10, 10, 12, 120))
    dark.putalpha(m.point(lambda v: int((255 - v) * .45)))
    out = pv.copy(); out.alpha_composite(dark)
    return out


def relabel(text):
    """Old shots carry the app's old chip text; cover the whole old chip with one in the new wording."""
    def edit(pv):
        from PIL import ImageDraw as _D, ImageFont as _F
        px = pv.convert('RGB').load()
        end = 40
        for x in range(40, min(pv.width - 1, 1200)):
            r, g, b = px[x, 50]
            if r + g + b > 300:
                k = x
                if all(sum(px[xx, 50]) > 300 for xx in range(x, min(x + 30, pv.width - 1))):
                    end = x; break
        d = _D.Draw(pv, 'RGBA')
        f = _F.truetype('/usr/share/fonts/opentype/inter/Inter-SemiBold.otf', 24)
        tw = d.textlength(text, font=f)
        d.rounded_rectangle((16, 16, max(18 + tw + 70, end + 6), 86), 35, fill=(28, 34, 44, 255))
        d.ellipse((40, 45, 52, 57), fill=(242, 160, 124, 255))
        d.text((66, 51), text, font=f, fill=(240, 240, 240, 255), anchor='lm')
        return pv
    return edit


# ---------------- page ----------------
def page(*, sidebar, crumbs, title, title_badge_from, tabs, tab, items, preview=None, preview_edit=None,
         toggle_head=False, min_h=750, changes=0, side_dots=(), tip=None, tab_keys=False):
    """sidebar / title_badge_from: shot file names. preview: shot file name, an Image (908x227 logical), or None."""
    # measure
    probe = C(WW, 4000, 1.0, bg=PANE_BG)
    marks = []
    y0 = (PV_Y + PV_H + 14) if preview is not None else PV_Y + 4
    if tip:
        y0 += 46
    end = draw_rows(probe, items, y0, [])
    H = max(min_h, int(end + 24 + 64))
    c = C(WW, H, 1.0, bg=PANE_BG)
    # sidebar from the real build
    sb = shot(sidebar).crop((0, 0, SBW + 1, 750))
    sbimg = Image.new('RGB', (c.p(SBW + 1), c.p(H)), SIDEBAR_BG)
    sbimg.paste(up(sb, 2), (0, 0))
    c.img.paste(sbimg, (0, 0))
    c.line([(SBW, 750), (SBW, H)], (54, 54, 52), 1)
    for sy in side_dots:  # Idea О3: pages with changes not yet applied
        c.ell(SBW - 13, sy - 4, 8, 8, fill=acc())
    # header
    win_buttons(c)
    ic_back(c, X0 + 8, 30)
    c.text(X0 + 30, 30, crumbs[0], 12.5, 'Regular', TEXT2, 'lm')
    cx = X0 + 30 + c.tw(crumbs[0], 12.5, 'Regular') + 12
    chev(c, cx, 30, k=3.5)
    c.text(cx + 12, 30, crumbs[1], 12.5, 'SemiBold', TEXT, 'lm')
    ty = 74
    tb = shot(title_badge_from).crop((296, 59, 326, 89))
    c.img.paste(up(tb, 2), (c.p(X0), c.p(ty - 15)))
    c.text(X0 + 42, ty, title, 26, 'Bold', TEXT, 'lm')
    right = X0 + CW
    if toggle_head:
        toggle(c, right - 40, ty, True)
        right -= 54
    pb = 34
    px_ = right - pb
    c.rect(px_, ty - 17, pb, pb, 17, fill=(40, 39, 37), outline=(56, 55, 52))
    ic_layers(c, px_ + pb / 2, ty + 1)
    mon = 'Основной'
    mw = c.tw(mon, 12.5) + 56
    mx = px_ - 10 - mw
    c.rect(mx, ty - 17, mw, 34, 17, fill=(40, 39, 37), outline=(56, 55, 52))
    ic_monitor(c, mx + 19, ty)
    c.text(mx + 34, ty, mon, 12.5, 'Medium', TEXT2, 'lm')
    chev(c, mx + mw - 14, ty, down=True, k=3.5)
    # F4: simple / all
    so = ['Простые', 'Все']
    sw_ = seg_width(c, so, 12)
    segmented(c, mx - 10 - sw_, ty - 15, so, 'Все', size=12)
    # I32: keep the window on top
    pxp = mx - 10 - sw_ - 10 - 34
    c.rect(pxp, ty - 17, 34, 34, 17, fill=(40, 39, 37), outline=(56, 55, 52))
    c.line([(pxp + 17, ty - 7), (pxp + 17, ty + 3)], TEXT2, 1.6)
    c.rect(pxp + 11, ty - 9, 12, 7, 3, fill=TEXT2)
    c.line([(pxp + 11, ty + 2), (pxp + 23, ty + 2)], TEXT2, 1.6)
    c.line([(pxp + 17, ty + 3), (pxp + 17, ty + 10)], TEXT2, 1.4)
    tabs_quiet(c, X0, ty + 44, tabs, tab, CW)
    if tab_keys:  # Idea О7: Ctrl+1..9 switch tabs
        c.text(X0 + CW, ty + 44, 'Ctrl + 1…' + str(len(tabs)), 11.5, 'Medium', MUTED, 'rm')
    # preview from the real build
    if preview is not None:
        pv = shot(preview).crop((297, 151, 1205, 378)) if isinstance(preview, str) else preview
        pv = (pv if pv.width > 1000 else up(pv, 2)).convert('RGBA')
        if preview_edit:
            pv = preview_edit(pv)
        pv = vignette(pv.convert('RGBA'))
        m = rounded_mask(pv.width, pv.height, c.p(24))
        c.img.paste(pv.convert('RGB'), (c.p(X0 - 1), c.p(PV_Y)), m)
        # I2: real light and dark wallpapers
        lx, ly = X0 + CW - 172, PV_Y + PV_H - 40
        c.rect(lx, ly, 160, 28, 14, fill=(20, 20, 20), outline=(255, 255, 255))
        c.rect(lx + 3, ly + 3, 78, 22, 11, fill=(255, 255, 255))
        c.text(lx + 42, ly + 14, 'Тёмные обои', 11, 'SemiBold', (30, 30, 30), 'mm')
        c.text(lx + 120, ly + 14, 'Светлые', 11, 'SemiBold', (230, 230, 230), 'mm')
    if tip:  # Idea О5: a one-time tip under the preview
        ty2 = (PV_Y + PV_H + 10) if preview is not None else PV_Y
        c.rect(X0, ty2, CW, 36, 10, fill=(44, 40, 36), outline=acc(90))
        c.text(X0 + 14, ty2 + 18, 'Совет', 12, 'Bold', acc(), 'lm')
        c.text(X0 + 62, ty2 + 18, tip, 12, 'Regular', TEXT2, 'lm')
        c.text(X0 + CW - 14, ty2 + 18, 'Понятно', 12, 'SemiBold', TEXT, 'rm')
    draw_rows(c, items, y0, marks)
    for n, my in marks:
        marker(c, n, X0 - 13, my)
    # K9.24: thin scrollbar, only while scrolling
    c.rect(WW - 7, PV_Y + 40, 3, 120, 1.5, fill=(120, 118, 112))
    # zoom chip, bottom left
    foot = H - 58
    zx, zw = X0, 104
    c.rect(zx, foot + 10, zw, 30, 15, fill=(37, 36, 34), outline=(52, 51, 48))
    c.line([(zx + 11, foot + 25), (zx + 21, foot + 25)], TEXT2, 1.6)
    c.text(zx + zw / 2, foot + 25, '100 %', 12, 'SemiBold', TEXT, 'mm')
    c.line([(zx + zw - 21, foot + 25), (zx + zw - 11, foot + 25)], TEXT2, 1.6)
    c.line([(zx + zw - 16, foot + 20), (zx + zw - 16, foot + 30)], TEXT2, 1.6)
    # Q9.23: floating «Применить» capsule, centred; I4 «Следующее»
    if changes:
        ch = {1: '1 изменение', 2: '2 изменения', 3: '3 изменения', 4: '4 изменения'}.get(changes, f'{changes} изменений')
        cw_ = 470
        cx_ = X0 + CW / 2 - cw_ / 2
        c.rect(cx_ - 2, foot + 2, cw_ + 4, 50, 25, fill=(0, 0, 0, 70))
        c.rect(cx_, foot, cw_, 48, 24, fill=(52, 50, 47), outline=(82, 79, 74))
        c.ell(cx_ + 18, foot + 21, 7, 7, fill=acc())
        c.text(cx_ + 32, foot + 24.5, ch, 13, 'SemiBold', TEXT, 'lm')
        nx = cx_ + 32 + c.tw(ch, 13, 'SemiBold') + 16
        c.text(nx, foot + 24.5, 'Следующее ↓', 12.5, 'Medium', TEXT2, 'lm')
        c.line([(cx_ + cw_ - 196, foot + 14), (cx_ + cw_ - 196, foot + 34)], (90, 87, 82), 1)
        c.text(cx_ + cw_ - 150, foot + 24.5, 'Отменить', 13, 'SemiBold', TEXT, 'mm')
        c.rect(cx_ + cw_ - 102, foot + 7, 96, 34, 17, fill=acc())
        c.text(cx_ + cw_ - 54, foot + 24.5, 'Применить', 13, 'SemiBold', acc_ink(), 'mm')
    return c.final() if hasattr(c, 'final') else c.img.resize((WW, H), Image.LANCZOS)


# ---------------- sheet ----------------
def sheet(title, lines, main, notes, extra=()):
    """title + intro lines, the main tab full size, numbered mechanics, then other tabs at half size."""
    W = WW
    hdr = C(W, 120, 1.0, bg=(20, 20, 19))
    hdr.text(28, 36, title, 22, 'SemiBold', TEXT, 'lm')
    for i, ln in enumerate(lines):
        hdr.text(28, 70 + i * 22, ln, 14, 'Regular', TEXT2, 'lm')
    hdr_img = hdr.img.resize((W, 120), Image.LANCZOS) if hdr.img.width != W else hdr.img
    # mechanics
    probe = C(W, 3000, 1.0, bg=(20, 20, 19))
    yy = 24
    rows = []
    for n, head, body in sorted(notes):
        bl = wrap(probe, body, 13, 'Regular', W - 120)
        rows.append((n, head, bl, yy))
        yy += 26 + len(bl) * 19 + 10
    mh = int(yy + 10)
    mech = C(W, mh, 1.0, bg=(20, 20, 19))
    mech.text(28, 14, 'Как работает', 16, 'SemiBold', TEXT, 'lm')
    for n, head, bl, y in rows:
        y += 22
        marker(mech, n, 40, y)
        mech.text(60, y, head, 14, 'SemiBold', TEXT, 'lm')
        for j, ln in enumerate(bl):
            mech.text(60, y + 22 + j * 19, ln, 13, 'Regular', TEXT2, 'lm')
    parts = [hdr_img, main, fin(mech)]
    if extra:
        half = [e.resize((e.width // 2, e.height // 2), Image.LANCZOS) for e in extra]
        rows_ = []
        for i in range(0, len(half), 2):
            pair = half[i:i + 2]
            h = max(p.height for p in pair)
            row = Image.new('RGB', (W, h + 28), (20, 20, 19))
            for j, p in enumerate(pair):
                row.paste(p, (j * (W // 2), 28))
            rows_.append(row)
        lab = C(W, 40, 1.0, bg=(20, 20, 19))
        lab.text(28, 22, 'Остальные вкладки', 16, 'SemiBold', TEXT, 'lm')
        parts.append(fin(lab))
        parts += rows_
    total = sum(p.height for p in parts)
    out = Image.new('RGB', (W, total), (20, 20, 19))
    y = 0
    for p in parts:
        out.paste(p, (0, y)); y += p.height
    return out


def fin(c):
    return c.final() if hasattr(c, 'final') else c.img.resize((c.W, c.H), Image.LANCZOS)
