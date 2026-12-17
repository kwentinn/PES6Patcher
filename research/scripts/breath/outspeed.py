# #131: speed while out of breath vs not (outfield players): share above 7000 / 7342, mean speed; length of out spells
import sys; sys.path.insert(0, '.'); from gauge import load
for tag in sys.argv[1:]:
    pl, rows = load(tag)
    st = {True: [0, 0, 0, 0], False: [0, 0, 0, 0]}; spells = []
    for i, p in enumerate(pl):
        k_ = p['team']*32 + p['slot']; start = None
        for k in range(len(rows) - 1):
            dt = (rows[k+1][0] - rows[k][0]) / 1000
            out = len(rows[k][3]) > k_ and rows[k][3][k_] == 1
            if out and start is None: start = rows[k][0]
            if not out and start is not None: spells.append((rows[k][0] - start) / 1000); start = None
            if dt <= 0 or dt > 0.2 or rows[k][1] != 0 or i in (0, 11): continue
            sp = rows[k][2][i][2]; a = st[out]
            a[0] += dt; a[1] += dt * (sp > 7000); a[2] += dt * (sp > 7342); a[3] += dt * sp
    for o, a in st.items():
        if a[0]: print(f"{tag} out={o!s:5}: {a[0]:7.0f} s, >7000 {100*a[1]/a[0]:5.1f} %, >7342 {100*a[2]/a[0]:5.1f} %, mean speed {a[3]/a[0]:5.0f}")
    spells.sort()
    if spells: print(f"{tag} out spells: {len(spells)}, median {spells[len(spells)//2]:.1f} s, p90 {spells[int(len(spells)*.9)]:.1f} s, max {spells[-1]:.1f} s (wall, x2)")
