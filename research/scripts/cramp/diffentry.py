import sys,json,struct
exec(open('pe.py').read())
inst=PE(sys.argv[1]); var=PE(sys.argv[2]); name=sys.argv[3]
assert [s[:5] for s in inst.secs]==[s[:5] for s in var.secs], 'sections differ'
a,b=inst.d,var.d; assert len(a)==len(b)
def va(off):
    for nm,vs,va0,rs,ra,*_ in inst.secs:
        if ra<=off<ra+((rs+0xFFF)&~0xFFF): return inst.base+va0+off-ra
    raise Exception(hex(off))
rows=[];i=0
while i<len(a):
    if a[i]==b[i]: i+=1; continue
    s=i; gap=0
    while i<len(a) and gap<8: gap = gap+1 if a[i]==b[i] else 0; i+=1
    e=i-8 if i<len(a) else len(a)
    while e>s and a[e-1]==b[e-1]: e-=1
    rows.append({'address':f'0x{va(s):X}','original':a[s:e].hex(' ').upper(),'patched':b[s:e].hex(' ').upper()})
print(len(rows),'ranges',sum(len(r['patched'].split()) for r in rows),'bytes', file=sys.stderr)
secs=set()
for r in rows:
    v=int(r['address'],16)
    for nm,vs,va0,*_ in inst.secs:
        if inst.base+va0<=v<inst.base+va0+vs: secs.add(nm)
print(secs,file=sys.stderr)
json.dump(rows,open(name+'.json','w'))
