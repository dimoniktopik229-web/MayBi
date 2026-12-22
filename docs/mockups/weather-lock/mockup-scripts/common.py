"""Shared pieces for the weather and lock screen mockups: wallpaper, MayBi island, dock, a window."""
import math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

REPO='/home/claude/maybi'
WP_PATH=REPO+'/website/assets/afterglow-coast.png'
MANROPE=REPO+'/website/assets/fonts/Manrope.ttf'
INTER='/usr/share/fonts/opentype/inter/Inter-%s.otf'

def manrope(size,weight=400):
    f=ImageFont.truetype(MANROPE,int(size));f.set_variation_by_axes([weight]);return f
def inter(size,w='Regular'):return ImageFont.truetype(INTER%w,int(size))

def wallpaper(W,H,dim=1.0):
    im=Image.open(WP_PATH).convert('RGB')
    s=max(W/im.width,H/im.height);im=im.resize((math.ceil(im.width*s),math.ceil(im.height*s)),Image.LANCZOS)
    x=(im.width-W)//2;y=(im.height-H)//2;im=im.crop((x,y,x+W,y+H))
    if dim!=1.0:im=Image.eval(im,lambda v:int(v*dim))
    return im.convert('RGBA')

def soft_shadow(size,box,radius,blur,alpha):
    sh=Image.new('L',size,0);ImageDraw.Draw(sh).rounded_rectangle(box,radius,fill=alpha)
    return sh.filter(ImageFilter.GaussianBlur(blur))

def glass(base,box,radius,tint=(28,30,34),alpha=150,rim=60,blur=18,shadow=True):
    """Frosted glass rectangle over base (in place)."""
    x0,y0,x1,y1=[int(v) for v in box]
    if shadow:
        sh=soft_shadow(base.size,(x0,y0+6,x1,y1+6),radius,14,90)
        base.alpha_composite(Image.merge('RGBA',(Image.new('L',base.size,0),)*3+(sh,)))
    region=base.crop((x0,y0,x1,y1)).filter(ImageFilter.GaussianBlur(blur))
    m=Image.new('L',(x1-x0,y1-y0),0);ImageDraw.Draw(m).rounded_rectangle((0,0,x1-x0-1,y1-y0-1),radius,fill=255)
    base.paste(region,(x0,y0),m)
    ov=Image.new('RGBA',base.size,(0,0,0,0));d=ImageDraw.Draw(ov)
    d.rounded_rectangle(box,radius,fill=tint+(alpha,))
    d.rounded_rectangle(box,radius,outline=(255,255,255,rim),width=1)
    # thin top highlight
    d.line((x0+radius,y0+1,x1-radius,y0+1),fill=(255,255,255,int(rim*1.2)),width=1)
    base.alpha_composite(ov)

ICON_COLORS=[(76,132,235),(242,160,124),(94,184,120),(232,170,70),(160,104,230),(230,90,90),(70,190,210),(200,200,206),(120,150,240)]

def island(base,W,scale=1.0,text='16:20'):
    d=ImageDraw.Draw(base);w=300*scale;h=34*scale;x=(W-w)/2
    d.rounded_rectangle((x,-20*scale,x+w,h),17*scale,fill=(6,7,8,255))
    d.text((x+22*scale,h/2),text,font=manrope(15*scale,600),fill=(246,243,238),anchor='lm')
    # small spark dot and wave
    d.ellipse((x+w-34*scale,h/2-5*scale,x+w-24*scale,h/2+5*scale),fill=(242,160,124))
    for i,hh in enumerate((6,11,8,13,7)):
        cx=x+w-70*scale+i*6*scale;d.rounded_rectangle((cx,h/2-hh*scale/2,cx+3*scale,h/2+hh*scale/2),1.5*scale,fill=(200,200,206))

def dock(base,W,H,scale=1.0,n=9):
    size=44*scale;gap=10*scale;pad=12*scale
    w=n*size+(n-1)*gap+2*pad;h=size+2*pad;x=(W-w)/2;y=H-h-12*scale
    glass(base,(x,y,x+w,y+h),20*scale,alpha=120,blur=int(16*scale)+1)
    d=ImageDraw.Draw(base)
    for i in range(n):
        ix=x+pad+i*(size+gap);c=ICON_COLORS[i%len(ICON_COLORS)]
        d.rounded_rectangle((ix,y+pad,ix+size,y+pad+size),11*scale,fill=c+(255,))
        d.rounded_rectangle((ix+size*.3,y+pad+size*.3,ix+size*.7,y+pad+size*.7),4*scale,outline=(255,255,255,210),width=max(1,int(2*scale)))
    d.ellipse((x+pad+size/2-2*scale,y+h-6*scale,x+pad+size/2+2*scale,y+h-2*scale),fill=(246,243,238))
    return (x,y,x+w,y+h)

def window(base,box,scale=1.0,title='Документы'):
    x0,y0,x1,y1=box
    sh=soft_shadow(base.size,(x0,y0+10*scale,x1,y1+14*scale),12*scale,24*scale,150)
    base.alpha_composite(Image.merge('RGBA',(Image.new('L',base.size,0),)*3+(sh,)))
    d=ImageDraw.Draw(base)
    d.rounded_rectangle(box,10*scale,fill=(32,32,31,255),outline=(70,70,68,255))
    d.rectangle((x0+1,y0+40*scale,x1-1,y0+41*scale),fill=(52,52,50))
    d.text((x0+16*scale,y0+20*scale),title,font=inter(13*scale,'Medium'),fill=(246,243,238),anchor='lm')
    for i,c in enumerate(((140,137,131),)*3):
        cx=x1-22*scale-i*30*scale;d.line((cx-5*scale,y0+20*scale,cx+5*scale,y0+20*scale),fill=c,width=max(1,int(scale)))
    # sidebar and rows
    d.rectangle((x0+1,y0+42*scale,x0+150*scale,y1-1),fill=(25,25,24))
    for i in range(6):
        d.rounded_rectangle((x0+14*scale,y0+60*scale+i*30*scale,x0+120*scale-i*7*scale,y0+70*scale+i*30*scale),4*scale,fill=(60,59,56))
    for i in range(int((y1-y0-80*scale)//36/scale)):
        yy=y0+62*scale+i*36*scale
        d.rounded_rectangle((x0+168*scale,yy,x0+190*scale,yy+22*scale),4*scale,fill=(232,170,70) if i%3 else (90,130,220))
        d.rounded_rectangle((x0+202*scale,yy+6*scale,x0+(330-(i*23)%90)*scale,yy+15*scale),4*scale,fill=(78,77,74))
        d.rounded_rectangle((x1-110*scale,yy+6*scale,x1-30*scale,yy+15*scale),4*scale,fill=(58,57,54))

def label(base,text,sub=None,scale=1.0,pos='tl'):
    d=ImageDraw.Draw(base);f=manrope(15*scale,700);fs=inter(12*scale,'Regular')
    tw=d.textlength(text,font=f);sw=d.textlength(sub,font=fs) if sub else 0
    w=max(tw,sw)+28*scale;h=(52 if sub else 32)*scale
    x=16*scale;y=16*scale if pos=='tl' else base.size[1]-h-16*scale
    ov=Image.new('RGBA',base.size,(0,0,0,0));od=ImageDraw.Draw(ov)
    od.rounded_rectangle((x,y,x+w,y+h),12*scale,fill=(0,0,0,150),outline=(255,255,255,50))
    base.alpha_composite(ov)
    d.text((x+14*scale,y+8*scale),text,font=f,fill=(255,255,255))
    if sub:d.text((x+14*scale,y+30*scale),sub,font=fs,fill=(210,208,202))

def sprite_disc(r,alpha,blur=0.0,core=None,color=(255,255,255),stretch=1.0,ss=4):
    """Antialiased disc sprite. core=(radius_frac, extra_alpha) adds a brighter centre."""
    pad=int(math.ceil(blur*3+2));R=r*ss
    w=int(2*(r+pad)*ss);h=int(2*(r*stretch+pad)*ss)
    m=Image.new('L',(w,h),0);d=ImageDraw.Draw(m)
    cx,cy=w/2,h/2;d.ellipse((cx-R,cy-R*stretch,cx+R,cy+R*stretch),fill=int(255*alpha))
    if core:
        cr=R*core[0];d.ellipse((cx-cr,cy-cr*stretch,cx+cr,cy+cr*stretch),fill=int(255*min(1,alpha+core[1])))
    m=m.resize((w//ss,h//ss),Image.LANCZOS)
    if blur>0:m=m.filter(ImageFilter.GaussianBlur(blur))
    sp=Image.new('RGBA',m.size,color+(0,));sp.putalpha(m);return sp

def sprite_radial(r,alpha,stops=((0,1),(.55,.84),(1,0)),color=(255,255,255),ss=4):
    """Radial gradient disc like WPF RadialGradientBrush (current flakes)."""
    n=int(math.ceil(r+1))*2*ss;yy,xx=np.mgrid[0:n,0:n];c=n/2
    d=np.sqrt((xx-c+.5)**2+(yy-c+.5)**2)/(r*ss)
    xs=[s[0] for s in stops];ys=[s[1] for s in stops]
    a=np.interp(d,xs,ys);a[d>1]=0
    m=Image.fromarray((a*alpha*255).astype('uint8'),'L').resize((n//ss,n//ss),Image.LANCZOS)
    sp=Image.new('RGBA',m.size,color+(0,));sp.putalpha(m);return sp

def sprite_streak(length,width,alpha,angle=0.0,taper=False,blur=0.0,color=(200,222,240),ss=4):
    """A rain streak pointing down along angle (radians from vertical). taper: transparent tail at the top."""
    L=length*ss;Wd=max(1,width*ss);pad=int((blur*3+3)*ss)
    w=int(abs(math.sin(angle))*L+Wd+2*pad);h=int(abs(math.cos(angle))*L+Wd+2*pad)
    m=Image.new('L',(w,h),0);d=ImageDraw.Draw(m)
    x0=pad+Wd/2 if angle>=0 else w-pad-Wd/2;y0=pad+Wd/2
    steps=24 if taper else 1
    for i in range(steps):
        t0=i/steps;t1=(i+1)/steps
        a=alpha*((t1**1.6) if taper else 1)
        p0=(x0+math.sin(angle)*L*t0,y0+math.cos(angle)*L*t0);p1=(x0+math.sin(angle)*L*t1,y0+math.cos(angle)*L*t1)
        wd=Wd*(.45+.55*t1) if taper else Wd
        d.line((p0,p1),fill=int(255*a),width=int(max(1,wd)))
    if not taper:
        r=Wd/2;e=(x0+math.sin(angle)*L,y0+math.cos(angle)*L)
        for px,py in ((x0,y0),e):d.ellipse((px-r,py-r,px+r,py+r),fill=int(255*alpha))
    m=m.resize((max(1,w//ss),max(1,h//ss)),Image.LANCZOS)
    if blur>0:m=m.filter(ImageFilter.GaussianBlur(blur))
    sp=Image.new('RGBA',m.size,color+(0,));sp.putalpha(m);return sp

def paste(base,sp,x,y,opacity=1.0):
    if opacity<=0:return
    if opacity<1:
        a=sp.getchannel('A').point(lambda v:int(v*opacity));sp=sp.copy();sp.putalpha(a)
    w,h=sp.size;base.alpha_composite(sp,(int(round(x-w/2)),int(round(y-h/2)))) if 0<=int(round(x-w/2)) and 0<=int(round(y-h/2)) and int(round(x-w/2))+w<=base.size[0] and int(round(y-h/2))+h<=base.size[1] else _paste_clip(base,sp,int(round(x-w/2)),int(round(y-h/2)))

def _paste_clip(base,sp,x,y):
    W,H=base.size;w,h=sp.size
    l=max(0,-x);t=max(0,-y);r=min(w,W-x);b=min(h,H-y)
    if r<=l or b<=t:return
    base.alpha_composite(sp.crop((l,t,r,b)),(x+l,y+t))
