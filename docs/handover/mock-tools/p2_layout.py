"""Page 1 «Положение и размер», second pass: every accepted decision of the plan (21 Dec)."""
import sys
sys.path.insert(0, '/home/user/mock')
import pg, pg2
from pg2 import page, sheet, pill_slider
from common import R, D
from gfx import TEXT, TEXT2, MUTED, acc, acc_ink
from PIL import Image, ImageDraw, ImageFont
import p_layout as old

TABS = old.TABS
CR = old.CR
F = '/usr/share/fonts/opentype/inter/Inter-SemiBold.otf'


def places(c, x, y, w):
    """M2: place as three small screens instead of a list."""
    sw, sh, gap = 150, 86, 16
    for i, (lab, fx) in enumerate((('Слева', .16), ('По центру', .5), ('Справа', .84))):
        sx = x + i * (sw + gap)
        sel = i == 1
        c.rect(sx, y, sw, sh, 12, fill=(52, 62, 78), outline=acc() if sel else (70, 72, 78), width=2 if sel else 1)
        c.rect(sx + sw * fx - 22, y + 4, 44, 10, 5, fill=(14, 14, 14))
        c.rect(sx + 30, y + sh - 16, sw - 60, 8, 4, fill=(36, 40, 50))
        c.text(sx + sw / 2, y + sh + 16, lab, 12.5, 'SemiBold' if sel else 'Medium', TEXT if sel else TEXT2, 'mm')
    c.text(x + 3 * (sw + gap) + 6, y + 30, 'Точнее: вкладка «Перемещение»', 12, 'Medium', MUTED, 'lm')
    c.text(x + 3 * (sw + gap) + 6, y + 52, 'или тяни остров на превью', 12, 'Medium', MUTED, 'lm')
    return sh + 34


def shapes(c, x, y, w):
    """K7.8: island shape."""
    tw_, th_, gap = 170, 92, 14
    for i, (lab, kind) in enumerate((('Таблетка', 'pill'), ('Капля от края', 'drop'), ('Тонкая полоска', 'bar'))):
        tx = x + i * (tw_ + gap)
        sel = i == 1
        c.rect(tx, y, tw_, th_, 18, fill=(44, 43, 40), outline=acc() if sel else (60, 59, 56), width=2 if sel else 1)
        c.rect(tx + 10, y + 10, tw_ - 20, 6, 3, fill=(70, 78, 92))
        cx = tx + tw_ / 2
        if kind == 'pill':
            c.rect(cx - 48, y + 32, 96, 26, 13, fill=(12, 12, 12))
        elif kind == 'drop':
            c.rect(cx - 52, y + 16, 104, 34, 14, fill=(12, 12, 12))
            c.rect(cx - 52, y + 16, 104, 14, 0, fill=(12, 12, 12))
            c.ell(cx - 62, y + 12, 12, 12, fill=(44, 43, 40)); c.ell(cx + 50, y + 12, 12, 12, fill=(44, 43, 40))
        else:
            c.rect(cx - 56, y + 18, 112, 6, 3, fill=(12, 12, 12))
        c.text(cx, y + th_ - 16, lab, 12, 'SemiBold' if sel else 'Medium', TEXT if sel else TEXT2, 'mm')
    return th_ + 8


def honest(c, x, y, w):
    """K11.14: the hover width slider shows where cards stop changing."""
    sw = w - 20
    c.rect(x, y + 6, sw, 30, 15, fill=(48, 46, 43))
    z = .42
    for k in range(0, int(sw * z), 9):
        c.line([(x + k + 4, y + 34), (x + k + 14, y + 8)], (70, 67, 62), 1)
    c.rect(x + sw * z, y + 6, sw * (.62 - z), 30, 0, fill=(110, 80, 66))
    c.rect(x + sw * .62 - 7, y + 12, 3, 18, 1.5, fill=(255, 255, 255))
    c.rect(x + sw * z - 1, y, 2, 42, 1, fill=acc())
    c.text(x + 10, y + 56, 'До 300 пкс карточки уже не сужаются', 12, 'Medium', MUTED, 'lm')
    c.text(x + sw, y + 56, '350 пкс', 12.5, 'SemiBold', TEXT, 'rm')
    return 72


def tab(i):
    if i == 0:
        pg.GLYPHS['Island size preset'] = 'fit-frame'
        return [dict(k='card', t='Размер', items=[
                    dict(k='seg', id='Island size preset', t='Готовый размер', s='Один выбор ставит ширину, высоту и радиус сразу.', n=1,
                         o=['Узкий', 'Обычный', 'Широкий', 'Свой'], sel='Обычный'),
                    dict(k='dials', n=2, d=[D('Ширина свёрнутого островка', 'Можно потянуть за боковую ручку на превью.', .42, '228', 'пкс', True),
                                           D('Высота свёрнутого островка', 'Или за нижнюю ручку.', .3, '32', 'пкс')]),
                    R('slider', 'Радиус угла', 'Скругляет нижние углы. Верх остаётся у края экрана.', n=3, f=.42, v='20 пкс', changed=True, df=.5),
                    R('block', 'Форма острова', 'Как остров выходит из края экрана.', n=4, ident='Island shape', g='fit-frame', draw=shapes, new=True)]),
                dict(k='card', t='Место', items=[
                    R('block', 'Где стоит остров', 'Клик по экрану ставит остров туда.', n=5, ident='Island place', g='screen', draw=places),
                    R('action', 'Показать на моём экране', 'Остров на 3 секунды встаёт на настоящий экран с новым размером.', n=6, v='Показать', g='screen', hl=True)]),
                dict(k='card', t='На острове', items=[
                    R('toggle', 'Индикатор камеры и микрофона', 'Точка видна и в закрытом острове, и в открытой панели.', n=7, on=True),
                    R('toggle', 'Показывать для микрофона', 'Точка загорается и для одного микрофона.', on=True),
                    R('seg', 'Положение часов', 'Авто: часы уходят в сторону, когда в острове музыка или таймер.', n=8,
                      o=['Авто', 'Слева', 'По центру', 'Справа'], sel='Авто')]),
                dict(k='reset')]
    if i == 2:
        return [dict(k='card', t='При наведении', items=[
                    R('block', 'Ширина при наведении', 'Полоска показывает, где карточки перестают меняться.', n=1, ident='Hover width', g='fit-frame', draw=honest),
                    R('slider', 'Высота при наведении', 'Клик открывает полную панель.', f=.35, v='192 пкс', df=.35)]),
                dict(k='reset')]
    items = old.tab(i)
    return [dict(k='card', t=None, items=[it for it in items if it['k'] != 'reset']), dict(k='reset')]


def frame(pv):
    """M1: a thin outline that follows the island, handles only on the sides and at the bottom, the size in a capsule."""
    d = ImageDraw.Draw(pv, 'RGBA')
    d.rounded_rectangle((18, 18, 540, 84), 30, fill=(28, 34, 44, 255))
    f = ImageFont.truetype(F, 24)
    d.ellipse((40, 44, 52, 56), fill=(242, 160, 124, 255))
    d.text((66, 50), 'Ширина закрытого острова  ·  228 пкс', font=f, fill=(240, 240, 240, 255), anchor='lm')
    o = (242, 160, 124, 255)
    x0, y0, x1, y1 = 540, 88, 1274, 210
    d.line((x0, y0, x0, y1 - 40), fill=o, width=3); d.line((x1, y0, x1, y1 - 40), fill=o, width=3)
    d.arc((x0, y1 - 80, x0 + 80, y1), 90, 180, fill=o, width=3); d.arc((x1 - 80, y1 - 80, x1, y1), 0, 90, fill=o, width=3)
    d.line((x0 + 40, y1, x1 - 40, y1), fill=o, width=3)
    for (hx, hy, hw, hh) in ((x0 - 7, 130, 14, 40), (x1 - 7, 130, 14, 40), (887, y1 - 7, 40, 14)):
        d.rounded_rectangle((hx, hy, hx + hw, hy + hh), 7, fill=(255, 255, 255, 255), outline=o, width=3)
    t = '228 × 32 пкс'
    tw = d.textlength(t, font=f)
    cx, cy = 907, 252
    d.rounded_rectangle((cx - tw / 2 - 18, cy - 22, cx + tw / 2 + 18, cy + 22), 22, fill=(20, 20, 20, 225), outline=o, width=2)
    d.text((cx, cy), t, font=f, fill=o, anchor='mm')
    return pv


LAB = [None, 'Открытая панель · авторазмер', 'Ширина при наведении · 350 пкс', 'Монитор острова · основной', 'Край экрана · сверху', 'Маркеры перемещения']


def render(i):
    pg2.GLYPHS.update(pg.GLYPHS)
    return page(sidebar='Layout.jpg', crumbs=CR, title='Положение и размер', title_badge_from='Layout.jpg',
                tabs=TABS, tab=TABS[i], items=tab(i), preview=old.SHOT[i], preview_edit=frame if i == 0 else pg2.relabel(LAB[i]),
                changes=2 if i == 0 else 0, side_dots=(200,), tip=None, tab_keys=True)


NOTES = [
    (1, 'Готовый размер', '«Узкий», «Обычный» и «Широкий» сразу ставят ширину, высоту и радиус. Ручная правка любой из них переводит выбор на «Свой».'),
    (2, 'Размер закрытого острова', 'Две дуги: ширина 160–420 пкс и высота 24–48 пкс, колесо меняет на 1, Shift на 5. На превью вокруг острова тонкая рамка по его форме: боковые ручки меняют ширину, нижняя высоту, размер виден в капсуле под островом (М1).'),
    (3, 'Радиус угла', 'Скругляет только нижние углы. Серая засечка на ползунке — стандартное значение, двойной клик возвращает к нему (И3). Изменённая строка: точка у названия и круглая стрелка «вернуть как было».'),
    (4, 'Форма острова', 'Таблетка, капля от края экрана или тонкая полоска (К7.8). Метка «Новое» синяя и уходит после первого открытия страницы (Н2).'),
    (5, 'Где стоит остров', 'Три маленьких экрана вместо списка (М2). Точное место — во вкладке «Перемещение» или перетаскиванием на превью.'),
    (6, 'Показать на моём экране', 'Ставит остров с новыми размерами на настоящий экран на 3 секунды, ещё до «Применить». На строке под мышью мягкая подсветка и звёздочка «в избранное» (К8.5, У1).'),
    (7, 'Индикатор камеры и микрофона', 'Точка видна и в закрытом острове, и при наведении, и в открытой панели (К13.14).'),
    (8, 'Положение часов', '«Авто» держит часы по центру и отодвигает их, когда в острове музыка, текст песни, таймер или уведомление.'),
    (9, 'Общее для всех страниц', 'Строки собраны в карточки по смыслу с подписями акцентом (К8.6, К8.2). Вверху «Простые / Все» (Ф4), булавка «поверх окон» (И32), монитор (И30). Превью скруглено, с мягкой виньеткой (К8.7), внизу переключатель тёмных и светлых обоев (И2). Счётчик, «Следующее ↓», «Отменить» и «Применить» в плавающей капсуле по центру (К9.23, И4). Переключатели крупнее (К8.4), прокрутка тонкая (К9.24).'),
]

if __name__ == '__main__':
    imgs = [render(i) for i in range(6)]
    out = sheet('Положение и размер · версия 2', ['Все решения плана для этой страницы и общие решения окна настроек в одном макете.',
                                                 'Главная вкладка целиком, остальные ниже. Номера на строках объясняются в «Как работает».'],
                imgs[0], NOTES, imgs[1:])
    out.save('/home/claude/mk/v2-01-layout.png')
    print(out.size)
