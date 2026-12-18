# sheet.py anim.bvh out.png [n frames]: stick figure, front (top row) and side (bottom row) views, right leg red, left blue
import sys,math,zlib,struct
L=open(sys.argv[1]).read().split('\n'); N=int(sys.argv[3]) if len(sys.argv)>3 else 8
nodes=[];stack=[];chs=[]
for l in L:
    s=l.strip().split()
    if not s: continue
    if s[0] in('ROOT','JOINT'): nodes.append({'name':s[1],'parent':stack[-1] if stack else None,'off':(0,0,0),'ch':[]}); cur=len(nodes)-1
    elif s[0]=='End': nodes.append({'name':'end','parent':stack[-1],'off':(0,0,0),'ch':[]}); cur=len(nodes)-1
    elif s[0]=='{': stack.append(cur)
    elif s[0]=='}': stack.pop()
    elif s[0]=='OFFSET': nodes[cur]['off']=tuple(map(float,s[1:4]))
    elif s[0]=='CHANNELS': nodes[cur]['ch']=s[2:]
    elif s[0]=='MOTION': break
i=next(k for k,l in enumerate(L) if l.startswith('Frames:'))
F=[list(map(float,l.split())) for l in L[i+2:] if l.strip()]
def rot(ax,a):
    c,s=math.cos(math.radians(a)),math.sin(math.radians(a))
    return {'X':[[1,0,0],[0,c,-s],[0,s,c]],'Y':[[c,0,s],[0,1,0],[-s,0,c]],'Z':[[c,-s,0],[s,c,0],[0,0,1]]}[ax]
mm=lambda A,B:[[sum(A[r][k]*B[k][c] for k in range(3)) for c in range(3)] for r in range(3)]
mv=lambda A,v:[sum(A[r][k]*v[k] for k in range(3)) for r in range(3)]
def pose(fr):
    P=[None]*len(nodes);R=[None]*len(nodes);c=0
    for j,n in enumerate(nodes):
        Rl=[[1,0,0],[0,1,0],[0,0,1]];pos=list(n['off'])
        for ch in n['ch']:
            v=fr[c];c+=1
            if ch.endswith('position'): pos['XYZ'.index(ch[0])]=v
            else: Rl=mm(Rl,rot(ch[0],v))
        if n['parent'] is None: P[j]=pos;R[j]=Rl
        else:
            p=n['parent'];o=mv(R[p],pos);P[j]=[P[p][k]+o[k] for k in range(3)];R[j]=mm(R[p],Rl)
    return P
W,H=160,200; img=bytearray([235]*(W*N*H*2*3))
def px(x,y,col):
    if 0<=x<W*N and 0<=y<H*2:
        k=(y*W*N+x)*3; img[k:k+3]=bytes(col)
def line(a,b,col):
    n=int(max(abs(b[0]-a[0]),abs(b[1]-a[1])))+1
    for t in range(n+1):
        x=a[0]+(b[0]-a[0])*t/n; y=a[1]+(b[1]-a[1])*t/n
        for dx in(0,1):
            for dy in(0,1): px(int(x)+dx,int(y)+dy,col)
side=lambda n:(200,40,40) if n.endswith('_r') or n=='end_r' else (40,70,200) if n.endswith('_l') else (60,60,60)
names=[n['name'] for n in nodes]
for k in range(N):
    fr=F[int(k*(len(F)-1)/max(N-1,1))]; P=pose(fr)
    rx=P[0][0];rz=P[0][2]
    for row,(ax) in enumerate((0,2)):
        def sc(p): return ((p[ax]-(rx if ax==0 else rz))*0.12+W*k+W/2, H*row+H-15-p[1]*0.12*1.0)
        for j,n in enumerate(nodes):
            if n['parent'] is None: continue
            pn=names[n['parent']]; nm=n['name'] if n['name']!='end' else pn
            line(sc(P[n['parent']]),sc(P[j]),side(nm))
        for x in range(W*k,W*k+W): px(x,H*row+H-14,(0,0,0))
raw=b''.join(b'\0'+bytes(img[y*W*N*3:(y+1)*W*N*3]) for y in range(H*2))
ch=lambda t,d:struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d))
open(sys.argv[2],'wb').write(b'\x89PNG\r\n\x1a\n'+ch(b'IHDR',struct.pack('>IIBBBBB',W*N,H*2,8,2,0,0,0))+ch(b'IDAT',zlib.compress(raw))+ch(b'IEND',b''))
print(len(F),'frames')
