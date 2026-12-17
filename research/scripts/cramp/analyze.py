# usage: analyze.py stats-dump.txt pos.csv [pos.csv...]  -> emptyings with energy %, state-70 spells
import sys,csv,re,collections
mx={}
for l in open(sys.argv[1],encoding='utf-8',errors='replace'):
    m=re.match(r'0x([0-9A-F]+):.*i32=\s*(-?\d+)',l)
    if not m: continue
    a=int(m.group(1),16); v=int(m.group(2)); r=a-(0x3BCF5A8-0x50)
    if r%0x348==0: mx[r//0x348]=v
for f in sys.argv[2:]:
    prev={}; st70={}; spells=[]; emp=[]; ms=0
    for r in csv.DictReader(open(f)):
        ms=int(r['ms']); key=(int(r['team']),int(r['slot'])); sp=int(r['sprint']); en=int(r['energy']); s=int(r['state'])
        m=mx.get(key[0]*32+key[1]) or 1
        p=prev.get(key)
        if p is not None and p>0 and sp<=0: emp.append((ms,key,round(en*100/m)))
        prev[key]=sp
        if s==70: st70.setdefault(key,[ms,ms])[1]=ms
        elif key in st70: a,b=st70.pop(key); spells.append((a,key,b-a))
    print(f, 'end ms',ms)
    print(' emptyings',len(emp),' energy% at emptying:',sorted(e for _,_,e in emp))
    bins=collections.Counter((m_//60000) for m_,_,_ in emp); print(' emptyings per minute (real):',dict(sorted(bins.items())))
    print(' state-70 spells:',[(a//1000,k,d) for a,k,d in spells])
