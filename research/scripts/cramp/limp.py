import glob,os,re,csv,math,sys
D=sys.argv[1]
sit={}
for r in csv.DictReader(open(os.path.join(D,'situations.csv'),encoding='utf-8')): sit[int(r['id'])]=r
rows=[]
for f in glob.glob(os.path.join(D,'anim_*.bvh')):
    aid=int(re.search(r'anim_(\d+)',f).group(1))
    L=open(f).read().split('\n')
    joints=[];ch=[]
    for l in L:
        s=l.strip()
        if s.startswith(('ROOT','JOINT')): joints.append(s.split()[1])
        elif s.startswith('CHANNELS'): ch.append((joints[-1],s.split()[2:]))
    i=next(k for k,l in enumerate(L) if l.startswith('Frames:'))
    data=[list(map(float,l.split())) for l in L[i+2:] if l.strip()]
    if len(data)<8: continue
    col={};c=0
    for j,cs in ch:
        for n in cs: col[(j,n)]=c; c+=1
    def rng(j):
        return max(max(r[col[(j,a)]] for r in data)-min(r[col[(j,a)]] for r in data) for a in ('Zrotation','Xrotation','Yrotation'))
    kr,kl,hr,hl=rng('knee_r'),rng('knee_l'),rng('hip_r'),rng('hip_l')
    dx=data[-1][0]-data[0][0]; dz=data[-1][2]-data[0][2]
    dist=math.hypot(dx,dz); n=len(data)
    sp=dist/(n/30)  # units per second (bvh at 30 fps)
    ka=min(kr,kl)/max(kr,kl,1e-6); ha=min(hr,hl)/max(hr,hl,1e-6)
    s=sit.get(aid,{})
    rows.append((aid,n,round(sp),round(kr),round(kl),round(ka,2),round(ha,2),s.get('starts','-'),s.get('label','-'),s.get('states','-')))
w=csv.writer(open('limp.csv','w',newline='',encoding='utf-8'))
w.writerow(['id','frames','speed','knee_r','knee_l','knee_sym','hip_sym','starts','label','states']); w.writerows(sorted(rows))
c=[r for r in rows if r[2]>150 and r[2]<2500 and r[5]<0.55 and max(r[3],r[4])>25 and r[1]>=20]
print(len(rows),'animations;',len(c),'moving with one knee much stiffer')
for r in sorted(c,key=lambda r:r[5])[:40]: print(r)
