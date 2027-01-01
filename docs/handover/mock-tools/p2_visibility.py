"""Page 2 «Отображение и скрытие», second pass with every accepted decision (21 Dec)."""
import sys
sys.path.insert(0, '/home/user/mock')
import pg, pg2
from pg2 import page, sheet
from common import R
from gfx import TEXT, TEXT2, MUTED, acc
from PIL import ImageDraw
import previews as P
import p_visibility as old

TABS = ('Край', 'Принудительное скрытие', 'Сочетания', 'Просмотр', 'Виджеты')
CR = old.CR
SB = old.SB


def pv_force():
    b = P.sky()
    d = ImageDraw.Draw(b, 'RGBA')
    d.rectangle((0, 0, 1816, 454), fill=(8, 8, 10, 255))
    v = P.sky(.3, .45).resize((1816, 454)); v.putalpha(230); b.alpha_composite(v)
    d = ImageDraw.Draw(b, 'RGBA')
    d.rounded_rectangle((300, 410, 1516, 418), 4, fill=(255, 255, 255, 90))
    d.rounded_rectangle((300, 410, 900, 418), 4, fill=(255, 255, 255, 230))
    P.chip(d, 24, 24, 'Принудительное скрытие · MayBi спрятан', size=21)
    P.cursor(d, 1200, 8)
    d.text((1230, 46), 'Наведи на край, чтобы открыть', font=P.font('Medium', 20), fill=(235, 235, 235, 255), anchor='lm')
    return b


def what_tiles(c, x, y, w):
    """M4: what turns «Принудительное скрытие» on, each with its own picture."""
    gap, th_ = 12, 118
    tw_ = (w - 3 * gap) / 4
    spec = [('Видео во весь экран', 'full', True), ('Плеер в окне', 'win', True), ('Видео во вкладке', 'tab', True), ('Игры', 'game', True)]
    for i, (lab, kind, on) in enumerate(spec):
        tx = x + i * (tw_ + gap)
        c.rect(tx, y, tw_, th_, 18, fill=(44, 43, 40), outline=(92, 88, 82), width=1)
        sx, sy, sw, sh = tx + 14, y + 12, tw_ - 28, 62
        c.rect(sx, sy, sw, sh, 10, fill=(52, 62, 78))
        if kind == 'full':
            c.rect(sx, sy, sw, sh, 10, fill=(14, 14, 16)); c.rect(sx + 20, sy + sh - 12, sw - 40, 4, 2, fill=(200, 200, 200))
        elif kind == 'win':
            c.rect(sx + 26, sy + 10, sw - 52, sh - 20, 6, fill=(14, 14, 16), outline=(120, 120, 128)); c.ell(sx + sw / 2 - 8, sy + sh / 2 - 8, 16, 16, fill=(230, 230, 230))
        elif kind == 'tab':
            c.rect(sx + 10, sy + 8, sw - 20, sh - 16, 6, fill=(236, 236, 240)); c.rect(sx + 18, sy + 20, sw - 36, sh - 36, 4, fill=(20, 20, 22))
        else:
            c.rect(sx, sy, sw, sh, 10, fill=(40, 70, 60)); c.ell(sx + sw / 2 - 12, sy + 18, 24, 24, outline=(240, 200, 120), width=2)
        c.text(tx + 14, y + th_ - 20, lab, 12.5, 'SemiBold', TEXT, 'lm')
        c.ell(tx + tw_ - 30, y + th_ - 30, 18, 18, fill=acc())
        c.line([(tx + tw_ - 26, y + th_ - 21), (tx + tw_ - 23, y + th_ - 18), (tx + tw_ - 17, y + th_ - 25)], (40, 26, 20), 1.8)
    return th_ + 10


def passes(c, x, y, w):
    """K7.19: who gets through «Принудительное скрытие»."""
    xx = x
    for lab, on in (('Звонки', True), ('Будильники и таймеры', True), ('Важные люди', True), ('Загрузки', False)):
        tw = c.tw(lab, 12.5, 'SemiBold')
        c.rect(xx, y, tw + 44, 32, 16, fill=(78, 58, 48) if on else (44, 43, 40), outline=acc() if on else (62, 60, 56))
        if on:
            c.line([(xx + 12, y + 16), (xx + 16, y + 20), (xx + 23, y + 12)], acc(), 1.8)
        c.text(xx + 30, y + 16, lab, 12.5, 'SemiBold', TEXT if on else TEXT2, 'lm')
        xx += tw + 54
    c.text(x, y + 52, 'Важные люди — те, кого ты отметил в уведомлениях. Остальное копится и приходит после.', 12, 'Regular', MUTED, 'lm')
    return 66


def tab(i):
    if i == 1:
        return [dict(k='card', t='Когда прятать', items=[
                    R('seg', 'Принудительное скрытие', 'Один выбор вместо трёх переключателей.', n=1, ident='Force hide mode', g='widget-eye-off',
                      o=['Выключено', 'Видео и игры', 'Любой полный экран'], sel='Видео и игры', w=420),
                    R('block', 'Что считается', 'Распознаёт видео во весь экран, плееры в окне, вкладки браузера с видео и игры.', n=2,
                      ident='Force hide triggers', g='play', draw=what_tiles)]),
                dict(k='card', t='Пока MayBi спрятан', items=[
                    R('toggle', 'Прятать док, MayFinder и капсулы', 'Вместе с островом уходят все панели MayBi.', on=True),
                    R('block', 'Кого пропускать', 'Эти уведомления приходят сразу, остальные после.', n=3, ident='Force hide exceptions', g='bell', draw=passes)]),
                dict(k='note', t='Наведи указатель на край острова, чтобы открыть MayBi и выйти из Принудительного скрытия.'),
                dict(k='reset')]
    items = old.tab(i)
    body = [it for it in items if it['k'] != 'reset']
    if i == 0:
        a, b_ = body[:2], body[2:]
        return [dict(k='card', t='Край', items=a), dict(k='card', t='Когда уходить', items=b_), dict(k='reset')]
    return [dict(k='card', t=None, items=body), dict(k='reset')]


PV = [old.pv_edge, pv_force, old.pv_keys, None, None]


def render(i):
    pg2.GLYPHS.update(pg.GLYPHS)
    pv = PV[i]() if PV[i] else old.SHOT[i]
    lab = {3: 'Показывать новые треки и конец таймера', 4: 'Прятать вместе с островом'}.get(i)
    return page(sidebar=SB, crumbs=CR, title='Отображение и скрытие', title_badge_from=SB, tabs=TABS, tab=TABS[i], items=tab(i), preview=pv,
                preview_edit=pg2.relabel(lab) if lab else None,
                changes=1 if i == 1 else 0, tab_keys=True)


NOTES = [
    (1, 'Принудительное скрытие', 'Бывший «Режим кино». Один выбор: выключено, для видео и игр или для любого полного экрана (М3). Над видео MayBi прячется целиком, док и капсулы тоже.'),
    (2, 'Что считается', 'Плитки с картинками (М4): видео во весь экран, плеер в окне, вкладка браузера с видео, игры. Галочка на плитке включает или выключает этот случай.'),
    (3, 'Кого пропускать', 'Звонки, будильники и таймеры, важные люди приходят сразу; остальные уведомления копятся и показываются после (К7.19).'),
    (4, 'Вкладка «Край»', 'Превью показывает твоё развёрнутое окно и остров у края, «Видно 6 пкс» (2а). Под режимами строка «Увидишь» (2б). Свой список программ, над которыми остров прячется всегда (2в).'),
    (5, 'Общее', 'Карточки по смыслу, капсула «Применить» по центру, «Простые / Все», булавка поверх окон, тёмные и светлые обои у превью — как на всех страницах.'),
]

if __name__ == '__main__':
    imgs = [render(i) for i in range(5)]
    out = sheet('Отображение и скрытие · версия 2', ['Главная вкладка — «Принудительное скрытие»: один выбор, плитки «что считается» и кого пропускать.',
                                                     'Остальные вкладки ниже, в новом шаблоне.'], imgs[1], NOTES, [imgs[0]] + imgs[2:])
    out.save('/home/claude/mk/v2-02-visibility.png')
    print(out.size)
