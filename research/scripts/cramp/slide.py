# Foot sliding check: slide.py <dir> <k>...  For each animation, real moved speed (in play) of the cramped players after they get up
# against everyone else's with the same animation. A cramped player moving much slower than others in the same running animation slides.
import sys,csv,re,statistics as st,collections
def ring(path):
    w={}
    for l in open(path,encoding='utf-8',errors='replace'):
        m=re.match(r'0x([0-9A-F]+):.*i32=\s*(-?\d+)',l)
        if m: w[int(m.group(1),16)]=int(m.group(2))&0xFFFFFFFF
    out=[]
    for i in range(min(w.get(0xBC331C,0),128)):
        t=w.get(0xBC3400+i*8,0); x=w.get(0xBC3404+i*8,0)
        if (x>>24)&2: out.append((t,(x>>8)&255))
    return out
D=sys.argv[1]; me=collections.defaultdict(list); them=collections.defaultdict(list)
for k in sys.argv[2:]:
    cr={((i>>5),(i&31)):t for t,i in ring(f'{D}/cramp-{k}.txt')}
    last={}
    for r in csv.DictReader(open(f'{D}/pos-{k}.csv')):
        key=r['id']; ms=int(r['ms']); x=int(r['px']); z=int(r['pz']); p=last.get(key); last[key]=(ms,x,z)
        if not p or not 0<ms-p[0]<=300 or r['restart']!='0': continue
        v=((x-p[1])**2+(z-p[2])**2)**0.5*1000/(ms-p[0]); a=r['anim']
        ts=(int(r['team']),int(r['slot'])); t=cr.get(ts)
        if t is not None and int(r['match_timer'])>t+300 and r['state'] not in ('70','20','253'): me[a].append(v)
        else: them[a].append(v)
rows=[(a,len(v),st.median(v),st.median(them[a]) if len(them[a])>=20 else None) for a,v in me.items() if len(v)>=8]
rows.sort(key=lambda r:-r[1])
print('anim  n(cramped)  median cramped  median others  ratio')
for a,n,m,o in rows[:25]: print(f'{a:>5} {n:>8} {m:>12.0f} {o if o is None else round(o):>12} {"" if not o else round(m/o,2):>8}')
tot=sum(r[1] for r in rows); sl=sum(r[1] for r in rows if r[3] and r[2]/r[3]<0.7)
print(f'samples of cramped players in an animation where others move 1.4 x faster or more: {sl} of {tot}')
w=[(n,m/o) for a,n,m,o in rows if o]
print('weighted mean ratio (cramped / others, same animation): %.3f over %d samples' % (sum(n*r for n,r in w)/sum(n for n,_ in w), sum(n for n,_ in w)))
print('share of samples in animations with a ratio under 0.8: %.1f %%' % (100*sum(n for n,r in w if r<0.8)/sum(n for n,_ in w)))
