# Night 2026-12-18: one pass per positions log: #116 off the pitch (events.offpitch), #48 passes, #77 lofted kicks, #79 shots.
# One json per log in <outdir> (skipped if already there).  Usage: allrun.py <outdir> <workers> files...
import sys,os,json,collections,multiprocessing as mp,hashlib
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
def one(args):
    p,outdir=args
    o=os.path.join(outdir,hashlib.md5(p.encode()).hexdigest()[:12]+'.json')
    if os.path.exists(o): return p,'skip'
    import events,passes,lofts,shots79
    from evlib import load
    try:
        fr=load(p)
        if len(fr)<100: json.dump(dict(file=p,empty=True),open(o,'w')); return p,'empty'
        sp=passes.speed_of(fr)
        if not sp: json.dump(dict(file=p,speed=0,raw=round(passes.speed_raw(fr),2)),open(o,'w')); return p,'speed?'
        events.SPEED=sp
        T=[f['ms'] for f in fr]; ev=collections.defaultdict(list)
        events.offpitch(fr,T,p,ev)
        r=dict(file=p,speed=round(sp,2),off=ev['off'],passes=passes.analyse(p,fr),lofts=lofts.analyse(p,fr)['kicks'],shots=shots79.analyse(p,fr)['shots'])
        json.dump(r,open(o,'w')); return p,'ok %d off %d shots'%(len(r['off']),len(r['shots']))
    except Exception as e:
        json.dump(dict(file=p,err=repr(e)[:200]),open(o,'w')); return p,'ERR '+repr(e)[:80]
if __name__=='__main__':
    outdir=sys.argv[1]; os.makedirs(outdir,exist_ok=True)
    with mp.Pool(int(sys.argv[2])) as pool:
        for p,s in pool.imap_unordered(one,[(f,outdir) for f in sys.argv[3:]]): print(p,s,flush=True)
