# #131: per match and per arm (breath off = odd matches, on = even): play time, events per minute, speed bands, gauge, goals, energy
import csv, glob, json, collections, os, sys
D = sys.argv[1] if len(sys.argv) > 1 else '.'
ev = json.load(open(os.path.join(D, 'ev.json')))
arm = lambda k: 'on' if k % 2 == 0 else 'off'
tot = collections.defaultdict(collections.Counter)
for f in sorted(glob.glob(os.path.join(D, 'pos-*.csv')), key=lambda x: int(x.split('-')[-1][:-4])):
    k = int(f.split('-')[-1][:-4]); a = arm(k)
    byt = collections.defaultdict(list); last = None
    for r in csv.DictReader(open(f)): byt[int(r['ms'])].append(r); last = r
    ts = sorted(byt); c = collections.Counter()
    for t0, t1 in zip(ts, ts[1:]):
        dt = (t1 - t0) / 1000
        if dt <= 0 or dt > 0.3 or byt[t0][0]['restart'] != '0': continue
        c['play'] += dt
        for r in byt[t0]:
            if r['slot'] == '0': continue
            sp = int(r['speed']); g = int(r['sprint'])
            c['pl'] += dt; c['sprint'] += dt * (sp > 7342); c['low'] += dt * (g < 12000); c['empty'] += dt * (g < 2000)
    goals = int(last['home_goals']) + int(last['away_goals'])
    en = [int(r['energy']) for r in byt[ts[-1]] if r['slot'] != '0']
    print(f"match {k} {a:3}: play {c['play']:5.0f} s, sprint {100*c['sprint']/c['pl']:4.1f} %, gauge<20% {100*c['low']/c['pl']:4.1f} %, <3% {100*c['empty']/c['pl']:4.1f} %, goals {goals}")
    for key in ('play', 'pl', 'sprint', 'low'): tot[a][key] += c[key]
    tot[a]['goals'] += goals
for e in ('shot', 'loss', 'over', 'touch'):
    for x in ev[e]:
        pass
# events carry no match number: count by the positions' patch column (A = off, B = on)
lab = {'A': 'off', 'B': 'on'}
for e in ('shot', 'loss', 'over', 'touch'):
    cnt = collections.Counter(lab.get(x['patch'], x['patch']) for x in ev[e])
    print(e, {a: f"{cnt[a]} ({60*cnt[a]/tot[a]['play']:.2f}/min)" for a in ('off', 'on')})
for a in ('off', 'on'):
    t = tot[a]; print(a, f"play {t['play']:.0f} s, sprint {100*t['sprint']/t['pl']:.1f} %, gauge<20% {100*t['low']/t['pl']:.1f} %, goals {t['goals']}")
