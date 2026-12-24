"""Puts the ball over the +x or -x goal line (usage: goal.py 1|-1) and says which score went up."""
import struct, sys, time
exec(open("corner.py").read().split("KEEPER =")[0].split('"""', 2)[2])
s = int(sys.argv[1])
for attempt in range(5):
    while not (u(0x3BE0AA4, "B") == 0):
        time.sleep(0.05)
    before = (u(0x3A873A0, "h"), u(0x3A873A2, "h"))
    ball = u(0xBCCE94, "I")
    block = bytearray(read(ball + 0x10, 0x20))
    struct.pack_into("<fff", block, 0, s * 13750.0, -100.0, 0.0)
    struct.pack_into("<fff", block, 0x10, s * 13200.0, -100.0, 0.0)
    k.WriteProcessMemory(h, ball + 0x10, bytes(block), len(block), None)
    w(ball + 0x50, "fff", s * 500.0, 0.0, 0.0)
    time.sleep(3)
    after = (u(0x3A873A0, "h"), u(0x3A873A2, "h"))
    print("goal line", s, "score", before, "->", after, "block0 dir", u(0x3BDC980 + 0x254, "h"), "block0 team byte", u(0x3BDC980 + 0x252, "B"))
    if after != before:
        break
