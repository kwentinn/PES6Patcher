# #79 shots after a low cross: for each shot (carrier enters state 4, ball leaves > 12 m/s towards a goal from < 30 m), the pass
# before it (kicker a team-mate, within 3 s: its peak height, start z), the time the shooter had the ball, his animation at the kick,
# and the ball height where it crosses the goal line (or its peak within 1.2 s if it never gets there).  Usage: shots79.py out.json files...
import sys,os,json,math
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from evlib import load,U
from passes import speed_of
GX=13440
def analyse(path,fr=None):
    fr=fr or load(path); n=len(fr)
    if n<100: return None
    sp=speed_of(fr); T=[f['ms']*sp/1000 for f in fr]; out=[]; last=-9
    for i in range(1,n):
        c=fr[i]['carrier']
        if not c or fr[i]['restart']!=0: continue
        p=fr[i]['pl'][c]
        if p['state']!=4 or fr[i-1]['pl'][c]['state']==4 or T[i]-last<1.5: continue
        k=None
        for j in range(i+1,n):
            if T[j]-T[i]>1: break
            b=fr[j]['ball']; b0=fr[j-1]['ball']; q=fr[j]['pl'][c]
            v=math.hypot(b[0]-b0[0],b[1]-b0[1])/U/max(T[j]-T[j-1],1e-3)
            if math.hypot(b[0]-q['px'],b[1]-q['pz'])/U>0.8 and v>12: k=j; break
        if k is None: continue
        b0=fr[k-1]['ball']; b1=fr[k]['ball']; vx=b1[0]-b0[0]
        if abs(vx)<1: continue
        gx=GX if vx>0 else -GX
        if abs(gx-b0[0])>30*U: continue
        last=T[i]
        # goal-line crossing height, else peak within 1.2 s
        hline=None; hpk=0; zline=None
        for j in range(k,n):
            if T[j]-T[k]>2.5: break
            hpk=max(hpk,-fr[j]['ball'][2]/U) if T[j]-T[k]<=1.2 else hpk
            if abs(fr[j]['ball'][0])>=GX and (fr[j]['ball'][0]>0)==(gx>0):
                a=fr[j-1]['ball']; b=fr[j]['ball']; f=(abs(gx)-abs(a[0]))/max(abs(b[0])-abs(a[0]),1e-3)
                hline=-(a[2]+(b[2]-a[2])*f)/U; zline=(a[1]+(b[1]-a[1])*f)/U; break
            if fr[j]['restart']!=0 and abs(fr[j]['ball'][0])<GX-200: break
        # the shooter's time on the ball before the shot, and the pass that brought it
        s=i
        while s>0 and fr[s-1]['carrier']==c: s-=1
        held=T[i]-T[s]
        prev=None
        for j in range(s-1,-1,-1):
            if T[s]-T[j]>3: break
            cc=fr[j]['carrier']
            if cc and cc!=c:
                if fr[j]['pl'][cc]['team']==p['team']:
                    pk=max(-fr[m]['ball'][2]/U for m in range(j,s+1))
                    prev=dict(peak=round(pk,2),z=round(fr[j]['ball'][1]/U,1),x=round(fr[j]['ball'][0]/U,1),state=fr[j]['pl'][cc]['state'],dt=round(T[s]-T[j],2))
                break
        v=math.hypot(b1[0]-b0[0],b1[1]-b0[1])/U/max(T[k]-T[k-1],1e-3)
        goals=fr[min(n-1,k+60)]['hg']+fr[min(n-1,k+60)]['ag']-fr[k]['hg']-fr[k]['ag']
        out.append(dict(team=p['team'],slot=p['slot'],anim=fr[k-1]['pl'][c]['anim'],anim_i=p['anim'],dist=round(abs(gx-b0[0])/U,1),v=round(v,1),
                        held=round(held,2),prev=prev,hline=None if hline is None else round(hline,2),zline=zline and round(zline,1),
                        peak=round(hpk,2),h0=round(-fr[k-1]['ball'][2]/U,2),h1=round(-fr[min(n-1,k+3)]['ball'][2]/U,2),goal=goals>0,patch=fr[i]['patch']))
    return dict(file=path,speed=round(sp,2),shots=out)
if __name__=='__main__':
    res=[]
    for p in sys.argv[2:]:
        try: x=analyse(p)
        except Exception as e: print(p,'ERR',repr(e)[:60],flush=True); continue
        if x: res.append(x); print(p,x['speed'],len(x['shots']),flush=True)
    json.dump(res,open(sys.argv[1],'w'))
