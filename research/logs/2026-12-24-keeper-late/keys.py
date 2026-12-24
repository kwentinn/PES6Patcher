"""Read-only: logs every change of the keeper's (ids 1, 12) state +0x16, requested action +0x1A (word), buttons pressed
+0xB4 and held +0xB0 while he is up (role != 0), to see how the computer asks for his header (0x4000 cross -> pass 5,
0x8000 shot -> 4, see buttons_to_action 0x4D9B20). usage: keys.py SECONDS"""
import sys, time
exec(open("natural.py").read().split("P = lambda")[0].split('"""', 2)[2])
P = lambda i: 0x3BDC980 + 0x240 * i
t0 = time.time(); prev = {}
out = open(f"keys-{int(t0)}.csv", "w", buffering=1)
out.write("t,id,role,state,req,pressed,held,restart,carrier,bh\n")
while time.time() - t0 < float(sys.argv[1]):
    for i in (1, 12):
        K = P(i); role = u(K + 0x10, "B")
        if not role:
            prev.pop(i, None); continue
        v = (u(K + 0x16, "B"), u(K + 0x1A, "H"), u(K + 0xB4, "I"), u(K + 0xB0, "I"))
        if prev.get(i) != v:
            prev[i] = v; B = u(0xBCCE94, "I")
            out.write(f"{time.time() - t0:.3f},{i},{role},{v[0]},{v[1]},{v[2]:#x},{v[3]:#x},{u(0x3BE0AA4, 'B')},{u(0x3BE09CC, 'B')},{u(B + 0x14, 'f'):.0f}\n")
    time.sleep(0.001)
