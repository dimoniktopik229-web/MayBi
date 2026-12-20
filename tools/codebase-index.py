# Builds docs/CODEBASE_INDEX.md: every .cs file under src with its line count and the types inside.
# Run from the repository root: python3 tools/codebase-index.py src docs/CODEBASE_INDEX.md
import os,re,sys
root=sys.argv[1]; out=sys.argv[2]
typ=re.compile(r'^\s*(?:\[[^\]]*\]\s*)*(?:public|internal|private)?\s*(?:static\s+|sealed\s+|abstract\s+|partial\s+|readonly\s+)*(class|record|enum|interface|struct)\s+([A-Za-z0-9_]+)')
lines=[]
dirs={}
for dp,dn,fn in os.walk(root):
    dn[:]=sorted(d for d in dn if d not in('bin','obj','.git'))
    for f in sorted(fn):
        if not f.endswith('.cs'):continue
        p=os.path.join(dp,f); rel=os.path.relpath(p,root)
        txt=open(p,encoding='utf-8-sig',errors='replace').read().splitlines()
        types=[]
        for l in txt:
            m=typ.match(l)
            if m and m.group(2) not in types: types.append(m.group(2))
        dirs.setdefault(os.path.dirname(rel),[]).append((f,len(txt),types[:5]))
with open(out,'w') as o:
    o.write('# MayBi: указатель файлов (сгенерирован автоматически)\n\nФайл · строк · типы внутри (первые пять). Обновить: `python3 tools/codebase-index.py src docs/CODEBASE_INDEX.md`.\n')
    for d in sorted(dirs):
        fs=dirs[d]; o.write(f'\n## {d}  ({len(fs)} файлов, {sum(x[1] for x in fs)} строк)\n\n')
        for f,n,t in fs: o.write(f'- `{f}` {n} · {", ".join(t)}\n')
