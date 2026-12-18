# Port check (#134): portcheck.py <dir> : cramps seen in memlog.txt (table 0xBC3D80, counters, injury cell, match timer), their warning and fall
# times, then foot sliding per animation of the cramped players after their cramp (pos-1.csv), as slide.py.
import sys,csv,statistics as st,collections
D=sys.argv[1]; ev=[]; first={}; prev=bytes(64)
for l in open(f'{D}/memlog.txt'):
    if l.startswith('#'): continue
    f=[x.strip() for x in l.split('|')]; ms=int(f[0].split()[0])
    tab=bytes.fromhex(f[0].split(maxsplit=1)[1].replace(' ','')) if len(f[0].split())>1 else bytes.fromhex(f[0].replace(' ',''))
    cnt=bytes.fromhex(f[1].replace(' ','')); tm=int.from_bytes(bytes.fromhex(f[3].replace(' ','')),'little')
    for i in range(64):
        a,b=prev[i],tab[i]
        if a!=b and (a==0 or b in(0,1)): ev.append((ms,tm,i,a,b,int.from_bytes(cnt[:4],'little')))
        if a==0 and b: first.setdefault(i,tm)
    prev=tab
for e in ev: print('ms %6d timer %5d  team %d slot %2d  %3d -> %3d  cramps %d'%(e[0],e[1],e[2]>>5,e[2]&31,e[3],e[4],e[5]))
me=collections.defaultdict(list); them=collections.defaultdict(list); last={}
for r in csv.DictReader(open(f'{D}/pos-1.csv')):
    key=r['id']; ms=int(r['ms']); x=int(r['px']); z=int(r['pz']); p=last.get(key); last[key]=(ms,x,z)
    if not p or not 0<ms-p[0]<=300 or r['restart']!='0': continue
    v=((x-p[1])**2+(z-p[2])**2)**0.5*1000/(ms-p[0]); a=r['anim']; i=int(r['team'])*32+int(r['slot']); t=first.get(i)
    if t is not None and int(r['match_timer'])>t and r['state'] not in ('70','20','253'): me[a].append(v)
    else: them[a].append(v)
rows=[(a,len(v),st.median(v),st.median(them[a])) for a,v in me.items() if len(v)>=8 and len(them[a])>=20]
for a,n,m,o in sorted(rows,key=lambda r:-r[1])[:10]: print(f'anim {a:>5} n {n:5} cramped {m:6.0f} others {o:6.0f} ratio {m/o:.2f}' if o else '')
w=[(n,m/o) for a,n,m,o in rows if o]
if w: print('weighted ratio %.3f, share under 0.8: %.1f %% (%d samples)'%(sum(n*r for n,r in w)/sum(n for n,_ in w),100*sum(n for n,r in w if r<0.8)/sum(n for n,_ in w),sum(n for n,_ in w)))
