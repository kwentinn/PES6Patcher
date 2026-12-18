# #116 sensitivity: events.offpitch with OFF_M, OFF_S from argv.  Usage: offsens.py out.json metres seconds files...
import sys,os,json,collections,multiprocessing as mp
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
def one(a):
    p,m,s=a
    import events,passes; from evlib import load
    try:
        fr=load(p)
        if len(fr)<100: return p,None,[]
        sp=passes.speed_of(fr); events.SPEED=sp; events.OFF_M=m; events.OFF_S=s
        ev=collections.defaultdict(list); events.offpitch(fr,[f['ms'] for f in fr],p,ev)
        return p,sp,[dict(o,file=p) for o in ev['off']]
    except Exception as e: return p,None,[]
if __name__=='__main__':
    m,s=float(sys.argv[2]),float(sys.argv[3]); out=[]
    with mp.Pool(5) as pool:
        for p,sp,o in pool.imap_unordered(one,[(f,m,s) for f in sys.argv[4:]]):
            if sp and (0.9<sp<1.1 or 1.85<sp<2.15): out+=o
    json.dump(out,open(sys.argv[1],'w')); print(len(out))
