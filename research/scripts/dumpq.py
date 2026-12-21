#!/usr/bin/env python3
"""Query the full decompilation written by DumpAll.java (folder with index.tsv and c/*.c).
  dumpq.py DIR show ADDR...          C of the functions (ADDR = entry or any address inside), with callers and callees
  dumpq.py DIR info ADDR...          one index line per function: size, callers, callees, data, constants, strings
  dumpq.py DIR refs LO [HI]          functions using a data address in [LO, HI] (w = written)
  dumpq.py DIR grep REGEX            functions whose C matches (address, name, size)
Addresses are hex."""
import bisect, glob, os, re, sys

def load_index(d):
    fns = {}
    for line in open(os.path.join(d, 'index.tsv'), encoding='utf8'):
        p = line.rstrip('\n').split('\t')
        p += [''] * (8 - len(p))
        fns[int(p[0], 16)] = dict(name=p[1], size=int(p[2]), callers=p[3].split(), callees=p[4].split(),
                                  data=p[5].split(), consts=p[6], strings=p[7])
    return fns

def load_c(d):
    code = {}
    for f in glob.glob(os.path.join(d, 'c', '*.c')):
        for block in open(f, encoding='utf8').read().split('//=== ')[1:]:
            code[int(block.split(' ', 1)[0], 16)] = block
    return code

def main():
    d, cmd, args = sys.argv[1], sys.argv[2], sys.argv[3:]
    fns = load_index(d)
    entries = sorted(fns)
    def find(a):
        a = int(a, 16)
        return a if a in fns else entries[max(0, bisect.bisect_right(entries, a) - 1)]
    def nm(a):
        if a.startswith('d:'): return a
        k = int(a, 16)
        n = fns[k]['name'] if k in fns else '?'
        return f'{k:X}' if n.startswith('FUN_') else f'{k:X}:{n}'
    def links(k):
        f = fns[k]
        return (f"callers({len(f['callers'])}): " + ' '.join(map(nm, f['callers'][:20]))
                + f"\ncallees({len(f['callees'])}): " + ' '.join(map(nm, f['callees'][:40])))
    if cmd == 'show':
        code = load_c(d)
        for a in args:
            k = find(a)
            print(f'//=== {k:X} {fns[k]["name"]}\n{links(k)}')
            print(code.get(k, '(no code)').split('\n', 1)[-1])
    elif cmd == 'info':
        for a in args:
            k = find(a)
            f = fns[k]
            print(f'== {k:X} {f["name"]} size {f["size"]}\n{links(k)}\ndata: {" ".join(f["data"][:40])}\nconsts: {f["consts"]}\nstrings: {f["strings"]}')
    elif cmd == 'refs':
        lo = int(args[0], 16)
        hi = int(args[1], 16) if len(args) > 1 else lo
        for k in entries:
            hit = [x for x in fns[k]['data'] if not x.startswith('code:') and lo <= int(x.split(':')[-1], 16) <= hi]
            if hit:
                print(f'{k:X} {fns[k]["name"]} {fns[k]["size"]} {" ".join(hit[:8])}')
    elif cmd == 'grep':
        rx = re.compile(args[0])
        for k, c in sorted(load_c(d).items()):
            if rx.search(c):
                print(f'{k:X} {fns.get(k, {}).get("name", "?")} {fns.get(k, {}).get("size", "?")}')

if __name__ == '__main__':
    main()
