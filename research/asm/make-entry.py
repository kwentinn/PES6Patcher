# Turn an AsmBytes.java output into a patches.json entry: original bytes read from the installed exe
# (or zeros for addresses past a section's raw data). Usage: make-entry.py <asm out> <name> <about> [exe]
import json, struct, sys
out, name, about = sys.argv[1:4]
exe = sys.argv[4] if len(sys.argv) > 4 else r'C:\Program Files (x86)\MagiPacks\Pro Evolution Soccer 6\PES6.exe'
d = open(exe, 'rb').read()
pe = struct.unpack_from('<I', d, 0x3c)[0]; n = struct.unpack_from('<H', d, pe + 6)[0]
opt = struct.unpack_from('<H', d, pe + 20)[0]; base = struct.unpack_from('<I', d, pe + 52)[0]; sec = pe + 24 + opt
def orig(va, length):
    for i in range(n):
        nm, vs, va0, rs, ra = struct.unpack_from('<8sIIII', d, sec + 40 * i)
        rva = va - base
        if va0 <= rva < va0 + max(vs, rs):
            o = rva - va0
            return bytes(d[ra + o + k] if o + k < rs else 0 for k in range(length))
    raise SystemExit(f'{va:#x} not in the exe')
blocks = []
for line in open(out):
    if not line.startswith('0x'): continue
    a, hx = line.split(':', 1); va = int(a, 16); b = bytes.fromhex(hx)
    blocks.append({'address': f'0x{va:X}', 'original': orig(va, len(b)).hex(' ').upper(), 'patched': b.hex(' ').upper()})
path = 'research/patches.json'
text = open(path, encoding='utf-8', newline='').read()
rows = ',\r\n'.join('      { ' + ', '.join(f'"{k}": {json.dumps(v)}' for k, v in b.items()) + ' }' for b in blocks)
entry = f'  {json.dumps(name)}: {{\r\n    "about": {json.dumps(about, ensure_ascii=False)},\r\n    "bytes": [\r\n{rows}\r\n    ]\r\n  }}'
key = f'\r\n  {json.dumps(name)}: {{'
if key in text:                                   # replace the entry of the same name
    a = text.index(key) + 2; b = text.index('\r\n  }', a) + 5
    text = text[:a] + entry + text[b:]
else:                                             # add it at the end
    end = text.rstrip().rindex('}')
    text = text[:end].rstrip() + ',\r\n' + entry + '\r\n}\r\n'
json.loads(text)
open(path, 'w', encoding='utf-8', newline='').write(text)
print(name, [(b['address'], len(b['patched'].split())) for b in blocks])
