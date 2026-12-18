# shared loader for the event detectors: frames from a positions csv(.gz)  (units 256/m, frames ~51 ms)
import gzip,csv,math
U=256.0
def load(path):
    op=gzip.open if path.endswith('.gz') else open
    frames={}; 
    try:
        for x in csv.DictReader(op(path,'rt',errors='ignore')):
            ms=int(x['ms']); f=frames.setdefault(ms,{'ms':ms,'pl':{}})
            if 'ball' not in f:
                f.update(ball=(float(x['bx']),float(x['bz']),float(x['by'])),carrier=int(x['carrier']),restart=int(x['restart']),
                         hg=int(x['home_goals']),ag=int(x['away_goals']),patch=x.get('patch',''),half=int(x['half']),timer=int(x['match_timer']))
            f['pl'][int(x['id'])]=dict(team=int(x['team']),slot=int(x['slot']),role=int(x['role']),px=float(x['px']),pz=float(x['pz']),
                speed=float(x['speed']),tx=float(x.get('tx') or 0),tz=float(x.get('tz') or 0),facing=int(x['facing']),run=int(x['run']),heading=int(x['heading']),mode=int(x['mode']),state=int(x['state']),anim=int(x['anim']))
    except EOFError: pass
    fr=[frames[k] for k in sorted(frames) if len(frames[k]['pl'])==22]
    return fr
def d(a,b): return math.hypot(a[0]-b[0],a[1]-b[1])
