"""Live lock screen mockups for MayBi (plan item K15.9): current look and three new layouts."""
import sys, math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from common import *
from common import _paste_clip

OUT=sys.argv[1] if len(sys.argv)>1 else 'out'
W,H=1600,900;K=H/1080  # mockup is a 1080p screen at 83%
TIME='16:20';DATE='вторник, 22 декабря';DATE_CAPS='ВТОРНИК  ·  22 ДЕКАБРЯ'
HINT_NOW='Нажми любую клавишу или кликни, чтобы разблокировать'
HINT_NEW='Нажми любую клавишу'

def vgrad(W,H,top,bottom,y0=0,y1=1,color=(0,0,0)):
    y=np.linspace(0,1,H)[:,None];t=np.clip((y-y0)/(y1-y0),0,1)
    a=top+(bottom-top)*t;a=np.broadcast_to(a,(H,W))
    im=Image.new('RGBA',(W,H),color+(0,));im.putalpha(Image.fromarray(a.astype('uint8'),'L'));return im

def radial(W,H,cx,cy,rx,ry,alpha,color=(0,0,0),power=1.6):
    yy,xx=np.mgrid[0:H,0:W];d=np.sqrt(((xx-cx)/rx)**2+((yy-cy)/ry)**2)
    a=alpha*np.clip(1-d,0,1)**power
    im=Image.new('RGBA',(W,H),color+(0,));im.putalpha(Image.fromarray(a.astype('uint8'),'L'));return im

def text_layer(size):return Image.new('RGBA',size,(0,0,0,0))

def spaced(d,xy,text,font,fill,spacing,anchor='mm'):
    """Draw text with extra letter spacing, centred on xy (mm) or starting at xy (lm)."""
    widths=[d.textlength(c,font=font) for c in text];total=sum(widths)+spacing*(len(text)-1)
    x=xy[0]-total/2 if anchor=='mm' else xy[0]
    for c,w in zip(text,widths):
        d.text((x,xy[1]),c,font=font,fill=fill,anchor='lm');x+=w+spacing
    return total

def shadowed(base,layer,blur,opacity):
    a=layer.getchannel('A').filter(ImageFilter.GaussianBlur(blur)).point(lambda v:int(v*opacity))
    sh=Image.new('RGBA',layer.size,(0,0,0,0));sh.putalpha(a);base.alpha_composite(sh);base.alpha_composite(layer)

def bg():
    return wallpaper(W,H)

def now(hint=1.0):
    im=bg();im.alpha_composite(vgrad(W,H,110,0))
    L=text_layer((W,H));d=ImageDraw.Draw(L)
    top=96*K
    d.text((W/2,top),DATE,font=inter(24*K,'Medium'),fill=(255,255,255),anchor='mt')
    d.text((W/2,top+32*K),TIME,font=inter(128*K,'SemiBold'),fill=(255,255,255),anchor='mt')
    if hint>0:d.text((W/2,H-56*K),HINT_NOW,font=inter(14*K,'Regular'),fill=(255,255,255,int(200*hint)),anchor='md')
    shadowed(im,L,18*K/2,.45*2)
    return im

def hint_pill(im,cx,cy,alpha,text=HINT_NEW,scale=1.0):
    if alpha<=0:return
    f=inter(13*K*scale,'Medium');d0=ImageDraw.Draw(im)
    tw=d0.textlength(text,font=f);kw=26*K*scale;w=tw+kw+40*K*scale;h=34*K*scale
    x0=cx-w/2;y0=cy-h/2
    ov=Image.new('RGBA',im.size,(0,0,0,0));d=ImageDraw.Draw(ov)
    d.rounded_rectangle((x0,y0,x0+w,y0+h),h/2,fill=(14,16,20,int(120*alpha)),outline=(255,255,255,int(46*alpha)))
    # key cap glyph
    kx=x0+14*K*scale;d.rounded_rectangle((kx,cy-9*K*scale,kx+kw,cy+9*K*scale),5*K*scale,outline=(255,255,255,int(170*alpha)),width=max(1,int(1.3*K*scale)))
    d.line((kx+7*K*scale,cy+3*K*scale,kx+kw-7*K*scale,cy+3*K*scale),fill=(255,255,255,int(170*alpha)),width=max(1,int(1.3*K*scale)))
    d.text((kx+kw+10*K*scale,cy),text,font=f,fill=(255,255,255,int(220*alpha)),anchor='lm')
    im.alpha_composite(ov)

def variant_a(hint=1.0,rise=0.0,fade=1.0):
    """A: thin large clock, small spaced date above, soft top veil instead of a hard shadow."""
    im=bg();im.alpha_composite(vgrad(W,H,120,0,0,.55))
    L=text_layer((W,H));d=ImageDraw.Draw(L)
    y=150*K+rise
    spaced(d,(W/2,y),DATE_CAPS,manrope(17*K,600),(255,255,255,int(225*fade)),3.2*K)
    d.text((W/2,y+26*K),TIME,font=manrope(250*K,260),fill=(255,255,255,int(250*fade)),anchor='mt')
    d.text((W/2,y+300*K),'−3°   снег, к вечеру сильнее',font=manrope(18*K,500),fill=(255,255,255,int(190*fade)),anchor='mt')
    shadowed(im,L,30*K,.28)
    hint_pill(im,W/2,H-64*K,hint)
    return im

def variant_b(hint=1.0,rise=0.0,fade=1.0):
    """B: the clock sits low on the left, the picture stays open; a soft corner shade keeps it readable."""
    im=bg();im.alpha_composite(radial(W,H,0,H,W*.62,H*.75,150))
    L=text_layer((W,H));d=ImageDraw.Draw(L)
    x=96*K;base=H-120*K+rise
    d.text((x,base-205*K),'Вторник, 22 декабря',font=manrope(26*K,500),fill=(255,255,255,int(235*fade)),anchor='ls')
    d.text((x-10*K,base),TIME,font=manrope(230*K,260),fill=(255,255,255,int(250*fade)),anchor='ls')
    # weather and next event in one quiet line
    ly=base+44*K
    d.text((x,ly),'−3°  снег',font=manrope(19*K,600),fill=(255,255,255,int(225*fade)),anchor='ls')
    d.ellipse((x+100*K,ly-11*K,x+105*K,ly-6*K),fill=(255,255,255,int(140*fade)))
    d.text((x+118*K,ly),'18:00  Созвон с командой',font=manrope(19*K,500),fill=(255,255,255,int(190*fade)),anchor='ls')
    shadowed(im,L,26*K,.3)
    d2=ImageDraw.Draw(im)
    if hint>0:
        f=inter(13*K,'Medium');t=HINT_NEW
        d2.text((W-96*K,H-76*K),t,font=f,fill=(255,255,255,int(200*hint)),anchor='rs')
    return im

def cover(size):
    c=Image.new('RGBA',(size,size));a=np.zeros((size,size,4),'uint8')
    yy,xx=np.mgrid[0:size,0:size]/size
    a[...,0]=(220-120*yy+30*xx).clip(0,255);a[...,1]=(110+40*xx-30*yy).clip(0,255);a[...,2]=(140+90*yy).clip(0,255);a[...,3]=255
    c=Image.fromarray(a,'RGBA');m=Image.new('L',(size,size),0);ImageDraw.Draw(m).rounded_rectangle((0,0,size-1,size-1),int(size*.22),fill=255)
    c.putalpha(m);return c

def variant_c(hint=1.0,rise=0.0,fade=1.0):
    """C: thin clock with a MayBi capsule under it: what's playing and the weather."""
    im=bg();im.alpha_composite(vgrad(W,H,110,0,0,.6))
    L=text_layer((W,H));d=ImageDraw.Draw(L)
    y=120*K+rise
    d.text((W/2,y),'Вторник, 22 декабря',font=manrope(24*K,500),fill=(255,255,255,int(235*fade)),anchor='mt')
    d.text((W/2,y+38*K),TIME,font=manrope(220*K,260),fill=(255,255,255,int(250*fade)),anchor='mt')
    shadowed(im,L,28*K,.28)
    # capsule
    cw,ch=560*K,84*K;cx0=W/2-cw/2;cy0=y+300*K
    glass(im,(cx0,cy0,cx0+cw,cy0+ch),ch/2,tint=(18,20,24),alpha=130,rim=55,blur=int(22*K))
    cs=int(58*K);im.alpha_composite(cover(cs),(int(cx0+13*K),int(cy0+(ch-cs)/2)))
    ov=Image.new('RGBA',im.size,(0,0,0,0));d=ImageDraw.Draw(ov)
    tx=cx0+13*K+cs+16*K
    d.text((tx,cy0+30*K),'Northern Lights',font=manrope(18*K,700),fill=(255,255,255),anchor='ls')
    d.text((tx,cy0+52*K),'Aurora Lane',font=manrope(15*K,500),fill=(210,208,202),anchor='ls')
    # thin progress
    px0=tx;px1=cx0+cw-150*K;py=cy0+66*K
    d.rounded_rectangle((px0,py,px1,py+3*K),2*K,fill=(255,255,255,60));d.rounded_rectangle((px0,py,px0+(px1-px0)*.42,py+3*K),2*K,fill=(255,255,255,220))
    # controls
    bx=cx0+cw-118*K;by=cy0+ch/2
    d.polygon([(bx,by-8*K),(bx,by+8*K),(bx-11*K,by)],fill=(255,255,255,200));d.rectangle((bx-13*K,by-8*K,bx-11*K,by+8*K),fill=(255,255,255,200))
    d.rectangle((bx+22*K,by-10*K,bx+27*K,by+10*K),fill=(255,255,255));d.rectangle((bx+33*K,by-10*K,bx+38*K,by+10*K),fill=(255,255,255))
    nx=bx+64*K;d.polygon([(nx,by-8*K),(nx,by+8*K),(nx+11*K,by)],fill=(255,255,255,200));d.rectangle((nx+11*K,by-8*K,nx+13*K,by+8*K),fill=(255,255,255,200))
    im.alpha_composite(ov)
    ww,wh=170*K,40*K;wx0=W/2-ww/2;wy0=cy0+ch+16*K
    glass(im,(wx0,wy0,wx0+ww,wy0+wh),wh/2,tint=(18,20,24),alpha=110,rim=45,blur=int(18*K),shadow=False)
    d=ImageDraw.Draw(im);d.text((W/2,wy0+wh/2),'−3°   снег',font=manrope(16*K,600),fill=(255,255,255,230),anchor='mm')
    hint_pill(im,W/2,H-64*K,hint)
    return im

LABELS={'now':('Сейчас','как в ветке test: часы 128, жирные, тень'),'A':('A · Тонкие по центру','тонкие крупные часы, дата сверху, погода'),
        'B':('B · Сбоку','часы внизу слева, картинка свободна'),'C':('C · С капсулой','часы и капсула MayBi: музыка и погода')}
FUN={'now':now,'A':variant_a,'B':variant_b,'C':variant_c}

def stills():
    for v,f in FUN.items():
        im=f();im.convert('RGB').save(f'{OUT}/lock-{v}-clean.png');label(im,*LABELS[v],scale=1.0,pos='tl');im.convert('RGB').save(f'{OUT}/lock-{v}.png')

def ease(x):x=min(1,max(0,x));return x*x*(3-2*x)

def gif(v,path,fps=15,seconds=6.0):
    """Appear (0.6 s), the hint shows, then fades away softly after 3 s; loops back through black."""
    frames=[];n=int(fps*seconds);f=FUN[v]
    cache={}
    for i in range(n):
        t=i/fps
        appear=ease(t/.6);out=ease((t-(seconds-.5))/.5)
        hint=ease((t-.6)/.4)*(1-ease((t-3.4)/1.2))
        rise=(1-appear)*14*K
        key=(round(hint,2),round(rise,1))
        im=cache.get(key) or f(hint=hint,rise=rise) if v!='now' else now(hint=1.0 if t>.6 else 0)
        cache[key]=im
        im=im.copy();black=Image.new('RGBA',(W,H),(0,0,0,int(255*max(1-appear,out))));im.alpha_composite(black)
        sm=im.resize((800,450),Image.LANCZOS).convert('RGB').quantize(224,method=Image.Quantize.FASTOCTREE)
        frames.append(sm)
    frames[0].save(path,save_all=True,append_images=frames[1:],duration=int(1000/fps),loop=0,optimize=True)

if __name__=='__main__':
    import os;os.makedirs(OUT,exist_ok=True)
    stills()
    if len(sys.argv)>2 and sys.argv[2]=='gif':
        for v in ('A','B','C'):gif(v,f'{OUT}/lock-{v}.gif')
