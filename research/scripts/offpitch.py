# Players off the pitch while the ball is in play (#116). Usage: offpitch.py <logs dir> [min seconds, default 3]
# off = |x| > 13700 or |z| > 9000 (units, 256/m; goal line near 13465, touchline near 8700); in play = restart column 0; keepers (ids 1, 12) excluded.
import csv,sys,glob,os,collections
root=sys.argv[1]; mins=float(sys.argv[2]) if len(sys.argv)>2 else 3.0
res=[]; nfiles=0; tot=0
for f in sorted(glob.glob(os.path.join(root,'**','pos*.csv'),recursive=True)):
    try:
        with open(f,newline='',encoding='utf-8',errors='replace') as fh:
            r=csv.reader(fh);h=next(r)
            if not {'ms','id','state','px','pz','restart','mode'}<=set(h): continue
            ix={k:h.index(k) for k in ('ms','id','state','px','pz','restart','mode')}
            nfiles+=1;cur={}
            for row in r:
                try: ms=int(row[ix['ms']]);i=int(row[ix['id']]);x=float(row[ix['px']]);z=float(row[ix['pz']]);rs=int(row[ix['restart']])
                except: continue
                if i<1 or i>22: continue
                tot+=1
                off=(abs(x)>13700 or abs(z)>8900) and rs==0 and i not in (1,12)
                if off:
                    if i not in cur: cur[i]=[ms,ms,row[ix['state']],row[ix['mode']],x,z]
                    else: cur[i][1]=ms
                elif i in cur:
                    a=cur.pop(i)
                    if (a[1]-a[0])/1000>=mins: res.append((f,i)+tuple(a))
            for i,a in cur.items():
                if (a[1]-a[0])/1000>=mins: res.append((f,i)+tuple(a))
    except Exception: pass
print('files',nfiles,'player-rows',tot,'episodes off pitch >=',mins,'s :',len(res))
c=collections.Counter(os.path.dirname(a[0]) for a in res)
for d,n in c.most_common(8): print(' ',n,d)
for a in res[:12]: print(' ',os.path.relpath(a[0]),'id',a[1],'t',a[2]/1000,'dur',(a[3]-a[2])/1000,'state',a[4],'mode',a[5],'pos',int(a[6]),int(a[7]))
