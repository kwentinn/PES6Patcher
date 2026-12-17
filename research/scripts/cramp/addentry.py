import json,sys
def add(path,name,about,blocks):
    text=open(path,encoding='utf-8',newline='').read()
    rows=',\r\n'.join('      { '+', '.join(f'"{k}": {json.dumps(v)}' for k,v in b.items())+' }' for b in blocks)
    entry=f'  {json.dumps(name)}: {{\r\n    "about": {json.dumps(about,ensure_ascii=False)},\r\n    "bytes": [\r\n{rows}\r\n    ]\r\n  }}'
    key=f'\r\n  {json.dumps(name)}: {{'
    if key in text:
        a=text.index(key)+2; b=text.index('\r\n  }',a)+5; text=text[:a]+entry+text[b:]
    else:
        end=text.rstrip().rindex('}'); text=text[:end].rstrip()+',\r\n'+entry+'\r\n}\r\n'
    json.loads(text); open(path,'w',encoding='utf-8',newline='').write(text)
