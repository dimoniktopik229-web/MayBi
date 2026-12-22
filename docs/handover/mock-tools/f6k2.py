import sys
sys.path.insert(0, '/home/user/mock')
from PIL import Image, ImageDraw, ImageFilter
from gfx import C, TEXT, TEXT2, MUTED, acc, acc_ink, mix, rounded_mask, cover, WALL, vgrad
import previews as P
import pg
from pg import page, sheet, put_badge, pill_slider, dial_card, marker, X0, CW
from common import R, D
from v3 import segmented, seg_width, toggle, chev, ic_back
from rbadge import badge

SH = '/home/claude/shots/after19/'


def card_cut(name, box, thr=110, close=21, k=2):
    x0, y0, x1, y1 = box
    im = Image.open(SH + name).convert('RGB').crop((297 + x0, 151 + y0, 297 + x1, 151 + y1))
    im = im.resize((im.width * k, im.height * k), Image.LANCZOS)
    m = im.convert('L').point(lambda v: 255 if v < thr else 0).filter(ImageFilter.MaxFilter(close)).filter(ImageFilter.MinFilter(close))
    m = m.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(1.2))
    out = im.convert('RGBA'); out.putalpha(m); return out


def scaled(im, k):
    return im.resize((int(im.width * k), int(im.height * k)), Image.LANCZOS)


# ---------------- F6: live editing ----------------
def f6():
    W, H = 1230, 760
    c = C(W, H, 1.0)
    bg = cover(WALL, c.p(W), c.p(H), .42, .55).convert('RGBA')
    k = c.k
    sc = 1.75 * k  # every element from the same real desktop picture, one scale
    isl = scaled(card_cut('ActivityCapsules.jpg', (358, 0, 542, 30), thr=100, k=1), sc)
    ix = int(W * .42 * k - isl.width / 2)
    bg.alpha_composite(isl, (ix, 0))
    capl = scaled(card_cut('ActivityCapsules.jpg', (160, 0, 246, 34), thr=175, close=31, k=1), sc)
    capr = scaled(card_cut('ActivityCapsules.jpg', (664, 0, 786, 36), k=1), sc)
    bg.alpha_composite(capl, (int(ix - capl.width - 10 * k), 0))
    bg.alpha_composite(capr, (int(ix + isl.width + 10 * k), 0))
    dock = scaled(card_cut('ActivityCapsules.jpg', (298, 148, 612, 190), thr=62, close=45, k=1), sc)
    bg.alpha_composite(dock, (int(W * .42 * k - dock.width / 2), int((H - 16) * k - dock.height)))
    c.img = bg.convert('RGB'); c.d = ImageDraw.Draw(c.img, 'RGBA')
    # ruler and the old size, on the real island
    il, ir = ix / k + 4, (ix + isl.width) / k - 4
    old = (ir - il) * 228 / 260
    oc = (il + ir) / 2
    c.d.rounded_rectangle(c.box(oc - old / 2, 2, old, 44), c.p(14), outline=(255, 255, 255, 160), width=c.p(1.4))
    c.text(oc - old / 2 + 6, 60, 'было 228', 11.5, 'SemiBold', (255, 255, 255), 'lm')
    c.line([(il, 80), (ir, 80)], acc(), 2)
    for xx in (il, ir):
        c.line([(xx, 72), (xx, 88)], acc(), 2)
    c.rect(oc - 40, 68, 80, 24, 12, fill=(20, 20, 20), outline=acc(), width=1.4)
    c.text(oc, 80, '260 пкс', 12, 'SemiBold', acc(), 'mm')
    # compact settings window
    wx, wy, ww, wh = 842, 110, 360, 560
    sh = Image.new('RGBA', c.img.size, (0, 0, 0, 0))
    ImageDraw.Draw(sh).rounded_rectangle(c.box(wx, wy + 10, ww, wh), c.p(18), fill=(0, 0, 0, 150))
    c.img.paste(Image.new('RGB', c.img.size, (0, 0, 0)), (0, 0), sh.filter(ImageFilter.GaussianBlur(c.p(18))).getchannel('A'))
    c.img.paste(cover(WALL, c.p(W), c.p(H), .42, .55), (0, 0), Image.new('L', c.img.size, 0))
    c.rect(wx, wy, ww, wh, 18, fill=(30, 30, 29), outline=(70, 68, 64))
    ic_back(c, wx + 22, wy + 26)
    c.text(wx + 40, wy + 26, 'Положение и размер', 14, 'SemiBold', TEXT, 'lm')
    # restore button
    c.rect(wx + ww - 44, wy + 12, 30, 28, 8, fill=(44, 43, 40))
    for sx, sy in ((-1, -1), (1, 1)):
        cx_, cy_ = wx + ww - 29, wy + 26
        c.line([(cx_ + sx * 3, cy_ + sy * 7), (cx_ + sx * 7, cy_ + sy * 7), (cx_ + sx * 7, cy_ + sy * 3)], TEXT2, 1.4)
    c.text(wx + 22, wy + 56, 'Превью — твой настоящий экран', 11.5, 'Medium', acc(), 'lm')
    y = wy + 76
    # preset
    c.text(wx + 22, y + 10, 'Готовый размер', 12.5, 'SemiBold', TEXT, 'lm')
    segmented(c, wx + 22, y + 22, ['Узкий', 'Обычный', 'Широкий', 'Свой'], 'Свой', h=26, size=11.5)
    y += 64
    # active dial card
    c.rect(wx + 14, y, ww - 28, 150, 14, fill=(40, 37, 34), outline=acc(), width=1.6)
    put_badge(c, 'Closed width', wx + 28, y + 14)
    c.text(wx + 66, y + 28, 'Ширина закрытого острова', 13, 'SemiBold', TEXT, 'lm')
    from v3 import arc_gauge, round_btn
    arc_gauge(c, wx + ww / 2, y + 98, 44, .5, '260', 'пкс', state='drag')
    round_btn(c, wx + ww / 2 - 78, y + 102, '-'); round_btn(c, wx + ww / 2 + 78, y + 102, '+')
    y += 162
    for ident, t, f, v in (('Closed height', 'Высота', .3, '32 пкс'), ('Corner radius', 'Радиус угла', .42, '20 пкс'), ('Horizontal position', 'По горизонтали', .5, '50 %')):
        put_badge(c, ident, wx + 22, y + 6, 24)
        c.text(wx + 56, y + 18, t, 12.5, 'SemiBold', TEXT, 'lm')
        pill_slider(c, wx + ww - 22 - 150, y + 5, 150, f, v, h=26)
        y += 44
    c.line([(wx, wy + wh - 56), (wx + ww, wy + wh - 56)], (54, 53, 50), 1)
    c.ell(wx + 22, wy + wh - 31, 6, 6, fill=acc())
    c.text(wx + 34, wy + wh - 28, '2 изменения', 12, 'Medium', TEXT2, 'lm')
    c.rect(wx + ww - 22 - 104, wy + wh - 44, 104, 32, 10, fill=acc())
    c.text(wx + ww - 22 - 52, wy + wh - 28, 'Применить', 12.5, 'SemiBold', acc_ink(), 'mm')
    c.text(wx + ww - 22 - 104 - 50, wy + wh - 28, 'Отменить', 12.5, 'SemiBold', TEXT, 'mm')
    # hint chip
    c.rect(24, 120, 330, 34, 17, fill=(20, 20, 20), outline=acc(), width=1.2)
    c.text(40, 137, 'Правка на живом экране · Esc вернёт окно', 12, 'SemiBold', TEXT, 'lm')
    # markers
    for n, (mx, my) in enumerate([(oc + 62, 80), (wx - 14, wy + 26), (wx - 14, wy + 56), (wx - 14, wy + 210), (wx - 14, wy + wh - 28)], 1):
        marker(c, n, mx, my)
    return c.final()


F6_NOTES = [
    (1, 'Настоящий экран вместо превью', 'Изменения видны сразу на твоём столе: остров, капсулы и док. Под островом линейка с новым размером, белой рамкой показан прежний размер («было 228»).'),
    (2, 'Как включается', 'Кнопка «Править на живом экране» в панели превью или само, когда начинаешь тянуть дугу или ползунок, если включено «Сжимать окно при правке». Кнопка с двумя стрелками или Esc возвращает обычное окно.'),
    (3, 'Окно сжимается сбоку', 'Узкая колонка 360 пкс у правого края (или у левого, если остров справа). В ней только текущая вкладка страницы, превью нет: превью — сам экран.'),
    (4, 'Что меняется', 'Пока тянешь, MayBi показывает черновик прямо на столе. Если отпустить и подождать, черновик остаётся видимым, пока не нажмёшь «Применить» или «Отменить».'),
    (5, 'Применить и Отменить', 'Те же кнопки, что в большом окне. «Отменить» возвращает стол к сохранённому виду; при выходе из режима без применения правки остаются в черновике.'),
]


# ---------------- K2: group cover ----------------
def hero():
    b = cover(WALL, 1816, 454, .42, .62).convert('RGBA')
    sc = 2.0
    isl = scaled(card_cut('ActivityCapsules.jpg', (358, 0, 542, 30), thr=100, k=1), sc)
    capl = scaled(card_cut('ActivityCapsules.jpg', (160, 0, 246, 34), thr=175, close=31, k=1), sc)
    capr = scaled(card_cut('ActivityCapsules.jpg', (664, 0, 786, 36), k=1), sc)
    dock = scaled(card_cut('ActivityCapsules.jpg', (298, 148, 612, 190), thr=62, close=45, k=1), sc)
    cx = 1180
    b.alpha_composite(isl, (cx - isl.width // 2, 0))
    b.alpha_composite(capl, (cx - isl.width // 2 - capl.width - 16, 0))
    b.alpha_composite(capr, (cx + isl.width // 2 + 16, 0))
    b.alpha_composite(dock, (cx - dock.width // 2, 454 - dock.height - 26))
    g = Image.new('RGBA', b.size, (0, 0, 0, 0)); d = ImageDraw.Draw(g)
    for i in range(700):
        d.line((i, 0, i, 454), fill=(14, 14, 16, int(190 * (1 - i / 700) ** 1.4)))
    b.alpha_composite(g)
    d = ImageDraw.Draw(b, 'RGBA')
    d.text((56, 250), 'Остров и капсулы', font=P.font('Bold', 62), fill=(255, 255, 255, 255), anchor='lm')
    d.text((58, 310), '5 страниц · всё включено · изменено вчера', font=P.font('Medium', 25), fill=(230, 226, 220, 255), anchor='lm')
    x = 56
    for lab in ('Остров', 'Капсулы'):
        w = 210
        d.rounded_rectangle((x, 356, x + w, 414), 29, fill=(20, 20, 20, 255))
        d.text((x + 24, 385), lab, font=P.font('SemiBold', 23), fill=(255, 255, 255, 255), anchor='lm')
        d.rounded_rectangle((x + w - 84, 369, x + w - 20, 401), 16, fill=(242, 160, 124, 255))
        d.ellipse((x + w - 50, 371, x + w - 22, 399), fill=(255, 255, 255, 255))
        x += w + 16
    return b


def subpages(c, x, y, w):
    items = [('Положение и размер', '228 × 32 пкс · по центру', 'Layout.jpg', None),
             ('Отображение и скрытие', 'Край вкл · кино выкл', 'Visibility.jpg', None),
             ('Управление', 'Колесо: громкость', None, 'Mouse wheel'),
             ('Питомец острова', 'Искра · Спокойный', 'IslandPet.jpg', None),
             ('Капсулы активностей', 'Слева: сеть · справа: 4', 'ActivityCapsules.jpg', None)]
    cw, ch, gap = (w - 24) / 3, 196, 12
    for i, (t, sub, shot, ident) in enumerate(items):
        cx = x + (i % 3) * (cw + gap); cy = y + (i // 3) * (ch + gap)
        c.rect(cx, cy, cw, ch, 16, fill=(40, 39, 37), outline=(56, 55, 52))
        tw, th = cw - 16, 112
        if shot:
            im = Image.open(SH + shot).convert('RGB').crop((297, 151, 1205, 378))
            im = cover(im, c.p(tw), c.p(th), .5, .3)
        else:
            im = vgrad(c.p(tw), c.p(th), (48, 46, 52), (30, 29, 33))
            bb = badge(ident, c.p(48), 'mouse'); im = im.convert('RGBA'); im.alpha_composite(bb, ((im.width - bb.width) // 2, (im.height - bb.height) // 2)); im = im.convert('RGB')
        c.img.paste(im, (c.p(cx + 8), c.p(cy + 8)), rounded_mask(im.width, im.height, c.p(11)))
        c.text(cx + 14, cy + 140, t, 14, 'SemiBold', TEXT, 'lm')
        c.text(cx + 14, cy + 164, sub, 12, 'Regular', TEXT2, 'lm')
        chev(c, cx + cw - 18, cy + 152, k=4)
    marker(c, 1, x - 13, y - 120)
    # "often changed" tile
    cx = x + 2 * (cw + gap); cy = y + (ch + gap)
    marker(c, 3, cx - 6, cy + 22)
    c.rect(cx, cy, cw, ch, 16, fill=(36, 35, 33), outline=(56, 55, 52))
    c.text(cx + 14, cy + 22, 'Часто меняешь', 13, 'SemiBold', acc(), 'lm')
    for j, (ident, t) in enumerate((('Closed width', 'Ширина острова'), ('Always tucked', 'Сворачивать к краю'), ('Clock position', 'Положение часов'))):
        put_badge(c, ident, cx + 14, cy + 44 + j * 46, 26)
        c.text(cx + 50, cy + 57 + j * 46, t, 12.5, 'SemiBold', TEXT, 'lm')
        chev(c, cx + cw - 18, cy + 57 + j * 46, k=3.5)
    return 2 * (ch + gap)


def k2():
    items = [dict(k='raw', draw=subpages, n=2), dict(k='note', t='Нажми карточку, чтобы открыть страницу. Числа на карточках — текущие значения.')]
    img = page(sidebar='Layout.jpg', crumbs=('Настройки', 'Остров и капсулы'), title='Остров и капсулы', title_badge_from='Layout.jpg',
               tabs=(), tab='', items=items, preview=hero(), min_h=900)
    return img


K2_NOTES = [
    (1, 'Обложка группы', 'Большая шапка из настоящих элементов этой группы: остров, капсулы, док на твоих обоях. Слева название и сводка, справа общие выключатели группы (Остров, Капсулы). Обложка живая: меняется вместе с настройками.'),
    (2, 'Страницы группы карточками', 'У каждой страницы карточка с её превью и текущими значениями («228 × 32 пкс · по центру»). Без превью (Управление) карточка показывает значок.'),
    (3, 'Часто меняешь', 'Три настройки этой группы, которые ты меняешь чаще всего, со ссылкой прямо на строку.'),
    (4, 'Где появляется', 'Открывается по клику на название группы в боковом меню. Боковое меню по-прежнему раскрывает список страниц.'),
]

if __name__ == '__main__':
    a = sheet('Ф6 · Правка на живом экране', ['Окно настроек сжимается в колонку сбоку, превью — твой настоящий экран.',
                                              'Остров, капсулы и док на картинке настоящие, из сборки.'], f6(), F6_NOTES)
    a.save('/home/claude/mk/f6-live.png'); print(a.size)
    b = k2()
    # marker for the cover
    bb = sheet('К2 · Обложка группы', ['Страница группы «Остров и капсулы»: обложка, страницы карточками и частые настройки.',
                                       'Обложка собрана из настоящих элементов сборки.'], b, K2_NOTES)
    bb.save('/home/claude/mk/k2-cover.png'); print(bb.size)
