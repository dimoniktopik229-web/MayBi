import sys
sys.path.insert(0, '/home/user/mock')
from ideas6 import *
from ideas6 import veil

S = {}
def sk(i):
    def deco(f): S[i] = f; return f
    return deco

def tag(b, d, x, y, t, good=True):
    w_ = int(d.textlength(t, font=P.font('SemiBold', 15))) + 28
    veil(b, (x, y, x + w_, y + 30), (92, 186, 110) if good else (232, 96, 88), 230, 15)
    d = ImageDraw.Draw(b, 'RGBA'); txt(d, (x + 14, y + 15), t, 15, 'SemiBold', fill=WH); return d

@sk(1)
def _():  # shutdown timer drop visible
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    put(b, ISL, w / 2, 60, .6)
    veil(b, (w / 2 + 200, 40, w / 2 + 330, 100), (14, 14, 14), 245, 30); d = ImageDraw.Draw(b, 'RGBA')
    d.arc((w / 2 + 212, 50, w / 2 + 252, 90), -90, 160, fill=OR, width=4); txt(d, (w / 2 + 262, 70), '24:10', 18, 'Bold', fill=WH)
    note(d, 'Капля таймера выключения снова видна рядом с островом', 300, b=b)
    return b

@sk(2)
def _():  # lyrics obey switch, remember source
    b, d = panel()
    row(d, b, 80, 'pink', 'wave', 'Текст песни', 'off')
    row(d, b, 170, 'pink', 'search', 'Источник текста', 'запомнен')
    note(d, 'Выключил — закрытый остров тоже не грузит текст; источник помнится после перезапуска', 300)
    return b

@sk(3)
def _():  # all edits counted
    b, d = panel()
    for k, t in enumerate(('Закреп в доке', 'Карточка виджета', 'Опции записи')):
        row(d, b, 60 + k * 70, 'teal', 'pin', t, '•', hl=True)
    veil(b, (w / 2 - 230, 280, w / 2 + 230, 340), (12, 12, 12), 250, 30); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (w / 2 - 200, 310), '3 изменения', 18, 'SemiBold', fill=WH); pill(d, w / 2 + 100, 288, 115, 'Применить', True, 15)
    return b

@sk(4)
def _():  # notifications: normal vs errors, real toast
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for k, (t, s_, hue) in enumerate((('Сообщения', 'обычные новости MayBi', 'blue'), ('Ошибки', 'что-то пошло не так', 'red'))):
        y = 60 + k * 110
        veil(b, (w - 480, y, w - 40, y + 90), (26, 26, 26), 245, 18); d = ImageDraw.Draw(b, 'RGBA')
        tile(b, w - 460, y + 20, 50, hue, 'bell'); d = ImageDraw.Draw(b, 'RGBA'); txt(d, (w - 390, y + 32), t, 18, 'Bold', fill=WH); txt(d, (w - 390, y + 62), s_, 15, fill=L)
    note(d, 'Обычные сообщения и ошибки включаются отдельно; «Windows» — настоящее уведомление', 320, b=b)
    return b

@sk(5)
def _():  # one colour source
    b, d = panel()
    src = ['Тема', 'Стиль острова', 'Стекло', 'Акценты', 'Цвет трека', 'Оттенок обоев']
    for k, t in enumerate(src):
        y = 50 + k * 46
        d.rounded_rectangle((40, y - 18, 260, y + 18), 12, fill=(44, 43, 40, 255)); txt(d, (56, y), t, 15, 'SemiBold')
        d.line((262, y, 520, 190), fill=(242, 160, 124, 160), width=2)
    d.ellipse((520, 140, 620, 240), fill=OR); txt(d, (570, 190), 'один', 16, 'Bold', fill=INK, anchor='mm')
    txt(d, (650, 175), 'Все цвета MayBi', 17, 'SemiBold'); txt(d, (650, 205), 'из одного места', 17, 'SemiBold')
    return b

@sk(6)
def _():  # state survives restart
    b, d = panel()
    for k, (t, hue, g) in enumerate((('Закреплённые окна', 'orange', 'pin'), ('Таймер выключения', 'amber', 'moon'))):
        row(d, b, 80 + k * 80, hue, g, t, 'сохранится')
    note(d, 'После перезапуска MayBi закрепы окон и таймер на месте', 300)
    return b

@sk(7)
def _():  # game mode smooth, admin marked
    b, d = panel()
    txt(d, (40, 44), 'Игровой режим', 22, 'Bold')
    for k, (t, adm) in enumerate((('Остановить лишние службы', True), ('Высокий приоритет игры', False), ('Отключить уведомления', False))):
        row(d, b, 110 + k * 70, 'red', 'play', t, 'toggle')
        if adm: d.rounded_rectangle((470, 110 - 14, 610, 110 + 14), 14, fill=(236, 170, 70, 255)); txt(d, (540, 110), 'нужен админ', 13, 'Bold', fill=INK, anchor='mm')
    note(d, 'Включается без зависания, пункты с правами администратора помечены', 345)
    return b

@sk(8)
def _():  # recording exit, countdown
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (w / 2 - 90, 90, w / 2 + 90, 270), (14, 14, 14), 200, 90); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (w / 2, 180), '5', 80, 'Bold', fill=WH, anchor='mm')
    note(d, 'Обратный отсчёт берёт твоё число секунд; выход во время записи без зависания', 320, b=b)
    return b

@sk(9)
def _():  # everything in Russian
    b, d = panel()
    for k, (a, z) in enumerate((('Hemat', 'Экономно'), ('Maksimal', 'Максимум'), ('Moscow', 'Москва'), ('Pick an app', 'Выбрать программу'))):
        y = 70 + k * 66
        txt(d, (60, y), a, 19, fill=(232, 96, 88, 255)); txt(d, (330, y), '→', 19, fill=G); txt(d, (380, y), z, 19, 'SemiBold', fill=(92, 186, 110, 255))
    note(d, 'Все строки, режимы, города и часы на языке MayBi', 345)
    return b

@sk(10)
def _():  # May Ai name
    b, d = panel()
    put(b, PET, 80, 120, .32); d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((120, 80, 620, 160), 22, fill=(52, 50, 47, 255)); txt(d, (144, 120), 'Привет, я May Ai. Чем помочь?', 19, fill=WH)
    note(d, 'Ассистент везде называет себя May Ai, а не MayBi', 300)
    return b

@sk(11)
def _():  # cursors restored
    b, d = panel()
    P.cursor(d, 140, 120)
    txt(d, (200, 130), 'Курсоры Windows вернутся', 20, 'SemiBold'); txt(d, (200, 165), 'при выходе и удалении MayBi', 18, fill=L)
    note(d, 'Сейчас свои курсоры остаются в системе после удаления', 300)
    return b

@sk(12)
def _():  # less background work
    b, d = panel()
    for k, (t, a, z) in enumerate((('Точка приватности', '1,5 с', 'пауза, когда остров скрыт'), ('Горячие углы', '120 мс', 'реже, когда мышь далеко'), ('Затемнение', '400 мс', 'стоп в паузе'))):
        y = 70 + k * 72
        d.rounded_rectangle((40, y - 28, w - 40, y + 28), 16, fill=(44, 43, 40, 255))
        txt(d, (60, y), t, 18, 'SemiBold'); txt(d, (380, y), a, 17, fill=G); txt(d, (470, y), '→  ' + z, 17, fill=(92, 186, 110, 255))
    note(d, 'Меньше фоновой работы — меньше нагрузка и батарея', 330)
    return b

@sk(13)
def _():  # tray icons in capsule
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (w - 420, 40, w - 40, 200), (20, 20, 20), 240, 22); d = ImageDraw.Draw(b, 'RGBA')
    for k in range(8): tile(b, w - 400 + (k % 4) * 88, 60 + (k // 4) * 66, 50, list(HUES)[k], ['folder', 'grid', 'play', 'brush', 'cup', 'star', 'bell', 'monitor'][k])
    d = ImageDraw.Draw(b, 'RGBA'); note(d, 'В капсуле видны все значки трея, даже запущенные раньше MayBi', 300, b=b)
    return b

@sk(14)
def _():  # tray menu language
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (w - 320, 40, w - 40, 250), (28, 28, 28), 245, 18); d = ImageDraw.Draw(b, 'RGBA')
    for k, t in enumerate(('Настройки', 'Перезапустить', 'Выйти')): txt(d, (w - 296, 80 + k * 50), t, 17, 'SemiBold', fill=WH)
    note(d, 'Меню трея сразу меняет язык вместе с MayBi', 300, b=b)
    return b

@sk(15)
def _():  # focus dim smoother
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (0, 0, w, h), (0, 0, 0), 140, 0)
    b.paste(sky(w, h).crop((250, 70, 650, 290)), (250, 70)); d = ImageDraw.Draw(b, 'RGBA'); win(d, (250, 70, 650, 290), light=True)
    veil(b, (40, 300, 420, 344), (18, 18, 18), 220, 22); d = ImageDraw.Draw(b, 'RGBA'); txt(d, (60, 322), 'Сила затемнения', 16, 'SemiBold', fill=WH); slider(d, 230, 400, 322, .55)
    return b

@sk(16)
def _():  # dock app library
    b, d = panel()
    d.rounded_rectangle((40, 30, w - 40, 84), 18, fill=(46, 45, 42, 255)); txt(d, (70, 57), 'Поиск программ', 18, fill=G)
    for k, t in enumerate(('Игры', 'Работа', 'Медиа')):
        x = 40 + k * 280
        d.rounded_rectangle((x, 110, x + 260, 330), 20, fill=(40, 39, 37, 255)); txt(d, (x + 20, 136), t, 17, 'SemiBold', fill=OR)
        for j in range(4): tile(b, x + 24 + (j % 2) * 110, 170 + (j // 2) * 76, 60, list(HUES)[(j + k * 3) % 9], ['play', 'grid', 'star', 'folder'][j])
        d = ImageDraw.Draw(b, 'RGBA')
    return b

@sk(17)
def _():  # peek cards order
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    put(b, ISL, w / 2, 50, .55)
    for k, t in enumerate(('Музыка', 'Погода', 'Таймер')):
        x = 160 + k * 200
        veil(b, (x, 110 + k * 6, x + 180, 230 + k * 6), (20, 20, 20), 235, 20); d = ImageDraw.Draw(b, 'RGBA')
        txt(d, (x + 20, 140 + k * 6), t, 17, 'SemiBold', fill=WH); txt(d, (x + 160, 140 + k * 6), '⋮⋮', 16, fill=G, anchor='rm')
    note(d, 'Карточки наведения в нужном порядке, ровной колодой', 300, b=b)
    return b

@sk(18)
def _():  # OSD volume island style
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    veil(b, (w / 2 - 200, 40, w / 2 + 200, 100), (14, 14, 14), 245, 30); d = ImageDraw.Draw(b, 'RGBA')
    tile(b, w / 2 - 182, 50, 40, 'amber', 'sound'); d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((w / 2 - 120, 66, w / 2 + 170, 74), 4, fill=(70, 68, 64, 255)); d.rounded_rectangle((w / 2 - 120, 66, w / 2 + 70, 74), 4, fill=WH)
    note(d, 'Громкость и яркость показываются в стиле острова', 300, b=b)
    return b

@sk(19)
def _():  # softer snow/rain
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    import random; random.seed(3)
    for _ in range(120):
        x, y, r = random.randint(0, w), random.randint(0, h), random.choice((2, 3, 4))
        d.ellipse((x - r, y - r, x + r, y + r), fill=(255, 255, 255, random.randint(90, 200)))
    note(d, 'Снег и дождь мягче, с глубиной, и легче для видеокарты', 330, b=b)
    return b

@sk(20)
def _():  # explorer recolor status
    b, d = panel()
    row(d, b, 80, 'blue', 'folder', 'Перекраска Проводника', 'off')
    d.rounded_rectangle((40, 140, w - 40, 230), 16, fill=(58, 46, 38, 255))
    txt(d, (64, 172), 'Работает только на одной сборке Windows.', 18, fill=(255, 210, 180, 255)); txt(d, (64, 204), 'Твоя сборка другая, поэтому переключатель выключен.', 17, fill=L)
    return b

@sk(21)
def _():  # genie smoother
    b = screen_sky(); d = ImageDraw.Draw(b, 'RGBA')
    for k, (x0, y0, x1, y1, a) in enumerate(((260, 40, 640, 220, 245), (330, 150, 570, 260, 170), (400, 240, 500, 300, 100))):
        veil(b, (x0, y0, x1, y1), (36, 36, 38), a, 14)
    dockbar(b, 300, x0=230) if False else None
    note(d, 'Сворачивание окна в док «джинном» — плавнее и без рывков', 345, b=b)
    return b

R10 = [
 ('Исправить то, что заметно', [
  ('Капля таймера выключения', 'Капля таймера снова видна рядом с островом.', 'Карта: капля закрывается, когда открыты инструменты (PowerCountdownDrop).'),
  ('Текст песни по выключателю', 'Если текст песни выключен, закрытый остров его не грузит; выбранный источник помнится.', 'Карта: ClosedLyrics.cs грузит в обход LyricsEnabled.'),
  ('Все правки через «Применить»', 'Закрепы дока, карточки виджетов, опции записи и экран блокировки тоже идут через счётчик изменений и «Отменить».', 'Карта: часть правок пишется мимо черновика.'),
  ('Сообщения отдельно от ошибок', 'Обычные сообщения MayBi и ошибки выключаются отдельно; «Windows» — настоящее уведомление, а не пузырь трея.', 'Карта: App.Notify всегда шлёт вид failure.'),
  ('Закрепы и таймер после перезапуска', 'Закреплённые окна и таймер выключения сохраняются после перезапуска.', 'Карта: эти состояния живут только в памяти.'),
  ('Игровой режим без зависаний', 'Включается без подвисания, пункты с правами администратора помечены, а не пропускаются молча.', 'Карта: остановка служб держит интерфейс до 10 с.'),
  ('Запись: отсчёт и выход', 'Обратный отсчёт берёт выбранное число секунд; выход во время записи без зависания.', 'Карта: отсчёт всегда 3 с, выход держит интерфейс до 35 с.'),
  ('Всё на языке MayBi', 'Строки виджетов, выбор программ, города погоды, режимы «Экономно» и «Максимум», часы — по-русски.', 'Карта: строки мимо локализации.'),
  ('May Ai называет себя May Ai', 'Ассистент везде называет себя May Ai.', 'Карта: в подсказке модели «Your name is MayBi».'),
  ('Курсоры возвращаются', 'При выходе и удалении MayBi курсоры Windows возвращаются.', 'Карта: курсоры остаются в реестре.'),
  ('Меньше фоновой работы', 'Точка приватности, горячие углы, затемнение и обои проверяют реже, когда не нужны.', 'Карта: опросы по таймеру даже в паузе.'),
  ('Все значки трея в капсуле', 'Капсула видит значки, запущенные раньше MayBi.', 'Карта: MayFinderTrayView не видит ранние значки.'),
  ('Язык меню трея', 'Меню трея сразу меняет язык вместе с MayBi.', 'Карта: меню трея не пересоздаётся.')]),
 ('Улучшить то, что есть', [
  ('Затемнение вокруг окна', 'Плавнее появляется, сила затемнения ползунком.', 'Карта: затемнение есть (FocusDimDisplay).'),
  ('Библиотека программ дока', 'Категории карточками, поиск сверху, крупные значки.', 'Карта: библиотека с категориями есть (Ctrl + Alt + L).'),
  ('Карточки наведения острова', 'Порядок карточек меняется перетаскиванием, колода ровнее.', 'Карта: колода PeekCarousel есть.'),
  ('Громкость и яркость', 'Всплывающий показ громкости и яркости в стиле острова.', 'Карта: VolumeIndicatorWindow есть.'),
  ('Снег и дождь', 'Частицы мягче и с глубиной, меньше нагрузка.', 'Карта: эффекты погоды есть.'),
  ('Честная перекраска Проводника', 'Если сборка Windows не подходит, строка выключена и объясняет почему.', 'Карта: работает только на одной сборке.'),
  ('Плавный «джинн»', 'Сворачивание окна в док плавнее и без рывков.', 'Карта: «джинн» в доке есть.')]),
]
