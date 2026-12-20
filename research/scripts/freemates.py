# Passing options for the ball carrier (#142): the 3 nearest team-mates within 30 m, share marked (nearest opponent < 3 m),
# share behind or level (<= 3 m ahead of the carrier along the attack), free options ahead (opponent > 4 m, > 3 m ahead).
# usage: freemates.py game <pos csv|dir> ... | freemates.py real <metrica dir>
import sys,glob,os,csv,math,collections
def analyse(mates,opps,c,dirn,acc):
    # mates, opps: lists of (x,z) in metres excluding keeper/carrier; c = carrier (x,z)
    near=sorted(((math.hypot(x-c[0],z-c[1]),x,z) for x,z in mates))
    near=[m for m in near if m[0]<30][:3]
    free_ahead=0
    for d,x,z in [(math.hypot(x-c[0],z-c[1]),x,z) for x,z in mates]:
        if d<30 and (x-c[0])*dirn>3 and min((math.hypot(x-ox,z-oz) for ox,oz in opps),default=99)>4: free_ahead+=1
    acc['n']+=1; acc['free_ahead']+=free_ahead
    for d,x,z in near:
        acc['m']+=1
        acc['marked']+=min((math.hypot(x-ox,z-oz) for ox,oz in opps),default=99)<3
        acc['behind']+=(x-c[0])*dirn<=3
def show(name,acc):
    n=max(1,acc['n']);m=max(1,acc['m'])
    print(f"{name}: {acc['n']} samples; near mates marked {100*acc['marked']/m:.0f} %, behind or level {100*acc['behind']/m:.0f} %, free options ahead {acc['free_ahead']/n:.2f} per sample")
def game(paths):
    acc=collections.Counter()
    files=[]
    for p in paths: files+= [p] if os.path.isfile(p) else glob.glob(os.path.join(p,'**','pos*.csv'),recursive=True)
    for f in files:
        try:
            with open(f,newline='',encoding='utf-8',errors='replace') as fh:
                r=csv.reader(fh);h=next(r)
                if not {'ms','carrier','id','team','px','pz'}<=set(h): continue
                ix={k:h.index(k) for k in ('ms','carrier','id','team','px','pz')}
                cur=None;rows=[];k=0
                def flush(rows):
                    nonlocal k
                    k+=1
                    if k%4: return
                    car=rows[0][1]
                    if not 1<=car<=22: return
                    P={i:(team,x/256.0,z/256.0) for _,_,i,team,x,z in rows}
                    if car not in P or len(P)<22: return
                    t=P[car][0]; kp=1 if t==0 else 12
                    if kp not in P: return
                    dirn=-1 if P[kp][1]>0 else 1
                    mates=[(x,z) for i,(tt,x,z) in P.items() if tt==t and i!=car and i!=kp]
                    opps=[(x,z) for i,(tt,x,z) in P.items() if tt!=t and i not in (1,12)]
                    analyse(mates,opps,(P[car][1],P[car][2]),dirn,acc)
                for row in r:
                    try: ms=int(row[ix['ms']]);car=int(row[ix['carrier']]);i=int(row[ix['id']]);t=int(row[ix['team']]);x=float(row[ix['px']]);z=float(row[ix['pz']])
                    except: continue
                    if ms!=cur:
                        if rows: flush(rows)
                        rows=[];cur=ms
                    rows.append((ms,car,i,t,x,z))
                if rows: flush(rows)
        except Exception as e: pass
    show('game',acc)
def real(d):
    acc=collections.Counter()
    for g in (1,2):
        H=list(csv.reader(open(os.path.join(d,f'Sample_Game_{g}_RawTrackingData_Home_Team.csv'))))
        A=list(csv.reader(open(os.path.join(d,f'Sample_Game_{g}_RawTrackingData_Away_Team.csv'))))
        def players(row):
            out=[]
            for j in range(3,len(row)-2,2):
                try: out.append((float(row[j])*105-52.5,float(row[j+1])*68-34))
                except: out.append(None)
            return out
        for k in range(3,min(len(H),len(A)),10):
            h,a=H[k],A[k]
            try: bx=float(h[-2])*105-52.5;bz=float(h[-1])*68-34
            except: continue
            ph,pa=players(h),players(a)
            best=None
            for t,pl in ((0,ph),(1,pa)):
                for i,p in enumerate(pl):
                    if p is None: continue
                    d_=math.hypot(p[0]-bx,p[1]-bz)
                    if d_<2.0 and (best is None or d_<best[0]): best=(d_,t,i)
            if not best: continue
            _,t,ci=best
            own=ph if t==0 else pa; oth=pa if t==0 else ph
            if own[0] is None: continue
            dirn=-1 if own[0][0]>0 else 1
            mates=[p for i,p in enumerate(own) if p is not None and i not in (0,ci)]
            opps=[p for i,p in enumerate(oth) if p is not None and i!=0]
            analyse(mates,opps,own[ci],dirn,acc)
    show('real',acc)
if sys.argv[1]=='game': game(sys.argv[2:])
else: real(sys.argv[2])
