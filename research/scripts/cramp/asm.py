import struct
class A:
    def __init__(s, org): s.org=org; s.b=bytearray(); s.lab={}; s.fix=[]
    def here(s): return s.org+len(s.b)
    def raw(s,*bs):
        for x in bs:
            if isinstance(x,(bytes,bytearray,list)): s.b+=bytes(x)
            else: s.b.append(x)
        return s
    def d(s,v): s.b+=struct.pack('<i' if v<0 else '<I',v); return s
    def mark(s,n): s.lab[n]=s.here(); return s
    def _rel(s,target):
        if isinstance(target,str): s.fix.append((len(s.b),target)); s.b+=b'\0\0\0\0'
        else: s.b+=struct.pack('<i',target-(s.here()+4))
    def jcc(s,cc,t): s.raw(0x0F,0x80|cc); s._rel(t); return s   # cc: 4 e,5 ne,0xC l,0xD ge,0xE le,0xF g,2 b,3 ae
    def jmp(s,t): s.raw(0xE9); s._rel(t); return s
    def call(s,t): s.raw(0xE8); s._rel(t); return s
    def build(s):
        for pos,n in s.fix: struct.pack_into('<i',s.b,pos,s.lab[n]-(s.org+pos+4))
        return bytes(s.b)
E,NE,L,GE,LE,G=4,5,0xC,0xD,0xE,0xF
