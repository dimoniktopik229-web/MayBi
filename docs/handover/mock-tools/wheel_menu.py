import sys
sys.path.insert(0, '/home/user/mock')
from PIL import Image, ImageDraw, ImageFilter
from gfx import C, TEXT, TEXT2, MUTED, acc, acc_ink, mix, rounded_mask, cover, WALL, vgrad
import previews as P
from pg import put_badge, marker, sheet
from v3 import toggle, segmented
from f6k2 import card_cut, scaled

W = 1230


def wheel(c, cx, cy, vals, cur, unit, scale=1.0):
    """Timer-style wheel: centre number plain, neighbours smaller and fading."""
    for i, v in enumerate(vals):
        dpos = i - cur
        x = cx + dpos * 58 * scale
        a = max(0, 1 - abs(dpos) * .38)
        size = (26 if dpos == 0 else 20 - abs(dpos) * 2) * scale
        col = TEXT if dpos == 0 else mix((34, 33, 31), (220, 216, 210), a)
        c.text(x, cy, str(v), size, 'Bold' if dpos == 0 else 'SemiBold', col, 'mm')
    c.text(cx, cy + 22 * scale, unit, 11 * scale, 'Medium', acc(), 'mm')
    c.line([(cx - 26 * scale, cy - 22 * scale), (cx + 26 * scale, cy - 22 * scale)], acc(), 2)
    c.line([(cx - 26 * scale, cy + 34 * scale), (cx + 26 * scale, cy + 34 * scale)], acc(), 2)


def wheel_sheet():
    c = C(W, 520, 1.0, bg=(32, 32, 31))
    c.text(28, 34, 'Колесо для чисел (У2)', 18, 'SemiBold', TEXT, 'lm')
    c.text(28, 60, 'Как в таймерах: число по центру обычное, соседи по бокам меньше и прозрачнее. Тянешь — колесо крутится с лёгкими щелчками.', 13, 'Regular', TEXT2, 'lm')
    # row in a page
    y = 110
    c.rect(28, y, W - 56, 84, 14, fill=(38, 37, 35))
    put_badge(c, 'Corner radius', 44, y + 28)
    c.text(88, y + 34, 'Радиус угла', 14, 'SemiBold', TEXT, 'lm')
    c.text(88, y + 54, 'Скругляет нижние углы острова.', 12, 'Regular', TEXT2, 'lm')
    c.rect(W - 56 - 330, y + 12, 316, 60, 14, fill=(30, 30, 29), outline=(60, 58, 55))
    wheel(c, W - 56 - 172, y + 38, [16, 18, 20, 22, 24], 2, 'пкс')
    marker(c, 1, W - 56 - 350, y + 42)
    # states
    y = 230
    states = [('Покой', 2, None), ('Тянешь вправо', 3, 'drag'), ('Shift: шаг 5', 2, 'shift'), ('Край диапазона', 0, 'edge')]
    for i, (lab, cur, st) in enumerate(states):
        x = 28 + i * 296
        c.rect(x, y, 280, 170, 16, fill=(38, 37, 35), outline=acc() if st == 'drag' else (56, 55, 52), width=1.4 if st == 'drag' else 1)
        c.text(x + 16, y + 22, f'{i + 1}. {lab}', 13, 'SemiBold', TEXT, 'lm')
        vals = {None: [16, 18, 20, 22, 24], 'drag': [18, 20, 22, 24, 26], 'shift': [10, 15, 20, 25, 30], 'edge': [0, 2, 4, 6, 8]}[st]
        c.rect(x + 20, y + 52, 240, 80, 14, fill=(30, 30, 29))
        wheel(c, x + 140, y + 86, vals, cur if st != 'drag' else 2, 'пкс', .9)
        if st == 'drag':
            P_c = c
            c.line([(x + 110, y + 146), (x + 170, y + 146)], acc(), 2)
            c.line([(x + 164, y + 141), (x + 170, y + 146), (x + 164, y + 151)], acc(), 2)
        if st == 'edge':
            c.rect(x + 20, y + 52, 6, 80, 3, fill=acc(160))
        c.text(x + 140, y + 156, {None: 'колёсико мыши тоже крутит', 'drag': 'щелчок на каждом шаге', 'shift': 'Alt — точно, по 0,1', 'edge': 'край пружинит'}[st], 11.5, 'Regular', TEXT2, 'mm')
    c.text(28, 440, 'Где: во всех строках с числом вместо ползунка-пилюли и в полях чисел. В дугах (пары чисел) колесо стоит в центре дуги.', 12.5, 'Regular', TEXT2, 'lm')
    c.text(28, 466, 'Отпустил — число садится на ближайший шаг. Клик по числу открывает ввод с клавиатуры.', 12.5, 'Regular', TEXT2, 'lm')
    return c.final()


def rmb_sheet():
    W2, H2 = W, 700
    c = C(W2, H2, 1.0)
    k = c.k
    bg = cover(WALL, c.p(W2), c.p(H2), .42, .58).convert('RGBA')
    sc = 1.75 * k
    isl = scaled(card_cut('ActivityCapsules.jpg', (358, 0, 542, 30), thr=100, k=1), sc)
    ix = int(W2 * .3 * k - isl.width / 2)
    bg.alpha_composite(isl, (ix, 0))
    dock = scaled(card_cut('ActivityCapsules.jpg', (298, 148, 612, 190), thr=62, close=45, k=1), sc)
    bg.alpha_composite(dock, (int(W2 * .3 * k - dock.width / 2), int((H2 - 16) * k - dock.height)))
    c.img = bg.convert('RGB'); c.d = ImageDraw.Draw(c.img, 'RGBA')

    def menu(x, y, title, ident, rows, foot='Все настройки острова…'):
        w = 300
        h = 64 + len(rows) * 44 + 48
        sh = Image.new('L', c.img.size, 0)
        ImageDraw.Draw(sh).rounded_rectangle(c.box(x, y + 8, w, h), c.p(16), fill=150)
        c.img.paste((0, 0, 0), (0, 0), sh.filter(ImageFilter.GaussianBlur(c.p(14))))
        c.rect(x, y, w, h, 16, fill=(28, 28, 27), outline=(70, 68, 64))
        put_badge(c, ident, x + 14, y + 16, 26)
        c.text(x + 50, y + 29, title, 13.5, 'SemiBold', TEXT, 'lm')
        yy = y + 56
        for kind, lab, val in rows:
            c.text(x + 16, yy + 18, lab, 12.5, 'Medium', TEXT, 'lm')
            if kind == 'toggle':
                toggle(c, x + w - 56, yy + 18, val)
            elif kind == 'seg':
                from v3 import seg_width
                sw = seg_width(c, val[0], 11)
                segmented(c, x + w - 16 - sw, yy + 5, val[0], val[1], h=26, size=11)
            elif kind == 'wheel':
                c.rect(x + w - 126, yy + 2, 110, 32, 10, fill=(40, 39, 37))
                for j, v in enumerate(val):
                    dpos = j - 1
                    c.text(x + w - 71 + dpos * 34, yy + 18, str(v), 13 if dpos == 0 else 11, 'Bold' if dpos == 0 else 'Medium', TEXT if dpos == 0 else MUTED, 'mm')
            yy += 44
        c.line([(x, yy + 4), (x + w, yy + 4)], (54, 53, 50), 1)
        c.text(x + 16, yy + 26, foot, 12.5, 'SemiBold', acc(), 'lm')
        return h

    # menu on the island
    P_cur = (W2 * .3 + 60, 30)
    menu(W2 * .3 - 10, 60, 'Остров', 'Closed width',
         [('wheel', 'Ширина', [240, 260, 280]), ('seg', 'Часы', (['Авто', 'Слева', 'Справа'], 'Авто')), ('toggle', 'Сворачивать к краю', True), ('toggle', 'Питомец', True)])
    d = ImageDraw.Draw(c.img, 'RGBA')
    P.cursor(d, int(P_cur[0] * k), int(P_cur[1] * k), s=1.6 * k / 2 * 2 / 2 * 2)
    # menu on the empty desktop
    menu(W2 * .62, 200, 'Рабочий стол', 'Dock background material',
         [('seg', 'Обои', (['Мои', 'Живые', 'Слайды'], 'Мои')), ('toggle', 'Эффект на столе', False), ('toggle', 'Виджеты', True)], foot='Меню Windows  ·  Shift + ПКМ')
    P.cursor(d, int((W2 * .62 - 8) * k), int(194 * k), s=1.6)
    c.rect(900, 18, 300, 34, 17, fill=(20, 20, 20), outline=acc(), width=1.2)
    c.text(916, 35, 'Правая кнопка по элементу MayBi', 12, 'SemiBold', TEXT, 'lm')
    for n, (mx, my) in enumerate([(W2 * .3 - 24, 90), (W2 * .62 - 14, 230), (W2 * .62 - 14, 200 + 64 + 3 * 44 + 30)], 1):
        marker(c, n, mx, my)
    return c.final()


RMB_NOTES = [
    (1, 'Меню у острова, дока, капсулы', 'Правая кнопка по элементу MayBi открывает небольшое меню рядом с курсором: 3–5 главных настроек именно этого элемента. Изменения применяются сразу, 5 секунд видна плашка «Отменить».'),
    (2, 'Меню на пустом столе', 'Обои, эффект на столе, виджеты и «Настройки MayBi». Числа крутятся колесом (У2).'),
    (3, 'Меню Windows не пропадает', 'Первая строка «Меню Windows» или Shift + правая кнопка открывают обычное меню Windows. Внизу «Все настройки…» открывает нужную страницу.'),
]

if __name__ == '__main__':
    wheel_sheet().save('/home/claude/mk/u2-wheel.png')
    s = sheet('Ф10 · Меню по правой кнопке', ['Быстрые настройки прямо на рабочем столе. Остров и док настоящие, из сборки.'], rmb_sheet(), RMB_NOTES)
    s.save('/home/claude/mk/f10-rmb.png'); print(s.size)
