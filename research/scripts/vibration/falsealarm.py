"""#129 false-alarm check: woodwork detector without rumble, run over CPU matches.
Logs every alert ("alert") and every speed drop / turn near a goal that the detector rejects ("near") with the ball trace
(x,h,z,speed every ~10 ms, 0.3 s before and after). Usage: falsealarm.py seconds out_prefix"""
import struct, sys, time, collections
from pes6mem import Game, find_pid
from rumble import woodwork, turn

def main():
    secs = float(sys.argv[1]); pre = sys.argv[2]
    ev = open(pre + "-events.csv", "a"); tr = open(pre + "-traces.csv", "a")
    g = Game(); hist = collections.deque(maxlen=30); pend = []; prev = None; quiet = 0; t0 = time.perf_counter(); n = {"alert": 0, "near": 0}
    while time.perf_counter() - t0 < secs:
        now = time.perf_counter(); b = g.ball(); r = g.read(b + 0x10, 0x4C) if b else None
        if r is None:
            if not find_pid(): print("game closed", flush=True); break
            time.sleep(0.01); continue
        x, h, z = struct.unpack_from("<fff", r, 0); speed = struct.unpack_from("<i", r, 0x40)[0]; d = struct.unpack_from("<H", r, 0x48)[0]
        s = (round(x), round(h), round(z), speed); hist.append(s)
        for p in pend[:]:
            p[1].append(s)
            if len(p[1]) >= p[2] + 30:
                tr.write(f"{p[0]},{';'.join('/'.join(map(str, q)) for q in p[1])}\n"); tr.flush(); pend.remove(p)
        cur = (speed, d)
        if prev and cur != prev and now >= quiet:
            ps, pd = prev
            hit = ps > 3000 and (speed < ps * 0.8 or turn(d, pd) >= 0x1000)
            if hit and 13000 <= abs(x) <= 13700 and abs(z) < 1200:
                kind = "alert" if woodwork(x, h, z) and ps > 6000 else "near"
                n[kind] += 1; quiet = now + 0.5; tag = f"{time.strftime('%H:%M:%S')},{kind},{x:.0f},{h:.0f},{z:.0f},{ps},{speed},{pd:#06x},{d:#06x}"
                ev.write(tag + "\n"); ev.flush(); pend.append([tag, list(hist), len(hist)])
        prev = cur; time.sleep(0.001)
    print("done", n, flush=True)

main()
