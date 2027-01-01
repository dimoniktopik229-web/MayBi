import sys
sys.path.insert(0, '/home/user/mock')
from PIL import Image, ImageDraw, ImageFilter
from gfx import C, TEXT, TEXT2, MUTED, acc, acc_ink, mix, rounded_mask, cover, WALL, vgrad
import previews as P
from p_pet_vars import pet_cut, icon, ACC
from rbadge import badge

CW, SKH = 450, 190  # card width, sketch height (logical)


def studio(w, h):
    b = vgrad(w, h, (44, 42, 48), (22, 21, 24)).convert('RGBA')
    g = Image.new('RGBA', (w, h), (0, 0, 0, 0)); d = ImageDraw.Draw(g)
    d.ellipse((w * .2, h * .15, w * .8, h * 1.1), fill=(242, 160, 124, 60))
    b.alpha_composite(g.filter(ImageFilter.GaussianBlur(w * .06)))
    return b


def sky(w, h):
    return cover(WALL, w, h, .42, .6).convert('RGBA')


def put(base, im, cx, cy, scale=1.0):
    im = im.resize((max(1, int(im.width * scale)), max(1, int(im.height * scale))), Image.LANCZOS)
    base.alpha_composite(im, (int(cx - im.width / 2), int(cy - im.height / 2)))


def dock():
    return P.dark_cut('StartPet.jpg', (296, 100, 616, 152), thr=110, close=31)


def font(w, s):
    return P.font(w, s)


def txt(d, xy, s, size=22, w='Medium', fill=(240, 240, 240, 255), anchor='lm'):
    d.text(xy, s, font=font(w, size), fill=fill, anchor=anchor)


ISL = P.island()
PET = pet_cut(2)
DOCK = dock()


def s_color():  # П7
    w, h = CW * 2, SKH * 2
    b = studio(w, h)
    cols = [(60, 60, 66), (230, 120, 90), (110, 170, 230), (150, 120, 220), (120, 200, 150)]
    for i, col in enumerate(cols):
        p = PET.copy()
        tint = Image.new('RGBA', p.size, col + (0,))
        a = p.getchannel('A')
        body = p.convert('RGB')
        body = Image.blend(body, Image.new('RGB', p.size, col), .35 if i else 0)
        body = body.convert('RGBA'); body.putalpha(a)
        put(b, body, 110 + i * 170, 190, .9 if i else 1.05)
    d = ImageDraw.Draw(b, 'RGBA')
    for i, col in enumerate(cols):
        d.ellipse((90 + i * 170, 310, 130 + i * 170, 350), fill=col + (255,), outline=(242, 160, 124, 255) if i == 1 else (255, 255, 255, 60), width=4 if i == 1 else 2)
    return b


def s_walk():  # П8
    w, h = CW * 2, SKH * 2
    b = sky(w, h)
    put(b, ISL, w / 2, 50, .8)
    put(b, DOCK, w / 2, 320, 1.0)
    put(b, PET, w / 2 + 40, 225, .55)
    d = ImageDraw.Draw(b, 'RGBA')
    for i in range(6):
        d.ellipse((w / 2 + 60 - i * 4, 110 + i * 18, w / 2 + 66 - i * 4, 116 + i * 18), fill=(255, 255, 255, 200))
    txt(d, (w / 2 + 120, 200), 'иногда спускается в док', 22, fill=(30, 30, 34, 255))
    return b


def s_eyes():  # П9
    w, h = CW * 2, SKH * 2
    b = studio(w, h)
    labels = [('Всё спокойно', (255, 196, 90)), ('Новое уведомление', (110, 190, 255)), ('Заряд 15 %', (255, 110, 90))]
    for i, (lab, col) in enumerate(labels):
        p = PET.copy(); px = p.load()
        for yy in range(p.height):
            for xx in range(p.width):
                r, g, bb, a = px[xx, yy]
                if a and r > 110 and g > 60 and r > g > bb and r - bb > 50 and yy > p.height * .45:
                    px[xx, yy] = col + (255,)
        put(b, p, 150 + i * 300, 170, 1.0)
        d = ImageDraw.Draw(b, 'RGBA')
        txt(d, (150 + i * 300, 320), lab, 21, 'SemiBold', anchor='mm')
    return b


def s_map():  # Д1
    w, h = CW * 2, SKH * 2
    b = sky(w, h)
    put(b, ISL, w / 2, 46, .8)
    put(b, DOCK, w / 2, 322, .95)
    d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((w / 2 - 320, 10, w / 2 + 320, 96), 30, outline=(242, 160, 124, 255), width=4)
    P.chip(d, w / 2 + 80, 110, 'Остров → настройки', size=20)
    d.rounded_rectangle((20, 140, 140, 260), 18, fill=(30, 30, 30, 220), outline=(255, 255, 255, 80), width=2)
    txt(d, (80, 200), 'Виджет', 20, anchor='mm')
    P.cursor(d, w / 2 + 40, 60)
    return b


def s_accent():  # Д2
    w, h = CW * 2, SKH * 2
    b = sky(w, h)
    d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((40, 250, w - 40, 350), 26, fill=(24, 24, 26, 230))
    txt(d, (70, 300), 'Цвета с твоих обоев', 22, 'SemiBold')
    for i, col in enumerate([(120, 150, 175), (210, 200, 190), (70, 90, 110), (242, 160, 124)]):
        d.ellipse((420 + i * 100, 270, 480 + i * 100, 330), fill=col + (255,), outline=(255, 255, 255, 255) if i == 0 else (255, 255, 255, 60), width=4 if i == 0 else 2)
    P.cursor(d, 300, 120)
    d.ellipse((290, 108, 330, 148), outline=(255, 255, 255, 230), width=3)
    return b


def s_motion():  # Д3
    w, h = CW * 2, SKH * 2
    b = Image.new('RGBA', (w, h), (34, 33, 31, 255))
    d = ImageDraw.Draw(b, 'RGBA')
    for i, on in enumerate([False, True]):
        y = 90 + i * 150
        d.rounded_rectangle((60, y - 40, w - 60, y + 40), 20, fill=(40, 39, 37, 255))
        txt(d, (100, y), 'Переключатель' if i == 0 else 'Вкладка скользит', 22, 'SemiBold')
        if i == 0:
            for k, a in enumerate((60, 120, 255)):
                x = w - 220 + k * 22
                d.rounded_rectangle((x, y - 20, x + 80, y + 20), 20, fill=(242, 160, 124, a))
            d.ellipse((w - 96, y - 16, w - 64, y + 16), fill=(255, 255, 255, 255))
        else:
            for k, lab in enumerate(('Внешний вид', 'Поведение')):
                txt(d, (w - 420 + k * 180, y - 6), lab, 20, 'SemiBold' if k else 'Medium', fill=(240, 240, 240, 255) if k else (150, 146, 140, 255))
            for k, a in enumerate((50, 110, 255)):
                d.rounded_rectangle((w - 420 + k * 60, y + 18, w - 300 + k * 60, y + 22), 2, fill=(242, 160, 124, a))
    return b


def s_compact():  # Д4
    w, h = CW * 2, SKH * 2
    b = sky(w, h)
    d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((w - 400, 20, w - 30, h - 20), 22, fill=(32, 32, 31, 245), outline=(255, 255, 255, 50), width=2)
    for i in range(7):
        bb = badge(['Dock icon size', 'Always tucked', 'Cinema mode', 'Clock position', 'Content scale', 'Row density', 'Dock icon color'][i], 44)
        b.alpha_composite(bb, (w - 384, 40 + i * 46))
    for i in range(5):
        d.rounded_rectangle((w - 320, 50 + i * 60, w - 60 - (i % 3) * 40, 70 + i * 60), 8, fill=(255, 255, 255, 40))
        d.rounded_rectangle((w - 120, 48 + i * 60, w - 70, 72 + i * 60), 12, fill=(242, 160, 124, 255) if i % 2 == 0 else (80, 78, 74, 255))
    txt(d, (40, 290), 'Узкое окно сбоку,', 24, 'SemiBold', fill=(255, 255, 255, 255))
    txt(d, (40, 326), 'рабочий стол виден', 24, 'SemiBold', fill=(255, 255, 255, 255))
    return b


def s_palette():  # Ф1
    w, h = CW * 2, SKH * 2
    b = Image.new('RGBA', (w, h), (26, 26, 25, 255))
    d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((40, 76, w - 40, h - 10), 24, fill=(36, 36, 35, 255), outline=(255, 255, 255, 40), width=2)
    d.rounded_rectangle((60, 90, w - 60, 136), 14, fill=(46, 45, 43, 255))
    txt(d, (84, 113), 'остров шире', 22, fill=(240, 240, 240, 255))
    rows = [('Сделать остров шире на 20 пкс', 'действие'), ('Ширина закрытого острова', 'Положение и размер'), ('Готовый размер: Широкий', 'действие')]
    for i, (a, bb) in enumerate(rows):
        y = 150 + i * 70
        if i == 0:
            d.rounded_rectangle((60, y - 4, w - 60, y + 52), 12, fill=(70, 52, 44, 255))
        txt(d, (84, y + 16), a, 21, 'SemiBold')
        txt(d, (84, y + 40), bb, 17, fill=(170, 166, 160, 255))
        txt(d, (w - 84, y + 24), 'Enter' if i == 0 else '', 17, fill=(242, 160, 124, 255), anchor='rm')
    return b


def s_snap():  # Ф2
    w, h = CW * 2, SKH * 2
    b = Image.new('RGBA', (w, h), (30, 30, 29, 255))
    d = ImageDraw.Draw(b, 'RGBA')
    d.line((80, 190, w - 80, 190), fill=(90, 88, 84, 255), width=4)
    pts = [('Пн', 'тёмная тема'), ('Ср', 'док слева'), ('Вчера', 'остров шире'), ('Сейчас', '')]
    for i, (a, bb) in enumerate(pts):
        x = 80 + i * (w - 160) / 3
        d.ellipse((x - 14, 176, x + 14, 204), fill=(242, 160, 124, 255) if i == 2 else (140, 136, 130, 255))
        txt(d, (x, 140), a, 21, 'SemiBold', anchor='mm')
        txt(d, (x, 240), bb, 18, fill=(170, 166, 160, 255), anchor='mm')
    d.rounded_rectangle((w / 2 + 40, 290, w / 2 + 360, 340), 25, fill=(242, 160, 124, 255))
    txt(d, (w / 2 + 200, 315), 'Вернуть как было вчера', 19, 'SemiBold', fill=(40, 26, 20, 255), anchor='mm')
    return b


def s_why():  # Ф3
    w, h = CW * 2, SKH * 2
    b = Image.new('RGBA', (w, h), (34, 33, 31, 255))
    d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((40, 50, w - 40, 140), 18, fill=(40, 39, 37, 255))
    b.alpha_composite(badge('Cinema mode', 56), (64, 67))
    txt(d, (140, 82), 'Режим кино', 23, 'SemiBold')
    txt(d, (140, 112), 'не включился вчера в 21:40', 18, fill=(170, 166, 160, 255))
    d.rounded_rectangle((w - 240, 75, w - 70, 115), 20, fill=(52, 50, 47, 255))
    txt(d, (w - 155, 95), 'Почему?', 19, 'SemiBold', anchor='mm')
    d.rounded_rectangle((40, 170, w - 40, 330), 18, fill=(58, 44, 36, 255), outline=(242, 160, 124, 255), width=2)
    txt(d, (70, 210), 'Окно браузера было не на весь экран', 21, 'SemiBold', fill=(255, 210, 180, 255))
    txt(d, (70, 250), 'Нажми F11 в браузере или включи', 19, fill=(220, 214, 206, 255))
    txt(d, (70, 280), '«Скрывать над развёрнутыми окнами».', 19, fill=(220, 214, 206, 255))
    return b


def s_simple():  # Ф4
    w, h = CW * 2, SKH * 2
    b = Image.new('RGBA', (w, h), (34, 33, 31, 255))
    d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((w / 2 - 230, 40, w / 2 + 230, 96), 28, fill=(46, 45, 42, 255))
    d.rounded_rectangle((w / 2 - 224, 46, w / 2, 90), 22, fill=(242, 160, 124, 255))
    txt(d, (w / 2 - 112, 68), 'Простые', 20, 'SemiBold', fill=(40, 26, 20, 255), anchor='mm')
    txt(d, (w / 2 + 112, 68), 'Все настройки', 20, 'SemiBold', anchor='mm')
    for i in range(3):
        y = 140 + i * 66
        d.rounded_rectangle((70, y, w - 70, y + 52), 14, fill=(40, 39, 37, 255))
        d.rounded_rectangle((90, y + 14, 330 - i * 40, y + 36), 8, fill=(255, 255, 255, 60))
        d.rounded_rectangle((w - 150, y + 14, w - 96, y + 38), 12, fill=(242, 160, 124, 255))
    txt(d, (w / 2, 350), 'ещё 34 редких настройки спрятаны', 18, fill=(150, 146, 140, 255), anchor='mm')
    return b


def s_schedule():  # Ф5
    w, h = CW * 2, SKH * 2
    b = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    left = cover(WALL, w // 2, h, .4, .6).convert('RGBA')
    right = cover(WALL, w // 2, h, .4, .6).convert('RGBA')
    night = Image.new('RGBA', right.size, (10, 14, 40, 150))
    right.alpha_composite(night)
    b.alpha_composite(left, (0, 0)); b.alpha_composite(right, (w // 2, 0))
    put(b, ISL, w / 4, 44, .55); put(b, ISL, w * 3 / 4, 44, .55)
    d = ImageDraw.Draw(b, 'RGBA')
    P.chip(d, 30, 300, 'Утро 8:00 · светлая', size=20)
    P.chip(d, w // 2 + 30, 300, 'Вечер 20:00 · тёмная', size=20)
    return b


def s_detach():  # Ф6
    w, h = CW * 2, SKH * 2
    b = sky(w, h)
    put(b, ISL, w / 2, 46, .8)
    d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((40, 150, 420, 360), 20, fill=(32, 32, 31, 245), outline=(255, 255, 255, 60), width=2)
    txt(d, (64, 180), 'Настройки', 20, 'SemiBold')
    for i in range(4):
        d.rounded_rectangle((64, 210 + i * 34, 300 - i * 20, 226 + i * 34), 8, fill=(255, 255, 255, 50))
    d.line((420, 200, w / 2 - 40, 80), fill=(242, 160, 124, 255), width=3)
    P.chip(d, 470, 150, 'Изменения сразу на настоящем экране', size=19)
    return b


IDEAS = [
    ('Питомец', [('П7', 'Раскраска питомца', 'Цвет корпуса и глаз, пять готовых и свой.', s_color),
                 ('П8', 'Питомец гуляет', 'Иногда спускается из острова в док и возвращается.', s_walk),
                 ('П9', 'Глаза-индикатор', 'Цвет глаз подсказывает: уведомление, низкий заряд.', s_eyes)]),
    ('Дизайн', [('Д1', 'Карта экрана', 'Клик по острову или доку на схеме открывает их настройки.', s_map),
                ('Д2', 'Акцент с обоев', 'Пипетка и 4 цвета, взятых с твоих обоев.', s_accent),
                ('Д3', 'Живые мелочи', 'Переключатели пружинят, черта вкладок скользит.', s_motion),
                ('Д4', 'Узкое окно', 'Настройки узкой колонкой сбоку, рабочий стол виден.', s_compact)]),
    ('Функции', [('Ф1', 'Команды в поиске', 'Ctrl + K понимает «остров шире» и делает это сразу.', s_palette),
                 ('Ф2', 'Снимки по дням', 'Лента изменений и «Вернуть как было вчера».', s_snap),
                 ('Ф3', 'Почему не сработало', 'У строки объяснение, что помешало, и как исправить.', s_why),
                 ('Ф4', 'Простые / Все', 'Переключатель в шапке прячет редкие настройки.', s_simple),
                 ('Ф5', 'Оформление по времени', 'Утром светлая тема, вечером тёмная, сами.', s_schedule),
                 ('Ф6', 'Правка на живом экране', 'Окно настроек в сторону, изменения сразу на настоящем столе.', s_detach)])]


def card(code, title, line, fn):
    c = C(CW, SKH + 84, 1.0, bg=(30, 30, 29))
    sk = fn()
    sk.putalpha(rounded_mask(sk.width, sk.height, 28))
    c.img.paste(sk, (0, 0), sk)
    c.rect(12, 12, 52, 28, 14, fill=acc())
    c.text(38, 26, code, 13, 'Bold', acc_ink(), 'mm')
    c.text(4, SKH + 26, title, 16, 'SemiBold', TEXT, 'lm')
    c.text(4, SKH + 52, line, 12.5, 'Regular', TEXT2, 'lm')
    return c.final()


if __name__ == '__main__':
    W = CW * 2 + 72
    parts = []
    hdr = C(W, 100, 1.0, bg=(20, 20, 19))
    hdr.text(24, 36, 'Идеи, круг 3: наброски', 22, 'SemiBold', TEXT, 'lm')
    hdr.text(24, 70, 'Отвечай кодами, например «П7, Д1, Ф3». В макеты пойдут только выбранные.', 14, 'Regular', TEXT2, 'lm')
    parts.append(hdr.final())
    for group, items in IDEAS:
        g = C(W, 44, 1.0, bg=(20, 20, 19)); g.text(24, 24, group, 18, 'SemiBold', acc(), 'lm'); parts.append(g.final())
        for i in range(0, len(items), 2):
            row = Image.new('RGB', (W, SKH + 84 + 24), (20, 20, 19))
            for j, it in enumerate(items[i:i + 2]):
                row.paste(card(*it), (24 + j * (CW + 24), 0))
            parts.append(row)
    H = sum(p.height for p in parts)
    out = Image.new('RGB', (W, H), (20, 20, 19)); y = 0
    for p in parts:
        out.paste(p, (0, y)); y += p.height
    out.save('/home/claude/mk/ideas-3.png'); print(out.size)
