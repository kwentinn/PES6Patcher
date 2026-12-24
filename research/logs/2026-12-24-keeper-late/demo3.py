"""Forces corners in the running demo and says where the attacking keeper stands.
usage: corner.py <label> <start minute 0|45|105> <game minutes left> [count]
Team 0 is put 0-1 behind and attacks each corner. The period start and the frames left are written for the time of
the corner, then put back (the clock of the demo goes on from where it was, less the corner's time)."""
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


KEEPER = [0x3BDC980 + 0x240, 0x3BDC980 + 0x240 * 12]
SWAP = int(sys.argv[6])
PES6R = "C:/dev/PES6Patcher/research/Pes6Research/bin/pes6r.exe"
label, start, left, count = sys.argv[1], int(sys.argv[2]), float(sys.argv[3]), int(sys.argv[4]) if len(sys.argv) > 4 else 3
done = tries = 0
while done < count and tries < count * 6:
    # wait for open play, ball with nobody
    end = time.time() + 90
    while time.time() < end and not (u(0x3BE0AA4, "B") == 0 and u(0x3BE09CC, "B") == 0):
        time.sleep(0.02)
    tries += 1
    d0 = u(KEEPER[0] + 0x14, "h")
    old = (u(0x3BE1480, "B"), u(0x3BE148C, "B"), u(0x3BE098C, "I"))
    step, mult = u(0x3BE12A4, "B"), u(0x3BE147C, "f")
    wanted = int(left * 60 * step / mult)
    mine = u(KEEPER[0] + 0x12, "B")          # the attackers are block 0; the score is by team byte
    goals = [0, 0]
    goals[mine if len(sys.argv) > 5 and sys.argv[5] == "lead" else 1 - mine] = 1
    w(0x3A873A0, "hh", *goals)
    w(0x3BE1480, "B", start)
    w(0x3BE098C, "I", wanted)
    w(KEEPER[0] + 0xE0, "f", -12000.0 * d0)      # the keeper back in his goal, whatever the last corner did
    w(KEEPER[0] + 0x6C, "f", -12000.0 * d0)
    time.sleep(0.5)
    # team 0 attacks: the ball goes behind team 1's goal line (the side team 0 attacks), last touched by team 1
    ball = u(0xBCCE94, "I")
    x, z = 14200.0 * d0, 8900.0 if done % 2 == 0 else -8900.0
    block = bytearray(read(ball + 0x10, 0x20))
    struct.pack_into("<fff", block, 0, x, -23.0, z)
    struct.pack_into("<fff", block, 0x10, x, -23.0, z)
    k.WriteProcessMemory(h, ball + 0x10, bytes(block), len(block), None)
    w(ball + 0x50, "fff", 0.0, 0.0, 0.0)
    w(0x3BE0999, "B", (15, 14)[tries % 2])
    for a in (0x3BE09D7, 0x3BE09E4):
        if u(a, "B") == 255:
            w(a, "B", 5 if a == 0x3BE09D7 else 16)
    seen, xs, end = False, [], time.time() + 25
    K = KEEPER[0]
    role = u(K + 0x10, "B")
    assert role == 0, role
    rows, t3, kick, back, why, shots = [], None, None, None, "", {"a", "b"}
    try:
        while time.time() < end:
            rs = u(0x3BE0AA4, "B")
            seen = seen or rs == 3
            if rs == 0 or rs == 6:
                for a, v in ((0x3BE09D7, 5), (0x3BE09E4, 16)):
                    if u(a, "B") == 255:
                        w(a, "B", v)
            if not seen:
                if rs != 0 and time.time() > end - 22:
                    break
                time.sleep(0.02)
                continue
            now = time.time()
            t3 = t3 or now
            if rs != 3:
                kick = kick or now
            b = u(0xBCCE94, "I")
            bx = u(b + 0x10, "f") * d0
            carrier = u(0x3BE09CC, "B")
            kx = u(K + 0xE0, "f") * d0
            if SWAP and back is None:
                if rs == 3 and not kick:
                    if u(K + 0x10, "B") == role and kx > 9216:
                        w(K + 0x10, "B", SWAP)
                    if u(K + 0x10, "B") == SWAP and abs(kx - 10300) > 2500:     # sent far away: back to the spot
                        w(K + 0xE0, "f", 10300.0 * d0)
                        w(K + 0xE8, "f", 0.0)
                if u(K + 0x10, "B") == SWAP:
                    # his run: the target is written, the game walks him there as it does his team-mates
                    bz = u(b + 0x18, "f")
                    if kick and bx > 7000:                                         # the ball is up there: go for it, inside the box
                        tx, tz = min(max(bx, 9500.0), 12500.0), min(max(bz, -3500.0), 3500.0)
                    else:                                                          # before the kick: lose his marker
                        tx, tz = 10400 + 700 * math.sin((now - t3) * 2.5), 1100 * math.sin((now - t3) * 1.7)
                    w(K + 0x6C, "f", tx * d0)
                    w(K + 0x70, "f", tz)
                elif kick:
                    if rs != 0:
                        why = "stoppage %d" % rs
                    elif carrier and u(0x3BDC980 + 0x240 * carrier + 0x12, "B") != mine:
                        why = "opponent has it"
                    elif bx < 0:
                        why = "ball in our half"
                    elif now - kick > 10:
                        why = "10 s"
                    if why:
                        w(K + 0x10, "B", role)
                        back = now
            rows.append((round(now - t3, 3), rs, round(kx), round(u(K + 0xE8, "f")), u(K + 0x16, "B"), u(K + 0x10, "B"), u(K + 0x1DD, "B"), u(K + 0x1DE, "B"),
                         round(bx), round(u(b + 0x14, "f")), carrier))
            if rs == 3:
                xs.append(rows[-1][2])
                if now - t3 > 4.5 and "a" not in shots:
                    shots.add("a")
                    subprocess.Popen([PES6R, "capture", "-Out", f"{label}-{done}-before.png"], stdout=subprocess.DEVNULL)
            if kick:
                if now - kick > 1.2 and "b" not in shots:
                    shots.add("b")
                    subprocess.Popen([PES6R, "capture", "-Out", f"{label}-{done}-after.png"], stdout=subprocess.DEVNULL)
                if now - kick > 14:
                    break
            time.sleep(0.02)
    finally:
        if SWAP:
            w(K + 0x10, "B", role)
    if seen:
        with open(f"swap-{label}-{int(time.time())}.csv", "w") as f:
            f.write("t,restart,kx,kz,state,role,mode,sub,ballx,ballh,carrier\n" + "".join(",".join(map(str, r)) + "\n" for r in rows))
        if kick:
            after = [r for r in rows if r[1] != 3]
            print(f"  restored after {back - kick if back else 0:.1f} s: {why}; in the box after the kick "
                  f"{sum(r[2] > 9216 and abs(r[3]) < 5161 for r in after)}/{len(after)}", flush=True)
    frames_now = u(0x3BE098C, "I")
    w(0x3BE1480, "B", old[0])
    w(0x3BE098C, "I", max(1, old[2] - max(0, wanted - frames_now)))
    if seen and len(xs) > 10:
        done += 1
        print(f"{label}: start {start}, {left} min left, corner {done}: keeper median {sorted(xs)[len(xs) // 2]:.0f}, in the other box (over 8000) {sum(x > 8000 for x in xs)}/{len(xs)} samples, max {max(xs):.0f}", flush=True)
    else:
        print(f"{label}: no corner (state {u(0x3BE0AA4, 'B')}), last touch {u(0x3BE0999, 'B')}, ball x {u(u(0xBCCE94, 'I') + 0x10, 'f'):.0f}, score {u(0x3A873A0, 'h')}-{u(0x3A873A2, 'h')}", flush=True)
    time.sleep(3)
