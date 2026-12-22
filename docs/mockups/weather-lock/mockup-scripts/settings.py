"""New settings shown in the current settings look (v3 mockups / PR 89 style): Effects page and live lock screen."""
import sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter
OUT=sys.argv[1] if len(sys.argv)>1 else 'out'
F='/usr/share/fonts/opentype/inter/Inter-%s.otf'
S=2
SIDEBAR=(25,25,24);PANE=(32,32,31);TEXT=(246,243,238);TEXT2=(188,185,178);MUTED=(140,137,131)
ACC=(242,160,124);LINE=(52,52,50);CARD=(38,38,36);CARD2=(44,43,41);SEL=(40,39,37)
W=1230;SB=272

class Page:
    def __init__(s,H):
        s.H=H;s.img=Image.new('RGB',(W*S,H*S),PANE);s.d=ImageDraw.Draw(s.img)
    def f(s,w,z):return ImageFont.truetype(F%w,int(z*S))
    def p(s,v):return int(v*S)
    def t(s,x,y,z,txt,col=TEXT,w='Regular',anchor='la'):s.d.text((s.p(x),s.p(y)),txt,font=s.f(w,z),fill=col,anchor=anchor)
    def rr(s,x,y,w,h,r,fill=None,outline=None,width=1):s.d.rounded_rectangle((s.p(x),s.p(y),s.p(x+w),s.p(y+h)),s.p(r),fill=fill,outline=outline,width=s.p(width) if outline else 0)
    def tw(s,txt,z,w='Regular'):return s.d.textlength(txt,font=s.f(w,z))/S
    def icon(s,x,y,col,sz=30):
        s.rr(x,y,sz,sz,sz*.27,fill=col);c=sz/2;s.d.ellipse((s.p(x+c-4),s.p(y+c-4),s.p(x+c+4),s.p(y+c+4)),fill=(255,255,255))
    def switch(s,x,y,on):
        s.rr(x,y,40,22,11,fill=ACC if on else (70,69,66));cx=x+29 if on else x+11
        s.d.ellipse((s.p(cx-8),s.p(y+3),s.p(cx+8),s.p(y+19)),fill=(255,255,255))
    def seg(s,x,y,items,sel):
        widths=[s.tw(i,13)+28 for i in items];total=sum(widths)+8
        s.rr(x-total,y,total,36,18,outline=LINE,width=1);cx=x-total+4
        for i,(it,wd) in enumerate(zip(items,widths)):
            if i==sel:s.rr(cx,y+4,wd,28,14,fill=(58,57,54))
            s.t(cx+wd/2,y+18,13,it,TEXT if i==sel else TEXT2,'Medium' if i==sel else 'Regular','mm');cx+=wd
    def chips(s,x,y,items,align='right'):
        AMB=(255,200,111)
        ws=[]
        for c in items:
            on=c.startswith('✓');lbl=c[2:] if on else c;ws.append((on,lbl,s.tw(lbl,12)+(42 if on else 26)))
        total=sum(w for *_,w in ws)+6*(len(ws)-1)
        cx=x-total if align=='right' else x
        for on,lbl,wdt in ws:
            s.rr(cx,y,wdt,28,14,fill=(66,56,40) if on else None,outline=(150,120,70) if on else LINE)
            if on:
                s.d.line((s.p(cx+12),s.p(y+14),s.p(cx+16),s.p(y+18)),fill=AMB,width=s.p(1.6));s.d.line((s.p(cx+16),s.p(y+18),s.p(cx+23),s.p(y+9)),fill=AMB,width=s.p(1.6))
                s.t(cx+30,y+14,12,lbl,TEXT,'Medium','lm')
            else:s.t(cx+13,y+14,12,lbl,TEXT2,'Regular','lm')
            cx+=wdt+6
    def new(s,x,y):
        w=s.tw('Новое',11,'Medium')+16;s.rr(x,y,w,20,10,fill=(70,52,42),outline=(160,110,85));s.t(x+w/2,y+10,11,'Новое',ACC,'Medium','mm');return w
    def sidebar(s,group,subs,cur):
        d=s.d;d.rectangle((0,0,s.p(SB),s.p(s.H)),fill=SIDEBAR);d.line((s.p(SB),0,s.p(SB),s.p(s.H)),fill=LINE,width=s.p(1))
        s.t(20,20,17,'MayBi',TEXT,'SemiBold');s.t(78,22,14,'Настройки',TEXT2)
        s.rr(16,56,240,34,8,outline=LINE);s.t(26,65,14,'Найти настройку',TEXT2)
        groups=[('Главная',(70,120,220)),('Остров и капсулы',(90,100,230)),('Панели и окна',(80,160,230)),('Оформление',(220,110,90)),
         ('Рабочий стол',(80,150,220)),('Виджеты и инструменты',(90,180,110)),('Звук и уведомления',(230,140,60)),('May Ai',(160,100,230)),('Windows',(70,130,220)),('Приложение',(120,120,120))]
        y=104
        for name,col in groups:
            c=name==group
            if c:s.rr(12,y-4,246,36,8,fill=SEL)
            s.icon(18,y,col,24);s.t(56,y+4,14,name,TEXT,'Medium' if c else 'Regular');y+=38
            if c:
                for sub in subs:
                    on=sub==cur
                    if on:s.rr(46,y-2,212,32,8,fill=(48,47,45),outline=ACC,width=1)
                    s.t(66,y+7,13,sub,TEXT if on else TEXT2,'Medium' if on else 'Regular');y+=36
    def header(s,crumbs,title,col,on=True):
        X=SB+24;R=W-24;c='← '+'  ›  '.join(crumbs[:-1])+'  ›  '
        s.t(X,22,13,c,TEXT2);s.t(X+s.tw(c,13),22,13,crumbs[-1],TEXT,'Medium')
        s.icon(X,54,col);s.t(X+42,52,24,title,TEXT,'SemiBold');s.switch(R-40,58,on)
    def picture(s,path,x,y,w,h,r=14,crop=None,outline=None):
        im=Image.open(path).convert('RGB')
        if crop:im=im.crop(crop)
        im=im.resize((s.p(w),s.p(h)),Image.LANCZOS)
        m=Image.new('L',im.size,0);ImageDraw.Draw(m).rounded_rectangle((0,0,im.width-1,im.height-1),s.p(r),fill=255)
        s.img.paste(im,(s.p(x),s.p(y)),m)
        s.rr(x,y,w,h,r,outline=outline or (70,70,68),width=1.5 if outline else 1)
    def row(s,y,title,desc,col,new=False,h=70):
        X=SB+24;R=W-24
        s.icon(X+2,y+12,col);s.t(X+46,y+8,15,title,TEXT,'Medium')
        if new:s.new(X+46+s.tw(title,15,'Medium')+10,y+8)
        if desc:
            for i,line in enumerate(desc.split('\n')):s.t(X+46,y+30+i*17,12,line,MUTED)
        s.d.line((s.p(X+46),s.p(y+h-10),s.p(R),s.p(y+h-10)),fill=LINE,width=s.p(1))
    def footer(s,changes):
        X=SB+24;R=W-24;H=s.H
        s.d.line((s.p(SB),s.p(H-60),s.p(W),s.p(H-60)),fill=LINE,width=s.p(1))
        s.rr(X,H-46,8,8,4,fill=ACC);s.t(X+16,H-50,13,changes,TEXT2)
        s.rr(R-124,H-48,124,36,18,fill=ACC);s.t(R-62,H-30,14,'Применить',(30,24,20),'SemiBold','mm');s.t(R-180,H-30,14,'Отменить',TEXT,'Medium','mm')
    def slider(s,x,y,w,label,val,frac):
        s.t(x,y,12,label,TEXT2);s.t(x+w,y,12,val,TEXT,'Medium','ra')
        s.rr(x,y+22,w,4,2,fill=(70,69,66));s.rr(x,y+22,w*frac,4,2,fill=ACC)
        cx=x+w*frac;s.d.ellipse((s.p(cx-8),s.p(y+16),s.p(cx+8),s.p(y+32)),fill=(255,255,255))
    def save(s,path):s.img.resize((W,s.H),Image.LANCZOS).save(path)

def effects(src):
    P=Page(900);P.sidebar('Рабочий стол',['Обои','Эффекты'],'Эффекты')
    P.header(['Рабочий стол','Эффекты'],'Эффекты',(80,150,220))
    X=SB+24;R=W-24
    P.picture(src+'/snow-A.png',X,104,R-X,190,14,crop=(0,170,1600,560))
    P.rr(X+12,116,86,24,12,fill=(20,20,20),outline=(110,110,106));P.t(X+55,128,10.5,'Э Ф Ф Е К Т Ы',TEXT,'Bold','mm')
    P.rr(R-150,116,138,24,12,fill=(20,20,20),outline=(110,110,106));P.t(R-81,128,11,'Снег · Мягкий',TEXT,'Medium','mm')
    y=310
    P.row(y,'Эффект','Поверх обоев, под всеми окнами. Клики проходят насквозь.',(80,150,220),h=104)
    P.chips(X+46,y+52,['Без эффекта','✓ Снег','Дождь','Сакура','Листья','Светлячки','Звёзды','Туман'],align='left')
    P.chips(R,y+52,['По сезону','Как за окном'])
    y+=104
    P.row(y,'Вид снега и дождя','Мягкий: хлопья и капли с мягким краем. С глубиной: ещё два слоя\nи лёгкая дымка внизу. Как сейчас: простые точки и штрихи.',(232,170,70),new=True,h=78)
    P.seg(R,y+12,['Как сейчас','Мягкий','С глубиной'],1)
    y+=78
    P.row(y,'Оседает на краях','Снег ложится на верх дока и активного окна, капли разбиваются о них.\nСдвинешь окно, и снег осыпается.',(94,184,120),new=True,h=78)
    P.switch(R-40,y+18,False)
    y+=78
    P.row(y,'Как падает',None,(160,104,230),h=120)
    cw=(R-X-46-30)/2
    P.slider(X+46,y+36,cw,'Плотность','80%',.78);P.slider(X+46+cw+30,y+36,cw,'Скорость','100%',.43)
    P.slider(X+46,y+74,cw,'Размер','100%',.33);P.slider(X+46+cw+30,y+74,cw,'Ветер','0%',.5)
    y+=120
    P.row(y,'Пауза',None,(120,120,120),h=60)
    P.chips(R,y+10,['✓ В играх','✓ На батарее','✓ Когда окно на весь экран'])
    P.footer('Изменений: 1  ·  Вид снега и дождя: Мягкий')
    P.save(OUT+'/settings-effects.png')

def lock(src):
    P=Page(900);P.sidebar('Рабочий стол',['Обои','Эффекты'],'Обои')
    P.header(['Рабочий стол','Обои','Экран блокировки'],'Живой экран блокировки',(80,150,220))
    X=SB+24;R=W-24
    P.t(X,100,12,'Показывает живые обои с часами, когда ты отошёл. Пароль вводится в окне Windows.',MUTED)
    # layout tiles
    y=126;gap=14;tw=(R-X-2*gap)/3;th=tw*9/16
    names=[('A','Тонкие по центру'),('B','Сбоку'),('C','С капсулой')]
    for i,(v,name) in enumerate(names):
        x=X+i*(tw+gap);on=i==0
        P.picture(src+f'/lock-{v}-clean.png',x,y,tw,th,12,outline=ACC if on else None)
        if on:
            P.d.ellipse((P.p(x+tw-30),P.p(y+8),P.p(x+tw-8),P.p(y+30)),fill=ACC)
            P.d.line((P.p(x+tw-24),P.p(y+19),P.p(x+tw-20),P.p(y+23)),fill=(30,24,20),width=P.p(2));P.d.line((P.p(x+tw-20),P.p(y+23),P.p(x+tw-13),P.p(y+14)),fill=(30,24,20),width=P.p(2))
        P.t(x+2,y+th+10,13,name,TEXT if on else TEXT2,'Medium' if on else 'Regular')
    # small label "Вид часов" with Новое above tiles
    y=y+th+44
    P.row(y,'Вид часов','Выбери картинку выше. Часы тонкие и крупные во всех трёх видах.',(232,170,70),new=True,h=70)
    P.t(R,y+22,12,'Тонкие по центру',TEXT2,'Regular','ra')
    y+=70
    P.row(y,'Показывать после бездействия','Не включается, пока идёт видео, игра или окно на весь экран.',(80,160,230),h=70)
    P.rr(R-110,y+12,110,32,8,outline=LINE);P.t(R-98,y+28,13,'5 мин',TEXT,'Regular','lm');P.t(R-18,y+28,11,'⌄',TEXT2,'Regular','mm')
    y+=70
    P.row(y,'Что показывать под часами','Музыка: обложка и кнопки в капсуле MayBi. Событие: ближайшее из календаря.',(94,184,120),new=True,h=70)
    P.chips(R,y+12,['✓ Дата','✓ Погода','Музыка','Событие'])
    y+=70
    P.row(y,'Подсказка «Нажми любую клавишу»','Появляется на 3 секунды и мягко гаснет. Без чёрной тени.',(160,104,230),new=True,h=70)
    P.seg(R,y+10,['Гаснет через 3 с','При движении мыши','Всегда'],0)
    y+=70
    P.row(y,'Тот же кадр на экране Windows','Экран блокировки Windows покажет тот же кадр обоев.',(120,120,120),h=70)
    P.switch(R-40,y+16,True)
    P.footer('Изменений: 2  ·  Вид часов, Подсказка')
    P.save(OUT+'/settings-lock.png')

if __name__=='__main__':
    src=sys.argv[2] if len(sys.argv)>2 else OUT
    effects(src);lock(src)
