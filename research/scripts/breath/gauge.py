# #131: per player, from gauge.sh logs: sprint meter (+0x78) distribution, time sprinting (speed > 7342), sprint bursts
import os, sys
D = os.path.dirname(os.path.abspath(__file__))
def le(h, signed=True): return int.from_bytes(bytes.fromhex(h), 'little', signed=signed)
def load(tag):
    pl = []
    for line in open(os.path.join(D, f'{tag}-players.txt')):
        a, mx = line.split('|'); f = a.split(); b = bytes.fromhex(''.join(f[4:12]))
        pl.append(dict(id=int(f[0]), team=int(f[1]), slot=int(f[2]), top=b[6] & 0x7F, stamina=(int.from_bytes(b[4:8], 'little') >> 8) & 0x7F,
                       max=le(mx.replace(' ', ''))))
    rows = []
    for line in open(os.path.join(D, f'{tag}-memlog.txt')):
        if line.startswith('#'): continue
        t, rest = line.split(' ', 1); p = [x.strip() for x in rest.split('|')]
        st = int(p[0], 16); v = p[1:]
        fl = bytes.fromhex(v[66]) if len(v) > 66 else b''
        rows.append((int(t), st, [(le(v[3*i]), le(v[3*i+1]), le(v[3*i+2])) for i in range(22)], fl))
    return pl, rows
def main():
  for tag in sys.argv[1:]:
      pl, rows = load(tag)
      live = [r for r in rows if r[1] == 0]          # ball in play only? state 0 unknown: keep all, report both
      t0, t1 = rows[0][0], rows[-1][0]
      print(f'== {tag}: {len(rows)} rows, {(t1-t0)/1000:.0f} s, states {sorted(set(r[1] for r in rows))}')
      print(' id t sl top sta | gauge min  p10  med | %t<50% %t<20% %t<5% | %t sprint | bursts  med  max(s) | energy end% | %t out, outs')
      for i, p in enumerate(pl):
          g = [r[2][i][1] for r in rows]; sp = [r[2][i][2] for r in rows]; tt = [r[0] for r in rows]
          n = len(g); gs = sorted(g)
          dur = [tt[k+1]-tt[k] for k in range(n-1)] + [0]; tot = sum(dur)
          frac = lambda cond: 100*sum(d for d, x in zip(dur, cond) if x)/tot
          spr = [s > 7342 for s in sp]
          bursts = []; start = None
          for k in range(n):
              if spr[k] and start is None: start = tt[k]
              if not spr[k] and start is not None: bursts.append((tt[k]-start)/1000); start = None
          bursts.sort()
          en = rows[-1][2][i][0]*100/p['max'] if p['max'] > 0 else 0
          k_ = p['team']*32 + p['slot']
          out = [len(r[3]) > k_ and r[3][k_] == 1 for r in rows]
          outs = sum(1 for k in range(1, n) if out[k] and not out[k-1])
          print(f"{p['id']:3} {p['team']} {p['slot']:2} {p['top']:3} {p['stamina']:3} | {gs[0]:6} {gs[n//10]:6} {gs[n//2]:6} | {frac([x<30000 for x in g]):5.1f} {frac([x<12000 for x in g]):5.1f} {frac([x<3000 for x in g]):5.1f} | {frac(spr):5.1f} | {len(bursts):4} {bursts[len(bursts)//2] if bursts else 0:5.2f} {bursts[-1] if bursts else 0:5.2f} | {en:5.0f} | {frac(out):5.1f} {outs:3}")

if __name__ == '__main__': main()
