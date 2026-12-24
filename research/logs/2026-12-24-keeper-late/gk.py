import json
exec(open("corner.py").read().split("KEEPER =")[0].split('"""', 2)[2])
LO, N = 0x3BE0800, 0x600
end, prev, out = time.time() + float(sys.argv[1]), 0, []
while time.time() < end:
    rs = u(0x3BE0AA4, "B")
    if rs == 6 and prev != 6:
        snap = read(LO, N)
        t1, c = time.time() + 12, 0
        while time.time() < t1 and not c and u(0x3BE0AA4, "B") == 6:
            time.sleep(0.02)
            c = u(0x3BE09CC, "B")
        out.append({"carrier": c, "snap": snap.hex(), "after": read(LO, N).hex()})
        print("goal kick, carrier", out[-1]["carrier"], "D7", snap[0x3BE09D7 - LO], "E4", snap[0x3BE09E4 - LO], flush=True)
        json.dump(out, open("gk2.json", "w"))
    prev = rs
    time.sleep(0.01)
json.dump(out, open("gk.json", "w"))
