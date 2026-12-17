# #131: gauge change per second by speed band (sprint > 7342, fast run > 3447, jog > 2560, walk/stand), game time at x2
import sys; sys.path.insert(0, '.'); from gauge import load
for tag in sys.argv[1:]:
    pl, rows = load(tag)
    bands = {'sprint': (7342, 99999), 'fast': (3447, 7342), 'run': (2560, 3447), 'slow': (-1, 2560)}
    acc = {b: [0, 0] for b in bands}; share = {b: 0 for b in bands}
    for k in range(len(rows) - 1):
        dt = (rows[k+1][0] - rows[k][0]) / 1000
        if dt <= 0 or dt > 0.2 or rows[k][1] != 0: continue
        for i in range(22):
            if i in (0, 11): continue
            sp = rows[k][2][i][2]; dg = rows[k+1][2][i][1] - rows[k][2][i][1]
            for b, (lo, hi) in bands.items():
                if lo < sp <= hi:
                    share[b] += dt
                    if 0 < rows[k][2][i][1] < 60000: acc[b][0] += dg; acc[b][1] += dt
    tot = sum(share.values())
    for b in bands:
        print(f"{tag} {b:6}: {100*share[b]/tot:5.1f} % of outfield time, gauge {acc[b][0]/acc[b][1] if acc[b][1] else 0:8.0f} /s (wall clock, x2)")
