import sys
sys.path.insert(0, '/home/user/mock')
from PIL import ImageDraw
from pg import page, sheet
from common import R, D
import previews as P

TABS = ('Край', 'Кино', 'Сочетания', 'Просмотр', 'Виджеты')
CR = ('Остров и капсулы', 'Отображение и скрытие')
SB = 'Visibility.jpg'


def pv_edge():
    # Idea 2a: a maximized window of the person's own, the real island tucked into the top edge.
    b = P.sky()
    P.window(b, (0, 0, 1816, 520), 'Отчёт за квартал — Редактор', r=0)
    isl = P.island()
    b.alpha_composite(isl, (518, 12 - isl.height))  # only the lower 6 px of the island stay visible
    d = ImageDraw.Draw(b, 'RGBA')
    d.line((518 + 60, 20, 518 + 720, 20), fill=(242, 160, 124, 200), width=2)
    P.chip(d, 820, 34, 'Видно 6 пкс')
    P.cursor(d, 1180, 4)
    d.text((1214, 74), 'Наведи, и остров выедет', font=P.font('Medium', 20), fill=(60, 62, 68, 255), anchor='lm')
    d.rounded_rectangle((24, 380, 24 + 470, 420), 20, fill=(20, 20, 20, 200))
    d.text((44, 400), 'Развёрнутое окно · остров у края', font=P.font('SemiBold', 21), fill=(240, 240, 240, 255), anchor='lm')
    return b


def pv_cinema():
    b = P.sky()
    d = ImageDraw.Draw(b, 'RGBA')
    # a full-screen video of the person's own
    d.rectangle((0, 0, 1816, 454), fill=(8, 8, 10, 255))
    v = P.sky(.3, .45).resize((1816, 454))
    v.putalpha(230)
    b.alpha_composite(v)
    d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((300, 410, 1516, 418), 4, fill=(255, 255, 255, 90))
    d.rounded_rectangle((300, 410, 900, 418), 4, fill=(255, 255, 255, 230))
    P.chip(d, 24, 24, 'Режим кино · MayBi спрятан', size=21)
    P.cursor(d, 1200, 8)
    d.text((1230, 46), 'Наведи на край, чтобы открыть', font=P.font('Medium', 20), fill=(235, 235, 235, 255), anchor='lm')
    return b


def pv_keys():
    b = P.sky()
    b.alpha_composite(P.island(), (518, 0))
    d = ImageDraw.Draw(b, 'RGBA')
    x = 640
    for k in ('Ctrl', 'Alt', 'T'):
        w = 30 + d.textlength(k, font=P.font('SemiBold', 24))
        d.rounded_rectangle((x, 200, x + w, 250), 12, fill=(30, 30, 30, 235), outline=(255, 255, 255, 90), width=2)
        d.text((x + w / 2, 225), k, font=P.font('SemiBold', 24), fill=(255, 255, 255, 255), anchor='mm')
        x += w + 12
    d.text((x + 10, 225), '→ остров уходит в край', font=P.font('Medium', 22), fill=(255, 255, 255, 235), anchor='lm')
    return b


def apps(c, x, y, w):
    from gfx import TEXT, TEXT2, acc
    items = [('Photoshop', (49, 168, 255)), ('Premiere Pro', (153, 102, 255)), ('OBS Studio', (60, 60, 66)), ('Steam', (30, 50, 80))]
    xx = x
    for name, col in items:
        tw = c.tw(name, 12.5, 'Medium')
        c.rect(xx, y, tw + 62, 32, 16, fill=(44, 43, 40), outline=(62, 60, 56))
        c.rect(xx + 6, y + 6, 20, 20, 6, fill=col)
        c.text(xx + 34, y + 16, name, 12.5, 'Medium', TEXT, 'lm')
        c.text(xx + tw + 48, y + 16, '×', 14, 'Medium', TEXT2, 'mm')
        xx += tw + 70
    c.rect(xx, y, 120, 32, 16, fill=(44, 43, 40), outline=acc(140))
    c.text(xx + 60, y + 16, '+ Добавить', 12.5, 'SemiBold', acc(), 'mm')
    return 34


def tab(i):
    if i == 0:
        return [R('toggle', 'Всегда сворачивать к краю', 'Над окнами остаётся тонкая полоска острова.', n=1, on=True,
                  see='наведи на полоску, и остров выедет целиком.'),
                R('slider', 'Высота видимого края', 'От 0 до 12 пкс. При 0 остров открывается сочетанием клавиш.', n=2, g='rows', f=.5, v='6 пкс'),
                R('toggle', 'Скрывать над развёрнутыми окнами', 'Когда окно занимает весь экран.', n=3, on=False,
                  see='остров уходит, пока окно развёрнуто.'),
                R('block', 'Всегда прятать над программами', 'Над этими программами остров уходит в край, даже если окно не развёрнуто.', n=4,
                  ident='Always hide above apps', g='widget-eye-off', draw=apps),
                R('toggle', 'Скрывать над полноэкранными приложениями', 'Игры, видео и презентации на весь экран.', on=False,
                  see='над игрой и видео остаётся край, наведи на него.'),
                dict(k='reset')]
    if i == 1:
        return [R('toggle', 'Режим кино', 'Когда видео или игра на весь экран, MayBi прячется полностью.', n=1, on=False,
                  see='экран свободен, MayBi ждёт у края.'),
                R('toggle', 'Скрывать панели MayBi в режиме кино', 'Док, полоса MayFinder и капсулы тоже уходят.', on=True),
                R('toggle', 'Тихие уведомления в режиме кино', 'Уведомления копятся и приходят после фильма.', on=True),
                dict(k='note', t='Наведи указатель на край острова, чтобы открыть MayBi и выйти из режима кино. Видео распознаётся по полноэкранному окну, без анализа картинки.'),
                dict(k='reset')]
    if i == 2:
        return [dict(k='section', t='Свернуть к краю'),
                R('toggle', 'Включить ярлык складки', 'Убирает остров в край и возвращает его по второму нажатию.', n=1, on=False, ident='Enable tuck shortcut'),
                R('keys', 'Сочетание', 'Нажми поле справа и затем новые клавиши.', n=2, v=['Ctrl', 'Alt', 'T'], ident='Tuck hotkey modifiers', g='settings-keyboard'),
                dict(k='section', t='Показать или спрятать остров'),
                R('toggle', 'Включить сочетание для показа', 'Прячет весь остров или возвращает его.', on=False, ident='Enable visibility shortcut'),
                R('keys', 'Сочетание', 'Работает поверх развёрнутых и полноэкранных окон.', v=['Ctrl', 'Alt', 'H'], ident='Visibility hotkey modifiers', g='settings-keyboard'),
                dict(k='reset')]
    if i == 3:
        return [R('toggle', 'Предварительный просмотр новых треков и сессий, которые скоро закончатся', 'Остров коротко показывает новую песню или конец таймера.', n=1, on=False,
                  see='остров на секунду раскрывается и сам закрывается.'),
                R('toggle', 'Автоматический предварительный просмотр мультимедиа в браузере', 'Видео и музыка из браузера тоже попадают в остров.', on=True),
                dict(k='reset')]
    return [dict(k='note', t='Настрой, что ещё прячется вместе с островом.'),
            R('toggle', 'Автоматически скрывать MayBi Start', 'Меню Пуск MayBi уходит над развёрнутыми окнами.', n=1, on=True),
            R('toggle', 'Автоматически скрывать панель MayFinder', 'Верхняя полоса уходит вместе с островом.', on=True),
            R('toggle', 'Автоматически скрывать капсулу слева', None, on=True),
            R('toggle', 'Автоматически скрывать виджеты мониторинга', None, on=True),
            dict(k='more', t='Отдельно для каждого виджета'),
            dict(k='reset')]


SHOT = ['Visibility.jpg', 'Visibility-tab1.jpg', 'Visibility-tab2.jpg', 'Visibility-tab3.jpg', 'Visibility-tab4.jpg']
PV = [pv_edge, pv_cinema, pv_keys, None, None]


def render(i):
    pv = PV[i]() if PV[i] else SHOT[i]
    return page(sidebar=SB, crumbs=CR, title='Отображение и скрытие', title_badge_from=SB, tabs=TABS, tab=TABS[i], items=tab(i), preview=pv)


NOTES = [
    (1, 'Всегда сворачивать к краю', 'Над любым окном остров уезжает вверх, от него остаётся полоска. Курсор на полоске возвращает остров целиком, уход курсора прячет его снова через 0,6 с. Строка «Увидишь» под каждым режимом говорит, что именно будет на экране.'),
    (2, 'Высота видимого края', 'Сколько пкс острова остаётся видно. Превью показывает это число на самом острове. При 0 остров не видно совсем, вернуть его можно сочетанием клавиш с вкладки «Сочетания».'),
    (4, 'Всегда прятать над программами', 'Свой список программ: над их окнами остров уходит в край всегда, даже в окне. «Добавить» открывает список установленных программ с иконками, крестик убирает программу.'),
    (3, 'Скрывать над окнами', 'Два отдельных правила: для развёрнутых окон и для полноэкранных приложений. Остров уходит только с того монитора, где окно.'),
]

if __name__ == '__main__':
    imgs = [render(i) for i in range(5)]
    out = sheet('Отображение и скрытие', ['Пять вкладок. Превью показывает твоё развёрнутое окно и настоящий остров, ушедший в край.',
                                          'Под каждым режимом строка «Увидишь» говорит, что будет на экране.'], imgs[0], NOTES, imgs[1:])
    out.save('/home/claude/mk/02-visibility.png'); print(out.size)
