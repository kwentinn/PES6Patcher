# What the keeper does with the ball (#136). Usage: keeper-release.py <logs dir>
# Episode = keeper (id 1 or 12) is the carrier; release = carrier changes; ball distance from the keeper 1.5 s after release;
# next touch within 6 s: team-mate / opponent; unpressed = no opponent within 10 m of the keeper at release.
import csv,sys,glob,os,collections,math,bisect
root=sys.argv[1]; U=256.0
rows=[]; stat=collections.Counter()
for f in sorted(glob.glob(os.path.join(root,'**','pos*.csv'),recursive=True)):
    try:
        with open(f,newline='',encoding='utf-8',errors='replace') as fh:
            r=csv.reader(fh);h=next(r)
            need={'ms','carrier','bx','bz','id','team','px','pz','restart','state'}
            if not need<=set(h): continue
            ix={k:h.index(k) for k in need}
            fr=collections.OrderedDict()
            for row in r:
                try: ms=int(row[ix['ms']]);c=int(row[ix['carrier']]);i=int(row[ix['id']]);t=int(row[ix['team']]);x=float(row[ix['px']]);z=float(row[ix['pz']]);bx=float(row[ix['bx']]);bz=float(row[ix['bz']]);rs=int(row[ix['restart']])
                except: continue
                if i<1 or i>22: continue
                d=fr.setdefault(ms,{'c':c,'b':(bx,bz),'rs':rs,'p':{}})
                d['p'][i]=(t,x,z,int(row[ix['state']]))
            ts=list(fr)
            prev=None
            for k,ms in enumerate(ts):
                c=fr[ms]['c']
                if prev in (1,12) and c!=prev and fr[ms]['rs']==0 or (prev in (1,12) and c!=prev and fr[ms]['rs'] in (0,)):
                    pass
                if prev in (1,12) and c!=prev:
                    k2=bisect.bisect_left(ts,ms+1500)
                    if k2>=len(ts): prev=c; continue
                    d2=fr[ts[k2]]; kp=fr[ms]['p'].get(prev)
                    if not kp or len(fr[ms]['p'])<22: prev=c; continue
                    dist=math.hypot(d2['b'][0]-kp[1],d2['b'][1]-kp[2])/U
                    opp=min(math.hypot(x-kp[1],z-kp[2]) for i,(t,x,z,_s) in fr[ms]['p'].items() if t!=kp[0] and i not in (1,12))/U
                    nxt=None
                    for m in ts[bisect.bisect_left(ts,ms+500):bisect.bisect_left(ts,ms+6000)]:
                        cc=fr[m]['c']
                        if 1<=cc<=22 and cc!=prev: nxt=cc;break
                    team=('mate' if nxt and ((nxt<=11)==(prev<=11)) else 'opp') if nxt else 'none'
                    pk=fr[ts[k-1]]['p'].get(prev); rows.append((dist,opp,team,fr[ms]['rs'],f,pk[3] if pk else -1))
                prev=c
    except Exception as e: pass
print('keeper releases',len(rows))
def rep(name,sel):
    s=[r for r in rows if sel(r)]
    if not s: return
    short=sum(1 for r in s if r[0]<20); mid=sum(1 for r in s if 20<=r[0]<40); lng=sum(1 for r in s if r[0]>=40)
    mate=sum(1 for r in s if r[2]=='mate')
    print(f'{name}: {len(s)}; ball <20 m {100*short/len(s):.0f} %, 20-40 m {100*mid/len(s):.0f} %, >=40 m {100*lng/len(s):.0f} %; next touch mate {100*mate/len(s):.0f} %')
rep('all',lambda r:True)
rep('unpressed (no opponent within 10 m)',lambda r:r[1]>=10)
rep('pressed (< 10 m)',lambda r:r[1]<10)
rep('unpressed, in play (restart 0)',lambda r:r[1]>=10 and r[3]==0)

print('keeper state just before the release (unpressed, restart 0):')
c=collections.Counter(r[5] for r in rows if r[1]>=10 and r[3]==0)
for st,n in c.most_common(8): 
    sel=[r for r in rows if r[1]>=10 and r[3]==0 and r[5]==st]
    print(f'  state {st}: {n}, median ball distance {sorted(r[0] for r in sel)[len(sel)//2]:.0f} m, next touch mate {100*sum(1 for r in sel if r[2]=="mate")/n:.0f} %')
