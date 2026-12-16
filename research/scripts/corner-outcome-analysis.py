"""What happens after a corner, per phase of a patch (#122). Usage: python corner-outcome-analysis.py <log dir>
(pos-N.csv and run.log of night-corner-*.sh). A corner = rows with restart 3 and a player in state 48 (kicker); window = 10 s after
the last state-48 sample. Per arm (on/off): corners; the taker's team touches the ball first after the kick (carrier != 0);
the opposing team touches it first; goal by the taker's team in the window; ball in the goal mouth (|x| > 13100, |z| < 1100)
in the window (a shot on target or a goal). Teams: ids 1-11 team 0, 12-22 team 1."""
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

res = collections.defaultdict(lambda: collections.Counter())
for k in sorted(phases):
    try:
        f = open("%s/pos-%d.csv" % (D, k), newline="")
    except OSError:
        continue
    rows = collections.OrderedDict()
    for r in csv.DictReader(f):
        ms = int(r["ms"])
        d = rows.setdefault(ms, {"c": int(r["carrier"]), "bx": float(r["bx"]), "bz": float(r["bz"]), "rs": r["restart"], "k": None,
                                 "g": (int(r["home_goals"]), int(r["away_goals"]))})
        if r["state"] == "48" and r["restart"] == "3":
            d["k"] = int(r["id"])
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
        kick = ts[j]; att = 0 if rows[ts[i]]["k"] <= 11 else 1
        c = res[state_at(k, (kick - t0) / 1000.0)]
        c["corners"] += 1
        first = None; mouth = False
        for x in ts[j + 1:]:
            if x - kick > 10000: break
            d = rows[x]
            if first is None and d["c"] != 0:
                first = 0 if d["c"] <= 11 else 1
            if abs(d["bx"]) > 13100 and abs(d["bz"]) < 1100: mouth = True
        end = rows[[x for x in ts[j:] if x - kick <= 10000][-1]]["g"]
        start = rows[kick]["g"]
        scored = (end[att] - start[att]) > 0
        if first == att: c["att_first"] += 1
        elif first is not None: c["def_first"] += 1
        if mouth: c["mouth"] += 1
        if scored: c["goal"] += 1
        i = j + 1
for st in ("off", "on"):
    c = res[st]; n = c["corners"]
    if n:
        print("%-3s corners %3d  attackers first %3d (%.0f%%)  defenders first %3d  ball in goal mouth %3d (%.0f%%)  goals %2d" % (
            st, n, c["att_first"], 100.0 * c["att_first"] / n, c["def_first"], c["mouth"], 100.0 * c["mouth"] / n, c["goal"]))
    else:
        print(st, "no corners")
