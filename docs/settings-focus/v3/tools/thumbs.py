"""Sub-page pictures for the settings sidebar, in the style of mockup v3-7: small crisp scenes."""
import sys, math, os
from PIL import Image, ImageDraw, ImageFilter, ImageChops

WALL = Image.open(sys.argv[1]).convert('RGB')
OUT = sys.argv[2]
A = (242, 160, 124)  # peach accent
W, H = 264, 168
K = 4


def vgrad(w, h, c1, c2):
    g = Image.new('RGB', (1, h))
    for y in range(h):
        t = y / max(1, h - 1)
        g.putpixel((0, y), tuple(int(c1[i] + (c2[i] - c1[i]) * t) for i in range(3)))
    return g.resize((w, h))


def cover(img, w, h, fx=0.5, fy=0.5):
    iw, ih = img.size
    s = max(w / iw, h / ih)
    r = img.resize((int(iw * s + 1), int(ih * s + 1)), Image.LANCZOS)
    x = int((r.size[0] - w) * fx); y = int((r.size[1] - h) * fy)
    return r.crop((x, y, x + w, y + h))


def mask(w, h, r):
    m = Image.new('L', (w, h), 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, w - 1, h - 1), r, fill=255)
    return m


class Scene:
    def __init__(self, bg='wall', c1=None, c2=None, fx=.3, fy=.55):
        self.w, self.h = W * K, H * K
        self.u = self.h / 30.0
        if bg == 'wall':
            self.im = cover(WALL, self.w, self.h, fx, fy).convert('RGBA')
        else:
            self.im = vgrad(self.w, self.h, c1, c2).convert('RGBA')
        self.d = ImageDraw.Draw(self.im, 'RGBA')

    def lw(self, f=.6):
        return max(1, int(f * self.u))

    def X(self, f): return self.w * f

    def island(self, cx=.5, wf=.34, y=1.6, hh=4.2, open_=False):
        u = self.u
        x0, x1 = self.X(cx - wf / 2), self.X(cx + wf / 2)
        self.d.rounded_rectangle((x0, y * u, x1, (y + hh) * u), hh * u / 2 if not open_ else 2.4 * u, fill=(8, 8, 10, 245))
        return x0, x1

    def win(self, x0, y0, x1, y1, a=235, bar=True):
        u = self.u
        self.d.rounded_rectangle((x0, y0, x1, y1), 2.2 * u, fill=(30, 31, 34, a), outline=(255, 255, 255, 80), width=self.lw())
        if bar:
            self.d.rectangle((x0 + .8 * u, y0 + .8 * u, x1 - .8 * u, y0 + 3 * u), fill=(255, 255, 255, 34))

    def glass(self, x0, y0, x1, y1, r=2.2, a=70):
        self.d.rounded_rectangle((x0, y0, x1, y1), r * self.u, fill=(255, 255, 255, a), outline=(255, 255, 255, 140), width=self.lw())

    def line(self, x0, y, x1, a=150, t=1.6, col=(255, 255, 255)):
        u = self.u
        self.d.rounded_rectangle((x0, y, x1, y + t * u), t * u / 2, fill=col + (a,))

    def glow(self, box, col, blur=3.0, a=200, r=6):
        g = Image.new('RGBA', self.im.size, (0, 0, 0, 0))
        ImageDraw.Draw(g).rounded_rectangle(box, r * self.u, fill=col + (a,))
        self.im.alpha_composite(g.filter(ImageFilter.GaussianBlur(blur * self.u)))
        self.d = ImageDraw.Draw(self.im, 'RGBA')

    def dock(self, y=None, n=5):
        u = self.u
        y = self.h - 7.2 * u if y is None else y
        self.glass(self.X(.3), y, self.X(.7), y + 4.8 * u, 2.4, 70)
        cols = [(90, 150, 255), (255, 195, 70), (70, 190, 230), (250, 100, 120), (170, 170, 178)][:n]
        step = (self.X(.4) - 2 * u) / n
        for i, c in enumerate(cols):
            x = self.X(.3) + u + i * step + (step - 3.2 * u) / 2
            self.d.rounded_rectangle((x, y + .8 * u, x + 3.2 * u, y + 4 * u), .9 * u, fill=c)

    def save(self, name):
        u = self.u
        self.im.putalpha(ImageChops.multiply(self.im.getchannel('A'), mask(self.w, self.h, int(2.2 * u))))
        self.im.resize((W, H), Image.LANCZOS).save(os.path.join(OUT, 'page-' + name + '.png'))


def robot(s, cx, cy, size):
    u = s.u; r = size * u
    s.d.rounded_rectangle((cx - r, cy - r * .8, cx + r, cy + r * .8), r * .35, fill=(48, 50, 56), outline=(120, 124, 132), width=s.lw(.5))
    s.d.rounded_rectangle((cx - r * .7, cy - r * .5, cx + r * .7, cy + r * .5), r * .25, fill=(14, 14, 16))
    for dx in (-.32, .32):
        s.d.rounded_rectangle((cx + dx * r - r * .12, cy - r * .12, cx + dx * r + r * .12, cy + r * .12), r * .05, fill=(255, 170, 70))
    s.d.rounded_rectangle((cx - r * .45, cy - r * 1.15, cx + r * .45, cy - r * .8), r * .2, fill=(60, 150, 170))


def cursor(s, x, y, size, col=(255, 255, 255)):
    u = s.u; k = size * u
    pts = [(x, y), (x, y + 10 * k / 6), (x + 2.6 * k / 6, y + 7.6 * k / 6), (x + 4.4 * k / 6, y + 11.2 * k / 6),
           (x + 5.8 * k / 6, y + 10.5 * k / 6), (x + 4 * k / 6, y + 7 * k / 6), (x + 7 * k / 6, y + 7 * k / 6)]
    s.d.polygon(pts, fill=col, outline=(20, 20, 22))


def make():
    u = None
    # Island and capsules
    s = Scene(); u = s.u
    x0, x1 = s.island(wf=.36, y=6, hh=5)
    for xa, dirn in ((x0, -1), (x1, 1)):
        s.d.line((xa + dirn * 1.2 * u, 8.5 * u, xa + dirn * 4.4 * u, 8.5 * u), fill=A + (255,), width=s.lw(1))
        s.d.polygon([(xa + dirn * 5.6 * u, 8.5 * u), (xa + dirn * 4.2 * u, 7.4 * u), (xa + dirn * 4.2 * u, 9.6 * u)], fill=A)
    s.d.line((s.X(.5), 13 * u, s.X(.5), 17.5 * u), fill=A + (255,), width=s.lw(1))
    s.d.polygon([(s.X(.5), 18.8 * u), (s.X(.5) - 1.1 * u, 17.4 * u), (s.X(.5) + 1.1 * u, 17.4 * u)], fill=A)
    s.save('Layout')

    s = Scene(); u = s.u
    s.d.rounded_rectangle((s.X(.33), -2.6 * u, s.X(.67), 1.6 * u), 2 * u, fill=(8, 8, 10, 245))
    s.d.rounded_rectangle((s.X(.33), 3 * u, s.X(.67), 8 * u), 2.5 * u, outline=(255, 255, 255, 200), width=s.lw(.7))
    for i in range(5):
        y = 4.2 * u + i * .0
    s.d.line((s.X(.5), 9.4 * u, s.X(.5), 12.5 * u), fill=(255, 255, 255, 200), width=s.lw(.8))
    s.d.polygon([(s.X(.5), 8.6 * u), (s.X(.5) - 1 * u, 10 * u), (s.X(.5) + 1 * u, 10 * u)], fill=(255, 255, 255, 220))
    s.save('Visibility')

    s = Scene(); u = s.u
    s.island(wf=.34, y=3, hh=5)
    cursor(s, s.X(.55), 6.4 * u, 7)
    for r in (2.4, 4.0):
        s.d.ellipse((s.X(.55) - r * u, 6.4 * u - r * u, s.X(.55) + r * u, 6.4 * u + r * u), outline=A + (200,), width=s.lw(.6))
    s.save('Controls')

    s = Scene(); u = s.u
    s.island(wf=.44, y=3, hh=5.4)
    s.line(s.X(.33), 5.2 * u, s.X(.44), a=210, t=1.4)
    robot(s, s.X(.6), 5.7 * u, 2.0)
    s.save('IslandPet')

    s = Scene(); u = s.u
    s.island(wf=.28, y=2.4, hh=4.6)
    for cx, col in ((.18, (110, 210, 140)), (.82, (110, 170, 255))):
        s.d.rounded_rectangle((s.X(cx - .1), 2.6 * u, s.X(cx + .1), 6.6 * u), 2 * u, fill=(8, 8, 10, 235))
        s.d.ellipse((s.X(cx - .07), 3.6 * u, s.X(cx - .07) + 2 * u, 5.6 * u), fill=col)
        s.line(s.X(cx - .02), 4 * u, s.X(cx + .07), a=180, t=1.2)
    s.save('ActivityCapsules')

    # Panels and windows
    s = Scene(); u = s.u
    s.d.rectangle((0, s.h - 3.4 * u, s.w, s.h), fill=(16, 16, 18, 230))
    s.d.rounded_rectangle((s.w / 2 - 1.3 * u, s.h - 2.7 * u, s.w / 2 + 1.3 * u, s.h - .7 * u), .5 * u, fill=(110, 170, 255))
    box = (s.X(.27), 3 * u, s.X(.73), s.h - 5 * u)
    pic = vgrad(int(box[2] - box[0]), int(box[3] - box[1]), (120, 96, 170), (232, 140, 120)).convert('RGBA')
    pic.putalpha(mask(pic.size[0], pic.size[1], int(2.4 * u)))
    s.im.alpha_composite(pic, (int(box[0]), int(box[1]))); s.d = ImageDraw.Draw(s.im, 'RGBA')
    s.d.rounded_rectangle(box, 2.4 * u, outline=(255, 255, 255, 120), width=s.lw())
    for r_ in range(2):
        for c_ in range(4):
            x = s.X(.33) + c_ * s.X(.09); y = 8 * u + r_ * 5.4 * u
            s.d.rounded_rectangle((x, y, x + 3.4 * u, y + 3.4 * u), .9 * u, fill=(255, 255, 255, 190))
    s.save('StartMenuAppearance')

    s = Scene(); u = s.u
    s.d.rectangle((0, s.h - 3.4 * u, s.w, s.h), fill=(16, 16, 18, 230))
    s.d.rounded_rectangle((s.w / 2 - 1.3 * u, s.h - 2.7 * u, s.w / 2 + 1.3 * u, s.h - .7 * u), .5 * u, fill=(110, 170, 255))
    s.d.rounded_rectangle((s.X(.24), 3 * u, s.X(.76), s.h - 5 * u), 2.4 * u, fill=(28, 28, 31, 240), outline=(255, 255, 255, 70), width=s.lw())
    robot(s, s.X(.5), 13 * u, 4.2)
    s.save('StartPet')

    s = Scene(); u = s.u
    s.glass(s.X(.14), 7 * u, s.X(.86), 22 * u, 3, 55)
    cols = [(90, 150, 255), (255, 195, 70), (250, 110, 100), (100, 205, 140), (180, 140, 255)]
    for i, c in enumerate(cols):
        x = s.X(.2) + i * s.X(.13)
        s.d.rounded_rectangle((x, 11 * u, x + 5 * u, 16 * u), 1.3 * u, fill=c)
        s.line(x + .6 * u, 17.6 * u, x + 4.4 * u, a=170, t=1)
    s.save('Launch')

    # Desktop
    s = Scene(); u = s.u
    for i, (fx, fy) in enumerate(((.15, .3), (.5, .7), (.85, .4))):
        x = s.X(.12) + i * s.X(.27); y = 8 * u - i * 1.4 * u
        tile = cover(WALL, int(s.X(.22)), int(12 * u), fx, fy).convert('RGBA')
        if i == 1:
            tile = vgrad(tile.size[0], tile.size[1], (120, 96, 170), (232, 140, 120)).convert('RGBA')
        if i == 2:
            tile = vgrad(tile.size[0], tile.size[1], (40, 70, 110), (110, 200, 220)).convert('RGBA')
        tile.putalpha(mask(tile.size[0], tile.size[1], int(1.4 * u)))
        s.im.alpha_composite(tile, (int(x), int(y)))
        s.d = ImageDraw.Draw(s.im, 'RGBA')
        s.d.rounded_rectangle((x, y, x + tile.size[0], y + tile.size[1]), 1.4 * u, outline=(255, 255, 255, 200 if i == 1 else 110), width=s.lw(.8 if i == 1 else .5))
    s.save('Wallpapers')

    s = Scene('grad', (118, 88, 168), (226, 132, 118)); u = s.u
    s.d.ellipse((s.X(.12), 6 * u, s.X(.12) + 12 * u, 18 * u), fill=(255, 210, 150, 210))
    s.d.polygon([(s.X(.5), 5 * u), (s.X(.62), 20 * u), (s.X(.38), 20 * u)], fill=(120, 220, 210, 220))
    s.d.rounded_rectangle((s.X(.68), 9 * u, s.X(.9), 21 * u), 2.4 * u, fill=(255, 255, 255, 150))
    s.save('Sandbox')

    s = Scene(); u = s.u
    import random
    random.seed(7)
    for _ in range(70):
        x = random.uniform(0, s.w); y = random.uniform(0, s.h); r = random.uniform(.25, .7) * u
        s.d.ellipse((x - r, y - r, x + r, y + r), fill=(255, 255, 255, random.randint(150, 240)))
    s.save('Effects')

    s = Scene(); u = s.u
    cursor(s, s.X(.44), 6 * u, 10)
    for i in range(4):
        r = (2.6 - i * .5) * u; x = s.X(.36) - i * 3.2 * u; y = 9 * u - i * 1.6 * u
        s.d.ellipse((x - r, y - r, x + r, y + r), fill=A + (220 - i * 45,))
    s.save('Cursors')

    # Widgets and tools
    s = Scene(); u = s.u
    s.d.rounded_rectangle((s.X(.2), 2 * u, s.X(.8), 24 * u), 3 * u, fill=(10, 10, 12, 235))
    cols = [(110, 210, 140), (255, 190, 80), (110, 170, 255), (250, 120, 150)]
    for i, c in enumerate(cols):
        x = s.X(.26) + (i % 2) * s.X(.25); y = 5 * u + (i // 2) * 9.4 * u
        s.d.rounded_rectangle((x, y, x + s.X(.22), y + 8 * u), 1.8 * u, fill=(36, 37, 40))
        s.d.ellipse((x + 1.2 * u, y + 1.2 * u, x + 3.6 * u, y + 3.6 * u), fill=c)
        s.line(x + 1.2 * u, y + 5.4 * u, x + s.X(.17), a=120, t=1)
    s.save('Content')

    s = Scene(); u = s.u
    s.glass(s.X(.1), 5 * u, s.X(.46), 22 * u, 2.4, 70)
    s.glass(s.X(.54), 5 * u, s.X(.9), 22 * u, 2.4, 70)
    for j, x in enumerate((s.X(.14), s.X(.58))):
        for i in range(3):
            s.line(x, 9 * u + i * 4 * u, x + s.X(.18 if i else .26), a=200, t=1.4)
            if j == 0:
                s.line(x + s.X(.2), 9 * u + i * 4 * u, x + s.X(.28), a=230, t=1.4, col=(110, 210, 140))
    s.d.rounded_rectangle((s.X(.54), 5 * u, s.X(.9), 22 * u), 2.4 * u, outline=A + (255,), width=s.lw(.9))
    s.save('WidgetBuilder')

    s = Scene(); u = s.u
    s.glass(s.X(.18), 4 * u, s.X(.82), 25 * u, 3, 70)
    c = (s.X(.33), 11 * u)
    s.d.ellipse((c[0] - 3 * u, c[1] - 3 * u, c[0] + 3 * u, c[1] + 3 * u), fill=(255, 200, 80))
    s.d.ellipse((c[0] - 2 * u, c[1] - .4 * u, c[0] + 4.6 * u, c[1] + 4.2 * u), fill=(240, 242, 248))
    s.d.ellipse((c[0] + 1 * u, c[1] - 1.8 * u, c[0] + 6.4 * u, c[1] + 3.6 * u), fill=(240, 242, 248))
    s.line(s.X(.52), 8.5 * u, s.X(.74), a=235, t=3.2)
    s.line(s.X(.52), 14 * u, s.X(.68), a=150, t=1.4)
    for i in range(5):
        x = s.X(.24) + i * s.X(.11)
        s.line(x, 19.5 * u, x + s.X(.06), a=150, t=1.2)
    s.save('Weather')

    s = Scene(); u = s.u
    s.d.rounded_rectangle((s.X(.18), 4 * u, s.X(.82), 26 * u), 3 * u, fill=(10, 10, 12, 230))
    cx, cy, r = s.X(.38), 15 * u, 7 * u
    s.d.ellipse((cx - r, cy - r, cx + r, cy + r), outline=(255, 255, 255, 230), width=s.lw(1))
    s.d.line((cx, cy, cx, cy - 5 * u), fill=(255, 255, 255, 240), width=s.lw(1))
    s.d.line((cx, cy, cx + 3.6 * u, cy + 1.6 * u), fill=A + (255,), width=s.lw(1))
    s.line(s.X(.56), 11 * u, s.X(.76), a=220, t=2.2)
    s.line(s.X(.56), 16 * u, s.X(.72), a=120, t=1.3)
    s.line(s.X(.56), 19.4 * u, s.X(.66), a=230, t=1.3, col=(110, 210, 140))
    s.save('System')

    s = Scene(); u = s.u
    for i in range(3):
        x = s.X(.26) + i * 2.6 * u; y = 5 * u + i * 3.4 * u
        s.d.rounded_rectangle((x, y, x + s.X(.42), y + 11 * u), 2 * u, fill=(36 + i * 4, 37 + i * 4, 40 + i * 4, 245), outline=(255, 255, 255, 60 + i * 50), width=s.lw(.6))
    x = s.X(.26) + 5.2 * u; y = 11.8 * u
    s.line(x + 1.6 * u, y + 2.4 * u, x + s.X(.3), a=210, t=1.4)
    s.line(x + 1.6 * u, y + 5.4 * u, x + s.X(.22), a=120, t=1.2)
    s.save('Clipboard')

    s = Scene(); u = s.u
    s.d.rounded_rectangle((s.X(.08), 3 * u, s.X(.92), 27 * u), 1.6 * u, outline=(255, 255, 255, 170), width=s.lw(.6))
    for (x, y, dx, dy) in ((.08, 3, 1, 1), (.92, 3, -1, 1), (.08, 27, 1, -1), (.92, 27, -1, -1)):
        s.d.line((s.X(x), y * u, s.X(x) + dx * 4 * u, y * u), fill=(255, 255, 255, 255), width=s.lw(1.2))
        s.d.line((s.X(x), y * u, s.X(x), y * u + dy * 4 * u), fill=(255, 255, 255, 255), width=s.lw(1.2))
    s.d.rounded_rectangle((s.X(.32), 11.5 * u, s.X(.68), 18.5 * u), 3.5 * u, fill=(10, 10, 12, 240))
    s.d.ellipse((s.X(.36), 13.4 * u, s.X(.36) + 3.2 * u, 16.6 * u), fill=(255, 80, 80))
    s.line(s.X(.46), 14.4 * u, s.X(.63), a=230, t=1.3)
    s.save('CaptureTools')

    s = Scene(); u = s.u
    s.d.rounded_rectangle((s.X(.24), 5 * u, s.X(.62), 23 * u), 1.6 * u, fill=(255, 214, 102, 245))
    s.d.rounded_rectangle((s.X(.44), 9 * u, s.X(.8), 26 * u), 1.6 * u, fill=(150, 220, 170, 245))
    for i in range(3):
        s.line(s.X(.27), 9 * u + i * 3.4 * u, s.X(.4), a=150, t=1.2, col=(80, 60, 20))
        s.line(s.X(.48), 13 * u + i * 3.4 * u, s.X(.72), a=150, t=1.2, col=(30, 70, 50))
    s.save('DesktopTools')

    s = Scene(); u = s.u
    s.d.rounded_rectangle((s.X(.18), 3 * u, s.X(.82), 27 * u), 2.6 * u, fill=(28, 28, 31, 238), outline=(255, 255, 255, 70), width=s.lw())
    for i in range(4):
        y = 6 * u + i * 5 * u
        s.d.rounded_rectangle((s.X(.23), y, s.X(.23) + 2.8 * u, y + 2.8 * u), .7 * u, fill=[(110, 170, 255), (255, 190, 80), (110, 210, 140), (250, 120, 150)][i])
        s.line(s.X(.34), y + .7 * u, s.X(.62 if i % 2 else .7), a=180, t=1.3)
    s.d.line((s.X(.76), 7 * u, s.X(.76), 15 * u), fill=A + (255,), width=s.lw(1))
    s.d.polygon([(s.X(.76), 17 * u), (s.X(.76) - 2 * u, 14.4 * u), (s.X(.76) + 2 * u, 14.4 * u)], fill=A)
    s.save('OrganizationTools')

    # Sound and notices
    s = Scene(); u = s.u
    s.d.rounded_rectangle((s.X(.14), 6 * u, s.X(.86), 22 * u), 4 * u, fill=(10, 10, 12, 238))
    cover_ = vgrad(int(10 * u), int(10 * u), (240, 120, 160), (130, 90, 230)).convert('RGBA')
    cover_.putalpha(mask(cover_.size[0], cover_.size[1], int(2 * u)))
    s.im.alpha_composite(cover_, (int(s.X(.19)), int(9 * u))); s.d = ImageDraw.Draw(s.im, 'RGBA')
    for i in range(9):
        hgt = [3, 6, 9, 5, 8, 4, 7, 3, 5][i] * u * .7
        x = s.X(.46) + i * 2 * u
        s.d.rounded_rectangle((x, 14 * u - hgt / 2, x + 1 * u, 14 * u + hgt / 2), .5 * u, fill=A + (240,))
    s.save('Audio')

    s = Scene('grad', (60, 48, 40), (26, 24, 22)); u = s.u
    for i in range(17):
        hgt = (math.sin(i * .9) * .5 + .6) * 14 * u
        x = s.X(.12) + i * 3.4 * u
        s.d.rounded_rectangle((x, 15 * u - hgt / 2, x + 1.6 * u, 15 * u + hgt / 2), .8 * u, fill=(255, 160, 90, 230))
    s.save('Sounds')

    s = Scene(); u = s.u
    s.d.rounded_rectangle((s.X(.26), 2 * u, s.X(.74), 11 * u), 3 * u, fill=(10, 10, 12, 240))
    s.d.ellipse((s.X(.3), 4.4 * u, s.X(.3) + 4.2 * u, 8.6 * u), fill=(255, 150, 70))
    s.line(s.X(.42), 5 * u, s.X(.68), a=230, t=1.4)
    s.line(s.X(.42), 7.6 * u, s.X(.6), a=130, t=1.1)
    s.save('Notifications')

    s = Scene(); u = s.u
    s.d.rounded_rectangle((s.X(.2), 3 * u, s.X(.8), 13 * u), 3 * u, fill=(10, 10, 12, 240))
    tri = [(s.X(.29), 4.8 * u), (s.X(.29) - 3 * u, 10.6 * u), (s.X(.29) + 3 * u, 10.6 * u)]
    s.d.polygon(tri, fill=(255, 190, 60))
    s.d.rounded_rectangle((s.X(.29) - .35 * u, 6.6 * u, s.X(.29) + .35 * u, 8.8 * u), .3 * u, fill=(30, 20, 0))
    s.line(s.X(.38), 6 * u, s.X(.72), a=230, t=1.4)
    s.line(s.X(.38), 8.8 * u, s.X(.62), a=130, t=1.1)
    s.save('SmartWarnings')

    # May Ai
    s = Scene('grad', (120, 86, 220), (60, 40, 130)); u = s.u
    def star(cx, cy, r, k=.28):
        pts = []
        for i in range(8):
            a = math.pi / 4 * i - math.pi / 2
            rr = r if i % 2 == 0 else r * k
            pts.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
        s.d.polygon(pts, fill=(255, 255, 255, 245))
    star(s.X(.38), 15 * u, 9 * u); star(s.X(.62), 8 * u, 4 * u); star(s.X(.66), 21 * u, 3 * u)
    s.save('AI')

    # Windows
    s = Scene(); u = s.u
    s.d.rectangle((0, s.h - 3.6 * u, s.w, s.h), fill=(20, 22, 28, 235))
    for i in range(5):
        x = s.X(.36) + i * 3.4 * u
        s.d.rounded_rectangle((x, s.h - 2.8 * u, x + 2 * u, s.h - .8 * u), .4 * u, fill=[(90, 150, 255), (255, 200, 70), (200, 200, 210), (90, 200, 255), (250, 120, 120)][i])
    s.win(s.X(.14), 3 * u, s.X(.86), s.h - 6 * u)
    s.d.rounded_rectangle((s.X(.14), 3 * u, s.X(.32), s.h - 6 * u), 2.2 * u, fill=(24, 25, 28, 245))
    for i in range(3):
        y = 8 * u + i * 4 * u
        s.d.rounded_rectangle((s.X(.4) + i * s.X(.15), 8 * u, s.X(.4) + i * s.X(.15) + 4.6 * u, 12 * u), 1 * u, fill=(255, 200, 80))
        s.line(s.X(.17), y, s.X(.28), a=120, t=1.1)
    s.save('WindowsIntegration')

    # Application
    s = Scene('grad', (92, 92, 98), (46, 46, 50)); u = s.u
    s.win(s.X(.16), 4 * u, s.X(.84), 26 * u)
    for i in range(3):
        y = 10 * u + i * 4.6 * u
        s.line(s.X(.22), y, s.X(.52), a=150, t=1.3)
        s.d.rounded_rectangle((s.X(.66), y - .8 * u, s.X(.78), y + 2.2 * u), 1.5 * u, fill=A + (255,) if i == 0 else (120, 120, 126, 255))
        s.d.ellipse((s.X(.66) + (s.X(.12) - 2.8 * u if i == 0 else .2 * u), y - .6 * u, s.X(.66) + (s.X(.12) - .2 * u if i == 0 else 2.6 * u), y + 2 * u), fill=(255, 255, 255))
    s.save('Application')

    s = Scene('grad', (92, 92, 98), (46, 46, 50)); u = s.u
    s.win(s.X(.16), 4 * u, s.X(.84), 26 * u)
    cx, cy = s.X(.5), 13 * u
    s.d.line((cx, cy - 5 * u, cx, cy + 3 * u), fill=(255, 255, 255, 240), width=s.lw(1.2))
    s.d.polygon([(cx, cy + 5 * u), (cx - 2.6 * u, cy + 1.8 * u), (cx + 2.6 * u, cy + 1.8 * u)], fill=(255, 255, 255))
    s.d.rounded_rectangle((s.X(.26), 21 * u, s.X(.74), 22.6 * u), .8 * u, fill=(255, 255, 255, 50))
    s.d.rounded_rectangle((s.X(.26), 21 * u, s.X(.56), 22.6 * u), .8 * u, fill=A + (255,))
    s.save('Updates')

    s = Scene('grad', (70, 70, 76), (34, 34, 38)); u = s.u
    cx, cy, r = s.X(.5), 20 * u, 12 * u
    s.d.arc((cx - r, cy - r, cx + r, cy + r), 180, 360, fill=(255, 255, 255, 70), width=s.lw(2.2))
    s.d.arc((cx - r, cy - r, cx + r, cy + r), 180, 300, fill=(110, 210, 140, 255), width=s.lw(2.2))
    a = math.radians(300)
    s.d.line((cx, cy, cx + (r - 3 * u) * math.cos(a), cy + (r - 3 * u) * math.sin(a)), fill=(255, 255, 255), width=s.lw(1.2))
    s.d.ellipse((cx - 1.4 * u, cy - 1.4 * u, cx + 1.4 * u, cy + 1.4 * u), fill=(255, 255, 255))
    s.save('Performance')

    s = Scene('grad', (70, 70, 76), (34, 34, 38)); u = s.u
    for i, (on, col) in enumerate(((True, A), (False, None), (True, (110, 170, 255)))):
        y = 5 * u + i * 7.4 * u
        s.d.rounded_rectangle((s.X(.18), y, s.X(.82), y + 5.6 * u), 2.8 * u, fill=(255, 255, 255, 26), outline=(255, 255, 255, 60), width=s.lw(.5))
        s.line(s.X(.24), y + 2.2 * u, s.X(.48), a=170, t=1.3)
        tx = s.X(.62)
        s.d.rounded_rectangle((tx, y + 1.2 * u, tx + 6.4 * u, y + 4.4 * u), 1.6 * u, fill=(col + (255,)) if on else (90, 90, 96, 255))
        kx = tx + (3.6 * u if on else .4 * u)
        s.d.ellipse((kx, y + 1.6 * u, kx + 2.4 * u, y + 4 * u), fill=(255, 255, 255))
    s.save('ModeFeatures')


make()
print('ok')
