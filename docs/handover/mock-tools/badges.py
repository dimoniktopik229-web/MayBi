from PIL import Image, ImageDraw
from common import gradient, rounded, landscape

B = 120  # draw size, downscaled later


def _tile(c1, c2):
    return gradient(B, B, c1, c2).convert('RGBA')


def badge(kind, size):
    d = None
    if kind == 'island':
        t = _tile((58, 66, 92), (30, 34, 52)); d = ImageDraw.Draw(t, 'RGBA')
        d.rounded_rectangle((26, 22, 94, 46), 12, fill=(8, 8, 10))
        d.ellipse((80, 28, 92, 40), fill=(242, 160, 124))
        d.rounded_rectangle((20, 60, 100, 98), 14, fill=(255, 255, 255, 40), outline=(255, 255, 255, 90), width=3)
        d.rounded_rectangle((30, 74, 74, 82), 4, fill=(242, 160, 124))
    elif kind == 'panels':
        t = _tile((70, 96, 120), (34, 44, 60)); d = ImageDraw.Draw(t, 'RGBA')
        d.rounded_rectangle((16, 80, 104, 104), 10, fill=(18, 20, 26), outline=(255, 255, 255, 70), width=2)
        for i, c in enumerate([(90, 160, 255), (255, 200, 80), (242, 120, 90), (120, 210, 160)]):
            d.rounded_rectangle((24 + i * 20, 85, 38 + i * 20, 99), 4, fill=c)
        d.rounded_rectangle((26, 18, 94, 66), 8, fill=(255, 255, 255, 50), outline=(255, 255, 255, 110), width=2)
    elif kind == 'appearance':
        t = _tile((92, 62, 70), (46, 30, 40)); d = ImageDraw.Draw(t, 'RGBA')
        d.ellipse((18, 22, 70, 74), fill=(242, 160, 124, 230))
        d.ellipse((50, 22, 102, 74), fill=(150, 130, 255, 200))
        d.ellipse((34, 50, 86, 102), fill=(110, 210, 190, 200))
    elif kind == 'desktop':
        t = landscape(B * 2, B * 2).resize((B, B)).convert('RGBA'); d = ImageDraw.Draw(t, 'RGBA')
        d.ellipse((78, 14, 100, 36), fill=(255, 214, 170, 230))
    elif kind == 'widgets':
        t = _tile((54, 80, 70), (28, 40, 36)); d = ImageDraw.Draw(t, 'RGBA')
        cols = [(242, 160, 124), (120, 200, 255), (160, 220, 140), (255, 255, 255, 120)]
        for i, (x, y) in enumerate([(18, 18), (64, 18), (18, 64), (64, 64)]):
            d.rounded_rectangle((x, y, x + 38, y + 38), 10, fill=cols[i])
    elif kind == 'sound':
        t = _tile((96, 58, 48), (46, 28, 26)); d = ImageDraw.Draw(t, 'RGBA')
        for i, hgt in enumerate([24, 50, 76, 40, 62, 30]):
            x = 16 + i * 16
            d.rounded_rectangle((x, 60 - hgt // 2, x + 9, 60 + hgt // 2), 4, fill=(242, 160, 124) if i % 2 else (255, 225, 205))
    elif kind == 'ai':
        t = _tile((84, 64, 140), (36, 28, 70)); d = ImageDraw.Draw(t, 'RGBA')
        cx, cy, r, k = 58, 62, 40, 9
        d.polygon([(cx, cy - r), (cx + k, cy - k), (cx + r, cy), (cx + k, cy + k), (cx, cy + r), (cx - k, cy + k), (cx - r, cy), (cx - k, cy - k)], fill=(235, 225, 255))
        cx, cy, r, k = 92, 26, 14, 4
        d.polygon([(cx, cy - r), (cx + k, cy - k), (cx + r, cy), (cx + k, cy + k), (cx, cy + r), (cx - k, cy + k), (cx - r, cy), (cx - k, cy - k)], fill=(242, 160, 124))
    elif kind == 'windows':
        t = _tile((40, 80, 130), (20, 40, 72)); d = ImageDraw.Draw(t, 'RGBA')
        for x, y in [(26, 26), (62, 26), (26, 62), (62, 62)]:
            d.rounded_rectangle((x, y, x + 32, y + 32), 4, fill=(110, 185, 255))
    elif kind == 'app':
        t = _tile((74, 72, 68), (36, 35, 33)); d = ImageDraw.Draw(t, 'RGBA')
        d.ellipse((24, 24, 96, 96), outline=(246, 243, 238), width=12)
        d.ellipse((50, 50, 70, 70), fill=(242, 160, 124))
        for x, y in [(60, 14), (60, 106), (14, 60), (106, 60)]:
            d.ellipse((x - 8, y - 8, x + 8, y + 8), fill=(246, 243, 238))
    else:
        raise ValueError(kind)
    t = rounded(t.convert('RGB'), 28) if kind else t
    return t.resize((size, size), Image.LANCZOS)


def scene_thumb(kind, w, h):
    """Small illustrated scene for a sub page, drawn at 3x and downscaled."""
    k = 3
    W, H = w * k, h * k
    if kind == 'dock':
        from common import preview_full
        base = preview_full(W, H).convert('RGBA')
        return rounded(base.convert('RGB'), 8 * k).resize((w, h), Image.LANCZOS)
    base = landscape(W, H).convert('RGBA')
    d = ImageDraw.Draw(base, 'RGBA')
    if kind == 'start':
        d.rounded_rectangle((W * .28, H * .14, W * .72, H * .86), 6 * k, fill=(28, 28, 30, 235), outline=(255, 255, 255, 60), width=k)
        for r in range(3):
            for c in range(4):
                x = W * .33 + c * W * .09
                y = H * .26 + r * H * .2
                col = [(90, 160, 255), (255, 200, 80), (242, 120, 90), (120, 210, 160)][(r + c) % 4]
                d.rounded_rectangle((x, y, x + W * .06, y + W * .06), 2 * k, fill=col)
    elif kind == 'stage':
        for i, a in enumerate([200, 225, 245]):
            x0 = W * .2 + i * W * .08
            y0 = H * .18 + i * H * .12
            d.rounded_rectangle((x0, y0, x0 + W * .45, y0 + H * .5), 4 * k, fill=(36, 36, 38, a), outline=(255, 255, 255, 70), width=k)
            d.rectangle((x0 + 3 * k, y0 + 3 * k, x0 + W * .45 - 3 * k, y0 + 7 * k), fill=(255, 255, 255, 40))
    elif kind == 'finder':
        d.rectangle((0, 0, W, H * .17), fill=(20, 20, 22, 230))
        for i, col in enumerate([(242, 160, 124), (246, 243, 238), (120, 200, 255)]):
            x = W * .7 + i * W * .08
            d.ellipse((x, H * .04, x + H * .09, H * .13), fill=col)
        d.rounded_rectangle((W * .55, H * .24, W * .93, H * .7), 4 * k, fill=(30, 30, 32, 235), outline=(255, 255, 255, 60), width=k)
    return rounded(base.convert('RGB'), 8 * k).resize((w, h), Image.LANCZOS)
