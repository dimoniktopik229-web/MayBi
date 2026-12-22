"""Close-up sheet: one flake or drop from each depth layer, enlarged 5x, for every variant."""
import random, sys
from PIL import Image, ImageDraw
from common import *
from common import _paste_clip
import weather

OUT=sys.argv[1] if len(sys.argv)>1 else 'out'
Z=5
cols=[('now','Сейчас'),('A','A · Мягкий'),('B','B · Глубина'),('C','C · Оседает / Брызги')]
CW,RH=380,250
img=Image.new('RGBA',(CW*4+40,RH*2+130),(20,20,19,255))
bgsrc=wallpaper(1600,900).crop((300,40,1300,340))
d=ImageDraw.Draw(img)
d.text((24,22),'Частицы вблизи (увеличено в 5 раз): слева дальние, справа ближние',font=manrope(20,700),fill=(246,243,238))
for row,kind in enumerate(('Snow','Rain')):
    y0=70+row*(RH+30)
    d.text((24,y0),'Снег' if kind=='Snow' else 'Дождь',font=inter(14,'Medium'),fill=(188,185,178))
    for c,(v,name) in enumerate(cols):
        x0=20+c*(CW+0)
        cell=bgsrc.resize((CW-12,RH-30)).copy()
        spec=weather.SPECS[(kind,v if v!='C' else 'A')]
        r=random.Random(4)
        n=len(spec)
        for i,L in enumerate(spec):
            sp=weather.make_sprite(kind,L,r,1.0)
            sp=sp.resize((max(1,sp.width*Z),max(1,sp.height*Z)),Image.BICUBIC)
            px=(i+.5)*(CW-12)/n;py=(RH-30)/2
            paste(cell,sp,px,py)
        img.alpha_composite(cell,(x0,y0+24))
        ImageDraw.Draw(img).text((x0+10,y0+30),name,font=manrope(13,700),fill=(255,255,255))
img.convert('RGB').save(f'{OUT}/particles-closeup.png')
