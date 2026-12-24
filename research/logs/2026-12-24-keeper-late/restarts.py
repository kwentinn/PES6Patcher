exec(open("corner.py").read().split("KEEPER =")[0].split('"""', 2)[2])
P = lambda i: 0x3BDC980 + 0x240 * i
end, prev, t0 = time.time() + float(sys.argv[1]), None, time.time()
while time.time() < end:
    rs, c = u(0x3BE0AA4, "B"), u(0x3BE09CC, "B")
    key = (rs, c, u(P(1) + 0x10, "B"))
    if key != prev and (rs != 0 or c in (1, 12)):
        b = u(0xBCCE94, "I")
        print(f"t={time.time() - t0:6.1f} restart={rs} carrier={c:2} keeper1 role={key[2]:2} at ({u(P(1) + 0xE0, 'f'):.0f},{u(P(1) + 0xE8, 'f'):.0f}) state {u(P(1) + 0x16, 'B')} "
              f"keeper12 at ({u(P(12) + 0xE0, 'f'):.0f},{u(P(12) + 0xE8, 'f'):.0f}) ball ({u(b + 0x10, 'f'):.0f},{u(b + 0x18, 'f'):.0f}) lasttouch {u(0x3BE0999, 'B')}", flush=True)
    prev = key
    time.sleep(0.02)
