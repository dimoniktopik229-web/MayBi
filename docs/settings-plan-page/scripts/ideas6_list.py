import sys
sys.path.insert(0, '/home/user/mock')
from ideas6 import *
from ideas6 import veil

S = {}
def sk(i):
    def deco(f): S[i] = f; return f
    return deco

# ---------- Доработка ----------
@sk(1)
def _():  # hover row highlights preview part
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    put(b, ISL, 300, 90, .55); put(b, DOCK, 300, 300, .55)
    dw, dh = DOCK.size[0] * .55 / 2 + 10, DOCK.size[1] * .55 / 2 + 8
    d.rounded_rectangle((300 - dw, 300 - dh, 300 + dw, 300 + dh), 18, outline=OR, width=4)
    d.rounded_rectangle((540, 120, w - 30, 260), 18, fill=(32, 32, 31, 240))
    row(d, b, 190, 'teal', 'grid', 'Размер значков дока', '48', hl=True, x0=556, x1=w - 46)
    P.cursor(d, w - 140, 200)
    return b

@sk(2)
def _():  # preview on light/dark wallpaper
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    d.rectangle((w / 2, 0, w, h), fill=(232, 228, 220, 255))
    put(b, ISL, w / 4, 120, .5); put(b, ISL, 3 * w / 4, 120, .5)
    for i, t in enumerate(('Тёмные обои', 'Светлые обои')):
        pill(d, 40 + i * 450, 270, 200, t, i == 0)
    return b

@sk(3)
def _():  # default mark on slider
    b, d = panel()
    row(d, b, 80, 'blue', 'sliders', 'Прозрачность острова', '72 %')
    slider(d, 60, w - 60, 170, .72, .85)
    txt(d, (60 + (w - 120) * .85, 206), 'по умолчанию', 17, fill=L, anchor='mm')
    note(d, 'Засечка показывает стандартное значение, двойной клик возвращает к нему', 300)
    return b

@sk(4)
def _():  # jump to next change
    b, d = panel()
    for i, (t, ch) in enumerate((('Ширина острова', True), ('Высота', False), ('Радиус угла', True))):
        row(d, b, 70 + i * 80, 'blue', 'sliders', t, '•' if ch else None, hl=(i == 2))
    d.rounded_rectangle((w / 2 - 230, 300, w / 2 + 230, 350), 25, fill=(20, 20, 20, 255), outline=(255, 255, 255, 50))
    txt(d, (w / 2 - 205, 325), '3 изменения', 19, 'SemiBold')
    pill(d, w / 2 + 40, 303, 170, 'Следующее ↓', True, 17)
    return b

@sk(5)
def _():  # opens on last page/tab
    b, d = panel()
    d.rectangle((0, 0, 260, h), fill=(28, 27, 26, 255))
    for i, (t, hl) in enumerate((('Главная', False), ('Остров', True), ('Док', False), ('Обои', False))):
        if hl: d.rounded_rectangle((12, 30 + i * 60, 248, 78 + i * 60), 14, fill=(58, 46, 38, 255))
        txt(d, (32, 54 + i * 60), t, 20, 'SemiBold' if hl else 'Medium', fill=OR if hl else WH)
    for i, t in enumerate(('Закрытый', 'Открытая', 'Наведение')):
        pill(d, 290 + i * 190, 40, 175, t, i == 2, 17)
    note(d, 'Открылось там, где ты закрыл в прошлый раз', 300)
    return b

@sk(6)
def _():  # animation preview on hover
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for i, t in enumerate(('Пружина', 'Плавно', 'Быстро')):
        x = 60 + i * 280
        d.rounded_rectangle((x, 60, x + 250, 260), 20, fill=(32, 32, 31, 235), outline=OR if i == 0 else (80, 78, 74, 255), width=3 if i == 0 else 2)
        for k in range(3 if i == 0 else 1):
            yy = 120 + k * 22
            d.rounded_rectangle((x + 60 - k * 6, yy, x + 190 + k * 6, yy + 18), 9, fill=(255, 255, 255, 255 - k * 80))
        txt(d, (x + 125, 225), t, 20, 'SemiBold', anchor='mm')
    P.cursor(d, 230, 200)
    note(d, 'Наводишь на вариант — он сразу проигрывается', 320, b=b)
    return b

@sk(7)
def _():  # incompatible values hint
    b, d = panel()
    row(d, b, 90, 'blue', 'sliders', 'Ширина острова', '1900 пкс', hl=True)
    d.rounded_rectangle((40, 140, w - 40, 210), 16, fill=(70, 44, 36, 255))
    txt(d, (64, 175), 'Шире твоего экрана (1366 пкс). Остров обрежется по краям.', 18, fill=(255, 210, 190, 255))
    pill(d, 40, 240, 260, 'Сделать 1300 пкс', True)
    return b

@sk(8)
def _():  # dependency link
    b, d = panel()
    row(d, b, 90, 'amber', 'eye', 'Показывать погоду', 'off')
    d.rounded_rectangle((40, 140, w - 40, 260), 16, fill=(40, 39, 37, 255))
    txt(d, (64, 172), 'Выключено, потому что выключен виджет «Погода»', 18, fill=L)
    pill(d, 64, 200, 280, 'Перейти к виджету →', True, 17)
    return b

# ---------- Улучшения ----------
@sk(9)
def _():  # text size and density
    b, d = panel()
    txt(d, (40, 50), 'Размер текста окна', 22, 'SemiBold')
    for i, (t, s) in enumerate((('Компактно', 16), ('Обычно', 20), ('Крупно', 26))):
        x = 40 + i * 280
        d.rounded_rectangle((x, 90, x + 260, 250), 18, fill=(52, 46, 42, 255) if i == 1 else (40, 39, 37, 255), outline=OR if i == 1 else (70, 68, 64, 255), width=3 if i == 1 else 2)
        txt(d, (x + 20, 130), 'Ширина', s, 'SemiBold'); txt(d, (x + 20, 130 + s + 14), 'острова', s)
        txt(d, (x + 130, 225), t, 18, fill=L, anchor='mm')
    return b

@sk(10)
def _():  # all changes vs default
    b, d = panel()
    txt(d, (40, 44), 'Отличается от стандартного: 7', 22, 'SemiBold')
    for i, (t, a, z) in enumerate((('Ширина острова', '228', '260'), ('Тема', 'Тёмная', 'Стекло'), ('Значки дока', '44', '52'))):
        y = 110 + i * 66
        d.rounded_rectangle((40, y - 26, w - 40, y + 26), 14, fill=(44, 43, 40, 255))
        txt(d, (64, y), t, 19, 'SemiBold'); txt(d, (w - 60, y), f'{a}  →  {z}', 18, fill=OR, anchor='rm')
    note(d, 'Клик по строке открывает её страницу', 340)
    return b

@sk(11)
def _():  # mini animation on icon hover
    b, d = panel()
    row(d, b, 90, 'pink', 'eye', 'Прятать остров у края')
    d.rounded_rectangle((60, 140, 440, 330), 18, fill=(24, 24, 23, 255), outline=OR, width=2)
    d.rectangle((76, 156, 424, 314), fill=(60, 80, 110, 255))
    for k, a in enumerate((255, 140, 60)):
        d.rounded_rectangle((180, 160 - k * 10, 320, 182 - k * 10), 10, fill=(20, 20, 20, a))
    P.cursor(d, 96, 104)
    txt(d, (480, 230), 'Наводишь на значок —', 19, fill=L); txt(d, (480, 262), 'видишь, что делает строка', 19, fill=L)
    return b

@sk(12)
def _():  # full keyboard
    b, d = panel()
    for i, t in enumerate(('Ширина острова', 'Высота', 'Радиус угла')):
        row(d, b, 70 + i * 80, 'blue', 'sliders', t, None, hl=(i == 1))
    for i, k in enumerate(('↑↓', '← →', 'Пробел', 'Tab')):
        x = 40 + i * 210
        d.rounded_rectangle((x, 290, x + 80, 336), 10, fill=(70, 68, 64, 255)); txt(d, (x + 40, 313), k, 17, 'Bold', anchor='mm')
    txt(d, (130, 313), 'строки', 16, fill=G); txt(d, (340, 313), 'значение', 16, fill=G); txt(d, (550, 313), 'вкл/выкл', 16, fill=G); txt(d, (760, 313), 'дальше', 16, fill=G)
    return b

@sk(13)
def _():  # smart search
    b, d = panel()
    d.rounded_rectangle((40, 40, w - 40, 100), 18, fill=(46, 45, 42, 255), outline=OR, width=2)
    tile(b, 56, 50, 40, 'gray', 'search'); txt(d, (112, 70), 'ljr', 22)
    txt(d, (40, 140), 'Ты имел в виду «док»?', 19, fill=L)
    row(d, b, 200, 'teal', 'grid', 'Размер значков дока', None, hl=True)
    row(d, b, 280, 'teal', 'grid', 'Положение дока')
    return b

@sk(14)
def _():  # summary before apply
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((180, 30, w - 180, h - 30), 22, fill=(30, 30, 29, 245))
    txt(d, (210, 70), 'Применить 3 изменения?', 22, 'Bold')
    for i, t in enumerate(('Ширина острова 228 → 260', 'Тема: Стекло', 'Док слева')):
        txt(d, (220, 120 + i * 38), '•  ' + t, 18, fill=L)
    pill(d, 210, 260, 200, 'Применить', True); pill(d, 430, 260, 220, 'Посмотреть ещё')
    return b

@sk(15)
def _():  # page help
    b, d = panel()
    txt(d, (40, 50), 'Положение и размер', 26, 'Bold')
    tile(b, 330, 30, 40, 'green', 'help')
    d.rounded_rectangle((40, 100, w - 40, 260), 18, fill=(40, 50, 42, 255))
    for i, t in enumerate(('Здесь меняется сам остров: ширина, высота и углы.', 'Наведение — как он раскрывается под мышью.', 'Всё видно на превью сверху сразу.')):
        txt(d, (64, 140 + i * 38), t, 18, fill=L)
    return b

@sk(16)
def _():  # reorder menu
    b, d = panel()
    d.rectangle((0, 0, 360, h), fill=(28, 27, 26, 255))
    for i, (t, hue, g) in enumerate((('Остров', 'blue', 'sliders'), ('Обои', 'purple', 'brush'), ('Док', 'teal', 'grid'), ('Питомец', 'pink', 'star'))):
        y = 60 + i * 70 + (14 if i == 1 else 0)
        if i == 1:
            d.rounded_rectangle((20, y - 30, 340, y + 30), 14, fill=(58, 46, 38, 255), outline=OR, width=2)
        tile(b, 32, y - 20, 40, hue, g); txt(d, (86, y), t, 20, 'SemiBold'); txt(d, (320, y), '⋮⋮', 20, fill=G, anchor='rm')
    txt(d, (400, 170), 'Перетащи группу', 20, fill=L); txt(d, (400, 202), 'выше или ниже', 20, fill=L)
    return b

# ---------- Красота ----------
@sk(17)
def _():  # header gradient from wallpaper
    b, d = panel()
    sk_ = sky(w, 150).filter(ImageFilter.GaussianBlur(30)); b.paste(sk_, (0, 0))
    d = ImageDraw.Draw(b, 'RGBA'); d.rectangle((0, 110, w, 150), fill=(34, 33, 31, 120))
    txt(d, (40, 70), 'Положение и размер', 28, 'Bold')
    for i in range(3): row(d, b, 200 + i * 64, 'blue', 'sliders', ('Ширина', 'Высота', 'Радиус')[i])
    return b

@sk(18)
def _():  # animated menu icons
    b, d = panel()
    for i, (hue, g) in enumerate((('blue', 'sliders'), ('purple', 'brush'), ('amber', 'bell'))):
        x = 80 + i * 270
        for k, a in enumerate((60, 140, 255)):
            t = Image.new('RGBA', (80, 80)); tile(t, 0, 0, 80, hue, g); t.putalpha(t.getchannel('A').point(lambda v: v * a // 255))
            b.alpha_composite(t, (x + k * 22, 90 - k * 12))
    note(d, 'При наведении рисунок в плитке чуть оживает: ползунок едет, кисть мажет, колокол качается', 260, L)
    return b

@sk(19)
def _():  # smooth page transition
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for k, a in enumerate((60, 130, 240)):
        x = 100 + k * 120
        veil(b, (x, 50 + k * 10, x + 420, 290 - k * 10), (32, 32, 31), a, 20)
    put(b, ISL, 520, 130, .4)
    note(d, 'Превью перетекает в новую страницу, а не мигает', 335, b=b)
    return b

@sk(20)
def _():  # soft UI sounds
    b, d = panel()
    row(d, b, 80, 'amber', 'sound', 'Звуки окна настроек', 'toggle')
    for i in range(40):
        hh = abs(math.sin(i * .5)) * 50 + 6
        d.rounded_rectangle((60 + i * 20, 200 - hh, 70 + i * 20, 200 + hh), 5, fill=OR if i < 18 else (90, 88, 84, 255))
    note(d, 'Тихий щелчок переключателя и мягкий звук «Применить». По умолчанию выключено', 320)
    return b

@sk(21)
def _():  # colored slider tracks
    b, d = panel()
    txt(d, (40, 50), 'Цвет свечения', 20, 'SemiBold')
    for i in range(w - 120):
        c = Image.new('HSV', (1, 1), (int(i / (w - 120) * 255), 200, 255)).convert('RGB').getpixel((0, 0))
        d.line((60 + i, 90, 60 + i, 110), fill=c + (255,))
    d.ellipse((60 + (w - 120) * .55 - 15, 85, 60 + (w - 120) * .55 + 15, 115), fill=WH, outline=(0, 0, 0, 120), width=2)
    txt(d, (40, 170), 'Прозрачность', 20, 'SemiBold')
    for i in range(w - 120):
        a = int(255 * i / (w - 120)); d.line((60 + i, 210, 60 + i, 230), fill=(242, 160, 124, a))
    note(d, 'Дорожка ползунка сама показывает, что получится', 320)
    return b

@sk(22)
def _():  # Iskra in header reacts
    b = studio(w, h); d = ImageDraw.Draw(b, 'RGBA')
    put(b, PET, 200, 180, .8)
    d.rounded_rectangle((320, 120, 640, 180), 30, fill=OR); txt(d, (480, 150), 'Применить', 22, 'Bold', fill=INK, anchor='mm')
    txt(d, (320, 230), 'Искра в углу окна кивает,', 19, fill=L); txt(d, (320, 262), 'когда ты применяешь изменения', 19, fill=L)
    for k in range(3): d.arc((120 - k * 18, 60 - k * 18, 280 + k * 18, 300 + k * 18), 200, 250, fill=(242, 160, 124, 200 - k * 60), width=3)
    return b

@sk(23)
def _():  # shimmer skeletons
    b, d = panel()
    for i in range(3):
        y = 60 + i * 90
        for x in range(40, w - 40, 4):
            k = (x - 40) / (w - 80); a = .12 + .22 * max(0, 1 - abs(k - .5 - i * .1) * 5)
            c = tuple(int(34 + (255 - 34) * a) for _ in range(3)) + (255,)
            d.rectangle((x, y - 20, x + 4, y + 20), fill=c)
    note(d, 'Пока страница грузится — мягкий перелив вместо серых коробок', 330)
    return b

@sk(24)
def _():  # "your desktop today" card
    b, d = panel()
    card = sky(420, 250); put(card, ISL, 210, 40, .45); put(card, DOCK, 210, 215, .5)
    card.putalpha(Image.new('L', card.size, 255)); b.alpha_composite(card, (40, 60))
    d.rounded_rectangle((40, 60, 460, 310), 18, outline=(255, 255, 255, 90), width=3)
    txt(d, (500, 110), 'Твой стол сегодня', 24, 'Bold'); txt(d, (500, 150), 'тема Стекло, обои Туман', 18, fill=L)
    pill(d, 500, 200, 250, 'Изменить вид')
    return b

# ---------- Удобство ----------
@sk(25)
def _():  # tray recent pages
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    d.rectangle((0, h - 40, w, h), fill=(20, 20, 20, 230))
    d.rounded_rectangle((w - 360, 60, w - 40, h - 52), 16, fill=(32, 32, 31, 245))
    txt(d, (w - 340, 90), 'Недавние страницы', 17, fill=G)
    for i, t in enumerate(('Остров › Положение', 'Обои', 'Док › Значки', 'Питомец')):
        txt(d, (w - 340, 130 + i * 40), t, 19, 'SemiBold')
    tile(b, w - 96, h - 36, 32, 'orange', 'star')
    return b

@sk(26)
def _():  # global hotkey open settings
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for i, k in enumerate(('Ctrl', 'Alt', 'S')):
        x = 200 + i * 170
        d.rounded_rectangle((x, 100, x + 140, 180), 16, fill=(30, 30, 30, 235)); txt(d, (x + 70, 140), k, 28, 'Bold', anchor='mm')
    d.rounded_rectangle((200, 220, 680, 280), 20, fill=(30, 30, 30, 235), outline=OR, width=2)
    txt(d, (230, 250), 'Найти настройку…', 20, fill=L)
    return b

@sk(27)
def _():  # alt+click element opens its settings
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    put(b, DOCK, 280, 300, .6)
    d.rounded_rectangle((280 - 150, 300 - 40, 280 + 150, 300 + 40), 20, outline=OR, width=4)
    d.rounded_rectangle((60, 60, 260, 110), 12, fill=(30, 30, 30, 235)); txt(d, (160, 85), 'Alt + клик', 20, 'Bold', anchor='mm')
    P.cursor(d, 300, 300)
    d.rounded_rectangle((540, 60, w - 40, 250), 18, fill=(32, 32, 31, 245))
    txt(d, (566, 100), 'Док', 22, 'Bold'); txt(d, (566, 140), 'открылись его настройки', 18, fill=L)
    return b

@sk(28)
def _():  # try for 10 minutes
    b, d = panel()
    row(d, b, 80, 'purple', 'brush', 'Тема', 'Стекло', hl=True)
    d.rounded_rectangle((40, 140, w - 40, 260), 18, fill=(40, 39, 37, 255))
    txt(d, (64, 175), 'Попробовать на 10 минут', 20, 'SemiBold')
    txt(d, (64, 210), 'потом само вернётся как было, если не оставишь', 17, fill=L)
    pill(d, w - 260, 170, 200, 'Попробовать', True)
    return b

@sk(29)
def _():  # unsaved on close
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((170, 50, w - 170, h - 50), 22, fill=(30, 30, 29, 245))
    txt(d, (200, 95), 'Есть 2 неприменённых изменения', 21, 'Bold')
    txt(d, (200, 135), 'Ширина острова, тема', 18, fill=L)
    pill(d, 200, 200, 160, 'Применить', True); pill(d, 375, 200, 160, 'Отбросить'); pill(d, 550, 200, 150, 'Вернуться')
    return b

@sk(30)
def _():  # per monitor
    b, d = panel()
    for i, (t, on) in enumerate((('Монитор 1', True), ('Монитор 2', False))):
        x = 60 + i * 300
        d.rounded_rectangle((x, 60, x + 260, 210), 14, fill=(52, 46, 42, 255) if on else (40, 39, 37, 255), outline=OR if on else (70, 68, 64, 255), width=3 if on else 2)
        txt(d, (x + 130, 240), t, 19, 'SemiBold', anchor='mm')
        if on: d.rounded_rectangle((x + 90, 76, x + 170, 92), 8, fill=WH)
    txt(d, (680, 120), 'Свой остров', 19, fill=L); txt(d, (680, 150), 'на каждом', 19, fill=L); txt(d, (680, 180), 'мониторе', 19, fill=L)
    return b

@sk(31)
def _():  # all shortcuts page
    b, d = panel()
    txt(d, (40, 44), 'Все сочетания MayBi', 22, 'Bold')
    for i, (t, k, bad) in enumerate((('Открыть настройки', 'Ctrl Alt S', False), ('Фокус', 'Ctrl Alt F', False), ('Показать док', 'Win D', True))):
        y = 110 + i * 66
        d.rounded_rectangle((40, y - 26, w - 40, y + 26), 14, fill=(70, 40, 36, 255) if bad else (44, 43, 40, 255))
        txt(d, (64, y), t, 19, 'SemiBold'); txt(d, (w - 60, y), k + ('  · занято Windows' if bad else ''), 17, fill=(255, 150, 130, 255) if bad else OR, anchor='rm')
    return b

@sk(32)
def _():  # pin settings window on top
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    win(d, (60, 60, 460, 320))
    d.rounded_rectangle((500, 40, w - 60, 340), 18, fill=(32, 32, 31, 245), outline=OR, width=3)
    tile(b, w - 120, 56, 44, 'orange', 'pin')
    txt(d, (526, 110), 'Настройки поверх окон', 20, 'SemiBold'); txt(d, (526, 146), 'видишь игру или браузер', 17, fill=L); txt(d, (526, 172), 'и сразу правишь', 17, fill=L)
    return b

# ---------- Функции ----------
@sk(33)
def _():  # diagnostics
    b, d = panel()
    row(d, b, 80, 'red', 'help', 'Что-то не так?')
    for i, t in enumerate(('Проверил 6 частей MayBi', 'Остров перезапускался 2 раза', 'Собрал отчёт: где файл')):
        txt(d, (64, 160 + i * 40), ('✓  ' if i < 2 else '•  ') + t, 18, fill=L)
    pill(d, w - 290, 280, 230, 'Открыть отчёт', True)
    return b

@sk(34)
def _():  # May Ai helper
    b, d = panel()
    d.rounded_rectangle((40, 40, w - 40, 110), 20, fill=(46, 45, 42, 255), outline=OR, width=2)
    tile(b, 56, 53, 44, 'pink', 'ai'); txt(d, (116, 75), 'сделай остров поменьше и пониже', 20)
    for i, t in enumerate(('Ширина 260 → 220', 'Отступ сверху 8 → 14')):
        row(d, b, 170 + i * 70, 'blue', 'sliders', t, '•', hl=True)
    note(d, 'Это черновик: «Применить» или «Отменить» как обычно', 340)
    return b

@sk(35)
def _():  # accessibility
    b, d = panel()
    txt(d, (40, 44), 'Доступность', 22, 'Bold')
    for i, (t, r) in enumerate((('Крупнее текст в острове и доке', 'toggle'), ('Высокая контрастность MayBi', 'off'), ('Меньше движения', 'toggle'))):
        row(d, b, 110 + i * 76, 'green', 'eye', t, r)
    return b

# ---------- Из других приложений ----------
@sk(36)
def _():  # Rainmeter layers
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    win(d, (300, 70, 640, 300))
    d.rounded_rectangle((100, 120, 320, 220), 16, fill=(30, 30, 30, 220)); txt(d, (210, 170), '14:30', 30, 'Bold', anchor='mm')
    for i, t in enumerate(('Поверх окон', 'Как обычно', 'На столе')):
        pill(d, 40 + i * 230, 320, 210, t, i == 2, 17)
    return b

@sk(37)
def _():  # Wallpaper Engine properties
    b, d = panel()
    card = sky(360, 220); card.putalpha(Image.new('L', card.size, 255)); b.alpha_composite(card, (40, 50))
    txt(d, (440, 60), 'Свойства обоев «Туман»', 20, 'Bold')
    for i, (t, f) in enumerate((('Скорость облаков', .4), ('Яркость', .7), ('Дождь', .2))):
        txt(d, (440, 110 + i * 70), t, 17, fill=L); slider(d, 440, w - 60, 140 + i * 70, f)
    return b

@sk(38)
def _():  # Lively web wallpaper
    b, d = panel()
    d.rounded_rectangle((40, 50, w - 40, 110), 18, fill=(46, 45, 42, 255))
    txt(d, (64, 80), 'https://…  или видео-ссылка', 20, fill=L)
    card = sky(400, 180); card.putalpha(Image.new('L', card.size, 255)); b.alpha_composite(card, (40, 140))
    for k in range(6): d.line((80 + k * 60, 160, 60 + k * 60, 300), fill=(255, 255, 255, 120), width=2)
    txt(d, (480, 200), 'Страница или видео', 20, 'SemiBold'); txt(d, (480, 236), 'как живые обои', 20, 'SemiBold')
    return b

@sk(39)
def _():  # Fences
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for gi, (x, t) in enumerate(((60, 'Работа'), (480, 'Игры'))):
        d.rounded_rectangle((x, 50, x + 360, 270), 18, fill=(20, 20, 20, 150))
        txt(d, (x + 20, 76), t, 19, 'SemiBold')
        for k in range(6):
            tile(b, x + 24 + (k % 3) * 110, 110 + (k // 3) * 80, 52, list(HUES)[(k + gi * 3) % 9], ['folder', 'grid', 'play', 'brush', 'cup', 'star'][k])
    note(d, 'Ярлыки по группам, двойной клик по столу прячет всё', 330, b=b)
    return b

@sk(40)
def _():  # FancyZones
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    zones = [(30, 30, 430, 350), (450, 30, w - 30, 185), (450, 200, w - 30, 350)]
    for i, z in enumerate(zones):
        veil(b, z, (242, 160, 124) if i == 1 else (255, 255, 255), 110 if i == 1 else 45)
        d = ImageDraw.Draw(b, 'RGBA'); d.rounded_rectangle(z, 16, outline=OR if i == 1 else (255, 255, 255, 255), width=3)
    win(d, (520, 60, 820, 170))
    note(d, 'Держи Shift и тащи окно в зону', 70, b=b)
    return b

@sk(41)
def _():  # Peek
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    put(b, DOCK, 230, 310, .5)
    d.rounded_rectangle((420, 40, w - 40, 300), 18, fill=(250, 250, 250, 245))
    txt(d, (446, 80), 'отчёт.pdf', 20, 'Bold', fill=(30, 30, 30, 255))
    for i in range(4): d.rounded_rectangle((446, 120 + i * 34, w - 80 - i * 40, 136 + i * 34), 8, fill=(200, 200, 200, 255))
    d.rounded_rectangle((60, 60, 300, 110), 12, fill=(30, 30, 30, 235)); txt(d, (180, 85), 'Пробел — посмотреть', 18, 'Bold', anchor='mm')
    return b

@sk(42)
def _():  # Awake
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    put(b, ISL, w / 2, 70, .7)
    tile(b, w / 2 + 120, 50, 40, 'amber', 'cup')
    d.rounded_rectangle((w / 2 - 210, 150, w / 2 + 210, 260), 20, fill=(30, 30, 30, 235))
    txt(d, (w / 2, 185), 'Не засыпать', 22, 'Bold', anchor='mm'); txt(d, (w / 2, 225), '1 час · 3 часа · пока не выключу', 17, fill=L, anchor='mm')
    return b

@sk(43)
def _():  # Tahoe control center
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((200, 30, w - 200, h - 30), 26, fill=(30, 30, 30, 225))
    tiles = [(230, 60, 440, 150, 'blue', 'wave'), (460, 60, 560, 150, 'amber', 'moon'), (580, 60, 670, 150, 'green', 'cup'), (230, 170, 360, 320, 'purple', 'sound'), (380, 170, 670, 240, 'pink', 'play'), (380, 255, 670, 320, 'teal', 'bolt')]
    for (x0, y0, x1, y1, hue, g) in tiles:
        d.rounded_rectangle((x0, y0, x1, y1), 18, fill=(60, 60, 62, 255)); tile(b, x0 + 14, y0 + 14, 40, hue, g)
    txt(d, (40, 60), 'Свои плитки', 18, fill=WH); txt(d, (40, 86), 'разного размера', 18, fill=WH)
    return b

@sk(44)
def _():  # hot corners
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for (cx, cy, t) in ((0, 0, 'Все окна'), (w, 0, 'Фокус'), (0, h, 'Стол'), (w, h, 'Заметка')):
        d.ellipse((cx - 70, cy - 70, cx + 70, cy + 70), fill=OR)
        tx = 90 if cx == 0 else w - 90; ty = 40 if cy == 0 else h - 40
        tw = len(t) * 11 + 30
        veil(b, (tx - (0 if cx == 0 else tw) - 10, ty - 20, tx + (tw if cx == 0 else 0) + 10, ty + 20), (18, 18, 18), 210, 20)
        d = ImageDraw.Draw(b, 'RGBA'); txt(d, (tx, ty), t, 19, 'SemiBold', fill=WH, anchor='lm' if cx == 0 else 'rm')
    P.cursor(d, w - 40, 30)
    note(d, 'Увёл мышь в угол — сработало действие', h / 2, b=b)
    return b

@sk(45)
def _():  # folder colors
    b, d = panel()
    for i, (hue, t) in enumerate((('blue', 'Работа'), ('green', 'Фото'), ('pink', 'Игры'), ('amber', 'Музыка'))):
        x = 60 + i * 205
        tile(b, x + 30, 70, 110, hue, 'folder'); txt(d, (x + 85, 220), t, 19, 'SemiBold', anchor='mm')
    note(d, 'Цвет и значок у папки в доке и на столе', 310)
    return b

@sk(46)
def _():  # hotkey on any setting
    b, d = panel()
    row(d, b, 80, 'purple', 'moon', 'Тёмная тема острова', 'toggle')
    d.rounded_rectangle((40, 140, w - 40, 260), 18, fill=(40, 39, 37, 255))
    txt(d, (64, 175), 'Сочетание на эту строку', 19, 'SemiBold')
    for i, k in enumerate(('Ctrl', 'Alt', 'T')):
        d.rounded_rectangle((64 + i * 110, 200, 160 + i * 110, 244), 10, fill=(70, 68, 64, 255)); txt(d, (112 + i * 110, 222), k, 18, 'Bold', anchor='mm')
    txt(d, (420, 222), 'переключает без окна настроек', 17, fill=L)
    return b

@sk(47)
def _():  # tinted dock icons
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for r, tint in enumerate((False, True)):
        d.rounded_rectangle((120, 60 + r * 150, w - 120, 170 + r * 150), 30, fill=(30, 30, 30, 200))
        for k in range(7):
            hue = 'orange' if tint else list(HUES)[k]
            tile(b, 150 + k * 90, 75 + r * 150, 76, hue, ['folder', 'grid', 'play', 'brush', 'cup', 'star', 'bell'][k])
    veil(b, (12, 96, 112, 134), (18, 18, 18), 210, 18); veil(b, (12, 246, 112, 284), (18, 18, 18), 210, 18)
    d = ImageDraw.Draw(b, 'RGBA'); txt(d, (62, 115), 'Как есть', 16, fill=WH, anchor='mm'); txt(d, (62, 265), 'В акцент', 16, fill=WH, anchor='mm')
    return b

@sk(48)
def _():  # TranslucentTB
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for i, (t, a) in enumerate((('Обычно', 30), ('Окно развёрнуто', 235), ('Открыт Пуск', 130))):
        y = 50 + i * 95
        veil(b, (280, y, w - 40, y + 50), (20, 20, 20), a, 10)
        veil(b, (30, y + 5, 260, y + 45), (18, 18, 18), 210, 20)
        d = ImageDraw.Draw(b, 'RGBA'); txt(d, (48, y + 25), t, 19, 'SemiBold', fill=WH)
    note(d, 'Панель задач прозрачная, плотная или размытая — по ситуации', 345, b=b)
    return b

@sk(49)
def _():  # Arc spaces / per virtual desktop
    b, d = panel()
    for i, (t, hue) in enumerate((('Работа', 'blue'), ('Игры', 'red'), ('Учёба', 'green'))):
        x = 40 + i * 280
        c = HUES[hue]
        d.rounded_rectangle((x, 60, x + 260, 230), 18, fill=c + (255,))
        d.rounded_rectangle((x + 80, 76, x + 180, 92), 8, fill=WH)
        txt(d, (x + 130, 260), t, 19, 'SemiBold', anchor='mm')
    note(d, 'Свои обои и акцент на каждом рабочем столе Windows', 330)
    return b

@sk(50)
def _():  # Raycast-style aliases
    b, d = panel()
    d.rounded_rectangle((40, 40, w - 40, 100), 18, fill=(46, 45, 42, 255), outline=OR, width=2)
    tile(b, 56, 50, 40, 'gray', 'search'); txt(d, (112, 70), 'тт', 22)
    row(d, b, 160, 'purple', 'moon', 'Тёмная тема острова', 'тт', hl=True)
    note(d, 'Своё короткое слово на любую настройку в поиске', 300)
    return b
