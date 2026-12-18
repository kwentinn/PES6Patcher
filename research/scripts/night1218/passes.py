# #48 passes of the computer per minute, from positions logs.  Usage: passes.py out.json files...
# Game time: ms x SPEED (log speed from displacement / speed column, 0.232 at x1).  A release = the carrier changes (not at a set
# piece: carrier state 47/48); kept = a team-mate is next carrier within 6.4 s, lost = an opponent who stood more than 3 m away,
# challenge = an opponent within 3 m (not a release) -- same rules as pes6r compare.  A completed pass also needs the ball in play
# (restart 0) all the way and the ball leaving fast (> 5 m/s within 0.3 s: from the foot, not a dribble taken off him).
import sys,os,json,math,statistics,collections
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from evlib import load,U
def speed_raw(fr):
    rs=[]
    for i in range(1,len(fr)):
        dt=fr[i]['ms']-fr[i-1]['ms']
        if not 0<dt<300: continue
        for k,p in fr[i]['pl'].items():
            q=fr[i-1]['pl'][k]
            if p['speed']>1500 and abs(p['speed']-q['speed'])<100: rs.append(math.hypot(p['px']-q['px'],p['pz']-q['pz'])/(dt/1000)/p['speed'])
        if len(rs)>20000: break
    return statistics.median(rs)/0.232 if rs else 0
def speed_of(fr):
    # game speed of the log, snapped: speed-x2 is exactly 2 (the raw estimate reads 2.0 at 50-100 ms sampling, 2.18 at 30 ms);
    # 0 = neither x1 nor x2 (log left out)
    r=speed_raw(fr)
    return 1.0 if 0.85<r<1.2 else (2.0 if 1.7<r<2.4 else 0.0)
def analyse(path,fr=None):
    fr=fr or load(path); n=len(fr)
    if n<100: return None
    sp=speed_of(fr); T=[f['ms']*sp/1000 for f in fr]
    def ok(i): return 0<T[i]-T[i-1]<0.8*sp
    r=dict(file=path,speed=round(sp,2),patches=sorted({f['patch'] for f in fr}),play=0,poss=[0,0],kept=[0,0],lost=[0,0],won=[0,0],
           passes=[],held=[])
    for i in range(1,n):
        if not ok(i) or fr[i]['restart']!=0: continue
        dt=T[i]-T[i-1]; r['play']+=dt
        c=fr[i]['carrier']
        if c: r['poss'][fr[i]['pl'][c]['team']]+=dt
    since=None
    for k in range(n-1):
        f=fr[k]; c=f['carrier']
        if not c: since=None; continue
        if since is None: since=T[k]
        if fr[k+1]['carrier']==c: continue
        held=T[k]-since; since=None
        p=f['pl'][c]
        if p['state'] in (47,48) or f['restart']!=0: continue
        m=None
        for j in range(k+1,n):
            if T[j]-T[k]>6.4: break
            if fr[j]['carrier'] and fr[j]['carrier']!=c: m=j; break
        if m is None: continue
        t=fr[m]['carrier']; q=f['pl'][t]; tm=p['team']
        if q['team']!=tm and math.hypot(q['px']-p['px'],q['pz']-p['pz'])<3*U:
            if T[m]-T[k]<1.2: r['won'][q['team']]+=1
            continue
        if q['team']!=tm: r['lost'][tm]+=1; continue
        r['kept'][tm]+=1; r['held'].append((tm,held))
        inplay=all(fr[j]['restart']==0 for j in range(k,m+1))
        bsp=0
        for j in range(k+1,min(n,k+12)):
            if T[j]-T[k]>0.3: break
            if T[j]>T[j-1]: bsp=max(bsp,math.hypot(fr[j]['ball'][0]-fr[j-1]['ball'][0],fr[j]['ball'][1]-fr[j-1]['ball'][1])/U/(T[j]-T[j-1]))
        # attack direction: away from the team's own keeper (role 0)
        gk=[pl for pl in f['pl'].values() if pl['team']==tm and pl['role']==0]
        dirx=-1 if (gk and gk[0]['px']>0) else 1
        xa=p['px']*dirx/U                      # -52.5 own goal line .. +52.5 opponents'
        third=0 if xa<-17.5 else (1 if xa<17.5 else 2)
        rq=fr[m]['pl'][t]
        dist=math.hypot(rq['px']-p['px'],rq['pz']-p['pz'])/U
        gain=(rq['px']-p['px'])*dirx/U
        hmax=max(-fr[j]['ball'][2] for j in range(k,m+1))/U   # ball height: -by
        r['passes'].append(dict(team=tm,inplay=inplay,foot=bsp>5,third=third,dist=round(dist,1),gain=round(gain,1),t=round(T[m]-T[k],2),
                                hmax=round(hmax,2),bsp=round(bsp,1)))
    return r
if __name__=='__main__':
    out=[]
    for p in sys.argv[2:]:
        try: x=analyse(p)
        except Exception as e: print(p,'ERR',repr(e)[:60],flush=True); continue
        if x: out.append(x); print(p,x['speed'],round(x['play']),len(x['passes']),flush=True)
    json.dump(out,open(sys.argv[1],'w'))
