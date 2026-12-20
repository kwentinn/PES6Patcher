# Cross outcome by landing zone. Usage: cross-outcomes.py <logs dir>
# Episode = player state 9; kick = end of episode; landing = ball at +1.6 s; success = next carrier within 6 s is a team-mate of the crosser.
import csv,sys,glob,os,collections
root=sys.argv[1]; U=256.0
cells=collections.defaultdict(lambda:[0,0])  # key -> [n, success]
tot=[0,0]
for f in sorted(glob.glob(os.path.join(root,'**','pos*.csv'),recursive=True)):
    try:
        with open(f,newline='',encoding='utf-8',errors='replace') as fh:
            r=csv.reader(fh);h=next(r)
            need={'ms','id','team','state','carrier','bx','bz'}
            if not need<=set(h): continue
            ix={k:h.index(k) for k in need}
            frames=collections.OrderedDict()  # ms -> (carrier,bx,bz)
            st9={}   # id -> (last ms, team)
            ends=[]
            cur={}
            for row in r:
                try: ms=int(row[ix['ms']]);i=int(row[ix['id']]);s=int(row[ix['state']]);t=int(row[ix['team']]);c=int(row[ix['carrier']]);bx=float(row[ix['bx']]);bz=float(row[ix['bz']])
                except: continue
                if i<1 or i>22: continue
                frames[ms]=(c,bx,bz)
                if s==9: cur[i]=(ms,t,bx,bz)
                elif i in cur:
                    ends.append((i,)+cur.pop(i))
            ts=sorted(frames)
            import bisect
            for i,ms,t,kx,kz in ends:
                if abs(kz)/U<14 or abs(kx)/U<20: continue   # only crosses from the wings, attacking half
                k=bisect.bisect_left(ts,ms+1600)
                if k>=len(ts): continue
                lc,lx,lz=frames[ts[k]]
                # first carrier after 1.0 s
                ok=None
                for m in ts[bisect.bisect_left(ts,ms+1000):bisect.bisect_left(ts,ms+6000)]:
                    c=frames[m][0]
                    if 1<=c<=22: ok=((c<=11)==(i<=11)); break
                if ok is None: continue
                # normalise: attack to +x
                sx=1 if kx>0 else -1
                x=lx*sx/U; z=abs(lz)/U
                if x<20: continue
                zone='box centre' if (x>36 and z<9) else 'box side/6yd' if (x>36 and z<20.16) else 'corner area of the box (x>36, z 12-20)' if False else ('outside box, behind' if x>36 else 'outside box, front')
                # finer: near box corners = x in 34..40 and z in 14..24 (wide corner of the box) or x>36 and 14<z<20.16
                near_corner=(x>33 and 13<=z<=24)
                key=('near box corner' if near_corner else zone)
                cells[key][0]+=1; cells[key][1]+=ok
                tot[0]+=1; tot[1]+=ok
    except Exception as e: pass
print('crosses with outcome',tot[0],'success',tot[1], '%.0f %%'%(100*tot[1]/max(1,tot[0])))
for k,(n,s) in sorted(cells.items(),key=lambda x:-x[1][0]): print('%-30s n=%4d success %3.0f %%'%(k,n,100*s/n))
