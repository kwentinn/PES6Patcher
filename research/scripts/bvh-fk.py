# Forward kinematics of PES6 BVH exports: per key frame, height of each ankle above its lowest point (cm-ish units)
# and which foot is down; then the correlation of each candidate's ankle curves with the reference (direct and mirrored).
# Usage: python bvh-fk.py <anims folder> <id> [ids...]   (ankle curves of research/reference/anims BVH exports)
import sys,math
def load(p):
    L=open(p).read().split('\n'); joints=[]; stack=[]; i=0
    while not L[i].startswith('MOTION'):
        t=L[i].split()
        if t and t[0] in('ROOT','JOINT'): joints.append({'name':t[1],'parent':stack[-1] if stack else None}); cur=len(joints)-1
        elif t and t[0]=='End': cur=None
        elif t and t[0]=='{': stack.append(cur if cur is not None else stack[-1] if stack else None)
        elif t and t[0]=='}': stack.pop()
        elif t and t[0]=='OFFSET' and cur is not None: joints[cur]['off']=[float(x) for x in t[1:4]]
        elif t and t[0]=='CHANNELS' and cur is not None: joints[cur]['ch']=t[2:]
        i+=1
    frames=[[float(x) for x in l.split()] for l in L[i+3:] if l.strip()]
    return joints,frames
def rot(axis,a):
    c,s=math.cos(math.radians(a)),math.sin(math.radians(a))
    return {'X':[[1,0,0],[0,c,-s],[0,s,c]],'Y':[[c,0,s],[0,1,0],[-s,0,c]],'Z':[[c,-s,0],[s,c,0],[0,0,1]]}[axis]
def mm(a,b): return [[sum(a[i][k]*b[k][j] for k in range(3)) for j in range(3)] for i in range(3)]
def mv(a,v): return [sum(a[i][k]*v[k] for k in range(3)) for i in range(3)]
def fk(joints,fr):
    k=0; G={}
    for j,jt in enumerate(joints):
        R=[[1,0,0],[0,1,0],[0,0,1]]; T=list(jt['off'])
        for ch in jt['ch']:
            v=fr[k]; k+=1
            if ch.endswith('position'): T['XYZ'.index(ch[0])]+=v
            else: R=mm(R,rot(ch[0],v))
        if jt['parent'] is None: G[j]=(R,T)
        else:
            PR,PT=G[jt['parent']]; G[j]=(mm(PR,R),[a+b for a,b in zip(PT,mv(PR,T))])
    return {joints[j]['name']:G[j][1] for j in G}
def curves(p):
    J,F=load(p); r=[];l=[]
    for fr in F:
        P=fk(J,fr); r.append(P['ankle_r'][1]); l.append(P['ankle_l'][1])
    up=1 if max(r+l)-min(r+l)>0 else 1
    return r,l
def corr(a,b):
    n=min(len(a),len(b)); a,b=a[:n],b[:n]; ma,mb=sum(a)/n,sum(b)/n
    num=sum((x-ma)*(y-mb) for x,y in zip(a,b)); den=math.sqrt(sum((x-ma)**2 for x in a)*sum((y-mb)**2 for y in b)) or 1
    return num/den
base=sys.argv[1]; ids=sys.argv[2:]
C={i:curves(f"{base}/anim_{int(i):04d}.bvh") for i in ids}
ref=ids[0]; rr,rl=C[ref]
for i in ids:
    r,l=C[i]; lo=min(r+l)
    # sign: height axis may be negative-up; report the curve as distance from the lowest value
    print(f"{i}: right {' '.join(f'{x-lo:4.0f}' for x in r)}")
    print(f"{' '*len(i)}  left  {' '.join(f'{x-lo:4.0f}' for x in l)}")
    print(f"{' '*len(i)}  corr with {ref}: direct r/l {corr(r,rr):+.2f} {corr(l,rl):+.2f}   mirrored r/l {corr(r,rl):+.2f} {corr(l,rr):+.2f}")
