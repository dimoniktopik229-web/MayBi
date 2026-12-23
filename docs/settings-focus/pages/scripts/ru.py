import json
RU=json.load(open('/home/claude/maybi/src/MayBi/UI/Shared/Russian.json'))
REV={}
for en,ru in RU.items():
    REV.setdefault(ru.rstrip('.'),en)
def en(ru):
    return REV.get(ru.rstrip('.'),ru)
