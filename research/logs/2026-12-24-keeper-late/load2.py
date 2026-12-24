"""Loads into the running game the two keeper caves of an exe built by the patcher (the corner cave on the state-7 start 0x54F8A0 and the
input kind's keeper tests 0x471775), relocated into new memory; with "nocheck" the keeper's score and clock tests are removed (he goes up on
every corner, for the test). usage: load2.py current.exe [nocheck] | load2.py revert"""
import ctypes, struct, sys
exec(open("natural.py").read().split("P = lambda")[0].split('"""', 2)[2])
k.VirtualAllocEx.restype = ctypes.c_void_p
k.VirtualAllocEx.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.c_ulong, ctypes.c_ulong]
k.VirtualProtectEx.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.c_ulong, ctypes.c_void_p]
HOOK, TEST = 0x54F8A0, 0x471775
TEST_ORIG = bytes.fromhex("80 fa 01 0f 84 12 01 00 00 80 fa 0c 0f 84 09 01 00 00")
def write(a, data):
    old = ctypes.c_ulong()
    k.VirtualProtectEx(h, a, len(data), 0x40, ctypes.byref(old)); w(a, f"{len(data)}s", data)
    k.VirtualProtectEx(h, a, len(data), old.value, ctypes.byref(old))
if sys.argv[1] == "revert":
    write(TEST, TEST_ORIG); print("input tests back (the state-7 hook stays on the cave last loaded)"); sys.exit()
d = open(sys.argv[1], "rb").read()
pe = struct.unpack_from("<I", d, 0x3C)[0]
n = struct.unpack_from("<H", d, pe + 6)[0]; opt = struct.unpack_from("<H", d, pe + 20)[0]
base = struct.unpack_from("<I", d, pe + 24 + 28)[0]
secs = [struct.unpack_from("<IIII", d, pe + 24 + opt + 40 * i + 8) for i in range(n)]
def off(va):
    for vs, rva, rs, ro in secs:
        if base + rva <= va < base + rva + max(vs, rs):
            return ro + va - base - rva
    raise ValueError(hex(va))
tgt = lambda at: at + 5 + struct.unpack_from("<i", d, off(at) + 1)[0]
# the corner cave: ... popad ; sub esp,12 ; push ebx ; push ebp ; jmp back ; .late (64 bytes)
src = tgt(HOOK)
body = bytearray(d[off(src):off(src) + 0x1000])
end = body.index(b"\x61\x83\xEC\x0C\x53\x55\xE9") + 11 + 64
body = body[:end]; assert body[-3:] == b"\x58\xF9\xC3"
if "nocheck" in sys.argv:
    m, i = 0, 0
    while (i := body.find(b"\x0F\x8D", i)) >= 0:
        if body[i + 6] == 0xE8 and body[i + 11:i + 13] == b"\x0F\x82" and body[i - 8:i - 4] == b"\x66\x3B\x04\x55":
            body[i:i + 17] = b"\x90" * 17; m += 1
        i += 1
    assert m == 2, m
mem = k.VirtualAllocEx(h, None, 0x2000, 0x3000, 0x40)
jmp = end - 64 - 5
struct.pack_into("<i", body, jmp + 1, HOOK + 5 - (mem + jmp + 5))
write(mem, bytes(body))
# the input cave: cmp [esi+10h],0 ; jne back ; cmp dl,1 ; je keeper ; cmp dl,0Ch ; je keeper ; jmp back (rel32 at 6, 15, 24, 29)
isrc = tgt(TEST)
inp = bytearray(d[off(isrc):off(isrc) + 33])
for at, size in ((4, 6), (13, 6), (22, 6), (28, 5)):
    dest = isrc + at + size + struct.unpack_from("<i", inp, at + size - 4)[0]
    struct.pack_into("<i", inp, at + size - 4, dest - (mem + 0x1000 + at + size))
write(mem + 0x1000, bytes(inp))
assert read(TEST, 18) == TEST_ORIG, read(TEST, 18).hex(" ")
write(HOOK + 1, struct.pack("<i", mem - (HOOK + 5)))
write(TEST, bytes(d[off(TEST):off(TEST) + 18][:1]) + struct.pack("<i", mem + 0x1000 - (TEST + 5)) + b"\x90" * 13)
print(f"corner cave {len(body)} bytes at {mem:#x}, input cave at {mem + 0x1000:#x}, nocheck={'nocheck' in sys.argv}")
print("hook", read(HOOK, 5).hex(" "), "test", read(TEST, 18).hex(" "))
