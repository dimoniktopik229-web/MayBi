import sys
sys.path.insert(0, '/home/user/mock')
from ideas6 import *
from ideas6 import veil

S = {}
def sk(i):
    def deco(f): S[i] = f; return f
    return deco

@sk(1)
def _():  # 8px grid
    b, d = panel()
    for x in range(40, w - 39, 24): d.line((x, 0, x, h), fill=(52, 50, 47, 255), width=1)
    for i, t in enumerate(('Ширина острова', 'Высота', 'Радиус угла')):
        row(d, b, 80 + i * 80, 'blue', 'sliders', t, ('260', '38', '22')[i])
    note(d, 'Все строки, карточки и превью стоят на одной сетке: края ровные', 340, L)
    return b

@sk(2)
def _():  # typography hierarchy
    b, d = panel()
    txt(d, (40, 70), 'Положение и размер', 34, 'Bold')
    txt(d, (40, 120), 'Закрытый остров', 20, 'SemiBold', fill=OR)
    txt(d, (40, 170), 'Ширина острова', 20, 'SemiBold'); txt(d, (40, 200), 'Сколько места он занимает сверху', 16, fill=G)
    for i, (t, s_) in enumerate((('Заголовок', 34), ('Раздел', 20), ('Подпись', 16))):
        txt(d, (w - 60, 70 + i * 60), f'{t} · {s_}', 16, fill=L, anchor='rm')
    note(d, 'Три чётких уровня текста вместо почти одинаковых размеров', 330)
    return b

@sk(3)
def _():  # icon consistency
    b, d = panel()
    for i, (hue, g) in enumerate((('blue', 'sliders'), ('purple', 'brush'), ('teal', 'grid'), ('amber', 'bell'), ('green', 'eye'), ('red', 'bolt'), ('pink', 'star'))):
        tile(b, 60 + i * 115, 90, 80, hue, g)
    d = ImageDraw.Draw(b, 'RGBA')
    d.line((40, 82, w - 40, 82), fill=(242, 160, 124, 150), width=1); d.line((40, 178, w - 40, 178), fill=(242, 160, 124, 150), width=1)
    note(d, 'Одна толщина линий и один размер рисунка во всех плитках', 260, L)
    return b

@sk(4)
def _():  # bigger controls
    b, d = panel()
    d.rounded_rectangle((60, 80, 160, 130), 25, fill=OR); d.ellipse((112, 84, 156, 126), fill=WH)
    for r in range(10, 0, -2): veil(b, (112 - r, 84 - r + 4, 156 + r, 126 + r + 4), (0, 0, 0), 10, 30)
    d = ImageDraw.Draw(b, 'RGBA'); d.ellipse((112, 84, 156, 126), fill=WH)
    slider(d, 220, w - 60, 105, .6)
    txt(d, (60, 200), 'Переключатели и ползунки чуть крупнее, бегунок с мягкой тенью,', 18, fill=L)
    txt(d, (60, 232), 'по ним легко попасть мышью и пальцем', 18, fill=L)
    return b

@sk(5)
def _():  # hover / press states
    b, d = panel()
    row(d, b, 80, 'blue', 'sliders', 'Ширина острова', '260')
    d.rounded_rectangle((40, 128, w - 40, 192), 16, fill=(56, 54, 50, 255)); tile(b, 56, 138, 44, 'blue', 'sliders'); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (116, 160), 'Высота', 20, 'SemiBold'); txt(d, (w - 64, 160), '38', 19, 'SemiBold', fill=OR, anchor='rm'); P.cursor(d, 400, 166)
    d.rounded_rectangle((46, 214, w - 46, 270), 14, fill=(66, 54, 46, 255)); tile(b, 60, 220, 44, 'blue', 'sliders'); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (116, 242), 'Радиус угла', 20, 'SemiBold')
    for y, t in ((80, 'обычно'), (160, 'наведение'), (242, 'нажатие')): txt(d, (w - 140, y), t, 15, fill=G, anchor='rm')
    return b

@sk(6)
def _():  # short pages grouped into cards
    b, d = panel()
    for gi, (t, n) in enumerate((('Внешний вид', 2), ('Поведение', 1))):
        y0 = 30 + gi * 170
        d.rounded_rectangle((40, y0, w - 40, y0 + 40 + n * 60), 20, fill=(40, 39, 37, 255))
        txt(d, (64, y0 + 24), t, 17, 'SemiBold', fill=OR)
        for k in range(n): row(d, b, y0 + 70 + k * 58, 'teal', 'grid', ('Размер значков', 'Отступ', 'Скрывать')[gi * 2 + k], x0=52, x1=w - 52)
    note(d, 'Короткие страницы собраны в карточки, а не растянуты по окну', 345)
    return b

@sk(7)
def _():  # cleaner preview
    b, d = panel()
    card = sky(w - 120, 260)
    vg = Image.new('L', card.size, 0); ImageDraw.Draw(vg).ellipse((-200, -160, card.size[0] + 200, card.size[1] + 160), fill=255)
    dark = Image.new('RGBA', card.size, (0, 0, 0, 120)); dark.putalpha(vg.point(lambda v: 120 - v * 120 // 255))
    card.alpha_composite(dark); put(card, ISL, card.size[0] / 2, 60, .5)
    m = Image.new('L', card.size, 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, card.size[0] - 1, card.size[1] - 1), 24, fill=255); card.putalpha(m)
    b.alpha_composite(card, (60, 40)); d = ImageDraw.Draw(b, 'RGBA')
    note(d, 'Превью со скруглением 24, мягкой виньеткой и без лишних подписей', 340)
    return b

@sk(8)
def _():  # island spring morph
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for k, (wd, hh, a) in enumerate(((220, 40, 70), (420, 120, 140), (520, 170, 245))):
        veil(b, (w / 2 - wd / 2, 20, w / 2 + wd / 2, 20 + hh), (16, 16, 16), a, 28)
    d = ImageDraw.Draw(b, 'RGBA')
    note(d, 'Остров раскрывается одним плавным движением с лёгкой пружиной', 330, b=b)
    return b

@sk(9)
def _():  # island highlight edge
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    dk = Image.new('RGBA', b.size, (10, 12, 16, 170)); b.alpha_composite(dk); d = ImageDraw.Draw(b, 'RGBA')
    for i, edge in enumerate((False, True)):
        x = 230 + i * 440
        d.rounded_rectangle((x - 170, 110, x + 170, 170), 30, fill=(18, 18, 18, 255), outline=(255, 255, 255, 70) if edge else None, width=2)
        if edge: d.arc((x - 150, 108, x + 150, 136), 200, 340, fill=(255, 255, 255, 140), width=2)
        txt(d, (x, 140), '12:30', 22, 'SemiBold', fill=WH, anchor='mm')
        txt(d, (x, 220), ('как сейчас', 'тонкий светлый край')[i], 17, fill=L, anchor='mm')
    note(d, 'Остров не теряется на тёмных обоях', 320, b=b)
    return b

@sk(10)
def _():  # tabular digits
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (150, 80, w - 150, 160), (16, 16, 16), 245, 40); d = ImageDraw.Draw(b, 'RGBA')
    x = 220
    for ch in '11:11':
        txt(d, (x + 18, 120), ch, 40, 'SemiBold', fill=WH, anchor='mm'); x += 36 if ch != ':' else 22
    txt(d, (520, 120), '0:41 / 3:12', 26, 'SemiBold', fill=L, anchor='lm')
    note(d, 'Цифры одной ширины: часы и время трека не дёргаются', 300, b=b)
    return b

@sk(11)
def _():  # capsule icons same style
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (60, 120, w - 60, 200), (16, 16, 16), 235, 40); d = ImageDraw.Draw(b, 'RGBA')
    for i, (hue, g, t) in enumerate((('teal', 'wave', '48 %'), ('blue', 'monitor', '62°'), ('green', 'bolt', '87 %'), ('amber', 'sound', '70'))):
        x = 90 + i * 195
        tile(b, x, 140, 40, hue, g); d = ImageDraw.Draw(b, 'RGBA'); txt(d, (x + 52, 160), t, 20, 'SemiBold', fill=WH)
    note(d, 'Значки капсул в том же стиле, что в настройках', 300, b=b)
    return b

@sk(12)
def _():  # glass dock
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    bx = (150, 220, w - 150, 320)
    blur = b.crop(bx).filter(ImageFilter.GaussianBlur(16)); m = Image.new('L', blur.size, 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, blur.size[0] - 1, blur.size[1] - 1), 32, fill=255)
    b.paste(blur, bx[:2], m); veil(b, bx, (255, 255, 255), 40, 32); d = ImageDraw.Draw(b, 'RGBA'); d.rounded_rectangle(bx, 32, outline=(255, 255, 255, 120), width=2)
    for k in range(6): tile(b, 180 + k * 92, 236, 68, list(HUES)[k], ['folder', 'grid', 'play', 'brush', 'cup', 'star'][k])
    d = ImageDraw.Draw(b, 'RGBA'); note(d, 'Подложка дока — мягкое стекло, а не плотная полоса', 60, b=b)
    return b

@sk(13)
def _():  # dock tooltip
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (150, 230, w - 150, 320), (20, 20, 20), 200, 32); d = ImageDraw.Draw(b, 'RGBA')
    for k in range(6): tile(b, 180 + k * 92, 241, 68, list(HUES)[k], ['folder', 'grid', 'play', 'brush', 'cup', 'star'][k])
    d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (322, 170, 482, 212), (20, 20, 20), 235, 21); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (402, 191), 'Проводник', 18, 'SemiBold', fill=WH, anchor='mm'); P.cursor(d, 410, 270)
    return b

@sk(14)
def _():  # launch bounce
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (150, 250, w - 150, 340), (20, 20, 20), 200, 32)
    for k in range(6): tile(b, 180 + k * 92, 262 - (22 if k == 2 else 0), 68, list(HUES)[k], ['folder', 'grid', 'play', 'brush', 'cup', 'star'][k])
    d = ImageDraw.Draw(b, 'RGBA')
    for r, a in ((40, 160), (60, 90)): d.arc((396 - r, 270 - r - 22, 396 + r, 270 + r - 22), 200, 340, fill=(255, 255, 255, a), width=2)
    note(d, 'Значок при запуске мягко подпрыгивает один раз', 60, b=b)
    return b

@sk(15)
def _():  # MayFinder results
    b, d = panel()
    d.rounded_rectangle((40, 30, w - 40, 90), 18, fill=(46, 45, 42, 255), outline=OR, width=2); txt(d, (70, 60), 'фот', 22)
    for i, (t, hue, g) in enumerate((('Фотографии', 'blue', 'folder'), ('Фото экрана', 'purple', 'monitor'), ('Фотошоп', 'teal', 'brush'))):
        y = 140 + i * 72
        if i == 0: d.rounded_rectangle((40, y - 32, w - 40, y + 32), 16, fill=(58, 46, 38, 255))
        tile(b, 58, y - 26, 52, hue, g); d = ImageDraw.Draw(b, 'RGBA')
        txt(d, (126, y), t[:3], 21, 'Bold', fill=OR); txt(d, (126 + d.textlength(t[:3], font=P.font('Bold', 21)), y), t[3:], 21, 'Medium')
    return b

@sk(16)
def _():  # Start sections as cards
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (150, 20, w - 150, h - 20), (24, 24, 24), 240, 24); d = ImageDraw.Draw(b, 'RGBA')
    for gi, t in enumerate(('Закреплённые', 'Недавние')):
        y0 = 40 + gi * 165
        d.rounded_rectangle((175, y0, w - 175, y0 + 150), 18, fill=(40, 39, 37, 255)); txt(d, (200, y0 + 26), t, 17, 'SemiBold', fill=OR)
        for k in range(6): tile(b, 205 + k * 88, y0 + 55, 60, list(HUES)[(k + gi * 3) % 9], ['folder', 'grid', 'play', 'brush', 'cup', 'star'][k])
        d = ImageDraw.Draw(b, 'RGBA')
    return b

@sk(17)
def _():  # MayStage thumbnails
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for k in range(3):
        x = 80 + k * 270
        for r in range(12, 0, -3): veil(b, (x - r, 70 - r + 8, x + 230 + r, 230 + r + 8), (0, 0, 0), 18, 18 + r)
        d = ImageDraw.Draw(b, 'RGBA'); win(d, (x, 70, x + 230, 230), light=(k == 1))
        tile(b, x + 10, 244, 34, list(HUES)[k], ['folder', 'search', 'play'][k]); d = ImageDraw.Draw(b, 'RGBA')
        txt(d, (x + 54, 261), ('Проводник', 'Браузер', 'Плеер')[k], 17, 'SemiBold', fill=WH)
    return b

@sk(18)
def _():  # unified widgets
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for k, (t, v) in enumerate((('Погода', '−3°'), ('Процессор', '18 %'), ('Заметка', 'купить хлеб'))):
        x = 60 + k * 270
        veil(b, (x, 80, x + 240, 260), (20, 20, 20), 215, 22); d = ImageDraw.Draw(b, 'RGBA')
        txt(d, (x + 20, 110), t, 16, 'SemiBold', fill=G); txt(d, (x + 20, 170), v, 30 if k < 2 else 20, 'Bold', fill=WH)
    note(d, 'Одинаковые заголовки, радиусы и отступы у всех виджетов', 320, b=b)
    return b

@sk(19)
def _():  # illustrated weather icons
    b, d = panel()
    for k, t in enumerate(('Ясно', 'Облачно', 'Дождь', 'Снег')):
        x = 60 + k * 205
        d.rounded_rectangle((x, 50, x + 180, 230), 22, fill=(40, 39, 37, 255))
        cx, cy = x + 90, 120
        if k in (0, 1): d.ellipse((cx - 28 - (14 if k else 0), cy - 28 - (10 if k else 0), cx + 28 - (14 if k else 0), cy + 28 - (10 if k else 0)), fill=(255, 200, 80, 255))
        if k >= 1:
            d.ellipse((cx - 40, cy - 10, cx + 10, cy + 30), fill=(230, 232, 238, 255)); d.ellipse((cx - 10, cy - 24, cx + 44, cy + 30), fill=(230, 232, 238, 255))
        if k == 2:
            for j in range(4): d.line((cx - 30 + j * 18, cy + 40, cx - 36 + j * 18, cy + 56), fill=(110, 170, 255, 255), width=4)
        if k == 3:
            for j in range(4): d.ellipse((cx - 32 + j * 18, cy + 42, cx - 24 + j * 18, cy + 50), fill=WH)
        txt(d, (x + 90, 205), t, 17, 'SemiBold', anchor='mm')
    return b

@sk(20)
def _():  # notification card
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (w - 470, 40, w - 40, 160), (24, 24, 24), 240, 22); d = ImageDraw.Draw(b, 'RGBA')
    tile(b, w - 450, 62, 52, 'blue', 'bell'); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (w - 380, 80), 'Telegram', 19, 'Bold', fill=WH); txt(d, (w - 60, 80), 'сейчас', 15, fill=G, anchor='rm')
    txt(d, (w - 380, 116), 'Лиза: скинь фотки с вечера', 17, fill=L)
    note(d, 'Значок, жирный заголовок, время справа, плавно выезжает сверху', 320, b=b)
    return b

@sk(21)
def _():  # Iskra shadow and transitions
    b = studio(w, h); d = ImageDraw.Draw(b, 'RGBA')
    for k, x in enumerate((220, 450, 680)):
        veil(b, (x - 60, 250, x + 60, 270), (0, 0, 0), 90, 10)
        put(b, PET, x, 180 - (24 if k == 1 else 0), .5 + k * .05)
    d = ImageDraw.Draw(b, 'RGBA'); note(d, 'Мягкая тень под Искрой и плавный переход между позами', 330, L)
    return b

@sk(22)
def _():  # wallpaper gallery tiles
    b, d = panel()
    for k in range(3):
        x = 40 + k * 280
        c = sky(260, 146); c.putalpha(Image.new('L', c.size, 255))
        bl = c.crop((0, 100, 260, 146)).filter(ImageFilter.GaussianBlur(8)); c.paste(bl, (0, 100))
        m = Image.new('L', c.size, 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, 259, 145), 18, fill=255); c.putalpha(m)
        b.alpha_composite(c, (x, 80)); d = ImageDraw.Draw(b, 'RGBA'); txt(d, (x + 16, 203), ('Туман', 'Берег', 'Горы')[k], 17, 'SemiBold', fill=WH)
    note(d, 'Плитки 16:9, подпись на размытой полоске снизу', 300)
    return b

@sk(23)
def _():  # tray menu styled
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (0, h - 40, w, h), (20, 20, 20), 230, 0)
    veil(b, (w - 330, 40, w - 40, h - 52), (28, 28, 28), 245, 18); d = ImageDraw.Draw(b, 'RGBA')
    for i, (t, hue, g) in enumerate((('Настройки', 'gray', 'sliders'), ('Принудительное скрытие', 'purple', 'eye'), ('Перезапустить', 'teal', 'bolt'), ('Выйти', 'red', 'help'))):
        y = 76 + i * 58
        tile(b, w - 310, y - 18, 36, hue, g); d = ImageDraw.Draw(b, 'RGBA'); txt(d, (w - 262, y), t, 16, 'SemiBold', fill=WH)
    return b

@sk(24)
def _():  # May Ai chat look
    b, d = panel()
    d.rounded_rectangle((300, 30, w - 40, 86), 22, fill=OR); txt(d, (324, 58), 'сделай заметку на завтра', 18, 'SemiBold', fill=INK)
    put(b, PET, 70, 140, .32); d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((110, 110, 640, 190), 22, fill=(52, 50, 47, 255)); txt(d, (134, 136), 'Готово: «Позвонить в банк»,', 18, fill=WH); txt(d, (134, 166), 'завтра в 10:00', 18, fill=WH)
    d.rounded_rectangle((40, 280, w - 40, 340), 26, fill=(46, 45, 42, 255)); txt(d, (70, 310), 'Напиши May Ai…', 18, fill=G)
    return b

@sk(25)
def _():  # installer
    b = studio(w, h); d = ImageDraw.Draw(b, 'RGBA')
    d.arc((90, 70, 330, 310), -90, 180, fill=OR, width=14); d.arc((90, 70, 330, 310), 180, 270, fill=(70, 68, 64, 255), width=14)
    txt(d, (210, 190), '75 %', 34, 'Bold', anchor='mm')
    txt(d, (390, 160), 'Устанавливаю MayBi', 26, 'Bold'); txt(d, (390, 200), 'остров, док и обои', 18, fill=L)
    return b

@sk(26)
def _():  # splash
    b = studio(w, h); d = ImageDraw.Draw(b, 'RGBA')
    try:
        mk = Image.open('/home/user/assets/maybi-mark.png').convert('RGBA'); mk.thumbnail((140, 140)); b.alpha_composite(mk, (int(w / 2 - mk.width / 2), 80))
    except Exception:
        d.ellipse((w / 2 - 60, 90, w / 2 + 60, 210), fill=OR)
    d = ImageDraw.Draw(b, 'RGBA'); txt(d, (w / 2, 260), 'MayBi', 30, 'Bold', anchor='mm')
    d.rounded_rectangle((w / 2 - 80, 300, w / 2 + 80, 306), 3, fill=(70, 68, 64, 255)); d.rounded_rectangle((w / 2 - 80, 300, w / 2 + 10, 306), 3, fill=OR)
    return b

@sk(27)
def _():  # status colors
    b, d = panel()
    for k, (t, c) in enumerate((('Всё хорошо', (92, 186, 110)), ('Обрати внимание', (236, 170, 70)), ('Ошибка', (232, 96, 88)))):
        y = 70 + k * 80
        d.rounded_rectangle((40, y - 28, w - 40, y + 28), 16, fill=(44, 43, 40, 255))
        d.ellipse((60, y - 10, 80, y + 10), fill=c + (255,)); txt(d, (100, y), t, 19, 'SemiBold')
        txt(d, (w - 60, y), 'остров · капсулы · настройки', 15, fill=G, anchor='rm')
    note(d, 'Одни и те же три цвета состояний во всех частях MayBi', 330)
    return b

@sk(28)
def _():  # contrast
    b, d = panel()
    txt(d, (60, 80), 'Подпись строки', 20, fill=(105, 102, 98, 255)); txt(d, (420, 80), 'Подпись строки', 20, fill=(185, 181, 174, 255))
    txt(d, (60, 130), 'контраст 3:1', 16, fill=(232, 96, 88, 255)); txt(d, (420, 130), 'контраст 7:1', 16, fill=(92, 186, 110, 255))
    note(d, 'Серые подписи светлее, чтобы читались на любом экране', 300)
    return b

@sk(29)
def _():  # one motion tempo
    b, d = panel()
    pts = []
    for i in range(101):
        t = i / 100; e = 1 - (1 - t) ** 3
        pts.append((80 + t * 420, 300 - e * 220))
    d.line(pts, fill=OR, width=4); d.line((80, 300, 500, 300), fill=(90, 88, 84, 255), width=2); d.line((80, 300, 80, 80), fill=(90, 88, 84, 255), width=2)
    txt(d, (560, 140), '200 мс', 30, 'Bold'); txt(d, (560, 185), 'одна кривая для всех', 18, fill=L); txt(d, (560, 215), 'переходов MayBi', 18, fill=L)
    return b

@sk(30)
def _():  # backdrop adapts to wallpaper
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    d.rectangle((w / 2, 0, w, h), fill=(236, 232, 224, 255))
    veil(b, (60, 120, 400, 190), (20, 20, 20), 120, 30); veil(b, (w / 2 + 50, 120, w - 60, 190), (20, 20, 20), 225, 30)
    d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (230, 155), '12:30', 22, 'SemiBold', fill=WH, anchor='mm'); txt(d, (w / 2 + 220, 155), '12:30', 22, 'SemiBold', fill=WH, anchor='mm')
    txt(d, (230, 240), 'тёмные обои — легче', 17, fill=WH, anchor='mm'); txt(d, (w / 2 + 220, 240), 'светлые обои — плотнее', 17, fill=(40, 40, 40, 255), anchor='mm')
    return b

R8 = [
 ('Окно настроек', ['Единая сетка отступов|Все строки, карточки и превью стоят на одной сетке 8 пкс: ровные края, одинаковые промежутки.',
   'Три уровня текста|Заголовок страницы крупный и плотный, разделы акцентом, подписи мельче и светлее.',
   'Значки одного почерка|Одна толщина линий и один размер рисунка во всех плитках строк.',
   'Крупнее переключатели и ползунки|Чуть больше, бегунок с мягкой тенью, легко попасть.',
   'Наведение и нажатие|Строка мягко подсвечивается под мышью и чуть темнеет при нажатии.',
   'Короткие страницы карточками|Строки собраны в карточки по смыслу, страница не растянута пустотой.',
   'Чище превью|Скругление 24, мягкая виньетка по краям, без лишних подписей.']),
 ('Остров и капсулы', ['Раскрытие одним движением|Остров раскрывается плавно, с лёгкой пружиной, без рывков.',
   'Светлый край острова|Тонкий светлый край сверху: остров не теряется на тёмных обоях.',
   'Ровные цифры|Цифры одной ширины в часах и времени трека, ничего не дёргается.',
   'Значки капсул как в настройках|Плитки капсул в том же стиле, что значки строк.']),
 ('Док', ['Стеклянная подложка дока|Мягкое стекло с размытием вместо плотной полосы.',
   'Подпись над значком|Капсула с названием программы в стиле MayBi при наведении.',
   'Мягкий отскок при запуске|Значок один раз плавно подпрыгивает, без резких прыжков.']),
 ('Пуск, MayFinder, MayStage', ['Подсветка совпадения|В поиске Пуска крупные значки, совпавшие буквы выделены.',
   'Разделы Пуска карточками|Закреплённые и недавние в карточках с одинаковыми радиусами.',
   'Миниатюры окон MayStage|Мягкая тень, под миниатюрой значок и имя программы.']),
 ('Виджеты, уведомления, Искра', ['Виджеты в одном стиле|Одинаковые заголовки, радиусы и отступы у всех виджетов.',
   'Рисованные значки погоды|Солнце, облака, дождь и снег нарисованы, а не значками-схемами.',
   'Карточка уведомления|Значок программы, жирный заголовок, время справа, плавное появление сверху.',
   'Тень и переходы Искры|Мягкая тень под Искрой и плавный переход между позами.']),
 ('Обои и окна MayBi', ['Галерея обоев|Плитки 16:9, подпись на размытой полоске внизу.',
   'Меню трея в стиле MayBi|Тёмное скруглённое меню со значками вместо стандартного меню Windows.',
   'Окно May Ai как чат|Сообщения пузырями, ответы с Искрой, поле ввода внизу.',
   'Установщик в стиле MayBi|Тёмный экран, прогресс дугой, понятный текст шага.',
   'Экран запуска|Знак MayBi и тонкая полоска загрузки, плавное появление.']),
 ('Во всём MayBi', ['Одни цвета состояний|Зелёный, жёлтый и красный одинаковые в острове, капсулах и настройках.',
   'Читаемые подписи|Серый текст светлее, контраст не ниже 4,5 к 1.',
   'Один темп анимаций|Все переходы около 200 мс с одной плавной кривой.',
   'Подложка под обои|На светлых обоях подложка острова и дока плотнее, на тёмных легче.']),
]
