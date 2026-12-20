# Outfield players that stay put far from the ball while it is in play (#116 "players disengage"). Usage: idle-far.py <logs dir> [seconds=8] [ball distance m=30]
import csv,sys,glob,os,collections,math
root=sys.argv[1]; secs=float(sys.argv[2]) if len(sys.argv)>2 else 8; dm=float(sys.argv[3]) if len(sys.argv)>3 else 30
res=[];tot=0;nf=0
for f in sorted(glob.glob(os.path.join(root,'**','pos*.csv'),recursive=True)):
    try:
        with open(f,newline='',encoding='utf-8',errors='replace') as fh:
            r=csv.reader(fh);h=next(r)
            if not {'ms','id','px','pz','bx','bz','restart','state'}<=set(h): continue
            ix={k:h.index(k) for k in ('ms','id','px','pz','bx','bz','restart','state')}
            nf+=1;cur={}
            for row in r:
                try: ms=int(row[ix['ms']]);i=int(row[ix['id']]);x=float(row[ix['px']]);z=float(row[ix['pz']]);bx=float(row[ix['bx']]);bz=float(row[ix['bz']]);rs=int(row[ix['restart']])
                except: continue
                if i<1 or i>22: continue
                tot+=1
                far=rs==0 and i not in (1,12) and math.hypot(x-bx,z-bz)/256>dm
                if far:
                    c=cur.get(i)
                    if c is None: cur[i]=[ms,ms,x,z,0.0]
                    else:
                        c[4]=max(c[4],math.hypot(x-c[2],z-c[3])/256); c[1]=ms
                else:
                    c=cur.pop(i,None)
                    if c and (c[1]-c[0])/1000>=secs and c[4]<1.0: res.append((f,i,c))
    except Exception: pass
print('files',nf,'rows',tot,'idle-far episodes',len(res))
cnt=collections.Counter(os.path.dirname(a[0]) for a in res)
for d,n in cnt.most_common(6): print(' ',n,d)
for f,i,c in res[:8]: print(' ',os.path.relpath(f),'id',i,'t',c[0]/1000,'dur',(c[1]-c[0])/1000)
