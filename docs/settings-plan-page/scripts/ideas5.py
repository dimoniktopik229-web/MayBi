import sys
sys.path.insert(0, '/home/user/mock')
from PIL import Image, ImageDraw, ImageFilter
from gfx import C, TEXT, TEXT2, acc, rounded_mask
import previews as P
from rbadge import badge
from ideas import studio, sky, put, txt, card, CW, SKH, ISL, PET, DOCK
from ideas4 import row, w, h, OR, INK, PANEL

G = (170, 166, 160, 255)
L = (200, 196, 190, 255)
CH = (52, 50, 47, 255)


def pill(d, x, y, wd, lab, on=False, size=19):
    d.rounded_rectangle((x, y, x + wd, y + 44), 22, fill=OR if on else CH)
    txt(d, (x + wd / 2, y + 22), lab, size, 'SemiBold', fill=INK if on else (240, 240, 240, 255), anchor='mm')


def panel():
    b = Image.new('RGBA', (w, h), PANEL)
    return b, ImageDraw.Draw(b, 'RGBA')


def n1():  # linked settings
    b, d = panel()
    row(d, b, 90, 'Island width', 'Ширина острова', hl=True)
    txt(d, (w - 80, 90), '260 пкс', 22, 'SemiBold', fill=OR, anchor='rm')
    row(d, b, 190, 'Corner radius', 'Радиус угла')
    txt(d, (w - 80, 190), '22 пкс', 22, 'SemiBold', fill=OR, anchor='rm')
    d.line((100, 126, 100, 156), fill=OR, width=4)
    d.ellipse((90, 132, 110, 152), fill=OR)
    txt(d, (130, 142), 'Связаны: радиус меняется вместе с шириной', 18, fill=L)
    txt(d, (40, 300), 'Звено между строками: клик разрывает связь', 19, fill=G)
    return b


def n2():  # "New" label
    b, d = panel()
    row(d, b, 100, 'Glow', 'Свечение по музыке')
    d.rounded_rectangle((420, 84, 506, 116), 16, fill=(90, 160, 255, 255))
    txt(d, (463, 100), 'Новое', 17, 'Bold', anchor='mm')
    row(d, b, 190, 'Cinema mode', 'Режим кино')
    txt(d, (40, 280), 'Метка у функций из последнего обновления,', 19, fill=G)
    txt(d, (40, 312), 'уходит после первого открытия', 19, fill=G)
    return b


def n3():  # group status in menu
    b, d = panel()
    d.rectangle((0, 0, 360, h), fill=(28, 27, 26, 255))
    items = [('Island', 'Остров', 'вкл', True), ('Dock', 'Док', 'выкл', False), ('Wallpaper', 'Обои', 'Туман', True), ('Pet', 'Питомец', 'Искра', True)]
    for i, (ic, t, s, on) in enumerate(items):
        y = 50 + i * 72
        b.alpha_composite(badge(ic, 40), (24, y - 20))
        txt(d, (78, y), t, 21, 'SemiBold')
        txt(d, (340, y), s, 17, fill=OR if on else G, anchor='rm')
    txt(d, (400, 140), 'У группы в меню видно', 20, fill=L)
    txt(d, (400, 172), 'главное состояние', 20, fill=L)
    return b


def n4():  # hold Ctrl for key hints
    b, d = panel()
    tabs = ['Закрытый', 'Открытая', 'Наведение', 'Экран']
    for i, t in enumerate(tabs):
        x = 40 + i * 205
        d.rounded_rectangle((x, 60, x + 190, 104), 22, fill=CH)
        txt(d, (x + 95, 82), t, 19, 'SemiBold', anchor='mm')
        d.rounded_rectangle((x + 150, 44, x + 196, 76), 10, fill=OR)
        txt(d, (x + 173, 60), str(i + 1), 18, 'Bold', fill=INK, anchor='mm')
    d.rounded_rectangle((40, 150, 160, 196), 12, fill=(70, 68, 64, 255))
    txt(d, (100, 173), 'Ctrl', 20, 'Bold', anchor='mm')
    txt(d, (180, 173), 'держишь — появляются подсказки клавиш', 19, fill=L)
    txt(d, (40, 300), 'Отпустил — подсказки ушли', 19, fill=G)
    return b


def n5():  # QR to another PC
    b, d = panel()
    import random
    random.seed(4)
    x0, y0, s = 60, 50, 10
    d.rectangle((x0 - 14, y0 - 14, x0 + 25 * s + 14, y0 + 25 * s + 14), fill=(255, 255, 255, 255))
    for i in range(25):
        for j in range(25):
            corner = (i < 7 and j < 7) or (i > 17 and j < 7) or (i < 7 and j > 17)
            if corner:
                on = i in (0, 6, 18, 24) or j in (0, 6, 18, 24) or (2 <= i % 18 <= 4 and 2 <= j % 18 <= 4)
            else:
                on = random.random() < .45
            if on:
                d.rectangle((x0 + i * s, y0 + j * s, x0 + i * s + s - 1, y0 + j * s + s - 1), fill=(20, 20, 20, 255))
    txt(d, (370, 90), 'Перенести на другой ПК', 24, 'Bold')
    txt(d, (370, 130), 'Наведи телефон или введи код', 19, fill=L)
    pill(d, 370, 180, 300, 'MAYBI-4F2K-9QX')
    txt(d, (370, 270), 'Код живёт 10 минут', 19, fill=G)
    return b


def n6():  # presentation mode
    b = sky(w, h); d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((70, 50, w - 70, h - 60), 18, fill=(250, 250, 250, 235))
    d.rounded_rectangle((100, 80, 420, 110), 10, fill=(60, 60, 60, 255))
    for i in range(4):
        d.rounded_rectangle((100, 140 + i * 36, w - 160 - i * 60, 156 + i * 36), 8, fill=(190, 190, 190, 255))
    d.rounded_rectangle((w / 2 - 220, h - 46, w / 2 + 220, h - 6), 20, fill=(20, 20, 20, 240))
    txt(d, (w / 2, h - 26), 'Показ: остров, уведомления и Искра спрятаны', 17, 'SemiBold', anchor='mm')
    return b


def n7():  # empty states with Iskra
    b = studio(w, h); d = ImageDraw.Draw(b, 'RGBA')
    put(b, PET, 190, 170, .9)
    txt(d, (380, 130), 'Буфер пока пуст', 26, 'Bold')
    txt(d, (380, 172), 'Скопируй что-нибудь, и оно появится тут', 19, fill=L)
    pill(d, 380, 220, 230, 'Как это работает')
    return b


def n8():  # lock a setting
    b, d = panel()
    row(d, b, 100, 'Island width', 'Ширина острова')
    d.rounded_rectangle((w - 300, 78, w - 80, 122), 14, fill=(46, 45, 42, 255))
    txt(d, (w - 190, 100), '260 пкс', 22, 'SemiBold', fill=G, anchor='mm')
    d.rounded_rectangle((w - 360, 82, w - 324, 118), 8, outline=OR, width=3)
    d.arc((w - 354, 66, w - 330, 94), 180, 360, fill=OR, width=3)
    txt(d, (40, 200), 'Замок: строку не меняют ни пресеты,', 19, fill=L)
    txt(d, (40, 232), 'ни импорт, ни «Сбросить всё»', 19, fill=L)
    txt(d, (40, 300), 'Клик по замку снимает его', 19, fill=G)
    return b


def n9():  # update cards
    b, d = panel()
    txt(d, (40, 44), 'Что нового в 2.4', 24, 'Bold')
    for i, (t, s) in enumerate((('Свечение по музыке', 'Тема и цвета › Свечение'), ('Колесо для чисел', 'везде, где число'))):
        x = 40 + i * 420
        d.rounded_rectangle((x, 90, x + 400, 290), 18, fill=(44, 43, 40, 255))
        txt(d, (x + 24, 130), t, 22, 'SemiBold')
        txt(d, (x + 24, 166), s, 17, fill=G)
        pill(d, x + 24, 220, 160, 'Открыть', True)
        pill(d, x + 200, 220, 170, 'Попробовать')
    return b


def n10():  # selective reset
    b, d = panel()
    txt(d, (40, 44), 'Сбросить выборочно', 24, 'Bold')
    opts = [('Остров', True), ('Док', False), ('Обои', False), ('Сочетания клавиш', True), ('Питомец', False)]
    for i, (t, on) in enumerate(opts):
        y = 100 + i * 48
        d.rounded_rectangle((40, y - 14, 68, y + 14), 7, fill=OR if on else None, outline=OR if on else G, width=2)
        if on:
            d.line((46, y, 53, y + 7, 63, y - 7), fill=INK, width=4)
        txt(d, (88, y), t, 20, 'Medium')
    pill(d, w - 330, 290, 270, 'Сбросить 2 группы', True)
    return b


def n11():  # Iskra tour
    b = sky(w, h); d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((60, 40, w - 60, h - 40), 22, fill=(32, 32, 31, 235))
    d.rounded_rectangle((90, 80, 380, 130), 14, outline=OR, width=4)
    txt(d, (110, 105), 'Найти настройку', 20, fill=L)
    put(b, PET, 520, 220, .6)
    d.rounded_rectangle((590, 150, w - 80, 250), 18, fill=(250, 250, 250, 255))
    txt(d, (610, 185), 'Тут ищешь строку', 19, 'SemiBold', fill=(30, 30, 30, 255))
    txt(d, (610, 220), 'Шаг 1 из 5 · Дальше', 17, fill=(110, 110, 110, 255))
    return b


IDEAS = [
    ('Удобство', [('Н1', 'Связанные настройки', 'Звено между строками: меняешь одну, вторая подстраивается.', n1),
                  ('Н4', 'Подсказки по Ctrl', 'Держишь Ctrl — у вкладок и кнопок видны клавиши.', n4),
                  ('Н8', 'Замок на строке', 'Строку не трогают пресеты, импорт и сброс.', n8),
                  ('Н10', 'Сброс выборочно', 'Галочки по группам вместо «сбросить всё».', n10)]),
    ('Понятность', [('Н2', 'Метка «Новое»', 'У функций из обновления, уходит после открытия.', n2),
                    ('Н3', 'Состояние в меню', 'У группы в боковом меню видно главное: вкл, тема, имя.', n3),
                    ('Н9', 'Карточки «Что нового»', 'После обновления: что появилось и где включить.', n9),
                    ('Н11', 'Знакомство с Искрой', 'Искра показывает окно настроек за 5 шагов.', n11)]),
    ('Функции и настроение', [('Н5', 'Перенос на другой ПК', 'Код или QR, и второй компьютер берёт все настройки.', n5),
                              ('Н6', 'Режим показа', 'Одной кнопкой прячет остров, уведомления и Искру.', n6),
                              ('Н7', 'Пустые экраны с Искрой', 'Где пусто, Искра подсказывает, что сделать.', n7)])]


def board(ideas, title, sub, path):
    W = CW * 2 + 72
    parts = []
    hdr = C(W, 100, 1.0, bg=(20, 20, 19))
    hdr.text(24, 36, title, 22, 'SemiBold', TEXT, 'lm')
    hdr.text(24, 70, sub, 14, 'Regular', TEXT2, 'lm')
    parts.append(hdr.final())
    for group, items in ideas:
        g = C(W, 44, 1.0, bg=(20, 20, 19)); g.text(24, 24, group, 18, 'SemiBold', acc(), 'lm'); parts.append(g.final())
        for i in range(0, len(items), 2):
            rowimg = Image.new('RGB', (W, SKH + 84 + 24), (20, 20, 19))
            for j, it in enumerate(items[i:i + 2]):
                rowimg.paste(card(*it), (24 + j * (CW + 24), 0))
            parts.append(rowimg)
    H = sum(p.height for p in parts)
    out = Image.new('RGB', (W, H), (20, 20, 19)); y = 0
    for p in parts:
        out.paste(p, (0, y)); y += p.height
    out.save(path); print(path, out.size)


if __name__ == '__main__':
    board(IDEAS, 'Идеи, круг 5: наброски', 'Новые направления, без повторов. Отвечай кодами, например «Н1, Н6».', '/home/claude/mk/ideas-5.png')
