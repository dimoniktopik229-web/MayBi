import sys
sys.path.insert(0, '/home/user/mock')
from PIL import Image, ImageDraw
import previews as P
from rbadge import badge
from ideas import studio, sky, put, txt, ISL, PET, DOCK
from ideas4 import w, h, OR, INK, PANEL
from ideas5 import pill, panel, G, L, CH


def m1():  # drag island frame on preview
    b = sky(w, h); d = ImageDraw.Draw(b, 'RGBA')
    put(b, ISL, w / 2, 110, .9)
    iw, ih = ISL.size[0] * .9 / 2 + 14, ISL.size[1] * .9 / 2 + 12
    x0, y0, x1, y1 = w / 2 - iw, 110 - ih, w / 2 + iw, 110 + ih
    for x in range(int(x0), int(x1), 18):
        d.line((x, y0, min(x + 9, x1), y0), fill=OR, width=3); d.line((x, y1, min(x + 9, x1), y1), fill=OR, width=3)
    for (cx, cy) in ((x0, y0), (x1, y0), (x0, y1), (x1, y1)):
        d.rounded_rectangle((cx - 9, cy - 9, cx + 9, cy + 9), 4, fill=(255, 255, 255, 255), outline=OR, width=3)
    P.cursor(d, int(x1) + 4, int(y1) + 4)
    d.rounded_rectangle((w / 2 - 110, y1 + 24, w / 2 + 110, y1 + 66), 21, fill=(20, 20, 20, 235))
    txt(d, (w / 2, y1 + 45), '260 × 38 пкс', 20, 'SemiBold', fill=OR, anchor='mm')
    txt(d, (40, h - 40), 'Тянешь угол рамки — меняются ширина и высота', 19, fill=(240, 240, 240, 255))
    return b


def mini_screen(b, d, x, y, pos, on):
    d.rounded_rectangle((x, y, x + 220, y + 140), 16, fill=(52, 46, 42, 255) if on else (40, 39, 37, 255), outline=OR if on else (70, 68, 64, 255), width=3 if on else 2)
    px = {'l': x + 30, 'c': x + 80, 'r': x + 130}[pos]
    d.rounded_rectangle((px, y + 16, px + 60, y + 32), 8, fill=(255, 255, 255, 230))


def m2():  # position icons
    b, d = panel()
    for i, (pos, lab) in enumerate((('l', 'Слева'), ('c', 'По центру'), ('r', 'Справа'))):
        x = 60 + i * 270
        mini_screen(b, d, x, 50, pos, i == 1)
        txt(d, (x + 110, 225), lab, 21, 'SemiBold', anchor='mm')
    txt(d, (60, 310), 'Место острова картинками вместо выпадающего списка', 19, fill=G)
    return b


def m3():  # hide level single choice
    b, d = panel()
    txt(d, (40, 50), 'Когда прятать остров', 22, 'SemiBold')
    labs = ['Никогда', 'Над окнами', 'В кино', 'Всегда']
    d.rounded_rectangle((40, 90, w - 40, 150), 30, fill=CH)
    for i, t in enumerate(labs):
        x = 46 + i * (w - 92) / 4
        if i == 2:
            d.rounded_rectangle((x, 96, x + (w - 92) / 4 - 6, 144), 24, fill=OR)
        txt(d, (x + (w - 92) / 8, 120), t, 20, 'SemiBold', fill=INK if i == 2 else (240, 240, 240, 255), anchor='mm')
    txt(d, (40, 200), 'Один выбор вместо четырёх переключателей,', 19, fill=L)
    txt(d, (40, 232), 'каждый следующий уровень включает предыдущие', 19, fill=L)
    return b


def m4():  # what counts as cinema
    b, d = panel()
    txt(d, (40, 44), 'Что считать кино', 22, 'SemiBold')
    items = [('Video', 'Видео', True), ('Game mode', 'Игры', True), ('Presentation', 'Презентации', False), ('Call', 'Звонки', False)]
    for i, (ic, t, on) in enumerate(items):
        x = 40 + i * 210
        d.rounded_rectangle((x, 90, x + 190, 280), 20, fill=(52, 46, 42, 255) if on else (40, 39, 37, 255), outline=OR if on else (70, 68, 64, 255), width=3 if on else 2)
        b.alpha_composite(badge(ic, 64), (int(x + 63), 120))
        txt(d, (x + 95, 225), t, 18, 'SemiBold', anchor='mm')
        if on:
            d.ellipse((x + 150, 100, x + 178, 128), fill=OR)
            d.line((x + 157, 114, x + 162, 120, x + 172, 107), fill=INK, width=3)
    txt(d, (40, 330), 'Плитки с картинками, отмечаешь нужное', 19, fill=G)
    return b


def m5():  # gestures by device
    b, d = panel()
    for i, t in enumerate(('Мышь', 'Тачпад', 'Перо')):
        pill(d, 40 + i * 160, 40, 145, t, i == 1)
    rows = [('Два пальца вниз по острову', 'открыть панель'), ('Три пальца вверх', 'показать все окна'), ('Щипок на острове', 'свернуть плеер')]
    for i, (a, r) in enumerate(rows):
        y = 130 + i * 70
        d.rounded_rectangle((40, y - 26, w - 40, y + 26), 14, fill=(44, 43, 40, 255))
        txt(d, (64, y), a, 20, 'SemiBold')
        txt(d, (w - 64, y), r, 18, fill=OR, anchor='rm')
    return b


def m6():  # shortcut recording
    b, d = panel()
    d.rounded_rectangle((40, 60, w - 40, 200), 22, fill=(44, 43, 40, 255), outline=OR, width=3)
    for i, k in enumerate(('Ctrl', 'Alt', '…')):
        x = 90 + i * 160
        d.rounded_rectangle((x, 95, x + 130, 165), 14, fill=(70, 68, 64, 255) if k != '…' else None, outline=(255, 255, 255, 80) if k == '…' else None, width=2)
        txt(d, (x + 65, 130), k, 24, 'Bold', anchor='mm')
        if i < 2:
            txt(d, (x + 145, 130), '+', 26, 'Bold', fill=G, anchor='mm')
    for r, a in ((34, 200), (48, 110), (62, 50)):
        d.ellipse((w - 140 - r, 130 - r, w - 140 + r, 130 + r), outline=OR[:3] + (a,), width=3)
    d.ellipse((w - 152, 118, w - 128, 142), fill=OR)
    txt(d, (40, 250), 'Нажми сочетание… кнопки появляются по мере нажатия', 19, fill=L)
    txt(d, (40, 290), 'Esc отменяет, занятое сочетание подсвечивается красным', 19, fill=G)
    return b


def m7():  # pet day timeline
    b = studio(w, h); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (40, 40), 'День Искры', 22, 'SemiBold')
    segs = [(0, 7, 'Сон', (80, 90, 140, 255)), (7, 10, 'Утро', (240, 180, 110, 255)), (10, 19, 'Рядом', (120, 170, 130, 255)), (19, 23, 'Вечер', (200, 130, 160, 255)), (23, 24, '', (80, 90, 140, 255))]
    x0, x1, y = 40, w - 40, 250
    for a, bb, t, c in segs:
        xa, xb = x0 + (x1 - x0) * a / 24, x0 + (x1 - x0) * bb / 24
        d.rectangle((xa, y, xb, y + 36), fill=c)
        if t:
            txt(d, ((xa + xb) / 2, y + 58), t, 18, 'SemiBold', anchor='mm')
    for hr in (0, 6, 12, 18, 24):
        txt(d, (x0 + (x1 - x0) * hr / 24, y - 18), f'{hr}:00', 15, fill=G, anchor='mm')
    nx = x0 + (x1 - x0) * 14.5 / 24
    d.line((nx, y - 6, nx, y + 42), fill=(255, 255, 255, 255), width=3)
    put(b, PET, nx, 150, .55)
    return b


def m8():  # random look
    b = studio(w, h); d = ImageDraw.Draw(b, 'RGBA')
    for i, s in enumerate((.42, .62, .42)):
        put(b, PET, 110 + i * 170, 165, s)
    d.rounded_rectangle((w - 300, 120, w - 60, 176), 28, fill=OR)
    txt(d, (w - 180, 148), 'Случайный образ', 21, 'SemiBold', fill=INK, anchor='mm')
    txt(d, (w - 300, 210), 'персонаж, шапка и цвет', 18, fill=L)
    txt(d, (w - 300, 240), 'наугад, «Назад» возвращает', 18, fill=L)
    return b


if __name__ == '__main__' and len(sys.argv) > 1:
    OUT = '/mnt/project-files/settings-v3/plan/img/'
    for name in sys.argv[1:]:
        globals()[name]().convert('RGB').save(OUT + name + '.png'); print(name)
elif __name__ == '__main__':
    import ideas5 as N
    OUT = '/mnt/project-files/settings-v3/plan/img/'
    for name in ['n1', 'n2', 'n3', 'n4', 'n5', 'n6', 'n7', 'n8', 'n9', 'n10', 'n11']:
        getattr(N, name)().convert('RGB').save(OUT + name + '.png'); print(name)
    for name in ['m1', 'm2', 'm3', 'm4', 'm5', 'm6', 'm7', 'm8']:
        globals()[name]().convert('RGB').save(OUT + name + '.png'); print(name)
