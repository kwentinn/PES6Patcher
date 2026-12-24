"""Real corners of a running demo, no forcing: the corner cave sends the keeper up on every corner (its score and clock tests
removed from the loaded cave); this script makes him a forward while he is up, gives him runs, and gives him back his
keeper's role when the other team has the ball, the ball comes back into his half, play stops, or 10 s after the kick.
Version 2 (after the user's test match): he waits in front of the goal (11 900, between the six-yard line and the
penalty spot), goes for the point where the ball comes down to head height, and is a keeper again only when his team
loses the ball (the carrier, or the last kicker 0x3BE0999 while nobody has it, is of the other team), or when play
stops on a restart for the other team (ball out last touched by his team) or a long break (state 7).
Version 4: while he is up, his squad record's aggression (+0x19, 7 bits) is raised to 90, the stat that widens the
cone of cpu_first_time_shot_check 0x63F770 (header at goal rather than a header pass); put back when he is a keeper again.
Version 5 (test set-up asked by the user): on a corner every outfield player of both teams but the taker is put on the
halfway line and held there, the two keepers stay; when the action is over (the keeper sent up is a keeper again, or
play stops) they are put back where they were when the corner started.
usage: natural5.py <seconds> [forward role, 40]"""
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
AGG = 90
WAIT, HEAD = 11900.0, -450.0              # where he waits; the ball's height at head height (height grows downwards)
end, t0 = time.time() + float(sys.argv[1]), time.time()
up, log = {}, open(f"natural5-{int(t0)}.csv", "w")
log.write("t,keeper,restart,carrier,last,kx,kz,tx,tz,state,mode,role,bx,bh,bz,why\n")


def team_of(i):
    return u(P(i) + 0x12, "B") if 1 <= i <= 22 else None


def landing(hist, d):
    """Where the ball comes down to head height, from its last positions (x, h, z, time), or None."""
    if len(hist) < 3:
        return None
    (x0, h0, z0, t0_), (x1, h1, z1, t1), (x2, h2, z2, t2) = hist[-3:]
    if t2 - t1 <= 0 or t1 - t0_ <= 0:
        return None
    vx, vz = (x2 - x1) / (t2 - t1), (z2 - z1) / (t2 - t1)
    v1, v2 = (h1 - h0) / (t1 - t0_), (h2 - h1) / (t2 - t1)
    g = (v2 - v1) / ((t2 - t0_) / 2)                            # positive: the ball comes down (height grows downwards)
    if h2 > HEAD or g <= 0:
        return None                                             # on the ground, or no fall measured
    # h2 + v2 t + g t^2 / 2 = HEAD, the later root
    a, b, c = g / 2, v2, h2 - HEAD
    disc = b * b - 4 * a * c
    if disc < 0:
        return None
    t = (-b + math.sqrt(disc)) / (2 * a)
    if not 0 <= t <= 3:
        return None
    return (x2 + vx * t) * d, z2 + vz * t


try:
    hist, hold = [], None
    OUTFIELD = [j for j in range(2, 23) if j != 12]
    while time.time() < end:
        rs, carrier, last = u(0x3BE0AA4, "B"), u(0x3BE09CC, "B"), u(0x3BE0999, "B")
        b = u(0xBCCE94, "I")
        now = time.time()
        bx_, bh, bz = u(b + 0x10, "f"), u(b + 0x14, "f"), u(b + 0x18, "f")
        hist = (hist + [(bx_, bh, bz, now)])[-3:]
        # the test set-up: outfield players away from the corner
        if hold is None and rs == 3:
            hold = {"saved": {}, "taker": None, "kick": None}
            for j in OUTFIELD:
                Q = P(j)
                hold["saved"][j] = [u(Q + a, "f") for a in (0xE0, 0xE8, 0x6C, 0x70)]
            print(f"t={now - t0:6.1f} corner: outfield players taken away", flush=True)
        if hold is not None:
            if rs == 3 and carrier and hold["taker"] is None and carrier not in (1, 12):
                hold["taker"] = carrier
            if rs == 0:
                hold["kick"] = hold["kick"] or now
            over = hold["kick"] and (not up or rs not in (0, 3) or now - hold["kick"] > 15)
            if over:
                for j, (x, z, tx_, tz_) in hold["saved"].items():
                    Q = P(j)
                    for a, v in ((0xE0, x), (0xE8, z), (0x6C, tx_), (0x70, tz_)):
                        w(Q + a, "f", v)
                print(f"t={now - t0:6.1f}   action over: outfield players put back", flush=True)
                hold = None
            else:
                for n, j in enumerate(OUTFIELD):
                    if j == hold["taker"] or (rs == 3 and j == carrier):
                        continue
                    Q = P(j)
                    z = -7600.0 + n * 800.0
                    for a, v in ((0xE0, 0.0), (0xE8, z), (0x6C, 0.0), (0x70, z)):
                        w(Q + a, "f", v)
        for i in (1, 12):
            K = P(i)
            d = u(K + 0x14, "h")
            kx = u(K + 0xE0, "f") * d
            role = u(K + 0x10, "B")
            s = up.get(i)
            if s is None:
                if rs == 3 and role == 0 and kx > 9216:          # the cave has put him in the other box
                    w(K + 0x10, "B", FW)
                    for at in (0xE0, 0x6C):
                        w(K + at, "f", WAIT * d)
                    rec = 0x3BCF5A8 + (u(K + 0x12, "B") * 32 + u(K + 0x11, "B")) * 0x348
                    agg = u(rec + 0x19, "B")
                    w(rec + 0x19, "B", (agg & 0x80) | AGG)
                    up[i] = s = {"t3": now, "kick": None, "team": u(K + 0x12, "B"), "rec": rec, "agg": agg}
                    print(f"   aggression {agg & 0x7F} -> {AGG}", flush=True)
                    print(f"t={now - t0:6.1f} corner: keeper {i} (team {s['team']}) up, made a forward", flush=True)
                continue
            bx = bx_ * d
            why = ""
            if rs == 3:                                          # (again) a corner for his team: wait for the kick
                s["kick"] = None
                if abs(kx - WAIT) > 1500:                        # the game teleports the corner's players 2 s in: back in front of the goal
                    w(K + 0xE0, "f", WAIT * d)
                    w(K + 0xE8, "f", 0.0)
                tx, tz = WAIT + 400 * math.sin((now - s["t3"]) * 2.1), 900 * math.sin((now - s["t3"]) * 1.7)
            else:
                s["kick"] = s["kick"] or now
                mine = s["team"]
                holder = carrier if carrier else (last if now - s["kick"] > 0.4 else 0)
                if rs == 7:
                    why = "long break (goal, half-time)"
                elif rs != 0:
                    if team_of(last) == mine:
                        why = f"stoppage {rs}, ball out off his team"
                elif holder and team_of(holder) is not None and team_of(holder) != mine:
                    why = "the other team has the ball" if carrier else "the other team touched it last"
                land = landing(hist, d)
                if land and land[0] > 9216 and abs(land[1]) < 5161:
                    tx, tz = min(max(land[0], 9800.0), 12900.0), land[1]
                elif bx > 9216 and abs(bz) < 5161:
                    tx, tz = min(max(bx, 9800.0), 12900.0), bz
                else:
                    tx, tz = WAIT, 0.0
            log.write(f"{now - t0:.3f},{i},{rs},{carrier},{last},{kx:.0f},{u(K + 0xE8, 'f'):.0f},{tx:.0f},{tz:.0f},{u(K + 0x16, 'B')},{u(K + 0x1DD, 'B')},{role},{bx:.0f},{bh:.0f},{bz:.0f},{why}\n")
            if why:
                w(K + 0x10, "B", 0)
                w(s["rec"] + 0x19, "B", s["agg"])
                print(f"t={now - t0:6.1f}   keeper {i} keeper again {now - (s['kick'] or now):.1f} s after the kick: {why}", flush=True)
                del up[i]
                continue
            w(K + 0x6C, "f", tx * d)
            w(K + 0x70, "f", tz)
        time.sleep(0.02)
finally:
    for i, s in up.items():
        w(P(i) + 0x10, "B", 0)
        w(s["rec"] + 0x19, "B", s["agg"])
    log.close()
