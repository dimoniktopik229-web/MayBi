import sys
sys.path.insert(0, '/home/user/mock')
from ideas6 import *
from ideas6 import veil

S = {}
def sk(i):
    def deco(f): S[i] = f; return f
    return deco

def k6():
    b, d = panel()
    for side, (x0, x1, lab) in enumerate(((30, 430, 'Сейчас'), (470, 870, 'Будет'))):
        d.rounded_rectangle((x0, 20, x1, 330), 18, fill=(28, 27, 26, 255))
        txt(d, (x0 + 20, 46), lab, 17, 'SemiBold', fill=OR if side else G)
        if side == 0:
            for k, t in enumerate(('Размер значков', 'Отступ', 'Скрывать')):
                row(d, b, 100 + k * 62, 'teal', 'grid', t, x0=x0 + 14, x1=x1 - 14)
            txt(d, ((x0 + x1) / 2, 290), 'а ниже пусто', 16, fill=G, anchor='mm')
        else:
            for gi, (t, rows) in enumerate((('Внешний вид', ('Размер значков', 'Отступ')), ('Поведение', ('Скрывать',)))):
                y0 = 70 + gi * 150
                d.rounded_rectangle((x0 + 12, y0, x1 - 12, y0 + 34 + len(rows) * 52), 16, fill=(44, 43, 40, 255))
                txt(d, (x0 + 30, y0 + 20), t, 15, 'SemiBold', fill=OR)
                for k, r in enumerate(rows):
                    tile(b, x0 + 28, y0 + 38 + k * 52, 36, 'teal', 'grid'); d = ImageDraw.Draw(b, 'RGBA'); txt(d, (x0 + 78, y0 + 56 + k * 52), r, 17, 'SemiBold')
    note(d, 'Строки собраны в карточки по смыслу, страница выглядит цельной', 358, L)
    return b

def dockbar(b, y, n=6, lift=None, gap=92, x0=180):
    veil(b, (x0 - 30, y - 12, x0 - 30 + n * gap + 40, y + 80), (20, 20, 20), 200, 32)
    for k in range(n):
        tile(b, x0 + k * gap + (14 if lift is not None and k > lift else 0) - (14 if lift is not None and k <= lift else 0), y, 68, list(HUES)[k], ['folder', 'grid', 'play', 'brush', 'cup', 'star', 'bell'][k])

@sk(1)
def _():  # player in island
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (170, 30, w - 170, 250), (14, 14, 14), 245, 34); d = ImageDraw.Draw(b, 'RGBA')
    c = sky(120, 120); m = Image.new('L', (120, 120), 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, 119, 119), 22, fill=255); c.putalpha(m); b.alpha_composite(c, (200, 60))
    d = ImageDraw.Draw(b, 'RGBA'); txt(d, (345, 85), 'Название трека', 20, 'Bold', fill=WH); txt(d, (345, 115), 'Исполнитель', 17, fill=G)
    cx = 470
    d.polygon([(cx - 70, 160), (cx - 50, 146), (cx - 50, 174)], fill=WH); d.rectangle((cx - 76, 146, cx - 72, 174), fill=WH)
    d.rectangle((cx - 12, 144, cx - 4, 176), fill=WH); d.rectangle((cx + 4, 144, cx + 12, 176), fill=WH)
    d.polygon([(cx + 70, 160), (cx + 50, 146), (cx + 50, 174)], fill=WH); d.rectangle((cx + 72, 146, cx + 76, 174), fill=WH)
    d.rounded_rectangle((200, 205, w - 200, 211), 3, fill=(70, 68, 64, 255)); d.rounded_rectangle((200, 205, 420, 211), 3, fill=WH)
    txt(d, (200, 228), '1:12', 14, fill=G); txt(d, (w - 200, 228), '3:40', 14, fill=G, anchor='rm')
    note(d, 'Крупнее обложка и кнопки, время по краям полосы', 320, b=b)
    return b

@sk(2)
def _():  # softer glow pulse
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for r in range(40, 0, -4): veil(b, (w / 2 - 170 - r, 60 - r, w / 2 + 170 + r, 120 + r), (150, 110, 230), 14, 30 + r)
    veil(b, (w / 2 - 170, 60, w / 2 + 170, 120), (14, 14, 14), 255, 30)
    note(d, 'Свечение мягко дышит в такт, без резких вспышек', 300, b=b)
    return b

@sk(3)
def _():  # network capsule graph
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (180, 80, w - 180, 220), (14, 14, 14), 240, 30); d = ImageDraw.Draw(b, 'RGBA')
    pts = [(220 + i * 9, 180 - (math.sin(i * .25) * 22 + math.sin(i * .07) * 18 + 30)) for i in range(50)]
    d.line(pts, fill=(52, 176, 170, 255), width=3, joint='curve')
    txt(d, (w - 210, 120), '↓ 48 Мбит/с', 19, 'SemiBold', fill=WH, anchor='rm'); txt(d, (w - 210, 160), '↑ 6', 17, fill=G, anchor='rm')
    note(d, 'Скорость плавной линией за минуту, а не скачущими цифрами', 300, b=b)
    return b

@sk(4)
def _():  # monitoring mini charts
    b, d = panel()
    for k, (t, hue) in enumerate((('Процессор', 'blue'), ('Видеокарта', 'green'), ('Память', 'purple'))):
        x = 40 + k * 280
        d.rounded_rectangle((x, 50, x + 260, 250), 18, fill=(40, 39, 37, 255)); txt(d, (x + 20, 80), t, 16, 'SemiBold', fill=G)
        for gy in (140, 180, 220): d.line((x + 20, gy, x + 240, gy), fill=(60, 58, 54, 255), width=1)
        c = HUES[hue]; pts = [(x + 20 + i * 11, 210 - abs(math.sin(i * .4 + k)) * 60) for i in range(21)]
        d.line(pts, fill=c + (255,), width=3); txt(d, (x + 240, 80), ('18 %', '42 %', '61 %')[k], 18, 'Bold', anchor='rm')
    note(d, 'Одинаковые оси, сетка и толщина линий у всех графиков', 320)
    return b

@sk(5)
def _():  # dock menu
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    dockbar(b, 280)
    veil(b, (300, 40, 560, 250), (26, 26, 26), 245, 18); d = ImageDraw.Draw(b, 'RGBA')
    for k, (t, red) in enumerate((('Открыть', False), ('Закрепить', False), ('Показать в папке', False), ('Закрыть', True))):
        y = 75 + k * 44
        if k == 3: d.line((316, y - 22, 544, y - 22), fill=(70, 68, 64, 255), width=1)
        txt(d, (330, y), t, 17, 'SemiBold', fill=(255, 120, 110, 255) if red else WH)
    return b

@sk(6)
def _():  # app icons one shape
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (150, 140, w - 150, 240), (20, 20, 20), 200, 32); d = ImageDraw.Draw(b, 'RGBA')
    for k in range(6):
        x = 180 + k * 92
        tile(b, x, 156, 68, list(HUES)[k], ['folder', 'grid', 'play', 'brush', 'cup', 'star'][k])
    note(d, 'Значки разных программ приведены к одной форме и размеру', 300, b=b)
    return b

@sk(7)
def _():  # clipboard cards
    b, d = panel()
    items = [('текст', 'Встреча в 15:00 у входа'), ('ссылка', 'github.com/…/pull/89'), ('цвет', '#F2A07C')]
    for k, (t, v) in enumerate(items):
        y = 70 + k * 90
        d.rounded_rectangle((40, y - 36, w - 40, y + 36), 18, fill=(44, 43, 40, 255))
        if t == 'цвет': d.rounded_rectangle((60, y - 20, 100, y + 20), 10, fill=OR)
        else: tile(b, 60, y - 20, 40, 'blue' if t == 'ссылка' else 'gray', 'search' if t == 'ссылка' else 'text'); d = ImageDraw.Draw(b, 'RGBA')
        txt(d, (120, y), v, 18, 'SemiBold'); txt(d, (w - 60, y), t, 15, fill=G, anchor='rm')
    return b

def q8_new():
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (20, 20, 520, h - 20), (30, 30, 29), 245, 20); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (44, 54), 'Настройки › История и загрузки', 16, 'SemiBold', fill=OR)
    for k, (t, s_, f) in enumerate((('фото.zip', '120 МБ', 1), ('видео.mp4', '1,4 ГБ', .62), ('отчёт.pdf', '2 МБ', 1))):
        y = 110 + k * 72
        d.rounded_rectangle((40, y - 30, 500, y + 30), 14, fill=(44, 43, 40, 255))
        tile(b, 56, y - 20, 40, ('amber', 'purple', 'red')[k], 'folder'); d = ImageDraw.Draw(b, 'RGBA')
        txt(d, (110, y - 8), t, 17, 'SemiBold'); txt(d, (110, y + 14), s_, 13, fill=G)
        if f < 1: d.arc((450, y - 16, 482, y + 16), -90, -90 + 360 * f, fill=OR, width=4)
        else: txt(d, (466, y), '✓', 18, 'Bold', fill=(92, 186, 110, 255), anchor='mm')
    put(b, ISL, 720, 70, .4)
    veil(b, (600, 120, 860, 200), (14, 14, 14), 240, 18); d = ImageDraw.Draw(b, 'RGBA')
    tile(b, 616, 140, 40, 'purple', 'folder'); d = ImageDraw.Draw(b, 'RGBA'); txt(d, (668, 150), 'видео.mp4', 15, 'SemiBold', fill=WH)
    d.rounded_rectangle((668, 170, 840, 176), 3, fill=(70, 68, 64, 255)); d.rounded_rectangle((668, 170, 775, 176), 3, fill=OR)
    veil(b, (560, 230, 880, 300), (18, 18, 18), 215, 16); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (576, 252), 'Слева: список в настройках', 15, fill=WH); txt(d, (576, 280), 'Справа: та же загрузка на острове', 15, fill=WH)
    return b


def q14_new():
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    d.ellipse((-60, h - 120, 80, h + 20), fill=OR)
    bx = (40, 30, 560, h - 60)
    bl = b.crop(bx).filter(ImageFilter.GaussianBlur(18)); m = Image.new('L', bl.size, 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, bl.size[0] - 1, bl.size[1] - 1), 24, fill=255)
    b.paste(bl, bx[:2], m); veil(b, bx, (20, 20, 20), 150, 24); d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((60, 50, 540, 100), 18, fill=(46, 45, 42, 220)); txt(d, (86, 75), 'настр', 20, fill=WH)
    for k, t in enumerate(('Настройки MayBi', 'Параметры Windows')):
        y = 135 + k * 50
        if k == 0: d.rounded_rectangle((60, y - 22, 540, y + 22), 12, fill=(242, 160, 124, 70))
        txt(d, (80, y), t, 17, 'SemiBold', fill=WH)
    for k, (key, t) in enumerate((('Enter', 'открыть'), ('Tab', 'действия'), ('Esc', 'закрыть'))):
        x = 60 + k * 165
        d.rounded_rectangle((x, 262, x + 56, 288), 8, fill=(70, 68, 64, 255)); txt(d, (x + 28, 275), key, 13, 'Bold', fill=WH, anchor='mm'); txt(d, (x + 64, 275), t, 14, fill=L)
    veil(b, (590, 120, 880, 230), (18, 18, 18), 215, 16); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (606, 145), 'Это поиск в Пуске', 16, 'SemiBold', fill=WH); txt(d, (606, 175), '(капля в углу).', 15, fill=L); txt(d, (606, 205), 'MayFinder тут ни при чём', 15, fill=L)
    return b


@sk(8)
def _():  # downloads list
    b, d = panel()
    for k, (t, s_, f) in enumerate((('фото.zip', '120 МБ', 1), ('видео.mp4', '1,4 ГБ', .62), ('отчёт.pdf', '2 МБ', 1))):
        y = 70 + k * 90
        d.rounded_rectangle((40, y - 36, w - 40, y + 36), 18, fill=(44, 43, 40, 255))
        tile(b, 60, y - 22, 44, ('amber', 'purple', 'red')[k], 'folder'); d = ImageDraw.Draw(b, 'RGBA')
        txt(d, (122, y - 8), t, 18, 'SemiBold'); txt(d, (122, y + 16), s_, 14, fill=G)
        if f < 1:
            d.arc((w - 96, y - 20, w - 56, y + 20), -90, -90 + 360 * f, fill=OR, width=5)
        else: txt(d, (w - 76, y), '✓', 20, 'Bold', fill=(92, 186, 110, 255), anchor='mm')
    return b

@sk(9)
def _():  # cursors on wallpaper
    b, d = panel()
    for k in range(4):
        x = 40 + k * 210
        c = sky(190, 150); m = Image.new('L', c.size, 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, 189, 149), 18, fill=255); c.putalpha(m); b.alpha_composite(c, (x, 60))
        d = ImageDraw.Draw(b, 'RGBA'); P.cursor(d, x + 85, 120)
        txt(d, (x + 95, 240), ('Обычный', 'Ссылка', 'Текст', 'Ожидание')[k], 16, 'SemiBold', anchor='mm')
    note(d, 'Курсоры показаны на твоих обоях, сразу видно, как читаются', 320)
    return b

@sk(10)
def _():  # border light flowing
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    x0, y0, x1, y1 = 20, 20, w - 20, h - 20
    per = 2 * (x1 - x0 + y1 - y0)
    for i in range(0, per, 6):
        a = max(0, 1 - abs((i / per) - .3) * 6)
        if a <= 0: continue
        c = (242, 160, 124, int(255 * a))
        if i < x1 - x0: p = (x0 + i, y0)
        elif i < x1 - x0 + y1 - y0: p = (x1, y0 + i - (x1 - x0))
        else: continue
        d.ellipse((p[0] - 4, p[1] - 4, p[0] + 4, p[1] + 4), fill=c)
    note(d, 'Подсветка плавно бежит вдоль рамки, а не мигает целиком', 300, b=b)
    return b

@sk(11)
def _():  # smart warning card
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (w - 480, 40, w - 40, 190), (26, 26, 26), 245, 22); d = ImageDraw.Draw(b, 'RGBA')
    tile(b, w - 460, 62, 52, 'amber', 'bolt'); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (w - 390, 80), 'Батарея 15 %', 19, 'Bold', fill=WH); txt(d, (w - 390, 112), 'Живые обои на паузе до зарядки', 16, fill=L)
    pill(d, w - 390, 134, 150, 'Понятно', True, 16)
    return b

@sk(12)
def _():  # recording panel
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for x in range(160, 740, 16): d.line((x, 60, x + 8, 60), fill=WH, width=2); d.line((x, 260, x + 8, 260), fill=WH, width=2)
    veil(b, (w / 2 - 140, 290, w / 2 + 140, 340), (16, 16, 16), 240, 25); d = ImageDraw.Draw(b, 'RGBA')
    d.ellipse((w / 2 - 120, 306, w / 2 - 102, 324), fill=(232, 96, 88, 255)); txt(d, (w / 2 - 90, 315), '0:42', 19, 'Bold', fill=WH)
    d.rounded_rectangle((w / 2 + 60, 302, w / 2 + 124, 328), 13, fill=(232, 96, 88, 255)); txt(d, (w / 2 + 92, 315), 'Стоп', 15, 'Bold', fill=WH, anchor='mm')
    return b

@sk(13)
def _():  # Start: big search, open animation
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for k, a in enumerate((80, 245)):
        s_ = .85 + k * .15
        veil(b, (w / 2 - 300 * s_, 190 - 160 * s_, w / 2 + 300 * s_, 190 + 160 * s_), (24, 24, 24), a, 24)
    d = ImageDraw.Draw(b, 'RGBA'); d.rounded_rectangle((w / 2 - 260, 50, w / 2 + 260, 106), 22, fill=(46, 45, 42, 255)); txt(d, (w / 2 - 230, 78), 'Поиск', 20, fill=G)
    return b

@sk(14)
def _():  # MayFinder glass + hints
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    bx = (150, 60, w - 150, 300)
    bl = b.crop(bx).filter(ImageFilter.GaussianBlur(18)); m = Image.new('L', bl.size, 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, bl.size[0] - 1, bl.size[1] - 1), 24, fill=255)
    b.paste(bl, bx[:2], m); veil(b, bx, (20, 20, 20), 150, 24); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (180, 100), 'настр', 22, fill=WH)
    for k, (key, t) in enumerate((('Enter', 'открыть'), ('Tab', 'действия'), ('Esc', 'закрыть'))):
        x = 180 + k * 200
        d.rounded_rectangle((x, 250, x + 64, 280), 8, fill=(70, 68, 64, 255)); txt(d, (x + 32, 265), key, 14, 'Bold', fill=WH, anchor='mm'); txt(d, (x + 76, 265), t, 15, fill=L)
    return b

@sk(15)
def _():  # MayStage stacks
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for gi in range(3):
        x = 70 + gi * 280
        for k in range(3, 0, -1):
            win(d, (x + k * 10, 90 - k * 10, x + 200 + k * 10, 230 - k * 10), light=(k == 1 and gi == 1))
    note(d, 'Окна одной группы лежат стопкой со смещением', 300, b=b)
    return b

@sk(16)
def _():  # desktop labels readable
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for k, t in enumerate(('Отчёт за декабрь', 'Фото', 'Игры')):
        x = 120 + k * 230
        tile(b, x, 80, 80, list(HUES)[k], 'folder')
        veil(b, (x - 40, 172, x + 120, 222), (18, 18, 18), 150, 12); d = ImageDraw.Draw(b, 'RGBA')
        txt(d, (x + 40, 188), t[:9], 15, 'SemiBold', fill=WH, anchor='mm'); txt(d, (x + 40, 208), t[9:], 15, 'SemiBold', fill=WH, anchor='mm')
    note(d, 'Подписи ярлыков в две строки на мягкой подложке', 300, b=b)
    return b

@sk(17)
def _():  # sticky compact header
    b, d = panel()
    d.rectangle((0, 0, w, 70), fill=(30, 30, 29, 255)); d.line((0, 70, w, 70), fill=(60, 58, 54, 255))
    txt(d, (40, 36), 'Положение и размер', 20, 'Bold')
    for k, t in enumerate(('Закрытый', 'Открытая')): pill(d, 420 + k * 170, 14, 155, t, k == 0, 15)
    for k in range(4): row(d, b, 120 + k * 62, 'blue', 'sliders', ('Ширина', 'Высота', 'Радиус', 'Отступ')[k])
    return b

@sk(18)
def _():  # stagger rows
    b, d = panel()
    for k, a in enumerate((1, .8, .55, .3)):
        y = 60 + k * 72
        lay = Image.new('RGBA', (w, h), (0, 0, 0, 0)); ld = ImageDraw.Draw(lay)
        row(ld, lay, y + int((1 - a) * 18), 'blue', 'sliders', ('Ширина', 'Высота', 'Радиус', 'Отступ')[k])
        lay.putalpha(lay.getchannel('A').point(lambda v, a=a: int(v * a))); b.alpha_composite(lay)
    d = ImageDraw.Draw(b, 'RGBA'); note(d, 'Строки появляются по очереди, мягко и быстро', 345)
    return b

@sk(19)
def _():  # search result cards with path
    b, d = panel()
    d.rounded_rectangle((40, 30, w - 40, 88), 18, fill=(46, 45, 42, 255), outline=OR, width=2); txt(d, (70, 59), 'радиус', 21)
    for k, (t, p, hue) in enumerate((('Радиус угла', 'Остров › Положение › Закрытый', 'blue'), ('Радиус дока', 'Панели › MayDock › Вид', 'teal'))):
        y = 140 + k * 86
        d.rounded_rectangle((40, y - 36, w - 40, y + 36), 18, fill=(58, 46, 38, 255) if k == 0 else (44, 43, 40, 255))
        tile(b, 60, y - 22, 44, hue, 'corner'); d = ImageDraw.Draw(b, 'RGBA'); txt(d, (122, y - 9), t, 18, 'SemiBold'); txt(d, (122, y + 15), p, 14, fill=G)
    return b

@sk(20)
def _():  # floating apply capsule
    b, d = panel()
    for k in range(3): row(d, b, 60 + k * 70, 'blue', 'sliders', ('Ширина', 'Высота', 'Радиус')[k])
    veil(b, (w / 2 - 230, 280, w / 2 + 230, 340), (12, 12, 12), 250, 30); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (w / 2 - 200, 310), '3 изменения', 18, 'SemiBold', fill=WH)
    pill(d, w / 2 - 20, 288, 110, 'Отмена', False, 15); pill(d, w / 2 + 100, 288, 115, 'Применить', True, 15)
    return b

@sk(21)
def _():  # thin scrollbar
    b, d = panel()
    for k in range(4): row(d, b, 60 + k * 72, 'blue', 'sliders', ('Ширина', 'Высота', 'Радиус', 'Отступ')[k], x1=w - 60)
    d.rounded_rectangle((w - 30, 40, w - 24, 160), 3, fill=(150, 146, 140, 255))
    note(d, 'Тонкая полоса прокрутки, видна только пока крутишь', 345)
    return b

@sk(22)
def _():  # own title bar
    b, d = panel()
    d.rectangle((0, 0, w, 56), fill=(28, 27, 26, 255))
    txt(d, (40, 28), 'Настройки MayBi', 17, 'SemiBold', fill=L)
    for k, c in enumerate(((236, 170, 70), (92, 186, 110), (232, 96, 88))):
        cx = w - 140 + k * 40; d.ellipse((cx - 9, 19, cx + 9, 37), fill=c + (255,))
    note(d, 'Свой заголовок окна без рамки Windows, кнопки в стиле MayBi', 200, L)
    return b

@sk(23)
def _():  # presets menu cards
    b, d = panel()
    d.rounded_rectangle((300, 30, w - 40, 340), 20, fill=(30, 30, 29, 255), outline=(70, 68, 64, 255), width=2)
    for k, t in enumerate(('Мой вечерний', 'Игры', 'Работа')):
        x = 320 + k * 175
        c = sky(160, 110); m = Image.new('L', c.size, 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, 159, 109), 14, fill=255); c.putalpha(m)
        put(c, ISL, 80, 16, .2); b.alpha_composite(c, (x, 60)); d = ImageDraw.Draw(b, 'RGBA'); txt(d, (x + 80, 196), t, 15, 'SemiBold', anchor='mm')
    txt(d, (40, 180), 'Пресеты', 20, 'Bold'); txt(d, (40, 212), 'с миниатюрой вида', 16, fill=G)
    return b

@sk(24)
def _():  # tooltip style
    b, d = panel()
    row(d, b, 200, 'blue', 'sliders', 'Ширина острова', '260')
    d.rounded_rectangle((60, 100, 420, 150), 16, fill=(12, 12, 12, 255)); d.polygon([(80, 149), (98, 149), (89, 162)], fill=(12, 12, 12, 255))
    txt(d, (80, 125), 'Сколько места он занимает', 16, fill=WH); P.cursor(d, 90, 206)
    note(d, 'Одна подсказка для всех: тёмная капсула через 0,4 с', 320)
    return b

@sk(25)
def _():  # confirm dialog
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (230, 50, w - 230, 320), (28, 28, 28), 248, 24); d = ImageDraw.Draw(b, 'RGBA')
    tile(b, 260, 80, 52, 'red', 'help'); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (330, 106), 'Сбросить остров?', 21, 'Bold', fill=WH); txt(d, (260, 170), 'Вернутся стандартные размер и вид.', 17, fill=L)
    pill(d, 260, 240, 160, 'Отмена'); d.rounded_rectangle((440, 240, 640, 284), 22, fill=(232, 96, 88, 255)); txt(d, (540, 262), 'Сбросить', 18, 'SemiBold', fill=WH, anchor='mm')
    return b

@sk(26)
def _():  # capsules flow from island
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (w / 2 - 160, 40, w / 2 + 160, 96), (14, 14, 14), 250, 28)
    for k, a in enumerate((90, 170, 250)):
        x = w / 2 + 170 + k * 70
        veil(b, (x, 48, x + 110, 88), (14, 14, 14), a, 20)
    note(d, 'Капсула выплывает из острова и так же возвращается', 300, b=b)
    return b

@sk(27)
def _():  # dock drag spacing
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    dockbar(b, 250, lift=2)
    tile(b, 430, 140, 76, 'amber', 'star'); d = ImageDraw.Draw(b, 'RGBA'); P.cursor(d, 470, 186)
    note(d, 'Тащишь значок — соседи плавно расходятся под него', 60, b=b)
    return b

@sk(28)
def _():  # folder with content preview
    b, d = panel()
    for k, t in enumerate(('Игры', 'Работа', 'Фото')):
        x = 80 + k * 270
        d.rounded_rectangle((x, 60, x + 150, 210), 32, fill=(58, 56, 52, 255))
        for j in range(4): tile(b, x + 18 + (j % 2) * 62, 78 + (j // 2) * 62, 52, list(HUES)[(j + k * 2) % 9], ['play', 'grid', 'star', 'brush'][j])
        d = ImageDraw.Draw(b, 'RGBA'); txt(d, (x + 75, 240), t, 18, 'SemiBold', anchor='mm')
    note(d, 'В папке ярлыков видны первые четыре значка', 320)
    return b

@sk(29)
def _():  # tray icon mono
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for k, (bg, fg) in enumerate((((20, 20, 20), (240, 240, 240)), ((236, 236, 236), (30, 30, 30)))):
        y = 90 + k * 120
        veil(b, (200, y, w - 200, y + 56), bg, 255, 8); d = ImageDraw.Draw(b, 'RGBA')
        for j in range(4): d.ellipse((w - 330 + j * 36, y + 20, w - 314 + j * 36, y + 36), fill=fg[:3] + (120,))
        d.rounded_rectangle((w - 250, y + 16, w - 226, y + 40), 6, outline=fg + (255,), width=3)
    note(d, 'Значок MayBi в трее одноцветный, подстраивается под панель', 320, b=b)
    return b

@sk(30)
def _():  # focus ring
    b, d = panel()
    pill(d, 60, 100, 200, 'Применить', True)
    d.rounded_rectangle((54, 94, 266, 150), 28, outline=(255, 255, 255, 255), width=3)
    pill(d, 300, 100, 200, 'Отмена')
    d.rounded_rectangle((540, 108, 600, 140), 16, fill=OR); d.ellipse((568, 112, 596, 136), fill=WH)
    note(d, 'Аккуратное кольцо фокуса, когда ходишь по окну клавишей Tab', 260, L)
    return b

R9 = [
 ('Остров и капсулы', ['Плеер в острове|Обложка и кнопки крупнее, время по краям полосы прогресса.',
   'Мягкое свечение|Свечение по музыке дышит в такт, без резких вспышек.',
   'Капсула сети|Скорость плавной линией за минуту вместо скачущих цифр.',
   'Панели мониторинга|У всех графиков одинаковые оси, сетка и толщина линий.',
   'Капсулы выплывают из острова|Капсула плавно выходит из острова и так же возвращается.']),
 ('Док, ярлыки, стол', ['Меню дока|Пункты ровные, с разделителем, «Закрыть» красным.',
   'Значки одной формы|Значки разных программ в доке приведены к одной форме и размеру.',
   'Соседи расходятся|Тащишь значок, соседние плавно расходятся под него.',
   'Папки с превью|В папке ярлыков видны первые четыре значка.',
   'Читаемые подписи ярлыков|Подписи в две строки на мягкой подложке.']),
 ('Инструменты MayBi', ['Буфер обмена карточками|У записи значок типа: текст, ссылка, цвет с образцом.',
   'История загрузок|Значок типа файла, размер, прогресс дугой, готово галочкой.',
   'Курсоры на твоих обоях|Превью курсоров на твоих обоях, а не на сером.',
   'Подсветка рамки|Свет плавно бежит вдоль рамки, а не мигает целиком.',
   'Умные предупреждения|Карточка с цветным значком, коротким советом и одной кнопкой.',
   'Панель записи|Компактная капсула с таймером и «Стоп», область пунктиром.']),
 ('Пуск, MayFinder, MayStage', ['Пуск раскрывается из центра|Плавное раскрытие, поиск сверху крупнее.',
   'Поиск Пуска на стекле|Панель поиска в Пуске на размытых обоях, внизу подсказки клавиш.',
   'Группы окон стопкой|В MayStage окна группы лежат стопкой со смещением.']),
 ('Окно настроек', ['Карточки на коротких страницах|Строки собраны в карточки по смыслу, страница цельная.',
   'Прилипающая шапка|При прокрутке шапка страницы с вкладками сжимается и остаётся сверху.',
   'Строки появляются по очереди|При открытии страницы строки мягко проявляются одна за другой.',
   'Результаты поиска с путём|У найденной строки значок и путь «Группа › Страница».',
   'Капсула «Применить»|Счётчик изменений, «Отмена» и «Применить» плавающей капсулой внизу по центру.',
   'Тонкая прокрутка|Полоса прокрутки тонкая и видна только пока крутишь.',
   'Свой заголовок окна|Без рамки Windows, кнопки окна в стиле MayBi.',
   'Пресеты с миниатюрами|В меню пресетов карточки с картинкой вида.',
   'Одна подсказка|Подсказки везде одинаковые: тёмная капсула через 0,4 секунды.',
   'Окно подтверждения|Свой стиль: значок, понятный текст, опасная кнопка красная.']),
 ('Во всём MayBi', ['Значок в трее|Одноцветный, подстраивается под светлую и тёмную панель задач.',
   'Кольцо фокуса|Аккуратное кольцо акцентного цвета, когда ходишь клавишей Tab.']),
]
ORDER = [1, 2, 3, 4, 26, 5, 6, 27, 28, 16, 7, 8, 9, 10, 11, 12, 13, 14, 15, 'k6', 17, 18, 19, 20, 21, 22, 23, 24, 25, 29, 30]
