import sys
sys.path.insert(0, '/home/user/mock')
from PIL import Image, ImageDraw, ImageFilter
from gfx import C, TEXT, TEXT2, MUTED, acc, acc_ink, mix, rounded_mask, cover, WALL, vgrad
import previews as P
from p_pet import acc_icon
from v3 import toggle, segmented, seg_width

S2 = 'IslandPet-s2.jpg'; S3 = 'IslandPet-s3.jpg'
ACC = [('Новогодняя шапка', 'С 20 декабря по 10 января', S2, 452, 675, 'Праздники', (196, 70, 70), True),
       ('Валентинка', '14 февраля', S2, 495, 675, 'Праздники', (230, 90, 130), True),
       ('Шляпа ведьмы', 'С 25 октября по 1 ноября', S2, 533, 675, 'Праздники', (120, 80, 190), True),
       ('Снежная шапка', 'Когда идёт снег', S2, 572, 675, 'Погода', (120, 170, 220), True),
       ('Шляпа от дождя', 'Когда идёт дождь', S2, 610, 675, 'Погода', (220, 170, 60), True),
       ('Шапка и шарф', 'В мороз и зимой', S2, 647, 675, 'Погода', (90, 150, 190), True),
       ('Солнечные очки', 'В жаркие солнечные дни', S3, 416, 674, 'Погода', (230, 180, 70), True),
       ('Весенний цветок', 'Весной и 8 марта', S3, 452, 672, 'Сезоны', (240, 140, 170), True),
       ('Соломенная шляпа', 'Летом', S3, 488, 673, 'Сезоны', (210, 170, 90), False),
       ('Берет и листик', 'Осенью', S3, 530, 675, 'Сезоны', (200, 100, 70), True)]
W = 910
BG = (34, 33, 31)


def icon(a, size):
    im = acc_icon(a[2], a[3], a[4])
    # trim the dark row background: key out near-background pixels
    im = im.convert('RGBA')
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, _ = px[x, y]
            if abs(r - 34) < 14 and abs(g - 33) < 14 and abs(b - 31) < 14:
                px[x, y] = (0, 0, 0, 0)
    bb = im.getbbox()
    im = im.crop(bb) if bb else im
    k = size / max(im.width, im.height)
    return im.resize((max(1, int(im.width * k)), max(1, int(im.height * k))), Image.NEAREST)


def paste_c(c, im, cx, cy):
    c.img.paste(im, (int(cx * c.k - im.width / 2), int(cy * c.k - im.height / 2)), im)


def title(c, t, sub):
    c.text(24, 26, t, 17, 'SemiBold', TEXT, 'lm')
    c.text(24, 50, sub, 12.5, 'Regular', TEXT2, 'lm')


def check(c, x, y, on):
    if on:
        c.ell(x - 11, y - 11, 22, 22, fill=acc())
        c.line([(x - 5, y), (x - 1.5, y + 4), (x + 5.5, y - 4)], acc_ink(), 2.2)
    else:
        c.ell(x - 11, y - 11, 22, 22, outline=(90, 88, 84), width=1.6)


def var_a():
    """A: wardrobe cards grouped by occasion, a check in the corner instead of a switch."""
    c = C(W, 470, 1.0, bg=BG)
    title(c, 'Вариант А · Гардероб', 'Карточки с крупным аксессуаром на мягком цветном фоне, галочка вместо переключателя, фильтр по поводу.')
    segmented(c, 24, 72, ['Все', 'Праздники', 'Погода', 'Сезоны'], 'Все')
    cw, ch, gap = 162, 150, 12
    for i, a in enumerate(ACC):
        x = 24 + (i % 5) * (cw + gap); y = 118 + (i // 5) * (ch + gap)
        tint = mix(a[6], (34, 33, 31), .55)
        c.rect(x, y, cw, ch, 16, fill=tint, outline=acc() if a[7] else (64, 62, 58), width=1.6 if a[7] else 1)
        c.ell(x + cw / 2 - 38, y + 18, 76, 76, fill=mix(a[6], (255, 255, 255), .12))
        paste_c(c, icon(a, int(54 * c.k)), x + cw / 2, y + 56)
        c.text(x + cw / 2, y + 112, a[0], 12.5, 'SemiBold', TEXT, 'mm')
        c.text(x + cw / 2, y + 130, a[1] if len(a[1]) < 22 else a[1][:20] + '…', 10.5, 'Regular', (220, 214, 206), 'mm')
        check(c, x + cw - 18, y + 18, a[7])
    return c.final()


def var_b():
    """B: one grouped list card, like a phone settings list."""
    c = C(W, 720, 1.0, bg=BG)
    title(c, 'Вариант Б · Список по поводам', 'Одна карточка, внутри три группы. Круглый значок, когда надевается, и галочка справа.')
    groups = [('Праздники', ACC[0:3]), ('Погода', ACC[3:7]), ('Сезоны', ACC[7:10])]
    y = 80
    c.rect(24, y, W - 48, 620, 18, fill=(40, 39, 37), outline=(56, 55, 52))
    y += 10
    for g, items in groups:
        c.text(44, y + 18, g.upper(), 10.5, 'Bold', MUTED, 'lm')
        y += 32
        for j, a in enumerate(items):
            c.ell(44, y + 6, 36, 36, fill=mix(a[6], (34, 33, 31), .45))
            paste_c(c, icon(a, int(26 * c.k)), 62, y + 24)
            c.text(94, y + 16, a[0], 13.5, 'SemiBold', TEXT, 'lm')
            c.text(94, y + 33, a[1], 11.5, 'Regular', TEXT2, 'lm')
            check(c, W - 56, y + 24, a[7])
            if j < len(items) - 1:
                c.line([(94, y + 48), (W - 40, y + 48)], (54, 53, 50), 1)
            y += 48
        y += 10
    return c.final()


def pet_cut(k):
    pm = Image.open('/home/claude/shots/after19/IslandPet.jpg').convert('RGB').crop((297 + 404, 151 + 48, 297 + 506, 151 + 148))
    pm = pm.resize((pm.width * k, pm.height * k), Image.NEAREST).convert('RGBA')
    px = pm.load()
    for yy in range(pm.height):
        for xx in range(pm.width):
            r, g_, bb, _ = px[xx, yy]
            if r > 95 and g_ > 110 and bb > 120 and abs(r - g_) < 40 and bb >= r:
                px[xx, yy] = (0, 0, 0, 0)
    return pm


def var_c():
    """C: fitting room: the pet wearing the chosen piece, chips to pick around it."""
    c = C(W, 400, 1.0, bg=BG)
    title(c, 'Вариант В · Примерочная', 'Слева Искра в выбранном аксессуаре, справа пилюли. Наведение примеряет, клик включает или выключает.')
    stage = vgrad(int(260 * c.k), int(290 * c.k), (78, 64, 92), (36, 32, 44)).convert('RGBA')
    glow = Image.new('RGBA', stage.size, (0, 0, 0, 0))
    ImageDraw.Draw(glow).ellipse((stage.width * .15, stage.height * .2, stage.width * .85, stage.height * .8), fill=(242, 160, 124, 70))
    stage.alpha_composite(glow.filter(ImageFilter.GaussianBlur(40)))
    pet = pet_cut(3)
    stage.alpha_composite(pet, ((stage.width - pet.width) // 2, (stage.height - pet.height) // 2 - 10))
    stage.putalpha(rounded_mask(stage.width, stage.height, int(18 * c.k)))
    c.img.paste(stage, (int(24 * c.k), int(80 * c.k)), stage)
    c.text(154, 352, 'Новогодняя шапка', 13, 'SemiBold', TEXT, 'mm')
    x0, y = 310, 88
    x = x0
    for g, items in (('Праздники', ACC[0:3]), ('Погода', ACC[3:7]), ('Сезоны', ACC[7:10])):
        c.text(x0, y + 8, g, 11.5, 'Bold', MUTED, 'lm'); y += 22; x = x0
        for a in items:
            w = c.tw(a[0], 12.5, 'SemiBold') + 66
            if x + w > W - 24:
                x = x0; y += 44
            on = a[7]
            c.rect(x, y, w, 36, 18, fill=mix(a[6], (34, 33, 31), .6) if on else (40, 39, 37), outline=acc() if a is ACC[0] else ((90, 86, 80) if on else (58, 57, 54)), width=1.6 if a is ACC[0] else 1)
            paste_c(c, icon(a, int(22 * c.k)), x + 22, y + 18)
            c.text(x + 40, y + 18, a[0], 12.5, 'SemiBold', TEXT if on else MUTED, 'lm')
            if not on:
                c.line([(x + 40, y + 18), (x + 40 + c.tw(a[0], 12.5, 'SemiBold'), y + 18)], MUTED, 1)
            x += w + 8
        y += 50
    return c.final()


def bg_variant(kind):
    w, h = 1816, 454
    if kind == 'dusk':
        b = vgrad(w, h, (255, 186, 150), (120, 96, 170)).convert('RGBA')
        g = Image.new('RGBA', (w, h), (0, 0, 0, 0)); d = ImageDraw.Draw(g)
        for (x, y, r, col) in [(300, 120, 160, (255, 220, 190, 110)), (1500, 340, 220, (150, 120, 230, 120)), (1100, 60, 120, (255, 200, 170, 90))]:
            d.ellipse((x - r, y - r, x + r, y + r), fill=col)
        b.alpha_composite(g.filter(ImageFilter.GaussianBlur(70)))
        lab = 'Закат: тёплый градиент в цвет акцента'
    elif kind == 'studio':
        b = vgrad(w, h, (40, 38, 44), (20, 19, 22)).convert('RGBA')
        g = Image.new('RGBA', (w, h), (0, 0, 0, 0)); d = ImageDraw.Draw(g)
        d.ellipse((w / 2 - 520, 60, w / 2 + 520, 560), fill=(242, 160, 124, 70))
        d.ellipse((w / 2 - 300, 330, w / 2 + 300, 420), fill=(0, 0, 0, 120))
        b.alpha_composite(g.filter(ImageFilter.GaussianBlur(80)))
        lab = 'Студия: графит и мягкий свет за питомцем'
    else:
        b = cover(WALL, w, h, .42, .62).filter(ImageFilter.GaussianBlur(28)).convert('RGBA')
        v = Image.new('RGBA', (w, h), (0, 0, 0, 0)); d = ImageDraw.Draw(v)
        d.rectangle((0, 0, w, h), fill=(10, 10, 20, 90))
        b.alpha_composite(v)
        lab = 'Твои обои, размытые и затемнённые'
    b.alpha_composite(P.island(), (518, 0))
    pet = P.sprite('IslandPet.jpg', (408, 52, 502, 144), pad=6, feather=7)
    # put the pet on its own soft plate so it reads on any background
    plate = Image.new('RGBA', (w, h), (0, 0, 0, 0)); d = ImageDraw.Draw(plate)
    d.ellipse((806 + 20, 150 + 170, 806 + pet.width - 20, 150 + 200), fill=(0, 0, 0, 90))
    b.alpha_composite(plate.filter(ImageFilter.GaussianBlur(10)))
    pm = Image.open('/home/claude/shots/after19/IslandPet.jpg').convert('RGB').crop((297 + 404, 151 + 48, 297 + 506, 151 + 148)).resize((204, 200), Image.LANCZOS)
    # cut the pet out of its sky by colour distance to the sky
    pmr = pm.convert('RGBA'); px = pmr.load()
    for yy in range(pmr.height):
        for xx in range(pmr.width):
            r, g_, bb, _ = px[xx, yy]
            sky = (r > 95 and g_ > 110 and bb > 120 and abs(r - g_) < 40 and bb >= r)
            if sky:
                px[xx, yy] = (0, 0, 0, 0)
    b.alpha_composite(pmr, (806, 140))
    d = ImageDraw.Draw(b, 'RGBA')
    P.chip(d, 24, 24, lab, size=21)
    return b.resize((910, 227), Image.LANCZOS)


if __name__ == '__main__':
    parts = [var_a(), var_b(), var_c()]
    H = sum(p.height for p in parts) + 20 * len(parts)
    out = Image.new('RGB', (W, H), (20, 20, 19)); y = 0
    for p in parts:
        out.paste(p, (0, y)); y += p.height + 20
    out.save('/home/claude/mk/04a-pet-accessories.png')
    bgs = [bg_variant(k) for k in ('dusk', 'studio', 'blur')]
    out2 = Image.new('RGB', (W + 48, 3 * 227 + 4 * 24 + 40), (20, 20, 19)); y = 64
    c = C(W + 48, 60, 1.0, bg=(20, 20, 19)); c.text(24, 34, 'Фон превью: три варианта', 17, 'SemiBold', TEXT, 'lm')
    out2.paste(c.final(), (0, 0))
    for b in bgs:
        m = rounded_mask(910, 227, 14)
        out2.paste(b.convert('RGB'), (24, y), m); y += 227 + 24
    out2.save('/home/claude/mk/04b-pet-backgrounds.png')
    print(out.size, out2.size)
