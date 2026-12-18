# Cramp report for one match: report.py <dir> <k>  (cramp-k.txt ring, pos-k.csv positions)
import sys,csv,re,statistics as st
D,k=sys.argv[1],sys.argv[2]
w={}
for l in open(f'{D}/cramp-{k}.txt',encoding='utf-8',errors='replace'):
    m=re.match(r'0x([0-9A-F]+):.*i32=\s*(-?\d+)',l)
    if m: w[int(m.group(1),16)]=int(m.group(2))&0xFFFFFFFF
n=w.get(0xBC331C,0); cr=[]
for i in range(min(n,128)):
    t=w.get(0xBC3400+i*8,0); x=w.get(0xBC3404+i*8,0)
    if (x>>24)&2: cr.append((t,(x>>8)&255,x&255))
print(f'match {k}: emptied {w.get(0xBC3314)}, tired+running {w.get(0xBC3318)}, cramps {w.get(0xBC3308)}, subs forced {w.get(0xBC3320)}, no sub left {w.get(0xBC3324)}')
rows=list(csv.DictReader(open(f'{D}/pos-{k}.csv')))
last={}
for r in rows:   # real displacement speed, units per real second, from consecutive samples of the same player id, in play only (players are moved at dead balls)
    key=r['id']; ms=int(r['ms']); x=int(r['px']); z=int(r['pz'])
    p=last.get(key); r['real']=None
    if p and 0<ms-p[0]<=300 and r['restart']=='0': r['real']=((x-p[1])**2+(z-p[2])**2)**0.5*1000/(ms-p[0])
    last[key]=(ms,x,z)
end=int(rows[-1]['match_timer']) if rows else 0
for t,idx,e in cr:
    team,slot=idx>>5,idx&31
    mine=[r for r in rows if int(r['team'])==team and int(r['slot'])==slot]
    after=[r for r in mine if int(r['match_timer'])>t]
    ground=[r for r in after if int(r['state'])==70]
    gone=after[-1]['match_timer'] if after else None
    up=[r for r in after if int(r['state'])!=70 and int(r['state'])!=20 and int(r['match_timer'])>t+200]
    before=[r for r in mine if int(r['match_timer'])<t]
    sp=lambda rs:(round(st.mean(int(r['speed']) for r in rs)) if rs else None, max((int(r['speed']) for r in rs),default=None))
    others=[r for r in rows if int(r['team'])==team and int(r['slot'])!=slot and int(r['match_timer'])>t and int(r['state']) in (2,7,19,25)]
    print(f'  cramp timer {t} team {team} slot {slot} energy {e}%: ground samples {len(ground)} ({len(ground)/10:.1f} s real), '
          f'last seen on pitch at timer {gone} (match end {end}), speed before mean/max {sp(before)}, after getting up {sp(up)}, team mates running after {sp(others)}')
    rl=lambda rs:(lambda v:(round(st.mean(v)),round(sorted(v)[int(len(v)*0.95)]) ) if v else None)([r['real'] for r in rs if r['real'] is not None])
    print(f'     real moved speed (units/s real, mean / 95th pct): him after getting up {rl(up)}, team mates running {rl(others)}')
