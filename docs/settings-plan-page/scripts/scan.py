import re, os, json, collections as C
root = '/tmp/mt/src/MayBi'
pat = {
 'color': re.compile(r'Color\.FromA?Rgb\(|"#[0-9A-Fa-f]{6,8}"|Colors\.[A-Z][a-z]+'),
 'radius': re.compile(r'CornerRadius(?:\s*=\s*"|\s*\(\s*|\s*=\s*new CornerRadius\(\s*)([\d.]+)'),
 'font': re.compile(r'FontSize\s*=\s*"?([\d.]+)'),
 'family': re.compile(r'FontFamily\s*=\s*(?:new FontFamily\()?"([^"]+)"'),
 'weight': re.compile(r'FontWeights\.(\w+)|FontWeight="(\w+)"'),
 'dur': re.compile(r'FromMilliseconds\(\s*([\d.]+)|Duration="0:0:([\d.]+)"'),
 'shadow': re.compile(r'DropShadowEffect'),
 'ease': re.compile(r'new (\w+Ease)\b|(\w+Ease) '),
 'blur': re.compile(r'BlurEffect'),
}
groups = C.defaultdict(lambda: C.defaultdict(C.Counter))
for dp, _, fs in os.walk(root):
    if '/Tests' in dp or '/Diagnostics' in dp: continue
    for f in fs:
        if not f.endswith(('.cs', '.xaml')): continue
        rel = os.path.relpath(os.path.join(dp, f), root)
        parts = rel.split('/')
        g = '/'.join(parts[:2]) if parts[0] in ('Features', 'UI', 'Application') else parts[0]
        t = open(os.path.join(dp, f), encoding='utf-8', errors='ignore').read()
        for k, p in pat.items():
            for m in p.finditer(t):
                v = next((x for x in m.groups() if x), m.group(0)) if m.groups() else 'n'
                groups[g][k][v] += 1
        groups[g]['files'][rel] += 1
out = {}
for g, d in sorted(groups.items()):
    out[g] = {k: dict(v.most_common(12)) for k, v in d.items() if k != 'files'}
    out[g]['nfiles'] = len(d['files'])
    out[g]['ncolor'] = sum(d['color'].values())
json.dump(out, open('/home/user/dmap/scan.json', 'w'), ensure_ascii=False, indent=1)
for g, d in out.items():
    print(f"{g:32} files {d['nfiles']:4} colors {d['ncolor']:5} radii {list(d.get('radius',{}).items())[:7]} fonts {list(d.get('font',{}).items())[:7]}")
