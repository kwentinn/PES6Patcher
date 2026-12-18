# Inventory of positions logs: path, frames, minutes in play, has patch col, by varies, ball header ok
import sys,os,gzip,glob,csv
root=sys.argv[1]; out=[]
for p in sorted(glob.glob(os.path.join(root,'**','*.csv*'),recursive=True)):
    try:
        op=gzip.open if p.endswith('.gz') else open
        with op(p,'rt',errors='ignore') as f:
            h=f.readline().strip().split(',')
            if 'carrier' not in h or 'id' not in h: continue
            ix={k:i for i,k in enumerate(h)}
            ms=set(); bys=set(); pats=set(); n=0; play=0; last=None
            for line in f:
                r=line.split(',')
                if len(r)<len(h): continue
                if r[ix['id']]!='1': continue
                n+=1; t=int(r[ix['ms']])
                if last is not None and r[ix['restart']]=='0' and 0<t-last<400: play+=t-last
                last=t
                if len(bys)<50: bys.add(r[ix['by']])
                if 'patch' in ix: pats.add(r[ix['patch']])
        out.append((p,n,round(play/60000,1),'patch' in ix,len(bys)>3,'bvy' in ix,'|'.join(sorted(pats))[:40]))
    except Exception as e: out.append((p,'ERR',str(e)[:40]))
for o in out: print(*o,sep='\t')
