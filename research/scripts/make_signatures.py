"""Build byte signatures for code locations of the reference PES6.exe (Python version of make-signatures.ps1, about 100 times faster).
The bytes around each location, with every absolute address (0x400000-0x5200000) and every rel32 call/jmp target masked as ??, grown until
the pattern matches exactly once in .text. Usage: python make_signatures.py PES6.orig.exe 0x8744F0 0x40D740 [--before 8] [--max 64]"""
import re, struct, sys

def main(argv):
    exe = argv[0]; sites = []; before, maxlen = 8, 64
    it = iter(argv[1:])
    for a in it:
        if a == '--before': before = int(next(it))
        elif a == '--max': maxlen = int(next(it))
        else: sites.append(int(a, 0))
    b = open(exe, 'rb').read()
    text_start, text_end, bias = 0x400, 0x77C400, 0x400C00        # raw range of .text, VA = raw + bias
    mask = bytearray(len(b))
    for i in range(text_start, text_end - 4):
        v = struct.unpack_from('<i', b, i)[0]
        if 0x400000 <= v < 0x5200000: mask[i:i + 4] = b'\x01\x01\x01\x01'
        if b[i] in (0xE8, 0xE9) and i + 5 <= text_end:
            t = (i + bias) + 5 + v if False else (i + bias) + 5 + struct.unpack_from('<i', b, i + 1)[0]
            if 0x401000 <= t < 0x5200000: mask[i + 1:i + 5] = b'\x01\x01\x01\x01'
    for va in sites:
        o = va - bias; found = False
        for ln in range(12, maxlen + 1, 4):
            start = o - min(before, ln // 2)
            pat = b''.join(b'.' if mask[start + k] else re.escape(bytes([b[start + k]])) for k in range(ln))
            hits = [m.start() for m in re.finditer(pat, b[text_start:text_end], re.S)]
            if len(hits) == 1:
                print('0x%X (+%d): %s' % (va, o - start, ' '.join('??' if mask[start + k] else '%02X' % b[start + k] for k in range(ln))))
                found = True; break
        if not found: print('0x%X: no unique signature up to %d bytes' % (va, maxlen))

if __name__ == '__main__': main(sys.argv[1:])
