import sys
sys.path.insert(0, '/home/user/mock')
from pg import page, sheet, put_badge, pill, chev, CW
from common import R, D
from gfx import TEXT, TEXT2, MUTED, acc, acc_ink
from v3 import segmented, seg_width
import pg

TABS = ('Мышь', 'Наведение', 'Клавиши', 'Панели', 'Файлы', 'Окна', 'Обложка')
CR = ('Остров и капсулы', 'Управление')
SB = 'Controls.jpg'


def cards(spec):
    """Idea 3a: each gesture is a card: what you do, then what happens, with a tiny drawing of the motion."""
    def draw(c, x, y, w):
        gap = 12
        cw = (w - gap) / 2
        ch = 104
        for i, (ident, act, res, ctrl, anim) in enumerate(spec):
            cx = x + (i % 2) * (cw + gap)
            cy = y + (i // 2) * (ch + gap)
            c.rect(cx, cy, cw, ch, 14, fill=(39, 38, 36), outline=(54, 53, 50))
            # motion drawing
            ax, ay = cx + 16, cy + 16
            c.rect(ax, ay, 72, 72, 12, fill=(30, 30, 29), outline=(58, 57, 54))
            c.rect(ax + 14, ay + 12, 44, 14, 7, fill=(12, 12, 12))
            if anim == 'wheel':
                c.rect(ax + 30, ay + 36, 12, 24, 6, outline=TEXT2, width=1.6)
                c.line([(ax + 36, ay + 40), (ax + 36, ay + 46)], TEXT2, 2)
                c.line([(ax + 50, ay + 40), (ax + 50, ay + 56)], acc(), 1.6)
                c.line([(ax + 46, ay + 52), (ax + 50, ay + 57), (ax + 54, ay + 52)], acc(), 1.6)
            elif anim == 'click':
                c.rect(ax + 26, ay + 36, 20, 26, 9, outline=TEXT2, width=1.6)
                c.rect(ax + 34, ay + 39, 4, 7, 2, fill=acc())
            elif anim == 'hover':
                c.rect(ax + 10, ay + 10, 52, 30, 9, fill=(12, 12, 12), outline=acc(160))
                c.line([(ax + 44, ay + 44), (ax + 44, ay + 60), (ax + 48, ay + 56), (ax + 52, ay + 63)], TEXT, 1.6)
            elif anim == 'swipe':
                c.line([(ax + 16, ay + 48), (ax + 56, ay + 48)], acc(), 1.8)
                c.line([(ax + 50, ay + 42), (ax + 56, ay + 48), (ax + 50, ay + 54)], acc(), 1.8)
                c.ell(ax + 12, ay + 43, 10, 10, fill=TEXT2)
            elif anim == 'drop':
                c.rect(ax + 24, ay + 40, 22, 26, 4, fill=(70, 130, 220))
                c.line([(ax + 35, ay + 34), (ax + 35, ay + 28)], acc(), 1.8)
                c.line([(ax + 31, ay + 31), (ax + 35, ay + 27), (ax + 39, ay + 31)], acc(), 1.8)
            elif anim == 'keys':
                for j, k in enumerate(('Ctrl', 'Alt', 'I')):
                    c.rect(ax + 4 + j * 22, ay + 42, 20, 18, 4, fill=(50, 49, 46), outline=(80, 78, 74))
                    c.text(ax + 14 + j * 22, ay + 51, k if k == 'I' else k[0], 9, 'Bold', TEXT, 'mm')
            elif anim == 'cover':
                c.rect(ax + 26, ay + 36, 24, 24, 5, fill=(200, 120, 90))
                c.ell(ax + 33, ay + 43, 10, 10, fill=(255, 255, 255))
            tx = ax + 86
            c.text(tx, cy + 30, act, 13.5, 'SemiBold', TEXT, 'lm')
            c.text(tx, cy + 52, '→ ' + res, 12.5, 'Medium', acc(), 'lm')
            if ctrl:
                kind, val = ctrl
                if kind == 'drop':
                    w2 = c.tw(val, 12, 'Medium') + 40
                    c.rect(tx, cy + 68, w2, 26, 8, fill=(46, 45, 42), outline=(64, 62, 58))
                    c.text(tx + 12, cy + 81, val, 12, 'Medium', TEXT, 'lm')
                    chev(c, tx + w2 - 12, cy + 81, down=True, k=3)
                elif kind == 'toggle':
                    from v3 import toggle
                    toggle(c, cx + cw - 56, cy + 30, val)
        rows = (len(spec) + 1) // 2
        return rows * (ch + gap) - gap
    return draw


def tester(c, x, y, w):
    """Idea 3c: try a gesture here and see what fired."""
    h = 96
    c.rect(x, y, w, h, 14, fill=(30, 30, 29), outline=acc(120), dashed=None) if False else c.rect(x, y, w, h, 14, fill=(30, 30, 29), outline=acc(120))
    import previews as P
    from PIL import Image
    isl = P.island()
    k = c.k
    iw = int(200 * k); ih = int(isl.height * iw / isl.width)
    isl = isl.resize((iw, ih), Image.LANCZOS)
    c.img.paste(isl, (int((x + w / 2) * k - iw / 2), int((y + 4) * k)), isl)
    c.text(x + w / 2, y + 56, 'Сделай жест над островом выше: покрути колесо, нажми, наведи', 12, 'Regular', TEXT2, 'mm')
    c.rect(x + w / 2 - 190, y + 68, 380, 20, 10, fill=(48, 44, 40))
    c.text(x + w / 2, y + 78, 'Сработало: колесо вниз → громкость 40 %', 11.5, 'SemiBold', acc(), 'mm')
    return h


def conflict(c, x, y, w):
    """Idea 3b: a shortcut used twice is called out with where the other one lives."""
    h = 52
    c.rect(x, y, w, h, 12, fill=(58, 40, 30), outline=(230, 140, 90))
    c.text(x + 16, y + 18, 'Ctrl + Alt + H уже занято', 13, 'SemiBold', (255, 196, 160), 'lm')
    c.text(x + 16, y + 36, '«Отображение и скрытие» → «Показать или спрятать остров». Сработает только одно.', 12, 'Regular', TEXT2, 'lm')
    pill(c, x + w - 112, y + 11, 98, 30, 'Изменить')
    return h


def tab(i):
    if i == 0:
        return [R('block', 'Что делает мышь над островом', 'Каждое действие видно целиком: что делаешь и что будет.', n=1, ident='Mouse wheel', g='mouse',
                  draw=cards([('Mouse wheel', 'Колесо мыши', 'громкость ±2 %', ('drop', 'Громкость'), 'wheel'),
                              ('Middle click', 'Средняя кнопка', 'пауза или воспроизведение', ('drop', 'Воспроизведение/пауза'), 'click')])),
                R('slider', 'Шаг громкости', 'На сколько меняется громкость за один шаг колеса.', n=2, f=.1, v='2 %'),
                R('block', 'Проверить жест', 'Жест здесь ничего не меняет, только показывает, что сработает.', n=3, ident='Test a gesture', g='settings-swipe', draw=tester),
                dict(k='reset')]
    if i == 1:
        return [R('block', 'Наведение', None, n=1, ident='Hover preview', g='settings-hover',
                  draw=cards([('Hover preview', 'Навести на остров', 'короткий просмотр без открытия', ('toggle', True), 'hover'),
                              ('Two-stage expansion', 'Задержать курсор', 'сначала кратко, потом подробно', ('toggle', False), 'hover')])),
                dict(k='more', t='Дополнительно', sub='время наведения 180 мс'),
                dict(k='reset')]
    if i == 2:
        return [R('toggle', 'Включить горячую клавишу открытия/закрытия', 'Открывает или закрывает панель из любой программы.', on=True, ident='Enable open/close hotkey'),
                R('keys', 'Сочетание', 'Нажми поле и затем новые клавиши.', v=['Ctrl', 'Alt', 'H'], ident='Hotkey modifiers', g='settings-keyboard'),
                R('block', 'Проверка сочетаний', 'Одно и то же сочетание на двух действиях.', n=4, ident='Shortcut conflicts', g='warning-triangle', draw=conflict),
                dict(k='note', t='В открытой панели: Ctrl + K команды, Ctrl + Tab вкладки, Esc назад или закрыть.'),
                dict(k='reset')]
    if i == 3:
        return [R('block', 'Переключение панелей', None, n=1, ident='Swipe between open panels', g='settings-swipe',
                  draw=cards([('Swipe between open panels', 'Провести в сторону', 'соседняя панель', ('toggle', True), 'swipe'),
                              ('Shift wheel', 'Shift + колесо', 'соседняя панель', None, 'wheel')])),
                dict(k='note', t='Длинные списки внутри панели по-прежнему листаются вертикально. С клавиатуры: Ctrl + Tab.'),
                dict(k='reset')]
    if i == 4:
        return [R('block', 'Перетаскивание на остров', None, n=1, ident='Show shelf while dragging files', g='downloads',
                  draw=cards([('Show shelf while dragging files', 'Перетащить файл', 'полка на острове', ('toggle', True), 'drop')])),
                dict(k='note', t='Файлы остаются на месте, на полке только ссылки. Несколько файлов с полки перетаскиваются вместе.'),
                dict(k='reset')]
    if i == 5:
        return [R('block', 'Отдельные окна', None, n=1, ident='Allow detachable preview', g='detach',
                  draw=cards([('Allow detachable preview', 'Потянуть за ручку', 'мини-окно с теми же данными', ('toggle', True), 'swipe')])),
                dict(k='note', t='Работает для музыки, таймера, фокуса, календаря, заметок, полки и системы. Закрытие окна не останавливает музыку.'),
                dict(k='reset')]
    return [R('block', 'Жесты на обложке', None, n=1, ident='Playback from album cover', g='music',
              draw=cards([('Playback from album cover', 'Нажать на обложку', 'пауза или воспроизведение', ('toggle', True), 'cover'),
                          ('Hold cover', 'Удержать 0,5 с', 'выбор плеера', None, 'cover')])),
            dict(k='note', t='С клавиатуры: Ctrl + Пробел пауза, Ctrl + M выбор плеера.'),
            dict(k='reset')]


def render(i):
    return page(sidebar=SB, crumbs=CR, title='Управление', title_badge_from=SB, tabs=TABS, tab=TABS[i], items=tab(i), preview=None, tab_keys=True)


NOTES = [
    (1, 'Жесты карточками', 'Каждая карточка: рисунок движения, что ты делаешь и что произойдёт (оранжевым). Выбор действия прямо в карточке. Превью у страницы нет: жесты меняют поведение, а не вид.'),
    (2, 'Шаг громкости', 'Работает, только когда колесо управляет громкостью; иначе строка бледная.'),
    (3, 'Проверить жест', 'Поле с маленьким островом. Жест над ним ничего не меняет в системе, а строка под ним пишет, что сработало бы.'),
    (4, 'Проверка сочетаний', 'Если одно сочетание стоит на двух действиях (здесь и на «Отображение и скрытие»), появляется оранжевая плашка с местом второго и кнопкой «Изменить».'),
]

if __name__ == '__main__':
    imgs = [render(i) for i in range(7)]
    t2 = imgs[2]
    out = sheet('Управление', ['Без превью: жесты меняют поведение. Вместо превью карточки «что делаешь → что будет».',
                               'Семь коротких вкладок, проверка жеста и поиск занятых сочетаний.'], imgs[0], NOTES, imgs[1:])
    out.save('/home/claude/mk/03-controls.png'); print(out.size)
