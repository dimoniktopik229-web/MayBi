import sys
sys.path.insert(0, '/home/user/mock')
from isl import *
from variants import a, slider, label, header, ARTIST, MUT, BG, FRAC
from v2c import (isl, play_btn, ic_play, ic_cards, ic_weather, ic_note, ic_spark, ic_bell,
                 ic_tune, ic_lyrics, SOFT_ACC)
from v3click import W, round_btn, dots3, stage_view
import v3click
from PIL import Image, ImageDraw

TABS = [(ic_play, 'Музыка'), (ic_cards, 'Буфер'), (ic_weather, 'Погода'), (ic_note, 'Заметки'), (ic_spark, 'Быстрый доступ')]
v3click.TABS = TABS


def iskra(d, x, y):
    """Iskra, the yellow companion, as the top-left button."""
    rr(d, (x, y, x + 26, y + 26), 9, fill=a(WHITE, .08, BG))
    d.ellipse([p(x + 5), p(y + 6), p(x + 21), p(y + 22)], fill=(255, 200, 70))
    for ex in (10.5, 15.5):
        d.ellipse([p(x + ex - 1.4), p(y + 11.5), p(x + ex + 1.4), p(y + 15.5)], fill=(40, 30, 20))


v3click.app_dot = lambda d, x, y: iskra(d, x - 2, y - 2)


def tabs_bar(d, x, y, w, style, bg=BG):
    """Top bar: Iskra left, tabs in the middle in the chosen style, bell and settings right."""
    iskra(d, x + 20, y + 15)
    f = fnt('SemiBold', 11.5)
    cy = y + 28
    if style == 'IconsLabels':
        widths = [d.textlength(t, font=f) / S + 42 for _, t in TABS]
    elif style == 'Icons':
        widths = [40] * len(TABS)
    elif style == 'Bars':
        widths = [30] * len(TABS)
    else:
        widths = [18] * len(TABS)
    total = sum(widths) + 8
    x1 = x + w / 2 - total / 2
    rr(d, (x1, y + 12, x1 + total, y + 44), 16, fill=a(WHITE, .05, bg))
    cx = x1 + 4
    for i, ((fn, t), wd) in enumerate(zip(TABS, widths)):
        act = i == 0
        if style == 'IconsLabels':
            if act:
                rr(d, (cx, y + 15, cx + wd, y + 41), 13, fill=a(WHITE, .15, bg))
            fn(d, cx + 16, cy, 12, a(WHITE, .95 if act else .55, bg))
            text(d, cx + 29, cy - 7.5, t, 'SemiBold', 11.5, WHITE if act else MUT)
        elif style == 'Icons':
            if act:
                rr(d, (cx + 3, y + 15, cx + wd - 3, y + 41), 13, fill=a(WHITE, .15, bg))
            fn(d, cx + wd / 2, cy, 14, a(WHITE, .95 if act else .55, bg))
        elif style == 'Bars':
            bw = 22 if act else 14
            rr(d, (cx + wd / 2 - bw / 2, cy - 2, cx + wd / 2 + bw / 2, cy + 2), 2, fill=a(WHITE, .9 if act else .3, bg))
        else:
            if act:
                rr(d, (cx + 1, cy - 3, cx + 17, cy + 3), 3, fill=a(WHITE, .9, bg))
            else:
                d.ellipse([p(cx + 6), p(cy - 3), p(cx + 12), p(cy + 3)], fill=a(WHITE, .3, bg))
        cx += wd
    ic_bell(d, x + w - 66, cy, 14, a(WHITE, .7, bg))
    d.ellipse([p(x + w - 60), p(y + 19), p(x + w - 54), p(y + 25)], fill=(235, 238, 244))
    ic_tune(d, x + w - 34, cy, 14, a(WHITE, .7, bg))


def no_lyrics_view(base, x, y, tint, style='IconsLabels'):
    H = 352
    isl(base, x, y, W, H, tint, (150, 110, 230))
    d = ImageDraw.Draw(base)
    acc = ACC if tint else (235, 238, 244)
    sub = (140, 190, 204) if tint else MUT
    tabs_bar(d, x, y, W, style)
    x0, x1 = x + 26, x + W - 26
    paste_cover(base, x0, y + 60, 128, 26)
    tx = x0 + 150
    text(d, tx, y + 72, 'ЗУБАРЕВ СМОТРИТ ▶', 'Bold', 21)
    text(d, tx, y + 100, '«ЗВОНОК»', 'Bold', 21)
    text(d, tx, y + 132, ARTIST, 'Medium', 14, sub)
    rr(d, (tx, y + 158, tx + 150, y + 182), 12, fill=a(WHITE, .06, BG))
    ic_lyrics(d, tx + 14, y + 170, 9, a(WHITE, .55, BG))
    text(d, tx + 26, y + 163.5, 'Текста песни нет', 'Medium', 11, MUT)
    slider(d, x0, x1, y + 216, FRAC, 6, acc, a(WHITE, .12, BG), knob=13)
    text(d, x0, y + 228, '5:39', 'Medium', 11, MUT)
    text(d, x1, y + 228, '1:29:50', 'Medium', 11, MUT, 'ra')
    cx, cy = x + W / 2, y + 268
    skip(d, cx - 74, cy, 19, a(WHITE, .85, BG), back=True)
    play_btn(d, cx, cy, 27, tint, BG)
    skip(d, cx + 74, cy, 19, a(WHITE, .85, BG))
    vy = y + 322
    speaker(d, x0 + 10, vy, 13, a(WHITE, .75, BG))
    slider(d, x0 + 30, x0 + 270, vy, .68, 4, a(SOFT_ACC if tint else WHITE, .95, BG), a(WHITE, .12, BG), knob=10)
    rr(d, (x1 - 128, vy - 15, x1 - 40, vy + 15), 15, fill=a(WHITE, .07, BG))
    output(d, x1 - 112, vy, 11, a(WHITE, .75, BG))
    text(d, x1 - 98, vy - 7.5, 'Авто', 'SemiBold', 11.5, a(WHITE, .85, BG))
    chevron(d, x1 - 54, vy, 7, a(WHITE, .6, BG))
    mixer(d, x1 - 10, vy, 12, a(WHITE, .7, BG))


def lyrics_view(base, x, y, tint):
    stage_view(base, x, y, tint)


def render_layouts(out):
    base = backdrop(1540, 560, seed=9)
    header(base, 'Меню по клику: сам выбирает вид', 'Есть текст песни: «Сцена с текстом». Нет текста: крупная обложка и плеер на всю ширину. Вкладки сверху как на твоём фото.')
    label(base, 56, 100, 'Текста нет')
    label(base, 806, 100, 'Текст есть')
    no_lyrics_view(base, 40, 128, False)
    lyrics_view(base, 790, 128, False)
    save(base, out)


def render_tabs(out):
    base = backdrop(1540, 470, seed=4)
    header(base, 'Вкладки сверху слушаются настройки', 'Тот же бар в каждом стиле из настройки навигации панели.')
    styles = [('Точки', 'Dots'), ('Полоски', 'Bars'), ('Значки', 'Icons'), ('Значки с текстом', 'IconsLabels')]
    for i, (name, st) in enumerate(styles):
        col, row = i % 2, i // 2
        x, y = 40 + col * 750, 120 + row * 160
        label(base, x + 16, y, name)
        island(base, x, y + 26, W, 60, 'classic', r=24, fillet=18, line=False)
        tabs_bar(ImageDraw.Draw(base), x, y + 26, W, st)
    save(base, out)


if __name__ == '__main__':
    o = sys.argv[1]
    render_layouts(f'{o}/click-3-auto.png')
    render_tabs(f'{o}/click-3-tabs.png')
