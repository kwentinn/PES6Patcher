"""Forces corners in the running demo and says where the attacking keeper stands.
usage: corner.py <label> <start minute 0|45|105> <game minutes left> [count]
Team 0 is put 0-1 behind and attacks each corner. The period start and the frames left are written for the time of
the corner, then put back (the clock of the demo goes on from where it was, less the corner's time)."""
import ctypes, struct, subprocess, sys, time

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
    w(0x3BE148C, "B", 0 if start == 0 else 1)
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
    w(0x3BE0999, "B", (15, 4, 14, 3)[tries % 4])
    seen, xs, end = False, [], time.time() + 25
    rows, t3, after = [], None, None
    while time.time() < end:
        rs = u(0x3BE0AA4, "B")
        if rs == 3:
            seen = True
        if seen:
            now = time.time()
            t3 = t3 or now
            b = u(0xBCCE94, "I")
            rows.append((round(now - t3, 3), rs, round(u(KEEPER[0] + 0xE0, "f") * d0), round(u(KEEPER[0] + 0xE8, "f")), u(KEEPER[0] + 0x16, "B"),
                         round(u(b + 0x10, "f") * d0), round(u(b + 0x14, "f")), round(u(b + 0x18, "f")), u(0x3BE098C, "I")))
            if rs == 3:
                xs.append(rows[-1][2])
            else:
                after = after or now
                if now - after > 6:
                    break
        elif rs != 0 and time.time() > end - 22:
            break
        time.sleep(0.02)
    if seen:
        with open(f"track-{int(time.time())}.csv", "w") as f:
            f.write("t,restart,kx,kz,kstate,ballx,ballh,ballz,left\n" + "".join(",".join(map(str, r)) + "\n" for r in rows))
    frames_now = u(0x3BE098C, "I")
    w(0x3BE1480, "B", old[0])
    w(0x3BE148C, "B", old[1])
    w(0x3BE098C, "I", max(1, old[2] - max(0, wanted - frames_now)))
    if seen and len(xs) > 10:
        done += 1
        print(f"{label}: start {start}, {left} min left, corner {done}: keeper median {sorted(xs)[len(xs) // 2]:.0f}, in the other box (over 8000) {sum(x > 8000 for x in xs)}/{len(xs)} samples, max {max(xs):.0f}", flush=True)
    else:
        print(f"{label}: no corner (state {u(0x3BE0AA4, 'B')}), last touch {u(0x3BE0999, 'B')}, ball x {u(u(0xBCCE94, 'I') + 0x10, 'f'):.0f}, score {u(0x3A873A0, 'h')}-{u(0x3A873A2, 'h')}", flush=True)
    time.sleep(3)
