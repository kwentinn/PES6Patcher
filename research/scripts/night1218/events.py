# Event detectors on positions logs: touchline runs, shots, ball losses, overruns.  Usage: events.py <out prefix> <csv.gz>...
import sys,json,math,collections
from evlib import *
import os
_sp=os.environ.get('STATS_JSON',os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','stats-fra-eng.json'))
STATS=json.load(open(_sp)) if os.path.exists(_sp) else {}   # player stats (France - England only); empty without the file
def stat(p,i): b=STATS.get(f"{p['team']}-{p['slot']}"); return (b[i]&0x7f) if b else -1
def who(p): return f"{'FRA' if p['team']==0 else 'ENG'}{p['slot']}(r{p['role']})"
G=13440.0; LINE=None
OFF_M,OFF_S=2.0,3.0   # section E: metres beyond a line, game seconds
SPEED=1.0   # game speed of the log (2 for speed-x2): set by the caller; section E durations are in game seconds
def kmh(v): return v*3.6
def offpitch(fr,T,path,ev):
    n=len(fr)
    # --- E off the pitch (#116): an outfield player more than OFF_M beyond a line for more than OFF_S while the ball is in play
    XL,ZL=13440+OFF_M*U,8704+OFF_M*U
    for pid in range(1,23):
        s=None
        for i in range(n+1):
            p=fr[i]['pl'][pid] if i<n else None
            out=i<n and fr[i]['restart']==0 and p['role']!=0 and (abs(p['px'])>XL or abs(p['pz'])>ZL) and (i==0 or T[i]-T[i-1]<400)
            if out and s is None: s=i
            if not out and s is not None:
                e=i-1
                if T[e]-T[s]>=OFF_S*1000/SPEED:
                    q=fr[s]['pl'][pid]; r=next((k for k in range(s,-1,-1) if fr[k]['restart']!=0),None)
                    ev['off'].append(dict(who=who(q),file=os.path.basename(path),t=T[s]/1000,dur=(T[e]-T[s])/1000*SPEED,
                        x=q['px']/U,z=q['pz']/U,maxout=max(max(abs(fr[k]['pl'][pid]['px'])-13440,abs(fr[k]['pl'][pid]['pz'])-8704) for k in range(s,e+1))/U,
                        tx=q['tx']/U,tz=q['tz']/U,mode=q['mode'],state=q['state'],modes=sorted({fr[k]['pl'][pid]['mode'] for k in range(s,e+1)}),
                        states=sorted({fr[k]['pl'][pid]['state'] for k in range(s,e+1)}),since_restart=(T[s]-T[r])/1000 if r is not None else -1,
                        carrier=fr[s]['carrier']==pid,patch=fr[s]['patch']))
                s=None
def analyse(path,ev):
    fr=load(path); n=len(fr); T=[f['ms'] for f in fr]
    # ball speed (m/s) over ~3 frames, and dt guard
    def bs(i,k=2):
        j=max(0,i-k); dt=(T[i]-T[j])/1000
        return d(fr[i]['ball'],fr[j]['ball'])/dt/U if 0<dt<0.4 else 0
    def pv(i,pid,k=6):
        j=max(0,i-k); dt=(T[i]-T[j])/1000; a=fr[j]['pl'][pid]; b=fr[i]['pl'][pid]
        if not 0<dt<0.6: return 0,0,0
        dx,dz=b['px']-a['px'],b['pz']-a['pz']; return math.hypot(dx,dz)/dt/U, dx, dz
    def near_opp(i,pid,pos=None):
        f=fr[i]; p=f['pl'][pid]; q=pos or (p['px'],p['pz'])
        return min(d(q,(o['px'],o['pz'])) for k,o in f['pl'].items() if o['team']!=p['team'])/U
    def run_end(i,sec):   # index sec seconds later
        j=i
        while j<n-1 and T[j]-T[i]<sec*1000: j+=1
        return j
    # touchline position from the throw-in restarts (2)
    zs=[abs(fr[i]['ball'][1]) for i in range(1,n) if fr[i]['restart']==2 and fr[i-1]['restart']==0]
    line=sorted(zs)[len(zs)//2] if zs else 9000
    ev['line']=line
    # possession segments (restart 0 only)
    seg=[]; i=0
    while i<n:
        c=fr[i]['carrier']
        if c and fr[i]['restart']==0:
            j=i
            while j+1<n and fr[j+1]['carrier']==c and fr[j+1]['restart']==0 and T[j+1]-T[j]<300: j+=1
            if j-i>=3: seg.append((i,j,c))
            i=j+1
        else: i+=1
    # --- A touchline runs
    for (a,b,c) in seg:
        ins=[k for k in range(a,b+1) if abs(fr[k]['pl'][c]['pz'])>=line-384]   # within 1.5 m of the line
        if len(ins)<8: continue
        s=ins[0]; e=ins[-1]; p=fr[s]['pl'][c]
        v,dx,dz=pv(s,c); mind=min(near_opp(k,c) for k in range(s,e+1,2))
        bd=max(d(fr[k]['ball'][:2],(fr[k]['pl'][c]['px'],fr[k]['pl'][c]['pz']))/U for k in range(s,e+1))
        out=any(fr[k]['restart']==2 for k in range(b,min(n,run_end(b,1.5)+1)))
        vm=sum(pv(k,c)[0] for k in range(s,e+1,3))/len(range(s,e+1,3))
        ev['touch'].append(dict(who=who(p),team=p['team'],dur=(T[e]-T[s])/1000,speed=vm,sprint=vm>7.0,minopp=mind,press=mind<3.0,maxballdist=bd,far=bd>1.8,out=out,
                                tech=stat(p,0x18),drib=stat(p,0xA),patch=fr[s]['patch']))
    # --- C losses
    for si,(a,b,c) in enumerate(seg):
        p=fr[b]['pl'][c]; j=run_end(b,1.5); nxt=None
        for k in range(b+1,j+1):
            if fr[k]['carrier'] and fr[k]['carrier']!=c: nxt=(k,fr[k]['carrier']); break
            if fr[k]['restart']!=0: nxt=(k,0); break
        if not nxt: continue
        k,c2=nxt
        opp_gain = c2 and fr[k]['pl'][c2]['team']!=p['team']
        out_play = c2==0
        if not (opp_gain or out_play): continue
        bsp=max(bs(m) for m in range(b,min(n,b+4)))
        dist=d(fr[b]['ball'][:2],(p['px'],p['pz']))/U
        v=pv(b,c)[0]; mo=near_opp(b,c)
        if bsp>14:
            kind='coup de pied (passe/tir/dégagement) perdu' if opp_gain else 'coup de pied sorti du terrain'
        elif opp_gain and fr[k]['pl'][c2]['role']==0: kind='sortie/prise du gardien'
        elif opp_gain and mo<1.6: kind='tacle / pression'
        elif dist>1.8: kind='ballon trop poussé'
        else: kind='autre (contrôle raté, rebond)'
        if out_play and bsp<=14: kind='ballon sorti en dribble'
        ev['loss'].append(dict(who=who(p),kind=kind,speed=v,sprint=v>7,minopp=mo,balldist=dist,ballspeed=bsp,tech=stat(p,0x18),drib=stat(p,0xA),patch=fr[b]['patch']))
    # --- B shots
    last=-99
    for (a,b,c) in seg:
        p=fr[b]['pl'][c]
        bx,bz,by=fr[b]['ball']
        # ball leaves with speed within 0.3 s
        k=None
        for m in range(b,min(n,b+6)):
            if bs(m,1)>16: k=m; break
        if k is None or k-last<20: continue
        i0=k; b0=fr[i0]['ball']; b1=fr[min(n-1,i0+2)]['ball']
        vx=b1[0]-b0[0]; vz=b1[1]-b0[1]
        if abs(vx)<1: continue
        gx=G*(1 if vx>0 else -1)
        if abs(gx-b0[0])>8960 or p['role']==0: continue    # more than ~35 m from that goal line, or a keeper's kick
        t=(gx-b0[0])/vx; zc=b0[1]+vz*t
        if t<0 or abs(zc)>937+500: continue                 # not aimed at the goal (post width + 2 m)
        # the shooter aims at the goal line the right way for the team?  accept any
        last=k
        res=None; kk=k
        for m in range(k,min(n,run_end(k,6)+1)):
            if fr[m]['hg']+fr[m]['ag']>fr[k]['hg']+fr[k]['ag']: res='but'; break
            cc=fr[m]['carrier']
            if m>k+2 and cc and fr[m]['pl'][cc]['team']!=p['team']:
                res='arrêt du gardien' if fr[m]['pl'][cc]['role']==0 else 'contré (adversaire récupère)'; break
            if m>k+2 and fr[m]['restart'] in (3,6) : res='hors cadre / dévié (sortie de but ou corner)'; break
        if res is None:
            for m in range(k+3,min(n,run_end(k,6)+1)):
                if fr[m]['restart']!=0: res='arrêt de jeu, code %d'%fr[m]['restart']; break
        if res is None: res='autre (ballon encore en jeu)'
        face=fr[k]['pl'][c]['facing']; ang=(math.degrees(math.atan2(-vz,vx)))
        mis=abs(((ang-face+540)%360)-180)
        v=pv(k,c)[0]
        ev['shot'].append(dict(who=who(p),res=res,dist=(abs(gx-b0[0]))/U,zc=abs(zc)/U,press=near_opp(k,c)<2.5,minopp=near_opp(k,c),speed=v,sprint=v>7,
                               misaligned=mis>35,mis=mis,ballspeed=bs(k+1) if k+1<n else 0,height=b0[2],tech=stat(p,0x18),shotacc=stat(p,0x10),patch=fr[k]['patch']))
    # --- D overruns: carrier runs, ball goes from ahead to behind within 0.5 s, no kick
    for (a,b,c) in seg:
        k=a+6
        while k<=b-3:
            v,dx,dz=pv(k,c)
            if v>2.5:
                nx,nz=dx/(v*0.3*U+1e-9)*0+dx, dz
                ln=math.hypot(dx,dz); ux,uz=dx/ln,dz/ln
                def rel(m):
                    f=fr[m]; pl=f['pl'][c]; return ((f['ball'][0]-pl['px'])*ux+(f['ball'][1]-pl['pz'])*uz)/U
                r0=rel(k-4); r1=rel(k+3)
                if r0>0.35 and r1<-0.35 and max(bs(m) for m in range(k-2,k+4))<9 and d(fr[k+3]['ball'][:2],(fr[k+3]['pl'][c]['px'],fr[k+3]['pl'][c]['pz']))/U<1.5:
                    p=fr[k]['pl'][c]
                    ev['over'].append(dict(who=who(p),speed=v,sprint=v>7,tech=stat(p,0x18),drib=stat(p,0xA),agil=stat(p,0xB+0),minopp=near_opp(k,c),r0=r0,r1=r1,patch=fr[k]['patch'],t=T[k]/1000))
                    k+=20; continue
            k+=2
    offpitch(fr,T,path,ev)
    ev['secs']=ev['secs']+sum(1 for i in range(1,n) if fr[i]['restart']==0)*0.051
if __name__=='__main__':
    out=sys.argv[1]; ev=collections.defaultdict(list); ev['secs']=0
    for pth in sys.argv[2:]: analyse(pth,ev)
    json.dump(ev,open(out+'.json','w'))
    print('play seconds',round(ev['secs']),'line',ev['line'])
    for k in ('touch','shot','loss','over','off'): print(k,len(ev[k]))
