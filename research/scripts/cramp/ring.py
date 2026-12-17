# Read the cramp ring (cramp-N.txt = pes6r dump -Address 0xBC3300 -Length 0x500) and stats-N.txt: one line per meter emptied.
import sys,re
def words(path):
    w={}
    for l in open(path,encoding='utf-8',errors='replace'):
        m=re.match(r'0x([0-9A-F]+):.*i32=\s*(-?\d+)',l)
        if m: w[int(m.group(1),16)]=int(m.group(2))&0xFFFFFFFF
    return w
tot={'emptied':0,'tired':0,'cramps':0}; allp=[]
for f in sys.argv[1:]:
    w=words(f); n=w.get(0xBC331C,0)
    rows=[]
    for i in range(min(n,128)):
        t=w.get(0xBC3400+i*8,0); x=w.get(0xBC3404+i*8,0)
        rows.append((t, x&255, (x>>8)&255, (x>>16)&255, x>>24))
    tot['emptied']+=w.get(0xBC3314,0); tot['tired']+=w.get(0xBC3318,0); tot['cramps']+=w.get(0xBC3308,0)
    print(f, 'emptied',w.get(0xBC3314),'tired+running',w.get(0xBC3318),'cramps',w.get(0xBC3308), 'ring',n)
    for r in rows: print('  timer %5d energy %3d%% team %d slot %2d state %3d flags %d'%(r[0],r[1],r[2]>>5,r[2]&31,r[3],r[4]))
    allp+= [r[1] for r in rows]
print('total',tot); print('energy % at emptying, sorted:',sorted(allp))
