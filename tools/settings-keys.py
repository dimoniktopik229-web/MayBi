# Builds docs/SETTINGS_KEYS.md: every public setting of the Settings class, its default,
# the file that declares it, the Settings window files that edit it and the code that reads it.
# Run from the repository root: python3 tools/settings-keys.py src/MayBi docs/SETTINGS_KEYS.md
import os,re,sys,json
root=sys.argv[1]; out=sys.argv[2]
files={}
for dp,dn,fn in os.walk(root):
    dn[:]=[d for d in dn if d not in('bin','obj')]
    for f in fn:
        if f.endswith('.cs'):
            p=os.path.join(dp,f); files[os.path.relpath(p,root)]=open(p,encoding='utf-8-sig',errors='replace').read()
cls=re.compile(r'partial\s+class\s+Settings\b')
prop=re.compile(r'public\s+([\w<>\[\],?. ]+?)\s+(\w+)\s*\{\s*get;\s*set;\s*\}\s*(?:=\s*([^;]*);)?')
keys={}
for path,text in files.items():
    for m in cls.finditer(text):
        # scan the class body by brace counting
        i=text.index('{',m.end()); depth=0; j=i
        while j<len(text):
            if text[j]=='{':depth+=1
            elif text[j]=='}':
                depth-=1
                if depth==0:break
            j+=1
        body=text[i:j]
        for p in prop.finditer(body):
            t,n,d=p.group(1).strip(),p.group(2),(p.group(3) or '').strip()
            if n in keys: continue
            if t.startswith('static'): continue
            keys[n]=(t,d,path)
RECV='Settings|settings|Draft|draft|s|Working|working|candidate|sample|preview|live|saved|current|target|next|before|after|copy|restored|snapshot'
tok=re.compile(r'(?<!\w)(?:'+RECV+r')\.(\w+)|nameof\(Settings\.(\w+)\)|"(\w+)"')
ui={k:[] for k in keys}; use={k:[] for k in keys}
for path,text in files.items():
    if path.startswith('Tests')or path.startswith('Diagnostics'):continue
    found={a or b or c for a,b,c in tok.findall(text)}&keys.keys()
    for k in found:(ui if path.startswith('UI/Settings') else use)[k].append(os.path.basename(path))
defaults_json=os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(root))),'docs','presets','default-preferences.json')
try: preset=json.load(open(defaults_json,encoding='utf-8-sig'))
except Exception: preset={}
def short(v):
    v=v.replace('|','\\|').replace('\n',' ')
    return v if len(v)<=40 else v[:37]+'…'
groups={}
for k,(t,d,path) in keys.items(): groups.setdefault(path,[]).append(k)
with open(out,'w',encoding='utf-8') as o:
    o.write('# MayBi: все ключи настроек (сгенерировано автоматически)\n\n')
    o.write(f'{len(keys)} свойств класса `Settings`. Сгруппированы по файлу, где объявлены (пути от `src/MayBi`). ')
    o.write('«По умолчанию» — значение в коде; «в пресете» — значение из `docs/presets/default-preferences.json`, если отличается. ')
    o.write('«Правится в» — файлы окна настроек, где ключ встречается; «Читают» — остальной код (без тестов и диагностики).\n\n')
    o.write('Обновить: `python3 tools/settings-keys.py src/MayBi docs/SETTINGS_KEYS.md`.\n')
    for path in sorted(groups):
        o.write(f'\n## {path}\n\n| Ключ | Тип | По умолчанию | Правится в | Читают |\n|---|---|---|---|---|\n')
        for k in groups[path]:
            t,d,_=keys[k]
            pv=preset.get(k)
            dv=short(d) if d else '—'
            if pv is not None:
                pj=json.dumps(pv,ensure_ascii=False)
                if len(pj)<=30 and pj.strip('"').lower()!=d.strip('"').lower().rstrip('d').rstrip('.0'):
                    dv+=f' (в пресете {short(pj)})'
            u=sorted(set(ui[k])); r=sorted(set(use[k]))
            fmt=lambda xs:', '.join('`'+x+'`' for x in xs[:4])+(f' +{len(xs)-4}' if len(xs)>4 else '') if xs else '—'
            o.write(f'| `{k}` | `{short(t)}` | {dv} | {fmt(u)} | {fmt(r)} |\n')
print(len(keys))
