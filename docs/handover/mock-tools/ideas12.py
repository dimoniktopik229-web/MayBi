import sys
sys.path.insert(0, '/home/user/mock')
from ideas6 import *
from ideas6 import veil

S = {}
def sk(i):
    def deco(f): S[i] = f; return f
    return deco

def hover_wheel():
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    put(b, ISL, 300, 44, .62)
    cards = [('Погода', '−3°, снег к вечеру', 'blue', 'moon', .45, 92), ('Музыка', 'Название трека · Исполнитель', 'pink', 'play', 1, 190), ('Таймер', '12:00 осталось', 'amber', 'bell', .45, 288)]
    for t, s_, hue, g, a, y in cards:
        big = a == 1
        x0, x1 = (110, 490) if big else (140, 460)
        hh = 46 if big else 30
        veil(b, (x0, y - hh, x1, y + hh), (16, 16, 16), int(245 * a), 22); d = ImageDraw.Draw(b, 'RGBA')
        if big:
            c = sky(70, 70); m = Image.new('L', (70, 70), 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, 69, 69), 14, fill=255); c.putalpha(m); b.alpha_composite(c, (x0 + 14, y - 35)); d = ImageDraw.Draw(b, 'RGBA')
            txt(d, (x0 + 100, y - 12), t, 19, 'Bold', fill=WH); txt(d, (x0 + 100, y + 16), s_, 15, fill=L)
        else:
            lay = Image.new('RGBA', b.size, (0, 0, 0, 0)); tile(lay, x0 + 14, y - 16, 32, hue, g); lay.putalpha(lay.getchannel('A').point(lambda v: int(v * .5))); b.alpha_composite(lay)
            d = ImageDraw.Draw(b, 'RGBA'); txt(d, (x0 + 60, y), f'{t} · {s_}', 15, 'SemiBold', fill=(255, 255, 255, 140))
    d.line((510, 110, 510, 270), fill=(255, 255, 255, 90), width=3); d.ellipse((504, 182, 516, 198), fill=WH)
    veil(b, (560, 60, 880, 330), (24, 24, 24), 240, 20); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (580, 92), 'Как работает', 17, 'Bold', fill=OR)
    for k, s_ in enumerate(('Наводишь на остров —', 'появляется колесо карточек.', 'Колёсико мыши листает', 'вверх и вниз.', 'Средняя видна целиком,', 'соседние полупрозрачные.', 'Клик открывает карточку.', 'Порядок задаёшь в настройках.')):
        txt(d, (580, 130 + k * 25), s_, 15, fill=WH)
    return b

def iskra_screen():
    b = studio(w, h); d = ImageDraw.Draw(b, 'RGBA')
    for k, (x, icons) in enumerate(((230, (('blue', 'bell', '3'),)), (640, (('blue', 'bell', '3'), ('amber', 'bolt', '1'))))):
        put(b, PET, x, 190, 1.25)
        n = len(icons)
        for j, (hue, g, num) in enumerate(icons):
            ix = x - 26 * n + j * 52 + 4
            tile(b, ix, 176, 40, hue, g); d = ImageDraw.Draw(b, 'RGBA')
            d.ellipse((ix + 26, 166, ix + 48, 188), fill=(232, 96, 88, 255)); txt(d, (ix + 37, 177), num, 13, 'Bold', fill=WH, anchor='mm')
        txt(d, (x, 320), ('Пришли уведомления', 'Уведомления и системное')[k], 17, 'SemiBold', anchor='mm')
    return b

@sk(1)
def _():
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (0, 0, w, h), (10, 12, 20), 160, 0); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (w / 2, 130), '19:30', 70, 'Bold', fill=WH, anchor='mm')
    note(d, 'Шлейф курсора не появляется поверх экрана блокировки', 320, b=b)
    return b

@sk(2)
def _():
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for r in range(18, 0, -3): veil(b, (300 - r, 120 - r, 600 + r, 240 + r), (242, 160, 124), 16, 20 + r)
    veil(b, (300, 120, 600, 240), (20, 20, 20), 240, 20)
    note(d, 'Свечение следит и за окном активностей, открытым позже', 320, b=b)
    return b

@sk(3)
def _():
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (0, h - 50, w, h), (20, 20, 20), 235, 0); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (200, 100, 700, 180), (28, 28, 28), 240, 18); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (w / 2, 140), 'MayBi закрылся — панель задач вернулась', 18, 'SemiBold', fill=WH, anchor='mm')
    return b

@sk(4)
def _():
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (300, 60, 560, 260), (28, 28, 28), 245, 16); d = ImageDraw.Draw(b, 'RGBA')
    for k, t in enumerate(('Обновить', 'Вид', 'Обои', 'Настройки MayBi')): txt(d, (324, 96 + k * 42), t, 16, 'SemiBold', fill=WH)
    note(d, 'Своё меню рабочего стола само восстанавливается, если Windows сняла перехват', 320, b=b)
    return b

@sk(5)
def _():
    b, d = panel()
    row(d, b, 70, 'purple', 'brush', 'Обои меняются по кругу', 'toggle')
    row(d, b, 150, 'blue', 'sliders', 'Ширина острова', '•', hl=True)
    note(d, 'Смена обоев не сбрасывает твои неприменённые правки', 300)
    return b

@sk(6)
def _():
    b, d = panel()
    d.rounded_rectangle((40, 60, w - 40, 200), 18, fill=(58, 46, 38, 255))
    txt(d, (64, 95), 'Это видео в HEVC, Windows не умеет его показывать', 17, 'SemiBold', fill=(255, 210, 180, 255))
    txt(d, (64, 130), 'Установи кодек HEVC или выбери видео в H.264', 16, fill=L)
    note(d, 'Понятная подсказка вместо чёрных обоев', 300)
    return b

@sk(7)
def _():
    b, d = panel()
    for k, t in enumerate(('Док', 'Пуск', 'Выбор программ')):
        d.rounded_rectangle((40, 60 + k * 80, 280, 120 + k * 80), 14, fill=(44, 43, 40, 255)); txt(d, (64, 90 + k * 80), t, 17, 'SemiBold')
        d.line((282, 90 + k * 80, 520, 170), fill=(242, 160, 124, 170), width=2)
    d.rounded_rectangle((520, 130, 800, 210), 18, fill=OR); txt(d, (660, 170), 'Один каталог программ', 17, 'Bold', fill=INK, anchor='mm')
    note(d, 'Программы ищутся один раз: поиск быстрее, меньше нагрузки', 330)
    return b

@sk(8)
def _():
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    d.ellipse((-60, h - 120, 80, h + 20), fill=OR)
    veil(b, (40, 30, 520, 260), (20, 20, 20), 230, 22); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (64, 64), 'tel', 20, fill=WH); txt(d, (64, 110), 'Telegram', 18, 'SemiBold', fill=WH)
    note(d, 'Первый поиск в Пуске после перерыва без задержки', 300, b=b)
    return b

@sk(9)
def _():
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for k, (t, v, ch) in enumerate((('Часы', '19:31', True), ('Погода', '−3°', False), ('Процессор', '18 %', False))):
        x = 60 + k * 270
        veil(b, (x, 80, x + 240, 220), (20, 20, 20), 215, 20); d = ImageDraw.Draw(b, 'RGBA')
        txt(d, (x + 20, 110), t, 15, 'SemiBold', fill=G); txt(d, (x + 20, 165), v, 28, 'Bold', fill=WH)
        if ch: d.rounded_rectangle((x + 4, 84, x + 236, 216), 18, outline=OR, width=3)
    note(d, 'Каждую секунду обновляется только то, что изменилось', 310, b=b)
    return b

@sk(10)
def _():
    b, d = panel()
    for k, t in enumerate(('Панель острова', 'Капсула')):
        d.rounded_rectangle((40, 70 + k * 90, 300, 130 + k * 90), 14, fill=(44, 43, 40, 255)); txt(d, (64, 100 + k * 90), t, 17, 'SemiBold')
        d.line((302, 100 + k * 90, 480, 145), fill=(242, 160, 124, 170), width=2)
    d.rounded_rectangle((480, 110, 760, 180), 18, fill=OR); txt(d, (620, 145), 'Один замер', 17, 'Bold', fill=INK, anchor='mm')
    note(d, 'Мониторинг меряет один раз и делится цифрами', 320)
    return b

@sk(11)
def _():
    b, d = panel()
    txt(d, (40, 70), 'Группа крови', 26, 'Bold'); txt(d, (40, 115), 'Gruppa krovi', 20, fill=OR)
    note(d, 'Текст латиницей без запуска второго MayBi на каждую песню', 300)
    return b

@sk(12)
def _():
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (w - 420, 30, w - 40, 260), (20, 20, 20), 240, 22); d = ImageDraw.Draw(b, 'RGBA')
    for k, t in enumerate(('Wi‑Fi', 'Bluetooth', 'Звук')):
        y = 70 + k * 60; txt(d, (w - 396, y), t, 17, 'SemiBold', fill=WH); slider(d, w - 260, w - 70, y, .4 + k * .2)
    note(d, 'Пункт управления открывается быстрее', 320, b=b)
    return b

@sk(13)
def _():
    b, d = panel()
    for i in range(60):
        hh = (abs(math.sin(i * .4)) * 50 + 8) * (1 if i < 30 else .25)
        d.rounded_rectangle((60 + i * 13, 200 - hh, 68 + i * 13, 200), 3, fill=OR if i < 30 else (92, 186, 110, 255))
    txt(d, (60, 240), 'сейчас', 15, fill=G); txt(d, (450, 240), 'будет', 15, fill=G)
    note(d, 'Наблюдатель трея меньше нагружает систему', 320)
    return b

@sk(14)
def _():
    b, d = panel()
    row(d, b, 80, 'red', 'play', 'Игровой режим', 'off')
    note(d, 'После выключения игровой режим ничего не оставляет работать в фоне', 300)
    return b

@sk(15)
def _():
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    win(d, (120, 70, 440, 260))
    veil(b, (480, 110, 860, 220), (28, 28, 28), 240, 18); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (500, 145), 'Это окно от администратора,', 16, 'SemiBold', fill=WH); txt(d, (500, 180), 'мягкие окна его не двигают', 16, fill=L)
    return b

R12 = [
 ('Надёжнее', [(1, 'Шлейф не на экране блокировки', 'Шлейф курсора не появляется поверх экрана блокировки.', 'шлейф и живой экран блокировки оба лезут наверх'),
   (2, 'Свечение и окно активностей', 'Свечение рамки следит и за окном активностей, открытым позже.', 'подписка только один раз при старте'),
   (3, 'Панели задач всегда возвращаются', 'Если MayBi закрылся с ошибкой, скрытые панели задач возвращаются.', 'при «убийстве» процесса панели могут остаться скрытыми'),
   (4, 'Меню стола само восстанавливается', 'Своё меню рабочего стола снова работает, если Windows сняла перехват мыши.', 'меню перестаёт работать без сообщения'),
   (5, 'Смена обоев не мешает правкам', 'Обои по кругу не сбрасывают неприменённые правки в настройках.', 'смена обоев пишет настройки напрямую'),
   (6, 'Подсказка о кодеке видео', 'Если видео-обои не показываются из-за кодека, MayBi говорит, что поставить.', 'видео только кодеками Windows'),
   (15, 'Понятно про окна администратора', 'Мягкие окна объясняют, почему окно администратора не двигается.', 'ошибка не видна')]),
 ('Быстрее и легче', [(7, 'Один каталог программ', 'Док, Пуск и выбор программ ищут программы один раз.', 'каталог сканируется трижды'),
   (8, 'Первый поиск без задержки', 'Первый поиск в Пуске после перерыва не тормозит.', 'после 5 минут каталог снова сканируется'),
   (9, 'Виджеты обновляют только нужное', 'Каждую секунду перерисовывается только то, что изменилось.', 'перерисовываются все карточки'),
   (10, 'Мониторинг меряет один раз', 'Панель острова и капсула берут одни и те же цифры.', 'двойной сбор данных'),
   (11, 'Латиница текста без лишних процессов', 'Текст песни латиницей без второго процесса MayBi на каждую песню.', 'романизация запускает второй процесс'),
   (12, 'Пункт управления быстрее', 'Пункт управления открывается быстрее.', 'шаблон ползунка разбирается при каждом открытии'),
   (13, 'Лёгкий наблюдатель трея', 'Наблюдатель трея меньше нагружает систему.', 'слушает создание всех окон системы'),
   (14, 'Игровой режим без хвостов', 'После выключения игровой режим ничего не держит в фоне.', 'не отписывается от событий')]),
]
