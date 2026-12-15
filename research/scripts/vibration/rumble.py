"""Prototype for #129: rumble the pad (XInput, e.g. a DS4 through DS4Windows) when the ball hits a post or the crossbar,
or when a pad-controlled player is knocked down (state 20, e.g. a sliding tackle).
Reads PES6 memory only (no debugger). Usage: rumble.py [seconds] [log.csv] [allplayers]
allplayers: also rumble when a computer player falls (to test in a CPU-vs-CPU match)."""
import ctypes, struct, sys, time
from pes6mem import Game, find_pid

GOAL_X, POST_Z, BAR_H = 13440, 937, -625      # goal line, post (half width), crossbar height (height grows downwards)
XI = ctypes.WinDLL("xinput1_4")
class VIB(ctypes.Structure): _fields_ = [("l", ctypes.c_ushort), ("r", ctypes.c_ushort)]
STATE = ctypes.create_string_buffer(16)

def pad_slot():
    for i in range(4):
        if XI.XInputGetState(i, STATE) == 0: return i
    return None

def rumble(slot, on):
    if slot is not None: XI.XInputSetState(slot, ctypes.byref(VIB(65535, 45000) if on else VIB(0, 0)))

PLAYERS, STRIDE, FALL = 0x3BDC980 + 0x240, 0x240, 20   # players 1-22; +0x16 state, +0x47 pad (8+ = computer)

def woodwork(x, h, z):
    if not 13380 <= abs(x) <= 13480: return None
    if 870 <= abs(z) <= 1010 and h > BAR_H - 35: return "post"
    if abs(z) < 1010 and BAR_H - 75 <= h <= BAR_H + 65: return "bar"
    return None

def turn(a, b):
    d = abs(a - b) & 0xFFFF
    return min(d, 0x10000 - d)

def main():
    secs = float(sys.argv[1]) if len(sys.argv) > 1 else 3600
    log = open(sys.argv[2], "a") if len(sys.argv) > 2 else None
    allp = "allplayers" in sys.argv
    g = Game(); slot = pad_slot(); states = {}; next_players = 0
    print("pad:", f"XInput slot {slot}" if slot is not None else "none (detection only)", flush=True)
    prev = None; stop_at = 0; quiet_until = 0; t0 = time.perf_counter(); next_pad = t0 + 2
    while time.perf_counter() - t0 < secs:
        now = time.perf_counter()
        if stop_at and now >= stop_at: rumble(slot, False); stop_at = 0
        if now >= next_players:
            next_players = now + 0.005
            blk = g.read(PLAYERS, 22 * STRIDE)
            for i in range(22 if blk else 0):
                st, pad = blk[i * STRIDE + 0x16], blk[i * STRIDE + 0x47]
                if st == FALL and states.get(i) not in (None, FALL) and (pad < 8 or allp):
                    rumble(slot, True); stop_at = now + 0.4
                    line = f"{time.strftime('%H:%M:%S')},fall,player {i + 1},pad {pad}"
                    print(line, flush=True)
                    if log: log.write(line + "\n"); log.flush()
                states[i] = st
        if now >= next_pad: slot = pad_slot(); next_pad = now + 2
        b = g.ball(); r = g.read(b + 0x10, 0x4C) if b else None
        if r is None:
            if not find_pid(): print("game closed", flush=True); break
            time.sleep(0.01); continue
        x, h, z = struct.unpack_from("<fff", r, 0); speed = struct.unpack_from("<i", r, 0x40)[0]; d = struct.unpack_from("<H", r, 0x48)[0]
        cur = (speed, d)
        if prev and cur != prev and now >= quiet_until:
            ps, pd = prev
            hit = ps > 3000 and (speed < ps * 0.8 or turn(d, pd) >= 0x1000)
            where = woodwork(x, h, z) if hit else None
            if where:
                rumble(slot, True); stop_at = now + 0.25; quiet_until = now + 0.5
                line = f"{time.strftime('%H:%M:%S')},{where},{x:.0f},{h:.0f},{z:.0f},{ps},{speed},{pd:#06x},{d:#06x}"
                print(line, flush=True)
                if log: log.write(line + "\n"); log.flush()
        prev = cur
        time.sleep(0.001)
    rumble(slot, False)

if __name__ == "__main__":
    main()
