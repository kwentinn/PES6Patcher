"""Keeper hold-or-deflect A/B (#124): catches and deflections per phase of the patch.
Usage: python keeper-parry-analysis.py <log dir>   (pos-N.csv and run.log of night-keeper-parry.sh)
A contact = the ball within 800 units of a keeper (ids 1 and 12) while the ball speed is over 6000; the next 1.5 s say if the keeper
holds it (carrier = keeper) or not. Contacts closer than 2 s are one. Output: per patch arm, contacts, held, share held, mean speed."""
import csv, re, sys, collections

D = sys.argv[1]
log = open(D + "/run.log", encoding="utf-8", errors="replace").read().splitlines()
phases = collections.defaultdict(list)      # match -> [(start s, state)]
patch_of = {}
cur = None
for l in log:
    m = re.match(r"== match (\d+): .* patch (\S+)", l)
    if m:
        cur = int(m.group(1)); patch_of[cur] = m.group(2)
    m = re.match(r"m(\d+) phase (\d) (on|off) at (\d+) s", l)
    if m:
        phases[int(m.group(1))].append((int(m.group(4)), m.group(3)))

def state_at(k, t):
    st = "off"
    for s, v in phases[k]:
        if t >= s: st = v
    return st

res = collections.defaultdict(list)          # (patch, state) -> [(speed, held)]
for k in sorted(phases):
    try:
        f = open("%s/pos-%d.csv" % (D, k), newline="")
    except OSError:
        continue
    rows = {}
    for r in csv.DictReader(f):
        ms = int(r["ms"])
        if ms not in rows:
            rows[ms] = {"c": int(r["carrier"]), "bx": float(r["bx"]), "bz": float(r["bz"]), "sp": float(r["bspeed"]), "k": {}}
        if r["id"] in ("1", "12"):
            rows[ms]["k"][int(r["id"])] = (float(r["px"]), float(r["pz"]))
    ts = sorted(rows)
    if not ts:
        continue
    t0 = ts[0]
    last = -10**9
    for i, ms in enumerate(ts):
        d = rows[ms]
        if d["sp"] < 6000 or ms - last < 2000:
            continue
        for kid, (px, pz) in d["k"].items():
            if (d["bx"] - px) ** 2 + (d["bz"] - pz) ** 2 < 800 ** 2:
                held = any(rows[x]["c"] == kid for x in ts[i:i + 30] if x - ms < 1500)
                res[(patch_of[k], state_at(k, (ms - t0) / 1000.0))].append((d["sp"], held))
                last = ms
                break

for (patch, st), v in sorted(res.items()):
    n = len(v); h = sum(1 for _, x in v if x)
    print("%-16s %-3s contacts %3d held %3d (%.0f%%) mean speed %.0f" % (patch, st, n, h, 100.0 * h / max(n, 1), sum(s for s, _ in v) / max(n, 1)))
for patch in sorted({p for p, _ in res}):
    for lo, hi in ((6000, 12000), (12000, 18000), (18000, 25000), (25000, 10**9)):
        out = []
        for st in ("off", "on"):
            v = [x for s, x in res[(patch, st)] if lo <= s < hi]
            out.append("%s %d/%d" % (st, sum(v), len(v)))
        print("  %s speed %6d-%-9d held/contacts: %s" % (patch, lo, hi, "   ".join(out)))
