"""Throw the ball (sandbox) and log its position every ~1 ms. Usage: shoot.py out.csv x h z dir speed vz [seconds]"""
import sys, time, struct
from pes6mem import Game, CARRIER
out, x, h, z, d, sp, vz = sys.argv[1], *map(float, sys.argv[2:8]); secs = float(sys.argv[8]) if len(sys.argv) > 8 else 1.5
g = Game(); b = g.ball()
t0 = time.time()
while g.read(CARRIER, 1)[0] != 0 or g.read(0x3BE0AA4, 1)[0] != 0 or g.read(0x10104C1, 1)[0] != 1:
    if time.time() - t0 > 20: sys.exit("ball never free")
    time.sleep(0.002)
d = int(d) & 0xFFFF
blk = bytearray(g.read(b + 0x10, 0x4C))
struct.pack_into("<fff", blk, 0, x, h, z); struct.pack_into("<fff", blk, 0x10, x, h, z); struct.pack_into("<f", blk, 0x20, vz)
struct.pack_into("<i", blk, 0x40, int(sp)); struct.pack_into("<HH", blk, 0x48, d, d); blk = bytes(blk)
g.write(b + 0x10, blk)
rows = []; t0 = time.perf_counter(); last = None
while time.perf_counter() - t0 < secs:
    r = g.read(b + 0x10, 0x4C)
    if r != last:
        px, ph, pz = struct.unpack_from("<fff", r, 0); qx, qh, qz = struct.unpack_from("<fff", r, 0x10)
        vzz = struct.unpack_from("<f", r, 0x20)[0]; spd = struct.unpack_from("<i", r, 0x40)[0]; dr = struct.unpack_from("<H", r, 0x48)[0]
        rows.append(f"{(time.perf_counter()-t0)*1000:.1f},{px:.1f},{ph:.1f},{pz:.1f},{px-qx:.1f},{ph-qh:.1f},{pz-qz:.1f},{vzz:.1f},{spd},{dr:#06x}")
        last = r
open(out, "w").write("ms,x,h,z,dx,dh,dz,vz,speed,dir\n" + "\n".join(rows) + "\n")
print(len(rows), "frames ->", out)
