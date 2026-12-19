# Share of player-rows per state (+0x16) in positions CSVs. Usage: state-time.py <csv or dir> ...
import csv,sys,glob,os,collections
files=[]
for a in sys.argv[1:]:
    files+= [a] if os.path.isfile(a) else glob.glob(os.path.join(a,'**','pos*.csv'),recursive=True)
cnt=collections.Counter();tot=0;nf=0
for f in sorted(files):
    with open(f,newline='',encoding='utf-8',errors='replace') as fh:
        r=csv.reader(fh);h=next(r)
        if 'state' not in h or 'id' not in h: continue
        si=h.index('state');ii=h.index('id');nf+=1
        for row in r:
            try: s=int(row[si]);i=int(row[ii])
            except: continue
            if 1<=i<=22: cnt[s]+=1;tot+=1
print('files',nf,'player-rows',tot)
for s,c in cnt.most_common(40): print(f'{s:4d} 0x{s:02X} {c:9d} {c/tot*100:6.2f} %')
