# Which situation each animation is played in, from pes6r positions logs (columns anim, aframe).
# python research/scripts/anim-situations.py <out.csv> <positions.csv[.gz]> [more logs...]
# An animation "starts" when a player's anim id changes or its frame goes back. For each start: does the player have the ball,
# did he get or lose it within 0.6 s, his state byte (+0x16), the restart state, keeper or not, ball in the air, distance to the ball.
import csv, gzip, math, sys
from collections import Counter, defaultdict

STATES = {1: "course avec ballon", 4: "tir arrêté", 5: "passe/tir", 6: "passe en profondeur", 7: "se replace", 8: "passe haute/centre",
          9: "centre", 15: "pressing", 22: "autour du porteur", 27: "après la frappe", 30: "tête", 34: "tête", 44: "coup de pied arrêté",
          45: "attente 6 m", 46: "sifflet mi-temps", 47: "attente corner", 48: "corner", 253: "résumé mi-temps"}
RESTARTS = {0: "jeu", 1: "temps add.", 2: "coup franc", 3: "arrêt 3", 5: "arrêt 5", 6: "touche", 7: "but/pause"}
AFTER_MS = 600

out = sys.argv[1]
starts = defaultdict(list)  # anim id -> list of dicts

def scan(seq):
    """One player's samples of one log, in order."""
    prev = None; j = 0
    for k, r in enumerate(seq):
        a, fr = int(r["anim"]), int(r["aframe"])
        if prev is not None and (a != prev[0] or fr < prev[1]):
            ms = int(r["ms"]); pid = int(r["id"]); carrier = int(r["carrier"])
            j = max(j, k)
            while j < len(seq) - 1 and int(seq[j]["ms"]) < ms + AFTER_MS: j += 1
            later = seq[j]
            had, has_later = carrier == pid, int(later["carrier"]) == pid
            dist = math.hypot(float(r["px"]) - float(r["bx"]), float(r["pz"]) - float(r["bz"]))
            # the state over the animation: the most common one among the next samples with the same anim
            span = [s for s in seq[k:k + 40] if s["anim"] == r["anim"]]
            state = Counter(int(s["state"]) for s in span).most_common(1)[0][0]
            starts[a].append(dict(pid=pid, had=had, got=not had and has_later, lost=had and not has_later, state=state,
                                  restart=int(r["restart"]), keeper=r["slot"] == "0", air=float(r["by"]) < -300,
                                  dist=dist, speed=int(r["speed"])))
        prev = (a, fr)

for path in sys.argv[2:]:  # one log at a time: 56 matches do not fit in memory as dicts
    rows = defaultdict(list)  # player id -> samples in order
    f = gzip.open(path, "rt", newline="") if path.endswith(".gz") else open(path, newline="")
    for r in csv.DictReader(f):
        if r.get("anim", "-1") in ("-1", "", None): continue
        rows[int(r["id"])].append(r)
    for seq in rows.values(): scan(seq)
    print(path, sum(len(v) for v in starts.values()), "starts so far", flush=True)

def pct(n, d): return round(100 * n / d) if d else 0

def label(s, n):
    """A short guess from the counts; the columns stay for checking it."""
    st, st_n = Counter(x["state"] for x in s).most_common(1)[0]
    rs, rs_n = Counter(x["restart"] for x in s).most_common(1)[0]
    parts = []
    if pct(sum(x["keeper"] for x in s), n) >= 70: parts.append("gardien")
    if rs != 0 and pct(rs_n, n) >= 60: parts.append(RESTARTS.get(rs, "arrêt %d" % rs))
    if pct(st_n, n) >= 50 and st != 7: parts.append(STATES.get(st, "état %d" % st))  # 7 is the ordinary off-ball state
    v = sorted(x["speed"] for x in s)[n // 2]  # +0x1C; in play: median 3100, 90 % under 6200, max about 9900
    parts.append("à l'arrêt" if v < 500 else "lent" if v < 2500 else "course" if v < 5500 else "rapide")
    had = pct(sum(x["had"] for x in s), n)
    if had >= 60: parts.append("avec ballon")
    elif had <= 5 and pct(sum(x["got"] for x in s), n) >= 40: parts.append("reçoit le ballon")
    elif had <= 5: parts.append("sans ballon")
    if pct(sum(x["lost"] for x in s), n) >= 50 and had >= 40: parts.append("le lâche")
    if pct(sum(x["air"] for x in s), n) >= 50: parts.append("ballon en l'air")
    return ", ".join(parts)

with open(out, "w", newline="", encoding="utf-8") as f:
    w = csv.writer(f)
    w.writerow(["id", "starts", "players", "label", "with_ball_pct", "gets_ball_pct", "loses_ball_pct", "keeper_pct", "ball_air_pct",
                "median_dist", "median_speed", "states", "restarts"])
    for a in sorted(starts):
        s = starts[a]; n = len(s)
        med = lambda v: sorted(v)[len(v) // 2]
        top = lambda c, names: " ".join("%s:%d%%" % (names.get(k, k) if names else k, pct(v, n)) for k, v in c.most_common(3))
        w.writerow([a, n, len({x["pid"] for x in s}), label(s, n), pct(sum(x["had"] for x in s), n), pct(sum(x["got"] for x in s), n),
                    pct(sum(x["lost"] for x in s), n), pct(sum(x["keeper"] for x in s), n), pct(sum(x["air"] for x in s), n),
                    round(med([x["dist"] for x in s])), med([x["speed"] for x in s]),
                    top(Counter(x["state"] for x in s), None), top(Counter(x["restart"] for x in s), RESTARTS)])
print("wrote", out, len(starts), "animations,", sum(len(v) for v in starts.values()), "starts")
