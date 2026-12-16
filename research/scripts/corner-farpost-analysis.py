"""AI corner target shift A/B (#122): where the corner cross lands, per phase of the patch.
Usage: python corner-farpost-analysis.py <log dir>   (pos-N.csv and run.log of night-corner-farpost.sh)
A corner = rows with restart 3 and a player in state 48; the kicker is the id in state 48. Landing = first sample after the
last state-48 sample where the ball comes back near the ground (height > -350 after being above -600) or a player carries it.
Far side z = -sign(kicker z) * ball z (positive = far from the kicker's corner flag). Output per arm: corners, mean far-side z,
mean distance of the landing from the goal line in metres (about 256 units per metre, not checked), mean |z|."""
import csv, re, sys, collections

D = sys.argv[1]
log = open(D + "/run.log", encoding="utf-8", errors="replace").read().splitlines()
phases = collections.defaultdict(list)
for l in log:
    m = re.match(r"m(\d+) phase (\d) (on|off) at (\d+) s", l)
    if m:
        phases[int(m.group(1))].append((int(m.group(4)), m.group(3)))

def state_at(k, t):
    st = "off"
    for s, v in phases[k]:
        if t >= s: st = v
    return st

res = collections.defaultdict(list)
for k in sorted(phases):
    try:
        f = open("%s/pos-%d.csv" % (D, k), newline="")
    except OSError:
        continue
    rows = collections.OrderedDict()
    for r in csv.DictReader(f):
        ms = int(r["ms"])
        d = rows.setdefault(ms, {"c": int(r["carrier"]), "bx": float(r["bx"]), "bz": float(r["bz"]), "by": float(r["by"]), "rs": r["restart"], "k": None})
        if r["state"] == "48" and r["restart"] == "3":
            d["k"] = (r["id"], float(r["pz"]))
    ts = list(rows)
    if not ts:
        continue
    t0 = ts[0]
    i = 0
    while i < len(ts):
        if rows[ts[i]]["k"] is None:
            i += 1; continue
        j = i
        while j + 1 < len(ts) and (rows[ts[j + 1]]["k"] is not None or ts[j + 1] - ts[j] < 1500 and rows[ts[j + 1]]["rs"] == "3"):
            j += 1
        kick = ts[j]; kid, kz = rows[ts[i]]["k"]
        up = False; land = None
        for x in ts[j + 1:j + 200]:
            d = rows[x]
            if d["by"] < -600: up = True
            if (up and d["by"] > -350) or (up and d["c"] != 0):
                land = d; break
        if land is not None:
            sgn = -1.0 if kz > 0 else 1.0
            far = sgn * land["bz"]
            dist = (13433 - abs(land["bx"])) / 256.0
            res[state_at(k, (kick - t0) / 1000.0)].append((far, dist, abs(land["bz"])))
        i = j + 1
for st in ("off", "on"):
    v = res[st]; n = len(v)
    if n:
        print("%-3s corners %3d  far-side z %7.0f  distance to goal line %5.1f m  |z| %6.0f" % (st, n, sum(a for a, _, _ in v) / n, sum(b for _, b, _ in v) / n, sum(c for _, _, c in v) / n))
    else:
        print(st, "no corners")
