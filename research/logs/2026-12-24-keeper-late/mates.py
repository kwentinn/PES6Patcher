exec(open("corner.py").read().split("KEEPER =")[0].split('"""', 2)[2])
P = lambda i: 0x3BDC980 + 0x240 * i
end = time.time() + 120
done = 0
while time.time() < end and done < 2:
    if u(0x3BE0AA4, "B") != 3:
        time.sleep(0.02)
        continue
    t0, kick, rows = time.time(), None, []
    d0 = u(P(1) + 0x14, "h")
    while time.time() - t0 < 14 and not (kick and time.time() - kick > 5):
        rs = u(0x3BE0AA4, "B")
        if rs != 3:
            kick = kick or time.time()
        for i in range(1, 12):
            rows.append((round(time.time() - t0, 2), int(bool(kick)), i, u(P(i) + 0x10, "B"), u(P(i) + 0x16, "B"), u(P(i) + 0x1DD, "B"), u(P(i) + 0x1DE, "B"),
                         round(u(P(i) + 0xE0, "f") * d0), round(u(P(i) + 0xE8, "f")), round(u(P(i) + 0x6C, "f") * d0), round(u(P(i) + 0x70, "f"))))
        time.sleep(0.1)
    if not kick:
        continue
    done += 1
    print("corner", done)
    for i in range(1, 12):
        for k_ in (0, 1):
            r = [x for x in rows if x[2] == i and x[1] == k_ and (k_ or x[0] > 3)]
            if not r or max(x[7] for x in r) < 8000:
                continue
            moved = sum(((a[7] - b[7]) ** 2 + (a[8] - b[8]) ** 2) ** 0.5 for a, b in zip(r, r[1:]))
            print(f"  player {i:2} {'after ' if k_ else 'before'} role {sorted({x[3] for x in r})} state {sorted({x[4] for x in r})} mode {sorted({x[5] for x in r})} sub {sorted({x[6] for x in r})} moved {moved:6.0f} x {r[0][7]}->{r[-1][7]} target {r[-1][9]},{r[-1][10]}")
