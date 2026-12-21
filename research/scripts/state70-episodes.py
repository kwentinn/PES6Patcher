# Episodes of player state 70 (injured on the ground) in positions CSVs. Usage: state70-episodes.py <logs dir>
import csv,sys,glob,os,collections
root=sys.argv[1]
files=sorted(glob.glob(os.path.join(root,'**','*.csv'),recursive=True))
eps=[];nfiles=0;rows_total=0;mins=0.0
for f in files:
    try:
        with open(f,newline='',encoding='utf-8',errors='replace') as fh:
            r=csv.reader(fh); head=next(r)
            if 'state' not in head or 'id' not in head or 'ms' not in head: continue
            si,ii,mi=head.index('state'),head.index('id'),head.index('ms')
            ai=head.index('anim') if 'anim' in head else None
            cur={};first=None;last=None
            for row in r:
                try: s=int(row[si]);i=int(row[ii]);ms=int(row[mi])
                except: continue
                if first is None: first=ms
                last=ms;rows_total+=1
                if s==70:
                    if i not in cur: cur[i]=[ms,ms,row[ai] if ai is not None else '']
                    else: cur[i][1]=ms
                else:
                    if i in cur:
                        a=cur.pop(i);eps.append((f,i,a[0],a[1]-a[0],a[2]))
            for i,a in cur.items(): eps.append((f,i,a[0],a[1]-a[0],a[2]+'(open)'))
            nfiles+=1
            if first is not None: mins+=(last-first)/60000
    except Exception as e: print('skip',f,e)
print('files',nfiles,'minutes real',round(mins),'episodes',len(eps))
for e in eps: print(os.path.relpath(e[0],root),'id',e[1],'start ms',e[2],'dur ms',e[3],'anim',e[4])
