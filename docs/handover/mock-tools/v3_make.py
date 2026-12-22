import sys
sys.path.insert(0, '/home/user/mock')
from PIL import Image, ImageDraw, ImageFilter
import gfx
from gfx import C, TEXT, TEXT2, MUTED, PANE, SURF, WALL, acc, glass, shadow, cover, rounded_mask, app_icon, render_mode, set_accent, PAL, fnt, S, mix
import v3
from v3 import page, DOCK_ITEMS, caption, gauge_card, toggle, tabs_quiet, segmented, round_btn, cursor, glass_chip, dashed_rrect
from icons3 import badge, thumb, row_icon

OUT = sys.argv[1]


def save(img, name):
    img.save(f'{OUT}/{name}')
    print(name, img.size)


# 1. page
c = page(items=DOCK_ITEMS, st={'focus': 'size', 'label': 'Размер значков', 'size_label': '40 пкс'}, ph=250)
save(caption(c.final(), '1. Страница MayDock',
             'Тихие вкладки, ползунок шире и −/+ по бокам, новые значки в каталоге и у каждой строки, пресеты рядом с выбором монитора.',
             'Док в превью нарисован заново: значки и точки запущенных всегда внутри панели, рамка фокуса ровно по значку.'),
     'v3-1-page.png')

# 2. hover
c = page(items=DOCK_ITEMS, scroll=138, ph=200,
         st={'focus': 'shape', 'seg_hover': 'Круг', 'shape': 'circle', 'label': 'Наведено: Круг · клик выберет', 'hover_chip': True})
save(caption(c.final(), '2. Превью по наведению',
             'Навёл на «Круг»: превью сразу показывает круглые значки (плавный переход 180 мс). Убрал курсор: вернулось как было. Клик выбирает.',
             'Строки без переключателя работают так же: навёл на строку, превью показывает её настройку.'),
     'v3-2-hover.png')

# 3. slider storyboard
data = ('size', 'Размер значков', 'Общий размер всех значков на панели', 0.40, '40', 'пкс')
cw_ = 579
pad = 24
W_ = cw_ * 2 + pad * 3
H_ = (132 + 44) * 2 + pad + 20
k = C(W_, H_, 1.0, bg=(26, 26, 25))
frames = [('Покой', 'rest', data, None),
          ('Навёл: колёсико меняет на 1, Shift + колёсико на 5', 'hover', data, None),
          ('Тяну: шарик растёт, искры бегут к нему, число прокручивается', 'drag', ('size', 'Размер значков', 'Общий размер всех значков на панели', 0.46, '44', 'пкс'), '43'),
          ('Крутил страницу и проехал над ползунком: значение не меняется', 'rest', data, None)]
for i, (lab, stt, dd, old) in enumerate(frames):
    x = pad + (i % 2) * (cw_ + pad)
    y = 20 + (i // 2) * (132 + 44 + pad)
    k.text(x, y + 8, f'{i + 1}. {lab}', 13, 'SemiBold', TEXT)
    gx, gy, rad = gauge_card(k, x, y + 30, cw_, dd, stt, sel=stt != 'rest', st={'old_value': old})
    if stt == 'hover':
        cursor(k, gx + 20, gy + 18)
    if stt == 'drag':
        cursor(k, gx + 30, gy - 44)
    if i == 3:
        cursor(k, gx - 6, gy + 6)
save(caption(k.final(), '3. Ползунок: колёсико, защита и анимация',
             'Колёсико работает, когда курсор постоял на ползунке 0,3 с или после клика по нему. Если страница уже крутится, колёсико остаётся у страницы.',
             'Отпустил: шарик мягко пружинит на место, на краю шкалы край дуги коротко вспыхивает.'),
     'v3-3-slider.png')

# 4. preview resize storyboard
f1 = page(items=DOCK_ITEMS, ph=250, st={'focus': 'size', 'label': 'Размер значков'}).final()
f2 = page(items=DOCK_ITEMS, ph=180, scroll=120, st={'focus': 'shape', 'label': 'Форма значков'}).final()
f3 = page(items=DOCK_ITEMS, ph=118, scroll=270, st={'focus': 'magnify', 'magnify': 2, 'hit': True, 'label': 'Увеличение при наведении'}).final()
sc = 0.5
fw, fh = int(1230 * sc), int(750 * sc)
gap = 40
canvas = Image.new('RGB', (fw * 3 + gap * 4, fh + 70), (16, 16, 15))
d = ImageDraw.Draw(canvas)
labs = ['Вверху страницы: превью высокое', 'Листаю: превью плавно ужимается', 'Внизу: полоса, док всё равно виден целиком']
for i, f in enumerate([f1, f2, f3]):
    x = gap + i * (fw + gap)
    canvas.paste(f.resize((fw, fh), Image.LANCZOS), (x, 50))
    d.text((x, 26), labs[i], font=fnt('SemiBold', 15), fill=TEXT, anchor='lm')
    if i < 2:
        ax = x + fw + 8
        d.line((ax, 50 + fh / 2, ax + gap - 16, 50 + fh / 2), fill=gfx.acc(), width=3)
        d.polygon([(ax + gap - 12, 50 + fh / 2), (ax + gap - 22, 50 + fh / 2 - 7), (ax + gap - 22, 50 + fh / 2 + 7)], fill=gfx.acc())
save(caption(canvas, '4. Превью меняет высоту плавно',
             'Высота меняется за 220 мс с мягким замедлением, док держится по центру и не обрезается. На третьем кадре видна зона нажатия переключателя.'),
     'v3-4-preview-resize.png')

# 5. window settings with live window preview
mini = page(items=DOCK_ITEMS, ph=250, st={'focus': 'size', 'label': 'Размер значков'}).final()


def window_preview(c, x, y, w, h, st):
    pw, ph = c.p(w), c.p(h)
    bg = cover(WALL, pw, ph, 0.5, 0.45)
    c.img.paste(bg, (c.p(x), c.p(y)), rounded_mask(pw, ph, c.p(14)))
    sub = C(w, h, c.z)
    sub.img = c.img.crop((c.p(x), c.p(y), c.p(x + w), c.p(y + h)))
    sub.d = ImageDraw.Draw(sub.img, 'RGBA')
    ws = 0.52
    mw, mh = 1230 * ws, 750 * ws
    mx, my = (w - mw) / 2 + 80, 24
    shadow(sub, mx, my, mw, mh, 10, alpha=140, blur=14, dy=8)
    region = sub.img.crop((sub.p(mx), sub.p(my), sub.p(mx + mw), sub.p(my + mh))).filter(ImageFilter.GaussianBlur(sub.p(18)))
    win = mini.resize((sub.p(mw), sub.p(mh)), Image.LANCZOS)
    op = st.get('opacity', 0.2)
    win = Image.blend(win, region.resize(win.size), op)
    sub.img.paste(win, (sub.p(mx), sub.p(my)), rounded_mask(win.width, win.height, sub.p(10)))
    sub.d.rounded_rectangle(sub.box(mx, my, mw, mh), sub.p(10), outline=(255, 255, 255, 60), width=max(1, sub.p(1)))
    sub.img.putalpha(rounded_mask(pw, ph, c.p(14)))
    c.img.paste(sub.img, (c.p(x), c.p(y)), sub.img)
    glass_chip(c, x + 12, y + 12, st.get('label', ''), dashed=st.get('hover_chip', False))
    v3.toolbar(c, x + w - 12, y + 12)


WINDOW_ITEMS = [
    ('pair', ('scale', 'Масштаб содержимого', 'Шрифты, значки и отступы внутри окна. Само окно не меняется', 0.35, '100', '%'),
             ('opacity', 'Прозрачность окна', 'Насколько видно рабочий стол под окном', 0.3, '30', '%')),
    ('seg', 'density', 'Плотность строк', None, ['Просторно', 'Обычно', 'Компактно'], 'Обычно'),
    ('toggle', 'wheel', 'Масштаб по Ctrl и колёсику', 'Ctrl + 0 возвращает 100 %', True, None),
    ('seg', 'prevmode', 'Превью настроек', None, ['Само подстраивается', 'Всегда большое', 'Скрыто'], 'Само подстраивается'),
    ('seg', 'colormode', 'Цвет значков в доке и виджетах', None, ['Цветные', 'Под акцент', 'Приглушённые'], 'Цветные'),
]
c = page(open_group='appearance', active='window', crumbs=('Оформление', 'Окно настроек'), title='Окно настроек',
         title_badge='appearance', tabs=('Размер и вид', 'Поведение'), tab='Размер и вид', ph=300,
         items=WINDOW_ITEMS, preview_fn=window_preview,
         st={'focus': 'opacity', 'gauge_state': 'hover', 'label': 'Прозрачность окна · 30 %', 'opacity': 0.3})
save(caption(c.final(), '5. Окно настроек: в превью само окно',
             'Превью показывает это же окно поверх обоев. Навёл на «Прозрачность»: окно в превью сразу становится прозрачнее.',
             'Масштаб и плотность строк тоже видны прямо на уменьшенном окне.'),
     'v3-5-window-settings.png')

# 6. glass, color modes, accents
W6, H6 = 1230, 820
k = C(W6, H6, 1.0, bg=(26, 26, 25))
px, py, pw_, ph_ = 24, 46, 1182, 380
k.text(px, 24, 'Стекло как на твоих фото: сильно размытый фон, светлая кромка сверху, мягкая тень', 14, 'SemiBold')
bg = cover(WALL, k.p(pw_), k.p(ph_), 0.5, 0.5)
k.img.paste(bg, (k.p(px), k.p(py)), rounded_mask(bg.width, bg.height, k.p(16)))
# island + glass capsule
k.rect(px + pw_ / 2 - 70, py + 14, 140, 34, 17, fill=(8, 8, 10))
k.ell(px + pw_ / 2 + 42, py + 24, 14, 14, fill=(120, 230, 160))
glass(k, px + pw_ / 2 + 84, py + 12, 200, 38, 19, blur=16, light=.12)
k.paste(app_icon('music', 64, 'round'), px + pw_ / 2 + 92, py + 18, 26, 26)
k.text(px + pw_ / 2 + 126, py + 25, 'Сейчас играет', 11.5, 'SemiBold')
k.text(px + pw_ / 2 + 126, py + 40, 'Ночной город', 10.5, 'Regular', (235, 235, 235))
# weather widget
wx, wy, ww, wh = px + 40, py + 70, 230, 280
glass(k, wx, wy, ww, wh, 34, blur=18, light=.14, sheen=.2)
k.text(wx + ww / 2, wy + 36, 'Душанбе', 22, 'SemiBold', (255, 255, 255), 'mm')
k.text(wx + ww / 2, wy + 64, 'Сегодня', 14, 'Medium', (240, 240, 240), 'mm')
k.ell(wx + ww / 2 - 6, wy + 88, 54, 54, fill=(255, 205, 90))
k.ell(wx + ww / 2 - 46, wy + 106, 70, 46, fill=(245, 245, 250)); k.ell(wx + ww / 2 - 20, wy + 96, 60, 56, fill=(250, 250, 252))
k.text(wx + ww / 2, wy + 186, '21°', 40, 'SemiBold', (255, 255, 255), 'mm')
k.text(wx + ww / 2, wy + 222, 'Облачно', 15, 'Medium', (245, 245, 245), 'mm')
for i, t in enumerate(['4 км/ч', '45 %', '56 %']):
    k.text(wx + 44 + i * 72, wy + 254, t, 13, 'Medium', (245, 245, 245), 'mm')
# tiles
tx, ty_ = px + pw_ - 40 - 300, py + 70
for i in range(2):
    for j in range(2):
        x_ = tx + j * 156; y_ = ty_ + i * 132
        glass(k, x_, y_, 144, 120, 26, blur=16, light=.12)
labels = [('ПЯТНИЦА', '30', 'Кофе в 9:40'), ('ДУШАНБЕ', '22°', 'Облачно')]
for j, (a, b, cc) in enumerate(labels):
    x_ = tx + j * 156
    k.text(x_ + 16, ty_ + 22, a, 10.5, 'Medium', (235, 235, 240))
    k.text(x_ + 16, ty_ + 56, b, 30, 'SemiBold', (255, 255, 255))
    k.text(x_ + 16, ty_ + 96, cc, 12, 'Medium', (240, 240, 245))
for j in range(2):
    x_ = tx + j * 156; y_ = ty_ + 132
    for q in range(2):
        for r in range(2):
            cx_, cy_ = x_ + 40 + q * 64, y_ + 32 + r * 56
            glass(k, cx_ - 22, cy_ - 22, 44, 44, 22, blur=8, light=.16, drop=False)
            k.ell(cx_ - 5, cy_ - 5, 10, 10, fill=(255, 255, 255))
# dock
from v3 import dock
sub = C(pw_, ph_, 1.0); sub.img = k.img.crop((k.p(px), k.p(py), k.p(px + pw_), k.p(py + ph_))); sub.d = ImageDraw.Draw(sub.img, 'RGBA')
dock(sub, 0, 0, pw_, ph_, {'icon': 40})
sub.img.putalpha(rounded_mask(sub.img.width, sub.img.height, k.p(16)))
k.img.paste(sub.img, (k.p(px), k.p(py)), sub.img)
# color modes
y2 = py + ph_ + 40
k.text(px, y2, 'Цвет значков (идея из твоей последней картинки): цветные, под акцент палитры, приглушённые', 14, 'SemiBold')
names = [('Цветные', 'full'), ('Под акцент', 'mono'), ('Приглушённые', 'desat')]
bw = (pw_ - 2 * 16) / 3
for i, (nm, mode) in enumerate(names):
    x_ = px + i * (bw + 16)
    bgi = cover(WALL, k.p(bw), k.p(120), 0.5, 0.75)
    k.img.paste(bgi, (k.p(x_), k.p(y2 + 22)), rounded_mask(bgi.width, bgi.height, k.p(12)))
    sub = C(bw, 120, 1.0); sub.img = k.img.crop((k.p(x_), k.p(y2 + 22), k.p(x_ + bw), k.p(y2 + 142))); sub.d = ImageDraw.Draw(sub.img, 'RGBA')
    dock(sub, 0, 0, bw, 120 + 6, {'icon': 30, 'gap': 6, 'render': mode})
    sub.img.putalpha(rounded_mask(sub.img.width, sub.img.height, k.p(12)))
    k.img.paste(sub.img, (k.p(x_), k.p(y2 + 22)), sub.img)
    glass_chip(k, x_ + 10, y2 + 32, nm, dot=mode == 'mono', size=11.5, h=24)
# accents
y3 = y2 + 170
k.text(px, y3, 'Акцент берётся из палитры: меняется везде сразу, и в доке под акцент тоже', 14, 'SemiBold')
for i, (nm, col) in enumerate([('Персик', PAL['peach']), ('Мята', PAL['mint']), ('Фиалка', PAL['violet'])]):
    set_accent(col)
    x_ = px + i * (bw + 16)
    k.rect(x_, y3 + 20, bw, 150, 14, fill=SURF, outline=(50, 49, 46))
    tabs_quiet(k, x_ + 16, y3 + 42, ('Внешний вид', 'Содержимое'), 'Внешний вид', bw - 32)
    v3.arc_gauge(k, x_ + 60, y3 + 118, 34, 0.55, '55', '%', thick=7)
    toggle(k, x_ + 120, y3 + 98, True)
    k.rect(x_ + 120, y3 + 122, 112, 30, 9, fill=acc())
    k.text(x_ + 176, y3 + 137, 'Применить', 12.5, 'SemiBold', gfx.acc_ink(), 'mm')
    for q in range(3):
        ic = render_mode(app_icon(['web', 'music', 'files'][q], 64, 'round'), 'mono')
        k.paste(ic, x_ + 250 + q * 34, y3 + 92, 28, 28)
    k.text(x_ + bw - 16, y3 + 42, nm, 12.5, 'Medium', TEXT2, 'rm')
set_accent(PAL['peach'])
save(caption(k.final(), '6. Стекло и цвета',
             'Стекло только там, где под ним картинка: док, капсулы, виджеты, превью. Панели настроек остаются сплошными, чтобы текст читался.'),
     'v3-6-glass-colors.png')

# 7. icons sheet
k = C(1230, 430, 1.0, bg=(25, 25, 24))
k.text(24, 26, 'Значки разделов', 14, 'SemiBold')
names = [('home', 'Главная'), ('island', 'Остров'), ('panels', 'Панели'), ('appearance', 'Оформление'), ('desktop', 'Рабочий стол'),
         ('widgets', 'Виджеты'), ('sound', 'Звук'), ('ai', 'May Ai'), ('windows', 'Windows'), ('app', 'Приложение')]
for i, (key, nm) in enumerate(names):
    x = 24 + i * 118
    k.paste(badge(key, 160), x + 20, 46, 64, 64)
    k.text(x + 52, 126, nm, 12, 'Medium', TEXT2, 'mm')
k.text(24, 166, 'Картинки подстраниц (шире, чётче)', 14, 'SemiBold')
th = [('start', 'Пуск MayBi'), ('dock', 'MayDock'), ('stage', 'MayStage'), ('finder', 'MayFinder'),
      ('theme', 'Тема и цвета'), ('motion', 'Анимации'), ('glow', 'Свечение'), ('window', 'Окно настроек')]
for i, (key, nm) in enumerate(th):
    x = 24 + i * 148
    k.paste(thumb(key, 240, 156), x, 184, 120, 78)
    k.text(x + 60, 276, nm, 12, 'Medium', TEXT2, 'mm')
k.text(24, 316, 'Значки строк: у каждой настройки свой', 14, 'SemiBold')
rows = [('size', 'Размер'), ('spacing', 'Интервал'), ('shape', 'Форма'), ('labels', 'Подписи'), ('magnify', 'Увеличение'),
        ('indicator', 'Индикатор'), ('bg', 'Фон'), ('winprev', 'Превью окон'), ('more', 'Ещё'), ('scale', 'Масштаб'),
        ('opacity', 'Прозрачность'), ('density', 'Плотность'), ('wheel', 'Колёсико'), ('colormode', 'Цвет значков')]
for i, (key, nm) in enumerate(rows):
    x = 24 + i * 84
    k.paste(row_icon(key, 96), x + 20, 336, 40, 40)
    k.text(x + 40, 392, nm, 11, 'Medium', TEXT2, 'mm')
save(caption(k.final(), '7. Все новые значки вблизи',
             'Каждый значок рисуется вектором, чтобы был чётким при любом масштабе. Значок приложения слева вверху берётся из большого файла, без лесенки.'),
     'v3-7-icons.png')
