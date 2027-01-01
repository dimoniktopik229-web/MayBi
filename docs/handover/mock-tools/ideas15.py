import sys
sys.path.insert(0, '/home/user/mock')
from ideas6 import *
from ideas6 import veil

S = {}
def sk(i):
    def deco(f): S[i] = f; return f
    return deco

LIME = (199, 255, 145, 255)

def halves(lt='Сейчас', rt='Будет'):
    b = Image.new('RGBA', (w, h), PANEL); d = ImageDraw.Draw(b, 'RGBA')
    d.line((450, 20, 450, 268), fill=(70, 66, 60, 255), width=1)
    txt(d, (30, 28), lt, 14, 'SemiBold', fill=G); txt(d, (480, 28), rt, 14, 'SemiBold', fill=OR)
    return b, d

@sk(1)
def _():
    b, d = halves()
    for x, sz, col in ((30, 9, G), (480, 12, L)):
        veil(b, (x, 60, x + 400, 150), (20, 20, 20), 240, 22); d = ImageDraw.Draw(b, 'RGBA')
        txt(d, (x + 20, 86), 'ПН  ·  21 ДЕК', sz, 'SemiBold', fill=col); txt(d, (x + 20, 120), 'Встреча в 15:00', 16 if x > 100 else 14, 'SemiBold', fill=WH)
        d.rounded_rectangle((x, 180, x + 400, 230), 14, fill=(44, 43, 40, 255)); txt(d, (x + 20, 205), 'ЗАГРУЗКИ · 2 ГОТОВО', sz, 'SemiBold', fill=col)
    note(d, 'Подписи на острове, в капсулах и в Пуске не мельче 11 пкс', 300)
    return b

@sk(2)
def _():
    b, d = halves()
    win(d, (30, 60, 420, 250))
    d.rounded_rectangle((120, 170, 330, 204), 6, fill=(22, 23, 27, 255), outline=(48, 50, 56, 255)); txt(d, (132, 187), 'Скрывать в полноэкранном', 11, fill=WH)
    bb = screen_sky().crop((450, 0, 900, h)); b.paste(bb, (451, 0)); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (480, 28), 'Будет', 14, 'SemiBold', fill=OR)
    veil(b, (520, 150, 840, 214), (24, 24, 24), 200, 12); d = ImageDraw.Draw(b, 'RGBA'); d.rounded_rectangle((520, 150, 840, 214), 12, outline=(255, 255, 255, 60), width=1)
    txt(d, (540, 172), 'Скрывать в полноэкранном', 13, 'SemiBold', fill=WH); txt(d, (540, 196), 'остров уходит, когда игра или видео', 12, fill=L)
    note(d, 'Подсказка на стекле, крупнее, появляется мягко', 320, b=b)
    return b

@sk(3)
def _():
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (200, 50, 700, 300), (22, 22, 22), 238, 18); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (226, 84), 'Выполнить', 18, 'Bold', fill=WH)
    d.rounded_rectangle((226, 104, 674, 146), 12, fill=(44, 43, 40, 255), outline=OR, width=2); txt(d, (244, 125), 'notepad', 16, fill=WH)
    for k, (t, hue, g) in enumerate((('Блокнот', 'blue', 'text'), ('Панель управления', 'teal', 'sliders'), ('Проводник', 'amber', 'folder'))):
        y = 176 + k * 40; tile(b, 226, y - 14, 28, hue, g); d = ImageDraw.Draw(b, 'RGBA'); txt(d, (266, y), t, 15, 'SemiBold', fill=WH if k else OR)
    txt(d, (674, 286), 'Enter  ·  Ctrl+Shift+Enter от админа', 12, fill=G, anchor='rm')
    return b

@sk(4)
def _():
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (180, 40, 720, 320), (22, 22, 22), 240, 20); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (206, 74), 'Выключение', 18, 'Bold', fill=WH)
    for k, (t, hue, g) in enumerate((('Сон', 'blue', 'moon'), ('Перезагрузка', 'amber', 'wave'), ('Выключить', 'red', 'bolt'), ('Выйти', 'purple', 'key'))):
        x = 206 + k * 124
        d.rounded_rectangle((x, 100, x + 112, 188), 16, fill=(44, 43, 40, 255)); tile(b, x + 36, 112, 40, hue, g); d = ImageDraw.Draw(b, 'RGBA')
        txt(d, (x + 56, 170), t, 13, 'SemiBold', fill=WH, anchor='mm')
    txt(d, (206, 222), 'Через', 15, 'SemiBold', fill=L)
    for k, t in enumerate(('5 мин', '15 мин', '30 мин', '1 час')): pill(d, 270 + k * 104, 206, 94, t, k == 2, 14)
    pill(d, 206, 262, 240, 'Запланировать', True, 15)
    return b

@sk(5)
def _():
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (250, 40, 650, 320), (22, 22, 22), 235, 20); d = ImageDraw.Draw(b, 'RGBA'); d.rounded_rectangle((250, 40, 650, 320), 20, outline=(255, 255, 255, 50), width=1)
    txt(d, (274, 72), 'Буфер обмена', 15, 'SemiBold', fill=WH)
    d.ellipse((594, 56, 626, 88), fill=(242, 160, 124, 60)); tile(b, 596, 58, 28, 'amber', 'pin'); d = ImageDraw.Draw(b, 'RGBA')
    for k in range(3): d.rounded_rectangle((274, 104 + k * 66, 626, 160 + k * 66), 12, fill=(44, 43, 40, 255))
    note(d, 'Окно-превью на стекле, «поверх всех» — кнопкой-булавкой', 340, b=b)
    return b

@sk(6)
def _():
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (450, 150), '12:41', 110, 'Light', fill=(255, 255, 255, 235), anchor='mm')
    txt(d, (450, 228), 'понедельник, 21 декабря', 20, 'Medium', fill=(255, 255, 255, 210), anchor='mm')
    veil(b, (330, 296, 570, 334), (20, 20, 20), 150, 19); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (450, 315), 'нажми любую клавишу', 13, fill=(235, 235, 235, 220), anchor='mm')
    return b

@sk(7)
def _():
    b, d = halves()
    for x, thick, r in ((30, 4, 2), (480, 8, 4)):
        for k, (t, f) in enumerate((('Видео.mp4', .65), ('Фото.zip', .3))):
            y = 90 + k * 80; txt(d, (x, y), t, 15, 'SemiBold', fill=WH)
            d.rounded_rectangle((x, y + 22, x + 390, y + 22 + thick), r, fill=(58, 56, 52, 255)); d.rounded_rectangle((x, y + 22, x + int(390 * f), y + 22 + thick), r, fill=OR if x > 100 else WH)
            if x > 100: d.ellipse((x + int(390 * f) - 6, y + 22 + thick / 2 - 6, x + int(390 * f) + 6, y + 22 + thick / 2 + 6), fill=(255, 220, 200, 255))
    note(d, 'Полоски прогресса скруглённые, чуть толще и заполняются плавно', 300)
    return b

@sk(8)
def _():
    b, d = halves()
    win(d, (40, 70, 410, 260))
    for r in range(10, 0, -2): d.rounded_rectangle((40 - r, 70 - r, 410 + r, 260 + r), 14 + r, outline=(242, 160, 124, 30), width=2)
    win(d, (490, 70, 860, 260))
    d.rounded_rectangle((740, 58, 846, 86), 14, fill=(52, 46, 42, 255), outline=OR, width=1); tile(b, 746, 61, 22, 'amber', 'pin'); d = ImageDraw.Draw(b, 'RGBA'); txt(d, (776, 72), 'Поверх', 13, 'SemiBold', fill=WH)
    note(d, 'Вместо свечения вокруг окна — аккуратная метка с булавкой', 300)
    return b

@sk(9)
def _():
    b, d = halves()
    for x, clean in ((30, False), (480, True)):
        bb = screen_sky().crop((200, 80, 600, 260)); b.paste(bb, (x, 70)); d = ImageDraw.Draw(b, 'RGBA')
        for k, (t, hue, g) in enumerate((('Заметки', 'amber', 'text'), ('Таймер', 'red', 'bell'), ('Буфер', 'teal', 'layers'))):
            cx = x + 40 + k * 124
            if clean: veil(b, (cx - 10, 96, cx + 98, 214), (24, 24, 24), 200, 16); d = ImageDraw.Draw(b, 'RGBA')
            tile(b, cx + 22, 110, 44, hue, g); d = ImageDraw.Draw(b, 'RGBA')
            if not clean: txt(d, (cx + 45, 191), t, 13, 'SemiBold', fill=(0, 0, 0, 200), anchor='mm')
            txt(d, (cx + 44, 190), t, 13, 'SemiBold', fill=WH, anchor='mm')
    note(d, 'Плитки быстрого доступа на стекле, подписи без грязной тени', 300)
    return b

@sk(10)
def _():
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (220, 30, 680, 330), (22, 22, 22), 240, 20); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (246, 62), 'Уведомления', 17, 'Bold', fill=WH); txt(d, (654, 62), 'Прочитать все', 13, 'SemiBold', fill=OR, anchor='rm')
    for k, (app, msg, hue, g, n) in enumerate((('Telegram', 'Аня: увидимся в 7?', 'blue', 'bell', 3), ('Загрузки', 'Видео.mp4 готово', 'green', 'folder', 1))):
        y = 92 + k * 112
        d.rounded_rectangle((246, y, 654, y + 98), 16, fill=(44, 43, 40, 255)); tile(b, 262, y + 14, 32, hue, g); d = ImageDraw.Draw(b, 'RGBA')
        txt(d, (306, y + 30), app, 15, 'Bold', fill=WH); txt(d, (636, y + 30), f'{n}', 13, 'Bold', fill=OR, anchor='rm'); txt(d, (306, y + 60), msg, 14, fill=L)
        for j, gg in enumerate(('folder', 'grid')):
            d.ellipse((560 + j * 40, y + 50, 592 + j * 40, y + 82), fill=(60, 58, 54, 255))
    return b

@sk(11)
def _():
    b, d = halves()
    for k, r in enumerate((7, 9, 13, 17, 21)):
        d.rounded_rectangle((30 + k * 82, 80, 100 + k * 82, 150), r, fill=(60, 58, 54, 255)); txt(d, (65 + k * 82, 170), str(r), 13, fill=G, anchor='mm')
    for k, (r, t) in enumerate(((10, 'кнопка'), (12, 'чип'), (18, 'карточка'))):
        d.rounded_rectangle((480 + k * 132, 80, 590 + k * 132, 150), r, fill=(78, 66, 58, 255), outline=OR, width=1); txt(d, (535 + k * 132, 170), f'{r} · {t}', 13, fill=L, anchor='mm')
    note(d, 'Остров, док, капсулы, Пуск и меню скругляются по трём ступеням', 300)
    return b

@sk(12)
def _():
    b, d = halves('Сейчас по умолчанию', 'Будет по умолчанию')
    for x, col in ((30, LIME), (480, OR)):
        veil(b, (x, 60, x + 400, 250), (24, 24, 24), 245, 18); d = ImageDraw.Draw(b, 'RGBA')
        for k, t in enumerate(('Открыть', 'Закрепить', 'Убрать из дока')):
            y = 92 + k * 52
            if k == 0: d.rounded_rectangle((x + 12, y - 20, x + 388, y + 20), 10, fill=(52, 50, 47, 255)); d.rounded_rectangle((x + 16, y - 7, x + 19, y + 7), 1, fill=col)
            txt(d, (x + 34, y), t, 15, 'SemiBold', fill=WH)
        d.ellipse((x + 350, 200, x + 370, 220), fill=col)
    note(d, 'Тёплый акцент из макетов v3 по умолчанию; свой цвет можно выбрать как сейчас', 300)
    return b

R15 = [
 ('Текст и подсказки', [(1, 'Подписи не мельче 11 пкс', 'Подписи на острове, в капсулах, в Пуске и в окнах-превью читаются без усилия.', 'подписи 9–10 пкс'),
   (2, 'Подсказки на стекле', 'Подсказка при наведении на стекле, крупнее и появляется мягко.', 'непрозрачная, радиус 8, текст 11')]),
 ('Окна и меню', [(3, 'Окно «Выполнить» в стиле Пуска', 'Стекло, подсказки со значками программ, сочетания клавиш внизу.', 'радиусы 19 и 12, подсказки строками'),
   (4, 'Выключение в Пуске плитками', 'Сон, перезагрузка и выключение плитками, таймер чипами «через 5 мин, 15 мин…».', 'выпадающий список и поле ввода'),
   (5, 'Окна-превью на стекле', 'Отдельные превью в стеклянной рамке, «поверх всех» кнопкой-булавкой.', 'галочка «On top» 10 пкс'),
   (10, 'Уведомления в Пуске по программам', 'История в Пуске сгруппирована по программам, действия значками.', 'кнопки текстом 10 пкс')]),
 ('Остров и рабочий стол', [(9, 'Быстрый доступ чище', 'Плитки на стекле, подписи без чёрной тени.', 'подписи с тенью, радиусы 8 и 13'),
   (8, 'Метка закрепа окна', 'Вместо свечения вокруг окна аккуратная метка с булавкой.', 'свечение-тень вокруг окна'),
   (6, 'Живой экран блокировки красивее', 'Тонкие крупные часы, дата, подсказка мягко гаснет.', 'часы 128, подсказка с чёрной тенью'),
   (7, 'Плавные полоски прогресса', 'Полоски скруглённые, чуть толще, заполняются плавно.', 'радиус 2, тонкие')]),
 ('Весь MayBi', [(11, 'Скругления по трём ступеням', 'Кнопка 10, чип 12, карточка 18 во всех частях MayBi.', '25 разных радиусов'),
   (12, 'Тёплый акцент по умолчанию', 'Акцент по умолчанию тёплый, как в макетах v3; свой цвет по-прежнему выбирается.', 'по умолчанию лайм')]),
]
PART15 = {1: 'Остров', 2: 'Стекло и темы', 3: 'Интеграция с Windows', 4: 'Пуск MayBi', 5: 'Инструменты', 10: 'Пуск MayBi', 9: 'Остров',
          8: 'MayStage и закреп окон', 6: 'Обои', 7: 'Уведомления и загрузки', 11: 'Стекло и темы', 12: 'Стекло и темы'}

if __name__ == '__main__':
    import os
    out = '/mnt/project-files/settings-v3/plan/img/'
    names = ['rd15-%d.png' % k for k in S]
    taken = [n for n in names if os.path.exists(out + n)]
    assert not taken, taken
    for k, f in S.items(): f().convert('RGB').save(out + 'rd15-%d.png' % k)
    print('saved', len(names))
