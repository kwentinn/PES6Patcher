"""Samples the match clock, the period and the keepers of the running PES6 (read only).
usage: clock.py out.csv [seconds]. A line every second, and at once when the period or the restart state changes."""
import ctypes, struct, sys, time, subprocess

k = ctypes.WinDLL("kernel32", use_last_error=True)
k.OpenProcess.restype = ctypes.c_void_p
k.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.c_void_p]


def pid():
    out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq PES6.exe", "/FO", "CSV", "/NH"]).decode("mbcs")
    return int(out.split('","')[1])


h = k.OpenProcess(0x10, False, pid())


def read(a, n):
    b = ctypes.create_string_buffer(n)
    if not k.ReadProcessMemory(h, a, b, n, None):
        raise OSError(ctypes.get_last_error())
    return b.raw


def u(a, f):
    return struct.unpack("<" + f, read(a, struct.calcsize(f)))[0]


PLAYERS = 0x3BDC980
cols = "t,restart,timer,clock,base,startmin,half,period,setting,step,k,a93,score0,score1,minute,ballx,k0team,k0role,k0dir,k0x,k1team,k1role,k1dir,k1x"
with open(sys.argv[1], "w") as f:
    f.write(cols + "\n")
    t0, last, lastkey = time.time(), 0, None
    end = t0 + float(sys.argv[2] if len(sys.argv) > 2 else 900)
    while time.time() < end:
        try:
            now = time.time()
            rs, half, period = u(0x3BE0AA4, "B"), u(0x3BE148C, "B"), u(0x3BE148D, "B")
            key = (rs, half, period, u(0x3BE1480, "B"), u(0x3BE098C, "I"))
            if key != lastkey or now - last >= 1:
                clock, base, start = u(0x3BE1478, "I"), key[4], key[3]
                step, mult = u(0x3BE12A4, "B"), u(0x3BE147C, "f")
                minute = start + int(((clock - base) & 0xFFFFFFFF) * mult) // max(1, step * 60) if base else -1
                ball = u(0xBCCE94, "I")
                row = [round(now - t0, 2), rs, u(0x3A87258, "i"), clock, base, start, half, period, u(0x3BE0950, "B"), step, mult,
                       u(0x3BE0A93, "B"), u(0x3A873A0, "h"), u(0x3A873A2, "h"), minute, round(u(ball + 0x10, "f")) if ball else 0]
                for team in (0, 1):
                    p = PLAYERS + 0x240 + 0x240 * 11 * team
                    row += [u(p + 0x12, "B"), u(p + 0x10, "B"), u(p + 0x14, "h"), round(u(p + 0xE0, "f"))]
                f.write(",".join(map(str, row)) + "\n")
                f.flush()
                last, lastkey = now, key
        except OSError:
            break
        time.sleep(0.05)
