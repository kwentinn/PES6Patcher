import struct
class PE:
    def __init__(s, path):
        d = s.d = open(path,'rb').read()
        pe = struct.unpack_from('<I', d, 0x3c)[0]; n = struct.unpack_from('<H', d, pe+6)[0]
        opt = struct.unpack_from('<H', d, pe+20)[0]; s.base = struct.unpack_from('<I', d, pe+52)[0]; sec = pe+24+opt
        s.secs = [struct.unpack_from('<8sIIIIIIHHI', d, sec+40*i) for i in range(n)]
    def off(s, va):
        rva = va - s.base
        for nm,vs,va0,rs,ra,*_ in s.secs:
            if va0 <= rva < va0+rs: return ra+rva-va0
    def read(s, va, n): o = s.off(va); return s.d[o:o+n]
