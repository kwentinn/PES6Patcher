# Summaries for #116, #48, #77, #79 from allrun.py jsons.  Usage: aggregate.py <dir> [<dir2>...]  (prints text)
import sys,os,json,glob,collections,statistics as st
R=[]
for d in sys.argv[1:]:
    for f in glob.glob(os.path.join(d,'*.json')):
        r=json.load(open(f))
        if 'passes' in r and r['passes']: R.append(r)
def arm(r):  # research patch on? '' or 'A' = none
    ps=set(r['passes']['patches']); return 'none' if ps<= {'','A'} else 'patch'
def speedok(r): return r['speed'] in (1.0,2.0)
R=[r for r in R if speedok(r)]
play=sum(r['passes']['play'] for r in R)
print(f"logs {len(R)}, play {play/60:.0f} game min (speed x1 or x2 only)")
# ---- #116
off=[dict(o,file=r['file']) for r in R for o in r['off'] if abs(o['x'])<=100 and not set(o['states'])&{253,255}]   # parked players and frozen screens out
print(f"\n#116 off the pitch (> 2 m, > 3 s, ball in play, keepers out): {len(off)} = {len(off)/play*600:.2f} per 10 min")
for o in sorted(off,key=lambda o:-o['dur'])[:40]:
    print(f"  {o['file'][-45:]:45s} t={o['t']:7.1f} {o['who']:12s} dur {o['dur']:5.1f}s out {o['maxout']:4.1f}m at ({o['x']:6.1f},{o['z']:6.1f}) target ({o['tx']:6.1f},{o['tz']:6.1f}) mode {o['mode']:#x} modes {[hex(m) for m in o['modes']]} state {o['state']} states {o['states']} since restart {o['since_restart']:.1f} carrier {o['carrier']} patch {o['patch']!r}")
# ---- #48
for lab,RR in (('all',R),('no research patch',[r for r in R if arm(r)=='none']),('night demos 2026-12-18',[r for r in R if 'matches/pos-' in r['file'].replace(chr(92),'/') and '2026-12-18-night' in r['file']])):
    pl=sum(r['passes']['play'] for r in RR); po=[sum(r['passes']['poss'][t] for r in RR) for t in (0,1)]
    kept=[sum(r['passes']['kept'][t] for r in RR) for t in (0,1)]; lost=[sum(r['passes']['lost'][t] for r in RR) for t in (0,1)]
    print(f"\n#48 ({lab}): {len(RR)} logs, play {pl/60:.0f} min, possession {sum(po)/60:.0f} min")
    print(f"  releases per minute of possession (compare's metric): {(sum(kept)+sum(lost))/(sum(po)/60):.1f}; completed (team-mate next) {sum(kept)/(sum(po)/60):.1f}; completion {100*sum(kept)/max(1,sum(kept)+sum(lost)):.0f} %")
    print(f"  per minute of play, both teams: completed passes {sum(kept)/(pl/60):.1f}, per team {sum(kept)/(pl/60)/2:.1f}")
    ps=[p for r in RR for p in r['passes']['passes'] if p['inplay'] and p['foot']]
    print(f"  clean passes (ball in play, left the foot > 5 m/s): {len(ps)} = {len(ps)/(pl/60)/2:.1f} per team per minute of play")
    for th,name in ((0,'own third'),(1,'middle third'),(2,'final third')):
        q=[p for p in ps if p['third']==th]; print(f"   {name}: {len(q)} ({100*len(q)/max(1,len(ps)):.0f} %), median {st.median([p['dist'] for p in q]) if q else 0:.1f} m")
    bins=[(0,10),(10,20),(20,30),(30,200)]
    print("   distance: "+", ".join(f"{a}-{b if b<200 else ''} m {100*sum(a<=p['dist']<b for p in ps)/max(1,len(ps)):.0f} %" for a,b in bins))
    print(f"   median length {st.median([p['dist'] for p in ps]):.1f} m, gaining > 5 m {100*sum(p['gain']>5 for p in ps)/len(ps):.0f} %, in the air (> 1 m) {100*sum(p['hmax']>1 for p in ps)/len(ps):.0f} %")
    held=[h for r in RR for t,h in r['passes']['held']]
    print(f"   median time on the ball before a completed pass {st.median(held):.2f} s")
# ---- #77
ks=[k for r in R for k in r['lofts']]
print("\n#77 kicks by state: n, peak height median, share < 0.5 m")
for s in (4,5,6,8,9):
    q=sorted(k['peak'] for k in ks if k['state']==s)
    if q: print(f"  state {s}: {len(q)}, median {q[len(q)//2]:.2f} m, < 0.5 m {sum(x<0.5 for x in q)} ({100*sum(x<0.5 for x in q)/len(q):.0f} %), p10 {q[len(q)//10]:.2f}, p90 {q[len(q)*9//10]:.2f}")
# ---- #79
sh=[dict(s,file=r['file']) for r in R for s in r['shots']]
def kind(s):
    p=s['prev']
    if not p: return 'no pass'
    low=p['peak']<0.5; wide=abs(p['z'])>12
    first=s['held']<0.4
    return f"{'low' if low else 'high'} {'wide' if wide else 'central'} {'first-time' if first else 'controlled'}"
print(f"\n#79 shots: {len(sh)}")
g=collections.defaultdict(list)
for s in sh: g[kind(s)].append(s)
for k,v in sorted(g.items()):
    hl=[s['hline'] for s in v if s['hline'] is not None]
    over=sum(h>2.44 for h in hl)
    print(f"  {k:30s} n {len(v):4d}, reach line {len(hl)}, over the bar {over} ({100*over/max(1,len(hl)):.0f} % of those), peak median {st.median([s['peak'] for s in v]):.2f} m, goals {sum(s['goal'] for s in v)}, anims {collections.Counter(s['anim'] for s in v).most_common(4)}")

print("\n#79 by animation (shots that reach the goal line): n, over the bar, ball height at contact median")
line=[s for s in sh if s['hline'] is not None]
for a,n in collections.Counter(s['anim'] for s in line).most_common(14):
    q=[s for s in line if s['anim']==a]; o=sum(s['hline']>2.44 for s in q)
    print(f"  anim {a}: {n}, over {o} ({100*o/n:.0f} %), h0 {st.median([s.get('h0',0) for s in q]):.2f} m, h(+3) {st.median([s.get('h1',0) for s in q]):.2f} m, low pass before {sum(1 for s in q if s['prev'] and s['prev']['peak']<0.5)}")
