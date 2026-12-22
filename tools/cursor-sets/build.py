"""Builds src/MayBi/Assets/cursor-sets.zip from open cursor themes packed for Debian and Ubuntu.

    apt-get download bibata-cursor-theme phinger-cursor-theme breeze-cursor-theme \
        dmz-cursor-theme comixcursors-righthanded xcursor-themes
    for f in *.deb; do dpkg-deb -x "$f" unpacked; done
    python3 build.py unpacked/usr/share/icons cursor-sets.zip

Every picture is taken from the theme as it is: only moved inside its cell and, if it does not fit, made smaller.
"""
import io, json, os, struct, sys, zipfile
from PIL import Image

SETS = [  # id, theme folder, flags
    ('BibataClassic', 'Bibata-Modern-Classic'), ('BibataAmber', 'Bibata-Modern-Amber'), ('BibataIce', 'Bibata-Modern-Ice'),
    ('PhingerLight', 'phinger-cursors-light'), ('PhingerDark', 'phinger-cursors'), ('Breeze', 'breeze_cursors'),
    ('BreezeSnow', 'Breeze_Snow'), ('DmzWhite', 'DMZ-White'), ('DmzBlack', 'DMZ-Black'),
    ('WhiteGlass', 'whiteglass'), ('RedGlass', 'redglass'), ('BibataSharp', 'Bibata-Original-Classic'),
    ('ComixWhite', 'ComixCursors-White'), ('ComixBlue', 'ComixCursors-Blue'), ('ComixGreen', 'ComixCursors-Green'),
    ('ComixOrange', 'ComixCursors-Orange'), ('ComixRed', 'ComixCursors-Red'), ('Handheld', 'handhelds'),
]
PIXEL = {'Handheld'}                                    # enlarged without smoothing
FLAT = {'PhingerLight', 'PhingerDark'}                 # no shadow of its own
ROLES = {
    'Arrow': 'left_ptr default', 'Help': 'question_arrow help left_ptr', 'AppStarting': 'left_ptr_watch progress', 'Wait': 'watch wait',
    'Crosshair': 'crosshair cross tcross', 'IBeam': 'xterm text', 'NWPen': 'pencil draft draft_large',
    'No': 'crossed_circle not-allowed forbidden circle', 'SizeNS': 'sb_v_double_arrow size_ver ns-resize',
    'SizeWE': 'sb_h_double_arrow size_hor ew-resize', 'SizeNWSE': 'size_fdiag nwse-resize bd_double_arrow top_left_corner',
    'SizeNESW': 'size_bdiag nesw-resize fd_double_arrow top_right_corner', 'SizeAll': 'fleur size_all',
    'UpArrow': 'sb_up_arrow up-arrow up_arrow center_ptr', 'Hand': 'hand2 pointer hand1',
}
POINTS_LEFT = {'Arrow', 'Help', 'AppStarting'}
ARROW_HEIGHT, MARGIN, MAX_FRAMES = .78, 1 / 32, 34


def frames(path):
    data = open(path, 'rb').read()
    found = []
    for i in range(struct.unpack_from('<I', data, 12)[0]):
        kind, size, at = struct.unpack_from('<III', data, 16 + 12 * i)
        if kind == 0xfffd0002: found.append((size, at))
    largest, result = max(size for size, _ in found), []
    for size, at in found:
        if size != largest: continue
        w, h, x, y, delay = struct.unpack_from('<IIIII', data, at + 16)
        image = Image.frombytes('RGBa', (w, h), data[at + 36:at + 36 + w * h * 4], 'raw', 'BGRa').convert('RGBA')
        result.append((image, x, y, delay))
    return result


def main(icons, target):
    manifest, files = {}, {}
    for name, theme in SETS:
        folder = os.path.join(icons, theme, 'cursors')
        source = {role: next(p for p in (os.path.join(folder, n) for n in names.split()) if os.path.exists(p)) if any(
            os.path.exists(os.path.join(folder, n)) for n in names.split()) else None for role, names in ROLES.items()}
        missing = [role for role, path in source.items() if path is None]
        if missing: raise SystemExit(f'{theme}: no {missing}')
        arrow = frames(source['Arrow'])[0][0].getbbox()
        cell = round((arrow[3] - arrow[1]) / ARROW_HEIGHT)
        roles = {}
        for role, path in source.items():
            shots = frames(path)
            total = sum(s[3] for s in shots)
            if len(shots) > MAX_FRAMES: shots = [shots[i * len(shots) // MAX_FRAMES] for i in range(MAX_FRAMES)]
            # The hotspot can move between frames, so frames are lined up by it.
            boxes = [s[0].getbbox() or (0, 0, 1, 1) for s in shots]
            left = min(min(b[0] - s[1] for b, s in zip(boxes, shots)), 0); top = min(min(b[1] - s[2] for b, s in zip(boxes, shots)), 0)
            right = max(max(b[2] - s[1] for b, s in zip(boxes, shots)), 1); bottom = max(max(b[3] - s[2] for b, s in zip(boxes, shots)), 1)
            w, h = right - left, bottom - top
            fit = min(1, cell / w, cell / h)
            margin = round(cell * MARGIN)
            place = lambda span: max(0, (cell - span) // 2)
            sw, sh = max(1, round(w * fit)), max(1, round(h * fit))
            ox = min(margin, cell - sw) if role in POINTS_LEFT else place(sw)
            oy = min(margin, cell - sh) if role in POINTS_LEFT else place(sh)
            strip = Image.new('RGBA', (cell * len(shots), cell))
            for i, (image, x, y, _) in enumerate(shots):
                part = Image.new('RGBA', (w, h)); part.paste(image, (-left - x, -top - y))
                if fit < 1: part = part.convert('RGBa').resize((sw, sh), Image.LANCZOS).convert('RGBA')
                strip.paste(part, (cell * i + ox, oy))
            out = io.BytesIO(); strip.save(out, 'PNG', optimize=True)
            files[f'{name}/{role}.png'] = out.getvalue()
            roles[role] = dict(x=round((ox - left * fit) / cell, 4), y=round((oy - top * fit) / cell, 4), frames=len(shots),
                               ms=round(total / len(shots)) if len(shots) > 1 else 0)
        manifest[name] = dict(cell=cell, pixel=name in PIXEL, shadow=name not in FLAT, roles=roles)
    with zipfile.ZipFile(target, 'w', zipfile.ZIP_DEFLATED) as archive:
        def add(path, body):
            info = zipfile.ZipInfo(path, (2026, 1, 1, 0, 0, 0)); info.compress_type = zipfile.ZIP_DEFLATED; archive.writestr(info, body)
        add('sets.json', json.dumps(manifest, separators=(',', ':')))
        add('LICENSES.txt', open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../licenses/CURSOR-SETS-LICENSES.txt'), encoding='utf-8').read())
        for path in sorted(files): add(path, files[path])
    print(os.path.getsize(target), {k: v['cell'] for k, v in manifest.items()})


main(*sys.argv[1:])
