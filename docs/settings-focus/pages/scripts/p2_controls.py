"""Page 3 «Управление», second pass with every accepted decision (21 Dec)."""
import sys
sys.path.insert(0, '/home/user/mock')
import pg, pg2
from pg2 import page, sheet
from common import R
from gfx import TEXT, TEXT2, MUTED, acc
import p_controls as old

TABS = old.TABS
CR = old.CR
SB = old.SB


def rmb_menu(c, x, y, w):
    """F10: right click on the island gives 3–5 main settings of the element, applied at once."""
    mw = 300
    c.rect(x, y, mw, 172, 16, fill=(32, 31, 29), outline=(70, 68, 64))
    for k, (t, v) in enumerate((('Ширина', '228 пкс'), ('Положение часов', 'Авто'), ('Индикатор камеры', 'Вкл'))):
        yy = y + 14 + k * 38
        c.rect(x + 8, yy, mw - 16, 32, 10, fill=(52, 50, 47) if k == 0 else (32, 31, 29))
        c.text(x + 22, yy + 16, t, 12.5, 'SemiBold', TEXT, 'lm'); c.text(x + mw - 22, yy + 16, v, 12.5, 'Medium', acc() if k == 0 else TEXT2, 'rm')
    c.line([(x + 16, y + 132), (x + mw - 16, y + 132)], (62, 60, 56), 1)
    c.text(x + 22, y + 152, 'Все настройки…', 12.5, 'SemiBold', TEXT2, 'lm')
    c.rect(x + mw + 20, y + 120, 250, 36, 18, fill=(52, 50, 47), outline=(82, 79, 74))
    c.text(x + mw + 38, y + 138, 'Ширина 228 → 248', 12.5, 'Medium', TEXT, 'lm'); c.text(x + mw + 256, y + 138, 'Отменить', 12.5, 'SemiBold', acc(), 'rm')
    c.text(x + mw + 20, y + 30, 'Меню MayBi появляется', 12.5, 'Medium', TEXT2, 'lm')
    c.text(x + mw + 20, y + 50, 'по правой кнопке на острове,', 12.5, 'Medium', TEXT2, 'lm')
    c.text(x + mw + 20, y + 70, 'доке, капсуле и пустом столе.', 12.5, 'Medium', TEXT2, 'lm')
    c.text(x + mw + 20, y + 98, 'Правка сразу применяется:', 12, 'Medium', MUTED, 'lm')
    return 182


def recorder(c, x, y, w):
    """M6: keys appear as you press them, a taken one is red, Esc cancels."""
    c.rect(x, y, w, 64, 14, fill=(30, 30, 29), outline=acc(140))
    xx = x + 18
    for k, bad in (('Ctrl', False), ('Alt', False), ('H', True)):
        kw = c.tw(k, 13, 'SemiBold') + 22
        c.rect(xx, y + 16, kw, 32, 8, fill=(90, 40, 36) if bad else (50, 49, 46), outline=(232, 96, 88) if bad else (82, 80, 76))
        c.text(xx + kw / 2, y + 32, k, 13, 'SemiBold', (255, 200, 190) if bad else TEXT, 'mm')
        xx += kw + 8
    c.text(xx + 10, y + 24, 'Уже занято: «Показать или спрятать остров»', 12.5, 'SemiBold', (255, 170, 150), 'lm')
    c.text(xx + 10, y + 44, 'Нажми другие клавиши или Esc, чтобы отменить', 12, 'Regular', MUTED, 'lm')
    return 74


def tab(i):
    if i == 0:
        items = old.tab(0)
        body = [it for it in items if it['k'] != 'reset']
        return [dict(k='card', t='Колесо и кнопки', items=body[:2]),
                dict(k='card', t='Правая кнопка и Alt', items=[
                    R('block', 'Меню по правой кнопке', 'Главные настройки элемента прямо на экране, без окна.', n=4, ident='Right click menu', g='mouse', draw=rmb_menu, new=True),
                    R('toggle', 'Alt + клик открывает настройки', 'Зажми Alt и кликни по острову, доку или капсуле.', n=5, ident='Alt click settings', g='mouse', on=True, new=True)]),
                dict(k='card', t='Проверка', items=body[2:]),
                dict(k='reset')]
    if i == 2:
        items = old.tab(2)
        body = [it for it in items if it['k'] not in ('reset', 'note')]
        for it in body:
            if it['k'] == 'keys':
                it['hl'] = True
        return [dict(k='card', t='Открыть остров', items=body[:2] + [
                    R('block', 'Новое сочетание', 'Клавиши появляются по мере нажатия.', n=6, ident='Shortcut recorder', g='settings-keyboard', draw=recorder)]),
                dict(k='card', t='Окно настроек', items=[
                    R('keys', 'Открыть настройки', 'Из любого места, курсор сразу в поиске.', n=7, ident='Settings hotkey', g='settings-keyboard', v=['Ctrl', 'Alt', 'S']),
                    R('action', 'Все сочетания MayBi', 'Одна страница со всеми клавишами и поиском; занятые Windows отмечены.', n=8, ident='All shortcuts', g='settings-keyboard', v='Открыть')]),
                dict(k='card', t='Конфликты', items=[body[2]]),
                dict(k='reset')]
    items = old.tab(i)
    return [dict(k='card', t=None, items=[it for it in items if it['k'] != 'reset']), dict(k='reset')]


def render(i):
    pg2.GLYPHS.update(pg.GLYPHS)
    return page(sidebar=SB, crumbs=CR, title='Управление', title_badge_from=SB, tabs=TABS, tab=TABS[i], items=tab(i), preview=None,
                changes=0, tab_keys=True)


NOTES = old.NOTES + [
    (5, 'Alt + клик', 'Зажми Alt и кликни по острову, доку или капсуле: окно настроек откроется на его странице (И27).'),
    (6, 'Запись сочетания', 'Клавиши появляются по мере нажатия, занятое сочетание сразу красное и подписано, где оно стоит; Esc отменяет запись (М6).'),
    (7, 'Открыть настройки', 'Ctrl + Alt + S из любого места открывает окно с курсором в поиске (И26).'),
    (8, 'Все сочетания MayBi', 'Отдельная страница со всеми клавишами MayBi и поиском; занятые Windows помечены (И31).'),
]
NOTES = [n for n in NOTES if n[0] != 4] + [(4, 'Меню по правой кнопке', 'Правая кнопка по острову, доку, капсуле или пустому столу: 3–5 главных настроек элемента. Правка применяется сразу, плашка «Отменить» держится 5 секунд; «Все настройки…» открывает страницу (Ф10, У3). Проверка сочетаний переехала во вкладку «Клавиши».')]

if __name__ == '__main__':
    imgs = [render(i) for i in range(7)]
    out = sheet('Управление · версия 2', ['Без превью: жесты карточками «что делаешь → что будет», в новом шаблоне.',
                                          'Добавлены меню по правой кнопке, Alt + клик, запись сочетания и все сочетания на одной странице.'],
                imgs[0], NOTES, [imgs[2]] + imgs[1:2] + imgs[3:])
    out.save('/home/claude/mk/v2-03-controls.png')
    print(out.size)
