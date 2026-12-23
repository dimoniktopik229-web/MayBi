import sys
sys.path.insert(0, '/home/user/mock')
from PIL import Image, ImageDraw
import ideas as I, ideas4 as J
import previews as P
from ideas import card, txt, CW, SKH, sky, studio, put, ISL
from rbadge import badge
OUT = '/mnt/project-files/settings-v3/plan/img/'
w, h = CW * 2, SKH * 2
OR = (242, 160, 124, 255); PANEL = (34, 33, 31, 255)


def o1():
    b = Image.new('RGBA', (w, h), PANEL); d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((40, 30, 420, 80), 14, fill=(46, 45, 42, 255))
    txt(d, (64, 55), 'радиус', 21)
    for i, (a, p) in enumerate((('Радиус угла', 'Остров › Положение › Закрытый'), ('Радиус дока', 'Панели › MayDock › Внешний вид'))):
        y = 100 + i * 62
        if i == 0:
            d.rounded_rectangle((40, y - 6, 420, y + 52), 12, fill=(70, 52, 44, 255))
        txt(d, (60, y + 12), a, 20, 'SemiBold'); txt(d, (60, y + 36), p, 16, fill=(170, 166, 160, 255))
    d.line((430, 120, 500, 200), fill=OR, width=3)
    d.rounded_rectangle((500, 170, w - 40, 250), 16, fill=(40, 39, 37, 255), outline=OR, width=3)
    b.alpha_composite(badge('Corner radius', 48), (520, 186))
    txt(d, (590, 210), 'Радиус угла', 22, 'SemiBold')
    txt(d, (500, 290), 'страница открылась, строка подсвечена', 18, fill=(200, 196, 190, 255))
    return b


def o4():
    b = Image.new('RGBA', (w, h), PANEL); d = ImageDraw.Draw(b, 'RGBA')
    d.ellipse((w - 120, 30, w - 70, 80), fill=(52, 50, 47, 255))
    d.rounded_rectangle((w - 480, 100, w - 60, 340), 16, fill=(28, 28, 27, 255), outline=(70, 68, 64, 255), width=2)
    for i, (a, hl) in enumerate((('Сохранить пресет…', False), ('Мои пресеты', False), ('Сохранить все настройки в файл', True), ('Загрузить из файла', True))):
        y = 130 + i * 52
        if hl:
            d.rounded_rectangle((w - 470, y - 20, w - 70, y + 24), 10, fill=(58, 46, 38, 255))
        txt(d, (w - 450, y), a, 20, 'SemiBold' if hl else 'Medium', fill=(255, 210, 180, 255) if hl else (230, 230, 230, 255))
    txt(d, (40, 200), 'Пресеты в шапке', 22, 'SemiBold'); txt(d, (40, 236), 'файл .maybi-settings', 18, fill=(170, 166, 160, 255))
    return b


def o6():
    b = Image.new('RGBA', (w, h), PANEL); d = ImageDraw.Draw(b, 'RGBA')
    txt(d, (40, 40), 'Главная · Недавние изменения', 21, 'SemiBold', fill=OR)
    for i, (a, t) in enumerate((('Ширина острова 228 → 260', 'вчера 21:40'), ('Тема: тёмная', 'вчера 18:02'), ('Док слева', 'пн 12:15'))):
        y = 100 + i * 80
        d.rounded_rectangle((40, y - 28, w - 40, y + 32), 14, fill=(40, 39, 37, 255))
        txt(d, (64, y - 6), a, 20, 'SemiBold'); txt(d, (64, y + 18), t, 16, fill=(170, 166, 160, 255))
        d.rounded_rectangle((w - 200, y - 18, w - 60, y + 22), 20, fill=(52, 50, 47, 255))
        txt(d, (w - 130, y + 2), 'Отменить', 18, 'SemiBold', anchor='mm')
    return b


cards = {'o1': ('О1', 'Поиск ведёт к строке', 'Страница открывается, строка подсвечивается.', o1),
         'o4': ('О4', 'Экспорт и импорт', 'В меню пресетов: файл со всеми настройками.', o4),
         'o6': ('О6', 'Недавние изменения', 'Последние 5 правок на Главной с «Отменить».', o6),
         'p9': ('П9', 'Цвет глаз по событиям', 'Свои цвета для уведомления, заряда, музыки.', I.s_eyes),
         'd2': ('Д2', 'Акцент с обоев', '4 цвета с обоев и пипетка.', I.s_accent),
         'd3': ('Д3', 'Живые мелочи', 'Переключатели пружинят, черта вкладок скользит.', I.s_motion),
         'f1': ('Ф1', 'Команды в поиске', 'Ctrl + K понимает «остров шире».', I.s_palette),
         'f2': ('Ф2', 'Снимки по дням', 'Лента изменений и «Вернуть как было».', I.s_snap),
         'f3': ('Ф3', 'Почему не сработало', 'Причина и как исправить у строки.', I.s_why),
         'f4': ('Ф4', 'Простые / Все', 'Переключатель прячет редкие настройки.', I.s_simple),
         'u1': ('У1', 'Избранное', 'Звёздочка кладёт строку на Главную.', J.u1),
         'u3': ('У3', 'Отмена сразу', 'Плашка «Отменить» на 5 секунд.', J.u4),
         's3': ('С3', 'Здоровье MayBi', 'Память, процессор, запуск на Главной.', J.s3),
         'f9': ('Ф9', 'Конфликты с программами', 'Другой док или похожая программа.', J.f9),
         'k1': ('К1', 'Стеклянное окно', 'Вариант темы окна настроек.', J.k1)}
for k_, (code, t, line, fn) in cards.items():
    card(code, t, line, fn).save(OUT + 'base-' + k_ + '.png')
print('ok')
