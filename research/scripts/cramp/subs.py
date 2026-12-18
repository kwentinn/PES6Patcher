# Forced substitutions of cramp3: subs.py <dir> <k>  (cramp-k.txt = dump of 0xBC3300 .. 0x500, stats-k.txt = squads)
import sys,re,struct
D,k=sys.argv[1],sys.argv[2]
def mem(path):
    w={}
    for l in open(path,encoding='utf-8',errors='replace'):
        m=re.match(r'0x([0-9A-F]+):.*i32=\s*(-?\d+)',l)
        if m: w[int(m.group(1),16)]=int(m.group(2))&0xFFFFFFFF
    return w
w=mem(f'{D}/cramp-{k}.txt'); s=mem(f'{D}/stats-{k}.txt')
raw=b''.join(struct.pack('<I',s.get(0x3BCF558+4*i,0)) for i in range(0xD200//4))
B=[raw[0x50+i*0x348:0x50+i*0x348+0x348] for i in range(64)]
POS=['GK','?1','SW','CB','SB','DMF','WB','CMF','SMF','AMF','WF','SS','CF','?13','?14','?15']
BIT=['GK','SW','CB','SB','DMF','WB','CMF','SMF','AMF','WF','SS','CF']
def who(t,sl):
    b=B[t*32+sl]; nm=b[0xE0:0x100].split(b'\0')[0].decode('latin1','replace')
    can='/'.join(BIT[i] for i in range(12) if b[2+i]&0x80)
    return f'{nm} ({POS[b[1]>>4]}; {can})'
n=w.get(0xBC339C,0)
print(f'match {k}: {n} forced substitutions')
for i in range(min(n,12)):
    x=w.get(0xBC33D0+4*i,0); t,o,inn,sc=x&255,(x>>8)&255,(x>>16)&255,x>>24
    print(f'  team {t}: out {who(t,o)}  ->  in {who(t,inn)}  score {sc}')
