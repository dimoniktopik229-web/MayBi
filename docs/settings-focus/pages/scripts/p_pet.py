import sys
sys.path.insert(0, '/home/user/mock')
from PIL import Image, ImageDraw
from pg import page, sheet
from common import R, D
from gfx import TEXT, TEXT2, MUTED, acc
import previews as P

TABS = ('Персонаж', 'Аксессуары', 'Реакции')
CR = ('Остров и капсулы', 'Питомец острова')
SB = 'IslandPet.jpg'
SH = '/home/claude/shots/after19/'


def pet_big(scale=2.0):
    s = P.sprite('IslandPet.jpg', (408, 52, 502, 144), pad=4, feather=4)
    return s.resize((int(s.width * scale / 2 * 2), int(s.height * scale / 2 * 2)), Image.NEAREST)


def acc_icon(shot, cy, cx=675):
    im = Image.open(SH + shot).convert('RGB').crop((cx - 22, cy - 14, cx + 22, cy + 14))
    return im.resize((im.width * 4, im.height * 4), Image.NEAREST)


def pv_pet():
    b = P.sky()
    b.alpha_composite(P.island(), (518, 0))
    d = ImageDraw.Draw(b, 'RGBA')
    pet = P.sprite('IslandPet.jpg', (408, 52, 502, 144), pad=6, feather=7)
    b.alpha_composite(pet, (806, 150))
    d = ImageDraw.Draw(b, 'RGBA')
    d.line((1000, 250, 1170, 110), fill=(242, 160, 124, 180), width=2)
    P.chip(d, 1010, 290, 'Искра · Спокойный')
    return b


def tile_pet():
    s = P.sprite('IslandPet.jpg', (408, 52, 502, 144), pad=2, feather=2).convert('RGB')
    return s


def ghost(color):
    im = Image.new('RGB', (200, 160), (44, 43, 40))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((60, 30, 140, 130), 26, fill=color)
    d.ellipse((80, 66, 92, 78), fill=(30, 30, 30)); d.ellipse((108, 66, 120, 78), fill=(30, 30, 30))
    return im


def tab(i):
    if i == 0:
        return [dict(k='gallery', id='Pet character', t='Персонаж', s='Живые миниатюры: наведи, и персонаж шевелится.', n=1, sel=0, tw=120, th=96,
                     tiles=[('Искра', tile_pet()), ('Оригинальный', ghost((120, 120, 128))), ('Кот', ghost((200, 150, 100))), ('Призрак', ghost((220, 225, 235)))]),
                R('seg', 'Настроение питомца', 'Выражение в покое.', n=2, o=['Спокойный', 'Радостный', 'Любопытный'], sel='Спокойный'),
                R('action', 'Погладить', 'Проверить реакцию: питомец отвечает на превью и в острове.', n=3, v='Погладить', ident='Pet the companion', g='sparkles'),
                R('toggle', 'Следить за курсором', 'Поворачивает голову за указателем.', on=True),
                R('toggle', 'Анимация в покое', 'Слегка двигается, когда отдыхает.', on=True),
                R('toggle', 'Спать ночью', 'С 23:00 до 7:00 питомец спит и не двигается.', n=4, on=True, ident='Pet sleeps at night', g='sleep'),
                R('keys', 'Часы сна', 'Начало и конец сна.', v=['23:00', '–', '7:00'], ident='Pet sleep hours', g='clock'),
                dict(k='reset')]
    if i == 1:
        tiles = [('Новогодняя шапка', acc_icon('IslandPet-s2.jpg', 452), True), ('Валентинка', acc_icon('IslandPet-s2.jpg', 495), True),
                 ('Шляпа ведьмы', acc_icon('IslandPet-s2.jpg', 533), True), ('Снежная шапка', acc_icon('IslandPet-s2.jpg', 572), True),
                 ('Шляпа от дождя', acc_icon('IslandPet-s2.jpg', 610), True), ('Шапка и шарф', acc_icon('IslandPet-s2.jpg', 647), True),
                 ('Солнечные очки', acc_icon('IslandPet-s3.jpg', 416, 674), True), ('Весенний цветок', acc_icon('IslandPet-s3.jpg', 452, 672), True),
                 ('Соломенная шляпа', acc_icon('IslandPet-s3.jpg', 488, 673), False), ('Берет', acc_icon('IslandPet-s3.jpg', 530, 675), True)]
        return [R('toggle', 'Сезонные аксессуары', 'Наряжается к праздникам, по погоде и сезону.', n=1, on=True),
                R('seg', 'Как Искра выбирает аксессуар', 'По дате и погоде или всегда твой выбор.', o=['Автоматически', 'Мой выбор'], sel='Автоматически'),
                dict(k='gallery', id='Which accessories to wear', t='Какие аксессуары надевать', s='Выключи те, что питомец не должен надевать сам.', n=2,
                     sel=-1, tw=150, th=92, tiles=tiles),
                dict(k='reset')]
    return [R('toggle', 'Дополнительные реакции питомца', 'Короткие реакции на обычные действия в MayBi.', on=True),
            R('toggle', 'Редкие сценки питомца', 'Иногда появляются при подходящих событиях.', n=1, on=True),
            dict(k='dials', d=[D('Шанс редкой сценки', 'Вероятность при подходящем событии.', .15, '15', '%'),
                               D('Пауза между редкими сценками', 'Минимум между двумя сценками.', .45, '90', 'с')]),
            R('drop', 'Появление таймера', 'Как капсула таймера выходит рядом с питомцем.', v='Авто'),
            R('toggle', 'Меньше движений питомца', 'Ограничивает движение при реакциях.', on=False),
            R('action', 'Предпросмотр анимаций питомца', 'Все реакции и фазы таймера по очереди.', v='Открыть'),
            R('action', 'Сбросить настройки питомца', 'Только для выбранного питомца.', v='Восстановить'),
            dict(k='reset')]


def render(i):
    return page(sidebar=SB, crumbs=CR, title='Питомец острова', title_badge_from=SB, tabs=TABS, tab=TABS[i], items=tab(i),
                preview=pv_pet() if i == 0 else 'IslandPet.jpg', tab_keys=True)


NOTES = [
    (1, 'Персонаж', 'Галерея из живых миниатюр. Наведение на плитку проигрывает короткое движение этого персонажа, клик выбирает. Превью сверху показывает питомца в настоящем острове и крупно рядом.'),
    (2, 'Настроение', 'Меняет выражение в покое. На превью сразу видно новое лицо.'),
    (3, 'Погладить', 'Питомец отвечает реакцией и на превью, и в острове. Ничего не сохраняет, это проверка.'),
    (4, 'Сон ночью', 'В заданные часы питомец закрывает глаза и не реагирует на курсор. Уведомления и таймеры его будят на секунду. Часы сна бледные, пока сон выключен.'),
]

if __name__ == '__main__':
    imgs = [render(i) for i in range(3)]
    out = sheet('Питомец острова', ['Три вкладки: Персонаж, Аксессуары, Реакции. Превью: питомец в настоящем острове и крупно.',
                                    'Аксессуары галереей с переключателями вместо длинного списка.'], imgs[0], NOTES, imgs[1:])
    out.save('/home/claude/mk/04-pet.png'); print(out.size)
