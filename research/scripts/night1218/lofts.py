# #77 lofted passes that leave along the ground: for each carrier entering a kick state (4 shot, 5 ground pass, 6 through, 8 lofted,
# 9 cross), the ball's peak height (-by / 256, about 0.11 m on the ground) over the 1.5 game s after the ball leaves.  Usage: lofts.py out.json files...
import sys,os,json,math
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from evlib import load,U
from passes import speed_of
KS=(4,5,6,8,9)
def analyse(path,fr=None):
    fr=fr or load(path); n=len(fr)
    if n<100: return None
    sp=speed_of(fr); T=[f['ms']*sp/1000 for f in fr]; out=[]
    last={}
    for i in range(1,n):
        c=fr[i]['carrier']
        if not c or fr[i]['restart']!=0: continue
        p=fr[i]['pl'][c]; s=p['state']; s0=fr[i-1]['pl'][c]['state']
        if s not in KS or s==s0 or T[i]-last.get(c,-9)<1: continue
        last[c]=T[i]
        # the ball leaves: first frame within 1 s where it is > 0.8 m from the kicker and moving > 5 m/s
        k=None
        for j in range(i+1,n):
            if T[j]-T[i]>1: break
            q=fr[j]['pl'][c]; b=fr[j]['ball']; b0=fr[j-1]['ball']
            v=math.hypot(b[0]-b0[0],b[1]-b0[1])/U/max(T[j]-T[j-1],1e-3)
            if math.hypot(b[0]-q['px'],b[1]-q['pz'])/U>0.8 and v>5: k=j; break
        if k is None: continue
        hs=[-fr[j]['ball'][2]/U for j in range(max(0,k-2),n) if T[j]-T[k]<=1.5]
        v=math.hypot(fr[k]['ball'][0]-fr[k-1]['ball'][0],fr[k]['ball'][1]-fr[k-1]['ball'][1])/U/max(T[k]-T[k-1],1e-3)
        out.append(dict(state=s,team=p['team'],slot=p['slot'],peak=round(max(hs),2),v=round(v,1),t=round(T[i],1),patch=fr[i]['patch'],
                        keys=0))
    return dict(file=path,speed=round(sp,2),kicks=out)
if __name__=='__main__':
    res=[]
    for p in sys.argv[2:]:
        try: x=analyse(p)
        except Exception as e: print(p,'ERR',repr(e)[:60],flush=True); continue
        if x: res.append(x); print(p,x['speed'],len(x['kicks']),flush=True)
    json.dump(res,open(sys.argv[1],'w'))
