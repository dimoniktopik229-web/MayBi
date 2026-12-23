"""Row badges drawn like SettingsBadgeArt: gradient tile + filled white picture, from the app's own outlines."""
import json, io, math
from functools import lru_cache
import cairosvg
from PIL import Image
from svgpathtools import parse_path, Path

D = json.load(open('/home/user/mock/icons.json'))
HUES = D['hues']
ORDER = list(HUES.keys())


def hue_of(identity):
    if identity in D['named']:
        return D['named'][identity][1]
    low = identity.lower()
    for words, h in D['wordhues']:
        for w in words:
            if w.lower() in low:
                return h
    wh = [h for _, h in D['wordhues']]
    s = 0
    for ch in identity:
        s = (s * 31 + ord(ch)) & 0xFFFFFF
    return wh[s % len(wh)]


def _layers_svg(layers):
    out = []
    for layer in layers.split('|'):
        kind, data = layer.split(' ', 1)
        op = 1.0
        if '@' in kind:
            kind, o = kind.split('@'); op = float(o)
        if kind[0] == 's':
            out.append(f'<path d="{data}" fill="none" stroke="white" stroke-width="{kind[1:]}" stroke-linecap="round" stroke-linejoin="round" opacity="{op}"/>')
        elif kind[0] == 'i':
            out.append(f'<path d="{data}" fill="INK" opacity="{op}"/>')
        else:
            out.append(f'<path d="{data}" fill="white" opacity="{op}"/>')
    return ''.join(out)


def _solid_svg(outline):
    p = parse_path(outline)
    subs = p.continuous_subpaths()
    x0, x1, y0, y1 = p.bbox()
    sc = 23 / max(1, max(x1 - x0, y1 - y0))
    tx = 20 - (x0 + (x1 - x0) / 2) * sc
    ty = 20 - (y0 + (y1 - y0) / 2) * sc
    parts = []
    for sp in subs:
        closed = sp.isclosed() or (len(sp) > 2 and abs(sp.start - sp.end) < .3)
        try:
            area = abs(sp.area()) * sc * sc if closed else 0
        except Exception:
            bx = sp.bbox(); area = (bx[1] - bx[0]) * (bx[3] - bx[2]) * sc * sc if closed else 0
        parts.append((sp, area))
    plates = sorted([q for q in parts if q[1] > 5], key=lambda q: -q[1])
    main = plates[0][1] if plates else 0

    def inside(sp, plate):
        bx = plate.bbox(); b = sp.bbox()
        return b[0] >= bx[0] - .2 and b[1] <= bx[1] + .2 and b[2] >= bx[2] - .2 and b[3] <= bx[3] + .2
    outer = [q for q in plates if not any(o is not q and o[1] > q[1] and inside(q[0], o[0]) for o in plates)]
    out = [f'<g transform="translate({tx},{ty}) scale({sc})">']
    sw = 2.1 / sc
    for sp, a in reversed(outer):
        op = .62 if a < main * .6 else 1
        out.append(f'<path d="{sp.d()}" fill="white" stroke="white" stroke-width="{1.2/sc}" stroke-linejoin="round" opacity="{op}"/>')
    for sp, a in parts:
        if any(sp is o[0] for o in outer):
            continue
        cut = any(inside(sp, o[0]) for o in outer)
        col = 'INK' if cut else 'white'
        if a > 5:
            out.append(f'<path d="{sp.d()}" fill="{col}"/>')
        else:
            out.append(f'<path d="{sp.d()}" fill="none" stroke="{col}" stroke-width="{sw}" stroke-linecap="round" stroke-linejoin="round"/>')
    out.append('</g>')
    return ''.join(out)


KEYS = [('hide', 'widget-eye-off'), ('tuck', 'settings-edge'), ('edge', 'settings-edge'), ('cinema', 'settings-film'),
        ('notif', 'bell'), ('shortcut', 'settings-keyboard'), ('hotkey', 'settings-keyboard'), ('keyboard', 'settings-keyboard'),
        ('preview', 'settings-hover'), ('hover', 'settings-hover'), ('browser', 'nav-media'), ('media', 'nav-media'),
        ('start', 'nav-launch'), ('mayfinder', 'nav-panels'), ('capsule', 'settings-capsule'), ('monitor', 'settings-meters'),
        ('wheel', 'settings-wheel'), ('middle', 'settings-middleClick'), ('swipe', 'settings-swipe'), ('pet', 'sparkles'),
        ('companion', 'sparkles'), ('timer', 'timer'), ('micro', 'mic'), ('drag', 'downloads'), ('drop', 'downloads'),
        ('file', 'file-text'), ('album', 'music'), ('cover', 'music'), ('track', 'music'), ('window', 'stage-stack'),
        ('accessor', 'sparkles'), ('season', 'sun'), ('weather', 'weather'), ('holiday', 'calendar'), ('reset', 'reset'),
        ('animation', 'play'), ('mood', 'sparkles'), ('cursor', 'arrow'), ('sound', 'volume')]


def fallback_icon(identity):
    if identity in D['sections']:
        return D['sections'][identity]
    low = identity.lower()
    for k, v in KEYS:
        if k in low:
            return v
    return 'nav-settings'


import os as _os, hashlib as _hl
_BC = '/home/user/mock/.badge_cache'


def badge(identity, px=56, glyph=None):
    """Disk-cached wrapper: rendering one badge takes tens of seconds."""
    from PIL import Image as _I
    _os.makedirs(_BC, exist_ok=True)
    key = _hl.md5(f'{identity}|{px}|{glyph}'.encode()).hexdigest()
    f = f'{_BC}/{key}.png'
    if _os.path.exists(f):
        return _I.open(f).convert('RGBA')
    im = _disk_badge(identity, px, glyph)
    im.save(f)
    return im


@lru_cache(maxsize=None)
def _disk_badge(identity, px=56, glyph=None):
    """identity: English row label. glyph: optional explicit outline path (24 units)."""
    h = hue_of(identity)
    top, bottom = HUES[h]
    if identity in D['named']:
        art = _layers_svg(D['pics'][D['named'][identity][0]])
    else:
        outline = D['paths'].get(identity)
        if glyph:
            outline = D['glyphs'].get(glyph, glyph)
        if not outline:
            outline = D['glyphs'].get(fallback_icon(identity))
        art = _solid_svg(outline) if outline else ''
    art = art.replace('INK', bottom)
    svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="{px}" height="{px}" viewBox="0 0 40 40">
<defs><linearGradient id="g" x1="0" y1="0" x2="0" y2="1"><stop offset=".16" stop-color="{top}"/><stop offset=".84" stop-color="{bottom}"/></linearGradient>
<linearGradient id="e" x1="0" y1="0" x2="0" y2=".45"><stop offset="0" stop-color="white" stop-opacity=".27"/><stop offset="1" stop-color="white" stop-opacity="0"/></linearGradient>
<filter id="sh"><feGaussianBlur stdDeviation=".6"/></filter></defs>
<rect width="40" height="40" rx="10" fill="url(#g)"/>
<rect x=".6" y=".6" width="38.8" height="38.8" rx="9.4" fill="none" stroke="url(#e)" stroke-width="1.2"/>
<g opacity=".16" transform="translate(0,1.2)" filter="url(#sh)">{art.replace('white','black')}</g>
{art}</svg>'''
    png = cairosvg.svg2png(bytestring=svg.encode())
    return Image.open(io.BytesIO(png)).convert('RGBA')


def has(identity):
    return identity in D['named'] or identity in D['paths']


if __name__ == '__main__':
    import sys
    names = ['Dock icon size', 'Camera and microphone indicator', 'Show for microphone', 'Choose recording folder…', 'Apply profile', 'Receiver link lifetime', 'Smooth transition', 'Content scale']
    sheet = Image.new('RGBA', (len(names) * 70, 70), (32, 32, 31, 255))
    for i, n in enumerate(names):
        sheet.alpha_composite(badge(n), (i * 70 + 7, 7))
    sheet.save('/home/claude/mk/badges.png')
