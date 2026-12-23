import sys
sys.path.insert(0, '/home/user/mock')
from ideas6 import *
from ideas6 import veil

S = {}
def sk(i):
    def deco(f): S[i] = f; return f
    return deco

# ---------- redo i1 and i21 ----------
def i1():
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (20, 20, 380, h - 20), (30, 30, 29), 240, 20); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (44, 54), 'Док', 20, 'Bold')
    row(d, b, 120, 'teal', 'grid', 'Размер значков', '52', hl=True, x0=36, x1=364)
    row(d, b, 200, 'teal', 'sliders', 'Отступ снизу', '8', x0=36, x1=364)
    row(d, b, 280, 'purple', 'brush', 'Цвет подложки', None, x0=36, x1=364)
    P.cursor(d, 300, 128)
    put(b, ISL, 640, 70, .45)
    put(b, DOCK, 640, 290, .55)
    dw, dh = DOCK.size[0] * .55 / 2 + 10, DOCK.size[1] * .55 / 2 + 8
    veil(b, (640 - dw, 290 - dh, 640 + dw, 290 + dh), (242, 160, 124), 60, 22)
    d = ImageDraw.Draw(b, 'RGBA'); d.rounded_rectangle((640 - dw, 290 - dh, 640 + dw, 290 + dh), 22, outline=OR, width=4)
    for k in range(0, 12):
        x0 = 366 + k * 14; d.line((x0, 120 + (290 - dh - 120) * k / 12, x0 + 8, 120 + (290 - dh - 120) * (k + .6) / 12), fill=OR, width=3)
    veil(b, (470, 150, 800, 190), (18, 18, 18), 220, 20); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (635, 170), 'эту часть меняет строка', 17, 'SemiBold', fill=WH, anchor='mm')
    return b


def i21():
    b, d = panel()
    txt(d, (40, 40), 'Сейчас', 18, 'SemiBold', fill=G)
    txt(d, (40, 76), 'Цвет свечения', 19, 'SemiBold'); slider(d, 260, 620, 76, .55)
    d.rounded_rectangle((660, 60, 860, 94), 17, fill=(52, 50, 47, 255)); txt(d, (760, 77), 'цвет видно потом', 15, fill=G, anchor='mm')
    d.line((40, 130, w - 40, 130), fill=(70, 68, 64, 255), width=2)
    txt(d, (40, 168), 'Идея', 18, 'SemiBold', fill=OR)
    txt(d, (40, 206), 'Цвет свечения', 19, 'SemiBold')
    for i in range(360):
        c = Image.new('HSV', (1, 1), (int(i / 360 * 255), 200, 255)).convert('RGB').getpixel((0, 0))
        d.line((260 + i, 199, 260 + i, 213), fill=c + (255,))
    xx = 260 + 360 * .55; d.ellipse((xx - 14, 192, xx + 14, 220), fill=WH, outline=(0, 0, 0, 140), width=2)
    gc = Image.new('HSV', (1, 1), (int(.55 * 255), 200, 255)).convert('RGB').getpixel((0, 0))
    for r in range(18, 0, -2):
        veil(b, (760 - 80 - r, 206 - 14 - r, 760 + 80 + r, 206 + 14 + r), gc, 22, 20 + r)
    d = ImageDraw.Draw(b, 'RGBA'); d.rounded_rectangle((680, 192, 840, 220), 14, fill=(20, 20, 20, 255))
    txt(d, (40, 290), 'Полоска ползунка сама раскрашена: видишь цвет, пока тянешь,', 18, fill=L)
    txt(d, (40, 320), 'а справа остров уже светится этим цветом', 18, fill=L)
    return b

# ---------- round 7 ----------
@sk(1)
def _():  # icon-only sidebar
    b, d = panel()
    d.rectangle((0, 0, 90, h), fill=(28, 27, 26, 255))
    for i, (hue, g) in enumerate((('blue', 'sliders'), ('purple', 'brush'), ('teal', 'grid'), ('pink', 'star'), ('amber', 'bell'))):
        tile(b, 22, 30 + i * 66, 46, hue, g)
    d.rounded_rectangle((100, 92, 230, 128), 12, fill=(20, 20, 20, 255)); txt(d, (165, 110), 'Обои', 17, 'SemiBold', anchor='mm')
    win(d, (260, 30, w - 30, h - 30))
    txt(d, (110, 300), 'Меню сворачивается в значки, места больше', 17, fill=L)
    return b

@sk(2)
def _():  # value bubble
    b, d = panel()
    row(d, b, 70, 'blue', 'sliders', 'Ширина острова')
    slider(d, 60, w - 60, 220, .6)
    xx = 60 + (w - 120) * .6
    d.rounded_rectangle((xx - 70, 130, xx + 70, 190), 18, fill=OR); d.polygon([(xx - 10, 189), (xx + 10, 189), (xx, 201)], fill=OR)
    txt(d, (xx, 160), '264 пкс', 24, 'Bold', fill=INK, anchor='mm')
    note(d, 'Пока тянешь, над ползунком крупное значение', 310)
    return b

@sk(3)
def _():  # experiments
    b, d = panel()
    txt(d, (40, 44), 'Эксперименты', 22, 'Bold')
    d.rounded_rectangle((250, 30, 340, 58), 14, fill=(90, 160, 255, 255)); txt(d, (295, 44), 'бета', 15, 'Bold', anchor='mm')
    for i, (t, r) in enumerate((('Остров из стекла', 'toggle'), ('Новый движок анимаций', 'off'), ('Обои на видеокарте', 'off'))):
        row(d, b, 110 + i * 76, 'purple', 'bolt', t, r)
    return b

@sk(4)
def _():  # appearance sets
    b, d = panel()
    for i, (t, bgc, acc) in enumerate((('Туман', (60, 74, 92), (160, 190, 230)), ('Закат', (92, 58, 48), (242, 160, 124)), ('Графит', (40, 40, 42), (200, 200, 200)))):
        x = 40 + i * 280
        d.rounded_rectangle((x, 40, x + 260, 250), 20, fill=bgc + (255,), outline=OR if i == 1 else None, width=3)
        d.rounded_rectangle((x + 70, 58, x + 190, 78), 10, fill=(20, 20, 20, 255))
        d.rounded_rectangle((x + 50, 200, x + 210, 230), 14, fill=(20, 20, 20, 200))
        for k in range(4): d.ellipse((x + 66 + k * 36, 206, x + 84 + k * 36, 224), fill=acc + (255,))
        txt(d, (x + 130, 280), t, 19, 'SemiBold', anchor='mm')
    note(d, 'Один выбор меняет остров, док, капсулы и акцент вместе', 345)
    return b

@sk(5)
def _():  # global radius
    b, d = panel()
    row(d, b, 70, 'orange', 'corner', 'Скругление всего MayBi', '18')
    slider(d, 60, w - 60, 150, .5)
    for i, r in enumerate((4, 14, 30)):
        x = 80 + i * 270
        d.rounded_rectangle((x, 200, x + 200, 240), r // 2, fill=(20, 20, 20, 255))
        d.rounded_rectangle((x + 40, 260, x + 160, 330), r, fill=(52, 50, 47, 255))
    return b

@sk(6)
def _():  # MayBi font
    b, d = panel()
    txt(d, (40, 44), 'Шрифт MayBi', 22, 'Bold')
    for i, (t, w_) in enumerate((('Inter', 'Medium'), ('Inter', 'Bold'), ('Inter', 'Regular'))):
        x = 40 + i * 280
        d.rounded_rectangle((x, 90, x + 260, 260), 18, fill=(52, 46, 42, 255) if i == 0 else (40, 39, 37, 255), outline=OR if i == 0 else (70, 68, 64, 255), width=3 if i == 0 else 2)
        txt(d, (x + 130, 160), '12:30', 40, w_, anchor='mm')
        txt(d, (x + 130, 225), ('Обычный', 'Плотный', 'Лёгкий')[i], 18, fill=L, anchor='mm')
    note(d, 'Шрифт и насыщенность текста в острове, доке и капсулах', 320)
    return b

@sk(7)
def _():  # shadows depth
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for i, s_ in enumerate((0, 14, 32)):
        x = 150 + i * 300
        for k in range(s_, 0, -2): veil(b, (x - 110 - k / 2, 120 - 30 + k, x + 110 + k / 2, 120 + 30 + k), (0, 0, 0), 14, 30)
        d = ImageDraw.Draw(b, 'RGBA'); d.rounded_rectangle((x - 110, 90, x + 110, 150), 30, fill=(20, 20, 20, 255))
        veil(b, (x - 70, 230, x + 70, 266), (18, 18, 18), 210, 18); d = ImageDraw.Draw(b, 'RGBA')
        txt(d, (x, 248), ('Плоско', 'Мягко', 'Глубоко')[i], 18, 'SemiBold', fill=WH, anchor='mm')
    return b

@sk(8)
def _():  # island shape
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    shapes = [('Таблетка', (60, 30)), ('Капля', (40, 14)), ('Полоска', (300, 6))]
    for i, (t, (wd, r)) in enumerate(shapes):
        x = 150 + i * 300
        if i == 1:
            d.rounded_rectangle((x - 90, 90, x + 90, 160), 34, fill=(20, 20, 20, 255)); d.rectangle((x - 90, 90, x + 90, 110), fill=(20, 20, 20, 255))
        elif i == 0:
            d.rounded_rectangle((x - 110, 100, x + 110, 150), 25, fill=(20, 20, 20, 255))
        else:
            d.rounded_rectangle((x - 130, 115, x + 130, 131), 8, fill=(20, 20, 20, 255))
        veil(b, (x - 80, 220, x + 80, 258), (18, 18, 18), 210, 18); d = ImageDraw.Draw(b, 'RGBA')
        txt(d, (x, 239), t, 18, 'SemiBold', fill=WH, anchor='mm')
    return b

@sk(9)
def _():  # calendar from clock
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    put(b, ISL, w / 2, 60, .6)
    veil(b, (w / 2 - 230, 120, w / 2 + 230, 340), (24, 24, 24), 240, 22); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (w / 2 - 200, 150), 'Декабрь', 19, 'Bold')
    for k in range(28):
        x = w / 2 - 200 + (k % 7) * 58; y = 190 + (k // 7) * 34
        if k == 19: d.ellipse((x - 2, y - 14, x + 30, y + 16), fill=OR)
        txt(d, (x + 14, y), str(k + 1), 16, 'Medium', fill=INK if k == 19 else WH, anchor='mm')
    return b

@sk(10)
def _():  # per-app volume
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (200, 30, w - 200, h - 30), (24, 24, 24), 240, 24); d = ImageDraw.Draw(b, 'RGBA')
    for i, (t, hue, g, f) in enumerate((('Браузер', 'blue', 'search', .7), ('Игра', 'red', 'play', .45), ('Музыка', 'green', 'sound', .9), ('Discord', 'purple', 'bell', .3))):
        y = 80 + i * 70
        tile(b, 226, y - 20, 40, hue, g); d = ImageDraw.Draw(b, 'RGBA'); txt(d, (280, y), t, 18, 'SemiBold'); slider(d, 420, w - 240, y, f)
    return b

@sk(11)
def _():  # running indicator style
    b, d = panel()
    txt(d, (40, 44), 'Как показывать запущенные', 20, 'SemiBold')
    for i, t in enumerate(('Точка', 'Полоска', 'Свечение')):
        x = 40 + i * 280
        d.rounded_rectangle((x, 90, x + 260, 250), 18, fill=(52, 46, 42, 255) if i == 0 else (40, 39, 37, 255), outline=OR if i == 0 else (70, 68, 64, 255), width=3 if i == 0 else 2)
        tile(b, x + 100, 120, 60, 'blue', 'folder'); d = ImageDraw.Draw(b, 'RGBA')
        if i == 0: d.ellipse((x + 124, 192, x + 136, 204), fill=WH)
        elif i == 1: d.rounded_rectangle((x + 108, 194, x + 152, 200), 3, fill=WH)
        else:
            for r in range(16, 0, -4): veil(b, (x + 100 - r, 120 - r, x + 160 + r, 180 + r), (78, 140, 240), 30, 20 + r)
            tile(b, x + 100, 120, 60, 'blue', 'folder'); d = ImageDraw.Draw(b, 'RGBA')
        txt(d, (x + 130, 228), t, 18, 'SemiBold', anchor='mm')
    return b

@sk(12)
def _():  # dock separators and groups
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (90, 120, w - 90, 230), (24, 24, 24), 215, 34); d = ImageDraw.Draw(b, 'RGBA')
    x = 120
    for gi, grp in enumerate((('blue', 'teal', 'green'), ('red', 'orange'), ('purple', 'pink'))):
        for hue in grp:
            tile(b, x, 140, 70, hue, 'folder'); x += 86
        if gi < 2:
            d = ImageDraw.Draw(b, 'RGBA'); d.line((x + 2, 140, x + 2, 210), fill=(255, 255, 255, 255), width=3); x += 20
    note(d, 'Разделители и группы программ в доке', 300, b=b)
    return b

@sk(13)
def _():  # trash in dock
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    put(b, DOCK, 330, 300, .55)
    veil(b, (500, 40, w - 40, 250), (28, 28, 28), 240, 20); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (526, 80), 'Корзина', 21, 'Bold'); txt(d, (526, 116), '1,2 ГБ · 214 файлов', 18, fill=L)
    pill(d, 526, 160, 200, 'Очистить', True); pill(d, 740, 160, 110, 'Открыть', False, 16)
    return b

@sk(14)
def _():  # dock magnification
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (90, 210, w - 90, 300), (24, 24, 24), 200, 30); d = ImageDraw.Draw(b, 'RGBA')
    sizes = [56, 60, 72, 96, 72, 60, 56]
    x = 140
    for k, s_ in enumerate(sizes):
        tile(b, x, 290 - s_, s_, list(HUES)[k], ['folder', 'grid', 'play', 'brush', 'cup', 'star', 'bell'][k]); x += s_ + 14
    d = ImageDraw.Draw(b, 'RGBA'); P.cursor(d, 140 + 56 + 60 + 72 + 42 + 48, 230)
    note(d, 'Значки растут под мышью, сила увеличения ползунком', 60, b=b)
    return b

@sk(15)
def _():  # recent & favorite wallpapers
    b, d = panel()
    txt(d, (40, 44), 'Недавние обои', 20, 'SemiBold')
    for k in range(5):
        c = sky(150, 100); c.putalpha(Image.new('L', c.size, 255)); b.alpha_composite(c, (40 + k * 166, 80))
        if k in (0, 3):
            d.text((40 + k * 166 + 132, 96), '★', font=P.font('Bold', 24), fill=OR, anchor='mm')
    txt(d, (40, 240), 'Звёздочка — в избранное, клик — вернуть эти обои', 18, fill=L)
    return b

@sk(16)
def _():  # blur wallpaper under windows
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    bl = b.crop((w // 2, 0, w, h)).filter(ImageFilter.GaussianBlur(14)); b.paste(bl, (w // 2, 0))
    d = ImageDraw.Draw(b, 'RGBA'); win(d, (w // 2 + 60, 60, w - 60, 300))
    for x, t in ((60, 'Нет окон'), (w // 2 + 20, 'Открыто окно — обои мягко размываются')):
        veil(b, (x - 10, h - 54, x + len(t) * 10 + 10, h - 18), (18, 18, 18), 210, 18)
        d = ImageDraw.Draw(b, 'RGBA'); txt(d, (x, h - 36), t, 17, 'SemiBold', fill=WH)
    return b

@sk(17)
def _():  # parallax
    big = sky(w + 80, h); b = big.crop((40, 0, w + 40, h))
    ghost = big.crop((0, 0, w, h)); ghost.putalpha(70); b.alpha_composite(ghost)
    d = ImageDraw.Draw(b, 'RGBA'); P.cursor(d, 620, 200)
    for k in range(3): d.line((560 - k * 40, 200, 470 - k * 40, 200), fill=(255, 255, 255, 255), width=3)
    note(d, 'Обои чуть сдвигаются за мышью, глубина ползунком', 330, b=b)
    return b

@sk(18)
def _():  # big desktop clock
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (w / 2, 90), 'суббота, 20 декабря', 22, 'SemiBold', fill=WH, anchor='mm')
    txt(d, (w / 2, 170), '19:30', 96, 'Bold', fill=WH, anchor='mm')
    note(d, 'Крупные часы на столе, шрифт и цвет на выбор', 330, b=b)
    return b

@sk(19)
def _():  # focus exceptions
    b, d = panel()
    txt(d, (40, 44), 'Фокус пропускает', 22, 'Bold')
    for i, (t, hue, g) in enumerate((('Звонки', 'green', 'bell'), ('Будильники', 'amber', 'bell'), ('Мама', 'pink', 'star'))):
        row(d, b, 110 + i * 76, hue, g, t, 'toggle')
    return b

@sk(20)
def _():  # focus by app
    b, d = panel()
    txt(d, (40, 44), 'Включать Фокус, когда открыта', 20, 'SemiBold')
    for i, (t, hue, g) in enumerate((('Игра', 'red', 'play'), ('OBS — стрим', 'purple', 'monitor'), ('PowerPoint', 'orange', 'grid'))):
        row(d, b, 110 + i * 76, hue, g, t, 'toggle' if i < 2 else 'off')
    return b

@sk(21)
def _():  # summary after focus
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    put(b, ISL, w / 2, 60, .6)
    veil(b, (w / 2 - 250, 120, w / 2 + 250, 330), (24, 24, 24), 240, 22); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (w / 2 - 220, 155), 'Пока был Фокус: 6 уведомлений', 19, 'Bold')
    for i, t in enumerate(('Telegram · 3', 'Почта · 2', 'Steam · 1')):
        txt(d, (w / 2 - 220, 200 + i * 38), t, 18, fill=L)
    return b

@sk(22)
def _():  # snippets
    b, d = panel()
    d.rounded_rectangle((40, 40, w - 40, 110), 18, fill=(46, 45, 42, 255))
    txt(d, (64, 75), ';адрес', 22, 'SemiBold', fill=OR); txt(d, (200, 75), '→', 22, fill=G)
    txt(d, (250, 75), 'ул. Рудаки, 12, кв. 5', 20)
    row(d, b, 180, 'teal', 'key', 'Сниппеты', '6')
    note(d, 'Пишешь короткое слово — подставляется готовый текст', 300)
    return b

@sk(23)
def _():  # file shelf on island
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    put(b, ISL, w / 2, 60, .6)
    veil(b, (w / 2 - 260, 110, w / 2 + 260, 250), (24, 24, 24), 240, 22); d = ImageDraw.Draw(b, 'RGBA')
    for k, (hue, g) in enumerate((('blue', 'folder'), ('green', 'play'), ('amber', 'text'))):
        tile(b, w / 2 - 230 + k * 90, 140, 70, hue, g)
    d = ImageDraw.Draw(b, 'RGBA')
    for k, t in enumerate(('Сжать', 'Отправить')): pill(d, w / 2 + 60, 128 + k * 56, 170, t, k == 0, 17)
    note(d, 'Тащишь файлы на остров — они ждут там, пока не перенесёшь', 320, b=b)
    return b

@sk(24)
def _():  # record GIF
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for x in range(200, 700, 16): d.line((x, 80, x + 8, 80), fill=OR, width=3); d.line((x, 280, x + 8, 280), fill=OR, width=3)
    for y in range(80, 280, 16): d.line((200, y, 200, y + 8), fill=OR, width=3); d.line((700, y, 700, y + 8), fill=OR, width=3)
    veil(b, (560, 296, 760, 340), (18, 18, 18), 220, 20); d = ImageDraw.Draw(b, 'RGBA')
    d.ellipse((576, 310, 592, 326), fill=(232, 96, 88, 255)); txt(d, (606, 318), 'GIF · 0:04', 18, 'SemiBold', fill=WH)
    return b

@sk(25)
def _():  # calculator in MayFinder
    b, d = panel()
    d.rounded_rectangle((40, 40, w - 40, 110), 18, fill=(46, 45, 42, 255), outline=OR, width=2)
    tile(b, 56, 52, 44, 'gray', 'search'); d = ImageDraw.Draw(b, 'RGBA'); txt(d, (116, 75), '120 $ в сомони', 22)
    d.rounded_rectangle((40, 140, w - 40, 240), 18, fill=(40, 39, 37, 255))
    txt(d, (64, 190), '≈ 1 308 сомони', 30, 'Bold', fill=OR)
    note(d, 'Пример курса. Enter копирует ответ', 300)
    return b

@sk(26)
def _():  # bluetooth devices battery
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (60, 70, 420, 300), (24, 24, 24), 230, 22); d = ImageDraw.Draw(b, 'RGBA')
    for i, (t, p) in enumerate((('Наушники', .8), ('Мышь', .35), ('Геймпад', .6))):
        y = 120 + i * 60
        txt(d, (90, y), t, 18, 'SemiBold', fill=WH)
        d.rounded_rectangle((250, y - 10, 390, y + 10), 10, fill=(70, 68, 64, 255)); d.rounded_rectangle((250, y - 10, 250 + 140 * p, y + 10), 10, fill=(92, 186, 110, 255) if p > .4 else (236, 160, 60, 255))
    return b

@sk(27)
def _():  # window preview on dock hover
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    put(b, DOCK, w / 2, 310, .6)
    for k in range(2): win(d, (w / 2 - 300 + k * 310, 60, w / 2 - 20 + k * 310, 230))
    P.cursor(d, w / 2 - 20, 300)
    return b

@sk(28)
def _():  # audio output switch
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    put(b, ISL, w / 2, 60, .6)
    veil(b, (w / 2 - 230, 120, w / 2 + 230, 320), (24, 24, 24), 240, 22); d = ImageDraw.Draw(b, 'RGBA')
    for i, (t, on) in enumerate((('Наушники', True), ('Колонки', False), ('Монитор', False))):
        y = 160 + i * 52
        if on: d.rounded_rectangle((w / 2 - 210, y - 22, w / 2 + 210, y + 22), 14, fill=(58, 46, 38, 255))
        txt(d, (w / 2 - 190, y), t, 19, 'SemiBold', fill=OR if on else WH)
    return b

@sk(29)
def _():  # color picker
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    d.ellipse((300, 120, 420, 240), fill=(120, 150, 180, 255), outline=WH, width=4)
    d.line((360, 120, 360, 240), fill=WH, width=1); d.line((300, 180, 420, 180), fill=WH, width=1)
    veil(b, (450, 150, 700, 210), (24, 24, 24), 230, 20); d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((466, 164, 498, 196), 8, fill=(120, 150, 180, 255)); txt(d, (514, 180), '#7896B4 скопирован', 18, 'SemiBold', fill=WH)
    note(d, 'Пипетка из острова: берёт цвет с экрана', 330, b=b)
    return b

@sk(30)
def _():  # selected text actions
    b, d = panel()
    win(d, (40, 30, w - 40, 250), light=True)
    d.rectangle((60, 120, 420, 140), fill=(160, 200, 255, 255))
    d.rounded_rectangle((100, 160, 640, 210), 25, fill=(24, 24, 24, 255))
    for i, t in enumerate(('Копировать', 'Перевести', 'Найти', 'May Ai')):
        txt(d, (140 + i * 130, 185), t, 17, 'SemiBold', fill=WH if i != 3 else OR)
    note(d, 'Выделил текст — над ним появляются действия', 320)
    return b

R7 = [
 ('Окно настроек', [('Меню значками', 'Боковое меню сворачивается в одни значки, при наведении подпись. Больше места под страницу.'),
   ('Значение над ползунком', 'Пока тянешь ползунок, над ним крупный пузырь с числом.'),
   ('Эксперименты', 'Отдельная страница с новыми функциями в бете, каждая включается переключателем.')]),
 ('Вид MayBi целиком', [('Наборы оформления', 'Один выбор меняет остров, док, капсулы и акцент вместе: Туман, Закат, Графит.'),
   ('Скругление всего MayBi', 'Один ползунок скругляет углы острова, дока, капсул и меню сразу.'),
   ('Шрифт MayBi', 'Шрифт и насыщенность текста в острове, доке и капсулах.'),
   ('Глубина теней', 'Плоско, мягко или глубоко: тени под островом, доком и капсулами.')]),
 ('Остров и док', [('Форма острова', 'Таблетка, капля от края экрана или тонкая полоска.'),
   ('Календарь из часов', 'Наводишь на часы в острове, и раскрывается месяц с сегодняшним днём.'),
   ('Громкость по программам', 'В острове отдельный ползунок громкости у браузера, игры, музыки, Discord.'),
   ('Как видно запущенные', 'Под значком в доке точка, полоска или мягкое свечение.'),
   ('Группы в доке', 'Тонкие разделители и группы программ в доке.'),
   ('Корзина в доке', 'Значок корзины с размером, клик — «Очистить» или «Открыть».')]),
 ('Обои и стол', [('Недавние и избранные обои', 'Полоска последних обоев, звёздочка оставляет любимые.'),
   ('Размытие под окнами', 'Когда открыто окно, обои мягко размываются, на пустом столе снова чёткие.'),
   ('Большие часы на столе', 'Крупные часы и дата прямо на обоях, шрифт и цвет на выбор.')]),
 ('Фокус', [('Кого пропускает Фокус', 'Список исключений: звонки, будильники, важные люди.'),
   ('Фокус по программе', 'Фокус включается сам, когда открыта игра, OBS или презентация.'),
   ('Что пропустил', 'После Фокуса в острове сводка: сколько уведомлений и откуда.')]),
 ('Работа', [('Запись в GIF', 'Выделил область, записал, получил GIF в буфере.')])]
EXT7 = [
 ('Увеличение значков дока', 'Значки растут под мышью, сила увеличения ползунком.', 'macOS: увеличение в Dock'),
 ('Параллакс обоев', 'Обои чуть сдвигаются за мышью, глубина ползунком.', 'Wallpaper Engine и Lively: параллакс'),
 ('Сниппеты', 'Пишешь короткое слово вроде «;адрес», подставляется готовый текст.', 'Raycast: Snippets'),
 ('Полка файлов на острове', 'Тащишь файлы на остров, они ждут там, пока не перенесёшь; рядом «Сжать» и «Отправить».', 'Dropover и Yoink в macOS'),
 ('Калькулятор и курсы в поиске', 'В MayFinder пишешь «120 $ в сомони» или «15 % от 800» и сразу видишь ответ.', 'Raycast и PowerToys Run'),
 ('Заряд наушников и мыши', 'Виджет с зарядом Bluetooth-устройств.', 'Виджет батарей в iOS и macOS'),
 ('Окна при наведении на док', 'Наводишь на значок в доке и видишь миниатюры открытых окон.', 'Панель задач Windows'),
 ('Куда идёт звук', 'В острове выбор вывода звука: наушники, колонки, монитор.', 'SoundSwitch и EarTrumpet'),
 ('Пипетка цвета', 'Берёт цвет с экрана и копирует его код.', 'PowerToys Color Picker'),
 ('Действия с выделенным', 'Выделил текст, над ним кнопки: копировать, перевести, найти, May Ai.', 'PopClip в macOS'),
]
EXT_IMG = [14, 17, 22, 23, 25, 26, 27, 28, 29, 30]
OWN_IMG = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 15, 16, 18, 19, 20, 21, 24]
