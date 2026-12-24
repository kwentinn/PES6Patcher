"""Loads the corner cave of an exe built by the current code into the running game, and hooks it.
usage: load.py current.exe [address]."""
import struct, sys
exec(open("corner.py").read().split("KEEPER =")[0].split('"""', 2)[2])
k.VirtualProtectEx.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.c_ulong, ctypes.c_void_p]
d = open(sys.argv[1], "rb").read()
pe = struct.unpack_from("<I", d, 0x3C)[0]
n = struct.unpack_from("<H", d, pe + 6)[0]
opt = struct.unpack_from("<H", d, pe + 20)[0]
base = struct.unpack_from("<I", d, pe + 24 + 28)[0]
secs = [struct.unpack_from("<IIII", d, pe + 24 + opt + 40 * i + 8) for i in range(n)]


def off(va):
    for vs, rva, rs, ro in secs:
        if base + rva <= va < base + rva + max(vs, rs):
            return ro + va - base - rva
    raise ValueError(hex(va))


HOOK = 0x54F8A0
src = HOOK + 5 + struct.unpack_from("<i", d, off(HOOK) + 1)[0]
body = bytearray(d[off(src):off(src) + 0x400])
# the cave ends with popad ; the replayed start (sub esp,12 ; push ebx ; push ebp) ; jmp back
end = body.index(b"\x61\x83\xEC\x0C\x53\x55\xE9") + 11 + 64      # with the .late subroutine after the jump back
body = body[:end]
assert body[-3:] == b"\x58\xF9\xC3"
dst = int(sys.argv[2], 16) if len(sys.argv) > 2 else 0x5514800
assert not any(read(dst, len(body))), "room not free"
jmp = end - 64 - 5
assert src + end - 64 + struct.unpack_from("<i", body, jmp + 1)[0] == HOOK + 5
struct.pack_into("<i", body, jmp + 1, HOOK + 5 - (dst + end - 64))


def write(a, data):
    old = ctypes.c_ulong()
    k.VirtualProtectEx(h, a, len(data), 0x40, ctypes.byref(old))
    if not k.WriteProcessMemory(h, a, data, len(data), None):
        raise OSError(ctypes.get_last_error())
    k.VirtualProtectEx(h, a, len(data), old.value, ctypes.byref(old))


write(dst, bytes(body))
print("previous hook", read(HOOK, 5).hex())
write(HOOK + 1, struct.pack("<i", dst - (HOOK + 5)))
print("loaded", len(body), "bytes from", hex(src), "at", hex(dst), "hook", read(HOOK, 5).hex())
