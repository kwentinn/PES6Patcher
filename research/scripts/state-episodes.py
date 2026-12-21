# Episodes of given player states in positions CSVs: duration, restart state, ball speed, who. Usage: state-episodes.py <logs dir> <state,state...>
import csv,sys,glob,os,collections,statistics as S
root=sys.argv[1]; want={int(x) for x in sys.argv[2].split(',')}
res={s:[] for s in want}
for f in sorted(glob.glob(os.path.join(root,'**','pos*.csv'),recursive=True)):
    try:
        with open(f,newline='',encoding='utf-8',errors='replace') as fh:
            r=csv.reader(fh);h=next(r)
            if not {'ms','id','state','restart','carrier','role','mode'}<=set(h): continue
            ix={k:h.index(k) for k in ('ms','id','state','restart','carrier','role','mode','px','pz','bx','bz')}
            cur={}
            for row in r:
                try: s=int(row[ix['state']]);i=int(row[ix['id']]);ms=int(row[ix['ms']])
                except: continue
                if i<1 or i>22: continue
                if s in want:
                    k=(s,i)
                    if k not in cur: cur[k]=[ms,ms,row[ix['restart']],row[ix['carrier']],row[ix['role']],row[ix['mode']],row[ix['px']],row[ix['pz']],row[ix['bx']],row[ix['bz']],f]
                    else: cur[k][1]=ms
                else:
                    for k in [k for k in cur if k[1]==i]:
                        a=cur.pop(k); res[k[0]].append(a)
            for k,a in cur.items(): res[k[0]].append(a)
    except Exception as e: pass
for s in sorted(want):
    e=res[s]; print('state',s,'episodes',len(e))
    if not e: continue
    d=[a[1]-a[0] for a in e]
    print(' duration ms: median',int(S.median(d)),'mean',int(S.mean(d)),'max',max(d))
    print(' restart at start:',collections.Counter(a[2] for a in e).most_common(6))
    print(' carrier==me:',sum(1 for a in e if a[3]==str(0)),'role:',collections.Counter(a[4] for a in e).most_common(4),'mode:',collections.Counter(a[5] for a in e).most_common(4))
    near=sum(1 for a in e if abs(int(a[8])-int(a[6]))<2000 and abs(int(a[9])-int(a[7]))<2000)
    print(' ball within 8 m of the player at start:',near)
    print(' per file:',collections.Counter(os.path.basename(os.path.dirname(a[10])) for a in e).most_common(4))
