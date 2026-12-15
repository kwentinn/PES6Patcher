"""Log every player entering state 20 (fall) or 16 (stagger), with the nearest opponent seen in state 13 (sliding tackle) in the last 1.5 s.
Usage: tackle_log.py seconds out.csv"""
import struct, sys, time, math
from pes6mem import Game
g = Game(); secs = float(sys.argv[1]); out = open(sys.argv[2], "w")
out.write("t,id,pad,state,prev,anim,x,z,runspeed,slider,slider_dist,slider_age,nearest_opp,nearest_dist\n")
prev = {}; slide_seen = {}  # id -> (t, x, z)
t0 = time.perf_counter(); n = 0
def anim(r):
    a = struct.unpack_from("<I", r, 4)[0]
    b = g.read(a + 0x30, 2) if a else None
    return struct.unpack("<H", b)[0] if b else -1
while time.perf_counter() - t0 < secs:
    t = time.perf_counter() - t0
    blk = g.read(0x3BDC980 + 0x240, 22 * 0x240)
    if blk is None: time.sleep(0.05); continue
    pl = {}
    for i in range(22):
        r = blk[i*0x240:(i+1)*0x240]
        x, _, z = struct.unpack_from("<fff", r, 0xE0)
        pl[i+1] = (r[0x16], r[0x47], x, z, struct.unpack_from("<h", r, 0x1C)[0], r)
    for pid, (st, pad, x, z, sp, r) in pl.items():
        if st == 13: slide_seen[pid] = (t, x, z)
        ps = prev.get(pid)
        if ps is not None and st != ps and st in (20, 16):
            opp = range(12, 23) if pid <= 11 else range(1, 12)
            best = ("", "", "")
            for o in opp:
                s = slide_seen.get(o)
                if s and t - s[0] < 1.5:
                    d = math.hypot(s[1]-x, s[2]-z)
                    if best[1] == "" or d < best[1]: best = (o, round(d), round(t - s[0], 2))
            near = min(((math.hypot(pl[o][2]-x, pl[o][3]-z), o) for o in opp))
            out.write(f"{t:.2f},{pid},{pad},{st},{ps},{anim(r)},{x:.0f},{z:.0f},{sp},{best[0]},{best[1]},{best[2]},{near[1]},{near[0]:.0f}\n"); out.flush(); n += 1
        prev[pid] = st
    time.sleep(0.004)
print(n, "events")
