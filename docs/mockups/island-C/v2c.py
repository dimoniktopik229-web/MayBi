import sys
sys.path.insert(0, '/home/user/mock')
from isl import *
from variants import a, slider, footer_pills, label, header, TITLE, ARTIST, MUT, BG, FRAC
from PIL import Image, ImageDraw

FIL = 18          # smooth top fillet, no outline
COVER_GLOW = (24, 80, 104)
SOFT_ACC = (190, 235, 245)


def isl(base, x, y, w, h, tint, glow_at):
    island(base, x, y, w, h, 'classic', glow=(glow_at + (COVER_GLOW,)) if tint else None, r=28, fillet=FIL, line=False)


def play_btn(d, cx, cy, r, tint, bg):
    if tint:
        d.ellipse([p(cx - r), p(cy - r), p(cx + r), p(cy + r)], fill=a(ACC, .3, bg))
        d.ellipse([p(cx - r), p(cy - r), p(cx + r), p(cy + r)], outline=a(ACC, .9, bg), width=p(1.4))
        pause(d, cx, cy, r * .62, WHITE)
    else:
        d.ellipse([p(cx - r), p(cy - r), p(cx + r), p(cy + r)], fill=a(WHITE, .14, bg))
        pause(d, cx, cy, r * .62, WHITE)


def hover_view(base, x, y, tint):
    """Variant C as the hover view, rounded square cover."""
    W, h = 440, 248
    isl(base, x, y, W, h, tint, (70, 70, 150))
    d = ImageDraw.Draw(base)
    acc = ACC if tint else (235, 238, 244)
    sub = (140, 190, 204) if tint else MUT
    paste_cover(base, x + 18, y + 18, 104, 22)
    tx = x + 140
    text(d, tx, y + 24, 'ЗУБАРЕВ СМОТРИТ ▶', 'Bold', 16)
    text(d, tx, y + 45, '«ЗВОНОК»', 'Bold', 16)
    text(d, tx, y + 70, ARTIST, 'Medium', 12.5, sub)
    slider(d, tx, x + W - 22, y + 104, FRAC, 5, acc, a(WHITE, .13, BG), knob=11)
    text(d, tx, y + 113, '5:39', 'Medium', 10.5, MUT)
    text(d, x + W - 22, y + 113, '1:29:50', 'Medium', 10.5, MUT, 'ra')
    cx, cy = x + W / 2, y + 160
    skip(d, cx - 64, cy, 17, a(WHITE, .85, BG), back=True)
    play_btn(d, cx, cy, 23, tint, BG)
    skip(d, cx + 64, cy, 17, a(WHITE, .85, BG))
    vy = y + 206
    speaker(d, x + 32, vy, 13, a(WHITE, .75, BG))
    slider(d, x + 52, x + W - 92, vy, .68, 4, a(SOFT_ACC if tint else WHITE, .95, BG), a(WHITE, .12, BG), knob=10)
    output(d, x + W - 66, vy, 12, a(WHITE, .7, BG))
    mixer(d, x + W - 36, vy, 12, a(WHITE, .7, BG))
    footer_pills(d, x + W / 2, y + h - 14, col=SOFT_ACC if tint else WHITE)


# ---- small icons for the expanded panel's top bar ----
def ic_play(d, cx, cy, s, col):
    d.ellipse([p(cx - s / 2), p(cy - s / 2), p(cx + s / 2), p(cy + s / 2)], outline=col, width=p(1.5))
    tri(d, cx + s * .06, cy, s * .38, col)


def ic_cards(d, cx, cy, s, col):
    rr(d, (cx - s * .2, cy - s * .5, cx + s * .5, cy + s * .3), 2.5, outline=col, width=1.4)
    rr(d, (cx - s * .5, cy - s * .25, cx + s * .2, cy + s * .5), 2.5, fill=col)


def ic_weather(d, cx, cy, s, col):
    d.ellipse([p(cx - s * .45), p(cy - s * .45), p(cx + s * .1), p(cy + s * .1)], outline=col, width=p(1.4))
    rr(d, (cx - s * .35, cy, cx + s * .5, cy + s * .42), s * .2, fill=col)


def ic_note(d, cx, cy, s, col):
    rr(d, (cx - s * .38, cy - s * .5, cx + s * .38, cy + s * .5), 2.5, outline=col, width=1.4)
    for k in (-.15, .1):
        d.line([(p(cx - s * .2), p(cy + k * s)), (p(cx + s * .2), p(cy + k * s))], fill=col, width=p(1.3))


def ic_spark(d, cx, cy, s, col):
    pts = []
    for i in range(8):
        ang = math.pi / 4 * i - math.pi / 2
        rad = s * (.5 if i % 2 == 0 else .14)
        pts.append((p(cx + rad * math.cos(ang)), p(cy + rad * math.sin(ang))))
    d.polygon(pts, fill=col)


def ic_bell(d, cx, cy, s, col):
    d.pieslice([p(cx - s * .38), p(cy - s * .5), p(cx + s * .38), p(cy + s * .3)], 180, 360, fill=col)
    rr(d, (cx - s * .38, cy - s * .12, cx + s * .38, cy + s * .25), 1, fill=col)
    rr(d, (cx - s * .5, cy + s * .2, cx + s * .5, cy + s * .3), 1, fill=col)
    d.ellipse([p(cx - s * .12), p(cy + s * .33), p(cx + s * .12), p(cy + s * .55)], fill=col)


def ic_tune(d, cx, cy, s, col):
    for k, kx in ((-.22, .2), (.22, -.2)):
        d.line([(p(cx - s / 2), p(cy + k * s)), (p(cx + s / 2), p(cy + k * s))], fill=col, width=p(1.4))
        d.ellipse([p(cx + kx * s - s * .14), p(cy + k * s - s * .14), p(cx + kx * s + s * .14), p(cy + k * s + s * .14)], fill=(26, 27, 31), outline=col, width=p(1.4))


def ic_lyrics(d, cx, cy, s, col):
    for i, k in enumerate((-.3, 0, .3)):
        d.line([(p(cx - s / 2), p(cy + k * s)), (p(cx + s * (.5 if i < 2 else .1)), p(cy + k * s))], fill=col, width=p(1.5))


def click_view(base, x, y, tint):
    """The big panel that opens on click, redesigned in the variant C spirit."""
    W, H = 700, 352
    isl(base, x, y, W, H, tint, (110, 120, 220))
    d = ImageDraw.Draw(base)
    acc = ACC if tint else (235, 238, 244)
    sub = (140, 190, 204) if tint else MUT
    # top bar
    rr(d, (x + 22, y + 14, x + 46, y + 38), 8, fill=a(WHITE, .1, BG))
    rr(d, (x + 28, y + 21, x + 40, y + 31), 3, fill=(255, 196, 92))
    tabs = [ic_play, ic_cards, ic_weather, ic_note, ic_spark]
    tw = 40
    tx0 = x + W / 2 - tw * len(tabs) / 2
    rr(d, (tx0 - 4, y + 10, tx0 + tw * len(tabs) + 4, y + 42), 16, fill=a(WHITE, .05, BG))
    for i, fn in enumerate(tabs):
        cx = tx0 + tw * i + tw / 2
        if i == 0:
            rr(d, (cx - 17, y + 13, cx + 17, y + 39), 13, fill=a(WHITE, .14, BG))
        fn(d, cx, y + 26, 14, a(WHITE, .95 if i == 0 else .6, BG))
    ic_bell(d, x + W - 66, y + 26, 14, a(WHITE, .75, BG))
    d.ellipse([p(x + W - 60), p(y + 17), p(x + W - 54), p(y + 23)], fill=acc)
    ic_tune(d, x + W - 34, y + 26, 14, a(WHITE, .75, BG))
    # left: player
    paste_cover(base, x + 24, y + 62, 112, 22)
    tx = x + 154
    text(d, tx, y + 70, 'ЗУБАРЕВ СМОТРИТ ▶', 'Bold', 17)
    text(d, tx, y + 93, '«ЗВОНОК»', 'Bold', 17)
    text(d, tx, y + 120, ARTIST, 'Medium', 13, sub)
    lx2 = x + 396
    slider(d, x + 24, lx2, y + 200, FRAC, 5, acc, a(WHITE, .13, BG), knob=12)
    text(d, x + 24, y + 210, '5:39', 'Medium', 11, MUT)
    text(d, lx2, y + 210, '1:29:50', 'Medium', 11, MUT, 'ra')
    cx, cy = x + 210, y + 258
    skip(d, cx - 68, cy, 18, a(WHITE, .85, BG), back=True)
    play_btn(d, cx, cy, 25, tint, BG)
    skip(d, cx + 68, cy, 18, a(WHITE, .85, BG))
    d.ellipse([p(lx2 - 34), p(cy - 17), p(lx2), p(cy + 17)], fill=a(WHITE, .07, BG))
    ic_lyrics(d, lx2 - 17, cy, 13, a(WHITE, .8, BG))
    vy = y + 314
    speaker(d, x + 34, vy, 13, a(WHITE, .75, BG))
    slider(d, x + 54, x + 266, vy, .68, 4, a(SOFT_ACC if tint else WHITE, .95, BG), a(WHITE, .12, BG), knob=10)
    rr(d, (x + 284, vy - 15, x + 372, vy + 15), 15, fill=a(WHITE, .07, BG))
    output(d, x + 300, vy, 11, a(WHITE, .75, BG))
    text(d, x + 314, vy - 7.5, 'Авто', 'SemiBold', 11.5, a(WHITE, .85, BG))
    chevron(d, x + 358, vy, 7, a(WHITE, .6, BG))
    mixer(d, lx2 - 4, vy, 12, a(WHITE, .7, BG))
    # right: lyrics card
    card = a(WHITE, .045, BG)
    rx1, rx2 = x + 420, x + W - 18
    rr(d, (rx1, y + 58, rx2, y + H - 18), 22, fill=card)
    rr(d, (rx1 + 14, y + 72, rx1 + 132, y + 100), 14, fill=a(WHITE, .08, card))
    ic_lyrics(d, rx1 + 30, y + 86, 10, a(WHITE, .8, card))
    text(d, rx1 + 42, y + 78.5, 'Текст песни', 'SemiBold', 11.5, a(WHITE, .9, card))
    chevron(d, rx1 + 120, y + 86, 7, a(WHITE, .6, card))
    mid = (rx1 + rx2) / 2
    text(d, mid, y + 186, 'Пока нет текста', 'SemiBold', 16, a(WHITE, .85, card), 'mm')
    text(d, mid, y + 210, 'Ищу текст с таймингом…', 'Medium', 11.5, MUT, 'mm')
    for i in range(3):
        d.ellipse([p(mid - 14 + i * 12), p(y + 232), p(mid - 9 + i * 12), p(y + 237)], fill=a(acc, .35 + .25 * i, card))


def render_hover(out):
    base = backdrop(1040, 440, seed=5)
    header(base, 'Вариант C · при наведении', 'Квадратная обложка, плавные края без линии. Слева обычный вид, справа с включённым «Цвета обложки».')
    label(base, 56, 100, 'Обычно')
    label(base, 568, 100, 'Цвета обложки включены')
    hover_view(base, 56, 128, False)
    hover_view(base, 568, 128, True)
    save(base, out)


def render_click(out):
    base = backdrop(1540, 540, seed=9)
    header(base, 'Вариант C · по клику', 'Тот же стиль в большой панели: мягкие кнопки, громкость и выход звука внизу, текст песни в своей карточке.')
    label(base, 56, 100, 'Обычно')
    label(base, 806, 100, 'Цвета обложки включены')
    click_view(base, 40, 128, False)
    click_view(base, 790, 128, True)
    save(base, out)


def render_edge(out):
    """Close-up of the new edge next to the old one."""
    base = backdrop(640, 260, seed=2)
    d = ImageDraw.Draw(base)
    label(base, 40, 24, 'Было')
    label(base, 360, 24, 'Стало')
    island(base, 60, 60, 200, 150, 'classic', r=26, fillet=10, line=True)
    island(base, 380, 60, 200, 150, 'classic', r=28, fillet=FIL, line=False)
    big = base.resize((base.size[0] * 2, base.size[1] * 2), Image.LANCZOS)
    save(base, out)


if __name__ == '__main__':
    o = sys.argv[1]
    render_hover(f'{o}/island-C2-hover.png')
    render_click(f'{o}/island-C2-click.png')
    render_edge(f'{o}/island-C2-edge.png')
