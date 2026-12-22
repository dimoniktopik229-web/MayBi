"""Snow and rain mockups for MayBi (plan item K10.18): current look and three new variants."""
import math, random, sys, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from common import *
from common import _paste_clip

OUT=sys.argv[1] if len(sys.argv)>1 else 'out'

def u(r,a,b):return a+(b-a)*r.random()

class Field:
    """Particles of one variant at one screen size. Sizes are given for a 1080-line screen."""
    def __init__(s,kind,variant,W,H,scale,loop):
        s.kind,s.variant,s.W,s.H,s.scale,s.loop=kind,variant,W,H,scale,loop
        s.layers=[];r=random.Random(hash((kind,variant))%1000+7)
        spec=SPECS[(kind,variant)]
        for L in spec:
            parts=[]
            n=int(L['count']*W*H/(1920*1080)/(scale*scale))
            n=max(2,n)
            period=L['period']
            v=(H+80)/period
            if kind=='Rain':
                # rain wraps an exact number of times per loop so the gif repeats without a seam
                k=max(1,round(v*loop/(H+80)));v=k*(H+80)/loop
            sz=max(.62,scale) if scale<.6 else scale
            for i in range(n):
                p=dict(x=r.random()*W,y=r.random()*(H+80)-40,ph=r.random()*math.tau,
                       amp=u(r,*L.get('sway',(0,0)))*sz,sp=L.get('swayp',(3,5)))
                # sway period divides the loop so the loop is seamless
                per=u(r,*p['sp']);p['sw']=max(1,round(loop/per))*math.tau/loop if L.get('sway') else 0
                p['sprite']=make_sprite(kind,L,r,sz)
                parts.append(p)
            s.layers.append(dict(spec=L,parts=parts,v=v))

    def draw(s,base,t,fade=1.0):
        H=s.H;W=s.W;ang=s.spec_angle()
        for layer in s.layers:
            v=layer['v'];op=layer['spec'].get('opacity',1)*fade
            if op<=0:continue
            for p in layer['parts']:
                yy=(p['y']+v*t+40)%(H+80)-40
                xx=(p['x']+math.tan(ang)*yy+p['amp']*math.sin(p['ph']+p['sw']*t))%W
                paste(base,p['sprite'],xx,yy,op)

    def spec_angle(s):return SPECS[(s.kind,s.variant)][0].get('angle',0) if s.kind=='Rain' else 0

def make_sprite(kind,L,r,sz):
    if kind=='Snow':
        if L.get('style')=='classic':
            d=L['depth'];rad=(1.3+1.6*d)*u(r,.7,1.3)*sz
            return sprite_radial(rad,.38+.5*d,color=(240,247,255))
        rad=u(r,*L['r'])*sz
        return sprite_disc(rad,L['alpha'],blur=L.get('blur',0)*sz,core=L.get('core'),color=(248,250,255),stretch=L.get('stretch',1))
    # rain
    if L.get('style')=='classic':
        d=L['depth'];ln=(18+14*d)*u(r,.7,1.3)*sz
        return sprite_streak(ln,1.05*sz,(.38+.5*d)*150/255,angle=0,color=(200,222,240))
    ln=u(r,*L['len'])*sz
    return sprite_streak(ln,L['width']*sz,L['alpha'],angle=L.get('angle',0),taper=True,blur=L.get('blur',0)*sz,color=L.get('color',(210,226,242)))

def classic(kind):
    if kind=='Snow':return [dict(style='classic',depth=d,count=96,period=13/d,sway=(9*d,9*d),swayp=(2.6+1.7*d,2.6+1.7*d)) for d in (.55,.78,1)]
    return [dict(style='classic',depth=d,count=112,period=1.15/d) for d in (.55,.78,1)]

SOFT_SNOW=[dict(r=(1.0,1.5),alpha=.5,blur=.3,count=170,period=21,sway=(4,8),swayp=(4,7)),
           dict(r=(2.2,3.2),alpha=.8,blur=.7,core=(.45,.18),count=80,period=14,sway=(7,13),swayp=(3.5,6)),
           dict(r=(4.6,6.4),alpha=.6,blur=2.0,core=(.35,.35),stretch=1.12,count=26,period=9.5,sway=(10,18),swayp=(3,5))]
DEPTH_SNOW=[dict(r=(.6,.9),alpha=.34,count=300,period=30,sway=(2,5),swayp=(5,8))]+SOFT_SNOW+\
           [dict(r=(12,19),alpha=.24,blur=6,core=(.6,.06),count=8,period=6,sway=(18,30),swayp=(4,6))]
A=math.radians(6)
SOFT_RAIN=[dict(len=(22,30),width=.8,alpha=.42,count=200,period=1.9,angle=A),
           dict(len=(32,44),width=1.1,alpha=.62,count=100,period=1.3,angle=A),
           dict(len=(50,66),width=1.8,alpha=.5,blur=.6,count=30,period=.95,angle=A)]
DEPTH_RAIN=[dict(len=(10,14),width=.5,alpha=.18,count=420,period=2.6,angle=A)]+SOFT_RAIN+\
           [dict(len=(120,170),width=4.5,alpha=.10,blur=2.6,count=7,period=.75,angle=A)]
SPECS={('Snow','now'):classic('Snow'),('Rain','now'):classic('Rain'),
       ('Snow','A'):SOFT_SNOW,('Snow','B'):DEPTH_SNOW,('Snow','C'):SOFT_SNOW,
       ('Rain','A'):SOFT_RAIN,('Rain','B'):DEPTH_RAIN,('Rain','C'):SOFT_RAIN}

def haze(W,H,kind,strength=1.0):
    """B: a soft band of mist low on the screen and a faint cool veil (drawn once, never animated)."""
    a=np.zeros((H,W),float);y=np.linspace(0,1,H)[:,None]
    a+=np.clip((y-.55)/.45,0,1)**1.6*(40 if kind=='Snow' else 34)*strength
    a+=6*strength
    im=Image.new('RGBA',(W,H),(214,224,236,0));im.putalpha(Image.fromarray(np.clip(a,0,255).astype('uint8'),'L'))
    return im

def overcast(W,H):
    return Image.new('RGBA',(W,H),(6,10,18,26))

def cap_profile(x0,x1,seed,scale):
    r=random.Random(seed);n=max(4,int((x1-x0)/(28*scale)))
    knots=[u(r,3.5,8.5)*scale for _ in range(n+1)]
    xs=np.linspace(x0,x1,int(x1-x0)+1);k=(xs-x0)/(x1-x0)*n
    i=np.clip(k.astype(int),0,n-1);f=k-i;f=f*f*(3-2*f)
    h=np.array(knots)[i]*(1-f)+np.array(knots)[i+1]*f
    edge=np.clip(np.minimum(xs-x0,x1-xs)/(14*scale),0,1)**.6
    return xs,h*edge

def snow_cap(base,x0,x1,y,seed,scale,ss=3):
    """Snow resting on a top edge: a soft lumpy band with a cool underside."""
    xs,h=cap_profile(x0,x1,seed,scale)
    pad=int(12*scale)+4;W=int(x1-x0)+2*pad;Hh=int(h.max())+2*pad
    m=Image.new('L',(W*ss,Hh*ss),0);d=ImageDraw.Draw(m)
    pts=[((xx-x0+pad)*ss,(Hh-pad-hh)*ss) for xx,hh in zip(xs,h)]
    d.polygon(pts+[((x1-x0+pad)*ss,(Hh-pad+1)*ss),(pad*ss,(Hh-pad+1)*ss)],fill=255)
    m=m.resize((W,Hh),Image.LANCZOS).filter(ImageFilter.GaussianBlur(.5*scale+.3))
    body=Image.new('RGBA',(W,Hh),(242,246,252,0));body.putalpha(m)
    sh=m.filter(ImageFilter.GaussianBlur(3*scale+1)).point(lambda v:int(v*.35))
    shadow=Image.new('RGBA',(W,Hh),(10,14,24,0));shadow.putalpha(sh)
    # cool shading toward the bottom of the band
    grad=Image.new('L',(1,Hh));[grad.putpixel((0,yy),int(max(0,min(255,(yy-(Hh-pad-h.max()))/(h.max()+1)*90)))) for yy in range(Hh)]
    shade=Image.new('RGBA',(W,Hh),(150,170,200,0));shade.putalpha(Image.composite(grad.resize((W,Hh)),Image.new('L',(W,Hh),0),m))
    ox=int(x0-pad);oy=int(y-Hh+pad)
    _paste_clip(base,shadow,ox,oy+int(2*scale));_paste_clip(base,body,ox,oy);_paste_clip(base,shade,ox,oy)

def splashes(base,x0,x1,y,t,seed,scale,count=10,loop=4.0):
    """Rain hitting a top edge: tiny droplets jump up and fall back, each splash lives 0.4 s."""
    r=random.Random(seed);d=ImageDraw.Draw(base)
    for i in range(max(3,int(count*min(1,scale*1.6)))):
        x=u(r,x0+12*scale,x1-12*scale);ph=r.random()*loop;life=.42
        cyc=loop/max(1,round(loop/1.4));k=((t+ph)%cyc)/life
        if k>1:continue
        # a short bright tick where the drop lands
        a=int(170*(1-k));d.line((x-4*scale*(1-k*.5),y-.5,x+4*scale*(1-k*.5),y-.5),fill=(215,230,245,a),width=1)
        for j in range(3):
            vx=(j-1)*u(r,10,18)*scale;vy=u(r,26,40)*scale
            px=x+vx*k*1.2;py=y-1-(vy*k-38*scale*k*k)
            rr=max(.8,1.6*scale)
            d.ellipse((px-rr,py-rr,px+rr,py+rr),fill=(220,234,248,int(210*(1-k))))

def wet_edge(base,x0,x1,y,scale):
    """A thin wet highlight along the top edge (rain, variant C)."""
    ov=Image.new('RGBA',base.size,(0,0,0,0));d=ImageDraw.Draw(ov)
    d.line((x0+14*scale,y,x1-14*scale,y),fill=(225,238,252,150),width=max(1,int(1.4*scale)))
    base.alpha_composite(ov.filter(ImageFilter.GaussianBlur(.6)))

class Scene:
    def __init__(s,kind,variant,W,H,loop=5.12):
        s.kind,s.variant,s.W,s.H=kind,variant,W,H
        s.scale=H/1080
        sc=s.scale
        bg=wallpaper(W,H)
        if kind=='Rain' and variant!='now':bg.alpha_composite(overcast(W,H))
        if variant=='B':bg.alpha_composite(haze(W,H,kind))
        s.bg=bg
        # foreground: window, dock, island over a transparent layer; built from the wallpaper so the glass has something to blur
        fgbase=wallpaper(W,H)
        s.win=(W*.6,H*.19,W*.925,H*.62)
        window(fgbase,s.win,scale=sc*1.2)
        s.dock=dock(fgbase,W,H,scale=sc*1.2)
        island(fgbase,W,scale=sc*1.2)
        mask=Image.new('L',(W,H),0);md=ImageDraw.Draw(mask)
        x0,y0,x1,y1=s.win;md.rounded_rectangle((x0,y0,x1,y1),10*sc*1.2,fill=255)
        dx0,dy0,dx1,dy1=s.dock;md.rounded_rectangle((dx0,dy0,dx1,dy1),20*sc*1.2,fill=255)
        md.rounded_rectangle(((W-300*sc*1.2)/2,0,(W+300*sc*1.2)/2,34*sc*1.2),17*sc*1.2,fill=255)
        # window shadow sits on the wallpaper too
        sh=soft_shadow((W,H),(x0,y0+10*sc,x1,y1+14*sc),12*sc,24*sc,150)
        s.shadow=Image.merge('RGBA',(Image.new('L',(W,H),0),)*3+(sh,))
        s.fg=Image.new('RGBA',(W,H),(0,0,0,0));s.fg.paste(fgbase,(0,0),mask)
        s.field=Field(kind,variant,W,H,max(sc,.0001),loop);s.loop=loop

    def frame(s,t,crossfade=False):
        im=s.bg.copy()
        if crossfade and s.kind=='Snow':
            a=t/s.loop
            s.field.draw(im,t,a);s.field.draw(im,t-s.loop,1-a)
        else:s.field.draw(im,t)
        im.alpha_composite(s.shadow);im.alpha_composite(s.fg)
        sc=s.scale*1.2
        if s.variant=='C':
            x0,y0,x1,y1=s.win;dx0,dy0,dx1,dy1=s.dock
            if s.kind=='Snow':
                snow_cap(im,x0+6*sc,x1-30*sc,y0+1,11,sc);snow_cap(im,dx0+8*sc,dx1-8*sc,dy0+1,5,sc)
            else:
                wet_edge(im,x0,x1,y0,sc);wet_edge(im,dx0,dx1,dy0,sc)
                splashes(im,x0,x1,y0,t,3,sc,count=16,loop=s.loop);splashes(im,dx0,dx1,dy0,t,8,sc,count=22,loop=s.loop)
        return im

NAMES={'now':('Сейчас','как в ветке test'),'A':('A · Мягкий','мягкие хлопья, три слоя'),'B':('B · Глубина','пять слоёв, дымка внизу'),'C':('C · Оседает','A + снег ложится на края')}
RNAMES={'now':('Сейчас','как в ветке test'),'A':('A · Мягкий','тонкие капли с хвостом'),'B':('B · Глубина','морось, дымка, капли у самых глаз'),'C':('C · Брызги','A + капли разбиваются о края')}

def still(kind,variant,W=1600,H=900,t=1.3):
    sc=Scene(kind,variant,W,H);im=sc.frame(t)
    nm=(NAMES if kind=='Snow' else RNAMES)[variant]
    label(im,nm[0],nm[1],scale=1.0)
    return im

def zoom(kind,variant,W=1600,H=900,t=1.3,box=(560,330,1040,600)):
    sc=Scene(kind,variant,W,H);im=sc.frame(t).crop(box).resize(((box[2]-box[0])*2,(box[3]-box[1])*2),Image.LANCZOS)
    return im

def grid_gif(kind,path,frames=64,fps=12.5,W=640,H=360):
    loop=frames/fps
    scenes=[Scene(kind,v,W,H,loop=loop) for v in ('now','A','B','C')]
    names=NAMES if kind=='Snow' else RNAMES
    out=[]
    for i in range(frames):
        t=i/fps;g=Image.new('RGBA',(W*2+6,H*2+6),(20,20,19,255))
        for j,(sc,v) in enumerate(zip(scenes,('now','A','B','C'))):
            f=sc.frame(t,crossfade=True);label(f,names[v][0],None,scale=.75)
            g.paste(f,((j%2)*(W+6),(j//2)*(H+6)))
        out.append(g.convert('RGB').quantize(192,method=Image.Quantize.FASTOCTREE))
    out[0].save(path,save_all=True,append_images=out[1:],duration=int(1000/fps),loop=0,optimize=True)

if __name__=='__main__':
    os.makedirs(OUT,exist_ok=True)
    what=sys.argv[2] if len(sys.argv)>2 else 'stills'
    for kind,tag in (('Snow','snow'),('Rain','rain')):
        if what in ('stills','all'):
            for v in ('now','A','B','C'):
                still(kind,v).convert('RGB').save(f'{OUT}/{tag}-{v}.png')
                zoom(kind,v).convert('RGB').save(f'{OUT}/{tag}-{v}-zoom.png')
        if what in ('gif','all'):
            grid_gif(kind,f'{OUT}/{tag}-compare.gif',**({'frames':56,'fps':12.5} if kind=='Snow' else {'frames':40,'fps':16}))
