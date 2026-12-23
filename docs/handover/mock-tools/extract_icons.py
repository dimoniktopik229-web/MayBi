import re,json
base='/home/claude/maybi/src/MayBi/UI/Settings/'
paths={}
s=open(base+'SettingsRowIcons.cs').read()
for k,v in re.findall(r'\["((?:[^"\\]|\\.)*)"\]="([^"]*)"',s): paths[k]=v
s=open(base+'SettingsRowPictures.cs').read()
for v,rows in re.findall(r'\("([^"]*)",\[((?:"[^"]*",?)+)\]\)',s):
    for r in re.findall(r'"([^"]*)"',rows): paths.setdefault(r,v)
s=open(base+'SettingsBadgeArt.cs').read()
pics=dict(re.findall(r'\["(\w+)"\]="([^"]*)"',s.split('Named=')[0]))
named={}
for k,p,h in re.findall(r'\["([^"]+)"\]=\("(\w+)","(\w+)"\)',s): named[k]=(p,h)
hues={k:(a,b) for k,a,b in re.findall(r'\["(\w+)"\]=\("(#\w+)","(#\w+)"\)',s)}
s=open(base+'SettingsRowIcons.cs').read()
wh=[]
for words,h in re.findall(r'\(\[([^\]]*)\],"(\w+)"\)',s.split('Hues=')[1]):
    wh.append((re.findall(r'"([^"]*)"',words),h))
json.dump(dict(paths=paths,pics=pics,named=named,hues=hues,wordhues=wh),open('icons.json','w'),ensure_ascii=False)
print(len(paths),len(pics),len(named),len(hues),len(wh))
