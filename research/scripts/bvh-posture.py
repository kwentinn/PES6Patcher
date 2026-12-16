# Posture of PES6 BVH animations (forward kinematics from bvh-fk.py): per frame, trunk lean sideways/forwards,
# hip and shoulder line yaw (twist), pelvis lateral offset; summary per animation.
# Usage: python bvh-posture.py research/scripts/bvh-fk.py research/reference/anims 65,69
import sys,math
src=open(sys.argv[1]).read().split("def curves")[0]; g={}; exec(src,g); load=g["load"]; fk=g["fk"]
base=sys.argv[2]; ids=sys.argv[3].split(',')
def deg(a,b): return math.degrees(math.atan2(a,b))
for i in ids:
    J,F=load(f"{base}/anim_{int(i):04d}.bvh"); P=[fk(J,f) for f in F]
    p0,p1=P[0]['pelvis'],P[-1]['pelvis']
    print(f"== {i}: {len(F)} frames, pelvis start {[round(x) for x in p0]} end {[round(x) for x in p1]}")
    rows=[]
    for p in P:
        pe=p['pelvis']; sh=[(a+b)/2 for a,b in zip(p['shoulder_r'],p['shoulder_l'])]; v=[a-b for a,b in zip(sh,pe)]
        hip=[a-b for a,b in zip(p['hip_r'],p['hip_l'])]; shl=[a-b for a,b in zip(p['shoulder_r'],p['shoulder_l'])]
        side=deg(v[0],v[1]); fwd=deg(v[2],v[1])           # lean towards +x / +z
        hy=deg(hip[2],hip[0]); sy=deg(shl[2],shl[0])        # yaw of hip and shoulder lines (0 = along x)
        rows.append((side,fwd,hy,sy,sy-hy,pe[0]-p0[0],p['head'][0]-pe[0]))
    names=['lean side','lean fwd','hip yaw','shoulder yaw','twist','pelvis dx','head-pelvis dx']
    for k,n in enumerate(names):
        v=[r[k] for r in rows]
        print(f"  {n:15} mean {sum(v)/len(v):7.1f}  min {min(v):7.1f}  max {max(v):7.1f}  | "+' '.join(f'{x:.0f}' for x in v[::3]))
