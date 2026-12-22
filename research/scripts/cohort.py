"""Read-only. Follows every candidate of the counter-run gate (state 7, mode 8, his side has the ball, marked at less than
4 m, ahead of the ball, ball within 32 m), order or not, and samples his distance to that marker 0, 0.5, 1, 1.5 and 2 s
later, while his side keeps the ball. Usage: python -I cohort.py SECONDS OUT.tsv"""
import struct, sys, time
exec(open(__file__.replace('cohort', 'follow')).read().split('end = time.perf_counter()')[0])
end = time.perf_counter() + float(sys.argv[1])
live, cooldown, serial = {}, {}, 0
with open(sys.argv[2], 'w') as out:
    out.write('case\tstep\tmarker_m\tahead_m\tordered\n')
    while time.perf_counter() < end:
        now = time.perf_counter()
        players = read(0x3BDC980, 23 * 0x240)
        table = read(0x3BCE2FC, 22 * 0x40)
        ordered = {table[s * 0x40 + 0x10] for s in range(22) if struct.unpack_from('<I', table, s * 0x40)[0] == 7}
        defending = read(0x3BE09E7, 2)
        ball = struct.unpack('<I', read(0xBCCE94, 4))[0]
        bx = struct.unpack('<f', read(ball + 0x10, 4))[0]
        for i in range(23):
            p = players[i * 0x240:(i + 1) * 0x240]
            ident, team, marker = p[0], p[0x12], p[0x1D9]
            if team > 1 or defending[team] == 1:
                live.pop(i, None)
                continue
            side = struct.unpack_from('<h', p, 0x14)[0]
            ahead = (struct.unpack_from('<f', p, 0xE0)[0] - bx) * side / 256
            case = live.get(i)
            if case is None:
                if not (p[0x16] == 7 and p[0x1DD] == 8 and p[0x1D4] == 3 and 0 < marker <= 22 and ahead > 0
                        and struct.unpack_from('<I', p, 0x158 + marker * 4)[0] < 0x100000
                        and struct.unpack_from('<I', p, 0x110)[0] < 0x4000000 and now - cooldown.get(i, 0) > 2.5):
                    continue
                serial += 1
                case = live[i] = [serial, marker, now, 0, False]
                cooldown[i] = now
            case[4] = case[4] or ident in ordered
            if now - case[2] >= case[3] * 0.5:
                m = struct.unpack_from('<I', p, 0x158 + case[1] * 4)[0] ** 0.5 / 256
                out.write('%d\t%d\t%.2f\t%.1f\t%d\n' % (case[0], case[3], m, ahead, case[4]))
                case[3] += 1
                if case[3] > 4:
                    del live[i]
        time.sleep(0.004)
