import sys
sys.path.insert(0, '/home/user/mock')
from PIL import Image, ImageDraw, ImageFilter
from gfx import C, TEXT, TEXT2, MUTED, acc, acc_ink, mix, rounded_mask, cover, WALL, vgrad
import previews as P
from rbadge import badge
import ideas as I
from ideas import studio, sky, put, txt, card, CW, SKH, ISL, PET, DOCK

w, h = CW * 2, SKH * 2
OR = (242, 160, 124, 255)
INK = (40, 26, 20, 255)
PANEL = (34, 33, 31, 255)


def row(d, b, y, ident, title, right=None, star=False, hl=False):
    if hl:
        d.rounded_rectangle((40, y - 34, w - 40, y + 34), 16, fill=(58, 46, 38, 255), outline=OR, width=2)
    b.alpha_composite(badge(ident, 48), (60, y - 24))
    txt(d, (128, y), title, 22, 'SemiBold')
    if right == 'toggle':
        d.rounded_rectangle((w - 140, y - 18, w - 76, y + 18), 18, fill=OR)
        d.ellipse((w - 112, y - 14, w - 80, y + 14), fill=(255, 255, 255, 255))
    if star:
        d.text((w - 190, y), '★', font=P.font('Bold', 30), fill=OR, anchor='mm')


def u1():  # favourites
    b = Image.new('RGBA', (w, h), PANEL); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (150, 50), 'Главная · Избранное', 22, 'SemiBold', fill=OR)
    row(d, b, 110, 'Dock icon size', 'Размер значков дока', 'toggle', True)
    row(d, b, 190, 'Cinema mode', 'Режим кино', 'toggle', True)
    row(d, b, 270, 'Clock position', 'Положение часов', 'toggle', True)
    txt(d, (40, 345), 'Звёздочка у любой строки кладёт её сюда', 19, fill=(170, 166, 160, 255))
    return b


def u2():  # scrub numbers
    b = Image.new('RGBA', (w, h), PANEL); d = ImageDraw.Draw(b, 'RGBA')
    row(d, b, 120, 'Corner radius', 'Радиус угла', hl=True)
    d.rounded_rectangle((w - 300, 92, w - 80, 148), 16, fill=(46, 45, 42, 255))
    txt(d, (w - 190, 120), '‹  20 пкс  ›', 24, 'SemiBold', fill=OR, anchor='mm')
    P.cursor(d, w - 200, 126)
    d.line((w - 330, 200, w - 50, 200), fill=OR, width=3)
    d.line((w - 330, 192, w - 330, 208), fill=OR, width=3); d.line((w - 50, 192, w - 50, 208), fill=OR, width=3)
    txt(d, (w - 190, 236), 'зажми число и тяни влево-вправо', 19, fill=(200, 196, 190, 255), anchor='mm')
    txt(d, (40, 320), 'Shift — шаг 5, Alt — точно по 0,1', 19, fill=(170, 166, 160, 255))
    return b


def u4():  # undo toast
    b = sky(w, h); d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((60, 40, w - 60, 250), 20, fill=(32, 32, 31, 240))
    for i in range(3):
        d.rounded_rectangle((90, 70 + i * 50, 460 - i * 60, 92 + i * 50), 10, fill=(255, 255, 255, 50))
    d.rounded_rectangle((w / 2 - 300, 290, w / 2 + 300, 350), 30, fill=(20, 20, 20, 245), outline=(255, 255, 255, 60), width=2)
    txt(d, (w / 2 - 270, 320), 'Ширина острова 228 → 260', 20, 'Medium')
    d.rounded_rectangle((w / 2 + 130, 300, w / 2 + 285, 340), 20, fill=OR)
    txt(d, (w / 2 + 207, 320), 'Отменить', 19, 'SemiBold', fill=INK, anchor='mm')
    return b


def k1():  # glass window
    b = sky(w, h)
    blur = b.filter(ImageFilter.GaussianBlur(26))
    m = Image.new('L', (w, h), 0); ImageDraw.Draw(m).rounded_rectangle((120, 30, w - 120, h - 30), 26, fill=255)
    tint = Image.new('RGBA', (w, h), (24, 24, 28, 120))
    glass = blur.copy(); glass.alpha_composite(tint)
    b.paste(glass, (0, 0), m)
    d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((120, 30, w - 120, h - 30), 26, outline=(255, 255, 255, 90), width=2)
    d.rectangle((122, 32, 300, h - 32), fill=(40, 42, 48, 255))
    for i in range(6):
        d.rounded_rectangle((140, 70 + i * 44, 270, 84 + i * 44), 7, fill=(120, 124, 132, 255))
        d.rounded_rectangle((330, 70 + i * 44, 600 - (i % 3) * 60, 84 + i * 44), 7, fill=(150, 156, 166, 255))
    txt(d, (w - 150, h - 60), 'Стекло', 22, 'SemiBold', anchor='rm')
    return b


def k2():  # hero header
    b = Image.new('RGBA', (w, h), PANEL); d = ImageDraw.Draw(b, 'RGBA')
    hero = studio(w - 80, 220)
    put(hero, ISL, (w - 80) / 2, 70, .75)
    hero.alpha_composite(I.dock().resize((int(I.DOCK.width * .7), int(I.DOCK.height * .7))), (int((w - 80) / 2 - I.DOCK.width * .35), 140))
    hero.putalpha(rounded_mask(hero.width, hero.height, 24))
    b.alpha_composite(hero, (40, 30))
    txt(d, (60, 290), 'Остров и капсулы', 30, 'Bold')
    txt(d, (60, 330), 'Большая обложка у каждой группы', 19, fill=(170, 166, 160, 255))
    return b


def k3():  # group tint
    b = Image.new('RGBA', (w, h), (26, 26, 24, 255)); d = ImageDraw.Draw(b, 'RGBA')
    groups = [('Остров и капсулы', (120, 110, 255)), ('Панели и окна', (70, 190, 230)), ('Оформление', (255, 120, 150)),
              ('Рабочий стол', (110, 200, 140)), ('Звук', (255, 170, 80))]
    for i, (g, col) in enumerate(groups):
        y = 100 + i * 56
        d.rounded_rectangle((40, y - 24, 420, y + 24), 14, fill=mix(col, (26, 26, 24), .78 if i else .55) + (255,))
        d.rounded_rectangle((40, y - 24, 46, y + 24), 3, fill=col + (255,))
        txt(d, (70, y), g, 21, 'SemiBold')
    d.rounded_rectangle((460, 30, w - 40, h - 30), 18, fill=(34, 33, 31, 255))
    d.rounded_rectangle((480, 50, w - 60, 56), 3, fill=(120, 110, 255, 255))
    txt(d, (490, 90), 'Страница острова', 22, 'SemiBold', fill=(170, 160, 255, 255))
    d.rounded_rectangle((w - 160, 130, w - 96, 166), 18, fill=(120, 110, 255, 255))
    return b


def s1():  # dock drag in preview
    b = sky(w, h); d = ImageDraw.Draw(b, 'RGBA')
    put(b, DOCK, w / 2, 300, 1.05)
    d.rounded_rectangle((w / 2 + 40, 140, w / 2 + 120, 220), 18, fill=(255, 196, 60, 255))
    P.cursor(d, w / 2 + 96, 196)
    d.line((w / 2 + 80, 225, w / 2 + 60, 262), fill=OR, width=4)
    P.chip(d, 150, 30, 'Перетащи программу прямо в док на превью', size=19)
    return b


def s2():  # live values
    b = Image.new('RGBA', (w, h), PANEL); d = ImageDraw.Draw(b, 'RGBA')
    vals = [('CPU', 'Процессор', '23 %', [5, 9, 7, 12, 18, 14, 23]), ('RAM', 'Память', '61 %', [50, 52, 55, 60, 58, 61, 61]),
            ('Network', 'Сеть', '↓ 4,2 МБ/с', [2, 4, 9, 6, 12, 8, 10])]
    for i, (ident, t, v, spark) in enumerate(vals):
        y = 110 + i * 86
        b.alpha_composite(badge({'CPU': 'Show CPU', 'RAM': 'Show memory', 'Network': 'Show network'}.get(ident, ident), 48, 'settings-cpu' if i == 0 else 'settings-ram' if i == 1 else 'settings-network'), (50, y - 24))
        txt(d, (120, y), t, 22, 'SemiBold')
        mx = max(spark)
        pts = [(w - 420 + j * 40, y + 20 - s / mx * 40) for j, s in enumerate(spark)]
        d.line(pts, fill=OR, width=4)
        txt(d, (w - 60, y), v, 21, 'SemiBold', anchor='rm')
    txt(d, (50, 350), 'Строки капсул показывают живые значения', 19, fill=(170, 166, 160, 255))
    return b


def s3():  # health card
    b = Image.new('RGBA', (w, h), PANEL); d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((40, 30, w - 40, h - 30), 22, fill=(40, 39, 37, 255))
    d.ellipse((150, 60, 210, 120), fill=(110, 200, 140, 255))
    d.line([(166, 90), (178, 102), (196, 78)], fill=(255, 255, 255, 255), width=6)
    txt(d, (230, 78), 'MayBi работает отлично', 24, 'SemiBold')
    txt(d, (230, 108), 'Проверено сейчас', 18, fill=(170, 166, 160, 255))
    stats = [('Память', '182 МБ'), ('Процессор', '0,8 %'), ('Видеокарта', '2 %'), ('Запуск', '1,4 с')]
    for i, (a, v) in enumerate(stats):
        x = 70 + i * 200
        txt(d, (x, 200), v, 28, 'Bold', fill=OR)
        txt(d, (x, 240), a, 18, fill=(170, 166, 160, 255))
    d.rounded_rectangle((70, 290, 330, 336), 23, fill=(52, 50, 47, 255))
    txt(d, (200, 313), 'Подробнее', 19, 'SemiBold', anchor='mm')
    return b


def f7():  # share theme card
    b = studio(w, h); d = ImageDraw.Draw(b, 'RGBA')
    card_ = sky(420, 260)
    put(card_, ISL, 210, 40, .5)
    put(card_, DOCK, 210, 215, .62)
    card_.putalpha(rounded_mask(420, 260, 22))
    b.alpha_composite(card_, (60, 60))
    txt(d, (520, 100), 'Тема «Туман»', 26, 'Bold')
    txt(d, (520, 140), 'остров, док, цвета и шрифт', 19, fill=(200, 196, 190, 255))
    d.rounded_rectangle((520, 190, 800, 236), 23, fill=OR)
    txt(d, (660, 213), 'Поделиться', 20, 'SemiBold', fill=INK, anchor='mm')
    d.rounded_rectangle((520, 250, 800, 296), 23, fill=(52, 50, 47, 255))
    txt(d, (660, 273), 'Код: MAYBI-7Q4K', 19, 'SemiBold', anchor='mm')
    return b


def f8():  # first-run wizard
    b = studio(w, h); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (w / 2, 60), 'Шаг 2 из 5', 19, fill=(200, 196, 190, 255), anchor='mm')
    txt(d, (w / 2, 110), 'Где тебе удобнее док?', 30, 'Bold', anchor='mm')
    for i, lab in enumerate(('Снизу', 'Слева', 'Без дока')):
        x = 110 + i * 240
        d.rounded_rectangle((x, 160, x + 200, 300), 20, fill=(52, 46, 42, 255) if i == 0 else (40, 39, 37, 255), outline=OR if i == 0 else (70, 68, 64, 255), width=3 if i == 0 else 2)
        if i == 0:
            d.rounded_rectangle((x + 40, 260, x + 160, 276), 8, fill=(255, 255, 255, 200))
        elif i == 1:
            d.rounded_rectangle((x + 20, 190, x + 36, 290), 8, fill=(255, 255, 255, 200))
        txt(d, (x + 100, 210 if i == 2 else 210), lab, 21, 'SemiBold', anchor='mm')
    for i in range(5):
        d.ellipse((w / 2 - 60 + i * 26, 336, w / 2 - 48 + i * 26, 348), fill=OR if i <= 1 else (90, 88, 84, 255))
    return b


def f9():  # conflicts with other apps
    b = Image.new('RGBA', (w, h), PANEL); d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((40, 40, w - 40, 170), 20, fill=(58, 44, 36, 255), outline=OR, width=2)
    b.alpha_composite(badge('Enable MayDock', 56), (66, 76))
    txt(d, (140, 84), 'Запущен другой док: RocketDock', 22, 'SemiBold', fill=(255, 210, 180, 255))
    txt(d, (140, 120), 'Два дока перекрывают друг друга внизу экрана.', 18, fill=(220, 214, 206, 255))
    for i, lab in enumerate(('Закрыть RocketDock', 'Док MayBi слева', 'Оставить')):
        x = 60 + i * 280
        d.rounded_rectangle((x, 210, x + 260, 256), 23, fill=OR if i == 0 else (52, 50, 47, 255))
        txt(d, (x + 130, 233), lab, 19, 'SemiBold', fill=INK if i == 0 else (240, 240, 240, 255), anchor='mm')
    txt(d, (60, 320), 'Проверка раз в день и после установки программ', 19, fill=(170, 166, 160, 255))
    return b


IDEAS = [
    ('Удобство', [('У1', 'Избранное', 'Звёздочка у строки кладёт её на Главную.', u1),
                  ('У2', 'Тянуть число', 'Зажми значение и тяни мышью, Shift — шаг 5.', u2),
                  ('У3', 'Отмена сразу', 'После изменения внизу плашка «Отменить» на 5 секунд.', u4)]),
    ('Красота', [('К1', 'Стеклянное окно', 'Окно настроек полупрозрачное, за ним размытые обои.', k1),
                 ('К2', 'Обложки групп', 'Большая картинка вверху группы с её элементами.', k2),
                 ('К3', 'Цвет у группы', 'У каждой группы свой оттенок в меню и на её страницах.', k3)]),
    ('Страницы', [('С1', 'Док: тащи в превью', 'Программу можно перетащить прямо в док на превью.', s1),
                  ('С2', 'Живые значения', 'Строки капсул мониторинга показывают текущие цифры.', s2),
                  ('С3', 'Здоровье MayBi', 'На Главной: сколько MayBi берёт памяти, процессора, время запуска.', s3)]),
    ('Функции', [('Ф7', 'Поделиться темой', 'Оформление картинкой и коротким кодом для друга.', f7),
                 ('Ф8', 'Мастер первого запуска', 'Пять вопросов, и MayBi настроен под тебя.', f8),
                 ('Ф9', 'Конфликты с программами', 'MayBi замечает другой док или похожую программу.', f9)])]

if __name__ == '__main__':
    W = CW * 2 + 72
    parts = []
    hdr = C(W, 100, 1.0, bg=(20, 20, 19))
    hdr.text(24, 36, 'Идеи, круг 4: наброски', 22, 'SemiBold', TEXT, 'lm')
    hdr.text(24, 70, 'Новые направления, без повторов. Отвечай кодами, например «У1, К2, Ф8».', 14, 'Regular', TEXT2, 'lm')
    parts.append(hdr.final())
    for group, items in IDEAS:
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
    out.save('/home/claude/mk/ideas-4.png'); print(out.size)
