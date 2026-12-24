"""Real corners of a running demo, no forcing: the corner cave sends the keeper up on every corner (its score and clock tests
removed from the loaded cave); this script makes him a forward while he is up, gives him runs, and gives him back his
keeper's role when the other team has the ball, the ball comes back into his half, play stops, or 10 s after the kick.
usage: natural.py <seconds> [forward role, 40]"""
import ctypes, math, struct, subprocess, sys, time

k = ctypes.WinDLL("kernel32", use_last_error=True)
k.OpenProcess.restype = ctypes.c_void_p
for fn in (k.ReadProcessMemory, k.WriteProcessMemory):
    fn.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.c_void_p]
out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq PES6.exe", "/FO", "CSV", "/NH"]).decode("mbcs")
h = k.OpenProcess(0x38, False, int(out.split('","')[1]))


def read(a, n):
    b = ctypes.create_string_buffer(n)
    if not k.ReadProcessMemory(h, a, b, n, None):
        raise OSError(ctypes.get_last_error())
    return b.raw


def u(a, f):
    return struct.unpack("<" + f, read(a, struct.calcsize(f)))[0]


def w(a, f, *v):
    data = struct.pack("<" + f, *v)
    if not k.WriteProcessMemory(h, a, data, len(data), None):
        raise OSError(ctypes.get_last_error())


P = lambda i: 0x3BDC980 + 0x240 * i
FW = int(sys.argv[2]) if len(sys.argv) > 2 else 40
end, t0 = time.time() + float(sys.argv[1]), time.time()
up = {}                                   # keeper id -> {"t3", "kick", "rows"}
try:
    while time.time() < end:
        rs, carrier = u(0x3BE0AA4, "B"), u(0x3BE09CC, "B")
        b = u(0xBCCE94, "I")
        now = time.time()
        for i in (1, 12):
            K = P(i)
            d = u(K + 0x14, "h")
            kx = u(K + 0xE0, "f") * d
            role = u(K + 0x10, "B")
            s = up.get(i)
            if s is None:
                if rs == 3 and role == 0 and kx > 9216:          # the cave has put him in the other box
                    w(K + 0x10, "B", FW)
                    up[i] = s = {"t3": now, "kick": None, "team": u(K + 0x12, "B"), "box": 0, "n": 0}
                    print(f"t={now - t0:6.1f} corner: keeper {i} (team {s['team']}) up, made a forward", flush=True)
                continue
            bx = u(b + 0x10, "f") * d
            if rs == 3 and not s["kick"]:
                if abs(kx - 10300) > 2500:                       # the game sent him away: back to the spot
                    w(K + 0xE0, "f", 10300.0 * d)
                    w(K + 0xE8, "f", 0.0)
                tx, tz = 10400 + 700 * math.sin((now - s["t3"]) * 2.5), 1100 * math.sin((now - s["t3"]) * 1.7)
            else:
                s["kick"] = s["kick"] or now
                why = ""
                if rs not in (0, 3):
                    why = f"stoppage {rs}"
                elif carrier and u(P(carrier) + 0x12, "B") != s["team"]:
                    why = "the other team has the ball"
                elif bx < 0:
                    why = "ball in his half"
                elif now - s["kick"] > 10:
                    why = "10 s"
                if why:
                    w(K + 0x10, "B", 0)
                    print(f"t={now - t0:6.1f}   keeper {i} keeper again after {now - s['kick']:.1f} s: {why}; in the box after the kick {s['box']}/{s['n']} samples", flush=True)
                    del up[i]
                    continue
                s["n"] += 1
                s["box"] += kx > 9216 and abs(u(K + 0xE8, "f")) < 5161
                bz = u(b + 0x18, "f")
                if bx > 7000:                                    # the ball is up there: go for it, inside the box
                    tx, tz = min(max(bx, 9500.0), 12500.0), min(max(bz, -3500.0), 3500.0)
                else:
                    tx, tz = 10400.0, 0.0
            w(K + 0x6C, "f", tx * d)
            w(K + 0x70, "f", tz)
        time.sleep(0.02)
finally:
    for i in up:
        w(P(i) + 0x10, "B", 0)
