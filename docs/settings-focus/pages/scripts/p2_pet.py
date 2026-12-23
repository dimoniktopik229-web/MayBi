"""Page 4 «Питомец острова» as one «Примерочная» (decisions of 20–21 Dec): big Iskra, square tiles around her."""
import sys
sys.path.insert(0, '/home/user/mock')
import pg, pg2
from pg2 import page, sheet
from common import R, D
from gfx import TEXT, TEXT2, MUTED, acc, acc_ink, mix, rounded_mask, vgrad
from PIL import Image, ImageDraw, ImageFilter
import previews as P
import p_pet_vars as V

CR = ('Остров и капсулы', 'Питомец острова')
SB = 'IslandPet.jpg'
SECTIONS = [('Персонаж', 'sparkles'), ('Аксессуары', 'brush'), ('Реакции', 'heart'), ('Сон', 'sleep'), ('Сценки', 'play')]
HUE = {'Персонаж': (150, 110, 230), 'Аксессуары': (236, 150, 90), 'Реакции': (232, 96, 120), 'Сон': (78, 120, 220), 'Сценки': (52, 176, 170)}


def char_art(kind, s=120):
    """Fix: the «Оригинальный», «Кот» and «Призрак» tiles were empty; each gets its own drawing."""
    im = Image.new('RGBA', (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    if kind == 'orig':
        d.rounded_rectangle((s * .22, s * .2, s * .78, s * .8), int(s * .16), fill=(40, 40, 44, 255), outline=(90, 90, 96, 255), width=3)
        d.rounded_rectangle((s * .3, s * .32, s * .7, s * .62), int(s * .08), fill=(14, 14, 16, 255))
        d.ellipse((s * .38, s * .42, s * .45, s * .5), fill=(236, 200, 90, 255)); d.ellipse((s * .55, s * .42, s * .62, s * .5), fill=(236, 200, 90, 255))
    elif kind == 'cat':
        d.polygon([(s * .24, s * .36), (s * .3, s * .14), (s * .44, s * .3)], fill=(230, 160, 100, 255))
        d.polygon([(s * .76, s * .36), (s * .7, s * .14), (s * .56, s * .3)], fill=(230, 160, 100, 255))
        d.ellipse((s * .2, s * .24, s * .8, s * .8), fill=(230, 160, 100, 255))
        d.ellipse((s * .36, s * .44, s * .44, s * .54), fill=(30, 30, 30, 255)); d.ellipse((s * .56, s * .44, s * .64, s * .54), fill=(30, 30, 30, 255))
        d.polygon([(s * .47, s * .6), (s * .53, s * .6), (s * .5, s * .64)], fill=(240, 120, 130, 255))
    else:
        d.rounded_rectangle((s * .26, s * .16, s * .74, s * .78), int(s * .24), fill=(232, 236, 244, 255))
        for k in range(3):
            d.ellipse((s * (.26 + k * .16), s * .7, s * (.42 + k * .16), s * .84), fill=(232, 236, 244, 255))
        d.ellipse((s * .38, s * .38, s * .45, s * .48), fill=(40, 40, 60, 255)); d.ellipse((s * .55, s * .38, s * .62, s * .48), fill=(40, 40, 60, 255))
    return im


def stage_img(c, w, h, accessory=True):
    st = vgrad(int(w * c.k), int(h * c.k), (46, 42, 50), (24, 23, 26)).convert('RGBA')
    g = Image.new('RGBA', st.size, (0, 0, 0, 0))
    gd = ImageDraw.Draw(g)
    gd.ellipse((st.width * .12, st.height * .12, st.width * .88, st.height * .82), fill=(242, 160, 124, 70))
    st.alpha_composite(g.filter(ImageFilter.GaussianBlur(int(40 * c.k / 2))))
    pet = V.pet_cut(4)
    k = (h * .62 * c.k) / pet.height
    pet = pet.resize((int(pet.width * k), int(pet.height * k)), Image.NEAREST)
    px_, py_ = (st.width - pet.width) // 2, int(st.height * .16)
    sh = Image.new('RGBA', st.size, (0, 0, 0, 0))  # K8.21: a soft shadow under Iskra
    ImageDraw.Draw(sh).ellipse((px_ + pet.width * .12, py_ + pet.height * .9, px_ + pet.width * .88, py_ + pet.height * 1.02), fill=(0, 0, 0, 150))
    st.alpha_composite(sh.filter(ImageFilter.GaussianBlur(int(8 * c.k))))
    st.alpha_composite(pet, (px_, py_))
    st.putalpha(rounded_mask(st.width, st.height, int(22 * c.k)))
    return st


def fitting_room(sel):
    def draw(c, x, y, w):
        sw_, sh_ = 330, 300
        st = stage_img(c, sw_, sh_)
        c.img.paste(st, (c.p(x), c.p(y)), st)
        c.text(x + sw_ / 2, y + sh_ - 26, 'Искра · Новогодняя шапка', 13, 'SemiBold', TEXT, 'mm')
        # M8: random look lives in the wardrobe
        c.rect(x + 16, y + 16, 150, 30, 15, fill=(20, 20, 20), outline=(90, 86, 80))
        c.text(x + 91, y + 31, '🎲  Случайный образ'.replace('🎲  ', ''), 12, 'SemiBold', TEXT, 'mm')
        c.rect(x + sw_ - 116, y + 16, 100, 30, 15, fill=acc())
        c.text(x + sw_ - 66, y + 31, 'Погладить', 12, 'SemiBold', acc_ink(), 'mm')
        # square section tiles around
        tx0 = x + sw_ + 20
        tsz, gap = 104, 12
        for i, (lab, g) in enumerate(SECTIONS):
            col, row = i % 3, i // 3
            tx, ty = tx0 + col * (tsz + gap), y + row * (tsz + 34 + gap)
            on = lab == sel
            c.rect(tx, ty, tsz, tsz, 20, fill=mix(HUE[lab], (34, 33, 31), .62) if on else (42, 41, 39), outline=acc() if on else (60, 59, 56), width=2 if on else 1)
            pg2.put_badge(c, 'Pet ' + lab, tx + tsz / 2 - 24, ty + tsz / 2 - 24, 48) if False else _glyph(c, lab, tx + tsz / 2, ty + tsz / 2)
            c.text(tx + tsz / 2, ty + tsz + 15, lab, 12.5, 'SemiBold' if on else 'Medium', TEXT if on else TEXT2, 'mm')
        return sh_ + 10
    return draw


def _glyph(c, lab, cx, cy):
    col = HUE[lab]
    c.rect(cx - 24, cy - 24, 48, 48, 13, fill=col)
    wh = (255, 255, 255)
    if lab == 'Персонаж':
        c.ell(cx - 10, cy - 14, 20, 20, outline=wh, width=2.4); c.line([(cx - 14, cy + 14), (cx - 8, cy + 6), (cx + 8, cy + 6), (cx + 14, cy + 14)], wh, 2.4)
    elif lab == 'Аксессуары':
        c.line([(cx - 14, cy + 8), (cx, cy - 12), (cx + 14, cy + 8), (cx - 14, cy + 8)], wh, 2.4); c.ell(cx - 3, cy - 17, 6, 6, fill=wh)
    elif lab == 'Реакции':
        c.ell(cx - 13, cy - 11, 14, 14, fill=wh); c.ell(cx - 1, cy - 11, 14, 14, fill=wh)
        c.d.polygon([(c.p(cx - 13), c.p(cy - 2)), (c.p(cx + 13), c.p(cy - 2)), (c.p(cx), c.p(cy + 13))], fill=wh)
    elif lab == 'Сон':
        c.ell(cx - 13, cy - 13, 26, 26, fill=wh); c.ell(cx - 5, cy - 17, 24, 24, fill=col)
    else:
        c.d.polygon([(c.p(cx - 9), c.p(cy - 13)), (c.p(cx - 9), c.p(cy + 13)), (c.p(cx + 13), c.p(cy))], fill=wh)


def acc_squares(c, x, y, w):
    """Variant В with squares instead of pills: grouped by occasion; hover tries on, click switches."""
    sz, gap = 96, 12
    yy = y
    for g, lst in (('Праздники', V.ACC[0:3]), ('Погода', V.ACC[3:7]), ('Сезоны', V.ACC[7:10])):
        c.text(x, yy + 8, g.upper(), 11, 'Bold', MUTED, 'lm'); yy += 22
        for i, a in enumerate(lst):
            tx = x + i * (sz + gap)
            on = a[7]
            first = a is V.ACC[0]
            c.rect(tx, yy, sz, sz, 18, fill=mix(a[6], (34, 33, 31), .62) if on else (38, 37, 35), outline=acc() if first else ((92, 88, 82) if on else (56, 55, 52)), width=2 if first else 1)
            ic = V.icon(a, int(46 * c.k))
            if not on:
                ic.putalpha(ic.getchannel('A').point(lambda v: int(v * .4)))
            V.paste_c(c, ic, tx + sz / 2, yy + sz / 2 - 6)
            if on:
                c.ell(tx + sz - 24, yy + 8, 16, 16, fill=acc()); c.line([(tx + sz - 20, yy + 16), (tx + sz - 17.5, yy + 19), (tx + sz - 12, yy + 13)], acc_ink(), 1.8)
            else:
                c.ell(tx + sz - 24, yy + 8, 16, 16, outline=(90, 88, 84), width=1.4)
            c.text(tx + sz / 2, yy + sz - 14, a[0] if len(a[0]) < 15 else a[0].split()[0], 11, 'SemiBold' if on else 'Medium', TEXT if on else MUTED, 'mm')
        yy += sz + 14
    return yy - y


def chars(c, x, y, w):
    sz, gap = 112, 12
    spec = [('Искра', None), ('Оригинальный', 'orig'), ('Кот', 'cat'), ('Призрак', 'ghost')]
    for i, (lab, kind) in enumerate(spec):
        tx = x + i * (sz + gap)
        sel = i == 0
        c.rect(tx, y, sz, sz, 18, fill=(44, 43, 40), outline=acc() if sel else (60, 59, 56), width=2 if sel else 1)
        if kind:
            art = char_art(kind, int(84 * c.k))
        else:
            art = V.pet_cut(2); k = (84 * c.k) / max(art.size); art = art.resize((int(art.width * k), int(art.height * k)), Image.NEAREST)
        V.paste_c(c, art, tx + sz / 2, y + sz / 2 - 4)
        c.text(tx + sz / 2, y + sz + 14, lab, 12, 'SemiBold' if sel else 'Medium', TEXT if sel else TEXT2, 'mm')
    c.text(x + 4 * (sz + gap) + 4, y + 40, 'Наведи — персонаж', 12, 'Medium', MUTED, 'lm')
    c.text(x + 4 * (sz + gap) + 4, y + 60, 'шевелится (4а)', 12, 'Medium', MUTED, 'lm')
    return sz + 30


def screen_icons(c, x, y, w):
    """K11.1 + П9: on Iskra's screen an icon of what came and a count; two icons if notifications and a system event."""
    for k, (lab, items) in enumerate((('Пришло уведомление', [('bell', 3)]), ('И уведомления, и системное', [('bell', 3), ('warn', 1)]))):
        bx = x + k * 300
        c.rect(bx, y, 280, 96, 16, fill=(30, 30, 29), outline=(60, 59, 56))
        c.rect(bx + 16, y + 14, 92, 68, 14, fill=(36, 36, 40), outline=(90, 90, 96), width=2)
        c.rect(bx + 24, y + 22, 76, 52, 10, fill=(12, 12, 14))
        for j, (g, n) in enumerate(items):
            gx = bx + 62 + (j - (len(items) - 1) / 2) * 30
            col = (242, 160, 124) if g == 'bell' else (236, 200, 90)
            c.ell(gx - 9, y + 46, 18, 18, outline=col, width=2)
            c.rect(gx + 2, y + 32, 16, 14, 7, fill=col); c.text(gx + 10, y + 39, str(n), 9.5, 'Bold', (30, 20, 14), 'mm')
        c.text(bx + 124, y + 36, lab, 12.5, 'SemiBold', TEXT, 'lm')
        c.text(bx + 124, y + 58, 'значок и цифра на экране', 12, 'Regular', MUTED, 'lm')
    return 106


def body(sel):
    top = [R('block', 'Примерочная', 'Одна страница вместо вкладок: плитки вокруг Искры открывают разделы ниже.', n=1, ident='Pet fitting room', g='sparkles', draw=fitting_room(sel))]
    if sel == 'Аксессуары':
        rest = [dict(k='card', t='Аксессуары', items=[
                    R('seg', 'Как выбирается аксессуар', 'По дате и погоде или всегда твой выбор.', n=2, o=['Автоматически', 'Мой выбор'], sel='Автоматически'),
                    R('block', 'Что надевать', 'Наведение примеряет на Искре, клик включает или выключает.', n=3, ident='Which accessories to wear', g='sparkles', draw=acc_squares)])]
    elif sel == 'Персонаж':
        rest = [dict(k='card', t='Персонаж', items=[
                    R('block', 'Кто живёт в острове', 'Живые миниатюры.', n=2, ident='Pet character', g='sparkles', draw=chars),
                    R('seg', 'Настроение', 'Выражение в покое.', o=['Спокойный', 'Радостный', 'Любопытный'], sel='Спокойный'),
                    R('toggle', 'Следить за курсором', 'Поворачивает голову за указателем.', on=True)])]
    elif sel == 'Реакции':
        rest = [dict(k='card', t='Реакции', items=[
                    R('toggle', 'Глаза меняют цвет от событий', 'Уведомление, загрузка, таймер — свой цвет глаз (П9).', n=2, on=True, ident='Pet eye colours', g='eye'),
                    R('block', 'Что на экране Искры', 'Значок того, что пришло, и цифра над ним.', n=3, ident='Pet screen icons', g='bell', draw=screen_icons, new=True),
                    R('toggle', 'Дополнительные реакции', 'Короткие реакции на обычные действия в MayBi.', on=True),
                    R('toggle', 'Меньше движений', 'Ограничивает движение при реакциях.', on=False)])]
    elif sel == 'Сон':
        rest = [dict(k='card', t='Сон', items=[
                    R('toggle', 'Спать ночью', 'Искра закрывает глаза и не следит за курсором.', n=2, on=True, ident='Pet sleeps at night', g='sleep'),
                    R('keys', 'Часы сна', 'Уведомления и таймеры будят на секунду.', v=['23:00', '–', '7:00'], ident='Pet sleep hours', g='clock')])]
    else:
        rest = [dict(k='card', t='Сценки', items=[
                    R('toggle', 'Редкие сценки', 'Иногда появляются при подходящих событиях.', n=2, on=True),
                    dict(k='dials', d=[D('Шанс редкой сценки', 'Вероятность при подходящем событии.', .15, '15', '%'),
                                       D('Пауза между редкими сценками', 'Минимум между двумя сценками.', .45, '90', 'с')]),
                    R('action', 'Посмотреть все сценки', 'Все реакции и фазы таймера по очереди.', v='Открыть')])]
    return top + rest + [dict(k='reset')]


def pv():
    w, h = 910, 227
    b = vgrad(w, h, (40, 38, 44), (20, 19, 22)).convert('RGBA')
    g = Image.new('RGBA', (w, h), (0, 0, 0, 0)); gd = ImageDraw.Draw(g)
    gd.ellipse((w / 2 - 260, 30, w / 2 + 260, 280), fill=(242, 160, 124, 70))
    b.alpha_composite(g.filter(ImageFilter.GaussianBlur(40)))
    pet = V.pet_cut(2)
    k = 150 / pet.height
    pet = pet.resize((int(pet.width * k), 150), Image.NEAREST)
    sh = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(sh).ellipse((w / 2 - 60, 178, w / 2 + 60, 196), fill=(0, 0, 0, 150))
    b.alpha_composite(sh.filter(ImageFilter.GaussianBlur(6)))
    b.alpha_composite(pet, (int(w / 2 - pet.width / 2), 40))
    d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((10, 10, 460, 46), 18, fill=(28, 26, 30, 255))
    d.ellipse((22, 23, 32, 33), fill=(242, 160, 124, 255))
    d.text((42, 28), 'Фон «Студия» · другие фоны позже в быстрых настройках', font=P.font('SemiBold', 13), fill=(240, 240, 240, 255), anchor='lm')
    return b


def render(sel):
    pg2.GLYPHS.update(pg.GLYPHS)
    return page(sidebar=SB, crumbs=CR, title='Питомец острова', title_badge_from=SB, tabs=(), tab=None, items=body(sel), preview=pv(), changes=1 if sel == 'Аксессуары' else 0)


NOTES = [
    (1, 'Примерочная', 'Вместо вкладок одна страница: крупная Искра в мягком свете с тенью (К8.21), вокруг квадратные плитки Персонаж · Аксессуары · Реакции · Сон · Сценки. Плитка открывает свой раздел ниже. «Погладить» проверяет реакцию (4б), «Случайный образ» живёт здесь же (М8). Превью на фоне «Студия»; выбор фона — позже, в быстрых настройках.'),
    (2, 'Как выбирается аксессуар', 'Автоматически по дате, погоде и сезону или всегда твой выбор.'),
    (3, 'Что надевать', 'Аксессуары квадратными плитками по поводам (вариант В, плитки квадратами). Наведение сразу примеряет на Искре, клик включает или выключает; выключенные бледные.'),
    (4, 'Персонаж', 'Плитки «Оригинальный», «Кот», «Призрак» больше не пустые: у каждого свой рисунок, наведение оживляет миниатюру (4а).'),
    (5, 'Реакции', 'Глаза меняют цвет от событий (П9). На экране Искры значок того, что пришло, и цифра; если пришли и уведомления, и системное, два значка рядом (твоя идея к К11.1).'),
    (6, 'Сон и сценки', 'Сон ночью по часам (4в); редкие сценки с шансом и паузой.'),
]

if __name__ == '__main__':
    imgs = [render(s) for s in ('Аксессуары', 'Персонаж', 'Реакции', 'Сон', 'Сценки')]
    out = sheet('Питомец острова · Примерочная', ['Одна страница вместо вкладок: крупная Искра и квадратные плитки разделов вокруг неё.',
                                                  'Главный вид — Аксессуары; ниже, как выглядят остальные разделы.'], imgs[0], NOTES, imgs[1:])
    out.save('/home/claude/mk/v2-04-pet.png')
    print(out.size)
